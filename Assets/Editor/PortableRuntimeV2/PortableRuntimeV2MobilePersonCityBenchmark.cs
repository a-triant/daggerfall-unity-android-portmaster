#if UNITY_EDITOR
using System;
using System.Globalization;
using System.IO;
using System.Text;
using System.Collections.Generic;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Serialization;
using DaggerfallWorkshop.Game.Utility;
using DaggerfallWorkshop.PortableRuntimeV2;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Editor-only fixed-cohort attribution and separate normal PopulationManager capture.
/// This runner observes gameplay state and never changes player/camera transforms or input.
/// </summary>
internal static class PortableRuntimeV2MobilePersonCityBenchmark
{
    private const string BaselineMenuPath =
        "Daggerfall Tools/Portable Runtime V2/Actors/Start City Mobile NPC Attribution";
    private const string GameScenePath = "Assets/Scenes/DaggerfallUnityGame.unity";
    private const string ExpectedSaveName = "ц";
    private const string ExpectedCharacterName = "Helseth S'tham";
    private const string SaveResultKey = "Codex.DFU.LoadLatest.Result";
    private const string SelectionModeKey = "Codex.DFU.LoadLatest.SelectionMode";
    private const string SaveNameKey = "Codex.DFU.LoadLatest.SaveName";
    private const string CharacterKey = "Codex.DFU.LoadLatest.Character";
    private const int MinimumActiveMobiles = 30;
    private const int ExpectedCityPoolSize = 96;
    private const int ExpectedCityManagerCount = 3;
    private const int StableFramesRequired = 780;
    private const int WarmupFrames = 180;
    private const int FixedMeasuredFrames = 600;
    private const int HeldCohortMaximumFrames = 12000;
    private const int NormalMeasuredFrames = 1800;
    private const int NormalSettleFrames = 60;
    private const int MaximumStabilizationFrames = 30000;
    private const double MaximumRunnerSeconds = 600.0;
    private const string ControlPoseText =
        "player=(81.6378,320.4695,637.6350)/(0,127.6991,0); camera=(81.6378,321.3695,637.6350)/(355.9998,127.6991,0)";

    private enum RunPhase
    {
        Idle,
        WaitingForExistingFrameWorkCapture,
        StabilizingCohort,
        CapturingFixedCohort,
        SettlingNormalPopulation,
        CapturingNormalPopulation,
    }

    private struct CohortFingerprint
    {
        internal ulong Hash;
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

    private struct HeldCohortMember
    {
        internal PopulationManager Manager;
        internal int SlotIndex;
        internal MobilePersonNPC Npc;
        internal GameObject NpcGameObject;
        internal MobilePersonMotor Motor;
        internal GameObject MotorGameObject;
        internal Transform Parent;
        internal DaggerfallEntityBehaviour EntityBehaviour;
        internal MobilePersonAsset Asset;
        internal GameObject AssetGameObject;
        internal MeshFilter MeshFilter;
        internal MeshRenderer MeshRenderer;
        internal string Name;
        internal Races Race;
        internal Genders Gender;
        internal int Outfit;
        internal int Face;
        internal bool IsGuard;
    }

    private sealed class UnityStatsCapture
    {
        internal readonly string Label;
        internal readonly int ExpectedFrames;
        internal readonly int[] Batches;
        internal readonly int[] DrawCalls;
        internal readonly int[] SetPassCalls;
        internal readonly int[] Triangles;
        internal readonly float[] FrameTimeMilliseconds;
        internal int Count;
        internal int LastFrame = -1;

        internal UnityStatsCapture(string label, int expectedFrames)
        {
            Label = label;
            ExpectedFrames = expectedFrames;
            Batches = new int[expectedFrames];
            DrawCalls = new int[expectedFrames];
            SetPassCalls = new int[expectedFrames];
            Triangles = new int[expectedFrames];
            FrameTimeMilliseconds = new float[expectedFrames];
        }

        internal void Add(int frame)
        {
            if (Count >= ExpectedFrames)
                return;

            Batches[Count] = UnityStats.batches;
            DrawCalls[Count] = UnityStats.drawCalls;
            SetPassCalls[Count] = UnityStats.setPassCalls;
            Triangles[Count] = UnityStats.triangles;
            FrameTimeMilliseconds[Count] = UnityStats.frameTime * 1000f;
            Count++;
            LastFrame = frame;
        }
    }

    private static RunPhase phase;
    private static bool runnerActive;
    private static bool cleaningUp;
    private static bool runnerOwnsFrameWorkCapture;
    private static bool normalPopulationOnly;
    private static double runnerStartedAt;
    private static int lastProcessedFrame = -1;
    private static int stabilizationFrames;
    private static int lastStabilizationFrame = -1;
    private static int stabilizationElapsedFrames;
    private static int normalSettleFrames;
    private static int newConsoleErrors;
    private static int populationLifecycleEvents;
    private static int lastStabilityLifecycleCount;
    private static int captureLifecycleStart;
    private static int captureActorLifecycleStart;
    private static bool sawCapture;
    private static int captureMeasuredFrames;
    private static string captureReason;
    private static string captureFrameworkReport;
    private static string sourceSignature;
    private static string captureManagerSetSignature;
    private static bool savedAutomaticCaptureSuppression;
    private static bool savedInstrumentationEnabled;
    private static bool savedOverlayVisible;
    private static bool savedAcceptedActorOptimizationsEnabled;
    private static bool savedIdleOrientationCandidateEnabled;
    private static bool expectedActorOptimizationsEnabled;
    private static bool expectedIdleOrientationCandidateEnabled;
    private static bool captureActorOptimizationEnabled;
    private static bool captureIdleOrientationCandidateEnabled;
    private static Camera controlCamera;
    private static Transform controlPlayerTransform;
    private static Vector3 controlPlayerPosition;
    private static Quaternion controlPlayerRotation;
    private static Vector3 controlCameraPosition;
    private static Quaternion controlCameraRotation;
    private static PopulationManager[] cityPopulationManagers;
    private static CohortFingerprint stabilityFingerprint;
    private static ActorComposition stabilityActorComposition;
    private static CohortFingerprint captureFingerprint;
    private static ActorComposition captureActorComposition;
    private static CohortFingerprint heldCohortFingerprint;
    private static ActorComposition heldActorComposition;
    private static string heldManagerSetSignature;
    private static string heldCohortManifest;
    private static HeldCohortMember[] heldCohortMembers;
    private static int heldPopulationLifecycleStart;
    private static int heldActorLifecycleStart;
    private static readonly double[] stockBaselineFrameMeans = new double[3];
    private static double stockBaselineMean;
    private static double stockNoiseSpreadMs;
    private static double candidateIdleSourceWorkMsPerFrame;
    private static double candidateA1MeanMs;
    private static double candidateBMeanMs;
    private static double candidateA2MeanMs;
    private static double candidateGainMs;
    private static double candidateClearThresholdMs;
    private static long candidateA1IdleCalls;
    private static long candidateBIdleCalls;
    private static long candidateBFastPathCalls;
    private static long candidateA2IdleCalls;
    private static string candidateDecision;
    private static bool fixedCohortAcquired;
    private static UnityStatsCapture unityStatsCapture;
    private static int minimumObservedCityMobiles;
    private static int maximumObservedCityMobiles;
    private static int minimumObservedGlobalMobilePeople;
    private static int maximumObservedGlobalMobilePeople;
    private static int qualifyingFramesObserved;

    [MenuItem(BaselineMenuPath)]
    private static void StartBaselineAttribution()
    {
        StartRun(false);
    }

    [MenuItem(BaselineMenuPath, true)]
    private static bool ValidateStartBaselineAttribution()
    {
        return !runnerActive && EditorApplication.isPlaying;
    }

    [MenuItem("Daggerfall Tools/Portable Runtime V2/Actors/Start Normal Population Attribution")]
    private static void StartNormalPopulationAttribution()
    {
        StartRun(true);
    }

    [MenuItem("Daggerfall Tools/Portable Runtime V2/Actors/Start Normal Population Attribution", true)]
    private static bool ValidateStartNormalPopulationAttribution()
    {
        return !runnerActive && EditorApplication.isPlaying;
    }

    private static void StartRun(bool captureNormalPopulationOnly)
    {
        if (runnerActive)
        {
            Debug.LogError("[City Mobile NPC benchmark] A capture is already running.");
            return;
        }

        string reason;
        if (!TryValidateControl(out reason))
        {
            Debug.LogError("[City Mobile NPC benchmark] Refused to start: " + reason);
            return;
        }

        if (!PortableRuntimeV2Config.FrameWorkInstrumentationEnabled)
        {
            Debug.LogError("[City Mobile NPC benchmark] Frame Work instrumentation is disabled.");
            return;
        }

        if (!PortableRuntimeV2ActorHotPathOptimizations.Enabled)
        {
            Debug.LogError("[City Mobile NPC benchmark] Refused to start because an already accepted actor optimization is disabled.");
            return;
        }

        savedAutomaticCaptureSuppression = PortableRuntimeV2FrameWorkDiagnostics.AutomaticCaptureSuppressed;
        savedInstrumentationEnabled = PortableRuntimeV2Config.FrameWorkInstrumentationEnabled;
        savedOverlayVisible = PortableRuntimeV2FrameWorkDiagnostics.IsRenderPerformanceOverlayVisible;
        savedAcceptedActorOptimizationsEnabled = PortableRuntimeV2ActorHotPathOptimizations.Enabled;
        savedIdleOrientationCandidateEnabled = PortableRuntimeV2MobilePersonBillboardOptimization.Enabled;
        PortableRuntimeV2FrameWorkDiagnostics.AutomaticCaptureSuppressed = true;

        cityPopulationManagers = FindCityPopulationManagers();
        CohortFingerprint initialCohort = ComputeCohortFingerprint();
        string managerSetReason;
        if (!ValidateExpectedCityManagerSet(cityPopulationManagers, initialCohort, out managerSetReason))
        {
            cityPopulationManagers = null;
            PortableRuntimeV2FrameWorkDiagnostics.AutomaticCaptureSuppressed = savedAutomaticCaptureSuppression;
            Debug.LogError("[City Mobile NPC benchmark] Refused to start: " + managerSetReason);
            return;
        }

        if (PopulationManager.EditorBenchmarkHoldPopulationMembership)
        {
            PopulationManager.EditorBenchmarkHoldPopulationMembership = false;
            Debug.LogWarning("[City Mobile NPC benchmark] Released a leftover Editor-only population hold before stabilization.");
        }
        controlPlayerTransform = GameManager.Instance.PlayerEntityBehaviour.transform;
        controlCamera = GameManager.Instance.MainCamera;
        if (!controlPlayerTransform || !controlCamera)
        {
            cityPopulationManagers = null;
            PortableRuntimeV2FrameWorkDiagnostics.AutomaticCaptureSuppressed = savedAutomaticCaptureSuppression;
            Debug.LogError("[City Mobile NPC benchmark] Refused to start: player or main camera is missing.");
            return;
        }

        controlPlayerPosition = controlPlayerTransform.position;
        controlPlayerRotation = controlPlayerTransform.rotation;
        controlCameraPosition = controlCamera.transform.position;
        controlCameraRotation = controlCamera.transform.rotation;

        bool waitingForExistingCapture = PortableRuntimeV2FrameWorkDiagnostics.IsCapturing;
        expectedActorOptimizationsEnabled = savedAcceptedActorOptimizationsEnabled;
        if (!waitingForExistingCapture)
        {
            PortableRuntimeV2MobilePersonBillboardOptimization.Enabled = false;
            expectedIdleOrientationCandidateEnabled = false;
        }
        else
        {
            expectedIdleOrientationCandidateEnabled = savedIdleOrientationCandidateEnabled;
        }

        runnerActive = true;
        cleaningUp = false;
        runnerOwnsFrameWorkCapture = false;
        normalPopulationOnly = captureNormalPopulationOnly;
        runnerStartedAt = EditorApplication.timeSinceStartup;
        lastProcessedFrame = Time.frameCount;
        stabilizationFrames = 0;
        lastStabilizationFrame = Time.frameCount;
        stabilizationElapsedFrames = 0;
        normalSettleFrames = 0;
        newConsoleErrors = 0;
        populationLifecycleEvents = 0;
        lastStabilityLifecycleCount = 0;
        sawCapture = false;
        captureMeasuredFrames = FixedMeasuredFrames;
        sourceSignature = null;
        stockBaselineMean = 0.0;
        stockNoiseSpreadMs = 0.0;
        candidateIdleSourceWorkMsPerFrame = 0.0;
        candidateA1MeanMs = 0.0;
        candidateBMeanMs = 0.0;
        candidateA2MeanMs = 0.0;
        candidateGainMs = 0.0;
        candidateClearThresholdMs = 0.0;
        candidateA1IdleCalls = 0;
        candidateBIdleCalls = 0;
        candidateBFastPathCalls = 0;
        candidateA2IdleCalls = 0;
        candidateDecision = null;
        fixedCohortAcquired = false;
        heldCohortFingerprint = default(CohortFingerprint);
        heldActorComposition = default(ActorComposition);
        heldManagerSetSignature = null;
        heldCohortManifest = null;
        heldCohortMembers = null;
        heldPopulationLifecycleStart = 0;
        heldActorLifecycleStart = 0;
        minimumObservedCityMobiles = initialCohort.ActiveObjects;
        maximumObservedCityMobiles = initialCohort.ActiveObjects;
        qualifyingFramesObserved = 0;
        phase = PortableRuntimeV2FrameWorkDiagnostics.IsCapturing
            ? RunPhase.WaitingForExistingFrameWorkCapture
            : (normalPopulationOnly ? RunPhase.SettlingNormalPopulation : RunPhase.StabilizingCohort);
        stabilityFingerprint = initialCohort;
        stabilityActorComposition = ComputeActorComposition();
        minimumObservedGlobalMobilePeople = stabilityActorComposition.MobilePeople;
        maximumObservedGlobalMobilePeople = stabilityActorComposition.MobilePeople;
        PortableRuntimeV2MobilePersonDiagnostics.BeginActorLifecycleTracking();

        PopulationManager.OnMobileNPCCreate += OnMobileNPCCreate;
        PopulationManager.OnMobileNPCEnable += OnMobileNPCEnable;
        PopulationManager.OnMobileNPCDisable += OnMobileNPCDisable;
        Application.logMessageReceived += OnConsoleMessage;
        EditorApplication.update += OnEditorUpdate;
        EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
        AssemblyReloadEvents.beforeAssemblyReload += OnBeforeAssemblyReload;

        Debug.Log(string.Format(
            CultureInfo.InvariantCulture,
            "[City Mobile NPC benchmark] {0}; save={1}/{2}; resolution={3}x{4}; GodMode=true; managers={5}; initial city active={6}; global mobile={7}; poolActiveFlags={8}; pendingEnable={9}; pendingRecycle={10}; pool={11}; actor composition entity={12}, enemyMotor={13}, mobileUnit={14}; managerSet={15}; {16}",
            phase == RunPhase.WaitingForExistingFrameWorkCapture
                ? (normalPopulationOnly
                    ? "Waiting for the existing Frame Work capture to finish before the normal population pass"
                    : "Waiting for the existing Frame Work capture to finish before stabilization")
                : (normalPopulationOnly
                    ? "Starting the normal-ownership PopulationManager settling window"
                    : "Starting 780-frame stabilization"),
            SessionState.GetString(SaveNameKey, string.Empty),
            SessionState.GetString(CharacterKey, string.Empty),
            Screen.width,
            Screen.height,
            initialCohort.ManagerCount,
            initialCohort.ActiveObjects,
            stabilityActorComposition.MobilePeople,
            initialCohort.ActiveFlags,
            initialCohort.PendingEnables,
            initialCohort.PendingRecycles,
            initialCohort.PoolSize,
            stabilityActorComposition.EntityBehaviours,
            stabilityActorComposition.EnemyMotors,
            stabilityActorComposition.MobileUnits,
            DescribeCityManagerSet(cityPopulationManagers),
            ControlPoseText));
    }

