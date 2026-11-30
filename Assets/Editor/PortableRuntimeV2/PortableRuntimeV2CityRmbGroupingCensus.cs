using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using DaggerfallConnect.Arena2;
using DaggerfallConnect.Utility;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Serialization;
using DaggerfallWorkshop.Game.Utility;
using DaggerfallWorkshop.Game.Utility.ModSupport;
using DaggerfallWorkshop.Utility;
using DaggerfallWorkshop.PortableRuntimeV2;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Read-only, bounded census of the loaded Daggerfall City RMBs. This command
/// uses the existing background city_inside save path, does not enable HLOD,
/// and never moves the player or camera.
/// </summary>
[InitializeOnLoad]
internal static class PortableRuntimeV2CityRmbGroupingCensus
{
    private const string MenuPath = "Daggerfall Tools/Portable Runtime V2/Experimental City HLOD/Background Read-Only City RMB Census";
    private const string MaterialAuditMenuPath = "Daggerfall Tools/Portable Runtime V2/Experimental City HLOD/Background Single-Target ARMRAL00 Material Eligibility Audit";
    private const string MaterialHybridProofMenuPath = "Daggerfall Tools/Portable Runtime V2/Experimental City HLOD/Background ARMRAL00 Static-Far + Dynamic-Window Hybrid Proof";
    private const string LiveOwnerAdapterMenuPath = "Daggerfall Tools/Portable Runtime V2/Experiments/ARMRAL00 Read-Only Live Owner Adapter";
    private const string PartialV2HandoffMenuPath = "Daggerfall Tools/Portable Runtime V2/Experiments/ARMRAL00 PartialV2 A-B-A Handoff";
    private const string LiveDrawCallAbaMenuPath = "Daggerfall Tools/Portable Runtime V2/Experiments/ARMRAL00 Live 7-to-1 Draw-Call A-B-A";
    private const string Prefix = "Codex.PRV2.CityRmbGroupingCensus.";
    private const string ActiveKey = Prefix + "Active";
    private const string StageKey = Prefix + "Stage";
    private const string OutputKey = Prefix + "Output";
    private const string ResultKey = Prefix + "Result";
    private const string AuditOnlyKey = Prefix + "AuditOnly";
    private const string HybridProofKey = Prefix + "HybridProof";
    private const string LiveOwnerAdapterKey = Prefix + "LiveOwnerAdapter";
    private const string PartialV2HandoffKey = Prefix + "PartialV2Handoff";
    private const string LiveDrawCallAbaKey = Prefix + "LiveDrawCallAba";
    private const string AudioListenerPauseSavedKey = Prefix + "AudioListenerPauseSaved";
    private const string AudioListenerPauseOriginalKey = Prefix + "AudioListenerPauseOriginal";
    private const string DeadlineKey = Prefix + "DeadlineUtc";
    private const int PoseStableSamplesRequired = 5;
    private const double PoseStabilizationWindowSeconds = 3.0;
    private const string SaveName = "city_inside";
    private const string CharacterName = "Helseth S'tham";
    private const int CityMapId = 1291010263;
    private const string GameScenePath = "Assets/Scenes/DaggerfallUnityGame.unity";
    private const int StablePollsRequired = 12;
    private const double StartupTimeoutSeconds = 120.0;
    private const double GameplayTimeoutSeconds = 120.0;
    private const double CensusTimeoutSeconds = 90.0;
    private const double PollIntervalSeconds = 0.15;
    private const float PosePositionTolerance = 0.02f;
    private const float PoseAngleTolerance = 0.1f;
    private const float PoseStabilityPositionTolerance = 0.002f;
    private const float PoseStabilityAngleTolerance = 0.02f;

    // Reference values are from the previously qualified city_inside control.
    // They are reported as a comparison only for this non-benchmark census.
    private static readonly Vector3 SavedReferencePlayerPosition = new Vector3(202.0721f, 320.4695f, 672.0899f);
    private static readonly Quaternion SavedReferencePlayerRotation = Quaternion.Euler(0f, 125.2998f, 0f);
    private static readonly Vector3 SavedReferenceCameraPosition = new Vector3(202.0721f, 321.3695f, 672.0899f);
    private static readonly Quaternion SavedReferenceCameraRotation = Quaternion.Euler(359.5f, 125.2998f, 0f);

    private sealed class PoseSnapshot
    {
        public Vector3 playerPosition;
        public Quaternion playerRotation;
        public Vector3 cameraPosition;
        public Quaternion cameraRotation;
        public float cameraFieldOfView;
        public float cameraAspect;
        public float cameraNearClip;
        public float cameraFarClip;
    }

    private static bool listeningForScene;
    private static bool listeningForSave;
    private static bool saveLoadEventReceived;
    private static bool failureInProgress;
    private static bool waitingLogged;
    private static bool runInBackgroundOriginal;
    private static float timeScaleOriginal = 1f;
    private static double nextPollTime;
    private static int stablePolls;
    private static int poseStablePolls;
    private static double poseStabilizationStartedAt;
    private static double poseStabilizationDeadline;
    private static bool poseStabilized;
    private static bool poseWaitLogged;
    private static string priorSignature = string.Empty;
    private static string selectedSaveIdentity = string.Empty;
    private static int selectedSaveKey = -1;
    private static string expectedWorldTime = string.Empty;
    private static PoseSnapshot poseStabilityCandidate;
    private static PoseSnapshot censusPose;
    private static bool hybridSourceStateCaptured;
    private static bool hybridSourceRendererWasEnabled;
    private static MeshRenderer hybridSourceRenderer;
    private static MeshFilter hybridSourceFilter;
    private static Mesh hybridSourceRendererMesh;
    private static Material[] hybridSourceRendererMaterials;
    private static GameObject hybridRoot;
    private static GameObject hybridWindowRoot;
    private static Mesh hybridStaticInputMesh;
    private static Mesh hybridWindowMesh;
    private static Mesh hybridFarProxyMesh;
    private static Material hybridFarMaterial;
    private static MeshRenderer hybridStaticRenderer;
    private static MeshRenderer hybridWindowRenderer;
    private static DaggerfallMesh hybridWindowDaggerfallMesh;
    private static ClimateBases hybridOriginalClimate;
    private static ClimateSeason hybridOriginalSeason;
    private static WindowStyle hybridOriginalWindowStyle;
    private static bool hybridSourceClimateChanged;
    private static bool hybridSourceClimateTested;
    private static PortableRuntimeV2CombinedModelsAtlasTarget hybridSourceAtlasTarget;
    private static bool hybridAtlasWasApplied;
    private static float liveOwnerAdapterTimeScale;
    private static bool liveOwnerAdapterGodMode;
    private static string liveOwnerAdapterWorldTime = string.Empty;
    private static string liveOwnerAdapterPriorFingerprint = string.Empty;
    private static int liveOwnerAdapterStableSamples;

    private sealed class BlockRecord
    {
        public string identity;
        public string rootName;
        public int gridX;
        public int gridY;
        public Transform root;
        public MeshRenderer stockRenderer;
        public MeshFilter stockFilter;
        public Mesh stockMesh;
        public MeshRenderer proxyRenderer;
        public Mesh proxyMesh;
        public PortableRuntimeV2StockCombinedModelsTierTarget target;
        public bool hasOwner;
        public bool suppressed;
        public bool pendingFar;
        public bool farUnavailable;
        public string tier = "no-tier-target";
        public string farFailure = "not-applicable";
        public Bounds stockBounds;
        public Bounds proxyBounds;
        public bool hasStockBounds;
        public bool hasProxyBounds;
        public string stockMaterials;
        public string proxyMaterials;
        public int excludedMeshRendererCount;
        public int excludedEnabledMeshRendererCount;
        public long excludedTriangles;
        public int colliderCount;
        public int doorComponentCount;
        public int buildingComponentCount;
    }

    private sealed class ViewScenario
    {
        public string id;
        public string kind;
        public string focus;
        public Vector3 position;
        public Quaternion rotation;
        public float fieldOfView;
        public float aspect;
        public float nearClip;
        public float farClip;
        public Matrix4x4 view;
        public Matrix4x4 projection;
        public bool actualCameraMatrices;
    }

    static PortableRuntimeV2CityRmbGroupingCensus()
    {
        EditorApplication.update -= OnEditorUpdate;
        EditorApplication.update += OnEditorUpdate;
        EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
        EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
        AssemblyReloadEvents.beforeAssemblyReload -= OnBeforeAssemblyReload;
        AssemblyReloadEvents.beforeAssemblyReload += OnBeforeAssemblyReload;
        Application.logMessageReceived -= OnLogMessage;
        Application.logMessageReceived += OnLogMessage;
        if (SessionState.GetBool(ActiveKey, false))
            Write("RUNNER_REINITIALIZED; stage=" + Stage);
    }

    private static string Stage { get { return SessionState.GetString(StageKey, string.Empty); } }
    private static string OutputPath { get { return SessionState.GetString(OutputKey, string.Empty); } }
    private static bool IsLiveOwnerAdapterRun { get { return SessionState.GetBool(LiveOwnerAdapterKey, false); } }
    private static bool IsPartialV2HandoffRun { get { return SessionState.GetBool(PartialV2HandoffKey, false); } }
    private static bool IsLiveDrawCallAbaRun { get { return SessionState.GetBool(LiveDrawCallAbaKey, false); } }
    private static bool IsNoGameplayMutationRun { get { return IsLiveOwnerAdapterRun || IsPartialV2HandoffRun || IsLiveDrawCallAbaRun; } }

    [MenuItem(MenuPath)]
    private static void StartCensus()
    {
        StartRun(false);
    }

    [MenuItem(MaterialAuditMenuPath)]
    private static void StartArmrMaterialAudit()
    {
        StartRun(true);
    }

    [MenuItem(MaterialHybridProofMenuPath)]
    private static void StartArmrMaterialHybridProof()
    {
        StartRun(true, true);
    }

    [MenuItem(LiveOwnerAdapterMenuPath)]
    private static void StartArmrLiveOwnerAdapter()
    {
        StartRun(false, false, true);
    }

    [MenuItem(PartialV2HandoffMenuPath)]
    private static void StartArmrPartialV2Handoff()
    {
        StartRun(false, false, false, true);
    }

    [MenuItem(LiveDrawCallAbaMenuPath)]
    private static void StartArmrLiveDrawCallAba()
    {
        StartRun(false, false, false, false, true);
    }

    [MenuItem(LiveDrawCallAbaMenuPath, true)]
    private static bool ValidateStartArmrLiveDrawCallAba()
    {
        return !SessionState.GetBool(ActiveKey, false) &&
            !EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling &&
            !EditorApplication.isUpdating;
    }

    [MenuItem(PartialV2HandoffMenuPath, true)]
    private static bool ValidateStartArmrPartialV2Handoff()
    {
        return !SessionState.GetBool(ActiveKey, false) &&
            !EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling &&
            !EditorApplication.isUpdating;
    }

    [MenuItem(LiveOwnerAdapterMenuPath, true)]
    private static bool ValidateStartArmrLiveOwnerAdapter()
    {
        return !SessionState.GetBool(ActiveKey, false) &&
            !EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling &&
            !EditorApplication.isUpdating;
    }

    [MenuItem(MaterialHybridProofMenuPath, true)]
    private static bool ValidateStartArmrMaterialHybridProof()
    {
        return !SessionState.GetBool(ActiveKey, false) &&
            !EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling &&
            !EditorApplication.isUpdating;
    }

    [MenuItem(MaterialAuditMenuPath, true)]
    private static bool ValidateStartArmrMaterialAudit()
    {
        return !SessionState.GetBool(ActiveKey, false) &&
            !EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling &&
            !EditorApplication.isUpdating;
    }

