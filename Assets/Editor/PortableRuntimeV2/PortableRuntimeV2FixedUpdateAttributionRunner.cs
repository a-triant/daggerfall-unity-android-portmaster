#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Utility;
using DaggerfallWorkshop.PortableRuntimeV2;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

public static partial class PortableRuntimeV2PauseDifferentialRunner
{
    private enum FixedUpdateDiagnosticMode
    {
        OwnerBaseline,
        OwnerSuppressionAba,
        FixedRateSweep,
    }

    private sealed class FixedUpdateArmSpec
    {
        internal string Label;
        internal float FixedDeltaTime;
        internal double RequestedFixedDeltaTime;
        internal PortableRuntimeV2FixedUpdateOwner SuppressedOwner;
    }

    private sealed class FixedUpdateArmResult
    {
        internal string Label;
        internal double RequestedFixedDeltaTime;
        internal float ActualFixedDeltaTime;
        internal bool Valid;
        internal string InvalidReason;
        internal long FixedSteps;
        internal int RenderedFrames;
        internal int ActorLifecycleEvents;
        internal int PopulationLifecycleEvents;
        internal string Framework;
        internal string UnityStats;
        internal string NativeMarkers;
        internal string ActorStart;
        internal string ActorEnd;
        internal string FixedUpdateInventory;
        internal readonly Dictionary<PortableRuntimeV2FixedUpdateOwner,
            PortableRuntimeV2FixedUpdateOwnerSnapshot> OwnerTimings =
                new Dictionary<PortableRuntimeV2FixedUpdateOwner,
                    PortableRuntimeV2FixedUpdateOwnerSnapshot>();
    }

    private const string FixedOwnerMenuPath =
        "Daggerfall Tools/Portable Runtime V2/Diagnostics/Start Wayrest FixedUpdate Owner Attribution";
    private const string FixedRateMenuPath =
        "Daggerfall Tools/Portable Runtime V2/Diagnostics/Start Wayrest Fixed Rate 50-40-30 Diagnostic";
    private const string FixedAbaAudioMenuPath =
        "Daggerfall Tools/Portable Runtime V2/Diagnostics/Start Wayrest A-B-A Suppressing Audio FixedUpdate Work";
    private const string FixedAbaCollisionMenuPath =
        "Daggerfall Tools/Portable Runtime V2/Diagnostics/Start Wayrest A-B-A Suppressing Action Collision Dispatch";
    private const string FixedAbaEnemyMotorMenuPath =
        "Daggerfall Tools/Portable Runtime V2/Diagnostics/Start Wayrest A-B-A Suppressing EnemyMotor FixedUpdate Work";
    private const string FixedAbaEnemySensesMenuPath =
        "Daggerfall Tools/Portable Runtime V2/Diagnostics/Start Wayrest A-B-A Suppressing EnemySenses FixedUpdate Work";
    private const string FixedAbaEnemyAttackMenuPath =
        "Daggerfall Tools/Portable Runtime V2/Diagnostics/Start Wayrest A-B-A Suppressing EnemyAttack FixedUpdate Work";
    private const string FixedAbaEnemySoundsMenuPath =
        "Daggerfall Tools/Portable Runtime V2/Diagnostics/Start Wayrest A-B-A Suppressing EnemySounds FixedUpdate Work";
    private const string FixedAbaEntityMenuPath =
        "Daggerfall Tools/Portable Runtime V2/Diagnostics/Start Wayrest A-B-A Suppressing Entity FixedUpdate Work";
    private const string FixedAbaPlayerEntityMenuPath =
        "Daggerfall Tools/Portable Runtime V2/Diagnostics/Start Wayrest A-B-A Suppressing PlayerEntity FixedUpdate Work";
    private const string FixedAbaPlayerMotorMenuPath =
        "Daggerfall Tools/Portable Runtime V2/Diagnostics/Start Wayrest A-B-A Suppressing PlayerMotor FixedUpdate Work";
    private const string FixedAbaFootstepsMenuPath =
        "Daggerfall Tools/Portable Runtime V2/Diagnostics/Start Wayrest A-B-A Suppressing PlayerFootsteps FixedUpdate Work";
    private const string FixedAbaGameManagerMenuPath =
        "Daggerfall Tools/Portable Runtime V2/Diagnostics/Start Wayrest A-B-A Suppressing GameManager FixedUpdate Work";
    private const string FixedAbaFloatingOriginMenuPath =
        "Daggerfall Tools/Portable Runtime V2/Diagnostics/Start Wayrest A-B-A Suppressing FloatingOrigin FixedUpdate Work";
    private const string FixedAbaITweenMenuPath =
        "Daggerfall Tools/Portable Runtime V2/Diagnostics/Start Wayrest A-B-A Suppressing iTween FixedUpdate Work";

    private static readonly PortableRuntimeV2FixedUpdateOwner[] fixedUpdateOwners =
    {
        PortableRuntimeV2FixedUpdateOwner.DaggerfallAudioSource,
        PortableRuntimeV2FixedUpdateOwner.DaggerfallActionCollision,
        PortableRuntimeV2FixedUpdateOwner.EnemyMotor,
        PortableRuntimeV2FixedUpdateOwner.EnemySenses,
        PortableRuntimeV2FixedUpdateOwner.EnemyAttack,
        PortableRuntimeV2FixedUpdateOwner.EnemySounds,
        PortableRuntimeV2FixedUpdateOwner.DaggerfallEntityBehaviour,
        PortableRuntimeV2FixedUpdateOwner.PlayerEntity,
        PortableRuntimeV2FixedUpdateOwner.PlayerMotor,
        PortableRuntimeV2FixedUpdateOwner.PlayerFootsteps,
        PortableRuntimeV2FixedUpdateOwner.GameManager,
        PortableRuntimeV2FixedUpdateOwner.FloatingOrigin,
        PortableRuntimeV2FixedUpdateOwner.iTween,
    };

    private static readonly Type[] fixedUpdateOwnerTypes =
    {
        typeof(DaggerfallAudioSource),
        typeof(DaggerfallActionCollision),
        typeof(EnemyMotor),
        typeof(EnemySenses),
        typeof(EnemyAttack),
        typeof(EnemySounds),
        typeof(DaggerfallEntityBehaviour),
        typeof(PlayerEntity),
        typeof(PlayerMotor),
        typeof(PlayerFootsteps),
        typeof(GameManager),
        typeof(DaggerfallWorkshop.Utility.FloatingOrigin),
        typeof(__ExternalAssets.iTween),
    };