    private static void OnEditorUpdate()
    {
        if (!runnerActive || cleaningUp || phase == RunPhase.Idle)
            return;

        if (!EditorApplication.isPlaying)
        {
            Abort("Play Mode ended during the capture.");
            return;
        }

        if (EditorApplication.timeSinceStartup - runnerStartedAt > MaximumRunnerSeconds)
        {
            Abort("Runner exceeded its wall-clock watchdog.");
            return;
        }

        int frame = Time.frameCount;
        if (frame == lastProcessedFrame)
            return;
        if (lastProcessedFrame >= 0 && frame > lastProcessedFrame + 1 &&
            (phase == RunPhase.CapturingFixedCohort || phase == RunPhase.CapturingNormalPopulation) &&
            sawCapture)
        {
            Abort("Editor update missed one or more game frames during a measured capture.");
            return;
        }
        lastProcessedFrame = frame;

        string validationReason;
        if (!TryValidateControl(out validationReason))
        {
            Abort("Control became invalid: " + validationReason);
            return;
        }

        if (newConsoleErrors != 0)
        {
            Abort("A new Unity Console error occurred during the run.");
            return;
        }

        if (fixedCohortAcquired && phase != RunPhase.SettlingNormalPopulation &&
            phase != RunPhase.CapturingNormalPopulation)
        {
            string heldCohortReason;
            if (!HeldControlEventsStillValid(out heldCohortReason))
            {
                Abort("The held city cohort or its controls changed between samples: " +
                    heldCohortReason);
                return;
            }

            if (!HeldCohortMembersStillMatch(out heldCohortReason))
            {
                Abort("The held city cohort changed during the sequence: " + heldCohortReason);
                return;
            }
        }

        switch (phase)
        {
            case RunPhase.WaitingForExistingFrameWorkCapture:
                if (!PortableRuntimeV2FrameWorkDiagnostics.IsCapturing)
                    BeginAfterExistingFrameWorkCapture();
                break;
            case RunPhase.StabilizingCohort:
                UpdateStabilization();
                break;
            case RunPhase.CapturingFixedCohort:
            case RunPhase.CapturingNormalPopulation:
                UpdateCapture();
                break;
            case RunPhase.SettlingNormalPopulation:
                normalSettleFrames++;
                if (normalSettleFrames >= NormalSettleFrames)
                    StartCapture("NORMAL_POPULATION_STOCK", NormalMeasuredFrames, RunPhase.CapturingNormalPopulation);
                break;
        }
    }

    private static void BeginAfterExistingFrameWorkCapture()
    {
        expectedActorOptimizationsEnabled = savedAcceptedActorOptimizationsEnabled;
        PortableRuntimeV2MobilePersonBillboardOptimization.Enabled = false;
        expectedIdleOrientationCandidateEnabled = false;
        PopulationManager[] managers = FindCityPopulationManagers();
        CohortFingerprint current = ComputeCohortFingerprint();
        string managerSetReason;
        if (!ValidateExpectedCityManagerSet(managers, current, out managerSetReason))
        {
            Abort("The Daggerfall manager set changed while waiting for the prior Frame Work capture: " +
                managerSetReason);
            return;
        }

        cityPopulationManagers = managers;
        if (normalPopulationOnly)
        {
            normalSettleFrames = 0;
            phase = RunPhase.SettlingNormalPopulation;
            Debug.Log("[City Mobile NPC benchmark] Existing Frame Work capture finished; beginning the independent normal-ownership PopulationManager pass.");
            return;
        }

        stabilityFingerprint = current;
        stabilityActorComposition = ComputeActorComposition();
        lastStabilityLifecycleCount = populationLifecycleEvents +
            PortableRuntimeV2MobilePersonDiagnostics.ActorLifecycleEventCount;
        stabilizationFrames = 0;
        lastStabilizationFrame = Time.frameCount;
        stabilizationElapsedFrames = 0;
        minimumObservedCityMobiles = current.ActiveObjects;
        maximumObservedCityMobiles = current.ActiveObjects;
        minimumObservedGlobalMobilePeople = stabilityActorComposition.MobilePeople;
        maximumObservedGlobalMobilePeople = stabilityActorComposition.MobilePeople;
        qualifyingFramesObserved = 0;
        phase = RunPhase.StabilizingCohort;
        Debug.Log("[City Mobile NPC benchmark] Existing Frame Work capture finished; beginning the unchanged 780-frame cohort gate.");
    }

    private static void UpdateStabilization()
    {
        int frameDelta = lastStabilizationFrame >= 0
            ? Time.frameCount - lastStabilizationFrame
            : 1;
        lastStabilizationFrame = Time.frameCount;
        if (frameDelta < 1)
            return;
        stabilizationElapsedFrames += frameDelta;
        if (stabilizationElapsedFrames > MaximumStabilizationFrames)
        {
            Abort(string.Format(
                CultureInfo.InvariantCulture,
                "No naturally occurring cohort of at least {0} active city MobilePersonNPC GameObjects stabilized within the {1}-frame watchdog; frames={2}; cityActiveRange={3}..{4}; globalMobilePeopleRange={5}..{6}; cityFramesAtOrAbove30={7}; stableFrames={8}/{9}; managers={10}; pool={11}; activeFlags={12}; pendingEnable={13}; pendingRecycle={14}.",
                MinimumActiveMobiles,
                MaximumStabilizationFrames,
                stabilizationElapsedFrames,
                minimumObservedCityMobiles,
                maximumObservedCityMobiles,
                minimumObservedGlobalMobilePeople,
                maximumObservedGlobalMobilePeople,
                qualifyingFramesObserved,
                stabilizationFrames,
                StableFramesRequired,
                stabilityFingerprint.ManagerCount,
                stabilityFingerprint.PoolSize,
                stabilityFingerprint.ActiveFlags,
                stabilityFingerprint.PendingEnables,
                stabilityFingerprint.PendingRecycles));
            return;
        }

        CohortFingerprint current = ComputeCohortFingerprint();
        ActorComposition currentActors = ComputeActorComposition();
        ObserveStabilizationCounts(current.ActiveObjects, currentActors.MobilePeople, 1);
        int lifecycleCount = populationLifecycleEvents +
            PortableRuntimeV2MobilePersonDiagnostics.ActorLifecycleEventCount;
        bool stable = current.Hash == stabilityFingerprint.Hash &&
            current.SemanticHash == stabilityFingerprint.SemanticHash &&
            current.RetentionHash == stabilityFingerprint.RetentionHash &&
            current.ActiveObjects == stabilityFingerprint.ActiveObjects &&
            current.ActivePoolSlots == stabilityFingerprint.ActivePoolSlots &&
            current.PoolSize == stabilityFingerprint.PoolSize &&
            current.ManagerCount == stabilityFingerprint.ManagerCount &&
            currentActors.Hash == stabilityActorComposition.Hash &&
            lifecycleCount == lastStabilityLifecycleCount;

        if (!stable)
        {
            stabilityFingerprint = current;
            stabilityActorComposition = currentActors;
            lastStabilityLifecycleCount = lifecycleCount;
            stabilizationFrames = 0;
            return;
        }

        if (frameDelta != 1)
        {
            // Only consecutively observed game frames qualify. Restart at the
            // current snapshot instead of crediting frames the runner missed.
            stabilityFingerprint = current;
            stabilityActorComposition = currentActors;
            lastStabilityLifecycleCount = lifecycleCount;
            stabilizationFrames = 0;
            return;
        }

        if (current.ManagerCount != ExpectedCityManagerCount ||
            current.PoolSize != ExpectedCityPoolSize ||
            current.ActiveObjects < MinimumActiveMobiles ||
            current.ActivePoolSlots != current.ActiveObjects ||
            current.DuplicateActiveGameObjects != 0 ||
            current.InvalidActiveSlots != 0)
        {
            stabilizationFrames = 0;
            return;
        }

        stabilizationFrames++;
        if (stabilizationFrames < StableFramesRequired)
            return;

        ActorComposition settledActors = ComputeActorComposition();
        if (settledActors.Hash != stabilityActorComposition.Hash)
        {
            stabilityActorComposition = settledActors;
            stabilizationFrames = 0;
            lastStabilityLifecycleCount = lifecycleCount;
            return;
        }

        PopulationManager.EditorBenchmarkHoldPopulationMembership = true;
        stabilityFingerprint = current;
        heldCohortFingerprint = current;
        heldActorComposition = settledActors;
        heldManagerSetSignature = DescribeCityManagerSet(FindCityPopulationManagers());
        heldCohortManifest = BuildActiveCohortManifest();
        heldCohortMembers = BuildHeldCohortMembers();
        if (heldCohortMembers == null ||
            heldCohortMembers.Length != heldCohortFingerprint.ActiveObjects)
        {
            Abort("The acquired active MobilePersonNPC GameObject manifest did not match the qualifying cohort count.");
            return;
        }
        heldPopulationLifecycleStart = populationLifecycleEvents;
        heldActorLifecycleStart = PortableRuntimeV2MobilePersonDiagnostics.ActorLifecycleEventCount;
        fixedCohortAcquired = true;
        Debug.Log(string.Format(
            CultureInfo.InvariantCulture,
            "[City Mobile NPC benchmark] Cohort READY after {0} consecutive event-free stable frames; managers={1}; actual city cohort N={2}; guards={3}; pool={4}; activeFlags={5}; pendingEnable={6}; pendingRecycle={7}; semanticHash=0x{8:X16}; retentionHash=0x{9:X16}; fullPoolHash=0x{10:X16}; global actor composition entity={11}, mobile={12}, enemyMotor={13}, mobileUnit={14}; membership hold=true.",
            StableFramesRequired,
            current.ManagerCount,
            current.ActiveObjects,
            current.ActiveGuards,
            current.PoolSize,
            current.ActiveFlags,
            current.PendingEnables,
            current.PendingRecycles,
            current.SemanticHash,
            current.RetentionHash,
            current.Hash,
            settledActors.EntityBehaviours,
            settledActors.MobilePeople,
            settledActors.EnemyMotors,
            settledActors.MobileUnits));
        AppendEvidence(
            "VALID",
            string.Format(
                CultureInfo.InvariantCulture,
                "cohortQualification=READY; stableFrames={0}; actualCityMobilePersonNPCGameObjectsN={1}; semanticHash=0x{2:X16}; retentionHash=0x{3:X16}; fullPoolHash=0x{4:X16}; actorCompositionHash=0x{5:X16}; actorComposition(entity={6},mobile={7},enemyMotor={8},mobileUnit={9}); managerSet={10}; heldMemberManifest={11}",
                StableFramesRequired,
                heldCohortFingerprint.ActiveObjects,
                heldCohortFingerprint.SemanticHash,
                heldCohortFingerprint.RetentionHash,
                heldCohortFingerprint.Hash,
                heldActorComposition.Hash,
                heldActorComposition.EntityBehaviours,
                heldActorComposition.MobilePeople,
                heldActorComposition.EnemyMotors,
                heldActorComposition.MobileUnits,
                heldManagerSetSignature,
                heldCohortManifest),
            string.Empty,
            string.Empty,
            string.Empty);
        StartCapture("FIXED_COHORT_STOCK_A1", FixedMeasuredFrames, RunPhase.CapturingFixedCohort);
    }

