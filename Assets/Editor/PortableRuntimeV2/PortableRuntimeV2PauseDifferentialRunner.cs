#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Serialization;
using DaggerfallWorkshop.Game.Utility;
using DaggerfallWorkshop.Game.UserInterfaceWindows;
using DaggerfallWorkshop.PortableRuntimeV2;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Unity.Profiling;
using Unity.Profiling.LowLevel.Unsafe;

/// <summary>
/// Editor-only, reversible pause differential capture. It observes a fixed
/// Solid-Wall control and never writes player/camera transforms or gameplay input.
/// </summary>
public static partial class PortableRuntimeV2PauseDifferentialRunner
{
    private const string MenuPath =
        "Daggerfall Tools/Portable Runtime V2/Diagnostics/Start City Pause Differential";
    private const string WayrestMenuPath =
        "Daggerfall Tools/Portable Runtime V2/Diagnostics/Start Wayrest Pause Differential";
    private const string GameScenePath = "Assets/Scenes/DaggerfallUnityGame.unity";
    private const string ExpectedSaveName = "ц";
    private const string WayrestExpectedSaveName = "insidee";
    private const string ExpectedCharacterName = "Helseth S'tham";
    private const string WayrestSelectionMode = "wayrest-insidee-attribution";
    private const string SaveResultKey = "Codex.DFU.LoadLatest.Result";
    private const string SelectionModeKey = "Codex.DFU.LoadLatest.SelectionMode";
    private const string SaveNameKey = "Codex.DFU.LoadLatest.SaveName";
    private const string CharacterKey = "Codex.DFU.LoadLatest.Character";
    private const int ExpectedManagerCount = 3;
    private const int ExpectedPoolSize = 96;
    private const int MinimumCohortSize = 30;
    private const int StableFramesRequired = 780;
    private const int WarmupFrames = 180;
    private const int MeasuredFrames = 600;
    private const int MaximumStabilizationFrames = 30000;
    private const int NativeRecorderCapacity = 16384;
    private const double MaximumRunSeconds = 1200.0;
    private const double TransitionTimeoutSeconds = 15.0;
    private const string ControlPoseText =
        "player=(81.6378,320.4695,637.6350)/(0,127.6991,0); camera=(81.6378,321.3695,637.6350)/(355.9998,127.6991,0)";
    private const string WayrestControlPoseText =
        "player=(49.2,26.56,25.4)/(0,0.72897,0,-0.68455); camera=(49.2,27.46,25.4)/(0.00956,0.72890,0.01018,-0.68448)";

    private enum Phase
    {
        Idle,
        Stabilizing,
        WaitingForState,
        Capturing,
        Complete,
        Invalid,
    }

    private enum MeasureState
    {
        Normal,
        StockPause,
        TimeScaleOnly,
        EnemyAiDisabled,
    }

    private struct CohortFingerprint
    {
        internal ulong FullHash;
        internal ulong SemanticHash;
        internal ulong RetentionHash;
        internal int ActiveObjects;
        internal int ActivePoolSlots;
        internal int ActiveGuards;
        internal int PoolSize;
        internal int ManagerCount;
        internal int ActiveFlags;
        internal int PendingEnables;
        internal int PendingRecycles;
        internal int DuplicateActiveGameObjects;
        internal int InvalidActiveSlots;
    }

    private struct ActorComposition
    {
        internal ulong Hash;
        internal int EntityBehaviours;
        internal int MobilePeople;
        internal int EnemyMotors;
        internal int MobileUnits;
    }

    private struct BillboardSnapshot
    {
        internal ulong Hash;
        internal int ActiveEnabledCount;
        internal int ActiveComponentCount;
    }

    private sealed class UnityStatsSamples
    {
        internal readonly string Label;
        internal readonly int[] Batches;
        internal readonly int[] DrawCalls;
        internal readonly int[] SetPass;
        internal readonly int[] Triangles;
        internal readonly float[] FrameMilliseconds;
        internal int Count;
        internal int LastFrame = -1;

        internal UnityStatsSamples(string label)
        {
            Label = label;
            Batches = new int[MeasuredFrames];
            DrawCalls = new int[MeasuredFrames];
            SetPass = new int[MeasuredFrames];
            Triangles = new int[MeasuredFrames];
            FrameMilliseconds = new float[MeasuredFrames];
        }

        internal bool Add(int frame)
        {
            if (Count >= MeasuredFrames)
                return false;
            if (LastFrame >= 0 && frame != LastFrame + 1)
                return false;
            Batches[Count] = UnityStats.batches;
            DrawCalls[Count] = UnityStats.drawCalls;
            SetPass[Count] = UnityStats.setPassCalls;
            Triangles[Count] = UnityStats.triangles;
            FrameMilliseconds[Count] = UnityStats.frameTime * 1000f;
            LastFrame = frame;
            Count++;
            return true;
        }

        internal string BuildReport()
        {
            StringBuilder b = new StringBuilder(512);
            b.AppendLine("UnityStats source=UnityEditor.UnityStats; sampled once per measured Time.frameCount; samples=" +
                Count.ToString(CultureInfo.InvariantCulture));
            AppendIntSummary(b, "batches", Batches, Count);
            AppendIntSummary(b, "drawCalls", DrawCalls, Count);
            AppendIntSummary(b, "setPass", SetPass, Count);
            AppendIntSummary(b, "triangles", Triangles, Count);
            AppendFloatSummary(b, "frameMilliseconds", FrameMilliseconds, Count);
            return b.ToString();
        }
    }

    private sealed class NativeRecorderSample
    {
        internal ProfilerRecorderDescription Description;
        internal ProfilerRecorder Recorder;
        internal bool Started;
    }

    private sealed class SampleResult
    {
        internal string Label;
        internal MeasureState State;
        internal string CohortStart;
        internal string CohortEnd;
        internal string ActorStart;
        internal string ActorEnd;
        internal string BillboardLine;
        internal string UnityStats;
        internal string Framework;
        internal string MobilePerson;
        internal string NativeMarkers;
        internal string MetricSources;
        internal double FrameMeanMs;
        internal double MainMeanMs;
        internal double PlayerLoopMeanMs;
        internal bool Valid;
    }

    private static readonly string[] SampleLabels =
    {
        "A1", "A2", "A3", "A4", "P1", "A5", "T1", "A6", "P2", "A7", "T2", "A8", "I1",
    };

    private static readonly MeasureState[] SampleStates =
    {
        MeasureState.Normal, MeasureState.Normal, MeasureState.Normal, MeasureState.Normal,
        MeasureState.StockPause, MeasureState.Normal, MeasureState.TimeScaleOnly,
        MeasureState.Normal, MeasureState.StockPause, MeasureState.Normal,
        MeasureState.TimeScaleOnly, MeasureState.Normal, MeasureState.EnemyAiDisabled,
    };

    private static readonly string[] NativeMarkerNames =
    {
        "PlayerLoop/FixedUpdate.PhysicsFixedUpdate",
        "PlayerLoop/FixedUpdate.ScriptRunBehaviourFixedUpdate",
        "Physics/Physics.Simulate",
        "Physics/PxScene.simulate",
        "Physics/Physics.FetchResults",
    };

    private static Phase phase;
    private static MeasureState currentState;
    private static MeasureState requestedState;
    private static bool runnerActive;
    private static bool wayrestRun;
    private static bool cleaningUp;
    private static bool sawCapture;
    private static bool savedAutomaticCaptureSuppression;
    private static bool savedOverlayVisible;
    private static bool savedInstrumentationEnabled;
    private static bool savedRejectedBillboardCandidateEnabled;
    private static bool savedMobileBillboardCandidateEnabled;
    private static bool savedActorHotPathEnabled;
    private static bool savedDisableAI;
    private static float savedTimeScale;
    private static float savedFixedDeltaTime;
    private static SimulationMode savedPhysicsSimulationMode;
    private static int newConsoleErrors;
    private static int populationLifecycleEvents;
    private static int populationLifecycleStart;
    private static int actorLifecycleStart;
    private static bool nativeRecordersStarted;
    private static int currentSampleIndex;
    private static int stableFrames;
    private static int stabilizationElapsedFrames;
    private static int lastProcessedFrame = -1;
    private static int lastLifecycleEventCount = -1;
    private static int lastActorLifecycleCount = -1;
    private static double runStartedAt;
    private static double transitionStartedAt;
    private static string failureReason;
    private static string startingReadyStatus;
    private static string wayrestReadySummary;
    private static string heldManagerSet;
    private static string sourceSignature;
    private static Transform controlPlayerTransform;
    private static Camera controlCamera;
    private static Vector3 controlPlayerPosition;
    private static Quaternion controlPlayerRotation;
    private static Vector3 controlCameraPosition;
    private static Quaternion controlCameraRotation;
    private static CohortFingerprint heldCohort;
    private static ActorComposition heldActors;
    private static BillboardSnapshot heldBillboards;
    private static CohortFingerprint sampleStartCohort;
    private static ActorComposition sampleStartActors;
    private static BillboardSnapshot sampleStartBillboards;
    private static string sampleStartManagerSet;
    private static UnityStatsSamples unityStatsSamples;
    private static readonly List<ProfilerRecorderDescription> availableNativeMarkers =
        new List<ProfilerRecorderDescription>();
    private static readonly List<NativeRecorderSample> nativeRecorders =
        new List<NativeRecorderSample>();
    private static readonly List<SampleResult> results = new List<SampleResult>();

    public static string LastReport { get; private set; }
    public static int LastReportLength { get { return LastReport == null ? 0 : LastReport.Length; } }

    public static string GetReportChunk(int offset, int length)
    {
        if (string.IsNullOrEmpty(LastReport) || offset < 0 || length <= 0 || offset >= LastReport.Length)
            return string.Empty;
        int count = Math.Min(length, LastReport.Length - offset);
        return LastReport.Substring(offset, count);
    }

    [MenuItem(MenuPath)]
    private static void Start()
    {
        StartCapture(false);
    }

    [MenuItem(WayrestMenuPath)]
    private static void StartWayrest()
    {
        StartCapture(true);
    }