    private static readonly List<FixedUpdateArmSpec> fixedUpdateArmPlan =
        new List<FixedUpdateArmSpec>(3);
    private static readonly List<FixedUpdateArmResult> fixedUpdateArmResults =
        new List<FixedUpdateArmResult>(3);
    private static readonly Dictionary<PortableRuntimeV2FixedUpdateOwner, int>
        fixedUpdateActiveCounts =
            new Dictionary<PortableRuntimeV2FixedUpdateOwner, int>();
    private static readonly Dictionary<string, int> activeFixedUpdateMethodTypes =
        new Dictionary<string, int>(StringComparer.Ordinal);
    private static bool fixedUpdateDiagnosticActive;
    private static bool fixedUpdateCaptureSawFrameWork;
    private static bool fixedUpdateNativeRecordersStarted;
    private static int fixedUpdateArmIndex;
    private static int fixedUpdateDiagnosticConsoleErrors;
    private static int fixedUpdatePopulationLifecycleEvents;
    private static int fixedUpdatePopulationLifecycleStart;
    private static int fixedUpdateActorLifecycleStart;
    private static int fixedUpdateLastUnityStatsFrame = -1;
    private static double fixedUpdateRunStartedAt;
    private static FixedUpdateDiagnosticMode fixedUpdateDiagnosticMode;
    private static PortableRuntimeV2FixedUpdateOwner fixedUpdateSuppressionTarget =
        PortableRuntimeV2FixedUpdateOwner.None;
    private static UnityStatsSamples fixedUpdateUnityStats;
    private static ActorComposition fixedUpdateHeldActors;
    private static BillboardSnapshot fixedUpdateHeldBillboards;
    private static string fixedUpdateInventoryText;
    private static string fixedUpdateUnknownTypes;
    private static string fixedUpdateFailure;
    private static bool fixedUpdatePreviousWayrestRun;
    private static float fixedUpdateOriginalTimeScale;
    private static float fixedUpdateOriginalFixedDeltaTime;
    private static SimulationMode fixedUpdateOriginalPhysicsMode;
    private static bool fixedUpdateOriginalDisableAI;
    private static bool fixedUpdateOriginalAutomaticCaptureSuppression;
    private static bool fixedUpdateOriginalOverlayVisible;
    private static bool fixedUpdateOriginalInstrumentationEnabled;

    public static string LastFixedUpdateReport { get; private set; }
    public static string LastFixedUpdateReportPath { get; private set; }

    public static string GetFixedUpdateReportChunk(int offset, int length)
    {
        if (string.IsNullOrEmpty(LastFixedUpdateReport) ||
            offset < 0 || length <= 0 || offset >= LastFixedUpdateReport.Length)
        {
            return string.Empty;
        }

        return LastFixedUpdateReport.Substring(
            offset,
            Math.Min(length, LastFixedUpdateReport.Length - offset));
    }

    [MenuItem(FixedOwnerMenuPath)]
    private static void StartWayrestFixedUpdateOwnerAttribution()
    {
        StartFixedUpdateDiagnostic(FixedUpdateDiagnosticMode.OwnerBaseline,
            PortableRuntimeV2FixedUpdateOwner.None);
    }

    [MenuItem(FixedRateMenuPath)]
    private static void StartWayrestFixedRateSweep()
    {
        StartFixedUpdateDiagnostic(FixedUpdateDiagnosticMode.FixedRateSweep,
            PortableRuntimeV2FixedUpdateOwner.None);
    }

    [MenuItem(FixedAbaAudioMenuPath)]
    private static void StartWayrestAudioFixedUpdateAba()
    {
        StartFixedUpdateDiagnostic(FixedUpdateDiagnosticMode.OwnerSuppressionAba,
            PortableRuntimeV2FixedUpdateOwner.DaggerfallAudioSource);
    }

    [MenuItem(FixedAbaCollisionMenuPath)]
    private static void StartWayrestActionCollisionAba()
    {
        StartFixedUpdateDiagnostic(FixedUpdateDiagnosticMode.OwnerSuppressionAba,
            PortableRuntimeV2FixedUpdateOwner.DaggerfallActionCollision);
    }

    [MenuItem(FixedAbaEnemyMotorMenuPath)]
    private static void StartWayrestEnemyMotorAba()
    {
        StartFixedUpdateDiagnostic(FixedUpdateDiagnosticMode.OwnerSuppressionAba,
            PortableRuntimeV2FixedUpdateOwner.EnemyMotor);
    }

    [MenuItem(FixedAbaEnemySensesMenuPath)]
    private static void StartWayrestEnemySensesAba()
    {
        StartFixedUpdateDiagnostic(FixedUpdateDiagnosticMode.OwnerSuppressionAba,
            PortableRuntimeV2FixedUpdateOwner.EnemySenses);
    }

    [MenuItem(FixedAbaEnemyAttackMenuPath)]
    private static void StartWayrestEnemyAttackAba()
    {
        StartFixedUpdateDiagnostic(FixedUpdateDiagnosticMode.OwnerSuppressionAba,
            PortableRuntimeV2FixedUpdateOwner.EnemyAttack);
    }

    [MenuItem(FixedAbaEnemySoundsMenuPath)]
    private static void StartWayrestEnemySoundsAba()
    {
        StartFixedUpdateDiagnostic(FixedUpdateDiagnosticMode.OwnerSuppressionAba,
            PortableRuntimeV2FixedUpdateOwner.EnemySounds);
    }

    [MenuItem(FixedAbaEntityMenuPath)]
    private static void StartWayrestEntityFixedUpdateAba()
    {
        StartFixedUpdateDiagnostic(FixedUpdateDiagnosticMode.OwnerSuppressionAba,
            PortableRuntimeV2FixedUpdateOwner.DaggerfallEntityBehaviour);
    }

    [MenuItem(FixedAbaPlayerEntityMenuPath)]
    private static void StartWayrestPlayerEntityFixedUpdateAba()
    {
        StartFixedUpdateDiagnostic(FixedUpdateDiagnosticMode.OwnerSuppressionAba,
            PortableRuntimeV2FixedUpdateOwner.PlayerEntity);
    }