    private static void StartCapture(
        string label,
        int measuredFrames,
        RunPhase capturePhase,
        bool idleOrientationCandidateEnabled = false)
    {
        if (PortableRuntimeV2FrameWorkDiagnostics.IsCapturing)
        {
            Abort("A Frame Work capture was already active at the next sample boundary.");
            return;
        }

        if (capturePhase == RunPhase.CapturingFixedCohort)
        {
            PortableRuntimeV2MobilePersonBillboardOptimization.Enabled =
                idleOrientationCandidateEnabled;
            expectedIdleOrientationCandidateEnabled = idleOrientationCandidateEnabled;
            string heldCohortReason;
            if (!CohortStillMatchesHeldFingerprint(out heldCohortReason))
            {
                Abort("The held cohort failed validation at sample start " + label + ": " + heldCohortReason);
                return;
            }
        }
        else
        {
            PortableRuntimeV2MobilePersonBillboardOptimization.Enabled = false;
            expectedIdleOrientationCandidateEnabled = false;
        }

        captureReason = label;
        captureMeasuredFrames = measuredFrames;
        captureFrameworkReport = PortableRuntimeV2FrameWorkDiagnostics.LastReport;
        captureLifecycleStart = populationLifecycleEvents;
        captureActorLifecycleStart = PortableRuntimeV2MobilePersonDiagnostics.ActorLifecycleEventCount;
        captureFingerprint = ComputeCohortFingerprint();
        captureManagerSetSignature = DescribeCityManagerSet(FindCityPopulationManagers());
        captureActorComposition = ComputeActorComposition();
        captureActorOptimizationEnabled = PortableRuntimeV2ActorHotPathOptimizations.Enabled;
        captureIdleOrientationCandidateEnabled =
            PortableRuntimeV2MobilePersonBillboardOptimization.Enabled;
        unityStatsCapture = new UnityStatsCapture(label, measuredFrames);
        sawCapture = false;

        if (!PortableRuntimeV2FrameWorkDiagnostics.Arm(
            WarmupFrames,
            measuredFrames,
            "city-mobile-npc-" + label))
        {
            Abort("Frame Work diagnostics refused the requested capture.");
            return;
        }

        runnerOwnsFrameWorkCapture = true;
        PortableRuntimeV2MobilePersonDiagnostics.BeginCollection();
        phase = capturePhase;
        Debug.Log(string.Format(
            CultureInfo.InvariantCulture,
            "[City Mobile NPC benchmark] Capture armed: {0}; warmup={1}; measured={2}; membershipHold={3}; actorHotPathOptimization={4}; idleBillboardCandidate={5}; source=UnityEditor.UnityStats plus separate ProfilerRecorder metrics.",
            label,
            WarmupFrames,
            measuredFrames,
            PopulationManager.EditorBenchmarkHoldPopulationMembership,
            captureActorOptimizationEnabled,
            captureIdleOrientationCandidateEnabled));
    }

    private static void UpdateCapture()
    {
        bool frameworkCapturing = PortableRuntimeV2FrameWorkDiagnostics.IsCapturing;
        if (frameworkCapturing)
        {
            sawCapture = true;
            if (PortableRuntimeV2FrameWorkDiagnostics.IsMeasuring &&
                unityStatsCapture != null &&
                Time.frameCount != unityStatsCapture.LastFrame)
            {
                if (unityStatsCapture.LastFrame >= 0 &&
                    Time.frameCount != unityStatsCapture.LastFrame + 1)
                {
                    Abort("UnityStats did not provide one sample per measured game frame.");
                    return;
                }
                unityStatsCapture.Add(Time.frameCount);
            }
            return;
        }

        if (!sawCapture)
            return;

        FinishCapture();
    }

    private static void FinishCapture()
    {
        runnerOwnsFrameWorkCapture = false;
        string frameworkReport = PortableRuntimeV2FrameWorkDiagnostics.LastReport ?? string.Empty;
        bool frameworkComplete = frameworkReport.IndexOf(
                "phase=Complete reason=city-mobile-npc-" + captureReason + " timedOut=False",
                StringComparison.Ordinal) >= 0 &&
            frameworkReport.IndexOf(
                "measured=" + captureMeasuredFrames.ToString(CultureInfo.InvariantCulture) + "/" +
                    captureMeasuredFrames.ToString(CultureInfo.InvariantCulture),
                StringComparison.Ordinal) >= 0;

        bool statsComplete = unityStatsCapture != null &&
            unityStatsCapture.Count == captureMeasuredFrames;

        CohortFingerprint endCohort = ComputeCohortFingerprint();
        string endManagerSetSignature = DescribeCityManagerSet(FindCityPopulationManagers());
        ActorComposition endActors = ComputeActorComposition();
        bool endManifestMatches = phase != RunPhase.CapturingFixedCohort ||
            string.Equals(BuildActiveCohortManifest(), heldCohortManifest, StringComparison.Ordinal);
        int heldLifecycleEvents = populationLifecycleEvents - captureLifecycleStart;
        int actorLifecycleEvents = PortableRuntimeV2MobilePersonDiagnostics.ActorLifecycleEventCount -
            captureActorLifecycleStart;
        bool fixedControlStable = phase != RunPhase.CapturingFixedCohort ||
            (PopulationManager.EditorBenchmarkHoldPopulationMembership &&
             CohortFingerprintsMatch(endCohort, heldCohortFingerprint) &&
              CohortFingerprintsMatch(captureFingerprint, heldCohortFingerprint) &&
              endManifestMatches &&
             endCohort.ManagerCount == ExpectedCityManagerCount &&
             endCohort.ActiveObjects == heldCohortFingerprint.ActiveObjects &&
             endCohort.ActivePoolSlots == heldCohortFingerprint.ActiveObjects &&
             endCohort.DuplicateActiveGameObjects == 0 &&
             endCohort.InvalidActiveSlots == 0 &&
             endCohort.PoolSize == ExpectedCityPoolSize &&
             string.Equals(captureManagerSetSignature, heldManagerSetSignature, StringComparison.Ordinal) &&
             string.Equals(endManagerSetSignature, heldManagerSetSignature, StringComparison.Ordinal) &&
              endActors.Hash == heldActorComposition.Hash &&
              captureActorComposition.Hash == heldActorComposition.Hash &&
              captureActorOptimizationEnabled == expectedActorOptimizationsEnabled &&
              PortableRuntimeV2ActorHotPathOptimizations.Enabled == expectedActorOptimizationsEnabled &&
              captureIdleOrientationCandidateEnabled == expectedIdleOrientationCandidateEnabled &&
              PortableRuntimeV2MobilePersonBillboardOptimization.Enabled ==
                  expectedIdleOrientationCandidateEnabled &&
              populationLifecycleEvents == heldPopulationLifecycleStart &&
             PortableRuntimeV2MobilePersonDiagnostics.ActorLifecycleEventCount == heldActorLifecycleStart &&
             heldLifecycleEvents == 0 &&
             actorLifecycleEvents == 0);
        bool normalPopulationControlStable = phase != RunPhase.CapturingNormalPopulation ||
            (!PopulationManager.EditorBenchmarkHoldPopulationMembership &&
             captureFingerprint.ManagerCount == ExpectedCityManagerCount &&
             endCohort.ManagerCount == ExpectedCityManagerCount &&
             captureFingerprint.PoolSize == ExpectedCityPoolSize &&
             endCohort.PoolSize == ExpectedCityPoolSize &&
             string.Equals(captureManagerSetSignature, endManagerSetSignature, StringComparison.Ordinal));
        bool sampleControlStable = fixedControlStable && normalPopulationControlStable;

        if (!frameworkComplete || !statsComplete || !sampleControlStable || newConsoleErrors != 0)
        {
            string failure = string.Format(
                CultureInfo.InvariantCulture,
                "Sample {0} invalid: frameworkComplete={1}; unityStats={2}/{3}; sampleControlStable={4}; fixedControlStable={5}; normalPopulationControlStable={6}; populationEvents={7}; actorLifecycleEvents={8}; newConsoleErrors={9}.",
                captureReason,
                frameworkComplete,
                unityStatsCapture == null ? 0 : unityStatsCapture.Count,
                captureMeasuredFrames,
                sampleControlStable,
                fixedControlStable,
                normalPopulationControlStable,
                heldLifecycleEvents,
                actorLifecycleEvents,
                newConsoleErrors);
            AppendEvidence("INVALID", failure, frameworkReport, string.Empty, string.Empty);
            Abort(failure);
            return;
        }

        string attributionReport = PortableRuntimeV2MobilePersonDiagnostics.EndCollection(
            captureReason,
            captureMeasuredFrames);
        string unityStatsReport = BuildUnityStatsReport(unityStatsCapture);
        string metricSources = ExtractMetricSources(frameworkReport);
        if (string.IsNullOrEmpty(sourceSignature))
            sourceSignature = metricSources;
        else if (!string.Equals(sourceSignature, metricSources, StringComparison.Ordinal))
        {
            AppendEvidence("INVALID", "ProfilerRecorder metric source set changed between samples.",
                frameworkReport, attributionReport, unityStatsReport);
            Abort("ProfilerRecorder metric source set changed between samples.");
            return;
        }

        string evidence = string.Format(
            CultureInfo.InvariantCulture,
            "validity=VALID; sample={0}; measuredFrames={1}; warmupFrames={2}; managers={3}; heldCityCohortN={4}; globalMobilePeopleContext={5}; activePoolSlots={6}; activeGuards={7}; cityPool={8}; poolActiveFlags={9}; pendingEnable={10}; pendingRecycle={11}; fullPoolHash=0x{12:X16}; semanticHash=0x{13:X16}; retentionHash=0x{14:X16}; heldSemanticHash=0x{15:X16}; heldRetentionHash=0x{16:X16}; populationLifecycleEvents={17}; actorLifecycleEvents={18}; actorComposition(entity={19},mobile={20},enemyMotor={21},mobileUnit={22}); actorHotPathOptimization={23}; idleBillboardCandidate={24}; resolution={25}x{26}; GodMode=true; overlayVisible={27}; UnityStatsSource=UnityEditor.UnityStats; counterSources={28}; playerPose=({29})/({30}); cameraPose=({31})/({32})",
            captureReason,
            captureMeasuredFrames,
            WarmupFrames,
            endCohort.ManagerCount,
            heldCohortFingerprint.ActiveObjects,
            endActors.MobilePeople,
            endCohort.ActivePoolSlots,
            endCohort.ActiveGuards,
            endCohort.PoolSize,
            endCohort.ActiveFlags,
            endCohort.PendingEnables,
            endCohort.PendingRecycles,
            endCohort.Hash,
            endCohort.SemanticHash,
            endCohort.RetentionHash,
            heldCohortFingerprint.SemanticHash,
            heldCohortFingerprint.RetentionHash,
            heldLifecycleEvents,
            actorLifecycleEvents,
            endActors.EntityBehaviours,
            endActors.MobilePeople,
            endActors.EnemyMotors,
            endActors.MobileUnits,
            captureActorOptimizationEnabled,
            captureIdleOrientationCandidateEnabled,
            Screen.width,
            Screen.height,
            PortableRuntimeV2FrameWorkDiagnostics.IsRenderPerformanceOverlayVisible,
            metricSources,
            FormatVector(controlPlayerTransform.position),
            FormatEuler(controlPlayerTransform.rotation),
            FormatVector(controlCamera.transform.position),
            FormatEuler(controlCamera.transform.rotation));
        evidence += string.Format(
            CultureInfo.InvariantCulture,
            "; cohortMode={0}; populationOwnership={1}; managerSet={2}",
            phase == RunPhase.CapturingNormalPopulation ? "UNHELD_NORMAL_STOCK" : "HELD_FIXED_COHORT",
            phase == RunPhase.CapturingNormalPopulation ? "normal-stock" : "held-membership;spawn-recycle-lifecycle-suppressed",
            endManagerSetSignature);
        AppendEvidence("VALID", evidence, frameworkReport, attributionReport, unityStatsReport);
        Debug.Log(string.Format(
            CultureInfo.InvariantCulture,
            "[City Mobile NPC benchmark] VALID sample {0}; frames={1}; managers={2}; city cohort={3} active / {4} guards / {5} pool; global mobile people={6}; lifecycle={7}/{8}; UnityStats frames={9}; detailed evidence appended to Experiments/CityMobileNPC/city_mobile_npc_cpu_attribution.txt.",
            captureReason,
            captureMeasuredFrames,
            endCohort.ManagerCount,
            endCohort.ActiveObjects,
            endCohort.ActiveGuards,
            endCohort.PoolSize,
            endActors.MobilePeople,
            heldLifecycleEvents,
            actorLifecycleEvents,
            unityStatsCapture.Count));

        if (phase == RunPhase.CapturingFixedCohort)
            ContinueFixedCohortSequence(frameworkReport, attributionReport, unityStatsReport);
        else
        {
            FinishRun(normalPopulationOnly
                ? "The independent normal-ownership PopulationManager attribution sample completed."
                : "Both the fixed-cohort attribution and normal-ownership PopulationManager sample completed.");
        }
    }