    private static void StartCapture(bool targetWayrest)
    {
        if (runnerActive)
        {
            Debug.LogWarning("[Pause differential] A capture is already running.");
            return;
        }

        string reason;
        if (!TryValidateReadyControl(targetWayrest, out reason))
        {
            Debug.LogWarning("[Pause differential] Refused to start: " + reason);
            return;
        }

        if (!PortableRuntimeV2Config.FrameWorkInstrumentationEnabled)
        {
            Debug.LogWarning("[Pause differential] Refused to start: Frame Work instrumentation is disabled.");
            return;
        }
        if (PortableRuntimeV2FrameWorkDiagnostics.IsCapturing)
        {
            Debug.LogWarning("[Pause differential] Refused to start: another Frame Work capture is active.");
            return;
        }
        if (PopulationManager.EditorBenchmarkHoldPopulationMembership)
        {
            Debug.LogWarning("[Pause differential] Refused to start: population membership was already held.");
            return;
        }
        if (PortableRuntimeV2DaggerfallBillboardOptimization.Enabled)
        {
            Debug.LogWarning("[Pause differential] Refused to start because the rejected standalone billboard candidate is enabled.");
            return;
        }

        savedAutomaticCaptureSuppression =
            PortableRuntimeV2FrameWorkDiagnostics.AutomaticCaptureSuppressed;
        savedOverlayVisible =
            PortableRuntimeV2FrameWorkDiagnostics.IsRenderPerformanceOverlayVisible;
        savedInstrumentationEnabled = PortableRuntimeV2Config.FrameWorkInstrumentationEnabled;
        savedRejectedBillboardCandidateEnabled =
            PortableRuntimeV2DaggerfallBillboardOptimization.Enabled;
        savedMobileBillboardCandidateEnabled =
            PortableRuntimeV2MobilePersonBillboardOptimization.Enabled;
        savedActorHotPathEnabled = PortableRuntimeV2ActorHotPathOptimizations.Enabled;
        savedDisableAI = GameManager.Instance.DisableAI;
        savedTimeScale = Time.timeScale;
        savedFixedDeltaTime = Time.fixedDeltaTime;
        savedPhysicsSimulationMode = Physics.simulationMode;
        wayrestRun = targetWayrest;

        controlPlayerTransform = GameManager.Instance.PlayerEntityBehaviour.transform;
        controlCamera = GameManager.Instance.MainCamera;
        controlPlayerPosition = controlPlayerTransform.position;
        controlPlayerRotation = controlPlayerTransform.rotation;
        controlCameraPosition = controlCamera.transform.position;
        controlCameraRotation = controlCamera.transform.rotation;
        string globalEvidenceStatus = CodexRuntimeEvidenceValidity.GetStatus();
        startingReadyStatus = wayrestRun
            ? "LOCAL_READY; " + wayrestReadySummary + "; globalEvidence=" + globalEvidenceStatus
            : globalEvidenceStatus;
        currentState = MeasureState.Normal;
        requestedState = MeasureState.Normal;
        currentSampleIndex = 0;
        stableFrames = 0;
        stabilizationElapsedFrames = 0;
        lastProcessedFrame = -1;
        lastLifecycleEventCount = -1;
        lastActorLifecycleCount = -1;
        newConsoleErrors = 0;
        populationLifecycleEvents = 0;
        results.Clear();
        LastReport = null;
        failureReason = null;
        runStartedAt = EditorApplication.timeSinceStartup;
        runnerActive = true;
        phase = Phase.Stabilizing;

        PortableRuntimeV2FrameWorkDiagnostics.AutomaticCaptureSuppressed = true;
        PortableRuntimeV2MobilePersonDiagnostics.BeginActorLifecycleTracking();
        PopulationManager.OnMobileNPCCreate += OnMobileNPCCreate;
        PopulationManager.OnMobileNPCEnable += OnMobileNPCEnable;
        PopulationManager.OnMobileNPCDisable += OnMobileNPCDisable;
        Application.logMessageReceived += OnConsoleMessage;
        EditorApplication.update += OnEditorUpdate;

        CohortFingerprint initial = ComputeCohortFingerprint();
        ActorComposition actors = ComputeActorComposition();
        string managerReason;
        if (!ValidateManagerSet(FindCityPopulationManagers(), initial, out managerReason))
        {
            Abort((wayrestRun ? "Initial Wayrest control" : "Initial city manager set") +
                " is not qualified: " + managerReason);
            return;
        }

        Debug.Log(string.Format(
            CultureInfo.InvariantCulture,
            "[Pause differential] Stabilizing natural cohort: N={0}; required={1} consecutive event-free game frames; no gameplay input or transform writes; UnityStats plus Frame Work ProfilerRecorder and five native physics-loop markers.",
            initial.ActiveObjects,
            StableFramesRequired));
    }

    [MenuItem(MenuPath, true)]
    private static bool ValidateStart()
    {
        return !runnerActive && EditorApplication.isPlaying && !EditorApplication.isPaused;
    }

    [MenuItem(WayrestMenuPath, true)]
    private static bool ValidateWayrestStart()
    {
        return !runnerActive && EditorApplication.isPlaying && !EditorApplication.isPaused;
    }

    private static void OnEditorUpdate()
    {
        if (!runnerActive || cleaningUp)
            return;

        if (newConsoleErrors > 0)
        {
            Abort("Unity Console gained a new error, exception, or assert during the measurement.");
            return;
        }
        if (EditorApplication.timeSinceStartup - runStartedAt > MaximumRunSeconds)
        {
            Abort("The 1200-second runner limit elapsed.");
            return;
        }

        string invariantReason;
        if (!ValidateFixedControlInvariants(out invariantReason))
        {
            Abort(invariantReason);
            return;
        }

        if (phase == Phase.Stabilizing)
        {
            UpdateStabilization();
            return;
        }
        if (phase == Phase.WaitingForState)
        {
            UpdateStateTransition();
            return;
        }
        if (phase == Phase.Capturing)
        {
            UpdateCapture();
        }
    }

    private static void UpdateStabilization()
    {
        int frame = Time.frameCount;
        if (frame == lastProcessedFrame)
            return;
        int frameDelta = lastProcessedFrame < 0 ? 1 : frame - lastProcessedFrame;
        lastProcessedFrame = frame;
        if (frameDelta <= 0)
            return;
        stabilizationElapsedFrames += frameDelta;
        if (stabilizationElapsedFrames > MaximumStabilizationFrames)
        {
            Abort("No qualifying natural " + (wayrestRun ? "Wayrest actor set" : "city cohort") +
                " stabilized within 30000 game frames.");
            return;
        }

        CohortFingerprint current = ComputeCohortFingerprint();
        ActorComposition actors = ComputeActorComposition();
        string managers = DescribeCityManagerSet(FindCityPopulationManagers());
        int populationEvents = populationLifecycleEvents;
        int actorEvents = PortableRuntimeV2MobilePersonDiagnostics.ActorLifecycleEventCount;
        int requiredPopulationObjects = wayrestRun ? 0 : MinimumCohortSize;
        int requiredManagerCount = wayrestRun ? 0 : ExpectedManagerCount;
        int requiredPoolSize = wayrestRun ? 0 : ExpectedPoolSize;
        bool qualifies = current.ActiveObjects >= requiredPopulationObjects &&
            current.ActivePoolSlots == current.ActiveObjects &&
            current.ManagerCount == requiredManagerCount &&
            current.PoolSize == requiredPoolSize &&
            current.DuplicateActiveGameObjects == 0 &&
            current.InvalidActiveSlots == 0 &&
            ValidateManagerSet(FindCityPopulationManagers(), current, out _);

        bool unchanged = stableFrames > 0 &&
            frameDelta == 1 &&
            populationEvents == lastLifecycleEventCount &&
            actorEvents == lastActorLifecycleCount &&
            CohortMatches(current, heldCohort) &&
            actors.Hash == heldActors.Hash &&
            string.Equals(managers, heldManagerSet, StringComparison.Ordinal);

        if (!qualifies || !unchanged)
        {
            stableFrames = qualifies ? 1 : 0;
            heldCohort = current;
            heldActors = actors;
            heldManagerSet = managers;
        }
        else
        {
            stableFrames++;
            heldCohort = current;
            heldActors = actors;
        }
        lastLifecycleEventCount = populationEvents;
        lastActorLifecycleCount = actorEvents;

        if (stableFrames >= StableFramesRequired)
        {
            heldBillboards = ComputeBillboardSnapshot();
            heldManagerSet = managers;
            if (!wayrestRun)
                PopulationManager.EditorBenchmarkHoldPopulationMembership = true;
            if (!wayrestRun && !PopulationManager.EditorBenchmarkHoldPopulationMembership)
            {
                Abort("Editor population membership hold did not engage.");
                return;
            }
            availableNativeMarkers.Clear();
            DiscoverNativeMarkers();
            Debug.Log(string.Format(
                CultureInfo.InvariantCulture,
                "[Pause differential] Stable control qualified: populationN={0}; full=0x{1:X16}; semantic=0x{2:X16}; retention=0x{3:X16}; actor=0x{4:X16}; cityPopulationHold={6}; nativeMarkers={5}.",
                heldCohort.ActiveObjects,
                heldCohort.FullHash,
                heldCohort.SemanticHash,
                heldCohort.RetentionHash,
                heldActors.Hash,
                availableNativeMarkers.Count,
                PopulationManager.EditorBenchmarkHoldPopulationMembership));
            ArmCurrentSample();
        }
    }

    private static void UpdateStateTransition()
    {
        if (EditorApplication.timeSinceStartup - transitionStartedAt > TransitionTimeoutSeconds)
        {
            Abort("Timed out waiting for expected UI/time-scale/pause state " + requestedState + ".");
            return;
        }

        string reason;
        if (!StateMatches(requestedState, out reason))
            return;

        currentState = requestedState;
        ArmCurrentSample();
    }

    private static void UpdateCapture()
    {
        if (PortableRuntimeV2FrameWorkDiagnostics.IsCapturing)
        {
            sawCapture = true;
            if (PortableRuntimeV2FrameWorkDiagnostics.IsMeasuring && !nativeRecordersStarted)
            {
                StartNativeRecorders();
                nativeRecordersStarted = true;
            }
            if (PortableRuntimeV2FrameWorkDiagnostics.IsMeasuring &&
                unityStatsSamples != null &&
                Time.frameCount != unityStatsSamples.LastFrame)
            {
                if (!unityStatsSamples.Add(Time.frameCount))
                {
                    Abort("UnityStats did not provide one contiguous sample per measured game frame.");
                    return;
                }
            }
            return;
        }

        if (sawCapture)
            FinishCurrentSample();
    }