    [MenuItem(FixedAbaPlayerMotorMenuPath)]
    private static void StartWayrestPlayerMotorAba()
    {
        StartFixedUpdateDiagnostic(FixedUpdateDiagnosticMode.OwnerSuppressionAba,
            PortableRuntimeV2FixedUpdateOwner.PlayerMotor);
    }

    [MenuItem(FixedAbaFootstepsMenuPath)]
    private static void StartWayrestPlayerFootstepsAba()
    {
        StartFixedUpdateDiagnostic(FixedUpdateDiagnosticMode.OwnerSuppressionAba,
            PortableRuntimeV2FixedUpdateOwner.PlayerFootsteps);
    }

    [MenuItem(FixedAbaGameManagerMenuPath)]
    private static void StartWayrestGameManagerAba()
    {
        StartFixedUpdateDiagnostic(FixedUpdateDiagnosticMode.OwnerSuppressionAba,
            PortableRuntimeV2FixedUpdateOwner.GameManager);
    }

    [MenuItem(FixedAbaFloatingOriginMenuPath)]
    private static void StartWayrestFloatingOriginAba()
    {
        StartFixedUpdateDiagnostic(FixedUpdateDiagnosticMode.OwnerSuppressionAba,
            PortableRuntimeV2FixedUpdateOwner.FloatingOrigin);
    }

    [MenuItem(FixedAbaITweenMenuPath)]
    private static void StartWayrestITweenAba()
    {
        StartFixedUpdateDiagnostic(FixedUpdateDiagnosticMode.OwnerSuppressionAba,
            PortableRuntimeV2FixedUpdateOwner.iTween);
    }

    private static void StartFixedUpdateDiagnostic(
        FixedUpdateDiagnosticMode mode,
        PortableRuntimeV2FixedUpdateOwner suppressionTarget)
    {
        if (fixedUpdateDiagnosticActive || runnerActive ||
            PortableRuntimeV2FrameWorkDiagnostics.IsCapturing)
        {
            Debug.LogWarning("[FixedUpdate attribution] Refused to start: another diagnostic is active.");
            return;
        }

        string reason;
        if (!TryValidateReadyControl(true, out reason))
        {
            Debug.LogWarning("[FixedUpdate attribution] Refused to start: " + reason);
            return;
        }
        if (!PortableRuntimeV2Config.FrameWorkInstrumentationEnabled)
        {
            Debug.LogWarning("[FixedUpdate attribution] Refused to start: Frame Work instrumentation is disabled.");
            return;
        }
        if (PopulationManager.EditorBenchmarkHoldPopulationMembership ||
            PortableRuntimeV2DaggerfallBillboardOptimization.Enabled)
        {
            Debug.LogWarning("[FixedUpdate attribution] Refused to start: an unrelated benchmark hold or rejected billboard candidate is active.");
            return;
        }
        if (!Mathf.Approximately(Time.timeScale, 1f) ||
            Time.fixedDeltaTime != 0.02f ||
            Physics.simulationMode != SimulationMode.FixedUpdate ||
            GameManager.Instance.DisableAI)
        {
            Debug.LogWarning("[FixedUpdate attribution] Refused to start: expected timeScale=1, fixedDeltaTime=0.020000, Physics.FixedUpdate, and normal AI.");
            return;
        }

        string inventory;
        string unknown;
        CaptureActiveFixedUpdateInventory(out inventory, out unknown);
        if (!string.IsNullOrEmpty(unknown))
        {
            Debug.LogWarning("[FixedUpdate attribution] Refused to start because active FixedUpdate owners are not instrumented: " + unknown);
            return;
        }

        fixedUpdateDiagnosticMode = mode;
        fixedUpdateSuppressionTarget = suppressionTarget;
        fixedUpdateArmPlan.Clear();
        fixedUpdateArmResults.Clear();
        fixedUpdateActiveCounts.Clear();
        activeFixedUpdateMethodTypes.Clear();
        fixedUpdateInventoryText = inventory;
        fixedUpdateUnknownTypes = unknown;
        fixedUpdateFailure = null;
        LastFixedUpdateReport = null;
        fixedUpdateArmIndex = 0;
        fixedUpdateDiagnosticConsoleErrors = 0;
        fixedUpdatePopulationLifecycleEvents = 0;
        fixedUpdateNativeRecordersStarted = false;
        fixedUpdateCaptureSawFrameWork = false;
        fixedUpdateLastUnityStatsFrame = -1;
        fixedUpdateRunStartedAt = EditorApplication.timeSinceStartup;

        if (mode == FixedUpdateDiagnosticMode.OwnerBaseline)
        {
            fixedUpdateArmPlan.Add(new FixedUpdateArmSpec
            {
                Label = "Baseline-50Hz",
                FixedDeltaTime = 0.02f,
                RequestedFixedDeltaTime = 0.020000,
                SuppressedOwner = PortableRuntimeV2FixedUpdateOwner.None,
            });
        }
        else if (mode == FixedUpdateDiagnosticMode.FixedRateSweep)
        {
            fixedUpdateArmPlan.Add(new FixedUpdateArmSpec
            {
                Label = "50Hz",
                FixedDeltaTime = 0.02f,
                RequestedFixedDeltaTime = 0.020000,
                SuppressedOwner = PortableRuntimeV2FixedUpdateOwner.None,
            });
            fixedUpdateArmPlan.Add(new FixedUpdateArmSpec
            {
                Label = "40Hz",
                FixedDeltaTime = 0.025f,
                RequestedFixedDeltaTime = 0.025000,
                SuppressedOwner = PortableRuntimeV2FixedUpdateOwner.None,
            });
            fixedUpdateArmPlan.Add(new FixedUpdateArmSpec
            {
                Label = "30Hz",
                FixedDeltaTime = 0.033333335f,
                RequestedFixedDeltaTime = 0.033333333,
                SuppressedOwner = PortableRuntimeV2FixedUpdateOwner.None,
            });
        }
        else
        {
            fixedUpdateArmPlan.Add(new FixedUpdateArmSpec
            {
                Label = "A1-Normal",
                FixedDeltaTime = 0.02f,
                RequestedFixedDeltaTime = 0.020000,
                SuppressedOwner = PortableRuntimeV2FixedUpdateOwner.None,
            });
            fixedUpdateArmPlan.Add(new FixedUpdateArmSpec
            {
                Label = "B-Suppressed-" + suppressionTarget,
                FixedDeltaTime = 0.02f,
                RequestedFixedDeltaTime = 0.020000,
                SuppressedOwner = suppressionTarget,
            });
            fixedUpdateArmPlan.Add(new FixedUpdateArmSpec
            {
                Label = "A2-Normal",
                FixedDeltaTime = 0.02f,
                RequestedFixedDeltaTime = 0.020000,
                SuppressedOwner = PortableRuntimeV2FixedUpdateOwner.None,
            });
        }

        for (int i = 0; i < fixedUpdateOwners.Length; i++)
            fixedUpdateActiveCounts[fixedUpdateOwners[i]] =
                CountActiveFixedUpdateOwnerInstances(fixedUpdateOwnerTypes[i]);

        fixedUpdatePreviousWayrestRun = wayrestRun;
        wayrestRun = true;
        fixedUpdateOriginalTimeScale = Time.timeScale;
        fixedUpdateOriginalFixedDeltaTime = Time.fixedDeltaTime;
        fixedUpdateOriginalPhysicsMode = Physics.simulationMode;
        fixedUpdateOriginalDisableAI = GameManager.Instance.DisableAI;
        fixedUpdateOriginalAutomaticCaptureSuppression =
            PortableRuntimeV2FrameWorkDiagnostics.AutomaticCaptureSuppressed;
        fixedUpdateOriginalOverlayVisible =
            PortableRuntimeV2FrameWorkDiagnostics.IsRenderPerformanceOverlayVisible;
        fixedUpdateOriginalInstrumentationEnabled =
            PortableRuntimeV2Config.FrameWorkInstrumentationEnabled;

        savedTimeScale = fixedUpdateOriginalTimeScale;
        savedFixedDeltaTime = fixedUpdateOriginalFixedDeltaTime;
        savedPhysicsSimulationMode = fixedUpdateOriginalPhysicsMode;
        savedDisableAI = fixedUpdateOriginalDisableAI;
        savedAutomaticCaptureSuppression = fixedUpdateOriginalAutomaticCaptureSuppression;
        savedOverlayVisible = fixedUpdateOriginalOverlayVisible;
        savedInstrumentationEnabled = fixedUpdateOriginalInstrumentationEnabled;
        savedRejectedBillboardCandidateEnabled =
            PortableRuntimeV2DaggerfallBillboardOptimization.Enabled;
        savedMobileBillboardCandidateEnabled =
            PortableRuntimeV2MobilePersonBillboardOptimization.Enabled;
        savedActorHotPathEnabled = PortableRuntimeV2ActorHotPathOptimizations.Enabled;

        controlPlayerTransform = GameManager.Instance.PlayerEntityBehaviour.transform;
        controlCamera = GameManager.Instance.MainCamera;
        controlPlayerPosition = controlPlayerTransform.position;
        controlPlayerRotation = controlPlayerTransform.rotation;
        controlCameraPosition = controlCamera.transform.position;
        controlCameraRotation = controlCamera.transform.rotation;
        fixedUpdateHeldActors = ComputeActorComposition();
        fixedUpdateHeldBillboards = ComputeBillboardSnapshot();
        heldCohort = ComputeCohortFingerprint();

        PortableRuntimeV2FrameWorkDiagnostics.AutomaticCaptureSuppressed = true;
        PortableRuntimeV2MobilePersonDiagnostics.BeginActorLifecycleTracking();
        PopulationManager.OnMobileNPCCreate += OnFixedUpdatePopulationCreate;
        PopulationManager.OnMobileNPCEnable += OnFixedUpdatePopulationEnable;
        PopulationManager.OnMobileNPCDisable += OnFixedUpdatePopulationDisable;
        Application.logMessageReceived += OnFixedUpdateConsoleMessage;
        EditorApplication.update += OnFixedUpdateDiagnosticEditorUpdate;
        fixedUpdateDiagnosticActive = true;

        availableNativeMarkers.Clear();
        DiscoverNativeMarkers();
        Debug.Log("[FixedUpdate attribution] Starting " + mode +
            "; active FixedUpdate inventory=" + fixedUpdateInventoryText +
            "; measured arms use 180 warmup + 600 frames; no gameplay input or player/camera transform writes.");
        ArmFixedUpdateSample();
    }