    private static void ContinueFixedCohortSequence(
        string frameworkReport,
        string attributionReport,
        string unityStatsReport)
    {
        double frameWorkMeanMs;
        if (!TryExtractFrameWorkMeanMilliseconds(frameworkReport, out frameWorkMeanMs))
        {
            string failure = "Frame Work did not report a parseable frame.meanMs value for " + captureReason + ".";
            AppendEvidence("INVALID", failure, frameworkReport, attributionReport, unityStatsReport);
            Abort(failure);
            return;
        }

        switch (captureReason)
        {
            case "FIXED_COHORT_STOCK_A1":
                stockBaselineFrameMeans[0] = frameWorkMeanMs;
                StartCapture("FIXED_COHORT_STOCK_A2", FixedMeasuredFrames, RunPhase.CapturingFixedCohort);
                return;
            case "FIXED_COHORT_STOCK_A2":
                stockBaselineFrameMeans[1] = frameWorkMeanMs;
                StartCapture("FIXED_COHORT_STOCK_A3", FixedMeasuredFrames, RunPhase.CapturingFixedCohort);
                return;
            case "FIXED_COHORT_STOCK_A3":
            {
                stockBaselineFrameMeans[2] = frameWorkMeanMs;
                double minimum = Math.Min(stockBaselineFrameMeans[0],
                    Math.Min(stockBaselineFrameMeans[1], stockBaselineFrameMeans[2]));
                double maximum = Math.Max(stockBaselineFrameMeans[0],
                    Math.Max(stockBaselineFrameMeans[1], stockBaselineFrameMeans[2]));
                stockBaselineMean = (stockBaselineFrameMeans[0] +
                    stockBaselineFrameMeans[1] + stockBaselineFrameMeans[2]) / 3.0;
                stockNoiseSpreadMs = maximum - minimum;
                string noiseEvidence = string.Format(
                    CultureInfo.InvariantCulture,
                    "stockRepeatability=COMPLETE; metric=Frame Work frame.meanMs; actualHeldCohortN={0}; semanticHash=0x{1:X16}; retentionHash=0x{2:X16}; stockA1MeanMs={3:0.###}; stockA2MeanMs={4:0.###}; stockA3MeanMs={5:0.###}; sameCohortNoiseSpreadMs={6:0.###}; stockMeanMs={7:0.###}; acceptanceThresholdSource=this cohort only",
                    heldCohortFingerprint.ActiveObjects,
                    heldCohortFingerprint.SemanticHash,
                    heldCohortFingerprint.RetentionHash,
                    stockBaselineFrameMeans[0],
                    stockBaselineFrameMeans[1],
                    stockBaselineFrameMeans[2],
                    stockNoiseSpreadMs,
                    stockBaselineMean);
                AppendEvidence("VALID", noiseEvidence, frameworkReport, string.Empty, string.Empty);
                Debug.Log("[City Mobile NPC benchmark] Fresh stock A1/A2/A3 trio complete on the held cohort. Same-cohort Frame Work mean spread=" +
                    stockNoiseSpreadMs.ToString("0.###", CultureInfo.InvariantCulture) + " ms; starting dedicated stock attribution.");
                StartCapture("FIXED_COHORT_STOCK_ATTRIBUTION", FixedMeasuredFrames, RunPhase.CapturingFixedCohort);
                return;
            }
            case "FIXED_COHORT_STOCK_ATTRIBUTION":
            {
                candidateIdleSourceWorkMsPerFrame = PortableRuntimeV2MobilePersonDiagnostics
                    .GetTimingMillisecondsPerFrame(
                        PortableRuntimeV2MobilePersonTiming.BillboardIdleOrientation,
                        captureMeasuredFrames);
                long stockIdleCalls = PortableRuntimeV2MobilePersonDiagnostics.GetCounterValue(
                    PortableRuntimeV2MobilePersonCounter.BillboardIdleOrientationCalls);
                long stockRedundantRefreshes = PortableRuntimeV2MobilePersonDiagnostics.GetCounterValue(
                    PortableRuntimeV2MobilePersonCounter.BillboardIdleOrientationRedundantRefreshes);
                string attributionSummary = string.Format(
                    CultureInfo.InvariantCulture,
                    "fixedCohortStage=STOCK_ATTRIBUTION_COMPLETE; actualHeldCohortN={0}; semanticHash=0x{1:X16}; retentionHash=0x{2:X16}; stockNoiseSpreadMs={3:0.###}; idleOrientationMsPerFrame={4:0.###}; idleOrientationCalls={5}; stockRedundantIdleRefreshes={6}; acceptedActorHotPathOptimizationPreserved={7}; membershipHold=true",
                    heldCohortFingerprint.ActiveObjects,
                    heldCohortFingerprint.SemanticHash,
                    heldCohortFingerprint.RetentionHash,
                    stockNoiseSpreadMs,
                    candidateIdleSourceWorkMsPerFrame,
                    stockIdleCalls,
                    stockRedundantRefreshes,
                    savedAcceptedActorOptimizationsEnabled);
                AppendEvidence("VALID", attributionSummary, frameworkReport, attributionReport, unityStatsReport);

                if (stockIdleCalls == 0)
                {
                    candidateDecision = "SKIPPED_NO_IDLE_ORIENTATION_CALLS";
                    string decisionEvidence = string.Format(
                        CultureInfo.InvariantCulture,
                        "candidateDecision={0}; measuredCandidate=idle-billboard-orientation-fast-path; actualHeldCohortN={1}; semanticHash=0x{2:X16}; retentionHash=0x{3:X16}; idleOrientationMsPerFrame={4:0.###}; stockNoiseSpreadMs={5:0.###}; no candidate A/B/A run because the candidate was not exercised by the cohort",
                        candidateDecision,
                        heldCohortFingerprint.ActiveObjects,
                        heldCohortFingerprint.SemanticHash,
                        heldCohortFingerprint.RetentionHash,
                        candidateIdleSourceWorkMsPerFrame,
                        stockNoiseSpreadMs);
                    AppendEvidence("VALID", decisionEvidence, string.Empty, string.Empty, string.Empty);
                    BeginNormalPopulationPassAfterFixedBracket();
                    return;
                }

                candidateDecision = "A_B_A_IN_PROGRESS";
                Debug.Log(string.Format(
                    CultureInfo.InvariantCulture,
                    "[City Mobile NPC benchmark] Stock attribution complete on N={0}; idle billboard orientation measured {1:0.###} ms/frame against this cohort's {2:0.###} ms Frame Work repeatability spread. Starting the matched idle-only candidate A/B/A.",
                    heldCohortFingerprint.ActiveObjects,
                    candidateIdleSourceWorkMsPerFrame,
                    stockNoiseSpreadMs));
                StartCapture(
                    "FIXED_COHORT_IDLE_ORIENTATION_A1",
                    FixedMeasuredFrames,
                    RunPhase.CapturingFixedCohort,
                    false);
                return;
            }
            case "FIXED_COHORT_IDLE_ORIENTATION_A1":
                candidateA1MeanMs = frameWorkMeanMs;
                candidateA1IdleCalls = PortableRuntimeV2MobilePersonDiagnostics.GetCounterValue(
                    PortableRuntimeV2MobilePersonCounter.BillboardIdleOrientationCalls);
                StartCapture(
                    "FIXED_COHORT_IDLE_ORIENTATION_B",
                    FixedMeasuredFrames,
                    RunPhase.CapturingFixedCohort,
                    true);
                return;
            case "FIXED_COHORT_IDLE_ORIENTATION_B":
                candidateBMeanMs = frameWorkMeanMs;
                candidateBIdleCalls = PortableRuntimeV2MobilePersonDiagnostics.GetCounterValue(
                    PortableRuntimeV2MobilePersonCounter.BillboardIdleOrientationCalls);
                candidateBFastPathCalls = PortableRuntimeV2MobilePersonDiagnostics.GetCounterValue(
                    PortableRuntimeV2MobilePersonCounter.BillboardIdleOrientationFastPathCalls);
                StartCapture(
                    "FIXED_COHORT_IDLE_ORIENTATION_A2",
                    FixedMeasuredFrames,
                    RunPhase.CapturingFixedCohort,
                    false);
                return;
            case "FIXED_COHORT_IDLE_ORIENTATION_A2":
            {
                candidateA2MeanMs = frameWorkMeanMs;
                candidateA2IdleCalls = PortableRuntimeV2MobilePersonDiagnostics.GetCounterValue(
                    PortableRuntimeV2MobilePersonCounter.BillboardIdleOrientationCalls);

                double stockIdleAverageCallsPerFrame =
                    (candidateA1IdleCalls + candidateA2IdleCalls) / (2.0 * captureMeasuredFrames);
                double candidateIdleCallsPerFrame = candidateBIdleCalls / (double)captureMeasuredFrames;
                double allowedIdleCallDeltaPerFrame = Math.Max(1.0, stockIdleAverageCallsPerFrame * 0.10);
                bool idleActivityMatched = Math.Abs(
                    candidateIdleCallsPerFrame - stockIdleAverageCallsPerFrame) <= allowedIdleCallDeltaPerFrame;
                double candidateARepeatSpreadMs = Math.Abs(candidateA1MeanMs - candidateA2MeanMs);
                double repeatToleranceMs = Math.Max(stockNoiseSpreadMs, 0.01);
                double candidateAMeanMs = (candidateA1MeanMs + candidateA2MeanMs) / 2.0;
                candidateGainMs = candidateAMeanMs - candidateBMeanMs;
                candidateClearThresholdMs = Math.Max(2.0 * stockNoiseSpreadMs, 0.01);
                bool candidateARestoredStock = Math.Abs(candidateAMeanMs - stockBaselineMean) <= repeatToleranceMs;
                bool candidateRepeats = candidateARepeatSpreadMs <= repeatToleranceMs;
                bool candidateFastPathObserved = candidateBFastPathCalls > 0 &&
                    candidateBFastPathCalls >= candidateBIdleCalls * 0.99;
                bool candidateMeasuredClearGain = candidateGainMs > candidateClearThresholdMs;
                bool candidateCanBePromotedInSource = idleActivityMatched &&
                    candidateARestoredStock && candidateRepeats && candidateFastPathObserved &&
                    candidateMeasuredClearGain;

                candidateDecision = candidateCanBePromotedInSource
                    ? "MEASURED_CLEAR_EDITOR_GAIN_CORRECTNESS_REVIEW_REQUIRED"
                    : "NOT_PROMOTED_MATCHED_BRACKET_DID_NOT_CLEAR_ALL_GATES";
                string bracketEvidence = string.Format(
                    CultureInfo.InvariantCulture,
                    "candidateBracket={0}; candidate=idle-billboard-orientation-fast-path; actualHeldCohortN={1}; semanticHash=0x{2:X16}; retentionHash=0x{3:X16}; stockRepeatabilitySpreadMs={4:0.###}; stockMeanMs={5:0.###}; sourceIdleOrientationMsPerFrame={6:0.###}; A1Ms={7:0.###}; BMs={8:0.###}; A2Ms={9:0.###}; candidateAMeanMs={10:0.###}; gainMs={11:0.###}; clearGainThresholdMs={12:0.###}; candidateARepeatSpreadMs={13:0.###}; candidateARestorationDeltaMs={14:0.###}; repeatToleranceMs={15:0.###}; stockIdleCallsA1={16}; candidateIdleCallsB={17}; candidateFastPathCallsB={18}; stockIdleCallsA2={19}; idleActivityMatched={20}; fastPathObserved={21}; restoresStock={22}; A_repeatable={23}; clearsThreshold={24}; sameCohortAndNoLifecycleEvents=true; promotionRequiresFocusedTests=true",
                    candidateDecision,
                    heldCohortFingerprint.ActiveObjects,
                    heldCohortFingerprint.SemanticHash,
                    heldCohortFingerprint.RetentionHash,
                    stockNoiseSpreadMs,
                    stockBaselineMean,
                    candidateIdleSourceWorkMsPerFrame,
                    candidateA1MeanMs,
                    candidateBMeanMs,
                    candidateA2MeanMs,
                    candidateAMeanMs,
                    candidateGainMs,
                    candidateClearThresholdMs,
                    candidateARepeatSpreadMs,
                    Math.Abs(candidateAMeanMs - stockBaselineMean),
                    repeatToleranceMs,
                    candidateA1IdleCalls,
                    candidateBIdleCalls,
                    candidateBFastPathCalls,
                    candidateA2IdleCalls,
                    idleActivityMatched,
                    candidateFastPathObserved,
                    candidateARestoredStock,
                    candidateRepeats,
                    candidateMeasuredClearGain);
                AppendEvidence("VALID", bracketEvidence, frameworkReport, attributionReport, unityStatsReport);
                Debug.Log("[City Mobile NPC benchmark] Matched idle-billboard candidate bracket completed: " +
                    bracketEvidence);
                BeginNormalPopulationPassAfterFixedBracket();
                return;
            }
            default:
                Abort("Unexpected fixed-cohort sample completed: " + captureReason + ".");
                return;
        }
    }