    private static int GetSampleCount()
    {
        return wayrestRun ? SampleLabels.Length : SampleLabels.Length - 1;
    }

    private static void ArmCurrentSample()
    {
        if (currentSampleIndex >= GetSampleCount())
        {
            CompleteRun();
            return;
        }

        string stateReason;
        if (!StateMatches(SampleStates[currentSampleIndex], out stateReason))
        {
            Abort("Refused sample " + SampleLabels[currentSampleIndex] + ": " + stateReason);
            return;
        }

        sampleStartCohort = ComputeCohortFingerprint();
        sampleStartActors = ComputeActorComposition();
        sampleStartBillboards = ComputeBillboardSnapshot();
        sampleStartManagerSet = DescribeCityManagerSet(FindCityPopulationManagers());
        if (!CohortMatches(sampleStartCohort, heldCohort) ||
            sampleStartActors.Hash != heldActors.Hash ||
            !BillboardsMatch(sampleStartBillboards, heldBillboards) ||
            !string.Equals(sampleStartManagerSet, heldManagerSet, StringComparison.Ordinal) ||
            (!wayrestRun && !PopulationManager.EditorBenchmarkHoldPopulationMembership))
        {
            Abort("Sample start no longer matches the held cohort, actor composition, billboard set, or manager set.");
            return;
        }

        populationLifecycleStart = populationLifecycleEvents;
        actorLifecycleStart = PortableRuntimeV2MobilePersonDiagnostics.ActorLifecycleEventCount;
        unityStatsSamples = new UnityStatsSamples(SampleLabels[currentSampleIndex]);
        nativeRecordersStarted = false;
        sawCapture = false;
        string reason = (wayrestRun ? "wayrest-pause-differential-" : "city-pause-differential-") +
            SampleLabels[currentSampleIndex];
        if (!PortableRuntimeV2FrameWorkDiagnostics.Arm(WarmupFrames, MeasuredFrames, reason))
        {
            Abort("Frame Work diagnostics refused sample " + SampleLabels[currentSampleIndex] + ".");
            return;
        }

        PortableRuntimeV2MobilePersonDiagnostics.BeginCollection();
        sawCapture = true;
        phase = Phase.Capturing;
        Debug.Log(string.Format(
            CultureInfo.InvariantCulture,
            "[Pause differential] Armed {0}: state={1}; warmup={2}; measured={3}; UnityStats=UnityEditor.UnityStats; overlay={4}; actorHotPath={5}; mobileBillboardCandidate={6}; rejectedDaggerfallBillboardCandidate={7}.",
            SampleLabels[currentSampleIndex],
            SampleStates[currentSampleIndex],
            WarmupFrames,
            MeasuredFrames,
            savedOverlayVisible,
            savedActorHotPathEnabled,
            savedMobileBillboardCandidateEnabled,
            savedRejectedBillboardCandidateEnabled));
    }

    private static void FinishCurrentSample()
    {
        string framework = PortableRuntimeV2FrameWorkDiagnostics.LastReport ?? string.Empty;
        string label = SampleLabels[currentSampleIndex];
        string captureReason = (wayrestRun ? "wayrest-pause-differential-" : "city-pause-differential-") + label;
        bool frameworkComplete =
            framework.IndexOf("phase=Complete reason=" + captureReason + " timedOut=False",
                StringComparison.Ordinal) >= 0 &&
            framework.IndexOf("measured=" + MeasuredFrames.ToString(CultureInfo.InvariantCulture) + "/" +
                MeasuredFrames.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal) >= 0 &&
            framework.IndexOf("warmup=" + WarmupFrames.ToString(CultureInfo.InvariantCulture) + "/" +
                WarmupFrames.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal) >= 0;

        CohortFingerprint endCohort = ComputeCohortFingerprint();
        ActorComposition endActors = ComputeActorComposition();
        BillboardSnapshot endBillboards = ComputeBillboardSnapshot();
        string endManagerSet = DescribeCityManagerSet(FindCityPopulationManagers());
        string mobilePerson = PortableRuntimeV2MobilePersonDiagnostics.EndCollection(label, MeasuredFrames);
        string nativeReport = FinishNativeRecorders(out bool nativeOverflow);
        string statsReport = unityStatsSamples == null ? "UNAVAILABLE" : unityStatsSamples.BuildReport();
        int populationEventsThisSample = populationLifecycleEvents - populationLifecycleStart;
        int actorEventsThisSample =
            PortableRuntimeV2MobilePersonDiagnostics.ActorLifecycleEventCount - actorLifecycleStart;
        bool sampleValid = frameworkComplete &&
            unityStatsSamples != null && unityStatsSamples.Count == MeasuredFrames &&
            StateMatches(SampleStates[currentSampleIndex], out _) &&
            (wayrestRun || PopulationManager.EditorBenchmarkHoldPopulationMembership) &&
            CohortMatches(sampleStartCohort, heldCohort) &&
            CohortMatches(endCohort, heldCohort) &&
            sampleStartActors.Hash == heldActors.Hash &&
            endActors.Hash == heldActors.Hash &&
            BillboardsMatch(sampleStartBillboards, heldBillboards) &&
            BillboardsMatch(endBillboards, heldBillboards) &&
            string.Equals(sampleStartManagerSet, heldManagerSet, StringComparison.Ordinal) &&
            string.Equals(endManagerSet, heldManagerSet, StringComparison.Ordinal) &&
            populationEventsThisSample == 0 &&
            actorEventsThisSample == 0 &&
            !nativeOverflow &&
            newConsoleErrors == 0;

        string metricSources = ExtractMetricSources(framework);
        if (sourceSignature == null)
            sourceSignature = metricSources;
        else if (!string.Equals(sourceSignature, metricSources, StringComparison.Ordinal))
            sampleValid = false;

        SampleResult result = new SampleResult();
        result.Label = label;
        result.State = SampleStates[currentSampleIndex];
        result.CohortStart = FormatCohort(sampleStartCohort);
        result.CohortEnd = FormatCohort(endCohort);
        result.ActorStart = FormatActors(sampleStartActors);
        result.ActorEnd = FormatActors(endActors);
        result.BillboardLine = FormatBillboardResult(sampleStartBillboards, endBillboards);
        result.UnityStats = statsReport;
        result.Framework = framework;
        result.MobilePerson = mobilePerson;
        result.NativeMarkers = nativeReport;
        result.MetricSources = metricSources;
        result.FrameMeanMs = ParseFrameworkMean(framework, "frame.meanMs=");
        result.MainMeanMs = ParseMetricMean(framework, "cpu.main");
        result.PlayerLoopMeanMs = ParseMetricMean(framework, "playerloop");
        result.Valid = sampleValid;
        results.Add(result);

        if (!sampleValid)
        {
            StringBuilder invalid = new StringBuilder();
            invalid.Append("Sample ").Append(label).Append(" invalid: frameworkComplete=").Append(frameworkComplete)
                .Append("; UnityStats=").Append(unityStatsSamples == null ? 0 : unityStatsSamples.Count).Append("/")
                .Append(MeasuredFrames)
                .Append("; populationLifecycleEvents=").Append(populationEventsThisSample)
                .Append("; actorLifecycleEvents=").Append(actorEventsThisSample)
                .Append("; nativeRecorderOverflow=").Append(nativeOverflow)
                .Append("; cohortStart=").Append(CohortMatches(sampleStartCohort, heldCohort))
                .Append("; cohortEnd=").Append(CohortMatches(endCohort, heldCohort))
                .Append("; actorCompositionEnd=").Append(endActors.Hash == heldActors.Hash)
                .Append("; sourceSetStable=").Append(string.Equals(sourceSignature, metricSources, StringComparison.Ordinal))
                .Append("; newConsoleErrors=").Append(newConsoleErrors).Append(".");
            Abort(invalid.ToString());
            return;
        }

        Debug.Log(string.Format(
            CultureInfo.InvariantCulture,
            "[Pause differential] VALID {0}: state={1}; frameMean={2:0.###}ms; cpuMainMean={3:0.###}ms; playerLoopMean={4:0.###}ms; UnityStatsSamples={5}; cohortSemantic=0x{6:X16}; cohortRetention=0x{7:X16}; events=0.",
            label,
            result.State,
            result.FrameMeanMs,
            result.MainMeanMs,
            result.PlayerLoopMeanMs,
            unityStatsSamples.Count,
            endCohort.SemanticHash,
            endCohort.RetentionHash));

        currentSampleIndex++;
        if (currentSampleIndex >= GetSampleCount())
        {
            CompleteRun();
            return;
        }

        MeasureState next = SampleStates[currentSampleIndex];
        if (next == currentState)
        {
            ArmCurrentSample();
            return;
        }
        RequestState(next);
    }

    private static void RequestState(MeasureState next)
    {
        DaggerfallUI ui = DaggerfallUI.Instance;
        if (ui == null || ui.UserInterfaceManager == null)
        {
            Abort("DaggerfallUI/UserInterfaceManager disappeared during state transition.");
            return;
        }

        if (next == MeasureState.StockPause && currentState == MeasureState.Normal)
        {
            // This is the same UI message posted by GameManager's Escape route.
            // It follows the stock pause window ownership path without gameplay input.
            DaggerfallUI.PostMessage(DaggerfallUIMessages.dfuiOpenPauseOptionsDialog);
        }
        else if (next == MeasureState.Normal && currentState == MeasureState.StockPause)
        {
            if (ui.UserInterfaceManager.TopWindow == null ||
                ui.UserInterfaceManager.TopWindow.GetType().Name != "DaggerfallPauseOptionsWindow")
            {
                Abort("Stock pause exit refused because the pause options window is not the top window.");
                return;
            }
            ui.UserInterfaceManager.PopWindow();
        }
        else if (next == MeasureState.TimeScaleOnly && currentState == MeasureState.Normal)
        {
            // Deliberately change only scaled time. Do not call PauseGame or open UI.
            Time.timeScale = 0f;
        }
        else if (next == MeasureState.Normal && currentState == MeasureState.TimeScaleOnly)
        {
            Time.timeScale = savedTimeScale;
        }
        else if (next == MeasureState.EnemyAiDisabled && currentState == MeasureState.Normal)
        {
            // Isolate enemy decision/movement work while leaving fixed-step
            // scheduling, colliders, presentation, and every transform intact.
            GameManager.Instance.DisableAI = true;
        }
        else if (next == MeasureState.Normal && currentState == MeasureState.EnemyAiDisabled)
        {
            GameManager.Instance.DisableAI = savedDisableAI;
        }
        else
        {
            Abort("Unsupported state transition " + currentState + " -> " + next + ".");
            return;
        }

        requestedState = next;
        phase = Phase.WaitingForState;
        transitionStartedAt = EditorApplication.timeSinceStartup;
    }

