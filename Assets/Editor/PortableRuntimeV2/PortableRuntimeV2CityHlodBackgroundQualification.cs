using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using DaggerfallConnect.Utility;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Serialization;
using DaggerfallWorkshop.Game.Utility;
using DaggerfallWorkshop.Game.Utility.ModSupport;
using DaggerfallWorkshop.Utility;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Bounded background Editor qualification for the existing CUSTAA05 + WALLAA04
/// spatial HLOD page. This runner has its own save-loading sequence and does not
/// call or change CodexStartAndLoadLatestSave's focus validation.
/// </summary>
[InitializeOnLoad]
internal static class PortableRuntimeV2CityHlodBackgroundQualification
{
    private const string MenuPath = "Daggerfall Tools/Portable Runtime V2/Experimental City HLOD/Background Fixed-Pose A-B-A Qualification";
    private const string AbortMenuPath = "Daggerfall Tools/Portable Runtime V2/Experimental City HLOD/Abort Background Qualification";
    private const string Prefix = "Codex.PRV2.CityHlodBackground.";
    private const string ActiveKey = Prefix + "Active";
    private const string StageKey = Prefix + "Stage";
    private const string OutputKey = Prefix + "Output";
    private const string ResultKey = Prefix + "Result";
    private const string BackgroundSavedKey = Prefix + "BackgroundSaved";
    private const string BackgroundValueKey = Prefix + "OriginalBackground";
    private const string TimeScaleSavedKey = Prefix + "TimeScaleSaved";
    private const string TimeScaleValueKey = Prefix + "OriginalTimeScale";
    private const string SelectedSaveKey = Prefix + "SelectedSaveKey";

    private const string SaveName = "city_inside";
    private const string CharacterName = "Helseth S'tham";
    private const int DaggerfallCityMapId = 1291010263;
    private const string GameScenePath = "Assets/Scenes/DaggerfallUnityGame.unity";
    private const string PageObjectName = "Experimental Spatial HLOD - CUSTAA05 + WALLAA04";
    private const string HlodSessionStateKey = "PortableRuntimeV2.Experimental.CitySpatialHlod.Enabled";
    private const int CaptureWidth = 640;
    private const int CaptureHeight = 480;
    private const int StableFramesRequired = 30;
    private const int OwnerStableSamplesRequired = 20;
    private const double StartupTimeoutSeconds = 120.0;
    private const double GameplayTimeoutSeconds = 120.0;
    private const double HlodTimeoutSeconds = 20.0;
    private const double RestoreTimeoutSeconds = 10.0;

    private static readonly Vector3 ExpectedPlayerPosition = new Vector3(202.0721f, 320.4695f, 672.0899f);
    private static readonly Quaternion ExpectedPlayerRotation = Quaternion.Euler(0f, 125.2998f, 0f);
    private static readonly Vector3 ExpectedCameraPosition = new Vector3(202.0721f, 321.3695f, 672.0899f);
    private static readonly Quaternion ExpectedCameraRotation = Quaternion.Euler(359.5f, 125.2998f, 0f);

    private static readonly Dictionary<string, FieldInfo> TargetFields = new Dictionary<string, FieldInfo>();
    private static TargetInfo anchor;
    private static TargetInfo wall;
    private static StateFingerprint readyFingerprint;
    private static string expectedWorldTime;
    private static string selectedSaveIdentity;
    private static string pendingStage;
    private static double deadline;
    private static int stableFrames;
    private static int ownerStableSamples;
    private static int ownerBaselineStartFrame;
    private static OwnerSnapshot pendingAnchorBaseline;
    private static OwnerSnapshot pendingWallBaseline;
    private static bool saveLoadEventReceived;
    private static bool waitingForStartStateLogged;
    private static bool failureInProgress;
    private static bool listeningForScene;
    private static bool listeningForSave;
    private static bool poseWaitLogged;
    private static int configuredFrame = -1;
    private static Bounds anchorBounds;
    private static Bounds wallBounds;
    private static Bounds pageBounds;
    private static bool frustumCheckDone;
    private static bool frustumCheckValid;
    private static string lastWaitingMessage;
    private static double nextPollTime;

    private sealed class TargetInfo
    {
        public string label;
        public PortableRuntimeV2StockCombinedModelsTierTarget target;
        public MeshRenderer stockRenderer;
        public MeshRenderer proxyRenderer;
        public Mesh pageMesh;
        public MeshRenderer pageRenderer;
        public Transform blockRoot;
        public OwnerSnapshot baseline;
    }

    private struct OwnerSnapshot
    {
        public int targetId;
        public int stockRendererId;
        public int proxyRendererId;
        public int sourceMeshId;
        public int farMeshId;
        public bool owner;
        public bool authority;
        public bool suppressed;
        public string tier;
        public bool hlod;
        public bool pageSelected;
        public bool stockEnabled;
        public bool proxyEnabled;
        public bool expectedStockEnabled;
        public bool expectedProxyEnabled;

        public override string ToString()
        {
            return string.Format(
                "owner={0};authority={1};suppressed={2};tier={3};stock={4}/{5};proxy={6}/{7};hlod={8}/{9};stockRenderer={10};proxyRenderer={11};sourceMesh={12};farMesh={13}",
                owner, authority, suppressed, tier,
                stockEnabled ? "on" : "off", expectedStockEnabled ? "on" : "off",
                proxyEnabled ? "on" : "off", expectedProxyEnabled ? "on" : "off",
                hlod, pageSelected, stockRendererId, proxyRendererId, sourceMeshId, farMeshId);
        }

        public bool SameOwnerContract(OwnerSnapshot other)
        {
            return targetId == other.targetId && stockRendererId == other.stockRendererId &&
                proxyRendererId == other.proxyRendererId && sourceMeshId == other.sourceMeshId &&
                farMeshId == other.farMeshId && owner == other.owner && authority == other.authority &&
                suppressed == other.suppressed && tier == other.tier &&
                stockEnabled == other.stockEnabled && proxyEnabled == other.proxyEnabled &&
                expectedStockEnabled == other.expectedStockEnabled && expectedProxyEnabled == other.expectedProxyEnabled;
        }

        public bool SameTierPolicy(OwnerSnapshot other)
        {
            return targetId == other.targetId && stockRendererId == other.stockRendererId &&
                proxyRendererId == other.proxyRendererId && sourceMeshId == other.sourceMeshId &&
                farMeshId == other.farMeshId && owner == other.owner && authority == other.authority &&
                suppressed == other.suppressed && tier == other.tier;
        }
    }

    private struct StateFingerprint
    {
        public Vector3 playerPosition;
        public Quaternion playerRotation;
        public Vector3 cameraPosition;
        public Quaternion cameraRotation;
        public float fieldOfView;
        public float nearClip;
        public float farClip;
        public int cameraId;
        public string scenePath;
        public int mapId;
        public string worldTime;

        public override string ToString()
        {
            return string.Format(
                "player={0}/{1};camera={2}/{3};cameraId={4};fov={5:F2};clip={6:F2}-{7:F0};scene={8};map={9};worldTime={10}",
                playerPosition, playerRotation.eulerAngles, cameraPosition, cameraRotation.eulerAngles,
                cameraId, fieldOfView, nearClip, farClip, scenePath, mapId, worldTime);
        }
    }