    private static void BeginNormalPopulationPassAfterFixedBracket()
    {
        string heldCohortReason;
        if (!CohortStillMatchesHeldFingerprint(out heldCohortReason))
        {
            Abort("The held cohort failed its final fixed-bracket validation before normal PopulationManager measurement: " +
                heldCohortReason);
            return;
        }

        PortableRuntimeV2MobilePersonBillboardOptimization.Enabled = false;
        expectedIdleOrientationCandidateEnabled = false;
        PopulationManager.EditorBenchmarkHoldPopulationMembership = false;
        normalSettleFrames = 0;
        phase = RunPhase.SettlingNormalPopulation;
        Debug.Log("[City Mobile NPC benchmark] Fixed-cohort samples are complete. Released the exact membership hold and started the separate normal-ownership PopulationManager settling window.");
    }

    private static void FinishRun(string message)
    {
        Cleanup();
        Debug.Log("[City Mobile NPC benchmark] COMPLETE; " + message);
    }

    private static void Abort(string reason)
    {
        if (!runnerActive || cleaningUp)
            return;

        cleaningUp = true;
        try
        {
            if (runnerOwnsFrameWorkCapture && PortableRuntimeV2FrameWorkDiagnostics.IsCapturing)
                PortableRuntimeV2FrameWorkDiagnostics.Cancel("city-mobile-npc-abort");
            runnerOwnsFrameWorkCapture = false;
            if (PortableRuntimeV2MobilePersonDiagnostics.IsCollectionEnabled)
                PortableRuntimeV2MobilePersonDiagnostics.EndCollection("ABORTED", 0);
            AppendEvidence("ABORTED", reason, captureFrameworkReport ?? string.Empty,
                string.Empty, string.Empty);
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
        }
        finally
        {
            Cleanup();
        }

        Debug.LogError("[City Mobile NPC benchmark] ABORTED and restored: " + reason);
    }

    private static void Cleanup()
    {
        if (!runnerActive && !cleaningUp)
            return;

        PopulationManager.OnMobileNPCCreate -= OnMobileNPCCreate;
        PopulationManager.OnMobileNPCEnable -= OnMobileNPCEnable;
        PopulationManager.OnMobileNPCDisable -= OnMobileNPCDisable;
        Application.logMessageReceived -= OnConsoleMessage;
        EditorApplication.update -= OnEditorUpdate;
        EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
        AssemblyReloadEvents.beforeAssemblyReload -= OnBeforeAssemblyReload;
        PortableRuntimeV2MobilePersonDiagnostics.EndActorLifecycleTracking();

        PopulationManager.EditorBenchmarkHoldPopulationMembership = false;
        PortableRuntimeV2FrameWorkDiagnostics.AutomaticCaptureSuppressed = savedAutomaticCaptureSuppression;
        PortableRuntimeV2FrameWorkDiagnostics.SetRenderPerformanceOverlayVisible(savedOverlayVisible);
        PortableRuntimeV2Config.FrameWorkInstrumentationEnabled = savedInstrumentationEnabled;
        PortableRuntimeV2ActorHotPathOptimizations.Enabled = savedAcceptedActorOptimizationsEnabled;
        PortableRuntimeV2MobilePersonBillboardOptimization.Enabled = savedIdleOrientationCandidateEnabled;

        phase = RunPhase.Idle;
        runnerActive = false;
        cleaningUp = false;
        cityPopulationManagers = null;
        heldCohortMembers = null;
        heldCohortManifest = null;
        heldManagerSetSignature = null;
        normalPopulationOnly = false;
        controlCamera = null;
        controlPlayerTransform = null;
        unityStatsCapture = null;
    }

    private static PopulationManager[] FindCityPopulationManagers()
    {
        PopulationManager[] managers = UnityEngine.Object.FindObjectsOfType<PopulationManager>();
        List<PopulationManager> cityManagers = new List<PopulationManager>();
        for (int i = 0; i < managers.Length; i++)
        {
            PopulationManager manager = managers[i];
            if (manager == null)
                continue;

            DaggerfallLocation location = manager.GetComponent<DaggerfallLocation>();
            if (location == null ||
                !string.Equals(location.Summary.RegionName, "Daggerfall", StringComparison.Ordinal))
                continue;

            cityManagers.Add(manager);
        }

        cityManagers.Sort(CompareCityPopulationManagers);
        return cityManagers.ToArray();
    }

    private static string DescribeCityManagerSet(PopulationManager[] managers)
    {
        if (managers == null || managers.Length == 0)
            return "NONE";

        StringBuilder description = new StringBuilder();
        for (int i = 0; i < managers.Length; i++)
        {
            PopulationManager manager = managers[i];
            if (i > 0)
                description.Append(" | ");
            if (manager == null)
            {
                description.Append("null");
                continue;
            }

            DaggerfallLocation location = manager.GetComponent<DaggerfallLocation>();
            DaggerfallLocation.LocationSummary summary = location != null
                ? location.Summary
                : default(DaggerfallLocation.LocationSummary);
            description.AppendFormat(
                CultureInfo.InvariantCulture,
                "{0}/{1};map={2};managerId={3};pool={4};max={5}",
                summary.RegionName,
                summary.LocationName,
                summary.MapID,
                manager.GetInstanceID(),
                manager.PopulationPool == null ? -1 : manager.PopulationPool.Count,
                manager.MaxPopulation);
        }
        return description.ToString();
    }

    private static int CompareCityPopulationManagers(PopulationManager left, PopulationManager right)
    {
        DaggerfallLocation.LocationSummary leftSummary = left.GetComponent<DaggerfallLocation>().Summary;
        DaggerfallLocation.LocationSummary rightSummary = right.GetComponent<DaggerfallLocation>().Summary;
        int comparison = string.Compare(leftSummary.RegionName, rightSummary.RegionName, StringComparison.Ordinal);
        if (comparison != 0)
            return comparison;

        comparison = string.Compare(leftSummary.LocationName, rightSummary.LocationName, StringComparison.Ordinal);
        if (comparison != 0)
            return comparison;

        comparison = leftSummary.MapID.CompareTo(rightSummary.MapID);
        if (comparison != 0)
            return comparison;

        comparison = leftSummary.Longitude.CompareTo(rightSummary.Longitude);
        if (comparison != 0)
            return comparison;

        comparison = leftSummary.Latitude.CompareTo(rightSummary.Latitude);
        return comparison != 0 ? comparison : left.GetInstanceID().CompareTo(right.GetInstanceID());
    }

    private static bool ValidateExpectedCityManagerSet(
        PopulationManager[] managers,
        CohortFingerprint cohort,
        out string reason)
    {
        if (managers == null || managers.Length != ExpectedCityManagerCount ||
            cohort.ManagerCount != ExpectedCityManagerCount)
        {
            reason = string.Format(
                CultureInfo.InvariantCulture,
                "expected the accepted {0}-manager Daggerfall-region set; observed {1} managers.",
                ExpectedCityManagerCount,
                cohort.ManagerCount);
            return false;
        }

        bool foundDaggerfallCity = false;
        int daggerfallCityManagerCount = 0;
        for (int i = 0; i < managers.Length; i++)
        {
            PopulationManager manager = managers[i];
            DaggerfallLocation location = manager ? manager.GetComponent<DaggerfallLocation>() : null;
            if (location == null || !manager.gameObject.activeInHierarchy || manager.PopulationPool == null)
            {
                reason = "a Daggerfall-region PopulationManager or pool is missing/inactive.";
                return false;
            }

            DaggerfallLocation.LocationSummary summary = location.Summary;
            if (string.Equals(summary.LocationName, "Daggerfall", StringComparison.Ordinal))
            {
                foundDaggerfallCity = true;
                daggerfallCityManagerCount++;
                if (manager.MaxPopulation != ExpectedCityPoolSize ||
                    manager.PopulationPool.Count != ExpectedCityPoolSize)
                {
                    reason = string.Format(
                        CultureInfo.InvariantCulture,
                        "the Daggerfall city manager is not the expected {0}-slot pool (max={1}, pool={2}).",
                        ExpectedCityPoolSize,
                        manager.MaxPopulation,
                        manager.PopulationPool.Count);
                    return false;
                }
            }
        }

        if (!foundDaggerfallCity)
        {
            reason = "the qualified Daggerfall city manager is absent from the accepted manager set.";
            return false;
        }

        if (daggerfallCityManagerCount != 1)
        {
            reason = "the accepted manager set does not contain exactly one Daggerfall city manager.";
            return false;
        }

        if (cohort.PoolSize != ExpectedCityPoolSize)
        {
            reason = string.Format(
                CultureInfo.InvariantCulture,
                "expected {0} total pool slots across the accepted manager set; observed {1}.",
                ExpectedCityPoolSize,
                cohort.PoolSize);
            return false;
        }

        reason = null;
        return true;
    }