    private static bool StateMatches(MeasureState state, out string reason)
    {
        reason = null;
        DaggerfallUI ui = DaggerfallUI.Instance;
        GameManager gm = GameManager.Instance;
        if (ui == null || ui.UserInterfaceManager == null || ui.UserInterfaceManager.TopWindow == null)
        {
            reason = "UI stack/top window is unavailable.";
            return false;
        }
        string top = ui.UserInterfaceManager.TopWindow.GetType().Name;
        bool paused = GameManager.IsGamePaused;
        bool inputPaused = InputManager.Instance != null && InputManager.Instance.IsPaused;
        switch (state)
        {
            case MeasureState.Normal:
                if (paused || inputPaused || !Mathf.Approximately(Time.timeScale, savedTimeScale) ||
                    gm.DisableAI != savedDisableAI || top != "DaggerfallHUD" || !gm.IsPlayingGame())
                {
                    reason = "normal state mismatch: scale=" + Time.timeScale.ToString(CultureInfo.InvariantCulture) +
                        "; gamePaused=" + paused + "; inputPaused=" + inputPaused +
                        "; disableAI=" + gm.DisableAI + "; top=" + top + ".";
                    return false;
                }
                return true;
            case MeasureState.StockPause:
                if (!paused || !inputPaused || !Mathf.Approximately(Time.timeScale, 0f) ||
                    gm.DisableAI != savedDisableAI || top != "DaggerfallPauseOptionsWindow")
                {
                    reason = "stock pause mismatch: scale=" + Time.timeScale.ToString(CultureInfo.InvariantCulture) +
                        "; gamePaused=" + paused + "; inputPaused=" + inputPaused +
                        "; disableAI=" + gm.DisableAI + "; top=" + top + ".";
                    return false;
                }
                return true;
            case MeasureState.TimeScaleOnly:
                if (paused || inputPaused || !Mathf.Approximately(Time.timeScale, 0f) ||
                    gm.DisableAI != savedDisableAI || top != "DaggerfallHUD" || !gm.IsPlayingGame())
                {
                    reason = "timeScale-only mismatch: scale=" + Time.timeScale.ToString(CultureInfo.InvariantCulture) +
                        "; gamePaused=" + paused + "; inputPaused=" + inputPaused +
                        "; disableAI=" + gm.DisableAI + "; top=" + top + ".";
                    return false;
                }
                return true;
            case MeasureState.EnemyAiDisabled:
                if (paused || inputPaused || !Mathf.Approximately(Time.timeScale, savedTimeScale) ||
                    !gm.DisableAI || top != "DaggerfallHUD" || !gm.IsPlayingGame())
                {
                    reason = "AI-disabled state mismatch: scale=" + Time.timeScale.ToString(CultureInfo.InvariantCulture) +
                        "; gamePaused=" + paused + "; inputPaused=" + inputPaused +
                        "; disableAI=" + gm.DisableAI + "; top=" + top + ".";
                    return false;
                }
                return true;
            default:
                reason = "unknown state.";
                return false;
        }
    }

    private static bool TryValidateReadyControl(bool targetWayrest, out string reason)
    {
        reason = null;
        if (!EditorApplication.isPlaying || EditorApplication.isPaused)
            return Fail(out reason, "Unity is not in unpaused Play Mode.");
        if (SceneManager.GetActiveScene().path != GameScenePath)
            return Fail(out reason, "The Daggerfall gameplay scene is not active.");

        DaggerfallUnity dfu = DaggerfallUnity.Instance;
        GameManager gm = GameManager.Instance;
        SaveLoadManager save = SaveLoadManager.Instance;
        DaggerfallUI ui = DaggerfallUI.Instance;
        if (dfu == null || !dfu.IsReady || !dfu.IsPathValidated)
            return Fail(out reason, "DaggerfallUnity is not ready with a validated data path.");
        if (gm == null || !gm.IsReady || !gm.IsPlayingGame() || GameManager.IsGamePaused)
            return Fail(out reason, "GameManager/player gameplay state is not ready and unpaused.");
        if (targetWayrest && gm.DisableAI)
            return Fail(out reason, "Wayrest attribution requires the normal active-enemy AI setting before the I1 control.");
        if (gm.PlayerEntity == null || gm.PlayerEntityBehaviour == null ||
            !gm.PlayerEntityBehaviour.gameObject.activeInHierarchy || !gm.PlayerEntity.GodMode)
            return Fail(out reason, "The live player is missing/inactive or GodMode is not enabled.");
        if (save == null || !save.IsReady())
            return Fail(out reason, "SaveLoadManager is not initialized.");
        if (ui == null || ui.UserInterfaceManager == null || ui.UserInterfaceManager.TopWindow == null ||
            ui.UserInterfaceManager.TopWindow.GetType().Name != "DaggerfallHUD")
            return Fail(out reason, "The HUD is not the top UI window.");
        if (Screen.width != 640 || Screen.height != 480 ||
            gm.MainCamera == null || gm.MainCamera.pixelWidth != 640 || gm.MainCamera.pixelHeight != 480)
            return Fail(out reason, "The qualified view is not 640x480.");
        if (!Mathf.Approximately(Time.timeScale, 1f) || InputManager.Instance == null ||
            InputManager.Instance.IsPaused)
            return Fail(out reason, "Time scale or input pause state is not stock normal.");

        string ready = CodexRuntimeEvidenceValidity.GetStatus();
        if (!targetWayrest && (ready == null || !ready.StartsWith("READY;", StringComparison.Ordinal)))
            return Fail(out reason, "Solid-Wall benchmark READY state is absent: " + ready);
        string expectedSelectionMode = targetWayrest ? WayrestSelectionMode : "solid-wall-benchmark";
        string expectedSaveName = targetWayrest ? WayrestExpectedSaveName : ExpectedSaveName;
        if (SessionState.GetString(SelectionModeKey, string.Empty) != expectedSelectionMode ||
            SessionState.GetString(SaveNameKey, string.Empty) != expectedSaveName ||
            SessionState.GetString(CharacterKey, string.Empty) != ExpectedCharacterName ||
            !SessionState.GetString(SaveResultKey, string.Empty).StartsWith("PASS;", StringComparison.Ordinal))
            return Fail(out reason, "The save identity does not match the qualified Solid-Wall benchmark.");

        Transform player = gm.PlayerEntityBehaviour.transform;
        Camera camera = gm.MainCamera;
        if (!PoseMatchesAcceptedControl(targetWayrest, player.position, player.rotation, camera.transform.position,
                camera.transform.rotation))
            return Fail(out reason, "Player/camera pose does not match the authoritative saved control.");

        if (targetWayrest && !TryValidateWayrestProductionState(out wayrestReadySummary, out reason))
            return false;

        reason = null;
        return true;
    }

    private static bool TryValidateWayrestProductionState(out string summary, out string reason)
    {
        summary = null;
        reason = null;

        if (DaggerfallUnity.Settings == null || !DaggerfallUnity.Settings.EnableObjectCulling)
            return Fail(out reason, "the normal object-culling setting is not enabled.");

        CulledGameObjectManager culler = CulledGameObjectManager.Instance;
        if (culler == null)
            return Fail(out reason, "CulledGameObjectManager is unavailable.");
        CulledGameObjectManager.DiagnosticSnapshot cullerState = culler.GetDiagnosticSnapshot();
        if (!cullerState.ManagerEnabled || !cullerState.LogicallyEnabled ||
            cullerState.OwnedEnemies != 150 || cullerState.OwnedUnknown != 0)
        {
            return Fail(out reason, "mature culler state is not qualified: logicallyEnabled=" +
                cullerState.LogicallyEnabled + "; ownedEnemies=" + cullerState.OwnedEnemies +
                "; unknown=" + cullerState.OwnedUnknown + ".");
        }

        string rdb = PortableRuntimeV2RdbCombinedModelsArrayOwner.BuildDiagnosticsSummary();
        if (rdb.IndexOf("mode=ON owners=21 applied=21", StringComparison.Ordinal) < 0)
            return Fail(out reason, "ordinary RDB arrays are not the expected ON 21/21 production state: " + rdb);

        DaggerfallEnemy[] roots = UnityEngine.Object.FindObjectsOfType<DaggerfallEnemy>(true);
        int activeRoots = 0;
        int inactiveOwned = 0;
        int inactiveUnowned = 0;
        int activeOwned = 0;
        for (int i = 0; i < roots.Length; i++)
        {
            DaggerfallEnemy enemy = roots[i];
            if (!enemy)
                continue;
            bool active = enemy.gameObject.activeInHierarchy;
            bool owned = culler.IsObjectCulled(enemy.gameObject);
            if (active)
            {
                activeRoots++;
                if (owned) activeOwned++;
            }
            else if (owned)
            {
                inactiveOwned++;
            }
            else
            {
                inactiveUnowned++;
            }
        }

        if (roots.Length != 166 || activeRoots != 16 || inactiveOwned != 150 ||
            inactiveUnowned != 0 || activeOwned != 0)
        {
            return Fail(out reason, "enemy-roster control is not qualified: roots=" + roots.Length +
                "; active=" + activeRoots + "; cullerOwnedInactive=" + inactiveOwned +
                "; inactiveUnowned=" + inactiveUnowned + "; cullerOwnedActive=" + activeOwned + ".");
        }

        summary = "save=insidee/Helseth S'tham; resolution=640x480; GodMode=true; " +
            "enemyRoots=166; active=16; cullerOwnedInactive=150; " +
            "culler=logicallyEnabled:" + cullerState.LogicallyEnabled +
            ",ownedObjects:" + cullerState.OwnedObjects + ",ownedEnemies:" + cullerState.OwnedEnemies +
            ",unknown:" + cullerState.OwnedUnknown + "; " + rdb;
        return true;
    }