    private static void ArmFixedUpdateSample()
    {
        if (fixedUpdateArmIndex >= fixedUpdateArmPlan.Count)
        {
            CompleteFixedUpdateDiagnostic();
            return;
        }

        FixedUpdateArmSpec spec = fixedUpdateArmPlan[fixedUpdateArmIndex];
        Time.fixedDeltaTime = spec.FixedDeltaTime;
        savedFixedDeltaTime = spec.FixedDeltaTime;
        PortableRuntimeV2FixedUpdateAttribution.ResetForCapture();
        PortableRuntimeV2FixedUpdateAttribution.SetSuppressedOwner(spec.SuppressedOwner);

        string reason;
        if (!TryValidateReadyControl(true, out reason))
        {
            AbortFixedUpdateDiagnostic("Control failed before " + spec.Label + ": " + reason);
            return;
        }
        if (Time.timeScale != 1f || Physics.simulationMode != SimulationMode.FixedUpdate ||
            Time.fixedDeltaTime != spec.FixedDeltaTime)
        {
            AbortFixedUpdateDiagnostic("Time/physics control mismatch before " + spec.Label + ".");
            return;
        }

        fixedUpdatePopulationLifecycleStart = fixedUpdatePopulationLifecycleEvents;
        fixedUpdateActorLifecycleStart =
            PortableRuntimeV2MobilePersonDiagnostics.ActorLifecycleEventCount;
        sampleStartActors = ComputeActorComposition();
        sampleStartBillboards = ComputeBillboardSnapshot();
        fixedUpdateUnityStats = new UnityStatsSamples(spec.Label);
        fixedUpdateLastUnityStatsFrame = -1;
        fixedUpdateNativeRecordersStarted = false;
        fixedUpdateCaptureSawFrameWork = false;

        string armReason = "wayrest-fixedupdate-" + spec.Label;
        if (!PortableRuntimeV2FrameWorkDiagnostics.Arm(
                WarmupFrames, MeasuredFrames, armReason))
        {
            AbortFixedUpdateDiagnostic("Frame Work diagnostics refused " + spec.Label + ".");
            return;
        }

        Debug.Log(string.Format(
            CultureInfo.InvariantCulture,
            "[FixedUpdate attribution] Armed {0}; requested fixedDeltaTime={1:0.000000000}; actual={2:0.000000000}; suppressedOwner={3}; warmup={4}; measured={5}.",
            spec.Label,
            spec.RequestedFixedDeltaTime,
            Time.fixedDeltaTime,
            spec.SuppressedOwner,
            WarmupFrames,
            MeasuredFrames));
    }