    private static CohortFingerprint ComputeCohortFingerprint()
    {
        CohortFingerprint result = new CohortFingerprint();
        result.Hash = 14695981039346656037UL;
        result.SemanticHash = 14695981039346656037UL;
        result.RetentionHash = 14695981039346656037UL;
        PopulationManager[] managers = FindCityPopulationManagers();
        result.ManagerCount = managers.Length;
        HashAdd(ref result.Hash, managers.Length);
        HashAdd(ref result.SemanticHash, managers.Length);
        HashAdd(ref result.RetentionHash, managers.Length);
        HashSet<int> activeGameObjectIds = new HashSet<int>();

        for (int managerIndex = 0; managerIndex < managers.Length; managerIndex++)
        {
            PopulationManager manager = managers[managerIndex];
            DaggerfallLocation location = manager.GetComponent<DaggerfallLocation>();
            DaggerfallLocation.LocationSummary summary = location.Summary;
            bool isQualifiedDaggerfallCity =
                string.Equals(summary.LocationName, "Daggerfall", StringComparison.Ordinal);
            List<PopulationManager.PoolItem> pool = manager.PopulationPool;

            HashAdd(ref result.Hash, summary.RegionName);
            HashAdd(ref result.Hash, summary.LocationName);
            HashAdd(ref result.Hash, summary.MapID);
            HashAdd(ref result.Hash, summary.Longitude);
            HashAdd(ref result.Hash, summary.Latitude);
            HashAdd(ref result.Hash, (int)summary.LocationType);
            HashAdd(ref result.Hash, summary.BlockWidth);
            HashAdd(ref result.Hash, summary.BlockHeight);
            HashAdd(ref result.Hash, manager.GetInstanceID());
            HashAdd(ref result.Hash, manager.gameObject.GetInstanceID());
            HashAdd(ref result.Hash, manager.MaxPopulation);
            if (pool == null)
            {
                HashAdd(ref result.Hash, -1);
                continue;
            }

            HashAdd(ref result.Hash, pool.Count);
            result.PoolSize += pool.Count;
            for (int slotIndex = 0; slotIndex < pool.Count; slotIndex++)
            {
                PopulationManager.PoolItem item = pool[slotIndex];
                HashAdd(ref result.Hash, slotIndex);
                HashAdd(ref result.Hash, item.active ? 1 : 0);
                HashAdd(ref result.Hash, item.scheduleEnable ? 1 : 0);
                HashAdd(ref result.Hash, item.scheduleRecycle ? 1 : 0);
                if (item.active)
                    result.ActiveFlags++;
                if (item.scheduleEnable)
                    result.PendingEnables++;
                if (item.scheduleRecycle)
                    result.PendingRecycles++;

                MobilePersonNPC npc = item.npc;
                if (npc == null)
                {
                    HashAdd(ref result.Hash, -1);
                    if (item.active)
                        result.InvalidActiveSlots++;
                    continue;
                }

                HashAdd(ref result.Hash, npc.GetInstanceID());
                HashAdd(ref result.Hash, npc.gameObject.GetInstanceID());
                HashAdd(ref result.Hash, npc.NameNPC);
                HashAdd(ref result.Hash, (int)npc.Race);
                HashAdd(ref result.Hash, (int)npc.Gender);
                HashAdd(ref result.Hash, npc.PersonOutfitVariant);
                HashAdd(ref result.Hash, npc.PersonFaceRecordId);
                HashAdd(ref result.Hash, npc.IsGuard ? 1 : 0);

                MobilePersonMotor motor = npc.Motor;
                MobilePersonAsset asset = npc.Asset;
                if (motor == null)
                {
                    HashAdd(ref result.Hash, -2);
                    if (item.active)
                        result.InvalidActiveSlots++;
                }
                else
                {
                    HashAdd(ref result.Hash, motor.GetInstanceID());
                    HashAdd(ref result.Hash, motor.gameObject.GetInstanceID());
                    Transform parent = motor.transform.parent;
                    HashAdd(ref result.Hash, parent ? parent.GetInstanceID() : 0);
                    DaggerfallEntityBehaviour entityBehaviour = motor.GetComponent<DaggerfallEntityBehaviour>();
                    HashAdd(ref result.Hash, entityBehaviour ? entityBehaviour.GetInstanceID() : 0);
                    bool npcGameObjectActive = npc.gameObject.activeInHierarchy;
                    bool motorGameObjectActive = motor.gameObject.activeInHierarchy;
                    if (isQualifiedDaggerfallCity && npcGameObjectActive)
                    {
                        result.ActivePoolSlots++;
                        int gameObjectId = npc.gameObject.GetInstanceID();
                        HashAdd(ref result.SemanticHash, manager.GetInstanceID());
                        HashAdd(ref result.SemanticHash, slotIndex);
                        HashAdd(ref result.SemanticHash, npc.NameNPC);
                        HashAdd(ref result.SemanticHash, (int)npc.Race);
                        HashAdd(ref result.SemanticHash, (int)npc.Gender);
                        HashAdd(ref result.SemanticHash, npc.PersonOutfitVariant);
                        HashAdd(ref result.SemanticHash, npc.PersonFaceRecordId);
                        HashAdd(ref result.SemanticHash, npc.IsGuard ? 1 : 0);

                        HashAdd(ref result.RetentionHash, manager.GetInstanceID());
                        HashAdd(ref result.RetentionHash, slotIndex);
                        HashAdd(ref result.RetentionHash, npc.GetInstanceID());
                        HashAdd(ref result.RetentionHash, gameObjectId);
                        HashAdd(ref result.RetentionHash, motor.GetInstanceID());
                        HashAdd(ref result.RetentionHash, motor.gameObject.GetInstanceID());
                        HashAdd(ref result.RetentionHash, motor.transform.parent
                            ? motor.transform.parent.GetInstanceID()
                            : 0);
                        HashAdd(ref result.RetentionHash, entityBehaviour
                            ? entityBehaviour.GetInstanceID()
                            : 0);
                        HashAdd(ref result.RetentionHash, asset ? asset.GetInstanceID() : 0);
                        HashAdd(ref result.RetentionHash, asset ? asset.gameObject.GetInstanceID() : 0);
                        MeshFilter meshFilter = asset ? asset.GetComponent<MeshFilter>() : null;
                        MeshRenderer meshRenderer = asset ? asset.GetComponent<MeshRenderer>() : null;
                        HashAdd(ref result.RetentionHash, meshFilter ? meshFilter.GetInstanceID() : 0);
                        HashAdd(ref result.RetentionHash, meshRenderer ? meshRenderer.GetInstanceID() : 0);
                        if (!asset)
                            result.InvalidActiveSlots++;
                        if (!item.active)
                            result.InvalidActiveSlots++;
                        if (!motorGameObjectActive)
                            result.InvalidActiveSlots++;

                        if (activeGameObjectIds.Add(gameObjectId))
                        {
                            result.ActiveObjects++;
                            if (npc.IsGuard)
                                result.ActiveGuards++;
                        }
                        else
                        {
                            result.DuplicateActiveGameObjects++;
                        }
                    }
                }

                HashAdd(ref result.Hash, asset ? asset.GetInstanceID() : 0);
                HashAdd(ref result.Hash, asset ? asset.gameObject.GetInstanceID() : 0);
            }
        }

        return result;
    }

    private static void ObserveStabilizationCounts(int cityMobiles, int globalMobilePeople, int frameDelta)
    {
        if (cityMobiles < minimumObservedCityMobiles)
            minimumObservedCityMobiles = cityMobiles;
        if (cityMobiles > maximumObservedCityMobiles)
            maximumObservedCityMobiles = cityMobiles;
        if (globalMobilePeople < minimumObservedGlobalMobilePeople)
            minimumObservedGlobalMobilePeople = globalMobilePeople;
        if (globalMobilePeople > maximumObservedGlobalMobilePeople)
            maximumObservedGlobalMobilePeople = globalMobilePeople;
        if (cityMobiles >= MinimumActiveMobiles)
            qualifyingFramesObserved += frameDelta;
    }

    private static bool CohortFingerprintsMatch(CohortFingerprint left, CohortFingerprint right)
    {
        return left.Hash == right.Hash &&
            left.SemanticHash == right.SemanticHash &&
            left.RetentionHash == right.RetentionHash &&
            left.ActiveObjects == right.ActiveObjects &&
            left.ActivePoolSlots == right.ActivePoolSlots &&
            left.ActiveGuards == right.ActiveGuards &&
            left.PoolSize == right.PoolSize &&
            left.ManagerCount == right.ManagerCount &&
            left.DuplicateActiveGameObjects == right.DuplicateActiveGameObjects &&
            left.InvalidActiveSlots == right.InvalidActiveSlots;
    }

    private static bool CohortStillMatchesHeldFingerprint(out string reason)
    {
        if (!HeldControlEventsStillValid(out reason))
            return false;

        if (!HeldCohortMembersStillMatch(out reason))
            return false;

        CohortFingerprint currentCohort = ComputeCohortFingerprint();
        if (!CohortFingerprintsMatch(currentCohort, heldCohortFingerprint))
        {
            reason = string.Format(
                CultureInfo.InvariantCulture,
                "city cohort changed: N={0} expected={1}, semanticHash=0x{2:X16} expected=0x{3:X16}, retentionHash=0x{4:X16} expected=0x{5:X16}.",
                currentCohort.ActiveObjects,
                heldCohortFingerprint.ActiveObjects,
                currentCohort.SemanticHash,
                heldCohortFingerprint.SemanticHash,
                currentCohort.RetentionHash,
                heldCohortFingerprint.RetentionHash);
            return false;
        }

        string currentManifest = BuildActiveCohortManifest();
        if (!string.Equals(currentManifest, heldCohortManifest, StringComparison.Ordinal))
        {
            reason = "the active semantic/retention member manifest differs from the pinned cohort manifest.";
            return false;
        }

        string managerSet = DescribeCityManagerSet(FindCityPopulationManagers());
        if (!string.Equals(managerSet, heldManagerSetSignature, StringComparison.Ordinal))
        {
            reason = "the Daggerfall manager set changed during the held-cohort sequence.";
            return false;
        }

        ActorComposition currentActors = ComputeActorComposition();
        if (currentActors.Hash != heldActorComposition.Hash)
        {
            reason = "global actor composition changed during the held-cohort sequence.";
            return false;
        }

        reason = null;
        return true;
    }

    private static bool HeldControlEventsStillValid(out string reason)
    {
        if (!PopulationManager.EditorBenchmarkHoldPopulationMembership)
        {
            reason = "the Editor-only membership hold expired or was released.";
            return false;
        }

        if (populationLifecycleEvents != heldPopulationLifecycleStart ||
            PortableRuntimeV2MobilePersonDiagnostics.ActorLifecycleEventCount != heldActorLifecycleStart)
        {
            reason = "a spawn/create, enable, recycle/deactivate, or actor lifecycle event occurred after cohort hold began.";
            return false;
        }

        if (PortableRuntimeV2ActorHotPathOptimizations.Enabled != expectedActorOptimizationsEnabled)
        {
            reason = "the actor hot-path optimization state changed outside the active A/B/A step.";
            return false;
        }

        if (PortableRuntimeV2MobilePersonBillboardOptimization.Enabled !=
            expectedIdleOrientationCandidateEnabled)
        {
            reason = "the independent idle-billboard candidate switch changed outside its matched A/B/A step.";
            return false;
        }

        reason = null;
        return true;
    }