    private static bool ValidateFixedControlInvariants(out string reason)
    {
        reason = null;
        if (!EditorApplication.isPlaying || EditorApplication.isPaused)
            return Fail(out reason, "Unity stopped or entered Editor Pause during the runner.");
        if (SceneManager.GetActiveScene().path != GameScenePath)
            return Fail(out reason, "Active scene changed during the runner.");
        DaggerfallUnity dfu = DaggerfallUnity.Instance;
        GameManager gm = GameManager.Instance;
        SaveLoadManager save = SaveLoadManager.Instance;
        if (dfu == null || !dfu.IsReady || !dfu.IsPathValidated ||
            gm == null || !gm.IsReady || gm.PlayerEntity == null ||
            gm.PlayerEntityBehaviour == null || !gm.PlayerEntityBehaviour.gameObject.activeInHierarchy ||
            save == null || !save.IsReady() || !gm.PlayerEntity.GodMode)
            return Fail(out reason, "Gameplay/player/world/save health changed.");
        string expectedSelectionMode = wayrestRun ? WayrestSelectionMode : "solid-wall-benchmark";
        string expectedSaveName = wayrestRun ? WayrestExpectedSaveName : ExpectedSaveName;
        if (SessionState.GetString(SelectionModeKey, string.Empty) != expectedSelectionMode ||
            SessionState.GetString(SaveNameKey, string.Empty) != expectedSaveName ||
            SessionState.GetString(CharacterKey, string.Empty) != ExpectedCharacterName ||
            !SessionState.GetString(SaveResultKey, string.Empty).StartsWith("PASS;", StringComparison.Ordinal))
            return Fail(out reason, "The benchmark save identity changed.");
        if (Screen.width != 640 || Screen.height != 480 ||
            gm.MainCamera == null || gm.MainCamera.pixelWidth != 640 || gm.MainCamera.pixelHeight != 480)
            return Fail(out reason, "Game View/camera resolution changed from 640x480.");
        if (gm.PlayerEntityBehaviour.transform != controlPlayerTransform || gm.MainCamera != controlCamera)
            return Fail(out reason, "Player or camera object changed.");
        if (!PoseIsStable(controlPlayerTransform.position, controlPlayerTransform.rotation,
                controlCamera.transform.position, controlCamera.transform.rotation))
            return Fail(out reason, "Player/camera pose moved from the read-only READY fingerprint.");
        if (PortableRuntimeV2FrameWorkDiagnostics.IsRenderPerformanceOverlayVisible != savedOverlayVisible ||
            PortableRuntimeV2FrameWorkDiagnostics.AutomaticCaptureSuppressed != true ||
            PortableRuntimeV2Config.FrameWorkInstrumentationEnabled != savedInstrumentationEnabled ||
            Time.fixedDeltaTime != savedFixedDeltaTime ||
            Physics.simulationMode != savedPhysicsSimulationMode)
            return Fail(out reason, "Instrumentation, fixed-step, or physics auto-simulation state changed.");
        if (PortableRuntimeV2DaggerfallBillboardOptimization.Enabled != savedRejectedBillboardCandidateEnabled ||
            PortableRuntimeV2MobilePersonBillboardOptimization.Enabled != savedMobileBillboardCandidateEnabled ||
            PortableRuntimeV2ActorHotPathOptimizations.Enabled != savedActorHotPathEnabled)
            return Fail(out reason, "An actor/billboard optimization state changed during the measurement.");

        reason = null;
        return true;
    }

    private static bool Fail(out string reason, string message)
    {
        reason = message;
        return false;
    }

    private static bool PoseMatchesAcceptedControl(
        bool targetWayrest,
        Vector3 playerPosition, Quaternion playerRotation, Vector3 cameraPosition, Quaternion cameraRotation)
    {
        if (targetWayrest)
        {
            return Vector3.Distance(playerPosition, new Vector3(49.2f, 26.56f, 25.4f)) <= 0.025f &&
                Quaternion.Angle(playerRotation, new Quaternion(0f, 0.72897f, 0f, -0.68455f)) <= 0.12f &&
                Vector3.Distance(cameraPosition, new Vector3(49.2f, 27.46f, 25.4f)) <= 0.025f &&
                Quaternion.Angle(cameraRotation, new Quaternion(0.00956f, 0.72890f, 0.01018f, -0.68448f)) <= 0.12f;
        }

        return Vector3.Distance(playerPosition, new Vector3(81.6378f, 320.4695f, 637.6350f)) <= 0.025f &&
            Quaternion.Angle(playerRotation, Quaternion.Euler(0f, 127.6991f, 0f)) <= 0.12f &&
            Vector3.Distance(cameraPosition, new Vector3(81.6378f, 321.3695f, 637.6350f)) <= 0.025f &&
            Quaternion.Angle(cameraRotation, Quaternion.Euler(355.9998f, 127.6991f, 0f)) <= 0.12f;
    }

    private static bool PoseIsStable(
        Vector3 playerPosition, Quaternion playerRotation, Vector3 cameraPosition, Quaternion cameraRotation)
    {
        return Vector3.Distance(playerPosition, controlPlayerPosition) <= 0.01f &&
            Quaternion.Angle(playerRotation, controlPlayerRotation) <= 0.05f &&
            Vector3.Distance(cameraPosition, controlCameraPosition) <= 0.01f &&
            Quaternion.Angle(cameraRotation, controlCameraRotation) <= 0.05f;
    }

    private static PopulationManager[] FindCityPopulationManagers()
    {
        PopulationManager[] all = UnityEngine.Object.FindObjectsOfType<PopulationManager>();
        List<PopulationManager> managers = new List<PopulationManager>();
        for (int i = 0; i < all.Length; i++)
        {
            PopulationManager manager = all[i];
            if (!manager)
                continue;
            DaggerfallLocation location = manager.GetComponent<DaggerfallLocation>();
            if (location != null && string.Equals(location.Summary.RegionName, "Daggerfall",
                    StringComparison.Ordinal))
                managers.Add(manager);
        }
        managers.Sort(CompareManagers);
        return managers.ToArray();
    }

    private static int CompareManagers(PopulationManager left, PopulationManager right)
    {
        DaggerfallLocation.LocationSummary a = left.GetComponent<DaggerfallLocation>().Summary;
        DaggerfallLocation.LocationSummary b = right.GetComponent<DaggerfallLocation>().Summary;
        int c = string.Compare(a.RegionName, b.RegionName, StringComparison.Ordinal);
        if (c != 0) return c;
        c = string.Compare(a.LocationName, b.LocationName, StringComparison.Ordinal);
        if (c != 0) return c;
        c = a.MapID.CompareTo(b.MapID);
        if (c != 0) return c;
        c = a.Longitude.CompareTo(b.Longitude);
        if (c != 0) return c;
        c = a.Latitude.CompareTo(b.Latitude);
        return c != 0 ? c : left.GetInstanceID().CompareTo(right.GetInstanceID());
    }

    private static bool ValidateManagerSet(
        PopulationManager[] managers, CohortFingerprint cohort, out string reason)
    {
        if (wayrestRun)
        {
            if (managers == null || managers.Length != 0 || cohort.ManagerCount != 0 || cohort.PoolSize != 0)
            {
                reason = "the Wayrest insidee control unexpectedly contains a Daggerfall-region population manager.";
                return false;
            }
            reason = null;
            return true;
        }

        if (managers == null || managers.Length != ExpectedManagerCount ||
            cohort.ManagerCount != ExpectedManagerCount || cohort.PoolSize != ExpectedPoolSize)
        {
            reason = "expected the accepted three-manager Daggerfall-region set with a 96-slot city pool.";
            return false;
        }

        int daggerfallCities = 0;
        for (int i = 0; i < managers.Length; i++)
        {
            PopulationManager manager = managers[i];
            DaggerfallLocation location = manager ? manager.GetComponent<DaggerfallLocation>() : null;
            if (!manager || !manager.gameObject.activeInHierarchy || location == null ||
                manager.PopulationPool == null)
            {
                reason = "a Daggerfall-region manager, location, or population pool is unavailable.";
                return false;
            }
            DaggerfallLocation.LocationSummary summary = location.Summary;
            if (string.Equals(summary.LocationName, "Daggerfall", StringComparison.Ordinal))
            {
                daggerfallCities++;
                if (manager.MaxPopulation != ExpectedPoolSize ||
                    manager.PopulationPool.Count != ExpectedPoolSize)
                {
                    reason = "the Daggerfall city pool is not the expected 96 slots.";
                    return false;
                }
            }
        }
        if (daggerfallCities != 1)
        {
            reason = "the accepted manager set does not contain exactly one Daggerfall city manager.";
            return false;
        }
        reason = null;
        return true;
    }

    private static string DescribeCityManagerSet(PopulationManager[] managers)
    {
        if (managers == null || managers.Length == 0)
            return "NONE";
        StringBuilder b = new StringBuilder(256);
        for (int i = 0; i < managers.Length; i++)
        {
            PopulationManager manager = managers[i];
            if (i > 0) b.Append(" | ");
            if (!manager)
            {
                b.Append("null");
                continue;
            }
            DaggerfallLocation.LocationSummary summary = manager.GetComponent<DaggerfallLocation>().Summary;
            b.AppendFormat(CultureInfo.InvariantCulture, "{0}/{1};map={2};managerId={3};pool={4};max={5}",
                summary.RegionName, summary.LocationName, summary.MapID, manager.GetInstanceID(),
                manager.PopulationPool == null ? -1 : manager.PopulationPool.Count, manager.MaxPopulation);
        }
        return b.ToString();
    }