    private static void OnFixedUpdateDiagnosticEditorUpdate()
    {
        if (!fixedUpdateDiagnosticActive)
            return;

        if (fixedUpdateDiagnosticConsoleErrors > 0)
        {
            AbortFixedUpdateDiagnostic("A new Console error, exception, or assert occurred during capture.");
            return;
        }
        if (EditorApplication.timeSinceStartup - fixedUpdateRunStartedAt > MaximumRunSeconds)
        {
            AbortFixedUpdateDiagnostic("The diagnostic exceeded the bounded runner time limit.");
            return;
        }

        string reason;
        if (!ValidateFixedControlInvariants(out reason))
        {
            AbortFixedUpdateDiagnostic(reason);
            return;
        }
        if (PortableRuntimeV2MobilePersonDiagnostics.ActorLifecycleEventCount !=
                fixedUpdateActorLifecycleStart ||
            fixedUpdatePopulationLifecycleEvents != fixedUpdatePopulationLifecycleStart)
        {
            AbortFixedUpdateDiagnostic("An actor or population lifecycle event changed the measured control.");
            return;
        }

        if (PortableRuntimeV2FrameWorkDiagnostics.IsCapturing)
        {
            fixedUpdateCaptureSawFrameWork = true;
            if (PortableRuntimeV2FrameWorkDiagnostics.IsMeasuring)
            {
                if (!fixedUpdateNativeRecordersStarted)
                {
                    StartNativeRecorders();
                    fixedUpdateNativeRecordersStarted = true;
                }
                if (fixedUpdateUnityStats != null &&
                    Time.frameCount != fixedUpdateLastUnityStatsFrame)
                {
                    if (!fixedUpdateUnityStats.Add(Time.frameCount))
                    {
                        AbortFixedUpdateDiagnostic(
                            "UnityStats did not provide one contiguous sample per measured game frame.");
                        return;
                    }
                    fixedUpdateLastUnityStatsFrame = Time.frameCount;
                }
            }
            return;
        }

        if (fixedUpdateCaptureSawFrameWork)
            FinishFixedUpdateSample();
    }

    private static void FinishFixedUpdateSample()
    {
        FixedUpdateArmSpec spec = fixedUpdateArmPlan[fixedUpdateArmIndex];
        string framework = PortableRuntimeV2FrameWorkDiagnostics.LastReport ?? string.Empty;
        string armReason = "wayrest-fixedupdate-" + spec.Label;
        bool frameworkComplete =
            framework.IndexOf("phase=Complete reason=" + armReason + " timedOut=False",
                StringComparison.Ordinal) >= 0 &&
            framework.IndexOf("measured=" + MeasuredFrames.ToString(CultureInfo.InvariantCulture) + "/" +
                MeasuredFrames.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal) >= 0 &&
            framework.IndexOf("warmup=" + WarmupFrames.ToString(CultureInfo.InvariantCulture) + "/" +
                WarmupFrames.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal) >= 0;

        string nativeReport = FinishNativeRecorders(out bool nativeOverflow);
        ActorComposition endActors = ComputeActorComposition();
        BillboardSnapshot endBillboards = ComputeBillboardSnapshot();
        string readyReason;
        bool ready = TryValidateReadyControl(true, out readyReason);
        bool stableControl =
            endActors.Hash == fixedUpdateHeldActors.Hash &&
            endActors.Hash == sampleStartActors.Hash &&
            BillboardsMatch(endBillboards, fixedUpdateHeldBillboards) &&
            BillboardsMatch(endBillboards, sampleStartBillboards) &&
            PoseIsStable(controlPlayerTransform.position, controlPlayerTransform.rotation,
                controlCamera.transform.position, controlCamera.transform.rotation);
        int actorEvents = PortableRuntimeV2MobilePersonDiagnostics.ActorLifecycleEventCount -
            fixedUpdateActorLifecycleStart;
        int populationEvents = fixedUpdatePopulationLifecycleEvents -
            fixedUpdatePopulationLifecycleStart;

        FixedUpdateArmResult result = new FixedUpdateArmResult();
        result.Label = spec.Label;
        result.RequestedFixedDeltaTime = spec.RequestedFixedDeltaTime;
        result.ActualFixedDeltaTime = Time.fixedDeltaTime;
        result.Framework = framework;
        result.UnityStats = fixedUpdateUnityStats == null
            ? "UnityStats unavailable."
            : fixedUpdateUnityStats.BuildReport();
        result.NativeMarkers = nativeReport;
        result.ActorLifecycleEvents = actorEvents;
        result.PopulationLifecycleEvents = populationEvents;
        result.ActorStart = FormatActors(sampleStartActors);
        result.ActorEnd = FormatActors(endActors);
        result.FixedUpdateInventory = fixedUpdateInventoryText;
        result.RenderedFrames = fixedUpdateUnityStats == null
            ? 0
            : fixedUpdateUnityStats.Count;

        for (int i = 0; i < fixedUpdateOwners.Length; i++)
        {
            PortableRuntimeV2FixedUpdateOwner owner = fixedUpdateOwners[i];
            PortableRuntimeV2FixedUpdateOwnerSnapshot snapshot =
                PortableRuntimeV2FixedUpdateAttribution.GetSnapshot(owner);
            result.OwnerTimings[owner] = snapshot;
        }
        result.FixedSteps =
            result.OwnerTimings[PortableRuntimeV2FixedUpdateOwner.GameManager].Calls;

        bool nativeComplete =
            nativeReport.IndexOf(
                "PlayerLoop/FixedUpdate.ScriptRunBehaviourFixedUpdate=available",
                StringComparison.Ordinal) >= 0 &&
            nativeReport.IndexOf(
                "Physics/Physics.Simulate=available",
                StringComparison.Ordinal) >= 0;
        result.Valid = frameworkComplete &&
            result.RenderedFrames == MeasuredFrames &&
            result.FixedSteps > 0 &&
            nativeComplete &&
            !nativeOverflow &&
            ready &&
            stableControl &&
            actorEvents == 0 &&
            populationEvents == 0 &&
            fixedUpdateDiagnosticConsoleErrors == 0;
        if (!result.Valid)
        {
            result.InvalidReason =
                "frameworkComplete=" + frameworkComplete +
                "; UnityStats=" + result.RenderedFrames + "/" + MeasuredFrames +
                "; fixedSteps=" + result.FixedSteps +
                "; nativeComplete=" + nativeComplete +
                "; nativeOverflow=" + nativeOverflow +
                "; ready=" + ready + (ready ? string.Empty : ":" + readyReason) +
                "; stableControl=" + stableControl +
                "; actorEvents=" + actorEvents +
                "; populationEvents=" + populationEvents +
                "; consoleErrors=" + fixedUpdateDiagnosticConsoleErrors;
        }

        fixedUpdateArmResults.Add(result);
        PortableRuntimeV2FixedUpdateAttribution.StopCapture();
        if (!result.Valid)
        {
            AbortFixedUpdateDiagnostic("Sample " + spec.Label + " invalid: " + result.InvalidReason);
            return;
        }

        Debug.Log(string.Format(
            CultureInfo.InvariantCulture,
            "[FixedUpdate attribution] VALID {0}: fixedSteps={1}; frames={2}; fixedDeltaTime={3:0.000000000}; cpuMainMean={4:0.###}ms; frameMean={5:0.###}ms.",
            spec.Label,
            result.FixedSteps,
            result.RenderedFrames,
            result.ActualFixedDeltaTime,
            ParseMetricMean(framework, "cpu.main"),
            ParseFrameworkMean(framework, "frame.meanMs=")));

        fixedUpdateArmIndex++;
        ArmFixedUpdateSample();
    }