    private static void StartRun(bool auditOnly, bool hybridProof = false, bool liveOwnerAdapter = false,
        bool partialV2Handoff = false, bool liveDrawCallAba = false)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling ||
            EditorApplication.isUpdating)
        {
            Debug.LogWarning("[City RMB census] Start refused: Unity must be idle and fully imported/compiled.");
            return;
        }

        if (PortableRuntimeV2SpatialHlodController.IsEditorSessionOptedIn)
        {
            Debug.LogWarning("[City RMB census] Start refused: HLOD opt-in must remain off for this census.");
            return;
        }

        string root = Directory.GetParent(Application.dataPath).FullName;
        string output = Path.Combine(root, "RuntimeValidation_HLOD",
            (liveDrawCallAba ? "ARMRAL00LiveDrawCallABA_" :
                partialV2Handoff ? "ARMRAL00PartialV2Handoff_" :
                liveOwnerAdapter ? "ARMRAL00LiveOwnerAdapter_" :
                hybridProof ? "ARMRAL00HybridProof_" : auditOnly ? "ARMRAL00MaterialAudit_" : "CityGroupingCensus_") +
            DateTime.UtcNow.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture));
        Directory.CreateDirectory(output);

        runInBackgroundOriginal = Application.runInBackground;
        SessionState.SetBool(ActiveKey, true);
        SessionState.SetString(StageKey, "await-startup");
        SessionState.SetBool(AuditOnlyKey, auditOnly);
        SessionState.SetBool(HybridProofKey, hybridProof);
        SessionState.SetBool(LiveOwnerAdapterKey, liveOwnerAdapter);
        SessionState.SetBool(PartialV2HandoffKey, partialV2Handoff);
        SessionState.SetBool(LiveDrawCallAbaKey, liveDrawCallAba);
        SessionState.SetString(OutputKey, output);
        SessionState.SetString(ResultKey, "RUNNING");
        SessionState.SetBool(Prefix + "RunInBackgroundOriginal", runInBackgroundOriginal);
        SessionState.SetFloat(Prefix + "TimeScaleOriginal", 1f);
        SessionState.SetBool(Prefix + "TimeScaleSaved", false);
        if (partialV2Handoff || liveDrawCallAba)
        {
            SessionState.SetBool(AudioListenerPauseOriginalKey, AudioListener.pause);
            SessionState.SetBool(AudioListenerPauseSavedKey, true);
            AudioListener.pause = true;
        }
        SessionState.SetString(Prefix + "OutputLog", Path.Combine(output,
            liveDrawCallAba ? "live-drawcall-aba.log" :
                partialV2Handoff ? "partialv2-handoff.log" :
                liveOwnerAdapter ? "owner-adapter.log" :
                hybridProof ? "hybrid-proof.log" : auditOnly ? "material-audit.log" : "census.log"));
        SessionState.SetString(Prefix + "DeadlineUtc", DateTime.UtcNow.AddSeconds(StartupTimeoutSeconds).ToString("o", CultureInfo.InvariantCulture));
        failureInProgress = false;
        waitingLogged = false;
        listeningForScene = false;
        listeningForSave = false;
        saveLoadEventReceived = false;
        stablePolls = 0;
        poseStablePolls = 0;
        poseStabilizationStartedAt = 0.0;
        poseStabilizationDeadline = 0.0;
        poseStabilized = false;
        poseWaitLogged = false;
        priorSignature = string.Empty;
        selectedSaveIdentity = string.Empty;
        selectedSaveKey = -1;
        expectedWorldTime = string.Empty;
        poseStabilityCandidate = null;
        censusPose = null;
        liveOwnerAdapterTimeScale = 0f;
        liveOwnerAdapterGodMode = false;
        liveOwnerAdapterWorldTime = string.Empty;
        liveOwnerAdapterPriorFingerprint = string.Empty;
        liveOwnerAdapterStableSamples = 0;
        nextPollTime = 0.0;
        Application.runInBackground = true;
        Write(liveDrawCallAba
            ? "BEGIN; one-shot Editor-only ARMRAL00 live stock/7-slot/1-slot/7-slot/stock draw-call A/B/A; prebuilt assets; no Game View focus; no save/WorldTime/player transform writes; test-only Camera.onPreCull pose latch restored on every exit; test-only owner lease is disabled outside this menu run"
            : partialV2Handoff
            ? "BEGIN; one-shot Editor-only ARMRAL00 PartialV2 A/B/A handoff; prebuilt prefab; no Game View focus; no save/WorldTime/player/camera transform writes; opt-in is disabled outside this menu run"
            : liveOwnerAdapter
            ? "BEGIN; read-only ARMRAL00 live-owner adapter; uses existing autonomous no-focus city_inside startup; no renderer/player/camera/WorldTime writes; HLOD opt-in remains false"
            : hybridProof
            ? "BEGIN; Editor-only transient ARMRAL00 static-FarProxy plus original dynamic-window hybrid proof; focus-independent; no census; HLOD opt-in remains false; no player/camera transform writes"
            : auditOnly
                ? "BEGIN; read-only ARMRAL00 single-target material audit; focus-independent; no census; HLOD opt-in remains false; no player/camera transform writes"
                : "BEGIN; read-only city census; focus-independent; HLOD opt-in remains false; no player/camera transform writes");
        if (partialV2Handoff || liveDrawCallAba)
            Write("AUDIO_ISOLATION_ARMED; AudioListener.pause=true; original=" +
                SessionState.GetBool(AudioListenerPauseOriginalKey, false) +
                "; transient visual-test control only");
        EditorApplication.EnterPlaymode();
    }

    [MenuItem(MenuPath, true)]
    private static bool ValidateStartCensus()
    {
        return !SessionState.GetBool(ActiveKey, false) &&
            !EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling &&
            !EditorApplication.isUpdating;
    }

    private static void OnEditorUpdate()
    {
        if (!SessionState.GetBool(ActiveKey, false))
            return;

        if (!Application.isPlaying)
        {
            if (Stage == "await-startup" && Expired())
                Fail("Play Mode did not start before the startup deadline");
            return;
        }

        if (EditorApplication.isCompiling)
        {
            Fail("C# compilation began during the census Play session");
            return;
        }

        if (Expired())
        {
            Fail("stage deadline expired at " + Stage);
            return;
        }

        if (EditorApplication.timeSinceStartup < nextPollTime)
            return;
        nextPollTime = EditorApplication.timeSinceStartup + PollIntervalSeconds;

        if (Stage == "await-startup")
        {
            TickStartup();
            return;
        }
        if (Stage == "await-gameplay")
        {
            TickGameplay();
            return;
        }
        if (Stage == "settle-city")
        {
            TickSettleCity();
            return;
        }
        if (Stage == "owner-adapter-settle")
        {
            TickSettleReadOnlyOwnerAdapter();
            return;
        }
        if (Stage == "live-submission-aba")
        {
            TickLiveDrawCallAba();
            return;
        }
    }

    private static void TickStartup()
    {
        DaggerfallUnity dfu = DaggerfallUnity.Instance;
        if (dfu == null || !dfu.IsReady || !dfu.IsPathValidated)
            return;
        if (SceneManager.GetActiveScene().path != "Assets/Scenes/DaggerfallUnityStartup.unity")
        {
            Fail("startup scene precondition failed: " + SceneManager.GetActiveScene().path);
            return;
        }

        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        listeningForScene = true;
        SetStage("await-gameplay", GameplayTimeoutSeconds);
        Write("STARTUP_READY; pathValidated=true; loading the game scene through normal startup APIs");
        SceneManager.LoadScene(SceneControl.GameSceneIndex);
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (!SessionState.GetBool(ActiveKey, false) || scene.path != GameScenePath)
            return;

        SceneManager.sceneLoaded -= OnSceneLoaded;
        listeningForScene = false;
        try
        {
            SaveLoadManager saveLoad = SaveLoadManager.Instance;
            StartGameBehaviour start = UnityEngine.Object.FindObjectOfType<StartGameBehaviour>(true);
            if (saveLoad == null || start == null)
                throw new InvalidOperationException("SaveLoadManager or StartGameBehaviour is absent in the game scene.");

            saveLoad.EnumerateSaves();
            int[] keys = saveLoad.GetCharacterSaveKeys(CharacterName);
            List<int> exact = new List<int>();
            if (keys != null)
            {
                for (int i = 0; i < keys.Length; i++)
                {
                    var info = saveLoad.GetSaveInfo(keys[i]);
                    if (string.Equals(info.saveName, SaveName, StringComparison.Ordinal) &&
                        string.Equals(info.characterName, CharacterName, StringComparison.Ordinal))
                        exact.Add(keys[i]);
                }
            }
            if (exact.Count != 1)
                throw new InvalidOperationException("Expected exactly one city_inside save for Helseth S'tham; found " + exact.Count + ".");

            int saveKey = exact[0];
            selectedSaveKey = saveKey;
            selectedSaveIdentity = "key=" + saveKey + ";saveName=" + SaveName + ";character=" + CharacterName;
            SaveLoadManager.OnLoad -= OnSaveLoaded;
            SaveLoadManager.OnLoad += OnSaveLoaded;
            listeningForSave = true;
            saveLoadEventReceived = false;
            if (!IsNoGameplayMutationRun)
                start.GodMode = true;
            start.SaveIndex = saveKey;
            start.StartMethod = StartGameBehaviour.StartMethods.LoadDaggerfallUnitySave;
            Write("SAVE_CONFIGURED_BEFORE_START; " + selectedSaveIdentity +
                (IsNoGameplayMutationRun ? "; preserve saved GodMode; normal save API" : "; GodMode=true; normal save API"));
        }
        catch (Exception ex)
        {
            Fail("game-scene save setup failed: " + ex);
        }
    }

    private static void OnSaveLoaded(SaveData_v1 data)
    {
        saveLoadEventReceived = true;
    }

    private static void TickGameplay()
    {
        if (SceneManager.GetActiveScene().path != GameScenePath)
        {
            Fail("active scene changed during city census startup");
            return;
        }

        DaggerfallUnity dfu = DaggerfallUnity.Instance;
        GameManager gm = GameManager.Instance;
        SaveLoadManager saveLoad = SaveLoadManager.Instance;
        StartGameBehaviour start = UnityEngine.Object.FindObjectOfType<StartGameBehaviour>(true);
        if (dfu == null || !dfu.IsReady || !dfu.IsPathValidated || gm == null || !gm.IsReady ||
            saveLoad == null || !saveLoad.IsReady() || saveLoad.LoadInProgress || start == null ||
            !gm.IsPlayingGame() || !saveLoadEventReceived)
            return;

        DaggerfallUI ui = DaggerfallUI.Instance;
        string topWindow = ui == null || ui.UserInterfaceManager == null || ui.UserInterfaceManager.TopWindow == null
            ? string.Empty : ui.UserInterfaceManager.TopWindow.GetType().Name;
        if (start.LastStartMethod == StartGameBehaviour.StartMethods.TitleMenu || topWindow == "DaggerfallStartWindow")
        {
            Fail("normal city_inside save did not own startup; topWindow=" + topWindow);
            return;
        }
        if (start.StartMethod != StartGameBehaviour.StartMethods.DoNothing || start.SaveIndex != -1 || topWindow != "DaggerfallHUD")
            return;
        if (gm.PlayerEntity == null || gm.PlayerObject == null || gm.PlayerGPS == null || gm.MainCamera == null ||
            gm.PlayerEntity.Name != CharacterName || gm.PlayerGPS.CurrentMapID != CityMapId)
        {
            Fail("player identity, camera, or city map validation failed");
            return;
        }

        DaggerfallLocation city = FindCityLocation();
        if (city == null || dfu.WorldTime == null)
            return;
        if (city.CurrentClimate != ClimateBases.Temperate || city.CurrentSeason != ClimateSeason.Winter ||
            city.WindowTextureStyle != WindowStyle.Night || dfu.WorldTime.Now.SeasonValue != DaggerfallDateTime.Seasons.Winter ||
            !dfu.WorldTime.Now.IsCityLightsOn)
        {
            Fail("city_inside did not restore the expected Temperate/Winter/Night state");
            return;
        }
        ModManager mods = ModManager.Instance;
        if (mods == null || !mods.Initialized)
            return;
        if (mods.LoadedModCount != 0 || DaggerfallUnity.Settings == null || DaggerfallUnity.Settings.AssetInjection)
        {
            Fail("mod/settings state differs from the qualified no-focus city control");
            return;
        }
        if (gm.StreamingWorld == null || !gm.StreamingWorld.IsReady || gm.StreamingWorld.IsInit)
            return;

        Camera camera = gm.MainCamera;
        if (gm.IsPlayerInside)
        {
            Fail("city_inside control is not in the exterior city; interior/dungeon gameplay state is unsafe for this census");
            return;
        }
        if (!camera.isActiveAndEnabled || !camera.gameObject.activeInHierarchy)
        {
            Fail("main camera is not active in the exterior gameplay scene");
            return;
        }
        if (!TryCapturePose(gm, camera, out PoseSnapshot actualPose, out string poseError))
        {
            Fail("unsafe player/camera pose: " + poseError);
            return;
        }
        if (PortableRuntimeV2SpatialHlodController.IsEditorSessionOptedIn)
        {
            Fail("HLOD opt-in became active before census");
            return;
        }

        if (IsNoGameplayMutationRun)
        {
            liveOwnerAdapterTimeScale = Time.timeScale;
            liveOwnerAdapterGodMode = gm.PlayerEntity.GodMode;
            liveOwnerAdapterWorldTime = dfu.WorldTime.Now.ToSeconds().ToString(CultureInfo.InvariantCulture);
            poseStabilizationStartedAt = EditorApplication.timeSinceStartup;
            poseStabilizationDeadline = poseStabilizationStartedAt + PoseStabilizationWindowSeconds;
            poseStabilityCandidate = null;
            poseStablePolls = 0;
            poseStabilized = false;
            poseWaitLogged = false;
            liveOwnerAdapterPriorFingerprint = string.Empty;
            liveOwnerAdapterStableSamples = 0;
            SetStage("owner-adapter-settle", CensusTimeoutSeconds);
            Write((IsLiveDrawCallAbaRun ? "LIVE_DRAWCALL_ABA_BEGIN" :
                IsPartialV2HandoffRun ? "PARTIALV2_HANDOFF_BEGIN" : "READ_ONLY_OWNER_ADAPTER_BEGIN") +
                "; GodMode=" + liveOwnerAdapterGodMode +
                "; timeScale=" + F(liveOwnerAdapterTimeScale) +
                "; WorldTimeStart=" + liveOwnerAdapterWorldTime +
                "; climate=Temperate/Winter/Night; HLODOptIn=false; no gameplay-state/WorldTime writes" +
                (IsLiveDrawCallAbaRun || IsPartialV2HandoffRun ? "; renderer mutation limited to this qualified transaction" : "; no renderer writes"));
            Write("POSE_PRE_ADAPTER; " + DescribePose(actualPose));
            return;
        }

        gm.PlayerEntity.GodMode = true;
        if (!gm.PlayerEntity.GodMode)
        {
            Fail("GodMode could not be held constant during census");
            return;
        }

        Write("POSE_PRE_FREEZE_REFERENCE_COMPARE; " + DescribePose(actualPose));
        timeScaleOriginal = Time.timeScale;
        SessionState.SetFloat(Prefix + "TimeScaleOriginal", timeScaleOriginal);
        SessionState.SetBool(Prefix + "TimeScaleSaved", true);
        Time.timeScale = 0f;
        expectedWorldTime = dfu.WorldTime.Now.ToSeconds().ToString(CultureInfo.InvariantCulture);
        poseStabilizationStartedAt = EditorApplication.timeSinceStartup;
        poseStabilizationDeadline = poseStabilizationStartedAt + PoseStabilizationWindowSeconds;
        poseStabilityCandidate = null;
        poseStablePolls = 0;
        poseStabilized = false;
        poseWaitLogged = false;
        SetStage("settle-city", CensusTimeoutSeconds);
        Write("POSE_STABILIZATION_BEGIN; windowSeconds=" +
            PoseStabilizationWindowSeconds.ToString(CultureInfo.InvariantCulture) +
            "; requiredConsecutiveSamples=" + PoseStableSamplesRequired +
            "; preFreeze=" + DescribePose(actualPose));
        Write("FROZEN_CENSUS_CANDIDATE; " + selectedSaveIdentity + "; map=" + city.Summary.MapID +
            "; climate=" + city.CurrentClimate + "; season=" + city.CurrentSeason + "; window=" + city.WindowTextureStyle +
            "; GodMode=true; timeScale=0; worldTime=" + expectedWorldTime +
            "; player=" + actualPose.playerPosition + "/" + actualPose.playerRotation.eulerAngles +
            "; camera=" + actualPose.cameraPosition + "/" + actualPose.cameraRotation.eulerAngles);
    }

    private static bool TryValidateFrozenCensusState(out DaggerfallLocation city, out GameManager gm,
        out Camera camera, out string error)
    {
        city = null;
        gm = null;
        camera = null;
        error = string.Empty;

        if (SceneManager.GetActiveScene().path != GameScenePath)
        {
            error = "active scene is " + SceneManager.GetActiveScene().path;
            return false;
        }

        DaggerfallUnity dfu = DaggerfallUnity.Instance;
        gm = GameManager.Instance;
        SaveLoadManager saveLoad = SaveLoadManager.Instance;
        StartGameBehaviour start = UnityEngine.Object.FindObjectOfType<StartGameBehaviour>(true);
        if (dfu == null || !dfu.IsReady || !dfu.IsPathValidated || gm == null || !gm.IsReady ||
            !gm.IsPlayingGame() || saveLoad == null || !saveLoad.IsReady() || saveLoad.LoadInProgress ||
            !saveLoadEventReceived || start == null)
        {
            error = "DaggerfallUnity/gameplay/save-load readiness or normal save-load event was lost";
            return false;
        }

        string expectedSaveIdentity = "key=" + selectedSaveKey + ";saveName=" + SaveName + ";character=" + CharacterName;
        if (selectedSaveKey < 0 || !string.Equals(selectedSaveIdentity, expectedSaveIdentity, StringComparison.Ordinal))
        {
            error = "selected city_inside save identity is unavailable or changed";
            return false;
        }
        var selectedSaveInfo = saveLoad.GetSaveInfo(selectedSaveKey);
        if (!string.Equals(selectedSaveInfo.saveName, SaveName, StringComparison.Ordinal) ||
            !string.Equals(selectedSaveInfo.characterName, CharacterName, StringComparison.Ordinal))
        {
            error = "selected save slot no longer identifies the qualified city_inside character";
            return false;
        }

        DaggerfallUI ui = DaggerfallUI.Instance;
        string topWindow = ui == null || ui.UserInterfaceManager == null || ui.UserInterfaceManager.TopWindow == null
            ? string.Empty : ui.UserInterfaceManager.TopWindow.GetType().Name;
        if (start.LastStartMethod == StartGameBehaviour.StartMethods.TitleMenu ||
            start.StartMethod != StartGameBehaviour.StartMethods.DoNothing || start.SaveIndex != -1 ||
            topWindow != "DaggerfallHUD")
        {
            error = "normal city save/HUD state changed; topWindow=" + topWindow;
            return false;
        }

        if (gm.PlayerEntity == null || gm.PlayerObject == null || gm.PlayerGPS == null ||
            gm.PlayerEntity.Name != CharacterName || gm.PlayerGPS.CurrentMapID != CityMapId)
        {
            error = "player identity or Daggerfall City map changed";
            return false;
        }
        if (gm.IsPlayerInside || gm.PlayerEntity.CurrentHealth <= 0)
        {
            error = "player entered an interior/dungeon or is not in a healthy gameplay state";
            return false;
        }

        city = FindCityLocation();
        if (city == null || city.Summary.MapID != CityMapId || dfu.WorldTime == null)
        {
            error = "Daggerfall City location or WorldTime is unavailable";
            return false;
        }
        if (city.CurrentClimate != ClimateBases.Temperate || city.CurrentSeason != ClimateSeason.Winter ||
            city.WindowTextureStyle != WindowStyle.Night || dfu.WorldTime.Now.SeasonValue != DaggerfallDateTime.Seasons.Winter ||
            !dfu.WorldTime.Now.IsCityLightsOn ||
            !string.Equals(dfu.WorldTime.Now.ToSeconds().ToString(CultureInfo.InvariantCulture), expectedWorldTime, StringComparison.Ordinal))
        {
            error = "city climate/season/window/city-lights or WorldTime changed";
            return false;
        }

        ModManager mods = ModManager.Instance;
        if (mods == null || !mods.Initialized || mods.LoadedModCount != 0 ||
            DaggerfallUnity.Settings == null || DaggerfallUnity.Settings.AssetInjection)
        {
            error = "mod/settings state changed during census";
            return false;
        }
        if (gm.StreamingWorld == null || !gm.StreamingWorld.IsReady || gm.StreamingWorld.IsInit)
        {
            error = "streaming world is not settled";
            return false;
        }
        if (!gm.PlayerEntity.GodMode || PortableRuntimeV2SpatialHlodController.IsEditorSessionOptedIn ||
            Mathf.Abs(Time.timeScale) > 0.0001f)
        {
            error = "GodMode, HLOD-off, or frozen-census time-scale invariant changed";
            return false;
        }

        camera = gm.MainCamera;
        if (camera == null || !camera.isActiveAndEnabled || !camera.gameObject.activeInHierarchy)
        {
            error = "main camera is unavailable or inactive";
            return false;
        }
        return true;
    }

    private static bool TryValidateReadOnlyOwnerAdapterState(out DaggerfallLocation city,
        out GameManager gm, out Camera camera, out string error)
    {
        city = null;
        gm = null;
        camera = null;
        error = string.Empty;

        if (SceneManager.GetActiveScene().path != GameScenePath)
        {
            error = "active scene is " + SceneManager.GetActiveScene().path;
            return false;
        }

        DaggerfallUnity dfu = DaggerfallUnity.Instance;
        gm = GameManager.Instance;
        SaveLoadManager saveLoad = SaveLoadManager.Instance;
        StartGameBehaviour start = UnityEngine.Object.FindObjectOfType<StartGameBehaviour>(true);
        if (dfu == null || !dfu.IsReady || !dfu.IsPathValidated || gm == null || !gm.IsReady ||
            !gm.IsPlayingGame() || saveLoad == null || !saveLoad.IsReady() || saveLoad.LoadInProgress ||
            !saveLoadEventReceived || start == null)
        {
            error = "DaggerfallUnity/gameplay/save-load readiness or normal save-load event was lost";
            return false;
        }

        string expectedSaveIdentity = "key=" + selectedSaveKey + ";saveName=" + SaveName + ";character=" + CharacterName;
        if (selectedSaveKey < 0 || !string.Equals(selectedSaveIdentity, expectedSaveIdentity, StringComparison.Ordinal))
        {
            error = "selected city_inside save identity is unavailable or changed";
            return false;
        }
        var selectedSaveInfo = saveLoad.GetSaveInfo(selectedSaveKey);
        if (!string.Equals(selectedSaveInfo.saveName, SaveName, StringComparison.Ordinal) ||
            !string.Equals(selectedSaveInfo.characterName, CharacterName, StringComparison.Ordinal))
        {
            error = "selected save slot no longer identifies the qualified city_inside character";
            return false;
        }

        DaggerfallUI ui = DaggerfallUI.Instance;
        string topWindow = ui == null || ui.UserInterfaceManager == null || ui.UserInterfaceManager.TopWindow == null
            ? string.Empty : ui.UserInterfaceManager.TopWindow.GetType().Name;
        if (start.LastStartMethod == StartGameBehaviour.StartMethods.TitleMenu ||
            start.StartMethod != StartGameBehaviour.StartMethods.DoNothing || start.SaveIndex != -1 ||
            topWindow != "DaggerfallHUD")
        {
            error = "normal city save/HUD state changed; topWindow=" + topWindow;
            return false;
        }

        if (gm.PlayerEntity == null || gm.PlayerObject == null || gm.PlayerGPS == null ||
            gm.PlayerEntity.Name != CharacterName || gm.PlayerGPS.CurrentMapID != CityMapId)
        {
            error = "player identity or Daggerfall City map changed";
            return false;
        }
        if (gm.IsPlayerInside || gm.PlayerEntity.CurrentHealth <= 0)
        {
            error = "player entered an interior/dungeon or is not in a healthy gameplay state";
            return false;
        }

        city = FindCityLocation();
        if (city == null || city.Summary.MapID != CityMapId || dfu.WorldTime == null)
        {
            error = "Daggerfall City location or WorldTime is unavailable";
            return false;
        }
        if (city.CurrentClimate != ClimateBases.Temperate || city.CurrentSeason != ClimateSeason.Winter ||
            city.WindowTextureStyle != WindowStyle.Night || dfu.WorldTime.Now.SeasonValue != DaggerfallDateTime.Seasons.Winter ||
            !dfu.WorldTime.Now.IsCityLightsOn)
        {
            error = "strict Temperate/Winter/Night adapter climate gate changed";
            return false;
        }

        ModManager mods = ModManager.Instance;
        if (mods == null || !mods.Initialized || mods.LoadedModCount != 0 ||
            DaggerfallUnity.Settings == null || DaggerfallUnity.Settings.AssetInjection)
        {
            error = "mod/settings state changed during read-only owner adapter";
            return false;
        }
        if (gm.StreamingWorld == null || !gm.StreamingWorld.IsReady || gm.StreamingWorld.IsInit)
        {
            error = "streaming world is not settled";
            return false;
        }
        if (gm.PlayerEntity.GodMode != liveOwnerAdapterGodMode ||
            Mathf.Abs(Time.timeScale - liveOwnerAdapterTimeScale) > 0.0001f ||
            PortableRuntimeV2SpatialHlodController.IsEditorSessionOptedIn)
        {
            error = "saved GodMode/timeScale changed or HLOD opt-in became active";
            return false;
        }

        camera = gm.MainCamera;
        if (camera == null || !camera.isActiveAndEnabled || !camera.gameObject.activeInHierarchy)
        {
            error = "main camera is unavailable or inactive";
            return false;
        }
        return true;
    }

    private static void TickSettleReadOnlyOwnerAdapter()
    {
        if (!TryValidateReadOnlyOwnerAdapterState(out DaggerfallLocation city, out GameManager gm,
            out Camera camera, out string stateError))
        {
            Fail("read-only owner-adapter state changed after startup: " + stateError);
            return;
        }
        if (!TryCapturePose(gm, camera, out PoseSnapshot currentPose, out string poseError))
        {
            Fail("player/camera pose became invalid during read-only owner adapter; " + poseError);
            return;
        }

        double now = EditorApplication.timeSinceStartup;
        if (!poseStabilized)
        {
            if (!PoseMatchesSavedReference(currentPose))
            {
                poseStabilityCandidate = null;
                poseStablePolls = 0;
                if (!poseWaitLogged)
                {
                    Write("POSE_WAIT_SAVED_REFERENCE; " + DescribePose(currentPose));
                    poseWaitLogged = true;
                }
                if (now >= poseStabilizationDeadline)
                    Fail("pose did not reach the existing city_inside saved-reference tolerances within the bounded stabilization window; " + DescribePose(currentPose));
                return;
            }

            if (poseStabilityCandidate == null)
            {
                poseStabilityCandidate = currentPose;
                poseStablePolls = 1;
            }
            else if (PoseIsStable(poseStabilityCandidate, currentPose))
            {
                poseStablePolls++;
            }
            else
            {
                poseStabilityCandidate = currentPose;
                poseStablePolls = 1;
                Write("POSE_STABILITY_RESET; samples=1; " + DescribePose(currentPose));
            }

            if (poseStablePolls >= PoseStableSamplesRequired && now <= poseStabilizationDeadline)
            {
                censusPose = currentPose;
                poseStabilized = true;
                Write("POSE_STABILIZED; consecutiveSamples=" + poseStablePolls +
                    "; elapsedSeconds=" + (now - poseStabilizationStartedAt).ToString("0.000", CultureInfo.InvariantCulture) +
                    "; " + DescribePose(censusPose));
            }
            else if (now >= poseStabilizationDeadline)
            {
                Fail("saved-reference pose did not provide enough consecutive stable samples within the bounded window; stableSamples=" +
                    poseStablePolls + "; requiredSamples=" + PoseStableSamplesRequired + "; " + DescribePose(currentPose));
                return;
            }
            else
            {
                return;
            }
        }
        else if (!PoseMatchesSavedReference(currentPose) || !PoseIsStable(censusPose, currentPose))
        {
            Fail("player/camera pose changed after saved-reference stabilization; " + DescribePose(currentPose));
            return;
        }

        try
        {
            ARMRAL00ReadOnlyLiveOwnerAdapter.Snapshot sample =
                ARMRAL00ReadOnlyLiveOwnerAdapter.Capture(city);
            if (!sample.StreamingReady || !sample.BlockLoaded)
            {
                liveOwnerAdapterPriorFingerprint = string.Empty;
                liveOwnerAdapterStableSamples = 0;
                if (!waitingLogged)
                {
                    Write("WAITING_FOR_ARMRAL00; streamingReady=" + sample.StreamingReady +
                        "; blockLoaded=" + sample.BlockLoaded + "; detail=" + sample.LiveBlockDetail);
                    waitingLogged = true;
                }
                return;
            }

            if (string.Equals(sample.RendererFingerprint, liveOwnerAdapterPriorFingerprint, StringComparison.Ordinal))
                liveOwnerAdapterStableSamples++;
            else
            {
                liveOwnerAdapterPriorFingerprint = sample.RendererFingerprint;
                liveOwnerAdapterStableSamples = 1;
            }

            if (liveOwnerAdapterStableSamples < PoseStableSamplesRequired)
                return;

            ARMRAL00ReadOnlyLiveOwnerAdapter.Snapshot before = sample;
            ARMRAL00ReadOnlyLiveOwnerAdapter.Snapshot after =
                ARMRAL00ReadOnlyLiveOwnerAdapter.Capture(city);
            if (!string.Equals(before.RendererFingerprint, after.RendererFingerprint, StringComparison.Ordinal))
            {
                Fail("renderer/ownership fingerprint changed across the read-only capture boundary");
                return;
            }
            if (!TryValidateReadOnlyOwnerAdapterState(out DaggerfallLocation finalCity, out GameManager finalGm,
                out Camera finalCamera, out stateError) || finalCity != city ||
                !TryCapturePose(finalGm, finalCamera, out PoseSnapshot finalPose, out poseError) ||
                !PoseMatchesSavedReference(finalPose) || !PoseIsStable(censusPose, finalPose))
            {
                Fail("read-only owner-adapter READY fingerprint changed before decision: " +
                    (string.IsNullOrEmpty(stateError) ? poseError : stateError));
                return;
            }

            if (IsLiveDrawCallAbaRun)
            {
                SetStage("live-submission-aba", CensusTimeoutSeconds);
                if (!ARMRAL00PartialV2HandoffTransaction.BeginLiveDrawCallAbaDiagnostic(
                        city, finalCamera, OutputPath, Write,
                        delegate { return !failureInProgress && SessionState.GetBool(ActiveKey, false) &&
                            EditorApplication.isPlaying; }, out string beginError))
                {
                    if (beginError != null && beginError.StartsWith("UNQUALIFIED:", StringComparison.Ordinal))
                    {
                        Write(beginError);
                        SessionState.SetString(ResultKey, beginError);
                        SessionState.SetString(StageKey, "complete");
                        CleanupAndExit();
                        return;
                    }
                    Fail("ARMRAL00 live draw-call A/B/A failed closed before sampling: " + beginError);
                    return;
                }
                return;
            }

            if (IsPartialV2HandoffRun)
            {
                if (!ARMRAL00PartialV2HandoffTransaction.Run(
                        city,
                        finalCamera,
                        OutputPath,
                        Write,
                        delegate { return !failureInProgress && SessionState.GetBool(ActiveKey, false) &&
                            EditorApplication.isPlaying; },
                        out string handoffError))
                {
                    Fail("ARMRAL00 PartialV2 A/B/A transaction failed closed: " + handoffError);
                    return;
                }
                Write("PARTIALV2_HANDOFF_PASS; A/B/A renderer presentation captured and original ownership restored");
                SessionState.SetString(ResultKey, "PASS; ARMRAL00 PartialV2 A/B/A; original renderer/atlas restored");
                SessionState.SetString(StageKey, "complete");
                CleanupAndExit();
                return;
            }

            if (!ARMRAL00ReadOnlyLiveOwnerAdapter.RunDeterministicCases(out string caseSummary))
            {
                Fail("read-only adapter deterministic decision cases failed: " + caseSummary);
                return;
            }

            ARMRAL00ReadOnlyLiveOwnerAdapter.Decision decision =
                ARMRAL00ReadOnlyLiveOwnerAdapter.Evaluate(after);
            string worldTimeEnd = DaggerfallUnity.Instance.WorldTime.Now.ToSeconds().ToString(CultureInfo.InvariantCulture);
            Write("ADAPTER_CASES_PASS; " + caseSummary);
            Write("LIVE_SNAPSHOT; " + ARMRAL00ReadOnlyLiveOwnerAdapter.Describe(after));
            Write("RENDERER_FINGERPRINT_BEFORE=" + before.RendererFingerprint);
            Write("RENDERER_FINGERPRINT_AFTER=" + after.RendererFingerprint);
            Write("RENDERER_FINGERPRINT_STABLE=" +
                string.Equals(before.RendererFingerprint, after.RendererFingerprint, StringComparison.Ordinal));
            Write("WORLD_TIME_READ_ONLY; start=" + liveOwnerAdapterWorldTime + "; end=" + worldTimeEnd +
                "; harnessWrites=none; GodMode=" + liveOwnerAdapterGodMode +
                "; timeScale=" + F(liveOwnerAdapterTimeScale));
            Write("DECISION; verdict=" + decision.Verdict + "; code=" + decision.Code +
                "; blockers=" + decision.Blockers);
            Write("PASS; bounded read-only ARMRAL00 live-owner adapter qualification complete; no renderer selection or gameplay-state writes");
            SessionState.SetString(ResultKey, "PASS; live decision=" + decision.Verdict + "; code=" + decision.Code);
            SessionState.SetString(StageKey, "complete");
            CleanupAndExit();
        }
        catch (Exception ex)
        {
            Fail("read-only ARMRAL00 adapter capture failed: " + ex);
        }
    }

    private static void TickLiveDrawCallAba()
    {
        if (!ARMRAL00PartialV2HandoffTransaction.TickLiveDrawCallAbaDiagnostic(
                Write,
                delegate { return !failureInProgress && SessionState.GetBool(ActiveKey, false) &&
                    EditorApplication.isPlaying; },
                out bool completed, out string summary, out string error))
        {
            Fail("ARMRAL00 live draw-call A/B/A stopped safely: " + error);
            return;
        }
        if (!completed)
            return;

        Write("LIVE_DRAWCALL_ABA_COMPLETE; " + summary);
        SessionState.SetString(ResultKey, summary != null &&
            summary.StartsWith("qualified=true", StringComparison.Ordinal)
                ? "PASS; " + summary
                : "UNQUALIFIED; " + summary);
        SessionState.SetString(StageKey, "complete");
        CleanupAndExit();
    }

    private static bool TryCapturePose(GameManager gm, Camera camera, out PoseSnapshot pose, out string error)
    {
        pose = null;
        error = string.Empty;
        if (gm == null || gm.PlayerObject == null || camera == null)
        {
            error = "player object or main camera is missing";
            return false;
        }

        pose = CapturePose(gm, camera);
        if (!IsFinite(pose.playerPosition) || !IsFinite(pose.playerRotation) ||
            !IsFinite(pose.cameraPosition) || !IsFinite(pose.cameraRotation) ||
            !IsFinite(pose.cameraFieldOfView) || !IsFinite(pose.cameraAspect) ||
            !IsFinite(pose.cameraNearClip) || !IsFinite(pose.cameraFarClip) ||
            pose.cameraFieldOfView <= 1f || pose.cameraFieldOfView >= 179f ||
            pose.cameraAspect <= 0f || pose.cameraNearClip <= 0f || pose.cameraFarClip <= pose.cameraNearClip)
        {
            error = "player/camera pose or camera projection contains invalid values";
            return false;
        }
        if (Vector3.Distance(pose.playerPosition, pose.cameraPosition) > 5f)
        {
            error = "main camera is detached from the player by more than 5 m";
            return false;
        }
        return true;
    }

    private static PoseSnapshot CapturePose(GameManager gm, Camera camera)
    {
        PoseSnapshot pose = new PoseSnapshot();
        pose.playerPosition = gm.PlayerObject.transform.position;
        pose.playerRotation = gm.PlayerObject.transform.rotation;
        pose.cameraPosition = camera.transform.position;
        pose.cameraRotation = camera.transform.rotation;
        pose.cameraFieldOfView = camera.fieldOfView;
        pose.cameraAspect = camera.aspect;
        pose.cameraNearClip = camera.nearClipPlane;
        pose.cameraFarClip = camera.farClipPlane;
        return pose;
    }

    private static bool PoseIsStable(PoseSnapshot baseline, PoseSnapshot current)
    {
        if (baseline == null || current == null) return false;
        return Vector3.Distance(baseline.playerPosition, current.playerPosition) <= PoseStabilityPositionTolerance &&
            Quaternion.Angle(baseline.playerRotation, current.playerRotation) <= PoseStabilityAngleTolerance &&
            Vector3.Distance(baseline.cameraPosition, current.cameraPosition) <= PoseStabilityPositionTolerance &&
            Quaternion.Angle(baseline.cameraRotation, current.cameraRotation) <= PoseStabilityAngleTolerance &&
            Mathf.Abs(baseline.cameraFieldOfView - current.cameraFieldOfView) <= 0.001f &&
            Mathf.Abs(baseline.cameraAspect - current.cameraAspect) <= 0.001f &&
            Mathf.Abs(baseline.cameraNearClip - current.cameraNearClip) <= 0.001f &&
            Mathf.Abs(baseline.cameraFarClip - current.cameraFarClip) <= 0.01f;
    }

    private static bool PoseMatchesSavedReference(PoseSnapshot pose)
    {
        if (pose == null) return false;
        return Vector3.Distance(pose.playerPosition, SavedReferencePlayerPosition) <= PosePositionTolerance &&
            Quaternion.Angle(pose.playerRotation, SavedReferencePlayerRotation) <= PoseAngleTolerance &&
            Vector3.Distance(pose.cameraPosition, SavedReferenceCameraPosition) <= PosePositionTolerance &&
            Quaternion.Angle(pose.cameraRotation, SavedReferenceCameraRotation) <= PoseAngleTolerance;
    }

    private static string DescribePose(PoseSnapshot pose)
    {
        if (pose == null) return "pose=unavailable";
        float playerPositionDelta = Vector3.Distance(pose.playerPosition, SavedReferencePlayerPosition);
        float playerAngleDelta = Quaternion.Angle(pose.playerRotation, SavedReferencePlayerRotation);
        float cameraPositionDelta = Vector3.Distance(pose.cameraPosition, SavedReferenceCameraPosition);
        float cameraAngleDelta = Quaternion.Angle(pose.cameraRotation, SavedReferenceCameraRotation);
        return "savedReferencePlayerPosition=" + V3(SavedReferencePlayerPosition) +
            ";actualPlayerPosition=" + V3(pose.playerPosition) +
            ";playerPositionDeltaMeters=" + F(playerPositionDelta) +
            ";savedReferencePlayerRotationEuler=" + V3(SavedReferencePlayerRotation.eulerAngles) +
            ";actualPlayerRotationEuler=" + V3(pose.playerRotation.eulerAngles) +
            ";actualPlayerRotationQuaternion=" + Q4(pose.playerRotation) +
            ";playerRotationDeltaDegrees=" + F(playerAngleDelta) +
            ";playerMatchesPriorGate=" + (playerPositionDelta <= PosePositionTolerance && playerAngleDelta <= PoseAngleTolerance) +
            ";savedReferenceCameraPosition=" + V3(SavedReferenceCameraPosition) +
            ";actualCameraPosition=" + V3(pose.cameraPosition) +
            ";cameraPositionDeltaMeters=" + F(cameraPositionDelta) +
            ";savedReferenceCameraRotationEuler=" + V3(SavedReferenceCameraRotation.eulerAngles) +
            ";actualCameraRotationEuler=" + V3(pose.cameraRotation.eulerAngles) +
            ";actualCameraRotationQuaternion=" + Q4(pose.cameraRotation) +
            ";cameraRotationDeltaDegrees=" + F(cameraAngleDelta) +
            ";cameraMatchesPriorGate=" + (cameraPositionDelta <= PosePositionTolerance && cameraAngleDelta <= PoseAngleTolerance) +
            ";cameraFov=" + F(pose.cameraFieldOfView) + ";aspect=" + F(pose.cameraAspect) +
            ";near=" + F(pose.cameraNearClip) + ";far=" + F(pose.cameraFarClip);
    }

    private static void TickSettleCity()
    {
        if (!TryValidateFrozenCensusState(out DaggerfallLocation city, out GameManager gm,
            out Camera camera, out string stateError))
        {
            Fail("census state changed after pose capture: " + stateError);
            return;
        }
        if (!TryCapturePose(gm, camera, out PoseSnapshot currentPose, out string poseError))
        {
            Fail("player/camera pose became invalid during the frozen census; " + poseError);
            return;
        }

        double now = EditorApplication.timeSinceStartup;
        if (!poseStabilized)
        {
            if (!PoseMatchesSavedReference(currentPose))
            {
                poseStabilityCandidate = null;
                poseStablePolls = 0;
                if (!poseWaitLogged)
                {
                    Write("POSE_WAIT_SAVED_REFERENCE; " + DescribePose(currentPose));
                    poseWaitLogged = true;
                }
                if (now >= poseStabilizationDeadline)
                    Fail("pose did not reach the existing saved-reference tolerances within the bounded stabilization window; " + DescribePose(currentPose));
                return;
            }

            if (poseStabilityCandidate == null)
            {
                poseStabilityCandidate = currentPose;
                poseStablePolls = 1;
            }
            else if (PoseIsStable(poseStabilityCandidate, currentPose))
            {
                poseStablePolls++;
            }
            else
            {
                poseStabilityCandidate = currentPose;
                poseStablePolls = 1;
                Write("POSE_STABILITY_RESET; samples=1; " + DescribePose(currentPose));
            }

            if (poseStablePolls >= PoseStableSamplesRequired && now <= poseStabilizationDeadline)
            {
                censusPose = currentPose;
                poseStabilized = true;
                Write("POSE_STABILIZED; consecutiveSamples=" + poseStablePolls +
                    "; elapsedSeconds=" + (now - poseStabilizationStartedAt).ToString("0.000", CultureInfo.InvariantCulture) +
                    "; " + DescribePose(censusPose));
            }
            else if (now >= poseStabilizationDeadline)
            {
                Fail("saved-reference pose did not provide enough consecutive stable samples within the bounded window; stableSamples=" +
                    poseStablePolls + "; requiredSamples=" + PoseStableSamplesRequired + "; " + DescribePose(currentPose));
                return;
            }
            else
            {
                return;
            }
        }
        else if (!PoseMatchesSavedReference(currentPose) || !PoseIsStable(censusPose, currentPose))
        {
            Fail("player/camera pose changed after saved-reference stabilization; " + DescribePose(currentPose));
            return;
        }

        if (SessionState.GetBool(AuditOnlyKey, false))
        {
            if (SessionState.GetBool(HybridProofKey, false))
                CaptureArmrMaterialHybridProof(city);
            else
                CaptureArmrMaterialAudit(city);
            return;
        }

        int width = city.Summary.LegacyLocation.Exterior.ExteriorData.Width;
        int height = city.Summary.LegacyLocation.Exterior.ExteriorData.Height;
        List<BlockRecord> blocks = CollectBlocks(city, true);
        int expected = width * height;
        if (blocks.Count != expected || PortableRuntimeV2StockCombinedModelsTierTarget.PendingFarBuildCount != 0)
        {
            if (!waitingLogged)
            {
                Write("WAITING_FOR_STABLE_CENSUS; blocks=" + blocks.Count + "; expected=" + expected +
                    "; pendingFar=" + PortableRuntimeV2StockCombinedModelsTierTarget.PendingFarBuildCount);
                waitingLogged = true;
            }
            stablePolls = 0;
            priorSignature = string.Empty;
            return;
        }

        string signature = BuildSignature(blocks);
        if (signature == priorSignature)
            stablePolls++;
        else
        {
            priorSignature = signature;
            stablePolls = 0;
        }

        if (stablePolls < StablePollsRequired)
            return;

        CaptureCensus(city, blocks, width, height);
    }

    private static void CaptureArmrMaterialAudit(DaggerfallLocation city)
    {
        try
        {
            if (!TryValidateFrozenCensusState(out DaggerfallLocation validatedCity, out GameManager gm,
                out Camera camera, out string stateError) || validatedCity != city)
                throw new InvalidOperationException("READY fingerprint changed before target audit: " + stateError);
            if (!TryCapturePose(gm, camera, out PoseSnapshot pose, out string poseError) ||
                censusPose == null || !PoseIsStable(censusPose, pose))
                throw new InvalidOperationException("Saved control pose changed before target audit: " + poseError);

            DaggerfallUnity dfu = DaggerfallUnity.Instance;
            if (city == null || city.Summary.MapID != CityMapId || dfu == null || dfu.ContentReader == null ||
                dfu.ContentReader.MapFileReader == null || dfu.ContentReader.BlockFileReader == null)
                throw new InvalidOperationException("Daggerfall City or map identity readers are unavailable.");

            Transform selectedRoot = null;
            int selectedX = -1;
            int selectedY = -1;
            Transform[] transforms = city.GetComponentsInChildren<Transform>(true);
            float side = RMBLayout.RMBSide;
            for (int i = 0; i < transforms.Length; i++)
            {
                Transform root = transforms[i];
                if (root == null || !root.name.StartsWith("DaggerfallBlock [", StringComparison.Ordinal) ||
                    !root.name.EndsWith(".RMB]", StringComparison.Ordinal) || root.GetComponent<DaggerfallRMBBlock>() == null)
                    continue;

                Vector3 local = city.transform.InverseTransformPoint(root.position);
                int x = Mathf.RoundToInt(local.x / side);
                int y = Mathf.RoundToInt(local.z / side);
                if (x != 4 || y != 5)
                    continue;
                if (selectedRoot != null)
                    throw new InvalidOperationException("More than one loaded RMB root maps to Daggerfall City grid (4,5).");

                string expectedIdentity = dfu.ContentReader.BlockFileReader.CheckName(
                    dfu.ContentReader.MapFileReader.GetRmbBlockName(city.Summary.LegacyLocation, x, y));
                string actualIdentity = root.name.Substring("DaggerfallBlock [".Length,
                    root.name.Length - "DaggerfallBlock [".Length - 1);
                if (!string.Equals(actualIdentity, "ARMRAL00.RMB", StringComparison.OrdinalIgnoreCase) ||
                    !string.Equals(actualIdentity, expectedIdentity, StringComparison.OrdinalIgnoreCase) ||
                    Mathf.Abs(local.x - x * side) > 0.05f || Mathf.Abs(local.z - y * side) > 0.05f)
                    throw new InvalidOperationException("Grid (4,5) RMB identity or alignment mismatch: root=" +
                        actualIdentity + "; map=" + expectedIdentity + "; local=" + local);
                selectedRoot = root;
                selectedX = x;
                selectedY = y;
            }

            if (selectedRoot == null)
                throw new InvalidOperationException("ARMRAL00.RMB at grid (4,5) is not loaded in the settled city.");

            Transform models = selectedRoot.Find("Models");
            Transform combined = models == null ? null : models.Find("CombinedModels");
            if (combined == null)
                throw new InvalidOperationException("ARMRAL00 Models/CombinedModels is missing.");
            PortableRuntimeV2StockCombinedModelsTierTarget target =
                combined.GetComponent<PortableRuntimeV2StockCombinedModelsTierTarget>();
            MeshRenderer renderer = combined.GetComponent<MeshRenderer>();
            MeshFilter filter = combined.GetComponent<MeshFilter>();
            DaggerfallMesh daggerfallMesh = combined.GetComponent<DaggerfallMesh>();
            PortableRuntimeV2CombinedModelsAtlasTarget atlasTarget =
                combined.GetComponent<PortableRuntimeV2CombinedModelsAtlasTarget>();
            if (target == null || renderer == null || filter == null || daggerfallMesh == null)
                throw new InvalidOperationException("ARMRAL00 CombinedModels is missing a required mesh/renderer/tier component.");

            Mesh guardedMesh;
            Material[] guardedMaterials;
            string guardedMaterialSource;
            if (atlasTarget != null && atlasTarget.IsExteriorSource)
            {
                if (!atlasTarget.TryGetStockPresentation(out guardedMesh, out guardedMaterials))
                    throw new InvalidOperationException("Atlas target could not return its exact stock presentation.");
                guardedMaterialSource = "atlas stock presentation";
            }
            else
            {
                guardedMesh = filter.sharedMesh;
                guardedMaterials = renderer.sharedMaterials;
                guardedMaterialSource = "source renderer sharedMaterials";
            }

            if (guardedMesh == null || guardedMaterials == null)
                throw new InvalidOperationException("The production guard's stock mesh/material set is unavailable.");

            PortableRuntimeV2StockCombinedModelsFarFailureReport lastFailure = target.LastFarFailure;
            if (lastFailure.Primary != PortableRuntimeV2StockCombinedModelsFarFailureReason.UnsupportedMaterialKeywords)
                throw new InvalidOperationException("Current production failure changed from UnsupportedMaterialKeywords to " +
                    lastFailure.Primary + "; refusing to misclassify this target.");

            int[] textureKeys = daggerfallMesh.GetDefaultTextures();
            if (textureKeys == null || textureKeys.Length != guardedMaterials.Length ||
                guardedMaterials.Length != guardedMesh.subMeshCount)
                throw new InvalidOperationException("Stock material/submesh/default-texture counts do not align: materials=" +
                    guardedMaterials.Length + "; submeshes=" + guardedMesh.subMeshCount + "; textureKeys=" +
                    (textureKeys == null ? -1 : textureKeys.Length));

            MethodInfo collectMaterialFailures = typeof(PortableRuntimeV2StockCombinedModelsTierTarget).GetMethod(
                "CollectMaterialFailures", BindingFlags.NonPublic | BindingFlags.Static);
            if (collectMaterialFailures == null)
                throw new InvalidOperationException("Production per-material eligibility method was not found.");

            string materialsPath = Path.Combine(OutputPath, "armral00_material_slots.tsv");
            using (StreamWriter writer = new StreamWriter(materialsPath, false, new UTF8Encoding(false)))
            {
                Row(writer, "slot", "materialName", "shader", "shaderKeywords", "keywordEmission", "keywordNormalMap",
                    "keywordCutout", "keywordAlphaBlend", "keywordAlphaPremultiply", "renderType", "renderQueue", "passCount", "mainTextureType", "mainTextureName",
                    "mainTextureSize", "textureKey", "archive", "record", "frame", "effectiveArchive", "expectedTextureName",
                    "textureEmissive", "windowArchive", "spectralArchive", "renderTypeTag", "colorRGBA", "emissionRGBA",
                    "emissionMap", "mainTexScale", "mainTexOffset", "cutoff", "animatedComponent", "slotTopology",
                    "slotIndices", "slotTriangles", "perSlotGuardReasons");

                for (int slot = 0; slot < guardedMaterials.Length; slot++)
                {
                    Material material = guardedMaterials[slot];
                    int archive, record, frame;
                    MaterialReader.ReverseTextureKey(textureKeys[slot], out archive, out record, out frame);
                    int effectiveArchive = ClimateSwaps.ApplyClimate(
                        archive, record, daggerfallMesh.Climate, daggerfallMesh.Season);

                    PortableRuntimeV2StockCombinedModelsFarFailureReport slotReport =
                        default(PortableRuntimeV2StockCombinedModelsFarFailureReport);
                    slotReport.SlotIndex = -1;
                    object[] args = new object[]
                    {
                        material, effectiveArchive, record, frame, slot, true, slotReport, false
                    };
                    collectMaterialFailures.Invoke(null, args);
                    slotReport = (PortableRuntimeV2StockCombinedModelsFarFailureReport)args[6];

                    Texture mainTexture = material == null || !material.HasProperty("_MainTex")
                        ? null : material.GetTexture("_MainTex");
                    Texture emissionMap = material == null || !material.HasProperty("_EmissionMap")
                        ? null : material.GetTexture("_EmissionMap");
                    string[] keywords = material == null ? Array.Empty<string>() : material.shaderKeywords;
                    Array.Sort(keywords, StringComparer.Ordinal);
                    Color color = material != null && material.HasProperty("_Color")
                        ? material.GetColor("_Color") : Color.white;
                    Color emission = material != null && material.HasProperty("_EmissionColor")
                        ? material.GetColor("_EmissionColor") : Color.black;
                    Vector2 scale = material != null && material.HasProperty("_MainTex")
                        ? material.GetTextureScale("_MainTex") : Vector2.one;
                    Vector2 offset = material != null && material.HasProperty("_MainTex")
                        ? material.GetTextureOffset("_MainTex") : Vector2.zero;
                    bool textureEmissive = dfu.MaterialReader != null && dfu.MaterialReader.TextureReader != null &&
                        dfu.MaterialReader.TextureReader.IsEmissive(effectiveArchive, record);
                    int indexCount = (long)slot < guardedMesh.subMeshCount ? (int)guardedMesh.GetIndexCount(slot) : 0;
                    string topology = slot < guardedMesh.subMeshCount ? guardedMesh.GetTopology(slot).ToString() : "missing";
                    string materialName = material == null ? "<null>" : material.name;
                    string shaderName = material == null || material.shader == null ? "<null>" : material.shader.name;
                    string mainTextureType = mainTexture == null ? "<null>" : mainTexture.GetType().Name;
                    string mainTextureName = mainTexture == null ? "<null>" : mainTexture.name;
                    string mainTextureSize = mainTexture == null ? string.Empty : mainTexture.width + "x" + mainTexture.height;
                    string expectedTextureName = string.Format(CultureInfo.InvariantCulture,
                        "TEXTURE.{0:000} [Index={1}]", effectiveArchive, record);
                    float cutoff = material != null && material.HasProperty("_Cutoff") ? material.GetFloat("_Cutoff") : -1f;
                    string animationState = (combined.GetComponent<Animator>() != null ? "Animator;" : string.Empty) +
                        (combined.GetComponent<Animation>() != null ? "Animation;" : string.Empty) +
                        (combined.GetComponent<AnimatedMaterial>() != null ? "AnimatedMaterial" : string.Empty);

                    Row(writer, slot, materialName, shaderName, string.Join(",", keywords),
                        HasKeyword(keywords, "_EMISSION"), HasKeyword(keywords, "_NORMALMAP"),
                        HasKeyword(keywords, "_ALPHATEST_ON"), HasKeyword(keywords, "_ALPHABLEND_ON"),
                        HasKeyword(keywords, "_ALPHAPREMULTIPLY_ON"),
                        material == null ? string.Empty : material.GetTag("RenderType", true, string.Empty),
                        material == null ? -1 : material.renderQueue, material == null ? -1 : material.passCount,
                        mainTextureType, mainTextureName, mainTextureSize, textureKeys[slot], archive, record, frame,
                        effectiveArchive, expectedTextureName, textureEmissive,
                        ClimateSwaps.IsExteriorWindow(effectiveArchive, record), TextureFile.IsSpectralArchive(effectiveArchive),
                        material == null ? string.Empty : material.GetTag("RenderType", true, string.Empty),
                        ColorText(color), ColorText(emission), emissionMap == null ? "<null>" : emissionMap.name,
                        Vector2Text(scale), Vector2Text(offset), cutoff, animationState, topology, indexCount,
                        topology == MeshTopology.Triangles.ToString() ? indexCount / 3 : 0, FailureReasons(slotReport));
                }
            }

            string currentRendererMaterials = MaterialSummary(renderer);
            long stockTriangles = Triangles(guardedMesh);
            string saveIdentity = selectedSaveIdentity;
            using (StreamWriter writer = new StreamWriter(Path.Combine(OutputPath, "armral00_audit.tsv"), false, new UTF8Encoding(false)))
            {
                Row(writer, "field", "value");
                Row(writer, "capture", "single target; no city census");
                Row(writer, "save", saveIdentity);
                Row(writer, "map", city.Summary.MapID);
                Row(writer, "grid", selectedX + "," + selectedY);
                Row(writer, "rmb", "ARMRAL00.RMB");
                Row(writer, "climate", city.CurrentClimate);
                Row(writer, "season", city.CurrentSeason);
                Row(writer, "windowStyle", city.WindowTextureStyle);
                Row(writer, "worldTimeSeconds", expectedWorldTime);
                Row(writer, "playerPosition", V3(pose.playerPosition));
                Row(writer, "playerRotation", Q4(pose.playerRotation));
                Row(writer, "cameraPosition", V3(pose.cameraPosition));
                Row(writer, "cameraRotation", Q4(pose.cameraRotation));
                Row(writer, "cameraFov", F(pose.cameraFieldOfView));
                Row(writer, "targetPath", GetPath(combined));
                Row(writer, "targetActive", target.isActiveAndEnabled && combined.gameObject.activeInHierarchy);
                Row(writer, "ownerActive", ReadBool(target, "hasOwnership"));
                Row(writer, "requestedTier", ReadField(target, "requestedTier"));
                Row(writer, "visibilitySuppressed", ReadBool(target, "visibilitySuppressed"));
                Row(writer, "currentRendererEnabled", renderer.enabled);
                Row(writer, "currentRendererMaterialSummary", currentRendererMaterials);
                Row(writer, "guardedMaterialSource", guardedMaterialSource);
                Row(writer, "guardedMaterialSlots", guardedMaterials.Length);
                Row(writer, "guardedSubmeshes", guardedMesh.subMeshCount);
                Row(writer, "guardedVertices", guardedMesh.vertexCount);
                Row(writer, "guardedTriangles", stockTriangles);
                Row(writer, "productionLastFailure", lastFailure.Primary);
                Row(writer, "productionLastFailureSlot", lastFailure.SlotIndex);
                Row(writer, "productionLastFailureMask", lastFailure.ReasonMask);
                Row(writer, "assetInjection", DaggerfallUnity.Settings.AssetInjection);
                Row(writer, "modsLoaded", ModManager.Instance == null ? -1 : ModManager.Instance.LoadedModCount);
                Row(writer, "shaderKeywordGuard", "material.shaderKeywords.Length != 0 => UnsupportedMaterialKeywords");
                Row(writer, "candidateBuilt", false);
                Row(writer, "rendererOrMeshMutation", false);
                Row(writer, "gameplaySaveWritten", false);
                Row(writer, "worldTimeWritten", false);
                Row(writer, "playerCameraTransformWritten", false);
            }

            Write("ARMRAL00_AUDIT_PASS; failure=" + lastFailure.Primary + "; failureSlot=" + lastFailure.SlotIndex +
                "; stockMaterialSlots=" + guardedMaterials.Length + "; stockSubmeshes=" + guardedMesh.subMeshCount +
                "; triangles=" + stockTriangles + "; materialSource=" + guardedMaterialSource +
                "; artifacts=" + OutputPath);
            SessionState.SetString(ResultKey, "PASS; targeted ARMRAL00 material/eligibility audit captured; no census or candidate");
            SessionState.SetString(StageKey, "complete");
            CleanupAndExit();
        }
        catch (Exception ex)
        {
            Fail("ARMRAL00 target material audit failed: " + ex);
        }
    }

    private static void CaptureArmrMaterialHybridProof(DaggerfallLocation city)
    {
        try
        {
            if (!TryValidateFrozenCensusState(out DaggerfallLocation validatedCity, out GameManager gm,
                out Camera camera, out string stateError) || validatedCity != city)
                throw new InvalidOperationException("READY fingerprint changed before hybrid proof: " + stateError);
            if (!TryCapturePose(gm, camera, out PoseSnapshot pose, out string poseError) ||
                censusPose == null || !PoseIsStable(censusPose, pose))
                throw new InvalidOperationException("Saved control pose changed before hybrid proof: " + poseError);

            DaggerfallUnity dfu = DaggerfallUnity.Instance;
            if (city == null || city.Summary.MapID != CityMapId || dfu == null || dfu.ContentReader == null ||
                dfu.ContentReader.MapFileReader == null || dfu.ContentReader.BlockFileReader == null)
                throw new InvalidOperationException("Daggerfall City or map identity readers are unavailable.");

            Transform selectedRoot = null;
            Transform[] transforms = city.GetComponentsInChildren<Transform>(true);
            float side = RMBLayout.RMBSide;
            for (int i = 0; i < transforms.Length; i++)
            {
                Transform root = transforms[i];
                if (root == null || !root.name.StartsWith("DaggerfallBlock [", StringComparison.Ordinal) ||
                    !root.name.EndsWith(".RMB]", StringComparison.Ordinal) || root.GetComponent<DaggerfallRMBBlock>() == null)
                    continue;

                Vector3 local = city.transform.InverseTransformPoint(root.position);
                int x = Mathf.RoundToInt(local.x / side);
                int y = Mathf.RoundToInt(local.z / side);
                if (x != 4 || y != 5)
                    continue;
                if (selectedRoot != null)
                    throw new InvalidOperationException("More than one loaded RMB root maps to Daggerfall City grid (4,5).");

                string expectedIdentity = dfu.ContentReader.BlockFileReader.CheckName(
                    dfu.ContentReader.MapFileReader.GetRmbBlockName(city.Summary.LegacyLocation, x, y));
                string actualIdentity = root.name.Substring("DaggerfallBlock [".Length,
                    root.name.Length - "DaggerfallBlock [".Length - 1);
                if (!string.Equals(actualIdentity, "ARMRAL00.RMB", StringComparison.OrdinalIgnoreCase) ||
                    !string.Equals(actualIdentity, expectedIdentity, StringComparison.OrdinalIgnoreCase) ||
                    Mathf.Abs(local.x - x * side) > 0.05f || Mathf.Abs(local.z - y * side) > 0.05f)
                    throw new InvalidOperationException("Grid (4,5) RMB identity or alignment mismatch: root=" +
                        actualIdentity + "; map=" + expectedIdentity + "; local=" + local);
                selectedRoot = root;
            }
            if (selectedRoot == null)
                throw new InvalidOperationException("ARMRAL00.RMB at grid (4,5) is not loaded in the settled city.");

            Transform models = selectedRoot.Find("Models");
            Transform combined = models == null ? null : models.Find("CombinedModels");
            if (combined == null)
                throw new InvalidOperationException("ARMRAL00 Models/CombinedModels is missing.");
            PortableRuntimeV2StockCombinedModelsTierTarget target =
                combined.GetComponent<PortableRuntimeV2StockCombinedModelsTierTarget>();
            MeshRenderer renderer = combined.GetComponent<MeshRenderer>();
            MeshFilter filter = combined.GetComponent<MeshFilter>();
            DaggerfallMesh daggerfallMesh = combined.GetComponent<DaggerfallMesh>();
            PortableRuntimeV2CombinedModelsAtlasTarget atlasTarget =
                combined.GetComponent<PortableRuntimeV2CombinedModelsAtlasTarget>();
            if (target == null || renderer == null || filter == null || daggerfallMesh == null)
                throw new InvalidOperationException("ARMRAL00 CombinedModels is missing a required mesh/renderer/tier component.");
            if (!renderer.enabled || ReadBool(target, "hasOwnership") || ReadBool(target, "visibilitySuppressed") ||
                ReadBool(target, "spatialHlodOverrideActive"))
                throw new InvalidOperationException("ARMRAL00 renderer/owner state is not the unowned, unsuppressed stock control.");
            if (PortableRuntimeV2SpatialHlodController.IsEditorSessionOptedIn)
                throw new InvalidOperationException("HLOD opt-in became active before the hybrid proof.");

            Mesh guardedMesh;
            Material[] guardedMaterials;
            string guardedMaterialSource;
            if (atlasTarget != null && atlasTarget.IsExteriorSource)
            {
                if (!atlasTarget.IsAtlasPresentationActive)
                    throw new InvalidOperationException("The current stock control is not using the qualified Atlas presentation.");
                if (!atlasTarget.TryGetStockPresentation(out guardedMesh, out guardedMaterials))
                    throw new InvalidOperationException("Atlas target could not return its exact stock presentation.");
                guardedMaterialSource = "atlas stock presentation";
            }
            else
            {
                guardedMesh = filter.sharedMesh;
                guardedMaterials = renderer.sharedMaterials;
                guardedMaterialSource = "source renderer sharedMaterials";
            }
            if (guardedMesh == null || guardedMaterials == null ||
                target.LastFarFailure.Primary != PortableRuntimeV2StockCombinedModelsFarFailureReason.UnsupportedMaterialKeywords ||
                target.LastFarFailure.SlotIndex != 1)
                throw new InvalidOperationException("Production failure identity changed; refusing to build a candidate.");

            int[] textureKeys = daggerfallMesh.GetDefaultTextures();
            if (guardedMaterials.Length != guardedMesh.subMeshCount ||
                textureKeys == null || textureKeys.Length != guardedMaterials.Length)
                throw new InvalidOperationException("Exact stock material/submesh/default-texture counts do not align.");

            hybridSourceRenderer = renderer;
            hybridSourceFilter = filter;
            hybridSourceRendererMesh = filter.sharedMesh;
            hybridSourceRendererMaterials = renderer.sharedMaterials;
            hybridSourceRendererWasEnabled = renderer.enabled;
            hybridOriginalClimate = daggerfallMesh.Climate;
            hybridOriginalSeason = daggerfallMesh.Season;
            hybridOriginalWindowStyle = daggerfallMesh.WindowStyle;
            hybridSourceAtlasTarget = atlasTarget;
            hybridAtlasWasApplied = atlasTarget != null && atlasTarget.IsExteriorSource && atlasTarget.IsAtlasPresentationActive;
            hybridSourceStateCaptured = true;

            MethodInfo collectFailures = typeof(PortableRuntimeV2StockCombinedModelsTierTarget).GetMethod(
                "CollectMaterialFailures", BindingFlags.NonPublic | BindingFlags.Static);
            if (collectFailures == null)
                throw new InvalidOperationException("Production per-material eligibility method was not found.");

            List<int> staticSlots = new List<int>();
            List<int> windowSlots = new List<int>();
            List<int[]> windowIndices = new List<int[]>();
            List<int> expectedStaticIndices = new List<int>();
            List<int> expectedWindowIndices = new List<int>();
            for (int slot = 0; slot < guardedMaterials.Length; slot++)
            {
                int archive, record, frame;
                MaterialReader.ReverseTextureKey(textureKeys[slot], out archive, out record, out frame);
                int effectiveArchive = ClimateSwaps.ApplyClimate(
                    archive, record, daggerfallMesh.Climate, daggerfallMesh.Season);
                PortableRuntimeV2StockCombinedModelsFarFailureReport slotReport =
                    default(PortableRuntimeV2StockCombinedModelsFarFailureReport);
                slotReport.SlotIndex = -1;
                object[] args = new object[]
                {
                    guardedMaterials[slot], effectiveArchive, record, frame, slot, true, slotReport, false
                };
                collectFailures.Invoke(null, args);
                slotReport = (PortableRuntimeV2StockCombinedModelsFarFailureReport)args[6];
                bool window = ClimateSwaps.IsExteriorWindow(effectiveArchive, record);
                string[] keywords = guardedMaterials[slot] == null
                    ? Array.Empty<string>() : guardedMaterials[slot].shaderKeywords;
                bool emittedWindow = window && HasKeyword(keywords, "_EMISSION") &&
                    slotReport.HasReason(PortableRuntimeV2StockCombinedModelsFarFailureReason.UnsupportedMaterialKeywords) &&
                    slotReport.HasReason(PortableRuntimeV2StockCombinedModelsFarFailureReason.Emission) &&
                    slotReport.HasReason(PortableRuntimeV2StockCombinedModelsFarFailureReason.DynamicWindow) &&
                    keywords.Length == 1;
                int[] indices = guardedMesh.GetTriangles(slot, true);
                if (emittedWindow)
                {
                    windowSlots.Add(slot);
                    windowIndices.Add(indices);
                    expectedWindowIndices.AddRange(indices);
                }
                else
                {
                    if (keywords.Length != 0 || slotReport.Primary != PortableRuntimeV2StockCombinedModelsFarFailureReason.None)
                        throw new InvalidOperationException("Non-window source slot " + slot +
                            " is not proven safe for the existing opaque FAR color contract: " + FailureReasons(slotReport));
                    staticSlots.Add(slot);
                    expectedStaticIndices.AddRange(indices);
                }
            }
            if (staticSlots.Count != 34 || windowSlots.Count != 6 ||
                windowSlots[0] != 1 || expectedStaticIndices.Count / 3 != 1662 ||
                expectedWindowIndices.Count / 3 != 183)
                throw new InvalidOperationException("Material partition differs from the completed 34-static/6-window audit.");

            int staticEffectiveTextureArchiveCount;
            List<Color32> colors = BuildArmrHybridStaticColors(
                dfu, daggerfallMesh, guardedMaterials, staticSlots, out staticEffectiveTextureArchiveCount);

            hybridStaticInputMesh = UnityEngine.Object.Instantiate(guardedMesh);
            hybridStaticInputMesh.name = "ARMRAL00_StaticSourceSlots_EditorProof";
            for (int i = 0; i < windowSlots.Count; i++)
                hybridStaticInputMesh.SetTriangles(Array.Empty<int>(), windowSlots[i], false);
            hybridStaticInputMesh.bounds = guardedMesh.bounds;
            PortableRuntimeV2ExteriorFarProxyMeshBuildResult farBuild =
                PortableRuntimeV2ExteriorFarProxyMeshBuilder.Build(hybridStaticInputMesh, colors);
            if (farBuild == null || !farBuild.Succeeded || farBuild.Mesh == null || farBuild.Mesh.subMeshCount != 1)
                throw new InvalidOperationException("Static FAR candidate failed exact source-index coverage: " +
                    (farBuild == null ? "null build" : farBuild.Failure + "/" + farBuild.FailureDetail));
            hybridFarProxyMesh = farBuild.Mesh;
            if (hybridFarProxyMesh.GetTriangles(0, true).Length != expectedStaticIndices.Count ||
                !IndexSequenceEquals(hybridFarProxyMesh.GetTriangles(0, true), expectedStaticIndices))
                throw new InvalidOperationException("Static FAR candidate failed exact source-index coverage.");
            hybridWindowMesh = UnityEngine.Object.Instantiate(guardedMesh);
            hybridWindowMesh.name = "ARMRAL00_DynamicWindowSourceSlots_EditorProof";
            hybridWindowMesh.subMeshCount = windowSlots.Count;
            for (int i = 0; i < windowSlots.Count; i++)
            {
                hybridWindowMesh.SetTriangles(windowIndices[i], i, false);
                if (!IndexSequenceEquals(hybridWindowMesh.GetTriangles(i, true), windowIndices[i]))
                    throw new InvalidOperationException("Window candidate changed source index order at window subset slot " + i + ".");
            }
            hybridWindowMesh.bounds = guardedMesh.bounds;
            if (Triangles(hybridWindowMesh) != expectedWindowIndices.Count / 3 ||
                Triangles(hybridFarProxyMesh) + Triangles(hybridWindowMesh) != Triangles(guardedMesh))
                throw new InvalidOperationException("Hybrid candidate triangle coverage differs from the exact stock source.");

            Shader farShader = Shader.Find("Portable Runtime V2/RK3326/ExteriorFarProxy");
            if (farShader == null)
                throw new InvalidOperationException("Existing opaque FAR proxy shader is unavailable.");
            hybridFarMaterial = new Material(farShader);
            hybridFarMaterial.name = "ARMRAL00_StaticFarProxy_EditorProof";

            hybridRoot = new GameObject("ARMRAL00 Static FAR Proxy Editor Proof");
            hybridRoot.hideFlags = HideFlags.HideAndDontSave;
            hybridRoot.layer = combined.gameObject.layer;
            hybridRoot.transform.SetParent(combined, false);
            MeshFilter staticFilter = hybridRoot.AddComponent<MeshFilter>();
            staticFilter.sharedMesh = hybridFarProxyMesh;
            hybridStaticRenderer = hybridRoot.AddComponent<MeshRenderer>();
            hybridStaticRenderer.sharedMaterial = hybridFarMaterial;
            CopyRendererSettings(renderer, hybridStaticRenderer);
            hybridStaticRenderer.enabled = false;

            hybridWindowRoot = new GameObject("ARMRAL00 Original Dynamic Windows Editor Proof");
            hybridWindowRoot.hideFlags = HideFlags.HideAndDontSave;
            hybridWindowRoot.layer = combined.gameObject.layer;
            hybridWindowRoot.transform.SetParent(combined, false);
            MeshFilter windowFilter = hybridWindowRoot.AddComponent<MeshFilter>();
            windowFilter.sharedMesh = hybridWindowMesh;
            hybridWindowRenderer = hybridWindowRoot.AddComponent<MeshRenderer>();
            CopyRendererSettings(renderer, hybridWindowRenderer);
            hybridWindowRoot.AddComponent<DaggerfallMesh>();
            hybridWindowDaggerfallMesh = hybridWindowRoot.GetComponent<DaggerfallMesh>();
            int[] windowTextureKeys = new int[windowSlots.Count];
            for (int i = 0; i < windowSlots.Count; i++)
                windowTextureKeys[i] = textureKeys[windowSlots[i]];
            hybridWindowDaggerfallMesh.SetDefaultTextures(windowTextureKeys);
            hybridWindowDaggerfallMesh.Climate = daggerfallMesh.Climate;
            hybridWindowDaggerfallMesh.Season = daggerfallMesh.Season;
            hybridWindowDaggerfallMesh.WindowStyle = WindowStyle.Night;
            hybridWindowDaggerfallMesh.SetClimate(
                daggerfallMesh.Climate, daggerfallMesh.Season, WindowStyle.Night);
            ValidateWindowMaterialSemantics(
                hybridWindowRenderer.sharedMaterials, GetCurrentStockMaterials(renderer, atlasTarget), windowSlots, "night");
            hybridWindowRenderer.enabled = false;

            Color32[] stockNight = CaptureCamera(camera, Path.Combine(OutputPath, "stock_night.png"));
            RequireProofFingerprint(city, gm, camera, pose, expectedWorldTime, "stock-night");

            renderer.enabled = false;
            hybridStaticRenderer.enabled = true;
            hybridWindowRenderer.enabled = true;
            hybridWindowDaggerfallMesh.SetClimate(
                daggerfallMesh.Climate, daggerfallMesh.Season, WindowStyle.Night);
            ValidateWindowMaterialSemantics(
                hybridWindowRenderer.sharedMaterials, GetCurrentStockMaterials(renderer, atlasTarget), windowSlots, "night");
            Color32[] hybridNight = CaptureCamera(camera, Path.Combine(OutputPath, "hybrid_night.png"));
            RequireExclusivePresentation(renderer, hybridStaticRenderer, hybridWindowRenderer,
                expectedSource: false, expectedStatic: true, expectedWindows: true);
            RequireProofFingerprint(city, gm, camera, pose, expectedWorldTime, "hybrid-night");

            hybridStaticRenderer.enabled = false;
            hybridWindowRenderer.enabled = false;
            hybridSourceClimateChanged = true;
            hybridSourceClimateTested = true;
            daggerfallMesh.SetClimate(daggerfallMesh.Climate, daggerfallMesh.Season, WindowStyle.Day);
            renderer.enabled = hybridSourceRendererWasEnabled;
            if (atlasTarget != null && atlasTarget.IsExteriorSource && !atlasTarget.IsAtlasPresentationActive)
                throw new InvalidOperationException("Stock Day material update did not restore the qualified Atlas presentation.");
            Color32[] stockDay = CaptureCamera(camera, Path.Combine(OutputPath, "stock_day_material_api.png"));
            RequireExclusivePresentation(renderer, hybridStaticRenderer, hybridWindowRenderer,
                expectedSource: true, expectedStatic: false, expectedWindows: false);
            RequireProofFingerprint(city, gm, camera, pose, expectedWorldTime, "stock-day-material-api");

            renderer.enabled = false;
            hybridStaticRenderer.enabled = true;
            hybridWindowDaggerfallMesh.SetClimate(
                daggerfallMesh.Climate, daggerfallMesh.Season, WindowStyle.Day);
            ValidateWindowMaterialSemantics(
                hybridWindowRenderer.sharedMaterials, GetCurrentStockMaterials(renderer, atlasTarget), windowSlots, "day");
            hybridWindowRenderer.enabled = true;
            Color32[] hybridDay = CaptureCamera(camera, Path.Combine(OutputPath, "hybrid_day_material_api.png"));
            RequireExclusivePresentation(renderer, hybridStaticRenderer, hybridWindowRenderer,
                expectedSource: false, expectedStatic: true, expectedWindows: true);
            RequireProofFingerprint(city, gm, camera, pose, expectedWorldTime, "hybrid-day-material-api");

            hybridStaticRenderer.enabled = false;
            hybridWindowRenderer.enabled = false;
            daggerfallMesh.SetClimate(hybridOriginalClimate, hybridOriginalSeason, hybridOriginalWindowStyle);
            hybridSourceClimateChanged = false;
            hybridWindowDaggerfallMesh.SetClimate(
                hybridOriginalClimate, hybridOriginalSeason, hybridOriginalWindowStyle);
            ValidateWindowMaterialSemantics(
                hybridWindowRenderer.sharedMaterials, GetCurrentStockMaterials(renderer, atlasTarget), windowSlots, "restored night");
            renderer.enabled = hybridSourceRendererWasEnabled;
            Color32[] stockNightRestored = CaptureCamera(camera, Path.Combine(OutputPath, "stock_night_restored.png"));
            RequireExclusivePresentation(renderer, hybridStaticRenderer, hybridWindowRenderer,
                expectedSource: true, expectedStatic: false, expectedWindows: false);
            RequireProofFingerprint(city, gm, camera, pose, expectedWorldTime, "stock-night-restored");

            bool presentationRestored = atlasTarget != null && atlasTarget.IsExteriorSource
                ? atlasTarget.IsAtlasPresentationActive && filter.sharedMesh == atlasTarget.AtlasMesh &&
                    MaterialArrayReferenceEquals(renderer.sharedMaterials, atlasTarget.AtlasMaterials)
                : MaterialArrayReferenceEquals(renderer.sharedMaterials, hybridSourceRendererMaterials) &&
                    filter.sharedMesh == hybridSourceRendererMesh;
            if (!presentationRestored || ReadBool(target, "hasOwnership") || ReadBool(target, "visibilitySuppressed"))
                throw new InvalidOperationException("Renderer/atlas/tier ownership did not return to its captured state.");

            long stockTriangles = Triangles(guardedMesh);
            int activeStockSlots = hybridSourceRendererMaterials == null ? 0 : hybridSourceRendererMaterials.Length;
            int activeStockSubmeshes = hybridSourceRendererMesh == null ? 0 : hybridSourceRendererMesh.subMeshCount;
            int candidateSubmissions = 1 + windowSlots.Count;
            DiffSummary nightDiff = ComparePixels(stockNight, hybridNight);
            DiffSummary dayDiff = ComparePixels(stockDay, hybridDay);
            DiffSummary restorationDiff = ComparePixels(stockNight, stockNightRestored);
            string resultPath = Path.Combine(OutputPath, "hybrid-proof.tsv");
            using (StreamWriter writer = new StreamWriter(resultPath, false, new UTF8Encoding(false)))
            {
                Row(writer, "field", "value");
                Row(writer, "capture", "Editor-only transient candidate; no census");
                Row(writer, "save", selectedSaveIdentity);
                Row(writer, "map", city.Summary.MapID);
                Row(writer, "grid", "4,5");
                Row(writer, "rmb", "ARMRAL00.RMB");
                Row(writer, "climateSeason", daggerfallMesh.Climate + "/" + daggerfallMesh.Season);
                Row(writer, "worldWindowStyle", city.WindowTextureStyle);
                Row(writer, "worldTimeSecondsUnchanged", expectedWorldTime);
                Row(writer, "pose", DescribePose(pose));
                Row(writer, "guardedMaterialSource", guardedMaterialSource);
                Row(writer, "sourceStockSlots", guardedMaterials.Length);
                Row(writer, "sourceStockSubmeshes", guardedMesh.subMeshCount);
                Row(writer, "sourceStockTriangles", stockTriangles);
                Row(writer, "activeRendererMaterialSlots", activeStockSlots);
                Row(writer, "activeRendererMeshSubmeshes", activeStockSubmeshes);
                Row(writer, "staticSlots", string.Join(",", staticSlots));
                Row(writer, "windowSlots", string.Join(",", windowSlots));
                Row(writer, "staticTriangles", expectedStaticIndices.Count / 3);
                Row(writer, "windowTriangles", expectedWindowIndices.Count / 3);
                Row(writer, "staticEffectiveTextureArchives", staticEffectiveTextureArchiveCount);
                Row(writer, "wholeSourceFarProxyArchiveLimit", 8);
                Row(writer, "staticColorSampling", "existing per-slot FAR color sampler called once per static source slot; one archive per call; production cap and eligibility unchanged");
                Row(writer, "candidateTotalTriangles", Triangles(hybridFarProxyMesh) + Triangles(hybridWindowMesh));
                Row(writer, "candidatePotentialSubmissions", candidateSubmissions);
                Row(writer, "candidateSubmeshCounts", hybridFarProxyMesh.subMeshCount + "+" + hybridWindowMesh.subMeshCount);
                Row(writer, "nightStockVsHybridChangedPixels", nightDiff.changedPixels);
                Row(writer, "nightStockVsHybridMeanAbsChannelDelta", F(nightDiff.meanAbsChannelDelta));
                Row(writer, "dayStockVsHybridChangedPixels", dayDiff.changedPixels);
                Row(writer, "dayStockVsHybridMeanAbsChannelDelta", F(dayDiff.meanAbsChannelDelta));
                Row(writer, "nightStockVsRestoredStockChangedPixels", restorationDiff.changedPixels);
                Row(writer, "nightStockVsRestoredStockMeanAbsChannelDelta", F(restorationDiff.meanAbsChannelDelta));
                Row(writer, "sourceRendererRestored", renderer.enabled == hybridSourceRendererWasEnabled);
                Row(writer, "sourceMeshRestored", presentationRestored);
                Row(writer, "sourceMaterialsRestored", presentationRestored);
                Row(writer, "atlasPresentationStillOwned", atlasTarget == null || !atlasTarget.IsExteriorSource || atlasTarget.IsAtlasPresentationActive);
                Row(writer, "tierOwnerStillUnowned", !ReadBool(target, "hasOwnership"));
                Row(writer, "visibilityStillUnsuppressed", !ReadBool(target, "visibilitySuppressed"));
                Row(writer, "HLODOptIn", PortableRuntimeV2SpatialHlodController.IsEditorSessionOptedIn);
                Row(writer, "rendererSelection", "source off; static FarProxy on; original-material window renderer on");
                Row(writer, "dayNightPath", "transient DaggerfallMesh.SetClimate using normal MaterialReader for Day/Night; city WindowTextureStyle and WorldTime unchanged");
                Row(writer, "gameplaySaveWritten", false);
                Row(writer, "worldTimeWritten", false);
                Row(writer, "playerCameraTransformWritten", false);
                Row(writer, "sourceClimateTemporarilyChangedThroughNormalApi", hybridSourceClimateTested);
                Row(writer, "sourceAssetsPersistentlyChanged", false);
            }

            if (restorationDiff.changedPixels != 0)
                throw new InvalidOperationException("Restored stock-night image differs from the first stock-night capture.");

            Write("ARMRAL00_HYBRID_PROOF_PASS; stockSlots=" + guardedMaterials.Length +
                "; currentRendererSlots=" + activeStockSlots + "; staticSlots=" + staticSlots.Count +
                "; preservedWindowSlots=" + windowSlots.Count + "; sourceTriangles=" + stockTriangles +
                "; staticArchives=" + staticEffectiveTextureArchiveCount +
                "; candidateTriangles=" + (Triangles(hybridFarProxyMesh) + Triangles(hybridWindowMesh)) +
                "; potentialSubmissions=" + candidateSubmissions + "; nightDiff=" + nightDiff.changedPixels +
                "; dayDiff=" + dayDiff.changedPixels + "; restorationDiff=" + restorationDiff.changedPixels +
                "; artifacts=" + OutputPath);
            SessionState.SetString(ResultKey, "PASS; Editor-only ARMRAL00 static-FAR plus original dynamic-window proof");
            SessionState.SetString(StageKey, "complete");
            CleanupAndExit();
        }
        catch (Exception ex)
        {
            Fail("ARMRAL00 hybrid material proof failed: " + ex);
        }
        finally
        {
            RestoreHybridProofState();
        }
    }

    private static List<Color32> BuildArmrHybridStaticColors(
        DaggerfallUnity dfu,
        DaggerfallMesh sourceDaggerfallMesh,
        Material[] sourceMaterials,
        List<int> staticSlots,
        out int effectiveTextureArchiveCount)
    {
        effectiveTextureArchiveCount = 0;
        if (dfu == null || sourceDaggerfallMesh == null || sourceMaterials == null || staticSlots == null)
            throw new InvalidOperationException("Static color sampling inputs are incomplete.");

        int[] textureKeys = sourceDaggerfallMesh.GetDefaultTextures();
        if (textureKeys == null || textureKeys.Length != sourceMaterials.Length)
            throw new InvalidOperationException("Static color sampling texture keys do not match the guarded source slots.");

        Type generatorType = typeof(PortableRuntimeV2CityRmbGroupingCensus).Assembly
            .GetType("DaggerfallWorkshop.RmbLodExperiments.OfflineRmbLodPrototypeGenerator", true);
        MethodInfo colorBuilder = generatorType.GetMethod("TryCreateFarProxyColors", BindingFlags.NonPublic | BindingFlags.Static);
        if (colorBuilder == null)
            throw new InvalidOperationException("Existing FAR per-material color sampler was not found.");

        List<Color32> colors = new List<Color32>(sourceMaterials.Length);
        Color32 neutral = new Color32(255, 255, 255, 255);
        for (int i = 0; i < sourceMaterials.Length; i++)
            colors.Add(neutral);

        HashSet<int> distinctStaticArchives = new HashSet<int>();
        GameObject samplerRoot = null;
        try
        {
            samplerRoot = new GameObject("ARMRAL00 Static FAR Color Sampler Editor Proof");
            samplerRoot.hideFlags = HideFlags.HideAndDontSave;
            DaggerfallMesh sampler = samplerRoot.AddComponent<DaggerfallMesh>();
            MeshRenderer samplerRenderer = samplerRoot.GetComponent<MeshRenderer>();
            if (samplerRenderer != null)
                samplerRenderer.enabled = false;

            sampler.Climate = sourceDaggerfallMesh.Climate;
            sampler.Season = sourceDaggerfallMesh.Season;
            sampler.WindowStyle = sourceDaggerfallMesh.WindowStyle;

            for (int i = 0; i < staticSlots.Count; i++)
            {
                int slot = staticSlots[i];
                if (slot < 0 || slot >= sourceMaterials.Length)
                    throw new InvalidOperationException("Static color sampling received an invalid material slot " + slot + ".");

                // The existing sampler enforces its eight-archive cap per call. A baked offline
                // hybrid samples only the 34 eligible slots, releasing each archive before the
                // next call. Runtime construction and the production cap remain untouched.
                sampler.SetDefaultTextures(null);
                sampler.SetDefaultTextures(new int[] { textureKeys[slot] });
                object[] colorArgs = new object[]
                {
                    dfu, sampler, new Material[] { sourceMaterials[slot] }, null, 0, null
                };
                if (!(bool)colorBuilder.Invoke(null, colorArgs))
                    throw new InvalidOperationException("Existing FAR color sampler rejected static source slot " +
                        slot + ": " + colorArgs[5]);

                List<Color32> slotColors = colorArgs[3] as List<Color32>;
                if (slotColors == null || slotColors.Count != 1 || slotColors[0].a != 255)
                    throw new InvalidOperationException("Existing FAR color sampler returned invalid opaque color data for static source slot " + slot + ".");
                colors[slot] = slotColors[0];

                int archive, record, frame;
                MaterialReader.ReverseTextureKey(textureKeys[slot], out archive, out record, out frame);
                archive = ClimateSwaps.ApplyClimate(archive, record, sampler.Climate, sampler.Season);
                distinctStaticArchives.Add(archive);
            }
        }
        finally
        {
            if (samplerRoot != null)
                UnityEngine.Object.DestroyImmediate(samplerRoot);
        }

        effectiveTextureArchiveCount = distinctStaticArchives.Count;
        return colors;
    }

    private struct DiffSummary
    {
        public int changedPixels;
        public float meanAbsChannelDelta;
    }

    private static void RequireProofFingerprint(
        DaggerfallLocation city, GameManager gm, Camera camera, PoseSnapshot expectedPose,
        string expectedTime, string stage)
    {
        if (!TryValidateFrozenCensusState(out DaggerfallLocation currentCity, out GameManager currentGm,
            out Camera currentCamera, out string stateError) || currentCity != city || currentGm != gm || currentCamera != camera)
            throw new InvalidOperationException(stage + " invalidated frozen gameplay state: " + stateError);
        if (!TryCapturePose(gm, camera, out PoseSnapshot currentPose, out string poseError) ||
            !PoseIsStable(expectedPose, currentPose))
            throw new InvalidOperationException(stage + " changed player/camera pose: " + poseError);
        string currentTime = DaggerfallUnity.Instance.WorldTime.Now.ToSeconds().ToString(CultureInfo.InvariantCulture);
        if (!string.Equals(currentTime, expectedTime, StringComparison.Ordinal))
            throw new InvalidOperationException(stage + " changed WorldTime from " + expectedTime + " to " + currentTime);
    }

    private static void RequireExclusivePresentation(
        MeshRenderer stock, MeshRenderer staticRenderer, MeshRenderer windowRenderer,
        bool expectedSource, bool expectedStatic, bool expectedWindows)
    {
        if (stock.enabled != expectedSource || staticRenderer.enabled != expectedStatic ||
            windowRenderer.enabled != expectedWindows)
            throw new InvalidOperationException("A/B proof renderer selection was not exclusive or did not match the expected state.");
    }

    private static void CopyRendererSettings(MeshRenderer source, MeshRenderer targetRenderer)
    {
        targetRenderer.shadowCastingMode = source.shadowCastingMode;
        targetRenderer.receiveShadows = source.receiveShadows;
        targetRenderer.lightProbeUsage = source.lightProbeUsage;
        targetRenderer.reflectionProbeUsage = source.reflectionProbeUsage;
        targetRenderer.allowOcclusionWhenDynamic = source.allowOcclusionWhenDynamic;
        targetRenderer.renderingLayerMask = source.renderingLayerMask;
        targetRenderer.sortingLayerID = source.sortingLayerID;
        targetRenderer.sortingOrder = source.sortingOrder;
        targetRenderer.lightmapIndex = source.lightmapIndex;
        targetRenderer.lightmapScaleOffset = source.lightmapScaleOffset;
        targetRenderer.probeAnchor = source.probeAnchor;
    }

    private static Color32[] CaptureCamera(Camera camera, string path)
    {
        const int width = 640;
        const int height = 480;
        RenderTexture target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
        target.name = "ARMRAL00HybridProofCapture";
        Texture2D pixels = new Texture2D(width, height, TextureFormat.RGB24, false);
        RenderTexture previousTarget = camera.targetTexture;
        RenderTexture previousActive = RenderTexture.active;
        float previousAspect = camera.aspect;
        try
        {
            if (!target.Create())
                throw new InvalidOperationException("Hybrid proof camera RenderTexture could not be created.");
            camera.targetTexture = target;
            camera.aspect = (float)width / height;
            camera.Render();
            RenderTexture.active = target;
            pixels.ReadPixels(new Rect(0, 0, width, height), 0, 0, false);
            pixels.Apply(false, false);
            File.WriteAllBytes(path, pixels.EncodeToPNG());
            Write("CAPTURE; path=" + path + "; source=named main camera.Render to 640x480 RT; no ScreenCapture/composited API");
            return pixels.GetPixels32();
        }
        finally
        {
            camera.targetTexture = previousTarget;
            camera.aspect = previousAspect;
            RenderTexture.active = previousActive;
            target.Release();
            UnityEngine.Object.DestroyImmediate(pixels);
            UnityEngine.Object.DestroyImmediate(target);
        }
    }

    private static DiffSummary ComparePixels(Color32[] first, Color32[] second)
    {
        if (first == null || second == null || first.Length != second.Length)
            throw new InvalidOperationException("A/B screenshots do not have matching pixel dimensions.");
        long totalDelta = 0;
        int changed = 0;
        for (int i = 0; i < first.Length; i++)
        {
            int dr = Mathf.Abs(first[i].r - second[i].r);
            int dg = Mathf.Abs(first[i].g - second[i].g);
            int db = Mathf.Abs(first[i].b - second[i].b);
            totalDelta += dr + dg + db;
            if (Mathf.Max(dr, Mathf.Max(dg, db)) > 4)
                changed++;
        }
        return new DiffSummary
        {
            changedPixels = changed,
            meanAbsChannelDelta = first.Length == 0 ? 0f : (float)totalDelta / (first.Length * 3f)
        };
    }

    private static bool IndexSequenceEquals(int[] actual, List<int> expected)
    {
        if (actual == null || expected == null || actual.Length != expected.Count)
            return false;
        for (int i = 0; i < actual.Length; i++)
            if (actual[i] != expected[i]) return false;
        return true;
    }

    private static bool IndexSequenceEquals(int[] actual, int[] expected)
    {
        if (actual == null || expected == null || actual.Length != expected.Length)
            return false;
        for (int i = 0; i < actual.Length; i++)
            if (actual[i] != expected[i]) return false;
        return true;
    }

    private static bool MaterialArrayReferenceEquals(Material[] first, Material[] second)
    {
        if (first == null || second == null || first.Length != second.Length)
            return first == second;
        for (int i = 0; i < first.Length; i++)
            if (first[i] != second[i]) return false;
        return true;
    }

    private static Material[] GetCurrentStockMaterials(
        MeshRenderer stockRenderer, PortableRuntimeV2CombinedModelsAtlasTarget atlasTarget)
    {
        return atlasTarget != null && atlasTarget.IsExteriorSource
            ? atlasTarget.StockMaterials
            : stockRenderer.sharedMaterials;
    }

    private static void ValidateWindowMaterialSemantics(
        Material[] candidateMaterials, Material[] stockMaterials, List<int> windowSlots, string label)
    {
        if (candidateMaterials == null || stockMaterials == null || windowSlots == null ||
            candidateMaterials.Length != windowSlots.Count)
            throw new InvalidOperationException(label + " window material slot count differs from the preserved source window set.");

        for (int i = 0; i < windowSlots.Count; i++)
        {
            int sourceSlot = windowSlots[i];
            if (sourceSlot < 0 || sourceSlot >= stockMaterials.Length)
                throw new InvalidOperationException(label + " source window slot is outside the stock material array.");
            Material expected = stockMaterials[sourceSlot];
            Material actual = candidateMaterials[i];
            if (expected == null || actual == null || expected.shader == null || actual.shader == null)
                throw new InvalidOperationException(label + " window material is null.");

            string[] expectedKeywords = expected.shaderKeywords;
            string[] actualKeywords = actual.shaderKeywords;
            Array.Sort(expectedKeywords, StringComparer.Ordinal);
            Array.Sort(actualKeywords, StringComparer.Ordinal);
            Color expectedEmission = expected.HasProperty("_EmissionColor") ? expected.GetColor("_EmissionColor") : Color.black;
            Color actualEmission = actual.HasProperty("_EmissionColor") ? actual.GetColor("_EmissionColor") : Color.black;
            Texture expectedAlbedo = expected.HasProperty("_MainTex") ? expected.GetTexture("_MainTex") : null;
            Texture actualAlbedo = actual.HasProperty("_MainTex") ? actual.GetTexture("_MainTex") : null;
            Texture expectedEmissionMap = expected.HasProperty("_EmissionMap") ? expected.GetTexture("_EmissionMap") : null;
            Texture actualEmissionMap = actual.HasProperty("_EmissionMap") ? actual.GetTexture("_EmissionMap") : null;
            Vector2 expectedScale = expected.HasProperty("_MainTex") ? expected.GetTextureScale("_MainTex") : Vector2.one;
            Vector2 actualScale = actual.HasProperty("_MainTex") ? actual.GetTextureScale("_MainTex") : Vector2.one;
            Vector2 expectedOffset = expected.HasProperty("_MainTex") ? expected.GetTextureOffset("_MainTex") : Vector2.zero;
            Vector2 actualOffset = actual.HasProperty("_MainTex") ? actual.GetTextureOffset("_MainTex") : Vector2.zero;
            if (!string.Equals(expected.name, actual.name, StringComparison.Ordinal) ||
                !string.Equals(expected.shader.name, actual.shader.name, StringComparison.Ordinal) ||
                !string.Equals(string.Join(",", expectedKeywords), string.Join(",", actualKeywords), StringComparison.Ordinal) ||
                expected.renderQueue != actual.renderQueue || expected.passCount != actual.passCount ||
                expectedAlbedo != actualAlbedo || expectedEmissionMap != actualEmissionMap ||
                (expectedEmission - actualEmission).maxColorComponent > 0.0001f ||
                (expectedScale - actualScale).sqrMagnitude > 0.0000001f ||
                (expectedOffset - actualOffset).sqrMagnitude > 0.0000001f ||
                !HasKeyword(actualKeywords, "_EMISSION") || actualEmission.maxColorComponent <= 0.0001f)
            {
                throw new InvalidOperationException(label + " window material semantics changed at preserved source slot " + sourceSlot +
                    ": expected=" + expected.name + "/" + expected.shader.name + "/" + string.Join(",", expectedKeywords) +
                    "/emission=" + ColorText(expectedEmission) + "; actual=" + actual.name + "/" + actual.shader.name +
                    "/" + string.Join(",", actualKeywords) + "/emission=" + ColorText(actualEmission));
            }
        }
    }

    private static void RestoreHybridProofState()
    {
        if (!hybridSourceStateCaptured && hybridRoot == null && hybridWindowRoot == null &&
            hybridStaticInputMesh == null && hybridWindowMesh == null && hybridFarProxyMesh == null && hybridFarMaterial == null)
            return;

        if (hybridStaticRenderer != null) hybridStaticRenderer.enabled = false;
        if (hybridWindowRenderer != null) hybridWindowRenderer.enabled = false;
        try
        {
            DaggerfallMesh sourceDaggerfallMesh = hybridSourceRenderer == null
                ? null : hybridSourceRenderer.GetComponent<DaggerfallMesh>();
            if (hybridSourceClimateChanged && sourceDaggerfallMesh != null)
            {
                sourceDaggerfallMesh.SetClimate(
                    hybridOriginalClimate, hybridOriginalSeason, hybridOriginalWindowStyle);
                hybridSourceClimateChanged = false;
            }
            if (hybridWindowDaggerfallMesh != null && sourceDaggerfallMesh != null)
                hybridWindowDaggerfallMesh.SetClimate(
                    hybridOriginalClimate, hybridOriginalSeason, hybridOriginalWindowStyle);
        }
        catch (Exception ex)
        {
            Debug.LogError("[City RMB census] Hybrid proof climate restoration failed: " + ex.Message);
        }

        bool currentPresentationStillOwned = false;
        if (hybridSourceStateCaptured && hybridSourceRenderer != null && hybridSourceFilter != null)
        {
            if (hybridSourceAtlasTarget != null && hybridSourceAtlasTarget.IsExteriorSource && hybridAtlasWasApplied)
            {
                currentPresentationStillOwned = hybridSourceAtlasTarget.IsAtlasPresentationActive &&
                    hybridSourceFilter.sharedMesh == hybridSourceAtlasTarget.AtlasMesh &&
                    MaterialArrayReferenceEquals(hybridSourceRenderer.sharedMaterials, hybridSourceAtlasTarget.AtlasMaterials);
            }
            else
            {
                currentPresentationStillOwned = hybridSourceFilter.sharedMesh == hybridSourceRendererMesh &&
                    MaterialArrayReferenceEquals(hybridSourceRenderer.sharedMaterials, hybridSourceRendererMaterials);
            }
        }

        if (currentPresentationStillOwned)
        {
            hybridSourceRenderer.enabled = hybridSourceRendererWasEnabled;
        }
        else if (hybridSourceStateCaptured && hybridSourceRenderer != null)
        {
            Debug.LogError("[City RMB census] Hybrid proof left external renderer identity changed; source renderer state was not overwritten.");
        }

        if (hybridRoot != null) UnityEngine.Object.DestroyImmediate(hybridRoot);
        if (hybridWindowRoot != null) UnityEngine.Object.DestroyImmediate(hybridWindowRoot);
        if (hybridStaticInputMesh != null) UnityEngine.Object.DestroyImmediate(hybridStaticInputMesh);
        if (hybridWindowMesh != null) UnityEngine.Object.DestroyImmediate(hybridWindowMesh);
        if (hybridFarProxyMesh != null) UnityEngine.Object.DestroyImmediate(hybridFarProxyMesh);
        if (hybridFarMaterial != null) UnityEngine.Object.DestroyImmediate(hybridFarMaterial);

        hybridSourceStateCaptured = false;
        hybridSourceRendererWasEnabled = false;
        hybridSourceRenderer = null;
        hybridSourceFilter = null;
        hybridSourceRendererMesh = null;
        hybridSourceRendererMaterials = null;
        hybridOriginalClimate = default(ClimateBases);
        hybridOriginalSeason = default(ClimateSeason);
        hybridOriginalWindowStyle = default(WindowStyle);
        hybridSourceClimateChanged = false;
        hybridSourceClimateTested = false;
        hybridSourceAtlasTarget = null;
        hybridAtlasWasApplied = false;
        hybridRoot = null;
        hybridWindowRoot = null;
        hybridStaticInputMesh = null;
        hybridWindowMesh = null;
        hybridFarProxyMesh = null;
        hybridFarMaterial = null;
        hybridStaticRenderer = null;
        hybridWindowRenderer = null;
        hybridWindowDaggerfallMesh = null;
    }

    private static bool HasKeyword(string[] keywords, string expected)
    {
        if (keywords == null) return false;
        for (int i = 0; i < keywords.Length; i++)
            if (string.Equals(keywords[i], expected, StringComparison.Ordinal))
                return true;
        return false;
    }

    private static string FailureReasons(PortableRuntimeV2StockCombinedModelsFarFailureReport report)
    {
        StringBuilder result = new StringBuilder();
        Array values = Enum.GetValues(typeof(PortableRuntimeV2StockCombinedModelsFarFailureReason));
        foreach (PortableRuntimeV2StockCombinedModelsFarFailureReason reason in values)
        {
            if (reason == PortableRuntimeV2StockCombinedModelsFarFailureReason.None || !report.HasReason(reason))
                continue;
            if (result.Length > 0) result.Append(',');
            result.Append(reason);
        }
        return result.ToString();
    }

    private static string ColorText(Color value)
    {
        return F(value.r) + "," + F(value.g) + "," + F(value.b) + "," + F(value.a);
    }

    private static string Vector2Text(Vector2 value)
    {
        return F(value.x) + "," + F(value.y);
    }

    private static string GetPath(Transform value)
    {
        StringBuilder result = new StringBuilder();
        Transform current = value;
        while (current != null)
        {
            if (result.Length > 0) result.Insert(0, '/');
            result.Insert(0, current.name);
            current = current.parent;
        }
        return result.ToString();
    }

    private static void CaptureCensus(DaggerfallLocation city, List<BlockRecord> blocks, int width, int height)
    {
        try
        {
            if (!TryValidateFrozenCensusState(out DaggerfallLocation validatedCity, out GameManager gm,
                out Camera camera, out string stateError))
                throw new InvalidOperationException("READY fingerprint changed before capture: " + stateError);
            if (validatedCity != city)
                throw new InvalidOperationException("Daggerfall City location identity changed before capture.");
            if (!TryCapturePose(gm, camera, out PoseSnapshot currentPose, out string poseError) ||
                !PoseIsStable(censusPose, currentPose))
                throw new InvalidOperationException("Player/camera pose changed before capture: " +
                    (string.IsNullOrEmpty(poseError) ? DescribePose(currentPose) : poseError));
            if (!TryValidateGrid(blocks, width, height, out string gridError))
                throw new InvalidOperationException("Exact city grid validation failed: " + gridError);

            List<ViewScenario> scenarios = BuildScenarios(city, blocks, camera, width, height);
            WriteCensusFiles(city, blocks, scenarios, camera, width, height);

            int targetCount = 0;
            int ownedCount = 0;
            int builtProxyCount = 0;
            int farCount = 0;
            int suppressedCount = 0;
            int fallbackCount = 0;
            long stockTriangles = 0;
            long proxyTriangles = 0;
            long stockVertices = 0;
            long proxyVertices = 0;
            int stockSlots = 0;
            foreach (BlockRecord block in blocks)
            {
                if (block.target != null)
                {
                    targetCount++;
                    if (block.hasOwner) ownedCount++;
                    if (block.hasProxyBounds) builtProxyCount++;
                    if (string.Equals(block.tier, "Far", StringComparison.OrdinalIgnoreCase)) farCount++;
                    if (block.suppressed) suppressedCount++;
                    if (!block.hasProxyBounds && block.hasOwner && string.Equals(block.tier, "Far", StringComparison.OrdinalIgnoreCase)) fallbackCount++;
                }
                stockTriangles += Triangles(block.stockMesh);
                proxyTriangles += Triangles(block.proxyMesh);
                stockVertices += block.stockMesh == null ? 0 : block.stockMesh.vertexCount;
                proxyVertices += block.proxyMesh == null ? 0 : block.proxyMesh.vertexCount;
                stockSlots += block.stockMesh == null ? 0 : block.stockMesh.subMeshCount;
            }

            Write("CENSUS_PASS; map=" + city.Summary.MapID + "; grid=" + width + "x" + height + "; blocks=" + blocks.Count +
                "; combinedTargets=" + targetCount + "; ownerActive=" + ownedCount + "; proxyBuilt=" + builtProxyCount +
                "; currentFar=" + farCount + "; suppressed=" + suppressedCount + "; farFallbackOrUnbuilt=" + fallbackCount +
                "; stockSlots=" + stockSlots + "; stockTriangles=" + stockTriangles + "; stockVertices=" + stockVertices +
                "; proxyTriangles=" + proxyTriangles + "; proxyVertices=" + proxyVertices + "; frustumScenarios=" + scenarios.Count +
                "; occlusion=not modeled; HLOD=not toggled; saveWritten=false; transformsWritten=false");
            Write("ARTIFACTS; " + OutputPath);
            SessionState.SetString(ResultKey, "PASS; read-only Daggerfall City census and deterministic frustum matrix captured");
            SessionState.SetString(StageKey, "complete");
            CleanupAndExit();
        }
        catch (Exception ex)
        {
            Fail("census capture failed: " + ex);
        }
    }

    private static List<BlockRecord> CollectBlocks(DaggerfallLocation city, bool strict)
    {
        List<BlockRecord> result = new List<BlockRecord>();
        Transform[] all = city.GetComponentsInChildren<Transform>(true);
        float side = RMBLayout.RMBSide;
        for (int i = 0; i < all.Length; i++)
        {
            Transform root = all[i];
            if (root == null || !root.name.StartsWith("DaggerfallBlock [", StringComparison.Ordinal) ||
                !root.name.EndsWith(".RMB]", StringComparison.Ordinal) || root.GetComponent<DaggerfallRMBBlock>() == null)
                continue;

            Vector3 local = city.transform.InverseTransformPoint(root.position);
            int x = Mathf.RoundToInt(local.x / side);
            int y = Mathf.RoundToInt(local.z / side);
            if (strict && (Mathf.Abs(local.x - x * side) > 0.05f || Mathf.Abs(local.z - y * side) > 0.05f))
                throw new InvalidOperationException("RMB root is not aligned to the exact layout grid: " + root.name + " at " + local);

            BlockRecord block = new BlockRecord();
            block.root = root;
            block.rootName = root.name;
            block.identity = root.name.Substring("DaggerfallBlock [".Length,
                root.name.Length - "DaggerfallBlock [".Length - 1);
            block.gridX = x;
            block.gridY = y;
            if (strict)
            {
                DaggerfallUnity dfu = DaggerfallUnity.Instance;
                if (dfu == null || dfu.ContentReader == null || dfu.ContentReader.MapFileReader == null ||
                    dfu.ContentReader.BlockFileReader == null)
                    throw new InvalidOperationException("Map/content readers are unavailable for exact RMB identity validation.");
                string mapIdentity = dfu.ContentReader.BlockFileReader.CheckName(
                    dfu.ContentReader.MapFileReader.GetRmbBlockName(city.Summary.LegacyLocation, x, y));
                if (!string.Equals(block.identity, mapIdentity, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("RMB identity differs from map layout at " + x + "," + y +
                        ": root=" + block.identity + "; map=" + mapIdentity);
            }
            Transform models = root.Find("Models");
            Transform combined = models == null ? null : models.Find("CombinedModels");
            if (combined != null)
            {
                block.stockRenderer = combined.GetComponent<MeshRenderer>();
                block.stockFilter = combined.GetComponent<MeshFilter>();
                block.stockMesh = block.stockFilter == null ? null : block.stockFilter.sharedMesh;
                block.target = combined.GetComponent<PortableRuntimeV2StockCombinedModelsTierTarget>();
                if (block.target != null)
                    CaptureTierTarget(block);
                if (block.stockRenderer != null)
                {
                    block.stockBounds = block.stockRenderer.bounds;
                    block.hasStockBounds = IsFinite(block.stockBounds);
                    block.stockMaterials = MaterialSummary(block.stockRenderer);
                }
            }

            CaptureExcludedContent(block);
            result.Add(block);
        }

        result.Sort(delegate(BlockRecord a, BlockRecord b)
        {
            int row = a.gridY.CompareTo(b.gridY);
            return row != 0 ? row : a.gridX.CompareTo(b.gridX);
        });
        return result;
    }

    private static void CaptureTierTarget(BlockRecord block)
    {
        PortableRuntimeV2StockCombinedModelsTierTarget target = block.target;
        block.hasOwner = ReadBool(target, "hasOwnership");
        block.suppressed = ReadBool(target, "visibilitySuppressed");
        block.pendingFar = ReadBool(target, "pendingFarBuild");
        block.farUnavailable = ReadBool(target, "farBuildUnavailable");
        object tier = ReadField(target, "requestedTier");
        block.tier = tier == null ? "unknown" : tier.ToString();
        block.farFailure = target.LastFarFailure.Primary.ToString();
        block.stockRenderer = ReadField(target, "sourceRenderer") as MeshRenderer ?? block.stockRenderer;
        block.stockFilter = ReadField(target, "sourceFilter") as MeshFilter ?? block.stockFilter;
        if (block.stockFilter != null)
            block.stockMesh = block.stockFilter.sharedMesh;
        block.proxyRenderer = ReadField(target, "farProxyRenderer") as MeshRenderer;
        block.proxyMesh = ReadField(target, "farProxyMesh") as Mesh;
        if (block.proxyRenderer != null)
        {
            block.proxyBounds = block.proxyRenderer.bounds;
            block.hasProxyBounds = block.proxyMesh != null && IsFinite(block.proxyBounds);
            block.proxyMaterials = MaterialSummary(block.proxyRenderer);
        }
    }

    private static void CaptureExcludedContent(BlockRecord block)
    {
        MeshRenderer[] renderers = block.root.GetComponentsInChildren<MeshRenderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            MeshRenderer renderer = renderers[i];
            if (renderer == null || renderer == block.stockRenderer || renderer == block.proxyRenderer)
                continue;
            block.excludedMeshRendererCount++;
            if (renderer.enabled && renderer.gameObject.activeInHierarchy && !renderer.forceRenderingOff)
                block.excludedEnabledMeshRendererCount++;
            MeshFilter filter = renderer.GetComponent<MeshFilter>();
            if (filter != null)
                block.excludedTriangles += Triangles(filter.sharedMesh);
        }

        Collider[] colliders = block.root.GetComponentsInChildren<Collider>(true);
        block.colliderCount = colliders.Length;
        Component[] components = block.root.GetComponentsInChildren<Component>(true);
        for (int i = 0; i < components.Length; i++)
        {
            Component component = components[i];
            if (component == null) continue;
            string type = component.GetType().Name;
            if (type == "DaggerfallStaticDoors") block.doorComponentCount++;
            else if (type == "DaggerfallStaticBuildings") block.buildingComponentCount++;
        }
    }

    private static List<ViewScenario> BuildScenarios(DaggerfallLocation city, List<BlockRecord> blocks, Camera camera, int width, int height)
    {
        List<ViewScenario> result = new List<ViewScenario>();
        AddScenario(result, "saved_pose", "actual_saved_camera_frustum", "city_inside", camera.transform.position,
            camera.transform.rotation, camera.fieldOfView, camera.aspect, camera.nearClipPlane, camera.farClipPlane,
            camera.worldToCameraMatrix, camera.projectionMatrix, true);

        int[] yawOffsets = { 90, 180, 270 };
        for (int i = 0; i < yawOffsets.Length; i++)
        {
            Quaternion rotation = Quaternion.AngleAxis(yawOffsets[i], Vector3.up) * camera.transform.rotation;
            AddSyntheticScenario(result, "street_yaw_" + yawOffsets[i], "same_inside_city_position_rotated_frustum",
                "saved_player_position", camera.transform.position, rotation, camera.fieldOfView, camera.aspect,
                camera.nearClipPlane, camera.farClipPlane);
        }

        BlockRecord anchor = FindByIdentity(blocks, "CUSTAA05.RMB", 5, 6);
        BlockRecord wall = FindByIdentity(blocks, "WALLAA04.RMB", 5, 7);
        if (anchor != null)
            AddCardinalTargetViews(result, "near_anchor", anchor, camera, 25f);
        BlockRecord boundaryWall = ChooseBoundaryWall(blocks, width, height);
        if (boundaryWall != null)
            AddCardinalTargetViews(result, "near_city_wall", boundaryWall, camera, 25f);
        if (anchor != null && wall != null)
        {
            Bounds pair = anchor.hasProxyBounds ? anchor.proxyBounds : anchor.stockBounds;
            Bounds wallBounds = wall.hasProxyBounds ? wall.proxyBounds : wall.stockBounds;
            if (wall.hasProxyBounds || wall.hasStockBounds) pair.Encapsulate(wall.hasProxyBounds ? wallBounds : wall.stockBounds);
            AddCardinalBoundsViews(result, "pair_side_angle", pair, "CUSTAA05+WALLAA04", camera, 35f);
        }

        Vector3 locationCenter = city.transform.TransformPoint(new Vector3(width * RMBLayout.RMBSide * 0.5f, 0f,
            height * RMBLayout.RMBSide * 0.5f));
        Write("VIEW_CONTEXT; playerToCityCenter=" + Vector3.Distance(camera.transform.position, locationCenter).ToString("F2", CultureInfo.InvariantCulture) +
            "; outsideCitySample=omitted; all non-saved views are mathematical frustums; no occlusion modeled");
        return result;
    }

    private static void AddCardinalTargetViews(List<ViewScenario> views, string prefix, BlockRecord block, Camera camera, float margin)
    {
        if (block == null || (!block.hasProxyBounds && !block.hasStockBounds)) return;
        Bounds bounds = block.hasProxyBounds ? block.proxyBounds : block.stockBounds;
        AddCardinalBoundsViews(views, prefix, bounds, block.identity, camera, margin);
    }

    private static void AddCardinalBoundsViews(List<ViewScenario> views, string prefix, Bounds bounds, string focus, Camera camera, float margin)
    {
        Vector3[] directions = { Vector3.forward, Vector3.right, Vector3.back, Vector3.left };
        string[] labels = { "north", "east", "south", "west" };
        for (int i = 0; i < directions.Length; i++)
        {
            float halfExtent = Mathf.Abs(directions[i].x) * bounds.extents.x + Mathf.Abs(directions[i].z) * bounds.extents.z;
            float distance = halfExtent + margin;
            Vector3 position = bounds.center + directions[i] * distance;
            position.y = camera.transform.position.y;
            Quaternion rotation = Quaternion.LookRotation(bounds.center - position, Vector3.up);
            AddSyntheticScenario(views, prefix + "_" + labels[i], "near_target_or_group_frustum", focus,
                position, rotation, camera.fieldOfView, camera.aspect, camera.nearClipPlane, camera.farClipPlane);
        }
    }

    private static void AddSyntheticScenario(List<ViewScenario> views, string id, string kind, string focus,
        Vector3 position, Quaternion rotation, float fov, float aspect, float nearClip, float farClip)
    {
        Matrix4x4 world = Matrix4x4.TRS(position, rotation, Vector3.one);
        Matrix4x4 view = Matrix4x4.Scale(new Vector3(1f, 1f, -1f)) * world.inverse;
        Matrix4x4 projection = Matrix4x4.Perspective(fov, aspect, nearClip, farClip);
        AddScenario(views, id, kind, focus, position, rotation, fov, aspect, nearClip, farClip, view, projection, false);
    }

    private static void AddScenario(List<ViewScenario> views, string id, string kind, string focus,
        Vector3 position, Quaternion rotation, float fov, float aspect, float nearClip, float farClip,
        Matrix4x4 view, Matrix4x4 projection, bool actualCameraMatrices)
    {
        ViewScenario scenario = new ViewScenario();
        scenario.id = id;
        scenario.kind = kind;
        scenario.focus = focus;
        scenario.position = position;
        scenario.rotation = rotation;
        scenario.fieldOfView = fov;
        scenario.aspect = aspect;
        scenario.nearClip = nearClip;
        scenario.farClip = farClip;
        scenario.view = view;
        scenario.projection = projection;
        scenario.actualCameraMatrices = actualCameraMatrices;
        views.Add(scenario);
    }

    private static void WriteCensusFiles(DaggerfallLocation city, List<BlockRecord> blocks,
        List<ViewScenario> scenarios, Camera camera, int width, int height)
    {
        Directory.CreateDirectory(OutputPath);
        Plane[] actualPlanes = GeometryUtility.CalculateFrustumPlanes(camera);
        using (StreamWriter writer = new StreamWriter(Path.Combine(OutputPath, "rmb_census.tsv"), false, new UTF8Encoding(false)))
        {
            Row(writer, "mapId", "climate", "season", "window", "blockIdentity", "gridX", "gridY", "rootName",
                "combinedModelsPresent", "tierTargetPresent", "ownerActive", "requestedTier", "visibilitySuppressed",
                "pendingFarBuild", "farBuildUnavailable", "lastFarFailure", "farProxyEligibilityState", "activePresentation",
                "sourceMaterialSlots", "sourceSubmeshes", "sourceVertices", "sourceTriangles", "sourceRendererEnabled",
                "sourceActiveInHierarchy", "sourceForceRenderingOff", "sourceBoundsCenter", "sourceBoundsExtents",
                "sourceMaterialSummary", "proxyPresent", "proxyMaterialSlots", "proxySubmeshes", "proxyVertices",
                "proxyTriangles", "proxyRendererEnabled", "proxyActiveInHierarchy", "proxyForceRenderingOff",
                "proxyBoundsCenter", "proxyBoundsExtents", "proxyMaterialSummary", "otherMeshRendererCount",
                "otherMeshRendererEnabled", "otherMeshTriangles", "colliderCount", "staticDoorComponentCount",
                "staticBuildingComponentCount", "HLODIncludedGeometryScope", "activePresentationCategory",
                "selectedRendererRole", "sourceBoundsActualCameraFrustumCandidate", "proxyBoundsActualCameraFrustumCandidate",
                "selectedRendererActive", "selectedRendererBoundsActualCameraFrustumCandidate",
                "selectedRendererMaterialSubmeshPotential", "ownerSelectedPotentialSubmissionSlots", "actualFrustumClass");
            foreach (BlockRecord b in blocks)
            {
                bool sourceEnabled = b.stockRenderer != null && b.stockRenderer.enabled;
                bool proxyEnabled = b.proxyRenderer != null && b.proxyRenderer.enabled;
                string presentation = PresentationCategory(b);
                Renderer selectedRenderer = SelectedPresentationRenderer(b, presentation);
                Mesh selectedMesh = SelectedPresentationMesh(b, presentation);
                bool sourceFrustum = RendererBoundsInFrustum(b.stockRenderer, actualPlanes);
                bool proxyFrustum = RendererBoundsInFrustum(b.proxyRenderer, actualPlanes);
                bool selectedActive = RendererCanSubmit(selectedRenderer);
                bool selectedFrustum = RendererBoundsInFrustum(selectedRenderer, actualPlanes);
                int selectedPotential = selectedActive && selectedFrustum && !b.suppressed
                    ? MaterialSubmeshPotential(selectedRenderer, selectedMesh) : 0;
                string selectedRole = selectedRenderer == b.proxyRenderer && selectedRenderer != null ? "FarProxy" :
                    selectedRenderer == b.stockRenderer && selectedRenderer != null ? "stock" : "none";
                string actualFrustumClass = TargetFrustumClass(b, selectedRenderer, actualPlanes);
                string proxyStatus = b.target == null ? "no-tier-target; eligibility-unproven" :
                    b.hasProxyBounds ? "built" : b.pendingFar ? "pending" :
                    (b.farUnavailable || b.farFailure != "None") ? "rejected-or-unavailable" : "not-built-or-not-attempted";
                Row(writer, city.Summary.MapID, city.CurrentClimate, city.CurrentSeason, city.WindowTextureStyle,
                    b.identity, b.gridX, b.gridY, b.rootName, b.stockRenderer != null, b.target != null,
                    b.hasOwner, b.tier, b.suppressed, b.pendingFar, b.farUnavailable, b.farFailure,
                    proxyStatus, presentation,
                    b.stockRenderer == null ? 0 : b.stockRenderer.sharedMaterials.Length,
                    b.stockMesh == null ? 0 : b.stockMesh.subMeshCount,
                    b.stockMesh == null ? 0 : b.stockMesh.vertexCount, Triangles(b.stockMesh),
                    sourceEnabled, b.stockRenderer != null && b.stockRenderer.gameObject.activeInHierarchy,
                    b.stockRenderer != null && b.stockRenderer.forceRenderingOff,
                    b.hasStockBounds ? V3(b.stockBounds.center) : string.Empty,
                    b.hasStockBounds ? V3(b.stockBounds.extents) : string.Empty, b.stockMaterials,
                    b.proxyRenderer != null && b.proxyMesh != null,
                    b.proxyRenderer == null ? 0 : b.proxyRenderer.sharedMaterials.Length,
                    b.proxyMesh == null ? 0 : b.proxyMesh.subMeshCount,
                    b.proxyMesh == null ? 0 : b.proxyMesh.vertexCount, Triangles(b.proxyMesh),
                    proxyEnabled, b.proxyRenderer != null && b.proxyRenderer.gameObject.activeInHierarchy,
                    b.proxyRenderer != null && b.proxyRenderer.forceRenderingOff,
                    b.hasProxyBounds ? V3(b.proxyBounds.center) : string.Empty,
                    b.hasProxyBounds ? V3(b.proxyBounds.extents) : string.Empty, b.proxyMaterials,
                    b.excludedMeshRendererCount, b.excludedEnabledMeshRendererCount, b.excludedTriangles,
                    b.colliderCount, b.doorComponentCount, b.buildingComponentCount,
                    "Models/CombinedModels only; doors/buildings/colliders/other renderers listed separately",
                    presentation, selectedRole, sourceFrustum, proxyFrustum, selectedActive, selectedFrustum,
                    MaterialSubmeshPotential(selectedRenderer, selectedMesh), selectedPotential, actualFrustumClass);
            }
        }

        using (StreamWriter renderers = new StreamWriter(Path.Combine(OutputPath, "renderer_submission_potential.tsv"), false, new UTF8Encoding(false)))
        {
            Row(renderers, "blockIdentity", "gridX", "gridY", "rendererRole", "rendererType", "gameObjectPath",
                "tierTargetPresent", "ownerActive", "requestedTier", "visibilitySuppressed", "lastFarFailure",
                "rendererEnabled", "gameObjectActive", "forceRenderingOff", "rendererActiveForSubmission",
                "boundsCenter", "boundsExtents", "actualCameraFrustumCandidate", "actualCameraFrustumClass", "meshVertices", "meshTriangles",
                "meshSubmeshes", "materialSlots", "validMaterialSlots", "materialSubmeshSubmissionPotential",
                "activeFrustumSubmissionPotential", "activePresentationCategory", "materialSummary",
                "estimatorScope");
            foreach (BlockRecord b in blocks)
            {
                string category = PresentationCategory(b);
                WriteRendererSubmissionRow(renderers, b, "stock", b.stockRenderer, b.stockMesh, category, actualPlanes);
                if (b.proxyRenderer != b.stockRenderer)
                    WriteRendererSubmissionRow(renderers, b, "FarProxy", b.proxyRenderer, b.proxyMesh, category, actualPlanes);

                Renderer[] allRenderers = b.root.GetComponentsInChildren<Renderer>(true);
                for (int i = 0; i < allRenderers.Length; i++)
                {
                    Renderer renderer = allRenderers[i];
                    if (renderer == null || renderer == b.stockRenderer || renderer == b.proxyRenderer)
                        continue;
                    WriteRendererSubmissionRow(renderers, b, "other", renderer, RendererMesh(renderer), category, actualPlanes);
                }
            }
        }

        using (StreamWriter writer = new StreamWriter(Path.Combine(OutputPath, "frustum_scenarios.tsv"), false, new UTF8Encoding(false)))
        using (StreamWriter visible = new StreamWriter(Path.Combine(OutputPath, "frustum_visibility.tsv"), false, new UTF8Encoding(false)))
        {
            Row(writer, "scenarioId", "scenarioKind", "focus", "cameraPosition", "cameraForward", "fov", "aspect",
                "nearClip", "farClip", "activeFrustumIntersectingBlocks", "activeFrustumOutsideRenderers",
                "visibilitySuppressedBlocks", "farProxyBlocksInFrustum", "stockFallbackBlocksInFrustum",
                "unknownBlocksInFrustum", "ownerAllowedSubmissionPotential", "frustumOnlyNoOcclusion");
            Row(visible, "scenarioId", "blockIdentity", "gridX", "gridY", "sourceBoundsFrustumCandidate",
                "sourceRendererActive", "sourceFrustumClass", "sourceSubmissionPotential", "proxyBoundsFrustumCandidate",
                "proxyRendererActive", "proxyFrustumClass", "proxySubmissionPotential", "activePresentationCategory",
                "activePresentationRendererRole", "activePresentationFrustumClass", "activePresentationSubmissionPotential",
                "currentFarProxyBuilt", "currentTier", "visibilitySuppressed");

            foreach (ViewScenario scenario in scenarios)
            {
                Matrix4x4 vp = scenario.projection * scenario.view;
                Plane[] planes = GeometryUtility.CalculateFrustumPlanes(vp);
                int activeFrustumBlocks = 0;
                int activeOutsideRenderers = 0;
                int suppressedBlocks = 0;
                int candidateProxies = 0;
                int candidateStockFallbacks = 0;
                int candidateUnknowns = 0;
                int totalPotential = 0;
                foreach (BlockRecord b in blocks)
                {
                    bool sourceVisible = RendererBoundsInFrustum(b.stockRenderer, planes);
                    bool proxyVisible = RendererBoundsInFrustum(b.proxyRenderer, planes);
                    bool sourceActive = RendererCanSubmit(b.stockRenderer);
                    bool proxyActive = RendererCanSubmit(b.proxyRenderer);
                    int sourcePotential = sourceActive && sourceVisible
                        ? MaterialSubmeshPotential(b.stockRenderer, b.stockMesh) : 0;
                    int proxyPotential = proxyActive && proxyVisible
                        ? MaterialSubmeshPotential(b.proxyRenderer, b.proxyMesh) : 0;
                    string category = PresentationCategory(b);
                    Renderer selectedRenderer = SelectedPresentationRenderer(b, category);
                    Mesh selectedMesh = SelectedPresentationMesh(b, category);
                    bool selectedActive = RendererCanSubmit(selectedRenderer);
                    bool selectedVisible = RendererBoundsInFrustum(selectedRenderer, planes);
                    int ownerPotential = b.suppressed ? 0 : sourcePotential + proxyPotential;
                    string selectedRole = selectedRenderer == b.proxyRenderer && selectedRenderer != null ? "FarProxy" :
                        selectedRenderer == b.stockRenderer && selectedRenderer != null ? "stock" : "none";
                    string selectedFrustumClass = TargetFrustumClass(b, selectedRenderer, planes);

                    if (scenario.actualCameraMatrices)
                    {
                        if (sourceVisible != RendererBoundsInFrustum(b.stockRenderer, actualPlanes) ||
                            proxyVisible != RendererBoundsInFrustum(b.proxyRenderer, actualPlanes))
                            throw new InvalidOperationException("Actual camera matrix frustum differs for " + b.identity +
                                " at grid " + b.gridX + "," + b.gridY + ".");
                    }

                    if (ownerPotential > 0)
                    {
                        activeFrustumBlocks++;
                        totalPotential += ownerPotential;
                    }
                    if (!b.suppressed && sourceActive && RendererBoundsAvailable(b.stockRenderer) && !sourceVisible) activeOutsideRenderers++;
                    if (!b.suppressed && proxyActive && RendererBoundsAvailable(b.proxyRenderer) && !proxyVisible) activeOutsideRenderers++;
                    if (b.suppressed) suppressedBlocks++;
                    if (category == "FAR proxy" && proxyPotential > 0) candidateProxies++;
                    else if (category.StartsWith("stock/fallback", StringComparison.Ordinal) && sourcePotential > 0)
                        candidateStockFallbacks++;
                    else if (category.StartsWith("unknown", StringComparison.Ordinal) && ownerPotential > 0)
                        candidateUnknowns++;

                    Row(visible, scenario.id, b.identity, b.gridX, b.gridY, sourceVisible, sourceActive,
                        RendererFrustumClass(b.stockRenderer, planes), sourcePotential, proxyVisible, proxyActive,
                        RendererFrustumClass(b.proxyRenderer, planes), proxyPotential, category, selectedRole,
                        selectedFrustumClass, selectedActive && selectedVisible && !b.suppressed
                            ? MaterialSubmeshPotential(selectedRenderer, selectedMesh) : 0,
                        b.hasProxyBounds, b.tier, b.suppressed);
                }

                // A renderer can be active outside the frustum; this count is per source renderer, not per RMB.
                Row(writer, scenario.id, scenario.kind, scenario.focus, V3(scenario.position),
                    V3(scenario.rotation * Vector3.forward), F(scenario.fieldOfView), F(scenario.aspect),
                    F(scenario.nearClip), F(scenario.farClip), activeFrustumBlocks, activeOutsideRenderers,
                    suppressedBlocks, candidateProxies, candidateStockFallbacks, candidateUnknowns, totalPotential,
                    "AABB/frustum only; no terrain/building occlusion");
            }
        }

        StringBuilder session = new StringBuilder();
        session.AppendLine("result=read-only census; no HLOD toggles");
        session.AppendLine("save=" + selectedSaveIdentity);
        session.AppendLine("scene=" + SceneManager.GetActiveScene().path);
        session.AppendLine("mapId=" + city.Summary.MapID);
        session.AppendLine("grid=" + width + "x" + height + "; expectedRoots=" + (width * height) + "; observedRoots=" + blocks.Count);
        session.AppendLine("climate=" + city.CurrentClimate + "; season=" + city.CurrentSeason + "; window=" + city.WindowTextureStyle);
        session.AppendLine("worldTimeSeconds=" + expectedWorldTime + "; timeScale=" + F(Time.timeScale) + "; godMode=" + GameManager.Instance.PlayerEntity.GodMode);
        session.AppendLine("timeScaleOriginal=" + F(timeScaleOriginal) + "; playerInside=" + GameManager.Instance.IsPlayerInside +
            "; playerHealth=" + GameManager.Instance.PlayerEntity.CurrentHealth + "; topWindow=DaggerfallHUD");
        session.AppendLine("poseReferenceComparison=" + DescribePose(censusPose));
        session.AppendLine("playerPosition=" + V3(GameManager.Instance.PlayerObject.transform.position) +
            "; playerRotationEuler=" + V3(GameManager.Instance.PlayerObject.transform.rotation.eulerAngles) +
            "; playerRotationQuaternion=" + Q4(GameManager.Instance.PlayerObject.transform.rotation));
        session.AppendLine("cameraPosition=" + V3(camera.transform.position) +
            "; cameraRotationEuler=" + V3(camera.transform.rotation.eulerAngles) +
            "; cameraRotationQuaternion=" + Q4(camera.transform.rotation));
        session.AppendLine("cameraFov=" + F(camera.fieldOfView) + "; aspect=" + F(camera.aspect) + "; near=" + F(camera.nearClipPlane) + "; far=" + F(camera.farClipPlane));
        session.AppendLine("locationSide=" + F(RMBLayout.RMBSide));
        session.AppendLine("HLODOptIn=" + PortableRuntimeV2SpatialHlodController.IsEditorSessionOptedIn);
        session.AppendLine("outsideCityView=omitted; not required/reproduced");
        session.AppendLine("frustumMeaning=AABB intersection only; terrain/building occlusion not modeled");
        File.WriteAllText(Path.Combine(OutputPath, "session.txt"), session.ToString(), new UTF8Encoding(false));
    }

    private static bool TryValidateGrid(List<BlockRecord> blocks, int width, int height, out string error)
    {
        HashSet<int> cells = new HashSet<int>();
        for (int i = 0; i < blocks.Count; i++)
        {
            BlockRecord block = blocks[i];
            if (block.gridX < 0 || block.gridY < 0 || (width != int.MaxValue && block.gridX >= width) ||
                (height != int.MaxValue && block.gridY >= height))
            {
                error = "out-of-range cell " + block.identity + " at " + block.gridX + "," + block.gridY;
                return false;
            }
            int cell = block.gridY * (width == int.MaxValue ? 1024 : width) + block.gridX;
            if (!cells.Add(cell))
            {
                error = "duplicate grid cell " + block.gridX + "," + block.gridY;
                return false;
            }
        }
        if (width != int.MaxValue && height != int.MaxValue && cells.Count != width * height)
        {
            error = "incomplete grid coverage: " + cells.Count + "/" + (width * height);
            return false;
        }
        error = string.Empty;
        return true;
    }

    private static string BuildSignature(List<BlockRecord> blocks)
    {
        StringBuilder result = new StringBuilder(blocks.Count * 64);
        foreach (BlockRecord b in blocks)
        {
            result.Append(b.gridX).Append(',').Append(b.gridY).Append(':').Append(b.identity).Append(':');
            if (b.target == null)
            {
                result.Append("no-target;");
                continue;
            }
            result.Append(ReadBool(b.target, "hasOwnership")).Append('/')
                .Append(ReadBool(b.target, "visibilitySuppressed")).Append('/')
                .Append(ReadField(b.target, "requestedTier")).Append('/')
                .Append(ReadBool(b.target, "pendingFarBuild")).Append('/')
                .Append(ReadBool(b.target, "farBuildUnavailable")).Append('/')
                .Append(ObjectId(ReadField(b.target, "farProxyRenderer"))).Append('/')
                .Append(ObjectId(ReadField(b.target, "farProxyMesh"))).Append(';');
        }
        return result.ToString();
    }

    private static Bounds SelectedBounds(BlockRecord block)
    {
        return block.hasProxyBounds ? block.proxyBounds : block.stockBounds;
    }

    private static BlockRecord FindByIdentity(List<BlockRecord> blocks, string identity)
    {
        for (int i = 0; i < blocks.Count; i++)
            if (string.Equals(blocks[i].identity, identity, StringComparison.OrdinalIgnoreCase)) return blocks[i];
        return null;
    }

    private static BlockRecord FindByIdentity(List<BlockRecord> blocks, string identity, int gridX, int gridY)
    {
        for (int i = 0; i < blocks.Count; i++)
            if (blocks[i].gridX == gridX && blocks[i].gridY == gridY &&
                string.Equals(blocks[i].identity, identity, StringComparison.OrdinalIgnoreCase)) return blocks[i];
        return null;
    }

    private static BlockRecord ChooseBoundaryWall(List<BlockRecord> blocks, int width, int height)
    {
        BlockRecord best = null;
        long bestTriangles = -1;
        foreach (BlockRecord b in blocks)
        {
            bool boundary = b.gridX == 0 || b.gridY == 0 || b.gridX == width - 1 || b.gridY == height - 1;
            bool wallLike = b.identity.IndexOf("WALL", StringComparison.OrdinalIgnoreCase) >= 0;
            if (!wallLike || !boundary || (!b.hasProxyBounds && !b.hasStockBounds)) continue;
            long tris = b.hasProxyBounds ? Triangles(b.proxyMesh) : Triangles(b.stockMesh);
            if (tris > bestTriangles) { best = b; bestTriangles = tris; }
        }
        if (best != null) return best;
        foreach (BlockRecord b in blocks)
        {
            bool boundary = b.gridX == 0 || b.gridY == 0 || b.gridX == width - 1 || b.gridY == height - 1;
            if (!boundary || (!b.hasProxyBounds && !b.hasStockBounds)) continue;
            long tris = b.hasProxyBounds ? Triangles(b.proxyMesh) : Triangles(b.stockMesh);
            if (tris > bestTriangles) { best = b; bestTriangles = tris; }
        }
        return best;
    }

    private static DaggerfallLocation FindCityLocation()
    {
        DaggerfallLocation[] all = UnityEngine.Object.FindObjectsOfType<DaggerfallLocation>();
        DaggerfallLocation match = null;
        for (int i = 0; i < all.Length; i++)
        {
            if (all[i] == null || all[i].Summary.MapID != CityMapId) continue;
            if (match != null) return null;
            match = all[i];
        }
        return match;
    }

    private static void SetStage(string stage, double timeoutSeconds)
    {
        SessionState.SetString(StageKey, stage);
        SessionState.SetString(DeadlineKey, DateTime.UtcNow.AddSeconds(timeoutSeconds).ToString("o", CultureInfo.InvariantCulture));
    }

    private static bool Expired()
    {
        string raw = SessionState.GetString(DeadlineKey, string.Empty);
        DateTime deadline;
        return DateTime.TryParse(raw, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out deadline) && DateTime.UtcNow > deadline;
    }

    private static void OnPlayModeStateChanged(PlayModeStateChange state)
    {
        if (!SessionState.GetBool(ActiveKey, false)) return;
        if (state == PlayModeStateChange.EnteredPlayMode && (IsPartialV2HandoffRun || IsLiveDrawCallAbaRun) &&
            SessionState.GetBool(AudioListenerPauseSavedKey, false))
        {
            AudioListener.pause = true;
        }
        else if (state == PlayModeStateChange.ExitingPlayMode && Stage != "complete" && Stage != "failed")
        {
            Write("INVALID; Play Mode stopped externally at stage=" + Stage);
            SessionState.SetString(ResultKey, "INVALID; Play Mode stopped externally");
            SessionState.SetString(StageKey, "failed");
            RestoreTemporaryState();
        }
        else if (state == PlayModeStateChange.EnteredEditMode)
        {
            RestoreTemporaryState();
            RestoreAudioListenerPause();
            SessionState.SetBool(ActiveKey, false);
            if (listeningForSave) { SaveLoadManager.OnLoad -= OnSaveLoaded; listeningForSave = false; }
            if (listeningForScene) { SceneManager.sceneLoaded -= OnSceneLoaded; listeningForScene = false; }
            Write("EDITOR_IDLE; result=" + SessionState.GetString(ResultKey, "unknown") +
                "; HLODOptIn=" + PortableRuntimeV2SpatialHlodController.IsEditorSessionOptedIn);
        }
    }

    private static void RestoreAudioListenerPause()
    {
        if (!SessionState.GetBool(AudioListenerPauseSavedKey, false))
            return;

        bool original = SessionState.GetBool(AudioListenerPauseOriginalKey, false);
        AudioListener.pause = original;
        SessionState.SetBool(AudioListenerPauseSavedKey, false);
        Write("AUDIO_ISOLATION_RESTORED; AudioListener.pause=" + original);
    }

    private static void OnBeforeAssemblyReload()
    {
        if (!SessionState.GetBool(ActiveKey, false) || !Application.isPlaying) return;
        Write("INVALID; assembly/domain reload requested during census; stopping before reload");
        SessionState.SetString(ResultKey, "INVALID; assembly/domain reload during census");
        SessionState.SetString(StageKey, "failed");
        RestoreTemporaryState();
        EditorApplication.ExitPlaymode();
    }

    private static void OnLogMessage(string condition, string stackTrace, LogType type)
    {
        if (!SessionState.GetBool(ActiveKey, false) || !Application.isPlaying || failureInProgress) return;
        if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
            Fail("new Unity Console " + type + ": " + condition);
    }

    private static void Fail(string reason)
    {
        if (failureInProgress) return;
        failureInProgress = true;
        Write("FAIL; " + reason);
        SessionState.SetString(ResultKey, "FAIL; " + reason);
        SessionState.SetString(StageKey, "failed");
        RestoreTemporaryState();
        if (Application.isPlaying) EditorApplication.ExitPlaymode();
    }

    private static void CleanupAndExit()
    {
        RestoreTemporaryState();
        if (Application.isPlaying) EditorApplication.ExitPlaymode();
    }

    private static void RestoreTemporaryState()
    {
        if (!ARMRAL00PartialV2HandoffTransaction.CancelLiveDrawCallAbaDiagnostic(
                "city harness cleanup", Write, out string liveAbaRestoreError))
            Write("LIVE_DRAWCALL_ABA_RESTORE_CLEANUP_FAILED; " + liveAbaRestoreError);
        if (!ARMRAL00PartialV2HandoffTransaction.RestoreActive(
                "city harness cleanup", Write, out string partialRestoreError))
            Write("PARTIALV2_RESTORE_CLEANUP_FAILED; " + partialRestoreError);
        RestoreHybridProofState();
        if (SessionState.GetBool(Prefix + "TimeScaleSaved", false))
        {
            float original = SessionState.GetFloat(Prefix + "TimeScaleOriginal", 1f);
            Time.timeScale = original;
            SessionState.SetBool(Prefix + "TimeScaleSaved", false);
        }
        bool originalBackground = SessionState.GetBool(Prefix + "RunInBackgroundOriginal", false);
        Application.runInBackground = originalBackground;
    }

    private static void Write(string message)
    {
        string path = SessionState.GetString(Prefix + "OutputLog", string.Empty);
        string line = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture) + " " + message;
        if (!string.IsNullOrEmpty(path))
        {
            try { File.AppendAllText(path, line + Environment.NewLine, new UTF8Encoding(false)); }
            catch (Exception ex) { Debug.LogError("[City RMB census] Log write failed: " + ex.Message); }
        }
        Debug.Log("[City RMB census] " + message);
    }

    private static object ReadField(PortableRuntimeV2StockCombinedModelsTierTarget target, string name)
    {
        FieldInfo field = typeof(PortableRuntimeV2StockCombinedModelsTierTarget).GetField(name,
            BindingFlags.NonPublic | BindingFlags.Instance);
        if (field == null) throw new MissingFieldException(typeof(PortableRuntimeV2StockCombinedModelsTierTarget).FullName, name);
        return field.GetValue(target);
    }

    private static bool ReadBool(PortableRuntimeV2StockCombinedModelsTierTarget target, string name)
    {
        object value = ReadField(target, name);
        if (!(value is bool)) throw new InvalidOperationException("Tier field is not Boolean: " + name);
        return (bool)value;
    }

    private static int ObjectId(object value)
    {
        UnityEngine.Object unityObject = value as UnityEngine.Object;
        return unityObject == null ? 0 : unityObject.GetInstanceID();
    }

    private static string PresentationCategory(BlockRecord block)
    {
        bool stockActive = RendererCanSubmit(block.stockRenderer);
        bool proxyActive = RendererCanSubmit(block.proxyRenderer);
        if (block.suppressed) return "visibility-suppressed";
        if (stockActive && proxyActive) return "unknown/unsupported-both-stock-and-proxy-active";
        if (proxyActive)
        {
            if (block.target != null && block.hasOwner && block.hasProxyBounds &&
                string.Equals(block.tier, "Far", StringComparison.OrdinalIgnoreCase))
                return "FAR proxy";
            return "unknown/unsupported-proxy-active-without-FAR-owner";
        }
        if (stockActive) return "stock/fallback";
        return "unknown/unsupported-no-active-selected-renderer";
    }

    private static Renderer SelectedPresentationRenderer(BlockRecord block, string category)
    {
        if (category == "FAR proxy") return block.proxyRenderer;
        if (category.StartsWith("stock/fallback", StringComparison.Ordinal)) return block.stockRenderer;
        return null;
    }

    private static Mesh SelectedPresentationMesh(BlockRecord block, string category)
    {
        if (category == "FAR proxy") return block.proxyMesh;
        if (category.StartsWith("stock/fallback", StringComparison.Ordinal)) return block.stockMesh;
        return null;
    }

    private static bool RendererCanSubmit(Renderer renderer)
    {
        return renderer != null && renderer.enabled && renderer.gameObject.activeInHierarchy && !renderer.forceRenderingOff;
    }

    private static bool RendererBoundsAvailable(Renderer renderer)
    {
        return renderer != null && IsFinite(renderer.bounds);
    }

    private static bool RendererBoundsInFrustum(Renderer renderer, Plane[] planes)
    {
        return RendererBoundsAvailable(renderer) && GeometryUtility.TestPlanesAABB(planes, renderer.bounds);
    }

    private static string RendererFrustumClass(Renderer renderer, Plane[] planes)
    {
        if (renderer == null) return "no-renderer";
        if (!RendererCanSubmit(renderer)) return "inactive-renderer";
        if (!RendererBoundsAvailable(renderer)) return "active-bounds-unknown";
        return RendererBoundsInFrustum(renderer, planes) ? "active-frustum-intersecting" : "active-outside-frustum";
    }

    private static string TargetFrustumClass(BlockRecord block, Renderer selectedRenderer, Plane[] planes)
    {
        if (block.suppressed) return "visibility-suppressed";
        if (selectedRenderer == null)
            return PresentationCategory(block).StartsWith("unknown", StringComparison.Ordinal)
                ? "unknown-or-unsupported" : "no-active-renderer";
        return RendererFrustumClass(selectedRenderer, planes);
    }

    private static int MaterialSubmeshPotential(Renderer renderer, Mesh mesh)
    {
        if (renderer == null) return 0;
        Material[] materials = renderer.sharedMaterials;
        int slotLimit = mesh == null ? materials.Length : Mathf.Min(materials.Length, mesh.subMeshCount);
        int valid = 0;
        for (int i = 0; i < slotLimit; i++)
            if (materials[i] != null) valid++;
        return valid;
    }

    private static Mesh RendererMesh(Renderer renderer)
    {
        MeshRenderer meshRenderer = renderer as MeshRenderer;
        if (meshRenderer != null)
        {
            MeshFilter filter = meshRenderer.GetComponent<MeshFilter>();
            return filter == null ? null : filter.sharedMesh;
        }
        SkinnedMeshRenderer skinned = renderer as SkinnedMeshRenderer;
        return skinned == null ? null : skinned.sharedMesh;
    }

    private static void WriteRendererSubmissionRow(TextWriter writer, BlockRecord block, string role,
        Renderer renderer, Mesh mesh, string category, Plane[] planes)
    {
        if (renderer == null) return;
        bool active = RendererCanSubmit(renderer);
        bool frustum = RendererBoundsInFrustum(renderer, planes);
        Material[] materials = renderer.sharedMaterials;
        int validMaterialSlots = 0;
        for (int i = 0; i < materials.Length; i++)
            if (materials[i] != null) validMaterialSlots++;
        int materialSubmeshPotential = MaterialSubmeshPotential(renderer, mesh);
        int activeFrustumPotential = active && frustum ? materialSubmeshPotential : 0;
        string rowCategory;
        if (block.suppressed && role != "other")
            rowCategory = "visibility-suppressed";
        else if (role == "FarProxy" && category == "FAR proxy")
            rowCategory = "FAR proxy";
        else if (role == "stock" && category.StartsWith("stock/fallback", StringComparison.Ordinal))
            rowCategory = "stock/fallback";
        else if (role == "other")
            rowCategory = "other-renderer";
        else if (active)
            rowCategory = "unknown/unsupported-active-renderer";
        else
            rowCategory = "inactive-unselected-renderer";

        string estimatorScope = mesh != null
            ? "valid material slots capped at mesh submesh count; potential only"
            : "specialized renderer; valid material slots only; exact draw expansion unknown";
        Row(writer, block.identity, block.gridX, block.gridY, role, renderer.GetType().Name,
            HierarchyPath(renderer.transform), block.target != null, block.hasOwner, block.tier, block.suppressed,
            block.farFailure, renderer.enabled, renderer.gameObject.activeInHierarchy, renderer.forceRenderingOff,
            active, IsFinite(renderer.bounds) ? V3(renderer.bounds.center) : string.Empty,
            IsFinite(renderer.bounds) ? V3(renderer.bounds.extents) : string.Empty, frustum,
            RendererFrustumClass(renderer, planes), mesh == null ? 0 : mesh.vertexCount, Triangles(mesh), mesh == null ? 0 : mesh.subMeshCount,
            materials.Length, validMaterialSlots, materialSubmeshPotential, activeFrustumPotential,
            rowCategory, MaterialSummary(renderer), estimatorScope);
    }

    private static string HierarchyPath(Transform transform)
    {
        if (transform == null) return string.Empty;
        StringBuilder result = new StringBuilder(transform.name);
        Transform parent = transform.parent;
        while (parent != null)
        {
            result.Insert(0, parent.name + "/");
            parent = parent.parent;
        }
        return result.ToString();
    }

    private static string MaterialSummary(Renderer renderer)
    {
        if (renderer == null) return string.Empty;
        Material[] materials = renderer.sharedMaterials;
        StringBuilder result = new StringBuilder();
        for (int i = 0; i < materials.Length; i++)
        {
            if (i > 0) result.Append('|');
            Material material = materials[i];
            if (material == null) { result.Append("null"); continue; }
            result.Append(material.name).Append('#').Append(material.GetInstanceID()).Append('#')
                .Append(material.shader == null ? "no-shader" : material.shader.name);
        }
        return result.ToString();
    }

    private static long Triangles(Mesh mesh)
    {
        if (mesh == null) return 0;
        long result = 0;
        for (int i = 0; i < mesh.subMeshCount; i++)
            if (mesh.GetTopology(i) == MeshTopology.Triangles)
                result += (long)mesh.GetIndexCount(i) / 3L;
        return result;
    }

    private static bool IsFinite(Bounds bounds)
    {
        return IsFinite(bounds.center) && IsFinite(bounds.extents);
    }

    private static bool IsFinite(Vector3 value)
    {
        return !(float.IsNaN(value.x) || float.IsNaN(value.y) || float.IsNaN(value.z) ||
            float.IsInfinity(value.x) || float.IsInfinity(value.y) || float.IsInfinity(value.z));
    }

    private static bool IsFinite(Quaternion value)
    {
        return !(float.IsNaN(value.x) || float.IsNaN(value.y) || float.IsNaN(value.z) || float.IsNaN(value.w) ||
            float.IsInfinity(value.x) || float.IsInfinity(value.y) || float.IsInfinity(value.z) || float.IsInfinity(value.w));
    }

    private static bool IsFinite(float value)
    {
        return !float.IsNaN(value) && !float.IsInfinity(value);
    }

    private static string V3(Vector3 value)
    {
        return F(value.x) + "," + F(value.y) + "," + F(value.z);
    }

    private static string Q4(Quaternion value)
    {
        return F(value.x) + "," + F(value.y) + "," + F(value.z) + "," + F(value.w);
    }

    private static string F(float value)
    {
        return value.ToString("R", CultureInfo.InvariantCulture);
    }

    private static void Row(TextWriter writer, params object[] values)
    {
        for (int i = 0; i < values.Length; i++)
        {
            if (i > 0) writer.Write('\t');
            string value = values[i] == null ? string.Empty : Convert.ToString(values[i], CultureInfo.InvariantCulture);
            writer.Write((value ?? string.Empty).Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' '));
        }
        writer.WriteLine();
    }
}