    private static CohortFingerprint ComputeCohortFingerprint()
    {
        CohortFingerprint result = new CohortFingerprint();
        result.FullHash = result.SemanticHash = result.RetentionHash = 14695981039346656037UL;
        PopulationManager[] managers = FindCityPopulationManagers();
        result.ManagerCount = managers.Length;
        HashAdd(ref result.FullHash, managers.Length);
        HashAdd(ref result.SemanticHash, managers.Length);
        HashAdd(ref result.RetentionHash, managers.Length);
        HashSet<int> activeIds = new HashSet<int>();

        for (int mi = 0; mi < managers.Length; mi++)
        {
            PopulationManager manager = managers[mi];
            DaggerfallLocation location = manager.GetComponent<DaggerfallLocation>();
            DaggerfallLocation.LocationSummary summary = location.Summary;
            bool isCity = string.Equals(summary.LocationName, "Daggerfall", StringComparison.Ordinal);
            List<PopulationManager.PoolItem> pool = manager.PopulationPool;
            HashAdd(ref result.FullHash, summary.RegionName);
            HashAdd(ref result.FullHash, summary.LocationName);
            HashAdd(ref result.FullHash, summary.MapID);
            HashAdd(ref result.FullHash, summary.Longitude);
            HashAdd(ref result.FullHash, summary.Latitude);
            HashAdd(ref result.FullHash, (int)summary.LocationType);
            HashAdd(ref result.FullHash, summary.BlockWidth);
            HashAdd(ref result.FullHash, summary.BlockHeight);
            HashAdd(ref result.FullHash, manager.GetInstanceID());
            HashAdd(ref result.FullHash, manager.gameObject.GetInstanceID());
            HashAdd(ref result.FullHash, manager.MaxPopulation);
            if (pool == null)
            {
                HashAdd(ref result.FullHash, -1);
                continue;
            }
            HashAdd(ref result.FullHash, pool.Count);
            result.PoolSize += pool.Count;
            for (int si = 0; si < pool.Count; si++)
            {
                PopulationManager.PoolItem item = pool[si];
                HashAdd(ref result.FullHash, si);
                HashAdd(ref result.FullHash, item.active ? 1 : 0);
                HashAdd(ref result.FullHash, item.scheduleEnable ? 1 : 0);
                HashAdd(ref result.FullHash, item.scheduleRecycle ? 1 : 0);
                if (item.active) result.ActiveFlags++;
                if (item.scheduleEnable) result.PendingEnables++;
                if (item.scheduleRecycle) result.PendingRecycles++;
                MobilePersonNPC npc = item.npc;
                if (!npc)
                {
                    HashAdd(ref result.FullHash, -1);
                    if (item.active) result.InvalidActiveSlots++;
                    continue;
                }
                HashAdd(ref result.FullHash, npc.GetInstanceID());
                HashAdd(ref result.FullHash, npc.gameObject.GetInstanceID());
                HashAdd(ref result.FullHash, npc.NameNPC);
                HashAdd(ref result.FullHash, (int)npc.Race);
                HashAdd(ref result.FullHash, (int)npc.Gender);
                HashAdd(ref result.FullHash, npc.PersonOutfitVariant);
                HashAdd(ref result.FullHash, npc.PersonFaceRecordId);
                HashAdd(ref result.FullHash, npc.IsGuard ? 1 : 0);
                MobilePersonMotor motor = npc.Motor;
                MobilePersonAsset asset = npc.Asset;
                if (!motor)
                {
                    HashAdd(ref result.FullHash, -2);
                    if (item.active) result.InvalidActiveSlots++;
                }
                else
                {
                    HashAdd(ref result.FullHash, motor.GetInstanceID());
                    HashAdd(ref result.FullHash, motor.gameObject.GetInstanceID());
                    Transform parent = motor.transform.parent;
                    HashAdd(ref result.FullHash, parent ? parent.GetInstanceID() : 0);
                    DaggerfallEntityBehaviour entity = motor.GetComponent<DaggerfallEntityBehaviour>();
                    HashAdd(ref result.FullHash, entity ? entity.GetInstanceID() : 0);
                    bool npcActive = npc.gameObject.activeInHierarchy;
                    bool motorActive = motor.gameObject.activeInHierarchy;
                    if (isCity && npcActive)
                    {
                        result.ActivePoolSlots++;
                        int goId = npc.gameObject.GetInstanceID();
                        HashAdd(ref result.SemanticHash, manager.GetInstanceID());
                        HashAdd(ref result.SemanticHash, si);
                        HashAdd(ref result.SemanticHash, npc.NameNPC);
                        HashAdd(ref result.SemanticHash, (int)npc.Race);
                        HashAdd(ref result.SemanticHash, (int)npc.Gender);
                        HashAdd(ref result.SemanticHash, npc.PersonOutfitVariant);
                        HashAdd(ref result.SemanticHash, npc.PersonFaceRecordId);
                        HashAdd(ref result.SemanticHash, npc.IsGuard ? 1 : 0);

                        HashAdd(ref result.RetentionHash, manager.GetInstanceID());
                        HashAdd(ref result.RetentionHash, si);
                        HashAdd(ref result.RetentionHash, npc.GetInstanceID());
                        HashAdd(ref result.RetentionHash, goId);
                        HashAdd(ref result.RetentionHash, motor.GetInstanceID());
                        HashAdd(ref result.RetentionHash, motor.gameObject.GetInstanceID());
                        HashAdd(ref result.RetentionHash, motor.transform.parent
                            ? motor.transform.parent.GetInstanceID() : 0);
                        HashAdd(ref result.RetentionHash, entity ? entity.GetInstanceID() : 0);
                        HashAdd(ref result.RetentionHash, asset ? asset.GetInstanceID() : 0);
                        HashAdd(ref result.RetentionHash, asset ? asset.gameObject.GetInstanceID() : 0);
                        MeshFilter filter = asset ? asset.GetComponent<MeshFilter>() : null;
                        MeshRenderer renderer = asset ? asset.GetComponent<MeshRenderer>() : null;
                        HashAdd(ref result.RetentionHash, filter ? filter.GetInstanceID() : 0);
                        HashAdd(ref result.RetentionHash, renderer ? renderer.GetInstanceID() : 0);
                        if (!asset || !item.active || !motorActive)
                            result.InvalidActiveSlots++;
                        if (activeIds.Add(goId))
                        {
                            result.ActiveObjects++;
                            if (npc.IsGuard) result.ActiveGuards++;
                        }
                        else
                        {
                            result.DuplicateActiveGameObjects++;
                        }
                    }
                }
                HashAdd(ref result.FullHash, asset ? asset.GetInstanceID() : 0);
                HashAdd(ref result.FullHash, asset ? asset.gameObject.GetInstanceID() : 0);
            }
        }
        return result;
    }

    private static ActorComposition ComputeActorComposition()
    {
        ActorComposition result = new ActorComposition();
        result.Hash = 14695981039346656037UL;
        DaggerfallEntityBehaviour[] entities =
            UnityEngine.Object.FindObjectsOfType<DaggerfallEntityBehaviour>();
        MobilePersonNPC[] people = UnityEngine.Object.FindObjectsOfType<MobilePersonNPC>();
        EnemyMotor[] enemies = UnityEngine.Object.FindObjectsOfType<EnemyMotor>();
        DaggerfallMobileUnit[] units = UnityEngine.Object.FindObjectsOfType<DaggerfallMobileUnit>();
        result.EntityBehaviours = entities.Length;
        result.MobilePeople = people.Length;
        result.EnemyMotors = enemies.Length;
        result.MobileUnits = units.Length;
        HashAdd(ref result.Hash, entities.Length);
        for (int i = 0; i < entities.Length; i++) HashAdd(ref result.Hash, entities[i] ? entities[i].GetInstanceID() : 0);
        HashAdd(ref result.Hash, people.Length);
        for (int i = 0; i < people.Length; i++) HashAdd(ref result.Hash, people[i] ? people[i].GetInstanceID() : 0);
        HashAdd(ref result.Hash, enemies.Length);
        for (int i = 0; i < enemies.Length; i++) HashAdd(ref result.Hash, enemies[i] ? enemies[i].GetInstanceID() : 0);
        HashAdd(ref result.Hash, units.Length);
        for (int i = 0; i < units.Length; i++) HashAdd(ref result.Hash, units[i] ? units[i].GetInstanceID() : 0);
        return result;
    }

    private static BillboardSnapshot ComputeBillboardSnapshot()
    {
        BillboardSnapshot result = new BillboardSnapshot();
        result.Hash = 14695981039346656037UL;
        DaggerfallBillboard[] billboards = UnityEngine.Object.FindObjectsOfType<DaggerfallBillboard>();
        result.ActiveComponentCount = billboards.Length;
        HashAdd(ref result.Hash, billboards.Length);
        for (int i = 0; i < billboards.Length; i++)
        {
            DaggerfallBillboard billboard = billboards[i];
            HashAdd(ref result.Hash, billboard ? billboard.GetInstanceID() : 0);
            bool enabled = billboard && billboard.enabled && billboard.gameObject.activeInHierarchy;
            HashAdd(ref result.Hash, enabled ? 1 : 0);
            if (enabled) result.ActiveEnabledCount++;
        }
        return result;
    }

    private static void DiscoverNativeMarkers()
    {
        List<ProfilerRecorderHandle> handles = new List<ProfilerRecorderHandle>();
        ProfilerRecorderHandle.GetAvailable(handles);
        for (int i = 0; i < handles.Count; i++)
        {
            ProfilerRecorderDescription description = ProfilerRecorderHandle.GetDescription(handles[i]);
            string fullName = description.Category.Name + "/" + description.Name;
            for (int n = 0; n < NativeMarkerNames.Length; n++)
            {
                if (string.Equals(fullName, NativeMarkerNames[n], StringComparison.Ordinal))
                {
                    availableNativeMarkers.Add(description);
                    break;
                }
            }
        }
    }