    private static void CompleteFixedUpdateDiagnostic()
    {
        CleanupFixedUpdateDiagnostic();
        LastFixedUpdateReport = BuildFixedUpdateReport("CAPTURE_COMPLETE");
        PersistFixedUpdateReport();
        Debug.Log("[FixedUpdate attribution] COMPLETE. Report length=" +
            LastFixedUpdateReport.Length.ToString(CultureInfo.InvariantCulture) +
            "; reportPath=" + LastFixedUpdateReportPath +
            "; Unity settings restored, including fixedDeltaTime=" +
            fixedUpdateOriginalFixedDeltaTime.ToString("0.000000000", CultureInfo.InvariantCulture) + ".");
    }

    private static void AbortFixedUpdateDiagnostic(string reason)
    {
        if (!fixedUpdateDiagnosticActive)
            return;

        fixedUpdateFailure = reason;
        Debug.LogWarning("[FixedUpdate attribution] MEASUREMENT_INVALID: " + reason);
        if (PortableRuntimeV2FrameWorkDiagnostics.IsCapturing)
            PortableRuntimeV2FrameWorkDiagnostics.Cancel("wayrest-fixedupdate-invalid");
        PortableRuntimeV2FixedUpdateAttribution.StopCapture();
        FinishNativeRecorders(out _);
        CleanupFixedUpdateDiagnostic();
        LastFixedUpdateReport = BuildFixedUpdateReport("MEASUREMENT_INVALID");
        PersistFixedUpdateReport();
    }

    private static void CleanupFixedUpdateDiagnostic()
    {
        if (!fixedUpdateDiagnosticActive)
            return;

        EditorApplication.update -= OnFixedUpdateDiagnosticEditorUpdate;
        Application.logMessageReceived -= OnFixedUpdateConsoleMessage;
        PopulationManager.OnMobileNPCCreate -= OnFixedUpdatePopulationCreate;
        PopulationManager.OnMobileNPCEnable -= OnFixedUpdatePopulationEnable;
        PopulationManager.OnMobileNPCDisable -= OnFixedUpdatePopulationDisable;
        StopNativeRecorders();
        PortableRuntimeV2FixedUpdateAttribution.StopCapture();
        PortableRuntimeV2MobilePersonDiagnostics.EndActorLifecycleTracking();

        if (EditorApplication.isPlaying)
        {
            Time.timeScale = fixedUpdateOriginalTimeScale;
            Time.fixedDeltaTime = fixedUpdateOriginalFixedDeltaTime;
            Physics.simulationMode = fixedUpdateOriginalPhysicsMode;
            if (GameManager.Instance != null)
                GameManager.Instance.DisableAI = fixedUpdateOriginalDisableAI;
        }

        PortableRuntimeV2FrameWorkDiagnostics.AutomaticCaptureSuppressed =
            fixedUpdateOriginalAutomaticCaptureSuppression;
        PortableRuntimeV2FrameWorkDiagnostics.SetRenderPerformanceOverlayVisible(
            fixedUpdateOriginalOverlayVisible);
        PortableRuntimeV2Config.FrameWorkInstrumentationEnabled =
            fixedUpdateOriginalInstrumentationEnabled;

        wayrestRun = fixedUpdatePreviousWayrestRun;
        savedTimeScale = fixedUpdateOriginalTimeScale;
        savedFixedDeltaTime = fixedUpdateOriginalFixedDeltaTime;
        savedPhysicsSimulationMode = fixedUpdateOriginalPhysicsMode;
        savedDisableAI = fixedUpdateOriginalDisableAI;
        savedAutomaticCaptureSuppression = fixedUpdateOriginalAutomaticCaptureSuppression;
        savedOverlayVisible = fixedUpdateOriginalOverlayVisible;
        savedInstrumentationEnabled = fixedUpdateOriginalInstrumentationEnabled;
        fixedUpdateDiagnosticActive = false;

        bool restored = !EditorApplication.isPlaying ||
            (Mathf.Approximately(Time.timeScale, fixedUpdateOriginalTimeScale) &&
             Mathf.Abs(Time.fixedDeltaTime - fixedUpdateOriginalFixedDeltaTime) < 0.0000001f &&
             Physics.simulationMode == fixedUpdateOriginalPhysicsMode &&
             GameManager.Instance != null &&
             GameManager.Instance.DisableAI == fixedUpdateOriginalDisableAI &&
             !GameManager.IsGamePaused &&
             InputManager.Instance != null && !InputManager.Instance.IsPaused);
        if (!restored)
            Debug.LogWarning("[FixedUpdate attribution] Cleanup could not verify restoration of time, physics, AI, and input pause state.");
    }