    static PortableRuntimeV2CityHlodBackgroundQualification()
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
            Write("Runner reinitialized after an Editor domain load; current stage=" + SessionState.GetString(StageKey, "unknown"));
    }

    [MenuItem(MenuPath)]
    private static void StartQualification()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
        {
            Debug.LogWarning("[City HLOD background] Start refused: Unity must be idle and fully compiled.");
            return;
        }

        if (PortableRuntimeV2SpatialHlodController.IsEditorSessionOptedIn)
        {
            Debug.LogWarning("[City HLOD background] Start refused: preserve the pre-existing HLOD opt-in state.");
            return;
        }

        string projectRoot = Directory.GetParent(Application.dataPath).FullName;
        string runName = "Background_CityHlod_" + DateTime.UtcNow.ToString("yyyyMMdd_HHmmss", System.Globalization.CultureInfo.InvariantCulture);
        string output = Path.Combine(projectRoot, "RuntimeValidation_HLOD", runName);
        Directory.CreateDirectory(output);

        SessionState.SetBool(ActiveKey, true);
        SessionState.SetString(StageKey, "await-startup");
        SessionState.SetString(OutputKey, output);
        SessionState.SetString(ResultKey, "RUNNING");
        SessionState.SetBool(BackgroundSavedKey, true);
        SessionState.SetBool(BackgroundValueKey, Application.runInBackground);
        SessionState.SetBool(TimeScaleSavedKey, false);
        SessionState.SetInt(SelectedSaveKey, -1);
        SessionState.SetString("Codex.PRV2.CityHlodBackground.OutputLog", Path.Combine(output, "qualification.log"));
        failureInProgress = false;
        stableFrames = 0;
        saveLoadEventReceived = false;
        waitingForStartStateLogged = false;
        frustumCheckDone = false;
        frustumCheckValid = false;
        lastWaitingMessage = string.Empty;
        listeningForScene = false;
        listeningForSave = false;
        poseWaitLogged = false;
        configuredFrame = -1;
        Application.runInBackground = true;
        SetStage("await-startup", StartupTimeoutSeconds);
        Write("BEGIN; focus-independent Editor-only run; runInBackground=" + Application.runInBackground +
            "; focusedWindow=" + (EditorWindow.focusedWindow == null ? "none" : EditorWindow.focusedWindow.GetType().Name) +
            "; old city_inside helper left unchanged");
        EditorApplication.EnterPlaymode();
    }

    [MenuItem(MenuPath, true)]
    private static bool ValidateStartQualification()
    {
        return !SessionState.GetBool(ActiveKey, false) &&
            !EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling;
    }

    [MenuItem(AbortMenuPath)]
    private static void AbortQualification()
    {
        if (!SessionState.GetBool(ActiveKey, false))
        {
            Debug.Log("[City HLOD background] No background qualification is active.");
            return;
        }

        Fail("owner/editor requested abort");
    }

    [MenuItem(AbortMenuPath, true)]
    private static bool ValidateAbortQualification()
    {
        return SessionState.GetBool(ActiveKey, false);
    }

    private static void OnEditorUpdate()
    {
        if (!SessionState.GetBool(ActiveKey, false))
            return;

        if (!Application.isPlaying)
        {
            if (SessionState.GetString(StageKey, string.Empty) == "await-startup" &&
                EditorApplication.timeSinceStartup > deadline && deadline > 0.0)
                Fail("Play Mode did not start before the startup deadline");
            return;
        }

        if (EditorApplication.isCompiling)
        {
            Fail("C# compilation began during the qualified Play session");
            return;
        }

        if (DateTime.UtcNow > DateTime.Parse(SessionState.GetString(Prefix + "DeadlineUtc", DateTime.UtcNow.AddSeconds(1).ToString("o")), null, System.Globalization.DateTimeStyles.RoundtripKind))
        {
            string expiredStage = SessionState.GetString(StageKey, "unknown");
            string detail = string.Empty;
            if (expiredStage == "wait-B0" || expiredStage == "wait-B1")
                detail = "; controller=" + PortableRuntimeV2SpatialHlodController.GetDiagnosticStatus() +
                    "; CUSTAA05=" + Snapshot(anchor) + "; WALLAA04=" + Snapshot(wall);
            Fail("stage deadline expired at " + expiredStage + detail);
            return;
        }

        if (EditorApplication.timeSinceStartup < nextPollTime)
            return;
        nextPollTime = EditorApplication.timeSinceStartup + 0.1;

        string stage = SessionState.GetString(StageKey, string.Empty);
        if (stage == "await-startup")
        {
            TickStartup();
            return;
        }

        if (stage == "loading-game" || stage == "await-gameplay")
            return;

        if (stage == "await-control")
        {
            TickGameplayReadiness();
            return;
        }

        if (stage == "settle-A0")
        {
            TickStableStage(30, CaptureA0AndEnable);
            return;
        }

        if (stage == "settle-owner-A0")
        {
            TickOwnerBaselineSettle();
            return;
        }

        if (stage == "wait-B0")
        {
            TickHlodStage("B0", CaptureB0AndDisable);
            return;
        }

        if (stage == "settle-A1")
        {
            TickRestoredStage("A1", CaptureA1AndEnable);
            return;
        }

        if (stage == "wait-B1")
        {
            TickHlodStage("B1", CaptureB1AndDisable);
            return;
        }

        if (stage == "settle-A2")
        {
            TickRestoredStage("A2", CaptureA2AndFinish);
            return;
        }
    }

    private static void TickStartup()
    {
        DaggerfallUnity dfu = DaggerfallUnity.Instance;
        if (dfu == null || !dfu.IsReady || !dfu.IsPathValidated)
            return;

        if (!listeningForScene)
        {
            SceneManager.sceneLoaded += OnSceneLoaded;
            listeningForScene = true;
        }

        SetStage("loading-game", GameplayTimeoutSeconds);
        Write("STARTUP_READY; scene=" + SceneManager.GetActiveScene().path + "; pathValidated=true; background=" + Application.runInBackground);
        SetStage("await-gameplay", GameplayTimeoutSeconds);
        SceneManager.LoadScene(SceneControl.GameSceneIndex);
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.path != GameScenePath)
            return;

        SceneManager.sceneLoaded -= OnSceneLoaded;
        listeningForScene = false;
        configuredFrame = Time.frameCount;
        try
        {
            SaveLoadManager saveLoad = SaveLoadManager.Instance;
            StartGameBehaviour start = UnityEngine.Object.FindObjectOfType<StartGameBehaviour>(true);
            if (saveLoad == null || start == null)
                throw new InvalidOperationException("SaveLoadManager or StartGameBehaviour is absent in the game scene.");

            saveLoad.EnumerateSaves();
            int[] keys = saveLoad.GetCharacterSaveKeys(CharacterName);
            List<int> exactMatches = new List<int>();
            if (keys != null)
            {
                for (int i = 0; i < keys.Length; i++)
                {
                    var info = saveLoad.GetSaveInfo(keys[i]);
                    if (string.Equals(info.saveName, SaveName, StringComparison.Ordinal) &&
                        string.Equals(info.characterName, CharacterName, StringComparison.Ordinal))
                        exactMatches.Add(keys[i]);
                }
            }

            if (exactMatches.Count != 1)
                throw new InvalidOperationException("Expected exactly one save [saveName=" + SaveName + "; character=" + CharacterName + "], found " + exactMatches.Count + ".");

            int key = exactMatches[0];
            selectedSaveIdentity = "key=" + key + ";saveName=" + SaveName + ";character=" + CharacterName;
            SessionState.SetInt(SelectedSaveKey, key);
            SaveLoadManager.OnLoad -= OnSaveLoaded;
            SaveLoadManager.OnLoad += OnSaveLoaded;
            listeningForSave = true;
            saveLoadEventReceived = false;
            start.GodMode = true;
            start.SaveIndex = key;
            start.StartMethod = StartGameBehaviour.StartMethods.LoadDaggerfallUnitySave;
            SetStage("await-control", GameplayTimeoutSeconds);
            Write("SAVE_CONFIGURED_BEFORE_START; " + selectedSaveIdentity + "; method=LoadDaggerfallUnitySave; GodMode=true");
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

    private static void TickGameplayReadiness()
    {
        DaggerfallUnity dfu = DaggerfallUnity.Instance;
        GameManager gm = GameManager.Instance;
        SaveLoadManager saveLoad = SaveLoadManager.Instance;
        StartGameBehaviour start = UnityEngine.Object.FindObjectOfType<StartGameBehaviour>(true);
        if (SceneManager.GetActiveScene().path != GameScenePath)
        {
            Fail("active scene changed during city_inside startup");
            return;
        }

        if (dfu == null || !dfu.IsReady || !dfu.IsPathValidated || gm == null || !gm.IsReady ||
            saveLoad == null || !saveLoad.IsReady() || start == null || saveLoad.LoadInProgress ||
            !gm.IsPlayingGame() || !saveLoadEventReceived)
            return;

        DaggerfallUI ui = DaggerfallUI.Instance;
        string topWindow = ui == null || ui.UserInterfaceManager == null || ui.UserInterfaceManager.TopWindow == null
            ? string.Empty
            : ui.UserInterfaceManager.TopWindow.GetType().Name;
        if (start.LastStartMethod == StartGameBehaviour.StartMethods.TitleMenu || topWindow == "DaggerfallStartWindow")
        {
            Fail("default title startup ran instead of the configured city_inside save; topWindow=" + topWindow);
            return;
        }

        if (start.StartMethod != StartGameBehaviour.StartMethods.DoNothing || start.SaveIndex != -1)
        {
            if (!waitingForStartStateLogged)
            {
                Write("WAITING; DFU OnLoad event received; StartMethod=" + start.StartMethod + "; SaveIndex=" + start.SaveIndex +
                    "; LastStartMethod=" + start.LastStartMethod + "; topWindow=" + topWindow);
                waitingForStartStateLogged = true;
            }
            return;
        }

        if (ui == null || ui.UserInterfaceManager == null || ui.UserInterfaceManager.TopWindow == null || topWindow != "DaggerfallHUD")
            return;

        if (gm.PlayerEntity == null || gm.PlayerObject == null || gm.PlayerGPS == null || gm.MainCamera == null)
            return;

        if (gm.PlayerEntity.Name != CharacterName)
        {
            Fail("loaded player identity mismatch: " + gm.PlayerEntity.Name);
            return;
        }

        if (gm.PlayerGPS.CurrentMapID != DaggerfallCityMapId)
        {
            Fail("saved player is not in Daggerfall City; CurrentMapID=" + gm.PlayerGPS.CurrentMapID);
            return;
        }

        DaggerfallLocation location = FindCityLocation();
        if (location == null)
            return;

        if (dfu.WorldTime == null || dfu.WorldTime.Now.SeasonValue != DaggerfallDateTime.Seasons.Winter ||
            !dfu.WorldTime.Now.IsCityLightsOn || location.CurrentClimate != ClimateBases.Temperate ||
            location.CurrentSeason != ClimateSeason.Winter || location.WindowTextureStyle != WindowStyle.Night)
        {
            Fail("loaded save/location is not the expected Temperate Winter/Night city state; climate=" + location.CurrentClimate +
                ";locationSeason=" + location.CurrentSeason + ";window=" + location.WindowTextureStyle +
                ";worldSeason=" + (dfu.WorldTime == null ? "missing" : dfu.WorldTime.Now.SeasonValue.ToString()) +
                ";cityLights=" + (dfu.WorldTime != null && dfu.WorldTime.Now.IsCityLightsOn));
            return;
        }

        ModManager mods = ModManager.Instance;
        if (mods == null || !mods.Initialized)
            return;
        if (mods.LoadedModCount != 0 || DaggerfallUnity.Settings == null || DaggerfallUnity.Settings.AssetInjection)
        {
            Fail("owner/settings state differs from the qualified city control; mods=" +
                (mods == null ? "missing" : mods.LoadedModCount.ToString()) + ";AssetInjection=" +
                (DaggerfallUnity.Settings != null && DaggerfallUnity.Settings.AssetInjection));
            return;
        }

        if (gm.StreamingWorld == null || !gm.StreamingWorld.IsReady || gm.StreamingWorld.IsInit)
            return;

        Camera camera = gm.MainCamera;
        if (Vector3.Distance(gm.PlayerObject.transform.position, ExpectedPlayerPosition) > 0.01f ||
            Quaternion.Angle(gm.PlayerObject.transform.rotation, ExpectedPlayerRotation) > 0.05f ||
            Vector3.Distance(camera.transform.position, ExpectedCameraPosition) > 0.01f ||
            Quaternion.Angle(camera.transform.rotation, ExpectedCameraRotation) > 0.05f)
        {
            int framesSinceConfiguration = configuredFrame < 0 ? int.MaxValue : Time.frameCount - configuredFrame;
            if (framesSinceConfiguration <= 180)
            {
                if (!poseWaitLogged)
                {
                    Write("WAITING; saved pose settling within the existing helper's 180-frame window; frames=" +
                        framesSinceConfiguration + "; " + DescribePose(gm));
                    poseWaitLogged = true;
                }
                return;
            }

            Fail("saved player/camera pose remained mismatched after the 180-frame settle window; frames=" +
                framesSinceConfiguration + "; " + DescribePose(gm) + "; no transform was changed");
            return;
        }
        poseWaitLogged = false;

        gm.PlayerEntity.GodMode = true;
        if (!gm.PlayerEntity.GodMode)
        {
            Fail("GodMode could not be held constant for the diagnostic");
            return;
        }

        if (!SessionState.GetBool(TimeScaleSavedKey, false))
        {
            SessionState.SetFloat(TimeScaleValueKey, Time.timeScale);
            SessionState.SetBool(TimeScaleSavedKey, true);
        }
        Time.timeScale = 0f;

        if (!TryBindExistingTargets(location, out anchor, out wall))
            return;

        OwnerSnapshot initialAnchor;
        OwnerSnapshot initialWall;
        if (!TrySnapshot(anchor, out initialAnchor) || !TrySnapshot(wall, out initialWall))
            return;

        if (!initialAnchor.owner || !initialWall.owner || !initialAnchor.authority || !initialWall.authority)
        {
            LogWaitingOnce("WAITING; existing tier owner/renderer authority has not settled on both exact sources");
            return;
        }

        if (initialAnchor.suppressed || initialWall.suppressed)
        {
            Fail("safe same-pose comparison refused because a tier owner is already suppressing presentation; CUSTAA05=" +
                initialAnchor + "; WALLAA04=" + initialWall);
            return;
        }

        if (!string.Equals(initialAnchor.tier, "Far", StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(initialWall.tier, "Far", StringComparison.OrdinalIgnoreCase))
        {
            Fail("the saved fixed pose is not already in the owner's FAR tier; CUSTAA05=" + initialAnchor + "; WALLAA04=" + initialWall);
            return;
        }

        expectedWorldTime = dfu.WorldTime.Now.ToSeconds().ToString(System.Globalization.CultureInfo.InvariantCulture);
        readyFingerprint = CaptureFingerprint(gm, location, expectedWorldTime);
        selectedSaveIdentity += ";WorldTimeSeconds=" + expectedWorldTime;
        pendingAnchorBaseline = initialAnchor;
        pendingWallBaseline = initialWall;
        ownerStableSamples = OwnerPresentationMatchesExpected(initialAnchor) && OwnerPresentationMatchesExpected(initialWall) ? 1 : 0;
        ownerBaselineStartFrame = Time.frameCount;
        lastWaitingMessage = string.Empty;
        waitingForStartStateLogged = false;
        SetStage("settle-owner-A0", HlodTimeoutSeconds);
        stableFrames = 0;
        Write("OWNER_BASELINE_SETTLING; save=" + selectedSaveIdentity + "; startMethod=" + start.StartMethod + "; lastStartMethod=" + start.LastStartMethod +
            "; loadEventReceived=" + saveLoadEventReceived + "; fingerprint=" + readyFingerprint +
            "; streaming=ready/not-init; background=" + Application.runInBackground +
            "; CUSTAA05=" + initialAnchor + "; WALLAA04=" + initialWall);
    }

    private static void TickOwnerBaselineSettle()
    {
        if (!ValidateFixedControl(out string failure))
        {
            Fail(failure);
            return;
        }

        DaggerfallLocation location = FindCityLocation();
        if (location == null || !TryBindExistingTargets(location, out anchor, out wall))
            return;

        if (!TrySnapshot(anchor, out OwnerSnapshot currentAnchor) || !TrySnapshot(wall, out OwnerSnapshot currentWall))
            return;

        if (!currentAnchor.owner || !currentWall.owner || !currentAnchor.authority || !currentWall.authority)
        {
            ownerStableSamples = 0;
            LogWaitingOnce("WAITING; tier-owner authority is not established on both sources");
            if (Time.frameCount - ownerBaselineStartFrame > 180)
                Fail("tier-owner authority remained unavailable after 180 settle frames; CUSTAA05=" + currentAnchor + "; WALLAA04=" + currentWall);
            return;
        }

        if (currentAnchor.suppressed || currentWall.suppressed)
        {
            Fail("safe same-pose comparison refused because an existing tier owner suppresses a source; CUSTAA05=" +
                currentAnchor + "; WALLAA04=" + currentWall);
            return;
        }

        if (!string.Equals(currentAnchor.tier, "Far", StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(currentWall.tier, "Far", StringComparison.OrdinalIgnoreCase))
        {
            Fail("the fixed saved pose left the owner's FAR tier while establishing the baseline; CUSTAA05=" +
                currentAnchor + "; WALLAA04=" + currentWall);
            return;
        }

        if (!OwnerPresentationMatchesExpected(currentAnchor) || !OwnerPresentationMatchesExpected(currentWall) ||
            !OwnerPresentationMatchesTierContract(currentAnchor) || !OwnerPresentationMatchesTierContract(currentWall))
        {
            ownerStableSamples = 0;
            pendingAnchorBaseline = currentAnchor;
            pendingWallBaseline = currentWall;
            LogWaitingOnce("WAITING; tier owner actual renderer state has not reached the selected FarProxy/stock presentation");
            if (Time.frameCount - ownerBaselineStartFrame > 180)
                Fail("tier-owner presentation remained incomplete after 180 settle frames; CUSTAA05=" +
                    currentAnchor + "; WALLAA04=" + currentWall);
            return;
        }

        bool sameAsPrevious = currentAnchor.SameOwnerContract(pendingAnchorBaseline) &&
            currentWall.SameOwnerContract(pendingWallBaseline) && !currentAnchor.hlod && !currentWall.hlod &&
            !currentAnchor.pageSelected && !currentWall.pageSelected;
        if (sameAsPrevious)
            ownerStableSamples++;
        else
        {
            ownerStableSamples = 1;
            pendingAnchorBaseline = currentAnchor;
            pendingWallBaseline = currentWall;
        }

        if (ownerStableSamples < OwnerStableSamplesRequired)
            return;

        anchor.baseline = currentAnchor;
        wall.baseline = currentWall;
        anchorBounds = anchor.stockRenderer.bounds;
        wallBounds = wall.stockRenderer.bounds;
        lastWaitingMessage = string.Empty;
        SetStage("settle-A0", HlodTimeoutSeconds);
        stableFrames = 0;
        Write("READY; save=" + selectedSaveIdentity + "; startMethod=DoNothing; loadEventReceived=" + saveLoadEventReceived +
            "; ownerStableSamples=" + ownerStableSamples + "; fingerprint=" + readyFingerprint +
            "; streaming=ready/not-init; background=" + Application.runInBackground +
            "; CUSTAA05=" + currentAnchor + "; WALLAA04=" + currentWall);
    }

    private static void TickStableStage(int requiredFrames, Action action)
    {
        if (!ValidateFixedControl(out string failure))
        {
            Fail(failure);
            return;
        }

        if (!TrySnapshot(anchor, out OwnerSnapshot a) || !TrySnapshot(wall, out OwnerSnapshot w))
            return;
        if (!a.SameOwnerContract(anchor.baseline) || !w.SameOwnerContract(wall.baseline) ||
            a.hlod || w.hlod || a.pageSelected || w.pageSelected)
        {
            Fail("baseline tier-owner presentation changed before the sample; CUSTAA05=" + a + "; WALLAA04=" + w);
            return;
        }

        if (++stableFrames < requiredFrames)
            return;
        stableFrames = 0;
        action();
    }

    private static void CaptureA0AndEnable()
    {
        Capture("A0_stock");
        Write("A0_OWNER; CUSTAA05=" + Snapshot(anchor) + "; WALLAA04=" + Snapshot(wall));
        PortableRuntimeV2SpatialHlodController.SetEditorSessionOptIn(true);
        SetStage("wait-B0", HlodTimeoutSeconds);
        stableFrames = 0;
        Write("HLOD_OPT_IN; cycle=1; fixed pose and WorldTime remain locked");
    }

    private static void TickHlodStage(string sample, Action action)
    {
        if (!ValidateFixedControl(out string failure))
        {
            Fail(failure);
            return;
        }

        if (!PortableRuntimeV2SpatialHlodController.IsEditorSessionOptedIn)
        {
            Fail("HLOD editor opt-in unexpectedly cleared during " + sample);
            return;
        }

        if (!PortableRuntimeV2SpatialHlodController.IsActiveWinterNightFarPresentationForCity)
            return;

        if (!TrySnapshot(anchor, out OwnerSnapshot a) || !TrySnapshot(wall, out OwnerSnapshot w))
            return;
        if (!a.SameTierPolicy(anchor.baseline) || !w.SameTierPolicy(wall.baseline) ||
            !a.owner || !w.owner || !a.authority || !w.authority || a.suppressed || w.suppressed ||
            !a.hlod || !w.hlod || !a.pageSelected || !w.pageSelected ||
            a.stockEnabled || a.proxyEnabled || w.stockEnabled || w.proxyEnabled)
        {
            Fail("HLOD FAR presentation violated the existing owner contract in " + sample +
                "; CUSTAA05=" + a + "; WALLAA04=" + w);
            return;
        }

        MeshRenderer page = FindPageRenderer();
        if (page == null || !page.enabled)
            return;

        if (++stableFrames < StableFramesRequired)
            return;
        stableFrames = 0;
        if (sample == "B0")
        {
            pageBounds = page.bounds;
            Capture("B0_hlod");
            Write("B0_OWNER; CUSTAA05=" + a + "; WALLAA04=" + w + "; controller=" +
                PortableRuntimeV2SpatialHlodController.GetDiagnosticStatus());
            EvaluateWallOnlyFrustum(pageBounds);
        }
        action();
    }

    private static void CaptureB0AndDisable()
    {
        PortableRuntimeV2SpatialHlodController.SetEditorSessionOptIn(false);
        SetStage("settle-A1", RestoreTimeoutSeconds);
        stableFrames = 0;
        Write("HLOD_OPT_OUT; cycle=1; controller=" + PortableRuntimeV2SpatialHlodController.GetDiagnosticStatus());
    }

    private static void TickRestoredStage(string sample, Action action)
    {
        if (!ValidateFixedControl(out string failure))
        {
            Fail(failure);
            return;
        }

        if (PortableRuntimeV2SpatialHlodController.IsEditorSessionOptedIn)
        {
            Fail("HLOD opt-in remained set during " + sample);
            return;
        }

        MeshRenderer page = FindPageRenderer();
        if (page != null && page.enabled)
            return;

        if (!TrySnapshot(anchor, out OwnerSnapshot a) || !TrySnapshot(wall, out OwnerSnapshot w))
            return;
        if (!a.SameOwnerContract(anchor.baseline) || !w.SameOwnerContract(wall.baseline) || a.hlod || w.hlod ||
            a.pageSelected || w.pageSelected)
            return;

        if (!OwnerPresentationMatchesExpected(a) || !OwnerPresentationMatchesExpected(w) ||
            !OwnerPresentationMatchesTierContract(a) || !OwnerPresentationMatchesTierContract(w))
        {
            Fail("opt-out did not restore the tier owner's expected presentation in " + sample +
                "; CUSTAA05=" + a + "; WALLAA04=" + w);
            return;
        }

        if (++stableFrames < StableFramesRequired)
            return;
        stableFrames = 0;
        action();
    }

    private static void CaptureA1AndEnable()
    {
        Capture("A1_restored");
        OwnerSnapshot a = Snapshot(anchor);
        OwnerSnapshot w = Snapshot(wall);
        Write("A1_OWNER; CUSTAA05=" + a + "; WALLAA04=" + w +
            "; WALLAA04_optOutPresentation=" + DescribeOptOutPresentation(w));
        PortableRuntimeV2SpatialHlodController.SetEditorSessionOptIn(true);
        SetStage("wait-B1", HlodTimeoutSeconds);
        stableFrames = 0;
        Write("HLOD_OPT_IN; cycle=2; fixed pose and WorldTime remain locked");
    }

    private static void CaptureB1AndDisable()
    {
        OwnerSnapshot a = Snapshot(anchor);
        OwnerSnapshot w = Snapshot(wall);
        Capture("B1_hlod");
        Write("B1_OWNER; CUSTAA05=" + a + "; WALLAA04=" + w + "; controller=" +
            PortableRuntimeV2SpatialHlodController.GetDiagnosticStatus());
        PortableRuntimeV2SpatialHlodController.SetEditorSessionOptIn(false);
        SetStage("settle-A2", RestoreTimeoutSeconds);
        stableFrames = 0;
        Write("HLOD_OPT_OUT; cycle=2; controller=" + PortableRuntimeV2SpatialHlodController.GetDiagnosticStatus());
    }

    private static void CaptureA2AndFinish()
    {
        Capture("A2_restored");
        OwnerSnapshot a = Snapshot(anchor);
        OwnerSnapshot w = Snapshot(wall);
        Write("A2_OWNER; CUSTAA05=" + a + "; WALLAA04=" + w +
            "; WALLAA04_optOutPresentation=" + DescribeOptOutPresentation(w));
        Write("RESULT; two opt-in/opt-out cycles restored both pre-HLOD owner snapshots; no save write or WorldTime override; " +
            (frustumCheckDone && frustumCheckValid ? "wall-only frustum diagnostic completed" : "wall-only frustum diagnostic unresolved"));
        SessionState.SetString(ResultKey, "PASS; two HLOD cycles restored original tier-owner state; see " + SessionState.GetString(OutputKey, string.Empty));
        FinishAndExit("complete");
    }

    private static bool ValidateFixedControl(out string failure)
    {
        failure = null;
        if (SceneManager.GetActiveScene().path != GameScenePath)
        {
            failure = "active game scene changed during A/B/A";
            return false;
        }

        DaggerfallUnity dfu = DaggerfallUnity.Instance;
        GameManager gm = GameManager.Instance;
        if (dfu == null || !dfu.IsReady || !dfu.IsPathValidated || dfu.WorldTime == null || gm == null || !gm.IsReady ||
            gm.StreamingWorld == null || !gm.StreamingWorld.IsReady || gm.StreamingWorld.IsInit)
        {
            failure = "gameplay or streaming readiness became invalid during A/B/A";
            return false;
        }

        if (!Mathf.Approximately(Time.timeScale, 0f) || !Application.runInBackground ||
            !string.Equals(dfu.WorldTime.Now.ToSeconds().ToString(System.Globalization.CultureInfo.InvariantCulture), expectedWorldTime, StringComparison.Ordinal))
        {
            failure = "Unity time scale, runInBackground, or saved WorldTime changed during A/B/A";
            return false;
        }

        if (gm.PlayerEntity == null || gm.PlayerObject == null || gm.PlayerGPS == null || gm.MainCamera == null ||
            !gm.PlayerEntity.GodMode || gm.PlayerEntity.Name != CharacterName || gm.PlayerGPS.CurrentMapID != DaggerfallCityMapId)
        {
            failure = "player identity, city, or constant GodMode changed during A/B/A";
            return false;
        }

        StateFingerprint now = CaptureFingerprint(gm, FindCityLocation(), expectedWorldTime);
        if (!SamePoseAndView(readyFingerprint, now))
        {
            failure = "fixed player/camera pose or camera projection changed during A/B/A; expected " + readyFingerprint + "; actual " + now;
            return false;
        }

        return true;
    }

    private static StateFingerprint CaptureFingerprint(GameManager gm, DaggerfallLocation location, string time)
    {
        Camera camera = gm.MainCamera;
        StateFingerprint value = new StateFingerprint();
        value.playerPosition = gm.PlayerObject.transform.position;
        value.playerRotation = gm.PlayerObject.transform.rotation;
        value.cameraPosition = camera.transform.position;
        value.cameraRotation = camera.transform.rotation;
        value.fieldOfView = camera.fieldOfView;
        value.nearClip = camera.nearClipPlane;
        value.farClip = camera.farClipPlane;
        value.cameraId = camera.GetInstanceID();
        value.scenePath = SceneManager.GetActiveScene().path;
        value.mapId = location == null ? -1 : location.Summary.MapID;
        value.worldTime = time;
        return value;
    }

    private static string DescribePose(GameManager gm)
    {
        if (gm == null || gm.PlayerObject == null || gm.MainCamera == null)
            return "player/camera reference missing";
        return "player=" + gm.PlayerObject.transform.position + "/" + gm.PlayerObject.transform.rotation.eulerAngles +
            " expected=" + ExpectedPlayerPosition + "/" + ExpectedPlayerRotation.eulerAngles +
            "; camera=" + gm.MainCamera.transform.position + "/" + gm.MainCamera.transform.rotation.eulerAngles +
            " expected=" + ExpectedCameraPosition + "/" + ExpectedCameraRotation.eulerAngles;
    }

    private static bool SamePoseAndView(StateFingerprint a, StateFingerprint b)
    {
        return a.cameraId == b.cameraId && a.scenePath == b.scenePath && a.mapId == b.mapId &&
            Vector3.Distance(a.playerPosition, b.playerPosition) <= 0.0001f &&
            Quaternion.Angle(a.playerRotation, b.playerRotation) <= 0.001f &&
            Vector3.Distance(a.cameraPosition, b.cameraPosition) <= 0.0001f &&
            Quaternion.Angle(a.cameraRotation, b.cameraRotation) <= 0.001f &&
            Mathf.Abs(a.fieldOfView - b.fieldOfView) <= 0.001f &&
            Mathf.Abs(a.nearClip - b.nearClip) <= 0.001f && Mathf.Abs(a.farClip - b.farClip) <= 0.01f &&
            string.Equals(a.worldTime, b.worldTime, StringComparison.Ordinal);
    }

    private static DaggerfallLocation FindCityLocation()
    {
        DaggerfallLocation[] locations = UnityEngine.Object.FindObjectsOfType<DaggerfallLocation>();
        DaggerfallLocation match = null;
        for (int i = 0; i < locations.Length; i++)
        {
            if (locations[i] == null || locations[i].Summary.MapID != DaggerfallCityMapId)
                continue;
            if (match != null)
                return null;
            match = locations[i];
        }
        return match;
    }

    private static bool TryBindExistingTargets(DaggerfallLocation location, out TargetInfo anchorInfo, out TargetInfo wallInfo)
    {
        anchorInfo = null;
        wallInfo = null;
        Transform anchorRoot;
        Transform wallRoot;
        if (!TryFindUniqueBlockRoot(location.transform, "DaggerfallBlock [CUSTAA05.RMB]", 5, 6, out anchorRoot) ||
            !TryFindUniqueBlockRoot(location.transform, "DaggerfallBlock [WALLAA04.RMB]", 5, 7, out wallRoot))
        {
            LogWaitingOnce("WAITING; exact CUSTAA05/WALLAA04 RMB roots are not uniquely streamed yet");
            return false;
        }
        if ((location.transform.InverseTransformPoint(wallRoot.position) -
            location.transform.InverseTransformPoint(anchorRoot.position) - new Vector3(0f, 0f, RMBLayout.RMBSide)).sqrMagnitude > 0.0004f)
        {
            Fail("WALLAA04 block offset does not match the existing cooked page manifest");
            return false;
        }

        anchorInfo = MakeTargetInfo("CUSTAA05", anchorRoot);
        wallInfo = MakeTargetInfo("WALLAA04", wallRoot);
        if (anchorInfo == null || wallInfo == null || anchorInfo.target == null || wallInfo.target == null)
        {
            anchorInfo = null;
            wallInfo = null;
            LogWaitingOnce("WAITING; existing tier target components have not established both exact sources");
            return false;
        }
        if (!ReadRendererRefs(anchorInfo) || !ReadRendererRefs(wallInfo))
        {
            int framesSinceConfiguration = configuredFrame < 0 ? int.MaxValue : Time.frameCount - configuredFrame;
            if (framesSinceConfiguration <= 180)
            {
                LogWaitingOnce("WAITING; tier-owner source renderer/mesh references are still initializing");
                return false;
            }

            Fail("existing tier target renderer references remained incomplete after the 180-frame startup window; frames=" +
                framesSinceConfiguration + "; CUSTAA05=" + DescribeTargetRefs(anchorInfo) +
                "; WALLAA04=" + DescribeTargetRefs(wallInfo));
            return false;
        }

        return true;
    }

    private static void LogWaitingOnce(string message)
    {
        if (string.Equals(lastWaitingMessage, message, StringComparison.Ordinal))
            return;
        lastWaitingMessage = message;
        Write(message);
    }

    private static string DescribeTargetRefs(TargetInfo info)
    {
        if (info == null || info.target == null)
            return "target missing";
        try
        {
            MeshRenderer stock = GetField(info.target, "sourceRenderer") as MeshRenderer;
            MeshRenderer proxy = GetField(info.target, "farProxyRenderer") as MeshRenderer;
            MeshFilter filter = GetField(info.target, "sourceFilter") as MeshFilter;
            Mesh farMesh = GetField(info.target, "farProxyMesh") as Mesh;
            return "target=" + info.target.GetInstanceID() + ";stock=" + (stock == null ? "missing" : stock.GetInstanceID().ToString()) +
                ";sourceFilter=" + (filter == null ? "missing" : filter.GetInstanceID().ToString()) +
                ";sourceMesh=" + (filter == null || filter.sharedMesh == null ? "missing" : filter.sharedMesh.GetInstanceID().ToString()) +
                ";proxy=" + (proxy == null ? "missing" : proxy.GetInstanceID().ToString()) +
                ";farMesh=" + (farMesh == null ? "missing" : farMesh.GetInstanceID().ToString());
        }
        catch (Exception ex)
        {
            return "target=" + info.target.GetInstanceID() + ";readError=" + ex.Message;
        }
    }

    private static TargetInfo MakeTargetInfo(string label, Transform root)
    {
        Transform models = root.Find("Models");
        Transform combined = models != null ? models.Find("CombinedModels") : null;
        if (combined == null)
            return null;
        TargetInfo info = new TargetInfo();
        info.label = label;
        info.blockRoot = root;
        info.target = combined.GetComponent<PortableRuntimeV2StockCombinedModelsTierTarget>();
        return info;
    }

    private static bool ReadRendererRefs(TargetInfo info)
    {
        info.stockRenderer = GetField(info.target, "sourceRenderer") as MeshRenderer;
        info.proxyRenderer = GetField(info.target, "farProxyRenderer") as MeshRenderer;
        object sourceFilter = GetField(info.target, "sourceFilter");
        MeshFilter sourceMeshFilter = sourceFilter as MeshFilter;
        if (sourceMeshFilter != null)
            info.pageMesh = sourceMeshFilter.sharedMesh;
        return info.stockRenderer != null && info.pageMesh != null;
    }

    private static bool TryFindUniqueBlockRoot(Transform location, string name, int gridX, int gridZ, out Transform blockRoot)
    {
        blockRoot = null;
        Transform[] children = location.GetComponentsInChildren<Transform>(true);
        Vector3 expected = new Vector3(gridX * RMBLayout.RMBSide, 0f, gridZ * RMBLayout.RMBSide);
        int count = 0;
        for (int i = 0; i < children.Length; i++)
        {
            Transform candidate = children[i];
            if (candidate == null || !candidate.gameObject.activeInHierarchy || candidate.name != name)
                continue;
            Vector3 local = location.InverseTransformPoint(candidate.position);
            if (new Vector2(local.x - expected.x, local.z - expected.z).sqrMagnitude > 0.0025f)
                continue;
            blockRoot = candidate;
            count++;
        }
        if (count == 1)
            return true;
        blockRoot = null;
        return false;
    }

    private static bool TrySnapshot(TargetInfo info, out OwnerSnapshot snapshot)
    {
        snapshot = default(OwnerSnapshot);
        if (info == null || info.target == null || info.stockRenderer == null)
            return false;
        try
        {
            snapshot.targetId = info.target.GetInstanceID();
            snapshot.stockRendererId = info.stockRenderer.GetInstanceID();
            snapshot.proxyRendererId = info.proxyRenderer == null ? 0 : info.proxyRenderer.GetInstanceID();
            MeshFilter sourceFilter = GetField(info.target, "sourceFilter") as MeshFilter;
            Mesh farMesh = GetField(info.target, "farProxyMesh") as Mesh;
            snapshot.sourceMeshId = sourceFilter == null || sourceFilter.sharedMesh == null ? 0 : sourceFilter.sharedMesh.GetInstanceID();
            snapshot.farMeshId = farMesh == null ? 0 : farMesh.GetInstanceID();
            snapshot.owner = ReadBool(info.target, "hasOwnership");
            snapshot.authority = ReadBool(info.target, "ownsRendererAuthority");
            snapshot.suppressed = ReadBool(info.target, "visibilitySuppressed");
            object tier = GetField(info.target, "requestedTier");
            snapshot.tier = tier == null ? "null" : tier.ToString();
            snapshot.hlod = ReadBool(info.target, "spatialHlodOverrideActive");
            snapshot.pageSelected = ReadBool(info.target, "spatialHlodPageSelected");
            snapshot.stockEnabled = info.stockRenderer.enabled;
            snapshot.proxyEnabled = info.proxyRenderer != null && info.proxyRenderer.enabled;
            snapshot.expectedStockEnabled = ReadBool(info.target, "expectedSourceEnabled");
            snapshot.expectedProxyEnabled = ReadBool(info.target, "expectedFarEnabled");
            return true;
        }
        catch (Exception ex)
        {
            Fail("could not read existing tier-owner state: " + ex.Message);
            return false;
        }
    }

    private static OwnerSnapshot Snapshot(TargetInfo info)
    {
        OwnerSnapshot value;
        TrySnapshot(info, out value);
        return value;
    }

    private static bool OwnerPresentationMatchesExpected(OwnerSnapshot value)
    {
        return value.stockEnabled == value.expectedStockEnabled && value.proxyEnabled == value.expectedProxyEnabled;
    }

    private static bool OwnerPresentationMatchesTierContract(OwnerSnapshot value)
    {
        if (value.suppressed)
            return !value.stockEnabled && !value.proxyEnabled;

        bool farProxySelected = string.Equals(value.tier, "Far", StringComparison.OrdinalIgnoreCase) &&
            value.proxyRendererId != 0 && value.farMeshId != 0;
        if (farProxySelected)
            return !value.stockEnabled && value.proxyEnabled;

        return value.stockEnabled && !value.proxyEnabled;
    }

    private static string DescribeOptOutPresentation(OwnerSnapshot value)
    {
        if (value.stockEnabled && !value.proxyEnabled)
            return "stock-only presentation restored; visibilitySuppressed=" + value.suppressed;
        if (!value.stockEnabled && value.proxyEnabled)
            return "FarProxy-only presentation restored; visibilitySuppressed=" + value.suppressed;
        if (!value.stockEnabled && !value.proxyEnabled && value.suppressed)
            return "off/off is expected while visibilitySuppressed=true";
        if (!value.stockEnabled && !value.proxyEnabled)
            return "off/off remains unexplained while visibilitySuppressed=false; tier=" + value.tier;
        return "stock and FarProxy are both enabled; visibilitySuppressed=" + value.suppressed;
    }

    private static object GetField(PortableRuntimeV2StockCombinedModelsTierTarget target, string fieldName)
    {
        if (!TargetFields.TryGetValue(fieldName, out FieldInfo field))
        {
            field = typeof(PortableRuntimeV2StockCombinedModelsTierTarget).GetField(
                fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
            TargetFields[fieldName] = field;
        }
        if (field == null)
            throw new MissingFieldException(typeof(PortableRuntimeV2StockCombinedModelsTierTarget).FullName, fieldName);
        return field.GetValue(target);
    }

    private static bool ReadBool(PortableRuntimeV2StockCombinedModelsTierTarget target, string fieldName)
    {
        object value = GetField(target, fieldName);
        if (!(value is bool))
            throw new InvalidOperationException("Tier-owner field is not Boolean: " + fieldName);
        return (bool)value;
    }

    private static void Capture(string name)
    {
        if (!ValidateFixedControl(out string failure))
            throw new InvalidOperationException("capture invalidated: " + failure);

        GameManager gm = GameManager.Instance;
        Camera camera = gm.MainCamera;
        string output = SessionState.GetString(OutputKey, string.Empty);
        if (string.IsNullOrEmpty(output))
            throw new InvalidOperationException("output directory was lost across Editor reload");

        RenderTexture target = new RenderTexture(CaptureWidth, CaptureHeight, 24, RenderTextureFormat.ARGB32);
        target.name = "CityHlodBackgroundCapture";
        Texture2D pixels = new Texture2D(CaptureWidth, CaptureHeight, TextureFormat.RGB24, false);
        RenderTexture previousTarget = camera.targetTexture;
        RenderTexture previousActive = RenderTexture.active;
        float previousAspect = camera.aspect;
        try
        {
            if (!target.Create())
                throw new InvalidOperationException("Camera RenderTexture could not be created.");
            camera.targetTexture = target;
            camera.aspect = (float)CaptureWidth / CaptureHeight;
            camera.Render();
            RenderTexture.active = target;
            pixels.ReadPixels(new Rect(0, 0, CaptureWidth, CaptureHeight), 0, 0, false);
            pixels.Apply(false, false);
            string path = Path.Combine(output, name + ".png");
            File.WriteAllBytes(path, pixels.EncodeToPNG());
            Write("CAPTURE; name=" + name + "; path=" + path + "; source=named camera.Render to 640x480 RT; no ScreenCapture/composited API");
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

    private static MeshRenderer FindPageRenderer()
    {
        if (anchor == null || anchor.blockRoot == null)
            return null;
        MeshRenderer[] renderers = anchor.blockRoot.GetComponentsInChildren<MeshRenderer>(true);
        MeshRenderer found = null;
        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] == null || renderers[i].gameObject.name != PageObjectName)
                continue;
            if (found != null)
                return null;
            found = renderers[i];
        }
        return found;
    }

    private static void EvaluateWallOnlyFrustum(Bounds livePageBounds)
    {
        if (frustumCheckDone)
            return;
        frustumCheckDone = true;
        GameManager gm = GameManager.Instance;
        Camera camera = gm == null ? null : gm.MainCamera;
        if (camera == null || anchor.stockRenderer == null || wall.stockRenderer == null)
        {
            Write("FRUSTUM; INVALID; camera or source renderer missing");
            return;
        }

        Bounds anchorWorldBounds = anchorBounds;
        Bounds wallWorldBounds = wallBounds;
        Plane[] directPlanes = GeometryUtility.CalculateFrustumPlanes(camera);
        Plane[] matrixPlanes = GeometryUtility.CalculateFrustumPlanes(camera.projectionMatrix * camera.worldToCameraMatrix);
        bool directAnchor = GeometryUtility.TestPlanesAABB(directPlanes, anchorWorldBounds);
        bool matrixAnchor = GeometryUtility.TestPlanesAABB(matrixPlanes, anchorWorldBounds);
        bool directWall = GeometryUtility.TestPlanesAABB(directPlanes, wallWorldBounds);
        bool matrixWall = GeometryUtility.TestPlanesAABB(matrixPlanes, wallWorldBounds);
        bool directPage = GeometryUtility.TestPlanesAABB(directPlanes, livePageBounds);
        bool matrixPage = GeometryUtility.TestPlanesAABB(matrixPlanes, livePageBounds);
        if (directAnchor != matrixAnchor || directWall != matrixWall || directPage != matrixPage)
        {
            Write("FRUSTUM; INVALID; actual-camera cross-check disagreed between camera and reconstructed matrices");
            return;
        }

        frustumCheckValid = true;

        Write("FRUSTUM_ACTUAL; anchor=" + directAnchor + "; wall=" + directWall + "; page=" + directPage +
            "; pageBounds=" + livePageBounds + "; wallBounds=" + wallWorldBounds + "; anchorBounds=" + anchorWorldBounds);

        Vector3 viewPosition = camera.transform.position;
        Quaternion viewRotation = Quaternion.LookRotation(wallWorldBounds.center - viewPosition, Vector3.up);
        Matrix4x4 view = Matrix4x4.Scale(new Vector3(1f, 1f, -1f)) *
            Matrix4x4.TRS(viewPosition, viewRotation, Vector3.one).inverse;
        float[] fovs = { 60f, 45f, 35f, 25f, 18f, 12f, 8f, 5f };
        bool isolatedCandidate = false;
        for (int i = 0; i < fovs.Length; i++)
        {
            Matrix4x4 projection = Matrix4x4.Perspective(fovs[i], (float)CaptureWidth / CaptureHeight,
                camera.nearClipPlane, camera.farClipPlane);
            Plane[] planes = GeometryUtility.CalculateFrustumPlanes(projection * view);
            bool anchorVisible = GeometryUtility.TestPlanesAABB(planes, anchorWorldBounds);
            bool wallVisible = GeometryUtility.TestPlanesAABB(planes, wallWorldBounds);
            bool pageVisible = GeometryUtility.TestPlanesAABB(planes, livePageBounds);
            bool wallOnlyPageSubmission = wallVisible && !anchorVisible && pageVisible;
            isolatedCandidate |= wallOnlyPageSubmission;
            Write("FRUSTUM_VIRTUAL; lookAt=WALLAA04.bounds.center; fov=" + fovs[i].ToString("F0") +
                "; wall=" + wallVisible + "; anchor=" + anchorVisible + "; sharedPage=" + pageVisible +
                "; wallOnlyPageSubmission=" + wallOnlyPageSubmission);
        }

        Write("FRUSTUM_RESULT; " + (isolatedCandidate
            ? "wall-only candidate intersects shared page while excluding CUSTAA05; structural excess submission confirmed, GPU/draw cost unmeasured"
            : "no wall-only candidate found in bounded FOV sweep; GPU/draw cost unmeasured"));
    }

    private static void SetStage(string stage, double timeoutSeconds)
    {
        SessionState.SetString(StageKey, stage);
        SessionState.SetString(Prefix + "DeadlineUtc", DateTime.UtcNow.AddSeconds(timeoutSeconds).ToString("o", System.Globalization.CultureInfo.InvariantCulture));
        deadline = EditorApplication.timeSinceStartup + timeoutSeconds;
    }

    private static void OnPlayModeStateChanged(PlayModeStateChange state)
    {
        if (!SessionState.GetBool(ActiveKey, false))
            return;

        if (state == PlayModeStateChange.ExitingPlayMode)
        {
            string stage = SessionState.GetString(StageKey, string.Empty);
            if (stage != "complete" && stage != "failed" && stage != "aborted")
            {
                Write("INVALID; Play Mode stopped externally at stage=" + stage);
                DisableHlodAndRestoreTime();
                SessionState.SetString(StageKey, "aborted");
                SessionState.SetString(ResultKey, "INVALID; Play Mode stopped externally");
            }
        }
        else if (state == PlayModeStateChange.EnteredEditMode)
        {
            RestoreRunInBackground();
            SessionState.SetBool(ActiveKey, false);
            if (listeningForSave)
            {
                SaveLoadManager.OnLoad -= OnSaveLoaded;
                listeningForSave = false;
            }
            if (listeningForScene)
            {
                SceneManager.sceneLoaded -= OnSceneLoaded;
                listeningForScene = false;
            }
            Write("EDITOR_IDLE; runInBackground restored=" + Application.runInBackground +
                "; result=" + SessionState.GetString(ResultKey, "unknown"));
        }
    }

    private static void OnBeforeAssemblyReload()
    {
        if (!SessionState.GetBool(ActiveKey, false) || !Application.isPlaying)
            return;
        Write("INVALID; assembly/domain reload requested during Play; disabling HLOD before reload");
        DisableHlodAndRestoreTime();
        SessionState.SetString(StageKey, "failed");
        SessionState.SetString(ResultKey, "INVALID; assembly/domain reload during Play");
        EditorApplication.ExitPlaymode();
    }

    private static void OnLogMessage(string condition, string stackTrace, LogType type)
    {
        if (!SessionState.GetBool(ActiveKey, false) || !Application.isPlaying || failureInProgress)
            return;
        if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
            Fail("new Unity Console " + type + ": " + condition + (string.IsNullOrEmpty(stackTrace) ? string.Empty : " | " + stackTrace));
    }

    private static void Fail(string reason)
    {
        if (failureInProgress)
            return;
        failureInProgress = true;
        SessionState.SetString(StageKey, "failed");
        SessionState.SetString(ResultKey, "FAIL; " + reason);
        Write("FAIL; " + reason);
        DisableHlodAndRestoreTime();
        if (Application.isPlaying)
            EditorApplication.ExitPlaymode();
        else
        {
            RestoreRunInBackground();
            SessionState.SetBool(ActiveKey, false);
        }
    }

    private static void FinishAndExit(string finalStage)
    {
        SessionState.SetString(StageKey, finalStage);
        DisableHlodAndRestoreTime();
        if (Application.isPlaying)
            EditorApplication.ExitPlaymode();
    }

    private static void DisableHlodAndRestoreTime()
    {
        if (Application.isPlaying)
        {
            try
            {
                PortableRuntimeV2SpatialHlodController.SetEditorSessionOptIn(false);
                Write("RESTORE; HLOD opt-in=" + PortableRuntimeV2SpatialHlodController.IsEditorSessionOptedIn +
                    "; controller=" + PortableRuntimeV2SpatialHlodController.GetDiagnosticStatus());
            }
            catch (Exception ex)
            {
                Write("RESTORE_WARNING; HLOD opt-out threw: " + ex);
            }
        }
        else
        {
            SessionState.SetBool(HlodSessionStateKey, false);
        }

        if (SessionState.GetBool(TimeScaleSavedKey, false))
        {
            Time.timeScale = SessionState.GetFloat(TimeScaleValueKey, 1f);
            SessionState.SetBool(TimeScaleSavedKey, false);
        }
    }

    private static void RestoreRunInBackground()
    {
        if (!SessionState.GetBool(BackgroundSavedKey, false))
            return;
        Application.runInBackground = SessionState.GetBool(BackgroundValueKey, false);
        SessionState.SetBool(BackgroundSavedKey, false);
    }

    private static void Write(string message)
    {
        string line = DateTime.UtcNow.ToString("o", System.Globalization.CultureInfo.InvariantCulture) + " " + message;
        try
        {
            string output = SessionState.GetString(OutputKey, string.Empty);
            if (!string.IsNullOrEmpty(output))
                File.AppendAllText(Path.Combine(output, "qualification.log"), line + Environment.NewLine, Encoding.UTF8);
        }
        catch (Exception ex)
        {
            Debug.LogWarning("[City HLOD background] Could not append external run log: " + ex.Message);
        }
        Debug.Log("[City HLOD background] " + message);
    }
}