    private static string BuildActiveCohortManifest()
    {
        StringBuilder manifest = new StringBuilder(heldCohortFingerprint.ActiveObjects * 180);
        PopulationManager[] managers = FindCityPopulationManagers();
        for (int managerIndex = 0; managerIndex < managers.Length; managerIndex++)
        {
            PopulationManager manager = managers[managerIndex];
            List<PopulationManager.PoolItem> pool = manager.PopulationPool;
            if (pool == null)
                continue;

            DaggerfallLocation location = manager.GetComponent<DaggerfallLocation>();
            string locationName = location != null ? location.Summary.LocationName : "unknown";
            if (!string.Equals(locationName, "Daggerfall", StringComparison.Ordinal))
                continue;
            for (int slotIndex = 0; slotIndex < pool.Count; slotIndex++)
            {
                PopulationManager.PoolItem item = pool[slotIndex];
                MobilePersonNPC npc = item.npc;
                MobilePersonMotor motor = npc != null ? npc.Motor : null;
                if (npc == null || !npc.gameObject.activeInHierarchy ||
                    motor == null || !motor.gameObject.activeInHierarchy)
                    continue;

                MobilePersonAsset asset = npc.Asset;
                DaggerfallEntityBehaviour entityBehaviour = motor.GetComponent<DaggerfallEntityBehaviour>();
                MeshFilter meshFilter = asset ? asset.GetComponent<MeshFilter>() : null;
                MeshRenderer meshRenderer = asset ? asset.GetComponent<MeshRenderer>() : null;
                Transform parent = motor.transform.parent;
                manifest.AppendFormat(
                    CultureInfo.InvariantCulture,
                    "[{0}/{1};slot={2};name={3};race={4};gender={5};outfit={6};face={7};guard={8};npc={9}/{10};motor={11}/{12};parent={13};entity={14};asset={15}/{16};meshFilter={17};meshRenderer={18}]",
                    EscapeManifestValue(locationName),
                    manager.GetInstanceID(),
                    slotIndex,
                    EscapeManifestValue(npc.NameNPC),
                    npc.Race,
                    npc.Gender,
                    npc.PersonOutfitVariant,
                    npc.PersonFaceRecordId,
                    npc.IsGuard,
                    npc.GetInstanceID(),
                    npc.gameObject.GetInstanceID(),
                    motor.GetInstanceID(),
                    motor.gameObject.GetInstanceID(),
                    parent ? parent.GetInstanceID() : 0,
                    entityBehaviour ? entityBehaviour.GetInstanceID() : 0,
                    asset ? asset.GetInstanceID() : 0,
                    asset ? asset.gameObject.GetInstanceID() : 0,
                    meshFilter ? meshFilter.GetInstanceID() : 0,
                    meshRenderer ? meshRenderer.GetInstanceID() : 0);
            }
        }
        return manifest.ToString();
    }

    private static HeldCohortMember[] BuildHeldCohortMembers()
    {
        List<HeldCohortMember> members = new List<HeldCohortMember>(
            heldCohortFingerprint.ActiveObjects);
        for (int managerIndex = 0; managerIndex < cityPopulationManagers.Length; managerIndex++)
        {
            PopulationManager manager = cityPopulationManagers[managerIndex];
            DaggerfallLocation location = manager != null
                ? manager.GetComponent<DaggerfallLocation>()
                : null;
            if (location == null ||
                !string.Equals(location.Summary.LocationName, "Daggerfall", StringComparison.Ordinal))
            {
                continue;
            }

            List<PopulationManager.PoolItem> pool = manager.PopulationPool;
            if (pool == null)
                continue;

            for (int slotIndex = 0; slotIndex < pool.Count; slotIndex++)
            {
                PopulationManager.PoolItem item = pool[slotIndex];
                MobilePersonNPC npc = item.npc;
                if (npc == null || !npc.gameObject.activeInHierarchy)
                    continue;

                MobilePersonMotor motor = npc.Motor;
                MobilePersonAsset asset = npc.Asset;
                DaggerfallEntityBehaviour entityBehaviour = motor
                    ? motor.GetComponent<DaggerfallEntityBehaviour>()
                    : null;
                HeldCohortMember member = new HeldCohortMember();
                member.Manager = manager;
                member.SlotIndex = slotIndex;
                member.Npc = npc;
                member.NpcGameObject = npc.gameObject;
                member.Motor = motor;
                member.MotorGameObject = motor ? motor.gameObject : null;
                member.Parent = motor ? motor.transform.parent : null;
                member.EntityBehaviour = entityBehaviour;
                member.Asset = asset;
                member.AssetGameObject = asset ? asset.gameObject : null;
                member.MeshFilter = asset ? asset.GetComponent<MeshFilter>() : null;
                member.MeshRenderer = asset ? asset.GetComponent<MeshRenderer>() : null;
                member.Name = npc.NameNPC;
                member.Race = npc.Race;
                member.Gender = npc.Gender;
                member.Outfit = npc.PersonOutfitVariant;
                member.Face = npc.PersonFaceRecordId;
                member.IsGuard = npc.IsGuard;
                members.Add(member);
            }
        }

        return members.ToArray();
    }

    private static bool HeldCohortMembersStillMatch(out string reason)
    {
        if (heldCohortMembers == null || heldCohortMembers.Length != heldCohortFingerprint.ActiveObjects)
        {
            reason = "the pinned active MobilePersonNPC member manifest is missing or has the wrong N.";
            return false;
        }

        int memberIndex = 0;
        for (int managerIndex = 0; managerIndex < cityPopulationManagers.Length; managerIndex++)
        {
            PopulationManager manager = cityPopulationManagers[managerIndex];
            DaggerfallLocation location = manager != null
                ? manager.GetComponent<DaggerfallLocation>()
                : null;
            if (manager == null || !manager.gameObject.activeInHierarchy || location == null)
            {
                reason = "a pinned Daggerfall-region PopulationManager or location was destroyed or deactivated.";
                return false;
            }

            if (!string.Equals(location.Summary.RegionName, "Daggerfall", StringComparison.Ordinal) ||
                !string.Equals(location.Summary.LocationName, "Daggerfall", StringComparison.Ordinal))
            {
                continue;
            }

            List<PopulationManager.PoolItem> pool = manager.PopulationPool;
            if (pool == null)
            {
                reason = "the pinned Daggerfall city pool disappeared.";
                return false;
            }

            for (int slotIndex = 0; slotIndex < pool.Count; slotIndex++)
            {
                PopulationManager.PoolItem item = pool[slotIndex];
                MobilePersonNPC npc = item.npc;
                bool npcObjectActive = npc != null && npc.gameObject.activeInHierarchy;
                if (!npcObjectActive)
                    continue;

                if (!item.active)
                {
                    reason = "an active city MobilePersonNPC GameObject is outside PopulationManager active ownership.";
                    return false;
                }

                if (memberIndex >= heldCohortMembers.Length)
                {
                    reason = "a new active city MobilePersonNPC GameObject entered the held cohort.";
                    return false;
                }

                HeldCohortMember expected = heldCohortMembers[memberIndex++];
                MobilePersonMotor motor = npc.Motor;
                MobilePersonAsset asset = npc.Asset;
                DaggerfallEntityBehaviour entityBehaviour = motor
                    ? motor.GetComponent<DaggerfallEntityBehaviour>()
                    : null;
                MeshFilter meshFilter = asset ? asset.GetComponent<MeshFilter>() : null;
                MeshRenderer meshRenderer = asset ? asset.GetComponent<MeshRenderer>() : null;
                if (expected.Manager != manager || expected.SlotIndex != slotIndex ||
                    npc != expected.Npc || npc.gameObject != expected.NpcGameObject ||
                    !npc.gameObject.activeInHierarchy ||
                    !string.Equals(npc.NameNPC, expected.Name, StringComparison.Ordinal) ||
                    npc.Race != expected.Race || npc.Gender != expected.Gender ||
                    npc.PersonOutfitVariant != expected.Outfit ||
                    npc.PersonFaceRecordId != expected.Face || npc.IsGuard != expected.IsGuard ||
                    motor != expected.Motor || !motor ||
                    motor.gameObject != expected.MotorGameObject || !motor.gameObject.activeInHierarchy ||
                    motor.transform.parent != expected.Parent ||
                    entityBehaviour != expected.EntityBehaviour ||
                    asset != expected.Asset || !asset ||
                    asset.gameObject != expected.AssetGameObject ||
                    meshFilter != expected.MeshFilter ||
                    meshRenderer != expected.MeshRenderer)
                {
                    reason = string.Format(
                        CultureInfo.InvariantCulture,
                        "the active member at city pool slot {0} changed semantic data or retained object/component identity.",
                        slotIndex);
                    return false;
                }
            }
        }

        if (memberIndex != heldCohortMembers.Length)
        {
            reason = string.Format(
                CultureInfo.InvariantCulture,
                "only {0} of the {1} pinned city MobilePersonNPC GameObjects remain active.",
                memberIndex,
                heldCohortMembers.Length);
            return false;
        }

        reason = null;
        return true;
    }

    private static string EscapeManifestValue(string value)
    {
        return string.IsNullOrEmpty(value)
            ? string.Empty
            : value.Replace(";", "_").Replace("\r", " ").Replace("\n", " ").Replace("]", "_");
    }

    private static bool TryExtractFrameWorkMeanMilliseconds(string report, out double meanMilliseconds)
    {
        meanMilliseconds = 0.0;
        if (string.IsNullOrEmpty(report))
            return false;

        string[] lines = report.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
        for (int i = 0; i < lines.Length; i++)
        {
            const string prefix = "frame.meanMs=";
            if (!lines[i].StartsWith(prefix, StringComparison.Ordinal))
                continue;

            int valueStart = prefix.Length;
            int valueEnd = lines[i].IndexOf(' ', valueStart);
            string value = valueEnd >= valueStart
                ? lines[i].Substring(valueStart, valueEnd - valueStart)
                : lines[i].Substring(valueStart);
            return double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out meanMilliseconds);
        }
        return false;
    }

    private static ActorComposition ComputeActorComposition()
    {
        ActorComposition result = new ActorComposition();
        result.Hash = 14695981039346656037UL;
        DaggerfallEntityBehaviour[] entities = UnityEngine.Object.FindObjectsOfType<DaggerfallEntityBehaviour>();
        MobilePersonNPC[] mobilePeople = UnityEngine.Object.FindObjectsOfType<MobilePersonNPC>();
        EnemyMotor[] enemyMotors = UnityEngine.Object.FindObjectsOfType<EnemyMotor>();
        DaggerfallMobileUnit[] mobileUnits = UnityEngine.Object.FindObjectsOfType<DaggerfallMobileUnit>();

        result.EntityBehaviours = entities.Length;
        result.MobilePeople = mobilePeople.Length;
        result.EnemyMotors = enemyMotors.Length;
        result.MobileUnits = mobileUnits.Length;
        HashAdd(ref result.Hash, entities.Length);
        for (int i = 0; i < entities.Length; i++)
            HashAdd(ref result.Hash, entities[i] ? entities[i].GetInstanceID() : 0);
        HashAdd(ref result.Hash, mobilePeople.Length);
        for (int i = 0; i < mobilePeople.Length; i++)
            HashAdd(ref result.Hash, mobilePeople[i] ? mobilePeople[i].GetInstanceID() : 0);
        HashAdd(ref result.Hash, enemyMotors.Length);
        for (int i = 0; i < enemyMotors.Length; i++)
            HashAdd(ref result.Hash, enemyMotors[i] ? enemyMotors[i].GetInstanceID() : 0);
        HashAdd(ref result.Hash, mobileUnits.Length);
        for (int i = 0; i < mobileUnits.Length; i++)
            HashAdd(ref result.Hash, mobileUnits[i] ? mobileUnits[i].GetInstanceID() : 0);
        return result;
    }

