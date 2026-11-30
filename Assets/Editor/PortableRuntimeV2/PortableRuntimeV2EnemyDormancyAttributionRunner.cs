#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.MagicAndEffects;
using DaggerfallWorkshop.Game.Serialization;
using DaggerfallWorkshop.Game.Utility.ModSupport;
using DaggerfallWorkshop.PortableRuntimeV2;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;
using UnityEngine.SceneManagement;
using Unity.Profiling;
using Unity.Profiling.LowLevel.Unsafe;

/// <summary>
/// Fixed-pose, Editor-only attribution of two source-proven no-op callbacks on
/// the accepted Wayrest insidee save. The Tier-1 sensing candidate remains
/// active; all deeper callback switches are off by default and restored off.
/// </summary>
public static class PortableRuntimeV2EnemyDormancyAttributionRunner
{
    private const string MenuPath =
        "Daggerfall Tools/Portable Runtime V2/Diagnostics/Start Wayrest Enemy Callback Attribution";
    private const string GameScenePath = "Assets/Scenes/DaggerfallUnityGame.unity";
    private const string SelectionModeKey = "Codex.DFU.LoadLatest.SelectionMode";
    private const string SaveResultKey = "Codex.DFU.LoadLatest.Result";
    private const string SaveKey = "Codex.DFU.LoadLatest.SaveKey";
    private const string SaveNameKey = "Codex.DFU.LoadLatest.SaveName";
    private const string CharacterKey = "Codex.DFU.LoadLatest.Character";
    private const string ExpectedSaveName = "insidee";
    private const string ExpectedCharacterName = "Helseth S'tham";
    private const int ExpectedEnemyRoots = 166;
    private const int ExpectedSourceEligible = 165;
    private const int ExpectedDormant = 100;
    private const int RequiredStableFrames = 120;
    private const int WarmupFrames = 180;
    private const int MeasuredFrames = 600;
    private const int MaximumStabilizationFrames = 30000;
    private const int ProfilerRecorderCapacity = 16384;
    private const double MaximumRunSeconds = 1200.0;
    private const ulong ExpectedLoadIdHash = 0x86FA81F5B56D145AUL;

    [Flags]
    private enum CandidateSwitch
    {
        None = 0,
        EnemyAttackUpdate = 1,
        EntityDispatch = 2,
    }

    private struct SampleSpec
    {
        internal string Label;
        internal CandidateSwitch Switches;
        internal string Bracket;
        internal string Position;
    }

    private sealed class ActorRecord
    {
        internal DaggerfallEnemy Enemy;
        internal DaggerfallEntityBehaviour EntityBehaviour;
        internal EnemyEntity Entity;
        internal EnemySenses Senses;
        internal EnemyMotor Motor;
        internal EnemyAttack Attack;
        internal EnemySounds Sounds;
        internal DaggerfallMobileUnit Mobile;
        internal EntityEffectManager Effects;
        internal CharacterController Controller;
        internal Collider Collider;
        internal ulong LoadId;
        internal bool QuestSpawn;
        internal int EntityType;
        internal int CareerIndex;
        internal int MobileType;
        internal int GameObjectId;
        internal int EntityBehaviourId;
        internal int TargetId;
        internal int SecondaryTargetId;
        internal int CurrentHealth;
        internal int EffectCount;
        internal int MobileState;
        internal bool HasReadySpell;
        internal bool DoMeleeDamage;
        internal bool ShootArrow;
        internal bool Dormant;
        internal bool AttackCandidate;
        internal bool EntityCandidate;
        internal Vector3 Position;
        internal Quaternion Rotation;
    }

    private sealed class UnityStatsCapture
    {
        internal readonly int[] Batches = new int[MeasuredFrames];
        internal readonly int[] DrawCalls = new int[MeasuredFrames];
        internal readonly int[] SetPass = new int[MeasuredFrames];
        internal readonly int[] Triangles = new int[MeasuredFrames];
        internal readonly float[] FrameMilliseconds = new float[MeasuredFrames];
        internal int Count;
        internal int LastFrame = -1;

        internal bool Add(int frame)
        {
            if (Count >= MeasuredFrames ||
                (LastFrame >= 0 && frame != LastFrame + 1))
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
            StringBuilder text = new StringBuilder(512);
            text.Append("UnityEditor.UnityStats samples=").Append(Count).AppendLine();
            AppendIntSummary(text, "batches", Batches, Count);
            AppendIntSummary(text, "drawCalls", DrawCalls, Count);
            AppendIntSummary(text, "setPass", SetPass, Count);
            AppendIntSummary(text, "triangles", Triangles, Count);
            AppendFloatSummary(text, "frameMs", FrameMilliseconds, Count);
            return text.ToString();
        }
    }

    private sealed class NativeRecorder
    {
        internal ProfilerRecorderDescription Description;
        internal ProfilerRecorder Recorder;
        internal bool Started;
    }

    private sealed class SampleResult
    {
        internal SampleSpec Spec;
        internal bool Valid;
        internal int Frames;
        internal long FixedSteps;
        internal string Framework;
        internal string CallbackCounts;
        internal string UnityStats;
        internal string Queries;
        internal string SourceCalls;
        internal string NativeTimings;
        internal long AttackSkips;
        internal long EntityUpdateSkips;
        internal long EntityFixedSkips;
        internal long SenseSkips;
        internal long Wakes;
        internal long Sleeps;
        internal double FrameMeanMs;
        internal double FrameP95Ms;
        internal double MainMeanMs;
        internal double MainP95Ms;
    }

    private enum Phase
    {
        Idle,
        Stabilizing,
        Capturing,
        Complete,
        Invalid,
    }

    private static readonly List<ActorRecord> actors = new List<ActorRecord>(ExpectedEnemyRoots);
    private static readonly List<SampleSpec> samples = new List<SampleSpec>(9);
    private static readonly List<SampleResult> results = new List<SampleResult>(9);
    private static readonly List<ProfilerRecorderDescription> availableMarkers =
        new List<ProfilerRecorderDescription>();
    private static readonly List<NativeRecorder> nativeRecorders = new List<NativeRecorder>();
    private static readonly string[] NativeMarkerNames =
    {
        "PlayerLoop/FixedUpdate.PhysicsFixedUpdate",
        "PlayerLoop/FixedUpdate.ScriptRunBehaviourFixedUpdate",
        "Physics/Physics.Simulate",
        "Physics/PxScene.simulate",
        "Physics/Physics.FetchResults",
    };

    private static Phase phase;
    private static bool runnerActive;
    private static bool cleaningUp;
    private static bool savedAutoCaptureSuppression;
    private static bool savedDormancyEnabled;
    private static bool savedAttackSkip;
    private static bool savedEntitySkip;
    private static bool savedInstrumentationEnabled;
    private static bool savedOverlayVisible;
    private static float savedTimeScale;
    private static float savedFixedDeltaTime;
    private static SimulationMode savedPhysicsMode;
    private static Transform playerTransform;
    private static Transform cameraTransform;
    private static Vector3 savedPlayerPosition;
    private static Quaternion savedPlayerRotation;
    private static Vector3 savedCameraPosition;
    private static Quaternion savedCameraRotation;
    private static string readyFingerprint;
    private static string failureReason;
    private static string initialDormancySummary;
    private static UnityStatsCapture unityStats;
    private static int currentSampleIndex;
    private static int stableFrames;
    private static int stabilizationFrames;
    private static int lastProcessedFrame = -1;
    private static int captureStartFrame = -1;
    private static long attackSkipStart;
    private static long entityUpdateSkipStart;
    private static long entityFixedSkipStart;
    private static long senseSkipStart;
    private static long wakeStart;
    private static long sleepStart;
    private static double runStartedAt;
    private static int newConsoleErrors;
    private static bool sourceTimingStarted;
    private static bool sawCapture;
    private static bool nativeRecorderOverflow;
    private static ulong loadIdHash;
    private static ulong packedLoadIdHash;
    private static ulong semanticHash;
    private static int attackCandidateCount;
    private static int entityCandidateCount;
    private static int entityBehaviourCount;
    private static int motorCount;
    private static int sensesCount;
    private static int attackCount;
    private static int soundsCount;
    private static int mobileCount;
    private static int effectsCount;
    private static string sourceEligibleComponentCounts;

    public static string LastReport { get; private set; }

    public static int LastReportLength
    {
        get { return LastReport == null ? 0 : LastReport.Length; }
    }

    public static string GetReportChunk(int offset, int length)
    {
        if (string.IsNullOrEmpty(LastReport) || offset < 0 || length <= 0 || offset >= LastReport.Length)
            return string.Empty;
        return LastReport.Substring(offset, Math.Min(length, LastReport.Length - offset));
    }