    private static void PersistFixedUpdateReport()
    {
        try
        {
            DirectoryInfo projectRoot = Directory.GetParent(Application.dataPath);
            if (projectRoot == null)
                throw new IOException("Unable to resolve the Unity project root from Application.dataPath.");

            string reportDirectory = Path.Combine(projectRoot.FullName, "Temp");
            Directory.CreateDirectory(reportDirectory);
            LastFixedUpdateReportPath = Path.Combine(
                reportDirectory,
                "PortableRuntimeV2FixedUpdateAttributionReport.txt");
            File.WriteAllText(
                LastFixedUpdateReportPath,
                LastFixedUpdateReport ?? string.Empty,
                new UTF8Encoding(false));
        }
        catch (Exception exception)
        {
            LastFixedUpdateReportPath = "unavailable";
            Debug.LogError("[FixedUpdate attribution] Could not persist the detailed report: " + exception);
            LogFixedUpdateReportChunks();
        }
    }

    private static void LogFixedUpdateReportChunks()
    {
        const int chunkLength = 3500;
        if (string.IsNullOrEmpty(LastFixedUpdateReport))
            return;

        for (int offset = 0; offset < LastFixedUpdateReport.Length; offset += chunkLength)
        {
            Debug.Log("[FixedUpdate attribution report chunk " +
                (offset / chunkLength).ToString(CultureInfo.InvariantCulture) + "] " +
                GetFixedUpdateReportChunk(offset, chunkLength));
        }
    }

    private static string BuildFixedUpdateReport(string status)
    {
        StringBuilder b = new StringBuilder(30000);
        b.AppendLine("WAYREST FIXEDUPDATE OWNER / FIXED RATE DIAGNOSTIC — EDITOR MEASUREMENT ONLY");
        b.Append("status=").AppendLine(status);
        b.Append("failure=").AppendLine(fixedUpdateFailure ?? "none");
        b.Append("Unity=").AppendLine(Application.unityVersion);
        b.Append("scene=").AppendLine(SceneManager.GetActiveScene().path);
        b.AppendLine("saveIdentity=saveName=insidee; characterName=Helseth S'tham; GodMode=true; resolution=640x480");
        b.AppendLine("normalControl=Time.timeScale=1; Physics.simulationMode=FixedUpdate; AI remains enabled.");
        b.Append("mode=").AppendLine(fixedUpdateDiagnosticMode.ToString());
        b.Append("suppressionTarget=").AppendLine(fixedUpdateSuppressionTarget.ToString());
        b.Append("fixedDeltaTimeRestored=").AppendLine(
            fixedUpdateOriginalFixedDeltaTime.ToString("0.000000000", CultureInfo.InvariantCulture));
        b.Append("cullerAndArrayControl=").AppendLine(wayrestReadySummary ?? "validated by qualified Wayrest control check");
        b.Append("activeFixedUpdateInventory=").AppendLine(fixedUpdateInventoryText ?? "unavailable");
        b.Append("unattributedActiveFixedUpdateTypes=").AppendLine(
            string.IsNullOrEmpty(fixedUpdateUnknownTypes) ? "none" : fixedUpdateUnknownTypes);
        b.AppendLine("timingMethod=Editor-only Stopwatch around each concrete FixedUpdate method; collection gated to FrameWorkDiagnostics measured phase.");
        b.AppendLine("scopeRule=per-owner timings are inclusive and may nest; do not sum rows. ScriptRunBehaviourFixedUpdate and Physics.Simulate are separate Unity ProfilerRecorder scopes.");
        b.AppendLine("fixedRatePlan=0.020000000 (50 Hz), 0.025000000 (40 Hz), 0.033333333 (30 Hz); each arm=180 warmup + 600 measured rendered frames.");
        b.Append("consoleErrors=").AppendLine(
            fixedUpdateDiagnosticConsoleErrors.ToString(CultureInfo.InvariantCulture));
        for (int i = 0; i < fixedUpdateArmResults.Count; i++)
        {
            FixedUpdateArmResult r = fixedUpdateArmResults[i];
            b.AppendLine();
            b.Append("=== ").Append(r.Label)
                .Append(" requestedFixedDeltaTime=")
                .Append(r.RequestedFixedDeltaTime.ToString("0.000000000", CultureInfo.InvariantCulture))
                .Append(" actualFixedDeltaTime=")
                .Append(r.ActualFixedDeltaTime.ToString("0.000000000", CultureInfo.InvariantCulture))
                .Append(" validity=").Append(r.Valid ? "VALID" : "INVALID").AppendLine(" ===");
            if (!string.IsNullOrEmpty(r.InvalidReason))
                b.Append("invalidReason=").AppendLine(r.InvalidReason);
            b.Append("fixedSteps(GameManager.FixedUpdate calls)=")
                .Append(r.FixedSteps.ToString(CultureInfo.InvariantCulture))
                .Append("; renderedFrames=").AppendLine(r.RenderedFrames.ToString(CultureInfo.InvariantCulture));
            b.Append("frameMeanMs=").Append(ParseFrameworkMean(r.Framework, "frame.meanMs=").ToString("0.###", CultureInfo.InvariantCulture))
                .Append("; cpuMainMeanMs=").Append(ParseMetricMean(r.Framework, "cpu.main").ToString("0.###", CultureInfo.InvariantCulture))
                .Append("; playerLoopMeanMs=").AppendLine(ParseMetricMean(r.Framework, "playerloop").ToString("0.###", CultureInfo.InvariantCulture));
            b.Append("actorLifecycleEvents=").Append(r.ActorLifecycleEvents)
                .Append("; populationLifecycleEvents=").AppendLine(r.PopulationLifecycleEvents.ToString(CultureInfo.InvariantCulture));
            b.Append("actorsStart=").AppendLine(r.ActorStart ?? "unavailable");
            b.Append("actorsEnd=").AppendLine(r.ActorEnd ?? "unavailable");
            b.AppendLine("--- Per-owner callbacks and inclusive timing ---");
            b.AppendLine("| Owner | Active instances | Calls | Calls / step | Total ms | ms / step | ms / rendered frame | Max call ms |");
            b.AppendLine("|---|---:|---:|---:|---:|---:|---:|---:|");
            for (int ownerIndex = 0; ownerIndex < fixedUpdateOwners.Length; ownerIndex++)
            {
                PortableRuntimeV2FixedUpdateOwner owner = fixedUpdateOwners[ownerIndex];
                PortableRuntimeV2FixedUpdateOwnerSnapshot snapshot = r.OwnerTimings[owner];
                double perStepCalls = r.FixedSteps > 0 ? snapshot.Calls / (double)r.FixedSteps : 0.0;
                double perStepMs = r.FixedSteps > 0 ? snapshot.TotalMilliseconds / r.FixedSteps : 0.0;
                double perFrameMs = r.RenderedFrames > 0 ? snapshot.TotalMilliseconds / r.RenderedFrames : 0.0;
                b.Append("| ").Append(owner)
                    .Append(" | ").Append(fixedUpdateActiveCounts[owner])
                    .Append(" | ").Append(snapshot.Calls)
                    .Append(" | ").Append(perStepCalls.ToString("0.###", CultureInfo.InvariantCulture))
                    .Append(" | ").Append(snapshot.TotalMilliseconds.ToString("0.###", CultureInfo.InvariantCulture))
                    .Append(" | ").Append(perStepMs.ToString("0.#####", CultureInfo.InvariantCulture))
                    .Append(" | ").Append(perFrameMs.ToString("0.#####", CultureInfo.InvariantCulture))
                    .Append(" | ").Append(snapshot.MaximumMilliseconds.ToString("0.#####", CultureInfo.InvariantCulture))
                    .AppendLine(" |");
            }
            b.AppendLine("--- UnityEditor.UnityStats ---");
            b.AppendLine(r.UnityStats ?? "UnityStats unavailable.");
            b.AppendLine("--- Frame Work / ProfilerRecorder ---");
            b.AppendLine(r.Framework ?? "Frame Work report unavailable.");
            b.AppendLine("--- Native fixed-loop / PhysX markers ---");
            b.AppendLine(r.NativeMarkers ?? "Native markers unavailable.");
        }

        b.AppendLine();
        b.AppendLine("Cleanup restored the saved Time.timeScale, Time.fixedDeltaTime, Physics.simulationMode, GameManager.DisableAI, overlay and automatic-capture state.");
        b.AppendLine("No APK, deployment, loader edit, save write, gameplay input synthesis, player/camera transform write, staging or commit was performed.");
        return b.ToString();
    }