    private static void StartNativeRecorders()
    {
        StopNativeRecorders();
        for (int i = 0; i < availableNativeMarkers.Count; i++)
        {
            ProfilerRecorderDescription description = availableNativeMarkers[i];
            NativeRecorderSample sample = new NativeRecorderSample();
            sample.Description = description;
            try
            {
                sample.Recorder = ProfilerRecorder.StartNew(
                    description.Category,
                    description.Name,
                    NativeRecorderCapacity,
                    ProfilerRecorderOptions.Default);
                sample.Started = sample.Recorder.Valid;
            }
            catch (Exception ex)
            {
                sample.Started = false;
                Debug.LogWarning("[Pause differential] Native marker recorder unavailable: " +
                    description.Category.Name + "/" + description.Name + "; " + ex.GetType().Name);
            }
            nativeRecorders.Add(sample);
        }
    }

    private static string FinishNativeRecorders(out bool overflow)
    {
        overflow = false;
        StringBuilder b = new StringBuilder(1024);
        b.AppendLine("Native Unity ProfilerRecorder marker scopes; event samples may overlap and rows must not be summed.");
        for (int i = 0; i < NativeMarkerNames.Length; i++)
        {
            ProfilerRecorderDescription? found = null;
            for (int j = 0; j < availableNativeMarkers.Count; j++)
            {
                ProfilerRecorderDescription d = availableNativeMarkers[j];
                if (string.Equals(d.Category.Name + "/" + d.Name, NativeMarkerNames[i], StringComparison.Ordinal))
                {
                    found = d;
                    break;
                }
            }
            if (!found.HasValue)
            {
                b.Append(NativeMarkerNames[i]).AppendLine("=UNAVAILABLE marker was not exposed by Unity.");
                continue;
            }

            NativeRecorderSample capture = null;
            for (int j = 0; j < nativeRecorders.Count; j++)
            {
                if (nativeRecorders[j].Description.Name == found.Value.Name &&
                    nativeRecorders[j].Description.Category.Name == found.Value.Category.Name)
                {
                    capture = nativeRecorders[j];
                    break;
                }
            }
            if (capture == null || !capture.Started || !capture.Recorder.Valid)
            {
                b.Append(NativeMarkerNames[i]).AppendLine("=UNAVAILABLE recorder did not start.");
                continue;
            }

            bool wrapped = capture.Recorder.WrappedAround;
            overflow |= wrapped;
            ProfilerRecorderSample[] samples = capture.Recorder.ToArray();
            long sum = 0;
            long max = 0;
            for (int s = 0; s < samples.Length; s++)
            {
                long value = samples[s].Value;
                sum += value;
                if (value > max) max = value;
            }
            string unit = capture.Description.UnitType.ToString();
            b.AppendFormat(CultureInfo.InvariantCulture,
                "{0}=available; samples:{1}; unit:{2}; sumRaw:{3}; maxRaw:{4}; wrapped:{5}",
                NativeMarkerNames[i], samples.Length, unit, sum, max, wrapped);
            if (unit.IndexOf("Nanoseconds", StringComparison.OrdinalIgnoreCase) >= 0)
                b.AppendFormat(CultureInfo.InvariantCulture, "; summedMilliseconds:{0:0.###}", sum / 1000000.0);
            b.AppendLine();
        }
        StopNativeRecorders();
        return b.ToString();
    }

    private static void StopNativeRecorders()
    {
        for (int i = 0; i < nativeRecorders.Count; i++)
        {
            try
            {
                if (nativeRecorders[i].Recorder.Valid)
                    nativeRecorders[i].Recorder.Dispose();
            }
            catch
            {
                // Recorder disposal is best-effort during invalidation/recovery.
            }
        }
        nativeRecorders.Clear();
    }

    private static string ExtractMetricSources(string report)
    {
        StringBuilder b = new StringBuilder(512);
        string[] lines = report.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
        for (int i = 0; i < lines.Length; i++)
        {
            if (!lines[i].StartsWith("metric.", StringComparison.Ordinal))
                continue;
            int source = lines[i].IndexOf("source:", StringComparison.Ordinal);
            b.Append(lines[i].Substring(0, lines[i].IndexOf('=')));
            b.Append('=');
            b.Append(source >= 0 ? lines[i].Substring(source + "source:".Length) : "UNAVAILABLE");
            b.AppendLine();
        }
        return b.ToString();
    }

    private static double ParseFrameworkMean(string report, string prefix)
    {
        string[] lines = report.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
        for (int i = 0; i < lines.Length; i++)
        {
            if (!lines[i].StartsWith(prefix, StringComparison.Ordinal))
                continue;
            string tail = lines[i].Substring(prefix.Length);
            int end = tail.IndexOf(' ');
            double value;
            return double.TryParse(end >= 0 ? tail.Substring(0, end) : tail,
                NumberStyles.Float, CultureInfo.InvariantCulture, out value) ? value : double.NaN;
        }
        return double.NaN;
    }

    private static double ParseMetricMean(string report, string metricName)
    {
        string[] lines = report.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
        string prefix = "metric." + metricName + "=";
        for (int i = 0; i < lines.Length; i++)
        {
            if (!lines[i].StartsWith(prefix, StringComparison.Ordinal))
                continue;
            int start = lines[i].IndexOf("mean:", StringComparison.Ordinal);
            if (start < 0) return double.NaN;
            start += "mean:".Length;
            int end = start;
            while (end < lines[i].Length &&
                (char.IsDigit(lines[i][end]) || lines[i][end] == '.' ||
                 lines[i][end] == '-' || lines[i][end] == '+' || lines[i][end] == 'e' || lines[i][end] == 'E'))
                end++;
            double value;
            return double.TryParse(lines[i].Substring(start, end - start),
                NumberStyles.Float, CultureInfo.InvariantCulture, out value) ? value : double.NaN;
        }
        return double.NaN;
    }

    private static bool CohortMatches(CohortFingerprint a, CohortFingerprint b)
    {
        return a.FullHash == b.FullHash &&
            a.SemanticHash == b.SemanticHash &&
            a.RetentionHash == b.RetentionHash &&
            a.ActiveObjects == b.ActiveObjects &&
            a.ActivePoolSlots == b.ActivePoolSlots &&
            a.ActiveGuards == b.ActiveGuards &&
            a.PoolSize == b.PoolSize &&
            a.ManagerCount == b.ManagerCount &&
            a.DuplicateActiveGameObjects == b.DuplicateActiveGameObjects &&
            a.InvalidActiveSlots == b.InvalidActiveSlots;
    }

    private static bool BillboardsMatch(BillboardSnapshot a, BillboardSnapshot b)
    {
        return a.Hash == b.Hash && a.ActiveEnabledCount == b.ActiveEnabledCount &&
            a.ActiveComponentCount == b.ActiveComponentCount;
    }

    private static void CompleteRun()
    {
        phase = Phase.Complete;
        Cleanup();
        LastReport = BuildRunReport("CAPTURE_COMPLETE");
        Debug.Log("[Pause differential] MATRIX COMPLETE. Report length=" +
            LastReport.Length.ToString(CultureInfo.InvariantCulture) +
            ". Read LastReport/GetReportChunk from the Editor.");
    }

    private static void Abort(string reason)
    {
        if (!runnerActive || cleaningUp)
            return;
        failureReason = reason;
        phase = Phase.Invalid;
        Debug.LogWarning("[Pause differential] MEASUREMENT_INVALID: " + reason);
        if (PortableRuntimeV2FrameWorkDiagnostics.IsCapturing)
            PortableRuntimeV2FrameWorkDiagnostics.Cancel("pause-differential-invalid");
        if (PortableRuntimeV2MobilePersonDiagnostics.IsCollectionEnabled)
            PortableRuntimeV2MobilePersonDiagnostics.EndCollection("INVALID", 0);
        Cleanup();
        LastReport = BuildRunReport("MEASUREMENT_INVALID");
    }

    private static void Cleanup()
    {
        if (cleaningUp)
            return;
        cleaningUp = true;
        EditorApplication.update -= OnEditorUpdate;
        Application.logMessageReceived -= OnConsoleMessage;
        PopulationManager.OnMobileNPCCreate -= OnMobileNPCCreate;
        PopulationManager.OnMobileNPCEnable -= OnMobileNPCEnable;
        PopulationManager.OnMobileNPCDisable -= OnMobileNPCDisable;
        StopNativeRecorders();

        if (EditorApplication.isPlaying)
        {
            try
            {
                DaggerfallUI ui = DaggerfallUI.Instance;
                if (ui != null && ui.UserInterfaceManager != null &&
                    ui.UserInterfaceManager.TopWindow != null &&
                    ui.UserInterfaceManager.TopWindow.GetType().Name == "DaggerfallPauseOptionsWindow")
                    ui.UserInterfaceManager.PopWindow();
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[Pause differential] Pause window cleanup raised " + ex.GetType().Name + ".");
            }

            if (GameManager.IsGamePaused && GameManager.Instance != null)
            {
                try { GameManager.Instance.PauseGame(false); }
                catch (Exception ex) { Debug.LogWarning("[Pause differential] PauseGame cleanup raised " + ex.GetType().Name + "."); }
            }
            if (!GameManager.IsGamePaused)
                Time.timeScale = savedTimeScale;
            if (GameManager.Instance != null)
                GameManager.Instance.DisableAI = savedDisableAI;
        }

        PopulationManager.EditorBenchmarkHoldPopulationMembership = false;
        PortableRuntimeV2MobilePersonDiagnostics.EndActorLifecycleTracking();
        PortableRuntimeV2FrameWorkDiagnostics.AutomaticCaptureSuppressed =
            savedAutomaticCaptureSuppression;
        PortableRuntimeV2FrameWorkDiagnostics.SetRenderPerformanceOverlayVisible(savedOverlayVisible);
        PortableRuntimeV2Config.FrameWorkInstrumentationEnabled = savedInstrumentationEnabled;

        if (EditorApplication.isPlaying)
        {
            bool normalRestored = Mathf.Approximately(Time.timeScale, savedTimeScale) &&
                !GameManager.IsGamePaused &&
                GameManager.Instance != null && GameManager.Instance.DisableAI == savedDisableAI &&
                InputManager.Instance != null && !InputManager.Instance.IsPaused &&
                DaggerfallUI.Instance != null &&
                DaggerfallUI.Instance.UserInterfaceManager != null &&
                DaggerfallUI.Instance.UserInterfaceManager.TopWindow != null &&
                DaggerfallUI.Instance.UserInterfaceManager.TopWindow.GetType().Name == "DaggerfallHUD";
            if (!normalRestored)
                Debug.LogWarning("[Pause differential] Recovery ended outside normal HUD/time-scale state; inspect before continuing.");
        }

        phase = phase == Phase.Invalid ? Phase.Invalid : Phase.Complete;
        runnerActive = false;
        cleaningUp = false;
    }