    [MenuItem(MenuPath)]
    private static void Start()
    {
        if (runnerActive)
        {
            Debug.LogWarning("[Enemy attribution] A run is already active.");
            return;
        }

        string reason;
        if (!TryValidateReadySession(out reason))
        {
            Debug.LogWarning("[Enemy attribution] Refused to start: " + reason);
            return;
        }

        if (PortableRuntimeV2DungeonEnemyDormancy.Enabled ||
            PortableRuntimeV2DungeonEnemyDormancy.SkipDormantEnemyAttackUpdate ||
            PortableRuntimeV2DungeonEnemyDormancy.SkipDormantEntityDispatch)
        {
            Debug.LogWarning("[Enemy attribution] Refused to start because the dormancy experiment is already active.");
            return;
        }

        savedAutoCaptureSuppression = SessionState.GetBool(
            CodexStartAndLoadLatestSave.OriginalAutoCaptureSuppressionKey,
            PortableRuntimeV2FrameWorkDiagnostics.AutomaticCaptureSuppressed);
        savedDormancyEnabled = PortableRuntimeV2DungeonEnemyDormancy.Enabled;
        savedAttackSkip = PortableRuntimeV2DungeonEnemyDormancy.SkipDormantEnemyAttackUpdate;
        savedEntitySkip = PortableRuntimeV2DungeonEnemyDormancy.SkipDormantEntityDispatch;
        savedInstrumentationEnabled = PortableRuntimeV2Config.FrameWorkInstrumentationEnabled;
        savedOverlayVisible = PortableRuntimeV2FrameWorkDiagnostics.IsRenderPerformanceOverlayVisible;
        savedTimeScale = Time.timeScale;
        savedFixedDeltaTime = Time.fixedDeltaTime;
        savedPhysicsMode = Physics.simulationMode;
        playerTransform = GameManager.Instance.PlayerEntityBehaviour.transform;
        cameraTransform = GameManager.Instance.MainCamera.transform;
        savedPlayerPosition = playerTransform.position;
        savedPlayerRotation = playerTransform.rotation;
        savedCameraPosition = cameraTransform.position;
        savedCameraRotation = cameraTransform.rotation;
        readyFingerprint = BuildReadyFingerprint();

        samples.Clear();
        results.Clear();
        actors.Clear();
        LastReport = null;
        failureReason = null;
        initialDormancySummary = null;
        attackCandidateCount = 0;
        entityCandidateCount = 0;
        stableFrames = 0;
        stabilizationFrames = 0;
        lastProcessedFrame = -1;
        currentSampleIndex = 0;
        newConsoleErrors = 0;
        sourceTimingStarted = false;
        sawCapture = false;
        nativeRecorderOverflow = false;
        loadIdHash = 0;
        packedLoadIdHash = 0;
        semanticHash = 0;
        sourceEligibleComponentCounts = null;
        runStartedAt = EditorApplication.timeSinceStartup;

        samples.Add(new SampleSpec { Label = "attack-A1", Switches = CandidateSwitch.None, Bracket = "EnemyAttack.Update", Position = "A1" });
        samples.Add(new SampleSpec { Label = "attack-B", Switches = CandidateSwitch.EnemyAttackUpdate, Bracket = "EnemyAttack.Update", Position = "B" });
        samples.Add(new SampleSpec { Label = "attack-A2", Switches = CandidateSwitch.None, Bracket = "EnemyAttack.Update", Position = "A2" });
        samples.Add(new SampleSpec { Label = "entity-A1", Switches = CandidateSwitch.None, Bracket = "DaggerfallEntityBehaviour dispatch", Position = "A1" });
        samples.Add(new SampleSpec { Label = "entity-B", Switches = CandidateSwitch.EntityDispatch, Bracket = "DaggerfallEntityBehaviour dispatch", Position = "B" });
        samples.Add(new SampleSpec { Label = "entity-A2", Switches = CandidateSwitch.None, Bracket = "DaggerfallEntityBehaviour dispatch", Position = "A2" });

        PortableRuntimeV2FrameWorkDiagnostics.AutomaticCaptureSuppressed = true;
        PortableRuntimeV2DungeonEnemyDormancy.Enabled = true;
        PortableRuntimeV2DungeonEnemyDormancy.ResetDiagnostics();
        runnerActive = true;
        phase = Phase.Stabilizing;
        Application.logMessageReceived += OnConsoleMessage;
        EditorApplication.update += OnEditorUpdate;
        EditorApplication.playModeStateChanged += OnPlayModeStateChanged;

        Debug.Log("[Enemy attribution] Stabilizing the metadata-validated insidee session and the existing Tier-1 classifier. No gameplay input, transform writes, or save writes are used.");
    }

    [MenuItem(MenuPath, true)]
    private static bool ValidateStart()
    {
        return !runnerActive && EditorApplication.isPlaying && !EditorApplication.isPaused;
    }

    private static bool TryValidateReadySession(out string reason)
    {
        reason = null;
        GameManager manager = GameManager.Instance;
        DaggerfallUI ui = DaggerfallUI.Instance;
        SaveLoadManager saveLoad = SaveLoadManager.Instance;
        ModManager mods = ModManager.Instance;
        int saveKey = SessionState.GetInt(SaveKey, -1);
        string topWindow = ui == null || ui.UserInterfaceManager == null || ui.UserInterfaceManager.TopWindow == null
            ? string.Empty
            : ui.UserInterfaceManager.TopWindow.GetType().Name;

        if (!EditorApplication.isPlaying || EditorApplication.isPaused ||
            SceneManager.GetActiveScene().path != GameScenePath ||
            manager == null || !manager.IsReady || !manager.IsPlayingGame() ||
            DaggerfallUnity.Instance == null || !DaggerfallUnity.Instance.IsReady || !DaggerfallUnity.Instance.IsPathValidated ||
            saveLoad == null || !saveLoad.IsReady() || saveLoad.LoadInProgress)
            reason = "gameplay scene, game/path readiness, or SaveLoadManager health check failed";
        else if (SessionState.GetString(SelectionModeKey, string.Empty) != "wayrest-insidee-attribution" ||
            !SessionState.GetString(SaveResultKey, string.Empty).StartsWith("PASS;", StringComparison.Ordinal) ||
            SessionState.GetString(SaveNameKey, string.Empty) != ExpectedSaveName ||
            SessionState.GetString(CharacterKey, string.Empty) != ExpectedCharacterName ||
            saveKey < 0 || manager.PlayerEntity == null || manager.PlayerEntity.Name != ExpectedCharacterName ||
            saveLoad.FindSaveFolderByNames(ExpectedCharacterName, ExpectedSaveName) != saveKey)
            reason = "the validated save identity is not saveName=insidee / characterName=Helseth S'tham";
        else if (topWindow != "DaggerfallHUD" || !manager.PlayerEntity.GodMode)
            reason = "HUD or pre-READY GodMode state is not valid";
        else if (Screen.width != 640 || Screen.height != 480)
            reason = "Game View resolution is not 640x480";
        else if (mods == null || !mods.Initialized || mods.LoadedModCount != 0 ||
            DaggerfallUnity.Settings.AssetInjection)
            reason = "mods are loaded or AssetInjection is enabled";
        else if (manager.StreamingWorld == null || !manager.StreamingWorld.IsReady || manager.StreamingWorld.IsInit)
            reason = "StreamingWorld is not ready and idle";
        else if (!PortableRuntimeV2Config.FrameWorkInstrumentationEnabled ||
            PortableRuntimeV2FrameWorkDiagnostics.IsCapturing ||
            PortableRuntimeV2EnemyPhysicsQueryDiagnostics.IsCapturing)
            reason = "Frame Work instrumentation is disabled or another diagnostics capture is active";
        else if (manager.PlayerEntityBehaviour == null || manager.MainCamera == null)
            reason = "player or main camera reference is missing";

        if (reason != null)
            return false;

        Vector3 expectedPlayerPosition = new Vector3(49.2f, 26.56f, 25.4f);
        Quaternion expectedPlayerRotation = new Quaternion(0f, 0.72897f, 0f, -0.68455f);
        Vector3 expectedCameraPosition = new Vector3(49.2f, 27.46f, 25.4f);
        Quaternion expectedCameraRotation = new Quaternion(0.00956f, 0.72890f, 0.01018f, -0.68448f);
        if (Vector3.Distance(manager.PlayerEntityBehaviour.transform.position, expectedPlayerPosition) > 0.01f ||
            Quaternion.Angle(manager.PlayerEntityBehaviour.transform.rotation, expectedPlayerRotation) > 0.1f ||
            Vector3.Distance(manager.MainCamera.transform.position, expectedCameraPosition) > 0.01f ||
            Quaternion.Angle(manager.MainCamera.transform.rotation, expectedCameraRotation) > 0.1f)
        {
            reason = "the saved Wayrest player/camera pose does not match the accepted control";
            return false;
        }

        return true;
    }

    private static string BuildReadyFingerprint()
    {
        GameManager manager = GameManager.Instance;
        DaggerfallUI ui = DaggerfallUI.Instance;
        string top = ui.UserInterfaceManager.TopWindow.GetType().Name;
        return string.Format(
            CultureInfo.InvariantCulture,
            "scene={0}; topWindow={1}; saveKey={2}; saveName={3}; character={4}; resolution={5}x{6}; playerPosition={7}; playerRotation={8}; cameraPosition={9}; cameraRotation={10}; GodMode={11}",
            SceneManager.GetActiveScene().path,
            top,
            SessionState.GetInt(SaveKey, -1),
            SessionState.GetString(SaveNameKey, string.Empty),
            SessionState.GetString(CharacterKey, string.Empty),
            Screen.width,
            Screen.height,
            FormatVector(manager.PlayerEntityBehaviour.transform.position),
            FormatQuaternion(manager.PlayerEntityBehaviour.transform.rotation),
            FormatVector(manager.MainCamera.transform.position),
            FormatQuaternion(manager.MainCamera.transform.rotation),
            manager.PlayerEntity.GodMode);
    }