    private static bool TryValidateControl(out string reason)
    {
        if (!EditorApplication.isPlaying)
            return FailValidation(out reason, "Unity is not in Play Mode.");
        if (EditorApplication.isPaused)
            return FailValidation(out reason, "Unity is paused.");
        if (SceneManager.GetActiveScene().path != GameScenePath)
            return FailValidation(out reason, "The active scene is not the Daggerfall game scene.");

        DaggerfallUnity dfu = DaggerfallUnity.Instance;
        GameManager gameManager = GameManager.Instance;
        SaveLoadManager saveLoadManager = SaveLoadManager.Instance;
        DaggerfallUI ui = DaggerfallUI.Instance;
        if (dfu == null || !dfu.IsReady || !dfu.IsPathValidated)
            return FailValidation(out reason, "DaggerfallUnity is not ready with a validated data path.");
        if (gameManager == null || !gameManager.IsReady || !gameManager.IsPlayingGame())
            return FailValidation(out reason, "GameManager/player gameplay state is not ready.");
        if (gameManager.PlayerEntity == null || gameManager.PlayerEntityBehaviour == null ||
            !gameManager.PlayerEntityBehaviour.gameObject.activeInHierarchy)
            return FailValidation(out reason, "The live player entity is missing or inactive.");
        if (saveLoadManager == null || !saveLoadManager.IsReady())
            return FailValidation(out reason, "SaveLoadManager is not initialized.");
        if (ui == null || ui.UserInterfaceManager == null || ui.UserInterfaceManager.TopWindow == null ||
            ui.UserInterfaceManager.TopWindow.GetType().Name != "DaggerfallHUD")
            return FailValidation(out reason, "The HUD is not the top UI window.");
        if (!gameManager.PlayerEntity.GodMode)
            return FailValidation(out reason, "GodMode is not enabled.");
        if (Screen.width != 640 || Screen.height != 480)
            return FailValidation(out reason, "The Game View resolution is not 640x480.");
        if (GameManager.Instance.MainCamera == null ||
            GameManager.Instance.MainCamera.pixelWidth != 640 ||
            GameManager.Instance.MainCamera.pixelHeight != 480)
            return FailValidation(out reason, "The main camera render size is not 640x480.");

        string readyStatus = CodexRuntimeEvidenceValidity.GetStatus();
        if (readyStatus == null || !readyStatus.StartsWith("READY;", StringComparison.Ordinal))
            return FailValidation(out reason, "The qualified Solid-Wall control is not READY: " + readyStatus);
        if (SessionState.GetString(SelectionModeKey, string.Empty) != "solid-wall-benchmark" ||
            SessionState.GetString(SaveNameKey, string.Empty) != ExpectedSaveName ||
            SessionState.GetString(CharacterKey, string.Empty) != ExpectedCharacterName ||
            !SessionState.GetString(SaveResultKey, string.Empty).StartsWith("PASS;", StringComparison.Ordinal))
            return FailValidation(out reason, "The loaded save identity is not the qualified Solid-Wall benchmark.");

        Transform player = gameManager.PlayerEntityBehaviour.transform;
        Camera camera = gameManager.MainCamera;
        if (controlPlayerTransform && player != controlPlayerTransform)
            return FailValidation(out reason, "The player object changed during the measurement run.");
        if (!PoseMatchesAcceptedControl(player.position, player.rotation, camera.transform.position, camera.transform.rotation))
            return FailValidation(out reason, "Player/camera transforms do not match the saved Solid-Wall control pose.");
        if (controlPlayerTransform && controlCamera &&
            (!PoseIsStable(player.position, player.rotation, camera.transform.position, camera.transform.rotation)))
            return FailValidation(out reason, "Player/camera pose moved during the measurement run.");
        if (controlCamera && camera != controlCamera)
            return FailValidation(out reason, "The main camera object changed during the measurement run.");
        // Overlay visibility is a captured benchmark condition, not a required
        // enabled state. StartRun snapshots it, and the runner guard below
        // ensures it stays unchanged throughout the run.
        if (runnerActive &&
            (PortableRuntimeV2FrameWorkDiagnostics.IsRenderPerformanceOverlayVisible != savedOverlayVisible ||
             PortableRuntimeV2FrameWorkDiagnostics.AutomaticCaptureSuppressed != true ||
             PortableRuntimeV2Config.FrameWorkInstrumentationEnabled != savedInstrumentationEnabled ||
              PortableRuntimeV2ActorHotPathOptimizations.Enabled != expectedActorOptimizationsEnabled))
            return FailValidation(out reason, "A diagnostic or previously accepted actor optimization state changed during the run.");

        reason = null;
        return true;
    }

    private static bool FailValidation(out string reason, string message)
    {
        reason = message;
        return false;
    }

    private static bool PoseMatchesAcceptedControl(
        Vector3 playerPosition,
        Quaternion playerRotation,
        Vector3 cameraPosition,
        Quaternion cameraRotation)
    {
        Vector3 expectedPlayerPosition = new Vector3(81.6378f, 320.4695f, 637.6350f);
        Quaternion expectedPlayerRotation = Quaternion.Euler(0f, 127.6991f, 0f);
        Vector3 expectedCameraPosition = new Vector3(81.6378f, 321.3695f, 637.6350f);
        Quaternion expectedCameraRotation = Quaternion.Euler(355.9998f, 127.6991f, 0f);
        return Vector3.Distance(playerPosition, expectedPlayerPosition) <= 0.025f &&
            Quaternion.Angle(playerRotation, expectedPlayerRotation) <= 0.12f &&
            Vector3.Distance(cameraPosition, expectedCameraPosition) <= 0.025f &&
            Quaternion.Angle(cameraRotation, expectedCameraRotation) <= 0.12f;
    }

    private static bool PoseIsStable(
        Vector3 playerPosition,
        Quaternion playerRotation,
        Vector3 cameraPosition,
        Quaternion cameraRotation)
    {
        return Vector3.Distance(playerPosition, controlPlayerPosition) <= 0.01f &&
            Quaternion.Angle(playerRotation, controlPlayerRotation) <= 0.05f &&
            Vector3.Distance(cameraPosition, controlCameraPosition) <= 0.01f &&
            Quaternion.Angle(cameraRotation, controlCameraRotation) <= 0.05f;
    }

    private static void OnMobileNPCCreate(PopulationManager.PoolItem item)
    {
        populationLifecycleEvents++;
    }

    private static void OnMobileNPCEnable(PopulationManager.PoolItem item)
    {
        populationLifecycleEvents++;
    }

    private static void OnMobileNPCDisable(PopulationManager.PoolItem item)
    {
        populationLifecycleEvents++;
    }

    private static void OnConsoleMessage(string condition, string stackTrace, LogType type)
    {
        if (!runnerActive || cleaningUp)
            return;
        if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
            newConsoleErrors++;
    }

    private static void OnPlayModeStateChanged(PlayModeStateChange state)
    {
        if (runnerActive && state == PlayModeStateChange.ExitingPlayMode)
            Abort("Play Mode exit invalidated the benchmark.");
    }

    private static void OnBeforeAssemblyReload()
    {
        if (runnerActive)
            Abort("Assembly/domain reload invalidated the benchmark.");
    }

    private static string BuildUnityStatsReport(UnityStatsCapture sample)
    {
        if (sample == null || sample.Count == 0)
            return "UnityStats.source=UnityEditor.UnityStats; samples=UNAVAILABLE";

        StringBuilder report = new StringBuilder(1024);
        report.AppendFormat(CultureInfo.InvariantCulture,
            "UnityStats.source=UnityEditor.UnityStats; frames={0}/{1}{2}",
            sample.Count, sample.ExpectedFrames, Environment.NewLine);
        AppendIntStats(report, "UnityStats.batches", sample.Batches, sample.Count);
        AppendIntStats(report, "UnityStats.drawCalls", sample.DrawCalls, sample.Count);
        AppendIntStats(report, "UnityStats.setPassCalls", sample.SetPassCalls, sample.Count);
        AppendIntStats(report, "UnityStats.triangles", sample.Triangles, sample.Count);
        Array.Sort(sample.FrameTimeMilliseconds, 0, sample.Count);
        double meanFrameTime = Mean(sample.FrameTimeMilliseconds, sample.Count);
        int p95Index = Math.Min(sample.Count - 1, (int)Math.Ceiling(sample.Count * 0.95) - 1);
        report.AppendFormat(CultureInfo.InvariantCulture,
            "UnityStats.frameTimeMs=samples:{0}; mean:{1:0.###}; p95:{2:0.###}; max:{3:0.###}; meanDerivedFps:{4:0.###}{5}",
            sample.Count,
            meanFrameTime,
            sample.FrameTimeMilliseconds[p95Index],
            sample.FrameTimeMilliseconds[sample.Count - 1],
            meanFrameTime > 0.0 ? 1000.0 / meanFrameTime : 0.0,
            Environment.NewLine);
        return report.ToString();
    }

    private static void AppendIntStats(StringBuilder report, string label, int[] values, int count)
    {
        Array.Sort(values, 0, count);
        double mean = Mean(values, count);
        int p95Index = Math.Min(count - 1, (int)Math.Ceiling(count * 0.95) - 1);
        report.AppendFormat(CultureInfo.InvariantCulture,
            "{0}=samples:{1}; mean:{2:0.###}; p95:{3}; max:{4}{5}",
            label, count, mean, values[p95Index], values[count - 1], Environment.NewLine);
    }

    private static double Mean(int[] values, int count)
    {
        long sum = 0;
        for (int i = 0; i < count; i++)
            sum += values[i];
        return count > 0 ? (double)sum / count : 0.0;
    }

    private static double Mean(float[] values, int count)
    {
        double sum = 0.0;
        for (int i = 0; i < count; i++)
            sum += values[i];
        return count > 0 ? sum / count : 0.0;
    }

    private static string ExtractMetricSources(string report)
    {
        List<string> sources = new List<string>();
        string[] lines = report.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
        for (int i = 0; i < lines.Length; i++)
        {
            if (!lines[i].StartsWith("metric.", StringComparison.Ordinal))
                continue;
            int nameEnd = lines[i].IndexOf('=');
            int sourceIndex = lines[i].IndexOf("source:", StringComparison.Ordinal);
            if (nameEnd <= 0 || sourceIndex <= nameEnd)
                continue;
            int valueStart = sourceIndex + "source:".Length;
            int end = lines[i].IndexOf(',', valueStart);
            if (end < 0)
                end = lines[i].Length;
            string sourceName = lines[i].Substring(valueStart, end - valueStart).Trim();
            sources.Add(lines[i].Substring(0, nameEnd) + "=" + sourceName);
        }
        sources.Sort(StringComparer.Ordinal);
        return string.Join("|", sources);
    }

    private static void AppendEvidence(
        string validity,
        string summary,
        string frameworkReport,
        string attributionReport,
        string unityStatsReport)
    {
        try
        {
            string path = GetEvidencePath();
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            StringBuilder block = new StringBuilder(12000);
            block.AppendLine("\n=== City mobile NPC capture " + DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture) + " ===");
            block.AppendLine("validity=" + validity);
            block.AppendLine(summary ?? string.Empty);
            if (!string.IsNullOrEmpty(frameworkReport))
            {
                block.AppendLine("--- Portable Runtime V2 Frame Work diagnostics / ProfilerRecorder ---");
                block.AppendLine(frameworkReport);
            }
            if (!string.IsNullOrEmpty(attributionReport))
            {
                block.AppendLine("--- Mobile NPC source attribution ---");
                block.AppendLine(attributionReport);
            }
            if (!string.IsNullOrEmpty(unityStatsReport))
            {
                block.AppendLine("--- UnityEditor.UnityStats ---");
                block.AppendLine(unityStatsReport);
            }
            File.AppendAllText(path, block.ToString(), Encoding.UTF8);
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
        }
    }

    private static string GetEvidencePath()
    {
        return Path.GetFullPath(Path.Combine(
            Application.dataPath,
            "..",
            "Experiments",
            "CityMobileNPC",
            "city_mobile_npc_cpu_attribution.txt"));
    }

    private static string FormatVector(Vector3 value)
    {
        return string.Format(CultureInfo.InvariantCulture, "{0:0.0000},{1:0.0000},{2:0.0000}", value.x, value.y, value.z);
    }

    private static string FormatEuler(Quaternion value)
    {
        Vector3 euler = value.eulerAngles;
        return string.Format(CultureInfo.InvariantCulture, "{0:0.0000},{1:0.0000},{2:0.0000}", euler.x, euler.y, euler.z);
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
}
#endif