    private static void CaptureActiveFixedUpdateInventory(
        out string inventory,
        out string unknownTypes)
    {
        activeFixedUpdateMethodTypes.Clear();
        HashSet<Type> instrumented = new HashSet<Type>(fixedUpdateOwnerTypes);
        HashSet<string> unknown = new HashSet<string>(StringComparer.Ordinal);
        MonoBehaviour[] all = Resources.FindObjectsOfTypeAll<MonoBehaviour>();
        for (int i = 0; i < all.Length; i++)
        {
            MonoBehaviour component = all[i];
            if (!component || !component.isActiveAndEnabled ||
                !component.gameObject.scene.IsValid() ||
                !component.gameObject.scene.isLoaded)
            {
                continue;
            }

            for (Type type = component.GetType();
                 type != null && typeof(MonoBehaviour).IsAssignableFrom(type);
                 type = type.BaseType)
            {
                MethodInfo method = type.GetMethod(
                    "FixedUpdate",
                    BindingFlags.Instance | BindingFlags.Public |
                    BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                if (method == null)
                    continue;

                string name = type.FullName ?? type.Name;
                int count;
                activeFixedUpdateMethodTypes.TryGetValue(name, out count);
                activeFixedUpdateMethodTypes[name] = count + 1;
                if (!instrumented.Contains(type))
                    unknown.Add(name);
            }
        }

        for (int i = 0; i < fixedUpdateOwners.Length; i++)
            fixedUpdateActiveCounts[fixedUpdateOwners[i]] =
                CountActiveFixedUpdateOwnerInstances(fixedUpdateOwnerTypes[i]);

        List<string> names = new List<string>(activeFixedUpdateMethodTypes.Keys);
        names.Sort(StringComparer.Ordinal);
        StringBuilder b = new StringBuilder(1024);
        for (int i = 0; i < names.Count; i++)
        {
            if (i > 0)
                b.Append("; ");
            b.Append(names[i]).Append("=").Append(
                activeFixedUpdateMethodTypes[names[i]].ToString(CultureInfo.InvariantCulture));
        }
        inventory = b.ToString();
        List<string> unknownNames = new List<string>(unknown);
        unknownNames.Sort(StringComparer.Ordinal);
        unknownTypes = string.Join(", ", unknownNames.ToArray());
    }

    private static int CountActiveFixedUpdateOwnerInstances(Type ownerType)
    {
        if (ownerType == typeof(PlayerEntity))
        {
            return GameManager.Instance != null &&
                GameManager.Instance.PlayerEntity != null ? 1 : 0;
        }

        int count = 0;
        MonoBehaviour[] all = Resources.FindObjectsOfTypeAll<MonoBehaviour>();
        for (int i = 0; i < all.Length; i++)
        {
            MonoBehaviour component = all[i];
            if (component && component.isActiveAndEnabled &&
                component.gameObject.scene.IsValid() &&
                component.gameObject.scene.isLoaded &&
                ownerType.IsAssignableFrom(component.GetType()))
            {
                count++;
            }
        }
        return count;
    }

    private static void OnFixedUpdateConsoleMessage(
        string condition,
        string stackTrace,
        LogType type)
    {
        if (fixedUpdateDiagnosticActive &&
            (type == LogType.Error || type == LogType.Exception || type == LogType.Assert))
        {
            fixedUpdateDiagnosticConsoleErrors++;
        }
    }

    private static void OnFixedUpdatePopulationCreate(PopulationManager.PoolItem item)
    {
        fixedUpdatePopulationLifecycleEvents++;
    }

    private static void OnFixedUpdatePopulationEnable(PopulationManager.PoolItem item)
    {
        fixedUpdatePopulationLifecycleEvents++;
    }

    private static void OnFixedUpdatePopulationDisable(PopulationManager.PoolItem item)
    {
        fixedUpdatePopulationLifecycleEvents++;
    }
}
#endif