    private static void OnEditorUpdate()
    {
        if (!runnerActive || cleaningUp)
            return;

        if (newConsoleErrors > 0)
        {
            Abort("Unity Console received a new error, exception, or assert during the run.");
            return;
        }
        if (EditorApplication.timeSinceStartup - runStartedAt > MaximumRunSeconds)
        {
            Abort("the bounded 1200-second run limit elapsed");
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

        if (phase == Phase.Capturing)
            UpdateCapture();
    }

    private static bool ValidateFixedControlInvariants(out string reason)
    {
        reason = null;
        GameManager manager = GameManager.Instance;
        DaggerfallUI ui = DaggerfallUI.Instance;
        SaveLoadManager saveLoad = SaveLoadManager.Instance;
        if (manager == null || !manager.IsReady || !manager.IsPlayingGame() ||
            DaggerfallUnity.Instance == null || !DaggerfallUnity.Instance.IsReady || !DaggerfallUnity.Instance.IsPathValidated ||
            saveLoad == null || !saveLoad.IsReady() || saveLoad.LoadInProgress)
            reason = "gameplay readiness or save loading changed";
        else if (SceneManager.GetActiveScene().path != GameScenePath ||
            SessionState.GetInt(SaveKey, -1) < 0 ||
            SessionState.GetString(SaveNameKey, string.Empty) != ExpectedSaveName ||
            SessionState.GetString(CharacterKey, string.Empty) != ExpectedCharacterName ||
            SessionState.GetString(SelectionModeKey, string.Empty) != "wayrest-insidee-attribution")
            reason = "scene or save identity changed";
        else if (ui == null || ui.UserInterfaceManager == null || ui.UserInterfaceManager.TopWindow == null ||
            ui.UserInterfaceManager.TopWindow.GetType().Name != "DaggerfallHUD" ||
            manager.PlayerEntity == null || !manager.PlayerEntity.GodMode ||
            InputManager.Instance == null || InputManager.Instance.IsPaused)
            reason = "HUD, GodMode, or pause state changed";
        else if (Screen.width != 640 || Screen.height != 480)
            reason = "640x480 Game View resolution changed";
        else if (manager.StreamingWorld == null || !manager.StreamingWorld.IsReady || manager.StreamingWorld.IsInit)
            reason = "StreamingWorld stopped being ready and idle";
        else if (!Mathf.Approximately(Time.timeScale, savedTimeScale) ||
            !Mathf.Approximately(Time.fixedDeltaTime, savedFixedDeltaTime) ||
            Physics.simulationMode != savedPhysicsMode)
            reason = "time scale, fixed timestep, or physics simulation mode changed";
        else if (playerTransform == null || cameraTransform == null ||
            Vector3.Distance(playerTransform.position, savedPlayerPosition) > 0.0001f ||
            Quaternion.Angle(playerTransform.rotation, savedPlayerRotation) > 0.01f ||
            Vector3.Distance(cameraTransform.position, savedCameraPosition) > 0.0001f ||
            Quaternion.Angle(cameraTransform.rotation, savedCameraRotation) > 0.01f)
            reason = "the read-only player/camera pose fingerprint changed";
        else if (PortableRuntimeV2Config.FrameWorkInstrumentationEnabled != savedInstrumentationEnabled ||
            PortableRuntimeV2FrameWorkDiagnostics.IsRenderPerformanceOverlayVisible != savedOverlayVisible)
            reason = "diagnostic instrumentation or overlay state changed";

        if (reason == null)
            return true;
        return false;
    }

    private static void UpdateStabilization()
    {
        int frame = Time.frameCount;
        if (frame == lastProcessedFrame)
            return;
        lastProcessedFrame = frame;
        stabilizationFrames++;
        if (stabilizationFrames > MaximumStabilizationFrames)
        {
            Abort("the accepted 165-eligible / 100-dormant cohort did not settle within 30000 frames");
            return;
        }

        string summary = PortableRuntimeV2DungeonEnemyDormancy.GetDiagnosticSummary();
        if (!HasAcceptedTierOneCohort(summary))
        {
            stableFrames = 0;
            return;
        }

        if (actors.Count == 0)
        {
            string reason;
            if (!BuildActorCohort(out reason))
            {
                Abort("could not validate the accepted enemy identity cohort: " + reason);
                return;
            }
            initialDormancySummary = summary;
            Debug.Log(string.Format(
                CultureInfo.InvariantCulture,
                "[Enemy attribution] Cohort identified: roots={0}; sourceEligible={1}; dormant={2}; attackCandidates={3}; entityDispatchCandidates={4}; LoadID FNV64=0x{5:X16}; tuple FNV64=0x{6:X16}.",
                actors.Count,
                PortableRuntimeV2DungeonEnemyDormancy.SourceEligibleActorCount,
                PortableRuntimeV2DungeonEnemyDormancy.DormantActorCount,
                attackCandidateCount,
                entityCandidateCount,
                loadIdHash,
                semanticHash));
        }

        string actorReason;
        if (!ValidateActorCohort(out actorReason))
        {
            Abort("actor cohort changed during stabilization: " + actorReason);
            return;
        }

        stableFrames++;
        if (stableFrames < RequiredStableFrames)
            return;

        sourceEligibleComponentCounts = BuildComponentCounts();
        if (attackCandidateCount <= 0 || entityCandidateCount <= 0)
        {
            Abort("one or both individually safe callback paths have no eligible actor calls to measure");
            return;
        }

        DiscoverNativeMarkers();
        Debug.Log("[Enemy attribution] READY after 120 stable frames: " + readyFingerprint +
            "; Tier-1=" + initialDormancySummary);
        ArmCurrentSample();
    }

    private static bool HasAcceptedTierOneCohort(string summary)
    {
        return PortableRuntimeV2DungeonEnemyDormancy.Enabled &&
            PortableRuntimeV2DungeonEnemyDormancy.SourceEligibleActorCount == ExpectedSourceEligible &&
            PortableRuntimeV2DungeonEnemyDormancy.DormantActorCount == ExpectedDormant &&
            summary.IndexOf("markerCacheValid=True", StringComparison.Ordinal) >= 0 &&
            summary.IndexOf("markerCount=167", StringComparison.Ordinal) >= 0 &&
            summary.IndexOf("cachedActors=166", StringComparison.Ordinal) >= 0 &&
            summary.IndexOf("sourceEligible=165", StringComparison.Ordinal) >= 0 &&
            summary.IndexOf("sourceRejected=1", StringComparison.Ordinal) >= 0 &&
            summary.IndexOf("dormant=100", StringComparison.Ordinal) >= 0 &&
            summary.IndexOf("targetIndexValid=True", StringComparison.Ordinal) >= 0 &&
            summary.IndexOf("targetedActors=0", StringComparison.Ordinal) >= 0;
    }

    private static bool BuildActorCohort(out string reason)
    {
        reason = null;
        DaggerfallEnemy[] found = UnityEngine.Object.FindObjectsOfType<DaggerfallEnemy>();
        actors.Clear();
        for (int i = 0; i < found.Length; i++)
        {
            DaggerfallEnemy enemy = found[i];
            if (!enemy || !enemy.gameObject.scene.IsValid() ||
                enemy.gameObject.scene.path != GameScenePath)
                continue;

            ActorRecord actor = new ActorRecord();
            actor.Enemy = enemy;
            actor.EntityBehaviour = enemy.GetComponent<DaggerfallEntityBehaviour>();
            actor.Entity = actor.EntityBehaviour != null ? actor.EntityBehaviour.Entity as EnemyEntity : null;
            actor.Senses = enemy.GetComponent<EnemySenses>();
            actor.Motor = enemy.GetComponent<EnemyMotor>();
            actor.Attack = enemy.GetComponent<EnemyAttack>();
            actor.Sounds = enemy.GetComponent<EnemySounds>();
            actor.Mobile = enemy.MobileUnit as DaggerfallMobileUnit;
            actor.Effects = enemy.GetComponent<EntityEffectManager>();
            actor.Controller = enemy.GetComponent<CharacterController>();
            actor.Collider = enemy.GetComponent<Collider>();

            if (!actor.EntityBehaviour || actor.Entity == null || !actor.Senses || !actor.Motor ||
                !actor.Attack || !actor.Mobile || !actor.Effects || !actor.Controller ||
                !actor.Collider || !enemy.isActiveAndEnabled || !actor.Senses.isActiveAndEnabled ||
                !actor.Motor.isActiveAndEnabled || !actor.Attack.isActiveAndEnabled ||
                !actor.EntityBehaviour.isActiveAndEnabled || !actor.Mobile.isActiveAndEnabled ||
                !actor.Effects.isActiveAndEnabled || !actor.Controller.enabled || !actor.Collider.enabled)
            {
                reason = "a live enemy root is missing a required component or enabled gameplay component";
                return false;
            }

            CaptureActorValues(actor);
            actors.Add(actor);
        }

        actors.Sort((a, b) => a.LoadId.CompareTo(b.LoadId));
        if (actors.Count != ExpectedEnemyRoots)
        {
            reason = "enemy root count was " + actors.Count + ", expected " + ExpectedEnemyRoots;
            return false;
        }

        HashSet<ulong> ids = new HashSet<ulong>();
        ulong idHash = 14695981039346656037UL;
        ulong packedIdHash = 14695981039346656037UL;
        ulong tupleHash = 14695981039346656037UL;
        for (int i = 0; i < actors.Count; i++)
        {
            ActorRecord actor = actors[i];
            if (actor.LoadId == 0 || !ids.Add(actor.LoadId))
            {
                reason = "a LoadID was zero or duplicated";
                return false;
            }

            HashAdd(ref idHash, actor.LoadId);
            HashAddPacked(ref packedIdHash, actor.LoadId);
            HashAdd(ref tupleHash, actor.LoadId);
            HashAdd(ref tupleHash, actor.QuestSpawn ? 1UL : 0UL);
            HashAdd(ref tupleHash, unchecked((uint)actor.EntityType));
            HashAdd(ref tupleHash, unchecked((uint)actor.CareerIndex));
            HashAdd(ref tupleHash, unchecked((uint)actor.MobileType));

            if (actor.Dormant)
            {
                if (actor.QuestSpawn || actor.Senses.Target != null ||
                    actor.Senses.SecondaryTarget != null || actor.Effects.EffectCount != 0 ||
                    actor.Effects.HasReadySpell || actor.Mobile.DoMeleeDamage || actor.Mobile.ShootArrow)
                {
                    reason = "a dormant candidate was quested, targeted, effect-bearing, or on an attack frame";
                    return false;
                }

                actor.AttackCandidate = true;
                attackCandidateCount++;
                actor.EntityCandidate = actor.Entity.GetType() == typeof(EnemyEntity) &&
                    !(actor.Entity.EntityType == EntityTypes.EnemyClass &&
                      actor.Entity.CareerIndex == (int)MobileTypes.Knight_CityWatch - 128);
                if (actor.EntityCandidate)
                    entityCandidateCount++;
            }
        }

        loadIdHash = idHash;
        packedLoadIdHash = packedIdHash;
        semanticHash = tupleHash;
        if (loadIdHash != ExpectedLoadIdHash && packedLoadIdHash != ExpectedLoadIdHash)
        {
            reason = string.Format(
                CultureInfo.InvariantCulture,
                "sorted LoadID hashes (bytewise 0x{0:X16}, packed 0x{1:X16}) did not match accepted 0x{2:X16}",
                loadIdHash,
                packedLoadIdHash,
                ExpectedLoadIdHash);
            return false;
        }
        if (attackCandidateCount != ExpectedDormant || entityCandidateCount != ExpectedDormant)
        {
            reason = string.Format(
                CultureInfo.InvariantCulture,
                "safe callback candidate counts were EnemyAttack.Update={0}, entity-dispatch={1}, expected both {2}",
                attackCandidateCount,
                entityCandidateCount,
                ExpectedDormant);
            return false;
        }

        return true;
    }

    private static void CaptureActorValues(ActorRecord actor)
    {
        actor.LoadId = actor.Enemy.LoadID;
        actor.QuestSpawn = actor.Enemy.QuestSpawn;
        actor.EntityType = (int)actor.Entity.EntityType;
        actor.CareerIndex = actor.Entity.CareerIndex;
        actor.MobileType = (int)actor.Entity.MobileEnemy.ID;
        actor.GameObjectId = actor.Enemy.gameObject.GetInstanceID();
        actor.EntityBehaviourId = actor.EntityBehaviour.GetInstanceID();
        actor.TargetId = actor.Senses.Target != null ? actor.Senses.Target.GetInstanceID() : 0;
        actor.SecondaryTargetId = actor.Senses.SecondaryTarget != null ? actor.Senses.SecondaryTarget.GetInstanceID() : 0;
        actor.CurrentHealth = actor.Entity.CurrentHealth;
        actor.EffectCount = actor.Effects.EffectCount;
        actor.MobileState = (int)actor.Mobile.EnemyState;
        actor.HasReadySpell = actor.Effects.HasReadySpell;
        actor.DoMeleeDamage = actor.Mobile.DoMeleeDamage;
        actor.ShootArrow = actor.Mobile.ShootArrow;
        actor.Dormant = PortableRuntimeV2DungeonEnemyDormancy.IsDormantActor(actor.Senses);
        actor.Position = actor.Enemy.transform.position;
        actor.Rotation = actor.Enemy.transform.rotation;
    }

    private static bool ValidateActorCohort(out string reason)
    {
        reason = null;
        if (actors.Count != ExpectedEnemyRoots ||
            PortableRuntimeV2DungeonEnemyDormancy.SourceEligibleActorCount != ExpectedSourceEligible ||
            PortableRuntimeV2DungeonEnemyDormancy.DormantActorCount != ExpectedDormant)
        {
            reason = "root, eligible, or dormant count changed";
            return false;
        }

        for (int i = 0; i < actors.Count; i++)
        {
            ActorRecord actor = actors[i];
            if (!actor.Enemy || !actor.EntityBehaviour || actor.Entity == null || !actor.Senses ||
                !actor.Motor || !actor.Attack || !actor.Mobile || !actor.Effects ||
                !actor.Controller || !actor.Collider)
            {
                reason = "an enemy root or tracked component disappeared";
                return false;
            }

            if (actor.Enemy.LoadID != actor.LoadId ||
                actor.Enemy.QuestSpawn != actor.QuestSpawn ||
                actor.Enemy.gameObject.GetInstanceID() != actor.GameObjectId ||
                actor.EntityBehaviour.GetInstanceID() != actor.EntityBehaviourId ||
                (int)actor.Entity.EntityType != actor.EntityType ||
                actor.Entity.CareerIndex != actor.CareerIndex ||
                (int)actor.Entity.MobileEnemy.ID != actor.MobileType ||
                actor.Entity.CurrentHealth != actor.CurrentHealth ||
                actor.Senses.Target != null && actor.Senses.Target.GetInstanceID() != actor.TargetId ||
                actor.Senses.Target == null && actor.TargetId != 0 ||
                actor.Senses.SecondaryTarget != null && actor.Senses.SecondaryTarget.GetInstanceID() != actor.SecondaryTargetId ||
                actor.Senses.SecondaryTarget == null && actor.SecondaryTargetId != 0 ||
                actor.Effects.EffectCount != actor.EffectCount ||
                actor.Effects.HasReadySpell != actor.HasReadySpell ||
                (int)actor.Mobile.EnemyState != actor.MobileState ||
                actor.Mobile.DoMeleeDamage != actor.DoMeleeDamage ||
                actor.Mobile.ShootArrow != actor.ShootArrow ||
                PortableRuntimeV2DungeonEnemyDormancy.IsDormantActor(actor.Senses) != actor.Dormant ||
                Vector3.Distance(actor.Enemy.transform.position, actor.Position) > 0.001f ||
                Quaternion.Angle(actor.Enemy.transform.rotation, actor.Rotation) > 0.05f ||
                !actor.Enemy.isActiveAndEnabled || !actor.EntityBehaviour.isActiveAndEnabled ||
                !actor.Senses.isActiveAndEnabled || !actor.Motor.isActiveAndEnabled ||
                !actor.Attack.isActiveAndEnabled || !actor.Mobile.isActiveAndEnabled ||
                !actor.Effects.isActiveAndEnabled || !actor.Controller.enabled || !actor.Collider.enabled)
            {
                reason = "LoadID, tuple, pose, target, health, effect, mobile, or gameplay-component state changed for LoadID " +
                    actor.LoadId.ToString(CultureInfo.InvariantCulture);
                return false;
            }

            if (actor.Dormant && (actor.QuestSpawn || actor.TargetId != 0 || actor.SecondaryTargetId != 0 ||
                actor.EffectCount != 0 || actor.HasReadySpell || actor.DoMeleeDamage || actor.ShootArrow))
            {
                reason = "a dormant targetless/no-effect/no-attack precondition changed";
                return false;
            }
        }

        return true;
    }

    private static string BuildComponentCounts()
    {
        int entity = 0;
        int motor = 0;
        int senses = 0;
        int attack = 0;
        int sounds = 0;
        int mobile = 0;
        int effects = 0;
        for (int i = 0; i < actors.Count; i++)
        {
            ActorRecord actor = actors[i];
            if (actor.EntityBehaviour && actor.EntityBehaviour.isActiveAndEnabled) entity++;
            if (actor.Motor && actor.Motor.isActiveAndEnabled) motor++;
            if (actor.Senses && actor.Senses.isActiveAndEnabled) senses++;
            if (actor.Attack && actor.Attack.isActiveAndEnabled) attack++;
            if (actor.Sounds && actor.Sounds.isActiveAndEnabled) sounds++;
            if (actor.Mobile && actor.Mobile.isActiveAndEnabled) mobile++;
            if (actor.Effects && actor.Effects.isActiveAndEnabled) effects++;
        }
        entityBehaviourCount = entity;
        motorCount = motor;
        sensesCount = senses;
        attackCount = attack;
        soundsCount = sounds;
        mobileCount = mobile;
        effectsCount = effects;
        return string.Format(
            CultureInfo.InvariantCulture,
            "active enemy callback components: EntityBehaviour={0}, EnemyMotor={1}, EnemySenses={2}, EnemyAttack={3}, EnemySounds={4}, DaggerfallMobileUnit={5}, EntityEffectManager={6}",
            entity, motor, senses, attack, sounds, mobile, effects);
    }

    private static string BuildCallbackCardinality(long fixedSteps, CandidateSwitch switches)
    {
        long entityUpdateSkips = (switches & CandidateSwitch.EntityDispatch) != 0
            ? (long)entityCandidateCount * MeasuredFrames
            : 0L;
        long entityFixedSkips = (switches & CandidateSwitch.EntityDispatch) != 0
            ? (long)entityCandidateCount * fixedSteps
            : 0L;
        return string.Format(
            CultureInfo.InvariantCulture,
            "source-derived enemy callback invocations: {0} rendered frames / {1} fixed steps; " +
            "EnemyAttack.Update={2} total; DaggerfallEntityBehaviour.Update={3} total, virtual EnemyEntity.Update={4}; " +
            "DaggerfallEntityBehaviour.FixedUpdate={5} total, virtual EnemyEntity.FixedUpdate={6}; " +
            "EnemyMotor.FixedUpdate={7}; EnemySenses.FixedUpdate={8}, Tier-1 early returns={9}; " +
            "EnemyAttack.FixedUpdate={10}; EnemySounds.FixedUpdate={11}; " +
            "DaggerfallMobileUnit.Update={12}; EntityEffectManager.Update={13}.",
            MeasuredFrames,
            fixedSteps,
            (long)attackCount * MeasuredFrames,
            (long)entityBehaviourCount * MeasuredFrames,
            (long)entityBehaviourCount * MeasuredFrames - entityUpdateSkips,
            (long)entityBehaviourCount * fixedSteps,
            (long)entityBehaviourCount * fixedSteps - entityFixedSkips,
            (long)motorCount * fixedSteps,
            (long)sensesCount * fixedSteps,
            (long)ExpectedDormant * fixedSteps,
            (long)attackCount * fixedSteps,
            (long)soundsCount * fixedSteps,
            (long)mobileCount * MeasuredFrames,
            (long)effectsCount * MeasuredFrames);
    }

    private static void ArmCurrentSample()
    {
        if (currentSampleIndex >= samples.Count)
        {
            CompleteRun();
            return;
        }

        string reason;
        if (!ValidateFixedControlInvariants(out reason) || !ValidateActorCohort(out reason))
        {
            Abort("sample " + samples[currentSampleIndex].Label + " failed pre-arm validation: " + reason);
            return;
        }

        SampleSpec sample = samples[currentSampleIndex];
        PortableRuntimeV2DungeonEnemyDormancy.SkipDormantEnemyAttackUpdate =
            (sample.Switches & CandidateSwitch.EnemyAttackUpdate) != 0;
        PortableRuntimeV2DungeonEnemyDormancy.SkipDormantEntityDispatch =
            (sample.Switches & CandidateSwitch.EntityDispatch) != 0;
        PortableRuntimeV2DungeonEnemyDormancy.ResetDiagnostics();
        unityStats = new UnityStatsCapture();
        captureStartFrame = -1;
        sourceTimingStarted = false;
        nativeRecorderOverflow = false;
        sawCapture = false;

        if (!PortableRuntimeV2FrameWorkDiagnostics.Arm(
            WarmupFrames,
            MeasuredFrames,
            "wayrest-enemy-attribution-" + sample.Label))
        {
            Abort("Frame Work diagnostics refused sample " + sample.Label);
            return;
        }
        PortableRuntimeV2EnemyPhysicsQueryDiagnostics.BeginFrameWorkAlignedCapture();
        sawCapture = true;
        phase = Phase.Capturing;
        Debug.Log(string.Format(
            CultureInfo.InvariantCulture,
            "[Enemy attribution] Armed {0}: switches={1}; warmup={2}; measured={3}; UnityStats source=UnityEditor.UnityStats; Tier-1 remains ON.",
            sample.Label, sample.Switches, WarmupFrames, MeasuredFrames));
    }

    private static void UpdateCapture()
    {
        if (PortableRuntimeV2FrameWorkDiagnostics.IsCapturing)
        {
            sawCapture = true;
            if (PortableRuntimeV2FrameWorkDiagnostics.IsMeasuring && captureStartFrame < 0)
            {
                captureStartFrame = Time.frameCount;
                attackSkipStart = PortableRuntimeV2DungeonEnemyDormancy.SkippedDormantEnemyAttackUpdates;
                entityUpdateSkipStart = PortableRuntimeV2DungeonEnemyDormancy.SkippedDormantEntityUpdates;
                entityFixedSkipStart = PortableRuntimeV2DungeonEnemyDormancy.SkippedDormantEntityFixedUpdates;
                senseSkipStart = PortableRuntimeV2DungeonEnemyDormancy.SkippedSenseUpdates;
                wakeStart = PortableRuntimeV2DungeonEnemyDormancy.WakeEvents;
                sleepStart = PortableRuntimeV2DungeonEnemyDormancy.SleepEvents;
                sourceTimingStarted = PortableRuntimeV2SourceTimings.CompileGateEnabled &&
                    PortableRuntimeV2SourceTimings.Arm(120.0);
                StartNativeRecorders();
            }

            if (PortableRuntimeV2FrameWorkDiagnostics.IsMeasuring &&
                unityStats != null && Time.frameCount != unityStats.LastFrame)
            {
                if (!unityStats.Add(Time.frameCount))
                {
                    Abort("UnityStats did not provide one contiguous record for each measured game frame");
                    return;
                }
            }
            return;
        }

        if (sawCapture)
            FinishCurrentSample();
    }

    private static void FinishCurrentSample()
    {
        SampleSpec spec = samples[currentSampleIndex];
        string framework = PortableRuntimeV2FrameWorkDiagnostics.LastReport ?? string.Empty;
        string reportPrefix = "reason=wayrest-enemy-attribution-" + spec.Label;
        bool frameworkComplete =
            framework.IndexOf("phase=Complete " + reportPrefix + " timedOut=False", StringComparison.Ordinal) >= 0 &&
            framework.IndexOf("frames.warmup=" + WarmupFrames.ToString(CultureInfo.InvariantCulture) + "/" +
                WarmupFrames.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal) >= 0 &&
            framework.IndexOf("measured=" + MeasuredFrames.ToString(CultureInfo.InvariantCulture) + "/" +
                MeasuredFrames.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal) >= 0;

        string actorReason;
        bool actorsStable = ValidateActorCohort(out actorReason);
        string controlReason;
        bool controlStable = ValidateFixedControlInvariants(out controlReason);
        string queryTsv = PortableRuntimeV2EnemyPhysicsQueryDiagnostics.IsCapturing
            ? PortableRuntimeV2EnemyPhysicsQueryDiagnostics.EndCaptureTsv()
            : PortableRuntimeV2EnemyPhysicsQueryDiagnostics.ExportTsv();
        string sourceSummary = string.Empty;
        if (sourceTimingStarted && PortableRuntimeV2SourceTimings.IsCapturing)
            PortableRuntimeV2SourceTimings.ForceCompleteForTests();
        if (sourceTimingStarted)
            sourceSummary = PortableRuntimeV2SourceTimings.LastSummary ?? string.Empty;
        string native = FinishNativeRecorders(out bool overflow);
        long fixedSteps = ParseLongValue(framework, "fixed.stepsTotal=", ' ');
        long measuredAttackSkips = PortableRuntimeV2DungeonEnemyDormancy.SkippedDormantEnemyAttackUpdates - attackSkipStart;
        long measuredEntityUpdateSkips = PortableRuntimeV2DungeonEnemyDormancy.SkippedDormantEntityUpdates - entityUpdateSkipStart;
        long measuredEntityFixedSkips = PortableRuntimeV2DungeonEnemyDormancy.SkippedDormantEntityFixedUpdates - entityFixedSkipStart;
        long measuredSenseSkips = PortableRuntimeV2DungeonEnemyDormancy.SkippedSenseUpdates - senseSkipStart;
        long measuredWakes = PortableRuntimeV2DungeonEnemyDormancy.WakeEvents - wakeStart;
        long measuredSleeps = PortableRuntimeV2DungeonEnemyDormancy.SleepEvents - sleepStart;
        bool attackOn = (spec.Switches & CandidateSwitch.EnemyAttackUpdate) != 0;
        bool entityOn = (spec.Switches & CandidateSwitch.EntityDispatch) != 0;
        bool skipCountsMatch =
            measuredAttackSkips == (attackOn ? (long)attackCandidateCount * MeasuredFrames : 0L) &&
            measuredEntityUpdateSkips == (entityOn ? (long)entityCandidateCount * MeasuredFrames : 0L) &&
            measuredEntityFixedSkips == (entityOn ? (long)entityCandidateCount * fixedSteps : 0L) &&
            measuredSenseSkips == (long)ExpectedDormant * fixedSteps;
        bool sampleValid = frameworkComplete && unityStats != null &&
            unityStats.Count == MeasuredFrames && fixedSteps > 0 &&
            actorsStable && controlStable && skipCountsMatch &&
            measuredWakes == 0 && measuredSleeps == 0 && newConsoleErrors == 0 &&
            !overflow && !nativeRecorderOverflow;

        SampleResult result = new SampleResult();
        result.Spec = spec;
        result.Valid = sampleValid;
        result.Frames = unityStats == null ? 0 : unityStats.Count;
        result.FixedSteps = fixedSteps;
        result.Framework = FilterFrameworkReport(framework);
        result.CallbackCounts = BuildCallbackCardinality(fixedSteps, spec.Switches);
        result.UnityStats = unityStats == null ? "UNAVAILABLE" : unityStats.BuildReport();
        result.Queries = BuildQuerySummary(queryTsv, fixedSteps, MeasuredFrames);
        result.SourceCalls = BuildSourceCallSummary(sourceSummary, fixedSteps);
        result.NativeTimings = native;
        result.AttackSkips = measuredAttackSkips;
        result.EntityUpdateSkips = measuredEntityUpdateSkips;
        result.EntityFixedSkips = measuredEntityFixedSkips;
        result.SenseSkips = measuredSenseSkips;
        result.Wakes = measuredWakes;
        result.Sleeps = measuredSleeps;
        result.FrameMeanMs = ParseMean(framework, "frame.meanMs=");
        result.FrameP95Ms = ParseP95(framework, "frame.meanMs=");
        result.MainMeanMs = ParseMetricValue(framework, "metric.cpu.main=", "mean:");
        result.MainP95Ms = ParseMetricValue(framework, "metric.cpu.main=", "p95:");
        results.Add(result);

        if (!sampleValid)
        {
            Abort(string.Format(
                CultureInfo.InvariantCulture,
                "sample {0} invalid: FrameworkComplete={1}; UnityStats={2}/{3}; fixedSteps={4}; cohortStable={5} ({6}); controlStable={7} ({8}); skipsMatch={9}; wakes={10}; sleeps={11}; recorderOverflow={12}; newConsoleErrors={13}",
                spec.Label, frameworkComplete, result.Frames, MeasuredFrames, fixedSteps,
                actorsStable, actorReason ?? "none", controlStable, controlReason ?? "none",
                skipCountsMatch, measuredWakes, measuredSleeps, overflow || nativeRecorderOverflow,
                newConsoleErrors));
            return;
        }

        Debug.Log(string.Format(
            CultureInfo.InvariantCulture,
            "[Enemy attribution] VALID {0}: frame.mean={1:0.###}ms p95={2:0.###}ms; cpu.main.mean={3:0.###}ms p95={4:0.###}ms; fixedSteps={5}; attackSkips={6}; entityUpdateSkips={7}; entityFixedSkips={8}; sensesSkipped={9}; wakes/sleeps={10}/{11}.",
            spec.Label, result.FrameMeanMs, result.FrameP95Ms, result.MainMeanMs, result.MainP95Ms,
            fixedSteps, measuredAttackSkips, measuredEntityUpdateSkips, measuredEntityFixedSkips,
            measuredSenseSkips, measuredWakes, measuredSleeps));

        currentSampleIndex++;
        if (currentSampleIndex == 6)
        {
            bool attackWin = CandidateBeatsNoise("EnemyAttack.Update");
            bool entityWin = CandidateBeatsNoise("DaggerfallEntityBehaviour dispatch");
            if (!attackWin && !entityWin)
            {
                CompleteRun();
                return;
            }

            samples.Add(new SampleSpec { Label = "both-A1", Switches = CandidateSwitch.None, Bracket = "combination", Position = "A1" });
            samples.Add(new SampleSpec
            {
                Label = "both-B",
                Switches = CandidateSwitch.EnemyAttackUpdate | CandidateSwitch.EntityDispatch,
                Bracket = "combination",
                Position = "B"
            });
            samples.Add(new SampleSpec { Label = "both-A2", Switches = CandidateSwitch.None, Bracket = "combination", Position = "A2" });
        }
        ArmCurrentSample();
    }

    private static bool CandidateBeatsNoise(string bracket)
    {
        SampleResult a1 = null;
        SampleResult candidate = null;
        SampleResult a2 = null;
        for (int i = 0; i < results.Count; i++)
        {
            if (results[i].Spec.Bracket != bracket)
                continue;
            if (results[i].Spec.Position == "A1") a1 = results[i];
            else if (results[i].Spec.Position == "B") candidate = results[i];
            else if (results[i].Spec.Position == "A2") a2 = results[i];
        }
        if (a1 == null || candidate == null || a2 == null ||
            !a1.Valid || !candidate.Valid || !a2.Valid)
            return false;

        return BeatsOffRepeatNoise(a1.FrameMeanMs, candidate.FrameMeanMs, a2.FrameMeanMs) &&
            BeatsOffRepeatNoise(a1.FrameP95Ms, candidate.FrameP95Ms, a2.FrameP95Ms) &&
            BeatsOffOffNoise(a1.MainMeanMs, candidate.MainMeanMs, a2.MainMeanMs) &&
            BeatsOffOffNoise(a1.MainP95Ms, candidate.MainP95Ms, a2.MainP95Ms);
    }

    private static bool BeatsOffRepeatNoise(double offA1, double on, double offA2)
    {
        if (double.IsNaN(offA1) || double.IsNaN(on) || double.IsNaN(offA2) ||
            double.IsInfinity(offA1) || double.IsInfinity(on) || double.IsInfinity(offA2))
            return false;
        double noise = Math.Abs(offA1 - offA2);
        double offMean = (offA1 + offA2) * 0.5;
        return offMean - on > noise && offMean - on > 0.0;
    }

    private static bool BeatsOffOffNoise(double offA1, double on, double offA2)
    {
        return BeatsOffRepeatNoise(offA1, on, offA2);
    }

    private static void CompleteRun()
    {
        string classification = CandidateBeatsNoise("EnemyAttack.Update") ||
            CandidateBeatsNoise("DaggerfallEntityBehaviour dispatch") ||
            CandidateBeatsNoise("combination")
                ? "SAFE_MANAGED_DORMANCY_WIN"
                : "NO_MEANINGFUL_SAFE_MANAGED_DORMANCY_WIN";
        phase = Phase.Complete;
        Cleanup();
        if (phase == Phase.Invalid)
            classification = "REJECTED";
        LastReport = BuildReport(classification);
        Debug.Log("[Enemy attribution] " + classification + ". Report length=" +
            LastReport.Length.ToString(CultureInfo.InvariantCulture) +
            "; switches restored off; Tier-1 restored to its prior state.");
    }

    private static void Abort(string reason)
    {
        if (!runnerActive || cleaningUp)
            return;
        failureReason = reason;
        phase = Phase.Invalid;
        if (PortableRuntimeV2FrameWorkDiagnostics.IsCapturing)
            PortableRuntimeV2FrameWorkDiagnostics.Cancel("wayrest-enemy-attribution-invalid");
        if (PortableRuntimeV2EnemyPhysicsQueryDiagnostics.IsCapturing)
            PortableRuntimeV2EnemyPhysicsQueryDiagnostics.EndCaptureTsv();
        if (PortableRuntimeV2SourceTimings.IsCapturing)
            PortableRuntimeV2SourceTimings.ForceCompleteForTests();
        StopNativeRecorders();
        Cleanup();
        LastReport = BuildReport("REJECTED");
        Debug.LogWarning("[Enemy attribution] REJECTED: " + reason +
            ". Experiment switches have been disabled and the existing gameplay session remains available.");
    }

    private static void Cleanup()
    {
        if (cleaningUp)
            return;
        cleaningUp = true;
        EditorApplication.update -= OnEditorUpdate;
        EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
        Application.logMessageReceived -= OnConsoleMessage;
        StopNativeRecorders();

        PortableRuntimeV2DungeonEnemyDormancy.SkipDormantEnemyAttackUpdate = savedAttackSkip;
        PortableRuntimeV2DungeonEnemyDormancy.SkipDormantEntityDispatch = savedEntitySkip;
        PortableRuntimeV2DungeonEnemyDormancy.Enabled = savedDormancyEnabled;
        PortableRuntimeV2FrameWorkDiagnostics.AutomaticCaptureSuppressed = savedAutoCaptureSuppression;
        PortableRuntimeV2Config.FrameWorkInstrumentationEnabled = savedInstrumentationEnabled;
        PortableRuntimeV2FrameWorkDiagnostics.SetRenderPerformanceOverlayVisible(savedOverlayVisible);

        bool restored =
            PortableRuntimeV2DungeonEnemyDormancy.SkipDormantEnemyAttackUpdate == savedAttackSkip &&
            PortableRuntimeV2DungeonEnemyDormancy.SkipDormantEntityDispatch == savedEntitySkip &&
            PortableRuntimeV2DungeonEnemyDormancy.Enabled == savedDormancyEnabled &&
            PortableRuntimeV2FrameWorkDiagnostics.AutomaticCaptureSuppressed == savedAutoCaptureSuppression &&
            PortableRuntimeV2Config.FrameWorkInstrumentationEnabled == savedInstrumentationEnabled &&
            Time.timeScale == savedTimeScale &&
            Time.fixedDeltaTime == savedFixedDeltaTime &&
            Physics.simulationMode == savedPhysicsMode;
        if (!restored && failureReason == null)
        {
            failureReason = "measurement ended but experiment/instrumentation state restoration did not read back";
            phase = Phase.Invalid;
        }

        runnerActive = false;
        cleaningUp = false;
    }

    private static void OnPlayModeStateChanged(PlayModeStateChange state)
    {
        if (runnerActive && state == PlayModeStateChange.ExitingPlayMode)
            Abort("Play Mode exited during measurement");
    }

    private static void OnConsoleMessage(string condition, string stackTrace, LogType type)
    {
        if (runnerActive && !cleaningUp &&
            (type == LogType.Error || type == LogType.Exception || type == LogType.Assert))
            newConsoleErrors++;
    }

    private static void DiscoverNativeMarkers()
    {
        availableMarkers.Clear();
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
                    availableMarkers.Add(description);
                    break;
                }
            }
        }
    }

    private static void StartNativeRecorders()
    {
        StopNativeRecorders();
        for (int i = 0; i < availableMarkers.Count; i++)
        {
            NativeRecorder capture = new NativeRecorder();
            capture.Description = availableMarkers[i];
            try
            {
                capture.Recorder = ProfilerRecorder.StartNew(
                    capture.Description.Category,
                    capture.Description.Name,
                    ProfilerRecorderCapacity,
                    ProfilerRecorderOptions.Default);
                capture.Started = capture.Recorder.Valid;
            }
            catch
            {
                capture.Started = false;
            }
            nativeRecorders.Add(capture);
        }
    }

    private static string FinishNativeRecorders(out bool overflow)
    {
        overflow = false;
        StringBuilder text = new StringBuilder(768);
        text.AppendLine("Native ProfilerRecorder marker samples; marker rows can overlap and are reported separately.");
        for (int i = 0; i < NativeMarkerNames.Length; i++)
        {
            ProfilerRecorderDescription? found = null;
            for (int j = 0; j < availableMarkers.Count; j++)
            {
                ProfilerRecorderDescription description = availableMarkers[j];
                if (string.Equals(
                    description.Category.Name + "/" + description.Name,
                    NativeMarkerNames[i],
                    StringComparison.Ordinal))
                {
                    found = description;
                    break;
                }
            }
            if (!found.HasValue)
            {
                text.Append(NativeMarkerNames[i]).AppendLine("=UNAVAILABLE");
                continue;
            }

            NativeRecorder capture = null;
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
                text.Append(NativeMarkerNames[i]).AppendLine("=UNAVAILABLE");
                continue;
            }

            overflow |= capture.Recorder.WrappedAround;
            ProfilerRecorderSample[] values = capture.Recorder.ToArray();
            long[] sorted = new long[values.Length];
            long sum = 0;
            for (int j = 0; j < values.Length; j++)
            {
                sorted[j] = values[j].Value;
                sum += sorted[j];
            }
            Array.Sort(sorted);
            string unit = capture.Description.UnitType.ToString();
            double scale = unit.IndexOf("Nanoseconds", StringComparison.OrdinalIgnoreCase) >= 0
                ? 0.000001
                : 1.0;
            long p95 = sorted.Length == 0 ? 0 : sorted[Math.Min(sorted.Length - 1,
                (int)Math.Ceiling(sorted.Length * 0.95) - 1)];
            text.AppendFormat(
                CultureInfo.InvariantCulture,
                "{0}=samples:{1}; unit:{2}; mean:{3:0.###}; p95:{4:0.###}; max:{5:0.###}; wrapped:{6}",
                NativeMarkerNames[i],
                sorted.Length,
                unit,
                sorted.Length == 0 ? 0.0 : (double)sum / sorted.Length * scale,
                p95 * scale,
                sorted.Length == 0 ? 0.0 : sorted[sorted.Length - 1] * scale,
                capture.Recorder.WrappedAround);
            text.AppendLine();
        }
        StopNativeRecorders();
        return text.ToString();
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
            catch { }
        }
        nativeRecorders.Clear();
    }

    private static string BuildQuerySummary(string tsv, long fixedSteps, int frames)
    {
        long rays = 0;
        long spheres = 0;
        long checks = 0;
        long capsules = 0;
        long overlaps = 0;
        long los = 0;
        long unknownActorQueries = 0;
        int registeredEnemies = 0;
        if (!string.IsNullOrEmpty(tsv))
        {
            string[] lines = tsv.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < lines.Length; i++)
            {
                if (lines[i].StartsWith("capture\t", StringComparison.Ordinal))
                {
                    unknownActorQueries = ParseLongValue(lines[i], "unknownActorQueries=", '\t');
                    registeredEnemies = (int)ParseLongValue(lines[i], "registeredEnemies=", '\t');
                    continue;
                }
                string[] cells = lines[i].Split('\t');
                if (cells.Length < 2 || !long.TryParse(cells[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out long calls))
                    continue;
                string site = cells[0];
                if (site.IndexOf("Raycast", StringComparison.Ordinal) >= 0)
                    rays += calls;
                if (site.IndexOf(".SphereCast", StringComparison.Ordinal) >= 0)
                    spheres += calls;
                if (site.IndexOf(".CheckSphere", StringComparison.Ordinal) >= 0)
                    checks += calls;
                if (site.IndexOf(".CapsuleCast", StringComparison.Ordinal) >= 0)
                    capsules += calls;
                if (site.IndexOf(".OverlapSphere", StringComparison.Ordinal) >= 0)
                    overlaps += calls;
                if (site == "EnemySenses.CanSeeTarget.LineOfSightRaycast")
                    los = calls;
            }
        }
        return string.Format(
            CultureInfo.InvariantCulture,
            "enemyPhysicsQueries source=PortableRuntimeV2EnemyPhysicsQueryDiagnostics; registeredEnemies={0}; unknownActorQueries={1}; raw(raycasts={2},LOS={3},sphereCasts={4},checkSphere={5},capsuleCasts={6},overlapSphere={7}); perFrame(raycasts={8:0.###},LOS={9:0.###},sphereCasts={10:0.###},checkSphere={11:0.###},capsuleCasts={12:0.###},overlapSphere={13:0.###}); perFixedStep(raycasts={14:0.###},LOS={15:0.###},sphereCasts={16:0.###},checkSphere={17:0.###},capsuleCasts={18:0.###},overlapSphere={19:0.###})",
            registeredEnemies, unknownActorQueries, rays, los, spheres, checks, capsules, overlaps,
            frames > 0 ? (double)rays / frames : 0,
            frames > 0 ? (double)los / frames : 0,
            frames > 0 ? (double)spheres / frames : 0,
            frames > 0 ? (double)checks / frames : 0,
            frames > 0 ? (double)capsules / frames : 0,
            frames > 0 ? (double)overlaps / frames : 0,
            fixedSteps > 0 ? (double)rays / fixedSteps : 0,
            fixedSteps > 0 ? (double)los / fixedSteps : 0,
            fixedSteps > 0 ? (double)spheres / fixedSteps : 0,
            fixedSteps > 0 ? (double)checks / fixedSteps : 0,
            fixedSteps > 0 ? (double)capsules / fixedSteps : 0,
            fixedSteps > 0 ? (double)overlaps / fixedSteps : 0);
    }

    private static string BuildSourceCallSummary(string sourceSummary, long frameworkFixedSteps)
    {
        if (!PortableRuntimeV2SourceTimings.CompileGateEnabled || string.IsNullOrEmpty(sourceSummary))
            return "sourceTimingCounters=UNAVAILABLE; PORTABLE_RUNTIME_V2_SOURCE_TIMINGS call sites are not compiled in this Editor session; fixed callback cardinalities are derived from the validated active components.";

        StringBuilder text = new StringBuilder(1024);
        text.AppendLine("PortableRuntimeV2SourceTimings counters; raw and normalized by its own fixedSteps.");
        string[] lines = sourceSummary.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
        long sourceFixedSteps = PortableRuntimeV2SourceTimings.FixedStepCount;
        for (int i = 0; i < lines.Length; i++)
        {
            if (lines[i].StartsWith("counter.", StringComparison.Ordinal))
            {
                long count = ParseLongValue(lines[i], "=", '\0');
                text.Append(lines[i]).Append("; perSourceFixedStep=")
                    .Append(sourceFixedSteps > 0
                        ? (count / (double)sourceFixedSteps).ToString("0.###", CultureInfo.InvariantCulture)
                        : "UNAVAILABLE")
                    .AppendLine();
            }
        }
        text.Append("sourceFixedSteps=").Append(sourceFixedSteps)
            .Append("; FrameWorkFixedSteps=").Append(frameworkFixedSteps).AppendLine();
        return text.ToString();
    }

    private static string FilterFrameworkReport(string report)
    {
        string[] prefixes =
        {
            "phase=", "frames.warmup=", "frame.meanMs=", "fixed.stepsTotal=",
            "managed.allocCurrentThread.", "qualification.stationary=",
            "subsystem.EntityUpdate=", "subsystem.EntityFixedUpdate=", "subsystem.EnemyAiFixedUpdate=",
            "operation.PhysicsRaycasts=", "operation.PhysicsSphereCasts=", "operation.PhysicsCapsuleCasts=",
            "operation.CallbackReturnsEarly=", "metric.cpu.frame=", "metric.cpu.main=",
            "metric.playerloop=", "metric.behaviour.update=", "metric.behaviour.fixed=", "metric.gc.alloc="
        };
        StringBuilder text = new StringBuilder(1400);
        string[] lines = report.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
        for (int i = 0; i < lines.Length; i++)
        {
            for (int p = 0; p < prefixes.Length; p++)
            {
                if (lines[i].StartsWith(prefixes[p], StringComparison.Ordinal))
                {
                    text.AppendLine(lines[i]);
                    break;
                }
            }
        }
        return text.ToString();
    }

    private static string BuildReport(string classification)
    {
        StringBuilder text = new StringBuilder(24000);
        text.AppendLine("WAYREST INSIDEE ENEMY CALLBACK ATTRIBUTION — UNITY EDITOR MEASUREMENT");
        text.Append("classification=").AppendLine(classification);
        text.Append("failure=").AppendLine(failureReason ?? "none");
        text.Append("Unity=").AppendLine(Application.unityVersion);
        text.Append("READY fingerprint=").AppendLine(readyFingerprint ?? "unavailable");
        text.Append("Tier-1 initial=").AppendLine(initialDormancySummary ?? "unavailable");
        text.Append("actors=").Append(actors.Count)
            .Append("; sourceEligible=").Append(ExpectedSourceEligible)
            .Append("; dormant=").Append(ExpectedDormant)
            .Append("; sortedLoadIdFNV64=0x").Append(loadIdHash.ToString("X16", CultureInfo.InvariantCulture))
            .Append("; packedLoadIdFNV64=0x").Append(packedLoadIdHash.ToString("X16", CultureInfo.InvariantCulture))
            .Append("; semanticTupleFNV64=0x").Append(semanticHash.ToString("X16", CultureInfo.InvariantCulture))
            .Append("; attackCandidates=").Append(attackCandidateCount)
            .Append("; entityDispatchCandidates=").Append(entityCandidateCount).AppendLine();
        text.AppendLine(sourceEligibleComponentCounts ?? "active enemy callback components unavailable");
        text.AppendLine("poseWritten=false; gameplayInputSynthesized=false; saveWritten=false; components/root/colliders remained enabled.");
        text.Append("stateRestored: Tier1Enabled=").Append(savedDormancyEnabled)
            .Append("; SkipDormantEnemyAttackUpdate=").Append(savedAttackSkip)
            .Append("; SkipDormantEntityDispatch=").Append(savedEntitySkip)
            .Append("; autoCaptureSuppression=").Append(savedAutoCaptureSuppression)
            .Append("; instrumentation=").Append(savedInstrumentationEnabled)
            .Append("; overlayVisible=").Append(savedOverlayVisible)
            .Append("; Time.timeScale=").Append(savedTimeScale.ToString(CultureInfo.InvariantCulture))
            .Append("; fixedDeltaTime=").Append(savedFixedDeltaTime.ToString(CultureInfo.InvariantCulture))
            .Append("; Physics.simulationMode=").Append(savedPhysicsMode).AppendLine();
        text.AppendLine("sample protocol=separate OFF/ON/OFF brackets; each sample has 180 warmup + 600 measured frames; only measured frames contribute to Frame Work and UnityStats.");
        text.AppendLine("counter scopes=UnityEditor.UnityStats render/frame metrics; FrameWork ProfilerRecorder CPU/Main/BehaviourUpdate/FixedUpdate/GC metrics; native Unity ProfilerRecorder marker timing; enemy query diagnostic site counters; source counters are reported only when their compile gate is enabled.");
        text.AppendLine("callback cardinalities=active/enabled per-enemy component count multiplied by measured frame/fixed-step totals; candidate skip counters verify the actual callback returns during each sample.");
        text.Append("newConsoleErrorsObserved=").AppendLine(newConsoleErrors.ToString(CultureInfo.InvariantCulture));
        for (int i = 0; i < results.Count; i++)
        {
            SampleResult sample = results[i];
            text.AppendLine();
            text.Append("=== ").Append(sample.Spec.Label)
                .Append(" bracket=").Append(sample.Spec.Bracket)
                .Append(" position=").Append(sample.Spec.Position)
                .Append(" validity=").Append(sample.Valid ? "VALID" : "INVALID").AppendLine(" ===");
            text.Append("frames=").Append(sample.Frames).Append("; fixedSteps=").AppendLine(sample.FixedSteps.ToString(CultureInfo.InvariantCulture));
            text.Append("candidateSkips raw: EnemyAttack.Update=").Append(sample.AttackSkips)
                .Append("; Entity.UpdateDispatch=").Append(sample.EntityUpdateSkips)
                .Append("; Entity.FixedUpdateDispatch=").Append(sample.EntityFixedSkips)
                .Append("; expected EnemyAttack.Update=")
                .Append((sample.Spec.Switches & CandidateSwitch.EnemyAttackUpdate) != 0
                    ? (long)attackCandidateCount * MeasuredFrames
                    : 0L)
                .Append("; expected Entity.UpdateDispatch=")
                .Append((sample.Spec.Switches & CandidateSwitch.EntityDispatch) != 0
                    ? (long)entityCandidateCount * MeasuredFrames
                    : 0L)
                .Append("; expected Entity.FixedUpdateDispatch=")
                .Append((sample.Spec.Switches & CandidateSwitch.EntityDispatch) != 0
                    ? (long)entityCandidateCount * sample.FixedSteps
                    : 0L).AppendLine();
            text.AppendLine(sample.CallbackCounts ?? "enemy callback cardinalities unavailable");
            text.Append("Tier-1: sensed callbacks skipped=").Append(sample.SenseSkips)
                .Append("; wakeEvents=").Append(sample.Wakes)
                .Append("; sleepEvents=").AppendLine(sample.Sleeps.ToString(CultureInfo.InvariantCulture));
            text.AppendLine(sample.UnityStats ?? "UnityStats unavailable");
            text.AppendLine(sample.Framework ?? "Frame Work report unavailable");
            text.AppendLine(sample.Queries ?? "Physics query report unavailable");
            text.AppendLine(sample.SourceCalls ?? "Source call counters unavailable");
            text.AppendLine(sample.NativeTimings ?? "Native ProfilerRecorder timings unavailable");
        }
        text.AppendLine();
        text.AppendLine("classification rule=SAFE_MANAGED_DORMANCY_WIN requires both FrameWork mean/p95 and CPU Main mean/p95 improvements larger than the corresponding OFF A1/A2 repeat difference; otherwise NO_MEANINGFUL_SAFE_MANAGED_DORMANCY_WIN.");
        text.AppendLine("limits=Editor measurements do not establish physical R36S performance. This run does not alter rendering, RDB/RMB placement, loader, APK, build, deployment, or Git staging/commit state.");
        return text.ToString();
    }

    private static double ParseMean(string report, string prefix)
    {
        return ParseFirstNumber(report, prefix);
    }

    private static double ParseP95(string report, string prefix)
    {
        string[] lines = report.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
        for (int i = 0; i < lines.Length; i++)
        {
            if (!lines[i].StartsWith(prefix, StringComparison.Ordinal))
                continue;
            int marker = lines[i].IndexOf("p95Ms=", StringComparison.Ordinal);
            if (marker < 0)
                return double.NaN;
            return ParseNumber(lines[i], marker + "p95Ms=".Length);
        }
        return double.NaN;
    }

    private static double ParseMetricValue(string report, string linePrefix, string valuePrefix)
    {
        string[] lines = report.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
        for (int i = 0; i < lines.Length; i++)
        {
            if (!lines[i].StartsWith(linePrefix, StringComparison.Ordinal))
                continue;
            int marker = lines[i].IndexOf(valuePrefix, StringComparison.Ordinal);
            if (marker < 0)
                return double.NaN;
            return ParseNumber(lines[i], marker + valuePrefix.Length);
        }
        return double.NaN;
    }

    private static double ParseFirstNumber(string report, string prefix)
    {
        string[] lines = report.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
        for (int i = 0; i < lines.Length; i++)
        {
            if (lines[i].StartsWith(prefix, StringComparison.Ordinal))
                return ParseNumber(lines[i], prefix.Length);
        }
        return double.NaN;
    }

    private static double ParseNumber(string text, int start)
    {
        int end = start;
        while (end < text.Length &&
            (char.IsDigit(text[end]) || text[end] == '.' || text[end] == '-' ||
             text[end] == '+' || text[end] == 'e' || text[end] == 'E'))
            end++;
        double value;
        return double.TryParse(text.Substring(start, end - start), NumberStyles.Float,
            CultureInfo.InvariantCulture, out value) ? value : double.NaN;
    }

    private static long ParseLongValue(string text, string marker, char endChar)
    {
        int start = text.IndexOf(marker, StringComparison.Ordinal);
        if (start < 0)
            return 0;
        start += marker.Length;
        int end = start;
        while (end < text.Length && (char.IsDigit(text[end]) || text[end] == '-'))
            end++;
        long value;
        return long.TryParse(text.Substring(start, end - start), NumberStyles.Integer,
            CultureInfo.InvariantCulture, out value) ? value : 0;
    }

    private static void HashAdd(ref ulong hash, ulong value)
    {
        unchecked
        {
            for (int i = 0; i < 8; i++)
            {
                hash ^= (byte)(value >> (i * 8));
                hash *= 1099511628211UL;
            }
        }
    }

    private static void HashAddPacked(ref ulong hash, ulong value)
    {
        unchecked
        {
            hash = (hash ^ value) * 1099511628211UL;
        }
    }

    private static void AppendIntSummary(StringBuilder text, string label, int[] values, int count)
    {
        int[] sorted = new int[count];
        Array.Copy(values, sorted, count);
        Array.Sort(sorted);
        long sum = 0;
        for (int i = 0; i < count; i++)
            sum += sorted[i];
        int p95 = count == 0 ? 0 : sorted[Math.Min(count - 1, (int)Math.Ceiling(count * 0.95) - 1)];
        text.AppendFormat(
            CultureInfo.InvariantCulture,
            "{0}: mean={1:0.###}; p95={2}{3}",
            label, count == 0 ? 0.0 : (double)sum / count, p95, Environment.NewLine);
    }

    private static void AppendFloatSummary(StringBuilder text, string label, float[] values, int count)
    {
        float[] sorted = new float[count];
        Array.Copy(values, sorted, count);
        Array.Sort(sorted);
        double sum = 0;
        for (int i = 0; i < count; i++)
            sum += sorted[i];
        float p95 = count == 0 ? 0f : sorted[Math.Min(count - 1, (int)Math.Ceiling(count * 0.95) - 1)];
        text.AppendFormat(
            CultureInfo.InvariantCulture,
            "{0}: mean={1:0.###}; p95={2:0.###}{3}",
            label, count == 0 ? 0.0 : sum / count, p95, Environment.NewLine);
    }

    private static string FormatVector(Vector3 value)
    {
        return string.Format(CultureInfo.InvariantCulture, "({0:0.####},{1:0.####},{2:0.####})",
            value.x, value.y, value.z);
    }

    private static string FormatQuaternion(Quaternion value)
    {
        return string.Format(CultureInfo.InvariantCulture, "({0:0.#####},{1:0.#####},{2:0.#####},{3:0.#####})",
            value.x, value.y, value.z, value.w);
    }
}
#endif