    private static string BuildRunReport(string status)
    {
        StringBuilder b = new StringBuilder(32768);
        b.AppendLine(wayrestRun
            ? "WAYREST PAUSE DIFFERENTIAL — EDITOR MEASUREMENT ONLY"
            : "DAGGERFALL CITY PAUSE DIFFERENTIAL — EDITOR MEASUREMENT ONLY");
        b.Append("status=").AppendLine(status);
        b.Append("failure=").AppendLine(failureReason ?? "none");
        b.Append("Unity=").AppendLine(Application.unityVersion);
        b.Append("scene=").AppendLine(SceneManager.GetActiveScene().path);
        b.Append("saveIdentity=saveName=").Append(wayrestRun ? WayrestExpectedSaveName : ExpectedSaveName)
            .Append("; characterName=").AppendLine(ExpectedCharacterName);
        b.Append("initialReadyStatus=").AppendLine(startingReadyStatus ?? "unavailable");
        b.Append("controlPose=").AppendLine(wayrestRun ? WayrestControlPoseText : ControlPoseText);
        b.AppendLine("resolution=640x480; GodMode=true; gameplayInputSynthesized=false; playerCameraTransformsWritten=false; saveWritten=false");
        b.Append("stateRestore=Time.timeScale=").Append(savedTimeScale.ToString(CultureInfo.InvariantCulture))
            .Append("; Time.fixedDeltaTime=").Append(savedFixedDeltaTime.ToString(CultureInfo.InvariantCulture))
            .Append("; Physics.simulationMode=").Append(savedPhysicsSimulationMode)
            .Append("; GameManager.DisableAI-restored=").Append(GameManager.Instance != null && GameManager.Instance.DisableAI == savedDisableAI)
            .Append("; overlayVisible=").Append(savedOverlayVisible)
            .Append("; instrumentationEnabled=").Append(savedInstrumentationEnabled)
            .Append("; autoCaptureSuppressionRestored=").Append(savedAutomaticCaptureSuppression)
            .Append("; cohortHoldReleased=").Append(wayrestRun ? "not-used" : "true").AppendLine();
        b.Append("candidateState=rejectedDaggerfallBillboard=").Append(savedRejectedBillboardCandidateEnabled)
            .Append("; mobilePersonBillboard=").Append(savedMobileBillboardCandidateEnabled)
            .Append("; actorHotPath=").Append(savedActorHotPathEnabled).AppendLine();
        b.Append("cohort=").AppendLine(FormatCohort(heldCohort));
        b.Append("actorComposition=").AppendLine(FormatActors(heldActors));
        b.Append("heldManagerSet=").AppendLine(heldManagerSet ?? "unavailable");
        b.Append("heldBillboards=").AppendLine(string.Format(CultureInfo.InvariantCulture,
            "activeEnabled={0}; activeComponents={1}; hash=0x{2:X16}",
            heldBillboards.ActiveEnabledCount, heldBillboards.ActiveComponentCount, heldBillboards.Hash));
        b.Append("nativeMarkersDiscovered=").AppendLine(availableNativeMarkers.Count.ToString(CultureInfo.InvariantCulture));
        b.AppendLine(wayrestRun
            ? "matrix=A1,A2,A3,A4,P1,A5,T1,A6,P2,A7,T2,A8,I1; each sample=180 warmup + 600 measured frames; P uses stock pause window; T changes only Time.timeScale; I1 sets only GameManager.DisableAI=true and preserves collision/time/presentation."
            : "matrix=A1,A2,A3,A4,P1,A5,T1,A6,P2,A7,T2,A8; each sample=180 warmup + 600 measured frames; P uses stock pause window; T changes only Time.timeScale");
        b.AppendLine("counterSources=FrameWorkDiagnostics ProfilerRecorder metrics; UnityEditor.UnityStats for render/frame statistics; separate native ProfilerRecorder marker rows; MobilePersonDiagnostics Stopwatch scopes/counters.");
        b.AppendLine("scopeRule=recorder/statistic rows are separate scopes; nested MobilePerson timings overlap and must not be summed.");
        b.Append("newConsoleErrorsObserved=").AppendLine(newConsoleErrors.ToString(CultureInfo.InvariantCulture));
        for (int i = 0; i < results.Count; i++)
        {
            SampleResult r = results[i];
            b.AppendLine();
            b.Append("=== ").Append(r.Label).Append(" state=").Append(r.State)
                .Append(" validity=").Append(r.Valid ? "VALID" : "INVALID").AppendLine(" ===");
            b.Append("cohortStart=").AppendLine(r.CohortStart ?? "unavailable");
            b.Append("cohortEnd=").AppendLine(r.CohortEnd ?? "unavailable");
            b.Append("actorStart=").AppendLine(r.ActorStart ?? "unavailable");
            b.Append("actorEnd=").AppendLine(r.ActorEnd ?? "unavailable");
            b.Append("billboardCallbackContext=").AppendLine(r.BillboardLine ?? "unavailable");
            b.AppendLine(r.UnityStats ?? "UnityStats unavailable");
            b.AppendLine("--- Frame Work / ProfilerRecorder ---");
            b.AppendLine(r.Framework ?? "Frame Work report unavailable");
            b.AppendLine("--- Mobile-person source diagnostics ---");
            b.AppendLine(r.MobilePerson ?? "Mobile-person report unavailable");
            b.AppendLine("--- Native physics and fixed-loop ProfilerRecorder markers ---");
            b.AppendLine(r.NativeMarkers ?? "Native marker report unavailable");
        }
        b.AppendLine();
        b.AppendLine("classification=requires_result_analysis");
        b.AppendLine("Limits=Editor-only timing; not physical R36S evidence. DaggerfallBillboard.Update callback count is source-derived from stable enabled component membership because Unity exposes no dedicated marker. Pause options UI intentionally changes render content relative to T.");
        return b.ToString();
    }

    private static void OnMobileNPCCreate(PopulationManager.PoolItem item) { populationLifecycleEvents++; }
    private static void OnMobileNPCEnable(PopulationManager.PoolItem item) { populationLifecycleEvents++; }
    private static void OnMobileNPCDisable(PopulationManager.PoolItem item) { populationLifecycleEvents++; }

    private static void OnConsoleMessage(string condition, string stackTrace, LogType type)
    {
        if (runnerActive && !cleaningUp &&
            (type == LogType.Error || type == LogType.Exception || type == LogType.Assert))
            newConsoleErrors++;
    }

    private static string FormatCohort(CohortFingerprint f)
    {
        return string.Format(CultureInfo.InvariantCulture,
            "N={0}; managerCount={1}; pool={2}; activePoolSlots={3}; activeFlags={4}; guards={5}; " +
            "pendingEnable={6}; pendingRecycle={7}; invalid={8}; duplicates={9}; full=0x{10:X16}; " +
            "semantic=0x{11:X16}; retention=0x{12:X16}",
            f.ActiveObjects, f.ManagerCount, f.PoolSize, f.ActivePoolSlots, f.ActiveFlags, f.ActiveGuards,
            f.PendingEnables, f.PendingRecycles, f.InvalidActiveSlots, f.DuplicateActiveGameObjects,
            f.FullHash, f.SemanticHash, f.RetentionHash);
    }

    private static string FormatActors(ActorComposition a)
    {
        return string.Format(CultureInfo.InvariantCulture,
            "hash=0x{0:X16}; entityBehaviours={1}; mobilePeople={2}; enemyMotors={3}; mobileUnits={4}",
            a.Hash, a.EntityBehaviours, a.MobilePeople, a.EnemyMotors, a.MobileUnits);
    }

    private static string FormatBillboardResult(BillboardSnapshot start, BillboardSnapshot end)
    {
        return string.Format(CultureInfo.InvariantCulture,
            "source-derived enabled-component estimate: {0} x {1} = {2} callbacks; componentHashStable={3}.",
            start.ActiveEnabledCount, MeasuredFrames,
            (long)start.ActiveEnabledCount * MeasuredFrames, BillboardsMatch(start, end));
    }

    private static void HashAdd(ref ulong hash, int value)
    {
        unchecked
        {
            hash ^= (uint)value;
            hash *= 1099511628211UL;
        }
    }

    private static void HashAdd(ref ulong hash, string value)
    {
        HashAdd(ref hash, value == null ? -1 : value.Length);
        HashAdd(ref hash, value == null ? 0 : value.GetHashCode());
    }

    private static void AppendIntSummary(StringBuilder b, string label, int[] values, int count)
    {
        if (count <= 0)
        {
            b.Append(label).AppendLine("=UNAVAILABLE");
            return;
        }
        int[] sorted = new int[count];
        Array.Copy(values, sorted, count);
        Array.Sort(sorted);
        long sum = 0;
        for (int i = 0; i < count; i++) sum += sorted[i];
        b.AppendFormat(CultureInfo.InvariantCulture,
            "{0}=mean:{1:0.###};p95:{2};min:{3};max:{4}{5}",
            label, (double)sum / count,
            sorted[Math.Min(count - 1, (int)Math.Ceiling(count * 0.95) - 1)],
            sorted[0], sorted[count - 1], Environment.NewLine);
    }

    private static void AppendFloatSummary(StringBuilder b, string label, float[] values, int count)
    {
        if (count <= 0)
        {
            b.Append(label).AppendLine("=UNAVAILABLE");
            return;
        }
        float[] sorted = new float[count];
        Array.Copy(values, sorted, count);
        Array.Sort(sorted);
        double sum = 0;
        for (int i = 0; i < count; i++) sum += sorted[i];
        b.AppendFormat(CultureInfo.InvariantCulture,
            "{0}=mean:{1:0.###}ms;p95:{2:0.###}ms;min:{3:0.###}ms;max:{4:0.###}ms{5}",
            label, sum / count,
            sorted[Math.Min(count - 1, (int)Math.Ceiling(count * 0.95) - 1)],
            sorted[0], sorted[count - 1], Environment.NewLine);
    }
}
#endif
