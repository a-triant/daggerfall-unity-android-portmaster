using System;
using System.Collections.Generic;
using System.Linq;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Serialization;
using DaggerfallWorkshop.Game.Utility;
using DaggerfallWorkshop.Game.Utility.ModSupport;
using DaggerfallWorkshop.PortableRuntimeV2;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

[InitializeOnLoad]
internal static class CodexStartAndLoadLatestSave
{
    
    private const string BenchmarkMenuPath = "Daggerfall Tools/Portable Runtime V2/Start Play and Load Solid-Wall Benchmark Save";
    private const string AwayBenchmarkMenuPath = "Daggerfall Tools/Portable Runtime V2/Start Play and Load Away Benchmark Save";
    private const string SolidWallPcConfigurationMenuPath = "Daggerfall Tools/Portable Runtime V2/Start Play and Load Solid-Wall Benchmark Save using Windows PC Configuration";
    private const string AwayPcConfigurationMenuPath = "Daggerfall Tools/Portable Runtime V2/Start Play and Load Away Benchmark Save using Windows PC Configuration";
    private const string InsideeAttributionMenuPath = "Daggerfall Tools/Portable Runtime V2/Start Play and Load Wayrest insidee Enemy Attribution Save";
    internal const string OpenCityMenuPath = "Daggerfall Tools/Portable Runtime V2/Start Play and Load city_inside Open-City Control Save";
    internal const string LamppControlMenuPath = "Daggerfall Tools/Portable Runtime V2/Start Play and Load lampp Exact-Lamp Control Save";
    private const string CityLightNightClockMenuPath = "Daggerfall Tools/Portable Runtime V2/City Lights A-B/Set city_inside Night Clock and Rebase Control";
    private const string CityLightCandidateMenuPath = "Daggerfall Tools/Portable Runtime V2/City Lights A-B/Enable Duplicate-Work Candidate";
    private const string CityLightBaselineMenuPath = "Daggerfall Tools/Portable Runtime V2/City Lights A-B/Restore Duplicate-Work BASELINE";
    private const string NightCityLightControlMenuPath = "Daggerfall Tools/Portable Runtime V2/Start Play and Load night City-Light Control Save";
    private const string AngleLightingControlMenuPath = "Daggerfall Tools/Portable Runtime V2/Start Play and Load angle Lighting Control Save";
    private const string FlickkLightingControlMenuPath = "Daggerfall Tools/Portable Runtime V2/Start Play and Load flickk Lighting Control Save";
    private const string BenchmarkModeKey = Prefix + "BenchmarkMode";
    private const string SelectionModeKey = Prefix + "SelectionMode";
    private const string PcConfigurationModeKey = Prefix + "PcConfigurationMode";
    private const string BenchmarkSaveName = "ц";
    private const string BenchmarkCharacterName = "Helseth S'tham";
    private const string AwayBenchmarkSaveName = "away";
    private const string AwayBenchmarkSelectionMode = "away-benchmark";
    private const string InsideeAttributionSaveName = "insidee";
    private const string InsideeAttributionCharacterName = "Helseth S'tham";
    internal const string OpenCitySaveName = "city_inside";
    internal const string OpenCityCharacterName = "Helseth S'tham";
    internal const string LamppSaveName = "lampp";
    internal const string LamppCharacterName = "Helseth S'tham";
    private const string LamppControlSelectionMode = "lampp-exact-lamp-control";
    private const string NightCityLightControlSelectionMode = "night-city-light-control";
    private const string NightCityLightControlSaveName = "night";
    private const string AngleLightingSaveName = "angle";
    private const string FlickkLightingSaveName = "flickk";
    private const string LightingControlCharacterName = "Helseth S'tham";
    private const string AngleLightingSelectionMode = "angle-lighting-control";
    private const string FlickkLightingSelectionMode = "flickk-lighting-control";
    internal const int OpenCityStableFramesRequired = 120;
    private const int OpenCityPoseSettleTimeoutFrames = 180;
private const string MenuPath = "Daggerfall Tools/Portable Runtime V2/Start Play and Load Latest Save";
    private const string Prefix = "Codex.DFU.LoadLatest.";
    internal const string ExpectedSaveNamePreferenceKey = Prefix + "ExpectedSaveName";
    internal const string ExpectedCharacterPreferenceKey = Prefix + "ExpectedCharacter";
    internal const string ExpectedSaveKeyPreferenceKey = Prefix + "ExpectedSaveKey";
    internal const string SaveKeyPreferenceKey = Prefix + "SaveKey";
    internal const string SaveNamePreferenceKey = Prefix + "SaveName";
    internal const string CharacterPreferenceKey = Prefix + "Character";
    internal const string OpenCityOriginalTimeScaleKey = Prefix + "OpenCityOriginalTimeScale";
    internal const string OpenCityTimeScaleSetKey = Prefix + "OpenCityTimeScaleSet";
    internal const string OpenCityWorldTimeCaptureKey = Prefix + "OpenCityWorldTimeCapture";
    private const string PendingKey = Prefix + "Pending";
    private const string StageKey = Prefix + "Stage";
    private const string ResultKey = Prefix + "Result";
    private const string SaveKey = Prefix + "SaveKey";
    private const string SaveNameKey = Prefix + "SaveName";
    private const string CharacterKey = Prefix + "Character";
    private const string RealTimeKey = Prefix + "RealTime";
    private const string ConfiguredFrameKey = Prefix + "ConfiguredFrame";
    private const string LatestHouseOriginalWorldTimeScaleKey = Prefix + "LatestHouseOriginalWorldTimeScale";
    private const string LatestHouseWorldTimeScaleSetKey = Prefix + "LatestHouseWorldTimeScaleSet";
    internal const string OriginalAutoCaptureSuppressionKey = Prefix + "OriginalAutoCaptureSuppression";
    private const string AutoCaptureSuppressionSetKey = Prefix + "AutoCaptureSuppressionSet";
    private const string AwayBenchmarkMatchCountKey = Prefix + "AwayBenchmarkMatchCount";
    private const int AttributionStableFramesRequired = 120;
    private const int SolidWallStableFramesRequired = 120;
    private const string SolidWallEnteredPlayModeKey = Prefix + "SolidWallEnteredPlayMode";

    private const string WaitingForStartup = "waiting-for-startup";
    private const string LoadingGameplay = "loading-gameplay";
    private const string Configured = "configured";

    private static double deadline;
    private static int lastAttributionReadyFrame = -1;
    private static int attributionStableFrames;
    private static int lastOpenCityReadyFrame = -1;
    private static int openCityStableFrames;
    private static Vector3 lastAttributionPlayerPosition;
    private static Quaternion lastAttributionPlayerRotation;
    private static Vector3 lastAttributionCameraPosition;
    private static Quaternion lastAttributionCameraRotation;
    private static int lastAttributionMapPixelX;
    private static int lastAttributionMapPixelY;
    private static bool wayrestAttributionWaitingForOwnerPose;
    private static Vector3 lastOpenCityPlayerPosition;
    private static Quaternion lastOpenCityPlayerRotation;
    private static Vector3 lastOpenCityCameraPosition;
    private static Quaternion lastOpenCityCameraRotation;
    private static int lastOpenCityMapPixelX;
    private static int lastOpenCityMapPixelY;
    private static int lastSolidWallReadyFrame = -1;
    private static int solidWallStableFrames;
    private static Vector3 lastSolidWallPlayerPosition;
    private static Quaternion lastSolidWallPlayerRotation;
    private static Vector3 lastSolidWallCameraPosition;
    private static Quaternion lastSolidWallCameraRotation;
    private static int lastSolidWallMapPixelX;
    private static int lastSolidWallMapPixelY;
    private static string lastSolidWallTargetEvidence;
    private static string lastSolidWallActorComposition;
    private static int openCityFrozenYear;
    private static int openCityFrozenMonth;
    private static int openCityFrozenDay;
    private static int openCityFrozenHour;
    private static int openCityFrozenMinute;
    private static float openCityFrozenSecond;
    private static int lastLamppReadyFrame = -1;
    private static int lamppStableFrames;
    private static Vector3 lastLamppPlayerPosition;
    private static Quaternion lastLamppPlayerRotation;
    private static Vector3 lastLamppCameraPosition;
    private static Quaternion lastLamppCameraRotation;
    private static int lastLamppMapPixelX;
    private static int lastLamppMapPixelY;

    internal struct SaveCandidate
    {
        internal int Key;
        internal string SaveName;
        internal string CharacterName;
        internal long RealTimeTicks;
    }

    internal static bool TrySelectNewestNamedSave(
        SaveCandidate[] candidates,
        string saveName,
        out SaveCandidate selected,
        out int matchCount,
        out string error)
    {
        selected = default(SaveCandidate);
        matchCount = 0;
        error = null;
        if (candidates == null || string.IsNullOrEmpty(saveName))
        {
            error = "save candidates or exact save name are unavailable";
            return false;
        }

        long newestTicks = long.MinValue;
        int newestMatches = 0;
        for (int i = 0; i < candidates.Length; i++)
        {
            SaveCandidate candidate = candidates[i];
            if (!string.Equals(candidate.SaveName, saveName, StringComparison.Ordinal))
                continue;

            matchCount++;
            if (candidate.Key < 0 || string.IsNullOrEmpty(candidate.CharacterName) || candidate.RealTimeTicks <= 0)
            {
                error = "matching save metadata is incomplete: key=" + candidate.Key +
                    "; character=" + (candidate.CharacterName ?? "<null>") +
                    "; realTimeTicks=" + candidate.RealTimeTicks;
                return false;
            }

            if (candidate.RealTimeTicks > newestTicks)
            {
                newestTicks = candidate.RealTimeTicks;
                selected = candidate;
                newestMatches = 1;
            }
            else if (candidate.RealTimeTicks == newestTicks)
            {
                newestMatches++;
            }
        }

        if (matchCount == 0)
        {
            error = "no save has exact saveName=" + saveName;
            return false;
        }

        if (newestMatches != 1)
        {
            error = "newest exact-name save is ambiguous; matches=" + matchCount +
                "; tiedNewest=" + newestMatches + "; realTimeTicks=" + newestTicks;
            return false;
        }

        return true;
    }

    [MenuItem(AngleLightingControlMenuPath)]
    private static void StartPlayModeAndLoadAngleLightingControlSave()
    {
        StartPlayModeAndLoadLightingControlSave(AngleLightingControlMenuPath, AngleLightingSelectionMode);
    }

    [MenuItem(FlickkLightingControlMenuPath)]
    private static void StartPlayModeAndLoadFlickkLightingControlSave()
    {
        StartPlayModeAndLoadLightingControlSave(FlickkLightingControlMenuPath, FlickkLightingSelectionMode);
    }

    private static void StartPlayModeAndLoadLightingControlSave(string menuPath, string selectionMode)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogError("[Codex Load Latest] Stop Play Mode before starting " + menuPath + ".");
            return;
        }

        SessionState.SetBool(PendingKey, true);
        SessionState.SetBool(BenchmarkModeKey, false);
        SessionState.SetString(SelectionModeKey, selectionMode);
        SessionState.SetString(StageKey, WaitingForStartup);
        SessionState.SetString(ResultKey, "Waiting for validated " + selectionMode + " startup.");
        SessionState.SetInt(SaveKey, -1);
        deadline = 0;
        EditorApplication.EnterPlaymode();
    }

    [MenuItem(AngleLightingControlMenuPath, true)]
    private static bool ValidateStartPlayModeAndLoadAngleLightingControlSave()
    {
        return !EditorApplication.isPlayingOrWillChangePlaymode;
    }

    [MenuItem(FlickkLightingControlMenuPath, true)]
    private static bool ValidateStartPlayModeAndLoadFlickkLightingControlSave()
    {
        return !EditorApplication.isPlayingOrWillChangePlaymode;
    }

    static CodexStartAndLoadLatestSave()
    {
        EditorApplication.update += Update;
        EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
    }

[MenuItem(MenuPath)]
private static void StartPlayModeAndLoadLatestSave()
{
    if (EditorApplication.isPlayingOrWillChangePlaymode)
    {
        Debug.LogError("[Codex Load Latest] Stop Play Mode before starting a new latest-save run.");
        return;
    }

    SessionState.SetBool(PendingKey, true);
    SessionState.SetBool(BenchmarkModeKey, false);
    SessionState.SetString(SelectionModeKey, "latest");
    SessionState.SetString(StageKey, WaitingForStartup);
    SessionState.SetString(ResultKey, "Waiting for validated startup.");
    SessionState.SetInt(SaveKey, -1);
    deadline = 0;
    EditorApplication.EnterPlaymode();
}

[MenuItem(AwayBenchmarkMenuPath)]
private static void StartPlayModeAndLoadAwayBenchmarkSave()
{
    StartPlayModeAndLoadAwayBenchmarkSave(false);
}

[MenuItem(AwayPcConfigurationMenuPath)]
private static void StartPlayModeAndLoadAwayBenchmarkSaveUsingPcConfiguration()
{
    StartPlayModeAndLoadAwayBenchmarkSave(true);
}

private static void StartPlayModeAndLoadAwayBenchmarkSave(bool usePcConfiguration)
{
    if (EditorApplication.isPlayingOrWillChangePlaymode)
    {
        Debug.LogError("[Codex Load Latest] Stop Play Mode before starting an away benchmark-save run.");
        return;
    }

    if (usePcConfiguration &&
        (DaggerfallUnity.Settings == null || !DaggerfallUnity.Settings.UniversalRmbApplyInEditor))
    {
        Debug.LogError("[Codex Load Latest] Windows Editor ApplyInEditor must be enabled in SettingsManager before this run.");
        return;
    }

    PortableRuntimeV2UniversalRmbRuntimePackage.SetRuntimeOptIn(false);
    PortableRuntimeV2UniversalRmbRuntimePackage.EditorBenchmarkTargetProvisioningEnabled = false;
    SessionState.SetBool(PendingKey, true);
    SessionState.SetBool(BenchmarkModeKey, false);
    SessionState.SetBool("Codex.DFU.LoadLatest.SolidWallHybridOptIn", false);
    SessionState.SetBool(PcConfigurationModeKey, usePcConfiguration);
    SessionState.SetString(SelectionModeKey, AwayBenchmarkSelectionMode);
    SessionState.SetString(StageKey, WaitingForStartup);
    SessionState.SetString(ResultKey, usePcConfiguration
        ? "Waiting for validated exact-name away save startup through Windows PC configuration."
        : "Waiting for validated exact-name away save startup.");
    SessionState.SetInt(SaveKey, -1);
    SessionState.SetInt(AwayBenchmarkMatchCountKey, -1);
    deadline = 0;
    EditorApplication.EnterPlaymode();
}

    [MenuItem("Daggerfall Tools/Portable Runtime V2/Start Play and Load Nature Visual-Control Save")]
    private static void StartPlayModeAndLoadNatureVisualControlSave()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogError("[Codex Load Latest] Stop Play Mode before starting a nature-control run.");
            return;
        }

        SessionState.SetBool(PendingKey, true);
        SessionState.SetBool(BenchmarkModeKey, false);
        SessionState.SetString(SelectionModeKey, "nature-control");
        SessionState.SetString(StageKey, WaitingForStartup);
        SessionState.SetString(ResultKey, "Waiting for validated nature-control startup.");
        SessionState.SetInt(SaveKey, -1);
        deadline = 0;
        EditorApplication.EnterPlaymode();
    }

[MenuItem(BenchmarkMenuPath)]
private static void StartPlayModeAndLoadSolidWallBenchmarkSave()
{
    PortableRuntimeV2UniversalRmbRuntimePackage.EditorBenchmarkTargetProvisioningEnabled = false;
    StartPlayModeAndLoadSolidWallBenchmarkSave(false, false);
}

[MenuItem(SolidWallPcConfigurationMenuPath)]
private static void StartPlayModeAndLoadSolidWallBenchmarkSaveUsingPcConfiguration()
{
    StartPlayModeAndLoadSolidWallBenchmarkSave(false, true);
}

[MenuItem(InsideeAttributionMenuPath)]
    private static void StartPlayModeAndLoadWayrestInsideeAttributionSave()
{
    if (EditorApplication.isPlayingOrWillChangePlaymode)
    {
        Debug.LogError("[Codex Load Latest] Stop Play Mode before starting a Wayrest insidee attribution run.");
        return;
    }

    SessionState.SetBool(PendingKey, true);
    SessionState.SetBool(BenchmarkModeKey, false);
    SessionState.SetBool(
        OriginalAutoCaptureSuppressionKey,
        PortableRuntimeV2FrameWorkDiagnostics.AutomaticCaptureSuppressed);
    SessionState.SetBool(AutoCaptureSuppressionSetKey, false);
    lastAttributionReadyFrame = -1;
    attributionStableFrames = 0;
    wayrestAttributionWaitingForOwnerPose = false;
    SessionState.SetString(SelectionModeKey, "wayrest-insidee-attribution");
    SessionState.SetString(StageKey, WaitingForStartup);
    SessionState.SetString(ResultKey, "Waiting for validated Wayrest attribution startup.");
    SessionState.SetInt(SaveKey, -1);
    deadline = 0;
        EditorApplication.EnterPlaymode();
    }

    [MenuItem(OpenCityMenuPath)]
    private static void StartPlayModeAndLoadOpenCityControlSave()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogError("[Codex Load Latest] Stop Play Mode before starting a city_inside control run.");
            return;
        }

        SessionState.SetBool(PendingKey, true);
        SessionState.SetBool(BenchmarkModeKey, false);
        SessionState.SetBool(
            OriginalAutoCaptureSuppressionKey,
            PortableRuntimeV2FrameWorkDiagnostics.AutomaticCaptureSuppressed);
        SessionState.SetBool(AutoCaptureSuppressionSetKey, false);
        SessionState.SetString(SelectionModeKey, "city-inside-open-city");
        SessionState.SetString(StageKey, WaitingForStartup);
        SessionState.SetString(ResultKey, "Waiting for validated city_inside startup.");
        SessionState.SetInt(SaveKey, -1);
        SessionState.SetBool(OpenCityTimeScaleSetKey, false);
        SessionState.SetString(OpenCityWorldTimeCaptureKey, string.Empty);
        lastOpenCityReadyFrame = -1;
        openCityStableFrames = 0;
        deadline = 0;
        EditorApplication.EnterPlaymode();
    }

    [MenuItem(CityLightNightClockMenuPath)]
    private static void SetCityInsideNightClockForLightingAB()
    {
        DaggerfallUnity dfu;
        if (!TryGetReadyCityInsideLightingControl(out dfu))
        {
            Debug.LogWarning("CITY LIGHT CLOCK NOT CHANGED: qualified city_inside control is not READY.");
            return;
        }
        string gameViewFailure;
        if (!HasFocusedFixed640x480GameView(out gameViewFailure))
        {
            Debug.LogWarning("CITY LIGHT CLOCK NOT CHANGED: " + gameViewFailure + "; Screen reports " +
                Screen.width + "x" + Screen.height + "; " + DescribeEditorGameViews());
            return;
        }

        var now = dfu.WorldTime.Now;
        now.Hour = 20;
        now.Minute = 0;
        now.Second = 0f;
        CaptureOpenCityWorldTime(dfu);
        Debug.Log("CITY LIGHT CLOCK SET: " + now.LongDateTimeString() +
            "; Unity timeScale=" + Time.timeScale + "; save remains unchanged.");
    }

    [MenuItem(CityLightCandidateMenuPath)]
    private static void EnableDuplicateCityVertexWorkCandidate()
    {
        SetDuplicateCityVertexWorkCandidate(true);
    }

    [MenuItem(CityLightBaselineMenuPath)]
    private static void RestoreDuplicateCityVertexWorkBaseline()
    {
        SetDuplicateCityVertexWorkCandidate(false);
    }

    private static void SetDuplicateCityVertexWorkCandidate(bool enabled)
    {
        DaggerfallUnity dfu;
        if (!TryGetReadyCityInsideLightingControl(out dfu) &&
            !TryGetReadyLamppLightingControl(out dfu))
        {
            Debug.LogWarning("CITY LIGHT CANDIDATE NOT CHANGED: qualified city_inside or lampp control is not READY.");
            return;
        }
        string gameViewFailure;
        if (!HasFocusedFixed640x480GameView(out gameViewFailure))
        {
            Debug.LogWarning("CITY LIGHT CANDIDATE NOT CHANGED: " + gameViewFailure + "; Screen reports " +
                Screen.width + "x" + Screen.height + "; " + DescribeEditorGameViews());
            return;
        }

        Type modesType = typeof(DaggerfallUnity).Assembly.GetType(
            "DaggerfallWorkshop.PortableRuntimeV2.PortableRuntimeV2ExteriorStreetLightModes");
        System.Reflection.MethodInfo command = modesType == null ? null : modesType.GetMethod(
            "ExecuteConsoleCommand",
            System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
        if (command == null)
        {
            Debug.LogError("CITY LIGHT CANDIDATE NOT CHANGED: runtime citylights command is unavailable.");
            return;
        }

        string status = command.Invoke(null, new object[] { new[] { "status" } }) as string;
        if (string.IsNullOrEmpty(status) ||
            !status.StartsWith("citylights mode=BASELINE;", StringComparison.Ordinal))
        {
            Debug.LogWarning("CITY LIGHT CANDIDATE NOT CHANGED: runtime mode is not BASELINE. " + status);
            return;
        }

        string result = command.Invoke(null, new object[] { new[] { enabled ? "dedupe" : "dedupeoff" } }) as string;
        Debug.Log("CITY LIGHT DUPLICATE-WORK " + (enabled ? "CANDIDATE ON: " : "BASELINE: ") + result);
    }

    private static bool TryGetReadyCityInsideLightingControl(out DaggerfallUnity dfu)
    {
        dfu = DaggerfallUnity.Instance;
        GameManager gameManager = GameManager.Instance;
        SaveLoadManager saveLoad = SaveLoadManager.Instance;
        return EditorApplication.isPlaying && !EditorApplication.isPaused &&
            SceneManager.GetActiveScene().path == "Assets/Scenes/DaggerfallUnityGame.unity" &&
            SessionState.GetString(SelectionModeKey, string.Empty) == "city-inside-open-city" &&
            SessionState.GetString(StageKey, string.Empty) == "complete" &&
            SessionState.GetString(SaveNameKey, string.Empty) == OpenCitySaveName &&
            SessionState.GetString(CharacterKey, string.Empty) == OpenCityCharacterName &&
            Mathf.Approximately(Time.timeScale, 0f) &&
            dfu != null && dfu.IsReady && dfu.IsPathValidated && dfu.WorldTime != null &&
            gameManager != null && gameManager.IsReady && gameManager.IsPlayingGame() &&
            gameManager.PlayerEntity != null && gameManager.PlayerEntity.GodMode &&
            gameManager.PlayerEntity.Name == OpenCityCharacterName &&
            saveLoad != null && saveLoad.IsReady() && !saveLoad.LoadInProgress;
    }

    private static bool TryGetReadyLamppLightingControl(out DaggerfallUnity dfu)
    {
        dfu = DaggerfallUnity.Instance;
        GameManager gameManager = GameManager.Instance;
        SaveLoadManager saveLoad = SaveLoadManager.Instance;
        return EditorApplication.isPlaying && !EditorApplication.isPaused &&
            SceneManager.GetActiveScene().path == "Assets/Scenes/DaggerfallUnityGame.unity" &&
            SessionState.GetString(SelectionModeKey, string.Empty) == LamppControlSelectionMode &&
            SessionState.GetString(StageKey, string.Empty) == "complete" &&
            SessionState.GetString(SaveNameKey, string.Empty) == LamppSaveName &&
            SessionState.GetString(CharacterKey, string.Empty) == LamppCharacterName &&
            Mathf.Approximately(Time.timeScale, 0f) &&
            dfu != null && dfu.IsReady && dfu.IsPathValidated && dfu.WorldTime != null &&
            dfu.WorldTime.Now.IsCityLightsOn && OpenCityWorldTimeStillMatches(dfu) &&
            gameManager != null && gameManager.IsReady && gameManager.IsPlayingGame() &&
            gameManager.PlayerEntity != null && gameManager.PlayerEntity.GodMode &&
            gameManager.PlayerEntity.Name == LamppCharacterName &&
            saveLoad != null && saveLoad.IsReady() && !saveLoad.LoadInProgress &&
            GetLamppControlPointLight() != null;
    }

    private static string DescribeEditorGameViews()
    {
        try
        {
            Type gameViewType = typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView");
            if (gameViewType == null)
                return "UnityEditor.GameView type unavailable";
            UnityEngine.Object[] windows = Resources.FindObjectsOfTypeAll(gameViewType);
            System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance |
                System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
            var descriptions = new System.Collections.Generic.List<string>();
            for (int i = 0; i < windows.Length; i++)
            {
                EditorWindow window = windows[i] as EditorWindow;
                if (window == null)
                    continue;
                object size = gameViewType.GetProperty("currentGameViewSize", flags).GetValue(window, null);
                object target = gameViewType.GetProperty("targetRenderSize", flags).GetValue(window, null);
                object docked = typeof(EditorWindow).GetProperty("docked", flags).GetValue(window, null);
                string currentSize = size == null ? "null" :
                    size.GetType().GetProperty("sizeType", flags).GetValue(size, null) + " " +
                    size.GetType().GetProperty("width", flags).GetValue(size, null) + "x" +
                    size.GetType().GetProperty("height", flags).GetValue(size, null);
                descriptions.Add("GameView#" + window.GetInstanceID() + " docked=" + docked +
                    " focused=" + (EditorWindow.focusedWindow == window) + " rect=" + window.position +
                    " current=" + currentSize + " target=" + target);
            }
            return "GameViews=" + windows.Length + " [" + string.Join("; ", descriptions.ToArray()) + "]";
        }
        catch (Exception ex)
        {
            return "GameView inspection failed: " + ex.GetType().Name + ": " + ex.Message;
        }
    }

    private static bool HasFocusedFixed640x480GameView(out string failure)
    {
        failure = null;
        try
        {
            Type gameViewType = typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView");
            if (gameViewType == null)
            {
                failure = "UnityEditor.GameView type is unavailable";
                return false;
            }

            UnityEngine.Object[] windows = Resources.FindObjectsOfTypeAll(gameViewType);
            if (windows.Length != 1)
            {
                failure = "expected one active Game View, found " + windows.Length;
                return false;
            }

            EditorWindow window = windows[0] as EditorWindow;
            if (window == null)
            {
                failure = "active Game View window is unavailable";
                return false;
            }

            System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance |
                System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
            object size = gameViewType.GetProperty("currentGameViewSize", flags).GetValue(window, null);
            object target = gameViewType.GetProperty("targetRenderSize", flags).GetValue(window, null);
            int currentWidth = size == null ? 0 : Convert.ToInt32(
                size.GetType().GetProperty("width", flags).GetValue(size, null));
            int currentHeight = size == null ? 0 : Convert.ToInt32(
                size.GetType().GetProperty("height", flags).GetValue(size, null));
            string sizeType = size == null ? string.Empty : Convert.ToString(
                size.GetType().GetProperty("sizeType", flags).GetValue(size, null));
            Vector2 renderSize = target is Vector2 ? (Vector2)target : Vector2.zero;
            bool docked = window.docked;
            bool focused = EditorWindow.focusedWindow == window;

            if (!docked || !focused || sizeType != "FixedResolution" ||
                currentWidth != 640 || currentHeight != 480 ||
                Mathf.RoundToInt(renderSize.x) != 640 || Mathf.RoundToInt(renderSize.y) != 480)
            {
                failure = string.Format(
                    "active Game View is docked={0}, focused={1}, current={2} {3}x{4}, target={5}",
                    docked,
                    focused,
                    sizeType,
                    currentWidth,
                    currentHeight,
                    renderSize);
                return false;
            }

            return true;
        }
        catch (Exception exception)
        {
            failure = "active Game View inspection failed: " + exception.GetType().Name + ": " +
                exception.Message;
            return false;
        }
    }

    [MenuItem(LamppControlMenuPath)]
    private static void StartPlayModeAndLoadLamppExactControlSave()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogError("[Codex Load Latest] Stop Play Mode before starting the lampp exact-light control run.");
            return;
        }

        SessionState.SetBool(PendingKey, true);
        SessionState.SetBool(BenchmarkModeKey, false);
        SessionState.SetBool(
            OriginalAutoCaptureSuppressionKey,
            PortableRuntimeV2FrameWorkDiagnostics.AutomaticCaptureSuppressed);
        SessionState.SetBool(AutoCaptureSuppressionSetKey, false);
        SessionState.SetString(SelectionModeKey, LamppControlSelectionMode);
        SessionState.SetString(StageKey, WaitingForStartup);
        SessionState.SetString(ResultKey, "Waiting for validated lampp exact-light startup.");
        SessionState.SetInt(SaveKey, -1);
        SessionState.SetBool(OpenCityTimeScaleSetKey, false);
        SessionState.SetString(OpenCityWorldTimeCaptureKey, string.Empty);
        lastLamppReadyFrame = -1;
        lamppStableFrames = 0;
        deadline = 0;
        EditorApplication.EnterPlaymode();
    }

    [MenuItem(NightCityLightControlMenuPath)]
    private static void StartPlayModeAndLoadNightCityLightControlSave()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogError("[Codex Load Latest] Stop Play Mode before starting the exact-name night city-light control run.");
            return;
        }

        SessionState.SetBool(PendingKey, true);
        SessionState.SetBool(BenchmarkModeKey, false);
        SessionState.SetBool(
            OriginalAutoCaptureSuppressionKey,
            PortableRuntimeV2FrameWorkDiagnostics.AutomaticCaptureSuppressed);
        SessionState.SetBool(AutoCaptureSuppressionSetKey, false);
        SessionState.SetString(SelectionModeKey, NightCityLightControlSelectionMode);
        SessionState.SetString(StageKey, WaitingForStartup);
        SessionState.SetString(ResultKey, "Waiting for exact-name night city-light control startup.");
        SessionState.SetInt(SaveKey, -1);
        deadline = 0;
        EditorApplication.EnterPlaymode();
    }


    [MenuItem(MenuPath, true)]
    private static bool ValidateStartPlayModeAndLoadLatestSave()
    {
        return !EditorApplication.isPlayingOrWillChangePlaymode;
    }

[MenuItem(AwayBenchmarkMenuPath, true)]
private static bool ValidateStartPlayModeAndLoadAwayBenchmarkSave()
{
    return !EditorApplication.isPlayingOrWillChangePlaymode;
}

[MenuItem(AwayPcConfigurationMenuPath, true)]
private static bool ValidateStartPlayModeAndLoadAwayBenchmarkSaveUsingPcConfiguration()
{
    return !EditorApplication.isPlayingOrWillChangePlaymode;
}

    [MenuItem("Daggerfall Tools/Portable Runtime V2/Start Play and Load Nature Visual-Control Save", true)]
    private static bool ValidateStartPlayModeAndLoadNatureVisualControlSave()
    {
        return !EditorApplication.isPlayingOrWillChangePlaymode;
    }


[MenuItem(BenchmarkMenuPath, true)]
private static bool ValidateStartPlayModeAndLoadSolidWallBenchmarkSave()
{
    return !EditorApplication.isPlayingOrWillChangePlaymode;
}

[MenuItem(SolidWallPcConfigurationMenuPath, true)]
private static bool ValidateStartPlayModeAndLoadSolidWallBenchmarkSaveUsingPcConfiguration()
{
    return !EditorApplication.isPlayingOrWillChangePlaymode;
}

[MenuItem(InsideeAttributionMenuPath, true)]
    private static bool ValidateStartPlayModeAndLoadWayrestInsideeAttributionSave()
{
        return !EditorApplication.isPlayingOrWillChangePlaymode;
    }

    [MenuItem(OpenCityMenuPath, true)]
    private static bool ValidateStartPlayModeAndLoadOpenCityControlSave()
    {
        return !EditorApplication.isPlayingOrWillChangePlaymode;
    }

    [MenuItem(LamppControlMenuPath, true)]
    private static bool ValidateStartPlayModeAndLoadLamppExactControlSave()
    {
        return !EditorApplication.isPlayingOrWillChangePlaymode;
    }

    [MenuItem(NightCityLightControlMenuPath, true)]
    private static bool ValidateStartPlayModeAndLoadNightCityLightControlSave()
    {
        return !EditorApplication.isPlayingOrWillChangePlaymode;
    }


    private static void Update()
    {
        if (EditorApplication.isPlaying &&
            SessionState.GetString(SelectionModeKey, string.Empty) == "city-inside-open-city" &&
            SessionState.GetString(StageKey, string.Empty) == "complete")
        {
            MonitorOpenCityControl();
            return;
        }

        if (!SessionState.GetBool(PendingKey, false) || !EditorApplication.isPlaying)
            return;

        if (deadline <= 0)
            deadline = EditorApplication.timeSinceStartup + 180.0;
        if (!wayrestAttributionWaitingForOwnerPose && EditorApplication.timeSinceStartup > deadline)
        {
            string timeoutStage = SessionState.GetString(StageKey, "unknown");
            string lastReadiness = SessionState.GetString(ResultKey, string.Empty);
            if (lastReadiness.StartsWith("WAITING_FOR_STOCK_TARGETS;", StringComparison.Ordinal))
                timeoutStage += "; " + lastReadiness;
            Fail("Timed out in stage: " + timeoutStage);
            return;
        }

        try
        {
            string stage = SessionState.GetString(StageKey, string.Empty);
            if (stage == WaitingForStartup)
            {
                string pendingSelectionMode = SessionState.GetString(SelectionModeKey, string.Empty);
                if ((pendingSelectionMode == "wayrest-insidee-attribution" ||
                     pendingSelectionMode == "city-inside-open-city" ||
                     pendingSelectionMode == LamppControlSelectionMode) &&
                    !SessionState.GetBool(AutoCaptureSuppressionSetKey, false))
                {
                    PortableRuntimeV2FrameWorkDiagnostics.AutomaticCaptureSuppressed = true;
                    SessionState.SetBool(AutoCaptureSuppressionSetKey, true);
                }

                DaggerfallUnity dfu = DaggerfallUnity.Instance;
                if (dfu == null || !dfu.IsReady || !dfu.IsPathValidated)
                    return;

                SessionState.SetString(StageKey, LoadingGameplay);
                SceneManager.sceneLoaded += OnGameplaySceneLoaded;
                SceneManager.LoadScene(SceneControl.GameSceneIndex);
                return;
            }

            if (stage != Configured || SceneManager.GetActiveScene().buildIndex != SceneControl.GameSceneIndex)
                return;

            if (SessionState.GetString(SelectionModeKey, string.Empty) == "solid-wall-benchmark" &&
                !SessionState.GetBool(SolidWallEnteredPlayModeKey, false))
            {
                SessionState.SetString(ResultKey,
                    "WAITING_FOR_ENTERED_PLAY_MODE; Unity has not completed the Play-mode entry callback.");
                return;
            }

            DaggerfallUnity readyDfu = DaggerfallUnity.Instance;
            GameManager gameManager = GameManager.Instance;
            if (gameManager != null && gameManager.PlayerEntity != null)
                gameManager.PlayerEntity.GodMode = true;

            SaveLoadManager saveLoad = SaveLoadManager.Instance;
            StartGameBehaviour start = UnityEngine.Object.FindObjectOfType<StartGameBehaviour>(true);
            DaggerfallUI ui = DaggerfallUI.Instance;

            if (readyDfu == null || !readyDfu.IsReady || !readyDfu.IsPathValidated ||
                gameManager == null || !gameManager.IsReady ||
                saveLoad == null || !saveLoad.IsReady() ||
                start == null || ui == null || ui.UserInterfaceManager == null)
                return;

            string topWindow = ui.UserInterfaceManager.TopWindow == null
                ? string.Empty
                : ui.UserInterfaceManager.TopWindow.GetType().Name;

            if (start.LastStartMethod == StartGameBehaviour.StartMethods.TitleMenu ||
                topWindow == "DaggerfallStartWindow")
            {
                Fail("Default title startup ran; DaggerfallStartWindow is blocking gameplay.");
                return;
            }

            if (start.StartMethod != StartGameBehaviour.StartMethods.DoNothing || start.SaveIndex != -1 ||
                saveLoad.LoadInProgress || !gameManager.IsPlayingGame())
                return;

            bool latestHouseControl =
                SessionState.GetString(SelectionModeKey, string.Empty) == "latest" &&
                string.Equals(SessionState.GetString(SaveNameKey, string.Empty), "house", StringComparison.Ordinal);
            if (latestHouseControl)
            {
                // The house lighting control is a fixed-pose Editor diagnostic. Hold the normal
                // player motor after the save API has restored the pose, without writing either
                // transform or disabling the player controller/collision. Freeze only Daggerfall
                // world time; Unity time remains live so DaggerfallLight range animation continues.
                if (gameManager.PlayerMotor == null || readyDfu.WorldTime == null)
                    return;

                if (!SessionState.GetBool(LatestHouseWorldTimeScaleSetKey, false))
                {
                    SessionState.SetFloat(LatestHouseOriginalWorldTimeScaleKey, readyDfu.WorldTime.TimeScale);
                    SessionState.SetBool(LatestHouseWorldTimeScaleSetKey, true);
                }

                gameManager.PlayerMotor.FreezeMotor = 120f;
                readyDfu.WorldTime.TimeScale = 0f;
            }

            GameObject playerObject = gameManager.PlayerObject;
            PlayerEntity playerEntity = gameManager.PlayerEntity;
            int selectedKey = SessionState.GetInt(SaveKey, -1);
            string selectedCharacter = SessionState.GetString(CharacterKey, string.Empty);
            int configuredFrame = SessionState.GetInt(ConfiguredFrameKey, -1);

            if (playerObject == null || playerEntity == null || selectedKey < 0 ||
                playerEntity.Name != selectedCharacter ||
                topWindow != "DaggerfallHUD" || Time.frameCount <= configuredFrame)
                return;

            if (!playerEntity.GodMode)
            {
                Fail("PlayerEntity.GodMode readback was false before load-helper PASS.");
                EditorApplication.ExitPlaymode();
                return;
            }

            bool openCityControl = SessionState.GetString(SelectionModeKey, string.Empty) == "city-inside-open-city";
            bool lamppControl = SessionState.GetString(SelectionModeKey, string.Empty) == LamppControlSelectionMode;
            bool solidWallBenchmark = SessionState.GetString(SelectionModeKey, string.Empty) == "solid-wall-benchmark";
            if (openCityControl)
            {
                if (!string.Equals(SessionState.GetString(SaveNameKey, string.Empty), OpenCitySaveName, StringComparison.Ordinal) ||
                    !string.Equals(selectedCharacter, OpenCityCharacterName, StringComparison.Ordinal))
                {
                    Fail("city_inside helper selected a different save identity.");
                    EditorApplication.ExitPlaymode();
                    return;
                }

                bool waitingForControlServices;
                string controlFailure;
                if (!TryValidateOpenCityControl(
                    readyDfu,
                    gameManager,
                    playerObject,
                    false,
                    out waitingForControlServices,
                    out controlFailure))
                {
                    bool savedPoseStillSettling = !waitingForControlServices &&
                        controlFailure.StartsWith("saved pose mismatch", StringComparison.Ordinal) &&
                        Time.frameCount - configuredFrame <= OpenCityPoseSettleTimeoutFrames;
                    if (waitingForControlServices || savedPoseStillSettling)
                        return;

                    Fail("city_inside control validation failed before time freeze: " + controlFailure);
                    EditorApplication.ExitPlaymode();
                    return;
                }

                FreezeOpenCityWorldTime(readyDfu);
            }

            if (lamppControl)
            {
                if (!string.Equals(SessionState.GetString(SaveNameKey, string.Empty), LamppSaveName, StringComparison.Ordinal) ||
                    !string.Equals(selectedCharacter, LamppCharacterName, StringComparison.Ordinal))
                {
                    Fail("lampp helper selected a different save identity.");
                    EditorApplication.ExitPlaymode();
                    return;
                }

                bool waitingForLampServices;
                string lampControlFailure;
                if (!TryValidateLamppControl(
                    readyDfu,
                    gameManager,
                    playerObject,
                    false,
                    out waitingForLampServices,
                    out lampControlFailure))
                {
                    bool savedLampPoseStillSettling = !waitingForLampServices &&
                        lampControlFailure.StartsWith("saved pose mismatch", StringComparison.Ordinal) &&
                        Time.frameCount - configuredFrame <= OpenCityPoseSettleTimeoutFrames;
                    if (waitingForLampServices || savedLampPoseStillSettling)
                        return;

                    Fail("lampp exact-light control validation failed before time freeze: " + lampControlFailure);
                    EditorApplication.ExitPlaymode();
                    return;
                }

                FreezeOpenCityWorldTime(readyDfu);

                if (!TryValidateLamppControl(
                    readyDfu,
                    gameManager,
                    playerObject,
                    true,
                    out waitingForLampServices,
                    out lampControlFailure))
                {
                    if (waitingForLampServices)
                        return;

                    Fail("lampp exact-light control validation failed: " + lampControlFailure);
                    EditorApplication.ExitPlaymode();
                    return;
                }
            }

            if (SessionState.GetString(SelectionModeKey, string.Empty) == "wayrest-insidee-attribution")
            {
                bool waitingForControlServices;
                string controlFailure;
                if (!TryValidateWayrestInsideeControl(
                    gameManager,
                    playerObject,
                    out waitingForControlServices,
                    out controlFailure))
                {
                    if (waitingForControlServices)
                        return;

                    if (controlFailure.StartsWith("saved pose mismatch", StringComparison.Ordinal))
                    {
                        bool wasWaitingForOwnerPose = wayrestAttributionWaitingForOwnerPose;
                        wayrestAttributionWaitingForOwnerPose = true;
                        SessionState.SetString(
                            ResultKey,
                            "WAITING_FOR_OWNER_POSE; restore the recorded Wayrest control view with normal gameplay controls; " + controlFailure);
                        if (!wasWaitingForOwnerPose)
                            Debug.LogWarning("[Codex Load Latest] Waiting for the owner to restore the recorded Wayrest control view with normal gameplay controls: " + controlFailure);
                        return;
                    }

                    Fail("Wayrest attribution control validation failed: " + controlFailure);
                    EditorApplication.ExitPlaymode();
                    return;
                }
                wayrestAttributionWaitingForOwnerPose = false;
            }
            if (openCityControl)
            {
                bool waitingForControlServices;
                string controlFailure;
                if (!TryValidateOpenCityControl(
                    readyDfu,
                    gameManager,
                    playerObject,
                    true,
                    out waitingForControlServices,
                    out controlFailure))
                {
                    if (waitingForControlServices)
                        return;

                    Fail("city_inside control validation failed: " + controlFailure);
                    EditorApplication.ExitPlaymode();
                    return;
                }

                if (!HasSettledOpenCityState(gameManager, playerObject))
                    return;
            }
            if (lamppControl && !HasSettledLamppState(gameManager, playerObject))
                return;
            if (SessionState.GetString(SelectionModeKey, string.Empty) == "wayrest-insidee-attribution" &&
                !HasSettledWayrestAttributionState(gameManager, playerObject))
                return;

            string stockTargetEvidence = null;
            int targetCount = -1;
            if (SessionState.GetString(SelectionModeKey, string.Empty) == "solid-wall-benchmark")
            {
                bool stockTargetsReady =
                    DaggerfallWorkshop.PortableRuntimeV2.Editor.PortableRuntimeV2UniversalRmbAbaCaptureController
                        .TryValidateProvisionedStockTargets(out targetCount, out stockTargetEvidence);
                if (!stockTargetsReady)
                {
                    bool pcConfigurationOwnerActive =
                        Application.isPlaying && Application.platform == RuntimePlatform.WindowsEditor &&
                        DaggerfallUnity.Settings != null && DaggerfallUnity.Settings.UniversalRmbApplyInEditor &&
                        PortableRuntimeV2UniversalRmbRuntimePackage.IsPcRuntimeConfigurationActive &&
                        PortableRuntimeV2UniversalRmbRuntimePackage.RuntimeOptInEnabled &&
                        !PortableRuntimeV2UniversalRmbRuntimePackage.EditorBenchmarkTargetProvisioningEnabled;
                    if (pcConfigurationOwnerActive)
                    {
                        int requiredTargets = DaggerfallWorkshop.PortableRuntimeV2.Editor
                            .PortableRuntimeV2UniversalRmbAbaCaptureController.RequiredTargetCount;
                        bool pcTargetSnapshotReady = targetCount == requiredTargets &&
                            !string.IsNullOrEmpty(stockTargetEvidence) &&
                            stockTargetEvidence.IndexOf("snapshotAvailable=True", StringComparison.Ordinal) >= 0 &&
                            stockTargetEvidence.IndexOf("pendingReleases=0", StringComparison.Ordinal) >= 0 &&
                            stockTargetEvidence.IndexOf("partialV2Authority=0", StringComparison.Ordinal) >= 0;
                        if (!pcTargetSnapshotReady)
                        {
                            if (targetCount < requiredTargets ||
                                string.IsNullOrEmpty(stockTargetEvidence) ||
                                stockTargetEvidence.IndexOf("snapshotAvailable=True", StringComparison.Ordinal) < 0)
                            {
                                SessionState.SetString(ResultKey, "WAITING_FOR_PC_CONFIGURED_TARGETS; " + stockTargetEvidence);
                                return;
                            }

                            Fail("Windows PC-configured Solid-Wall target snapshot failed closed: " + stockTargetEvidence);
                            EditorApplication.ExitPlaymode();
                            return;
                        }

                        stockTargetEvidence = "pcRuntimeConfiguration=True; exactStockStateGate=not-applicable; " +
                            stockTargetEvidence;
                        SessionState.SetBool(PcConfigurationModeKey, false);
                    }
                    else
                    {
                        bool provisioningContractInvalid =
                            !PortableRuntimeV2UniversalRmbRuntimePackage.EditorBenchmarkTargetProvisioningEnabled ||
                            PortableRuntimeV2UniversalRmbRuntimePackage.RuntimeOptInEnabled ||
                            targetCount < 0 ||
                            targetCount >= DaggerfallWorkshop.PortableRuntimeV2.Editor.PortableRuntimeV2UniversalRmbAbaCaptureController.RequiredTargetCount;
                        if (provisioningContractInvalid)
                        {
                            Fail("Qualified Solid-Wall Stock target provisioning failed closed: " + stockTargetEvidence);
                            EditorApplication.ExitPlaymode();
                            return;
                        }

                        SessionState.SetString(ResultKey, "WAITING_FOR_STOCK_TARGETS; " + stockTargetEvidence);
                        return;
                    }
                }
            }

            string solidWallActorComposition = null;
            if (solidWallBenchmark && !HasSettledSolidWallState(
                    gameManager, playerObject, targetCount, stockTargetEvidence, out solidWallActorComposition))
            {
                SessionState.SetString(ResultKey, string.Format(
                    "WAITING_FOR_SOLID_WALL_SETTLE; stableFrames={0}/{1}; actorComposition={2}",
                    solidWallStableFrames,
                    SolidWallStableFramesRequired,
                    solidWallActorComposition ?? "<unavailable>"));
                return;
            }

            SessionState.SetString(StageKey, "complete");
            SessionState.SetBool(PendingKey, false);
            string result = string.Format(
                "PASS; key={0}; saveName={1}; character={2}; realTimeTicks={3}; scene={4}; frame={5}; HUD={6}; player={7}; settledInsideFrames={8}; frameWorkEnabled={9}; autoCaptureSuppressed={10}",
                selectedKey,
                SessionState.GetString(SaveNameKey, string.Empty),
                selectedCharacter,
                SessionState.GetString(RealTimeKey, string.Empty),
                SceneManager.GetActiveScene().path,
                Time.frameCount,
                topWindow,
                playerObject.name,
                SessionState.GetString(SelectionModeKey, string.Empty) == "wayrest-insidee-attribution"
                    ? AttributionStableFramesRequired
                    : openCityControl ? OpenCityStableFramesRequired
                    : solidWallBenchmark ? solidWallStableFrames : 0,
                PortableRuntimeV2Config.FrameWorkInstrumentationEnabled,
                PortableRuntimeV2FrameWorkDiagnostics.AutomaticCaptureSuppressed);
            if (solidWallBenchmark)
                result += "; actorComposition=" + (solidWallActorComposition ?? "<unavailable>");
            if (openCityControl)
            {
                result += string.Format(
                    "; TimeScale={0}; WorldTime={1}; actorCounts=enemy:{2},staticNpc:{3},billboard:{4}",
                    Time.timeScale,
                    SessionState.GetString(OpenCityWorldTimeCaptureKey, string.Empty),
                    ActiveGameObjectDatabase.GetActiveEnemyObjects(true).Count(),
                    ActiveGameObjectDatabase.GetActiveStaticNPCObjects(true).Count(),
                    ActiveGameObjectDatabase.GetActiveBillboardObjects(true).Count());
            }
            if (lamppControl)
            {
                result += string.Format(
                    "; TimeScale={0}; WorldTime={1}; IsNight={2}; IsCityLightsOn={3}; exactLamp={4}; actorCounts=enemy:{5},staticNpc:{6},billboard:{7}",
                    Time.timeScale,
                    SessionState.GetString(OpenCityWorldTimeCaptureKey, string.Empty),
                    readyDfu.WorldTime.Now.IsNight,
                    readyDfu.WorldTime.Now.IsCityLightsOn,
                    GetLamppControlPointLight() != null,
                    ActiveGameObjectDatabase.GetActiveEnemyObjects(true).Count(),
                    ActiveGameObjectDatabase.GetActiveStaticNPCObjects(true).Count(),
                    ActiveGameObjectDatabase.GetActiveBillboardObjects(true).Count());
            }
            if (SessionState.GetString(SelectionModeKey, string.Empty) == AwayBenchmarkSelectionMode)
            {
                result += "; exactNameMatchCount=" + SessionState.GetInt(AwayBenchmarkMatchCountKey, -1) +
                    "; selection=highest-saveInfo-realTimeTicks" +
                    "; editorStockTargetProvisioning=" +
                    PortableRuntimeV2UniversalRmbRuntimePackage.EditorBenchmarkTargetProvisioningEnabled +
                    "; runtimeOptIn=" + PortableRuntimeV2UniversalRmbRuntimePackage.RuntimeOptInEnabled;
            }
            if (!string.IsNullOrEmpty(stockTargetEvidence))
                result += "; " + stockTargetEvidence;
            SessionState.SetString(ResultKey, result);
            Debug.Log("[Codex Load Latest] " + result);
        }
        catch (Exception ex)
        {
            Fail(ex.ToString());
        }
    }

private static void OnGameplaySceneLoaded(Scene scene, LoadSceneMode mode)
{
    if (scene.buildIndex != SceneControl.GameSceneIndex)
        return;

    SceneManager.sceneLoaded -= OnGameplaySceneLoaded;
    try
    {
        SaveLoadManager saveLoad = SaveLoadManager.Instance;
        StartGameBehaviour start = UnityEngine.Object.FindObjectOfType<StartGameBehaviour>(true);
        if (saveLoad == null || start == null)
            throw new InvalidOperationException("SaveLoadManager or StartGameBehaviour is missing in the gameplay scene.");

        saveLoad.EnumerateSaves();
        bool benchmarkSave = SessionState.GetBool(BenchmarkModeKey, false);
        bool usePcRuntimeConfiguration = SessionState.GetBool(PcConfigurationModeKey, false);
        string selectionMode = SessionState.GetString(SelectionModeKey, "latest");
        bool insideeAttribution = selectionMode == "wayrest-insidee-attribution";
        bool openCityControl = selectionMode == "city-inside-open-city";
        bool lamppControl = selectionMode == LamppControlSelectionMode;
        bool nightCityLightControl = selectionMode == NightCityLightControlSelectionMode;
        bool angleLightingControl = selectionMode == AngleLightingSelectionMode;
        bool flickkLightingControl = selectionMode == FlickkLightingSelectionMode;
        bool namedLightingControl = angleLightingControl || flickkLightingControl;
        bool awayBenchmark = selectionMode == AwayBenchmarkSelectionMode;
        if (!benchmarkSave)
            SessionState.SetBool(PcConfigurationModeKey, false);
        if (!benchmarkSave && selectionMode != "latest" && selectionMode != "nature-control" &&
            !insideeAttribution && !openCityControl && !lamppControl && !nightCityLightControl &&
            !namedLightingControl && !awayBenchmark)
            throw new InvalidOperationException("Unsupported latest-save control selector: " + selectionMode);

        int awayMatchCount = -1;
        int key = benchmarkSave
                ? FindSolidWallBenchmarkSave(saveLoad)
                : insideeAttribution
                    ? saveLoad.FindSaveFolderByNames(InsideeAttributionCharacterName, InsideeAttributionSaveName)
                    : openCityControl
                        ? saveLoad.FindSaveFolderByNames(OpenCityCharacterName, OpenCitySaveName)
                        : lamppControl
                            ? FindLamppExactControlSave(saveLoad)
                            : nightCityLightControl
                                ? FindNamedSaveByName(saveLoad, NightCityLightControlSaveName)
                            : namedLightingControl
                                ? FindNamedLightingControlSave(
                                    saveLoad,
                                    angleLightingControl ? AngleLightingSaveName : FlickkLightingSaveName)
                            : awayBenchmark
                                ? FindNewestNamedSaveByName(saveLoad, AwayBenchmarkSaveName, out awayMatchCount)
                            : selectionMode == "nature-control"
                                ? FindNamedSaveByName(saveLoad, "nature")
                                : saveLoad.FindMostRecentSave();
        if (key < 0)
            throw new InvalidOperationException(benchmarkSave
                ? "The dedicated Solid-Wall benchmark save metadata did not match any save."
                : insideeAttribution
                    ? "The Wayrest attribution save metadata did not match any save."
                    : openCityControl
                        ? "The city_inside open-city save metadata did not match any save."
                        : lamppControl
                            ? "The dedicated lampp exact-light save metadata did not match any save."
                            : nightCityLightControl
                                ? "The exact saveName=night identity did not match exactly one save."
                            : namedLightingControl
                                ? "The named lighting-control save metadata did not match exactly one save."
                                : selectionMode == "nature-control"
                                    ? "The nature-control save name did not match exactly one save."
                    : "FindMostRecentSave returned no save.");

        SaveInfo_v1 info = saveLoad.GetSaveInfo(key);
        if (!benchmarkSave)
        {
            string expectedSaveName = awayBenchmark
                ? AwayBenchmarkSaveName
                : insideeAttribution
                ? InsideeAttributionSaveName
                : openCityControl
                    ? OpenCitySaveName
                    : lamppControl
                        ? LamppSaveName
                        : nightCityLightControl
                            ? NightCityLightControlSaveName
                        : namedLightingControl
                            ? angleLightingControl ? AngleLightingSaveName : FlickkLightingSaveName
                        : selectionMode == "nature-control"
                            ? "nature"
                            : EditorPrefs.GetString(ExpectedSaveNamePreferenceKey, string.Empty).Trim();
            string expectedCharacterName = awayBenchmark
                ? string.Empty
                : insideeAttribution
                ? InsideeAttributionCharacterName
                : openCityControl
                    ? OpenCityCharacterName
                    : lamppControl
                        ? LamppCharacterName
                    : nightCityLightControl
                        ? string.Empty
                        : namedLightingControl
                            ? LightingControlCharacterName
                        : selectionMode == "nature-control"
                            ? string.Empty
                            : EditorPrefs.GetString(ExpectedCharacterPreferenceKey, string.Empty).Trim();
            int expectedSaveKey = awayBenchmark || insideeAttribution || openCityControl || lamppControl || nightCityLightControl || namedLightingControl || selectionMode == "nature-control"
                ? -1
                : EditorPrefs.GetInt(ExpectedSaveKeyPreferenceKey, -1);

            bool saveNameMismatch = !string.IsNullOrEmpty(expectedSaveName) &&
                !string.Equals(info.saveName, expectedSaveName, StringComparison.Ordinal);
            bool characterMismatch = !string.IsNullOrEmpty(expectedCharacterName) &&
                !string.Equals(info.characterName, expectedCharacterName, StringComparison.Ordinal);
            bool keyMismatch = expectedSaveKey >= 0 && key != expectedSaveKey;

            if (saveNameMismatch || characterMismatch || keyMismatch)
            {
                throw new InvalidOperationException(
                    string.Format(
                        "Latest save identity mismatch. Expected [saveName={0}; character={1}; key={2}], actual [saveName={3}; character={4}; key={5}].",
                        string.IsNullOrEmpty(expectedSaveName) ? "<any>" : expectedSaveName,
                        string.IsNullOrEmpty(expectedCharacterName) ? "<any>" : expectedCharacterName,
                        expectedSaveKey < 0 ? "<any>" : expectedSaveKey.ToString(),
                        info.saveName,
                        info.characterName,
                        key));
            }
        }

        bool enableBenchmarkHybridOptIn = benchmarkSave &&
            SessionState.GetBool("Codex.DFU.LoadLatest.SolidWallHybridOptIn", false);
        SessionState.SetBool("Codex.DFU.LoadLatest.SolidWallHybridOptIn", false);
        bool provisionEditorStockTargets = !usePcRuntimeConfiguration && (benchmarkSave || awayBenchmark);
        PortableRuntimeV2UniversalRmbRuntimePackage.EditorBenchmarkTargetProvisioningEnabled = false;
        if (usePcRuntimeConfiguration)
        {
            SettingsManager settings = DaggerfallUnity.Settings;
            if (!Application.isPlaying || Application.platform != RuntimePlatform.WindowsEditor ||
                settings == null)
                throw new InvalidOperationException(
                    "Windows PC configuration validation requires a live Windows Editor SettingsManager.");

            // SettingsManager is reconstructed when the Editor enters Play Mode.
            // The qualified PC-configuration menu required ApplyInEditor=true
            // before that transition and recorded this one-shot mode in SessionState.
            // Reapply only that same configuration flag in memory; never set the
            // runtime Enabled flag or use the diagnostic runtime opt-in path.
            bool applyInEditorRehydrated = !settings.UniversalRmbApplyInEditor;
            if (applyInEditorRehydrated)
                settings.UniversalRmbApplyInEditor = true;

            if (settings.UniversalRmbRuntimeEnabled)
                throw new InvalidOperationException(
                    "Windows Editor configuration validation expects Enabled=false and ApplyInEditor=true.");

            PortableRuntimeV2UniversalRmbRuntimePackage.InitializeRuntimeConfiguration();
            if (!settings.UniversalRmbApplyInEditor ||
                !PortableRuntimeV2UniversalRmbRuntimePackage.IsPcRuntimeConfigurationActive ||
                !PortableRuntimeV2UniversalRmbRuntimePackage.RuntimeOptInEnabled)
                throw new InvalidOperationException(
                    "The Windows Editor settings owner did not activate Universal RMB before benchmark save loading.");

            Debug.Log(
                "[Codex Load Latest] Windows PC configuration owner active before benchmark save loading; " +
                "Enabled=" + settings.UniversalRmbRuntimeEnabled +
                "; ApplyInEditor=" + settings.UniversalRmbApplyInEditor +
                "; rehydratedAfterPlayEntry=" + applyInEditorRehydrated +
                "; diagnosticOptIn=false; editorBenchmarkTargetProvisioning=false.");
        }
        else
        {
            PortableRuntimeV2UniversalRmbRuntimePackage.SetRuntimeOptIn(awayBenchmark ? false : enableBenchmarkHybridOptIn);
        }
        PortableRuntimeV2UniversalRmbRuntimePackage.EditorBenchmarkTargetProvisioningEnabled = provisionEditorStockTargets;

        start.SaveIndex = key;
        start.StartMethod = StartGameBehaviour.StartMethods.LoadDaggerfallUnitySave;

        string selector = benchmarkSave ? "solid-wall-benchmark" : selectionMode;
        SessionState.SetString(SelectionModeKey, selector);
        SessionState.SetBool(BenchmarkModeKey, false);
        SessionState.SetInt(SaveKey, key);
        SessionState.SetString(SaveNameKey, info.saveName);
        SessionState.SetString(CharacterKey, info.characterName);
        SessionState.SetString(RealTimeKey, info.dateAndTime.realTime.ToString());
        SessionState.SetInt(AwayBenchmarkMatchCountKey, awayBenchmark ? awayMatchCount : -1);
        SessionState.SetInt(ConfiguredFrameKey, Time.frameCount);
        SessionState.SetString(StageKey, Configured);
        SessionState.SetString(
            ResultKey,
            string.Format(
                "Configured selector={0} before Start; key={1}; saveName={2}; character={3}; realTimeTicks={4}; exactNameMatchCount={5}; editorStockTargetProvisioning={6}; runtimeOptIn={7}; pcRuntimeConfigurationActive={8}; frame={9}",
                selector, key, info.saveName, info.characterName, info.dateAndTime.realTime,
                awayBenchmark ? awayMatchCount : -1,
                PortableRuntimeV2UniversalRmbRuntimePackage.EditorBenchmarkTargetProvisioningEnabled,
                PortableRuntimeV2UniversalRmbRuntimePackage.RuntimeOptInEnabled,
                PortableRuntimeV2UniversalRmbRuntimePackage.IsPcRuntimeConfigurationActive,
                Time.frameCount));
        Debug.Log("[Codex Load Latest] " + SessionState.GetString(ResultKey, string.Empty));
    }
    catch (Exception ex)
    {
        Fail(ex.ToString());
    }
}

private static int FindSolidWallBenchmarkSave(SaveLoadManager saveLoad)
{
    int match = -1;
    int[] keys = saveLoad.GetCharacterSaveKeys(BenchmarkCharacterName);
    if (keys == null)
        return match;

    foreach (int key in keys)
    {
        SaveInfo_v1 info = saveLoad.GetSaveInfo(key);
        // Save keys and real-time ticks change when the owner replaces the benchmark save.
        // Match the unique stable character/save-name identity from the game's save API.
        if (!string.Equals(info.saveName, BenchmarkSaveName, StringComparison.Ordinal) ||
            !string.Equals(info.characterName, BenchmarkCharacterName, StringComparison.Ordinal))
            continue;

        if (match >= 0)
            throw new InvalidOperationException("The dedicated Solid-Wall benchmark save metadata matched more than one save.");

        match = key;
    }

    return match;
}

private static int FindNamedSaveByName(SaveLoadManager saveLoad, string saveName)
{
    int match = -1;
    string[] characterNames = saveLoad.GetCharacterNames();
    if (characterNames == null)
        return match;

    foreach (string characterName in characterNames)
    {
        int[] keys = saveLoad.GetCharacterSaveKeys(characterName);
        if (keys == null)
            continue;

        foreach (int key in keys)
        {
            SaveInfo_v1 info = saveLoad.GetSaveInfo(key);
            if (!string.Equals(info.saveName, saveName, StringComparison.Ordinal) ||
                !string.Equals(info.characterName, characterName, StringComparison.Ordinal))
                continue;

            if (match >= 0)
                throw new InvalidOperationException(
                    "The save name matched more than one character/save identity: " + saveName);

            match = key;
        }
    }

    return match;
}

private static int FindNewestNamedSaveByName(
    SaveLoadManager saveLoad,
    string saveName,
    out int matchCount)
{
    matchCount = 0;
    if (saveLoad == null || string.IsNullOrEmpty(saveName))
        throw new InvalidOperationException("Save manager or exact save name is unavailable.");

    List<SaveCandidate> candidates = new List<SaveCandidate>();
    string[] characterNames = saveLoad.GetCharacterNames();
    if (characterNames != null)
    {
        foreach (string characterName in characterNames)
        {
            int[] keys = saveLoad.GetCharacterSaveKeys(characterName);
            if (keys == null)
                continue;

            foreach (int key in keys)
            {
                SaveInfo_v1 info = saveLoad.GetSaveInfo(key);
                if (!string.Equals(info.saveName, saveName, StringComparison.Ordinal))
                    continue;

                candidates.Add(new SaveCandidate
                {
                    Key = key,
                    SaveName = info.saveName,
                    CharacterName = info.characterName,
                    RealTimeTicks = info.dateAndTime.realTime,
                });
            }
        }
    }

    SaveCandidate selected;
    string error;
    if (!TrySelectNewestNamedSave(candidates.ToArray(), saveName, out selected, out matchCount, out error))
        throw new InvalidOperationException(
            "Could not select the newest exact-name save [saveName=" + saveName + "]: " + error);

    return selected.Key;
}

private static int FindLamppExactControlSave(SaveLoadManager saveLoad)
{
    int match = -1;
    int[] keys = saveLoad.GetCharacterSaveKeys(LamppCharacterName);
    if (keys == null)
        return match;

    foreach (int key in keys)
    {
        SaveInfo_v1 info = saveLoad.GetSaveInfo(key);
        if (!string.Equals(info.saveName, LamppSaveName, StringComparison.Ordinal) ||
            !string.Equals(info.characterName, LamppCharacterName, StringComparison.Ordinal))
            continue;

        if (match >= 0)
            throw new InvalidOperationException("The dedicated lampp exact-light save metadata matched more than one save.");

        match = key;
    }

    return match;
}

private static int FindNamedLightingControlSave(SaveLoadManager saveLoad, string saveName)
{
    int match = -1;
    int[] keys = saveLoad.GetCharacterSaveKeys(LightingControlCharacterName);
    if (keys == null)
        return match;

    foreach (int key in keys)
    {
        SaveInfo_v1 info = saveLoad.GetSaveInfo(key);
        if (!string.Equals(info.saveName, saveName, StringComparison.Ordinal) ||
            !string.Equals(info.characterName, LightingControlCharacterName, StringComparison.Ordinal))
            continue;

        if (match >= 0)
            throw new InvalidOperationException("The named lighting-control identity matched more than one save.");

        match = key;
    }

    return match;
}

private static bool TryValidateWayrestInsideeControl(
    GameManager gameManager,
    GameObject playerObject,
    out bool waitingForServices,
    out string failure)
{
    waitingForServices = false;
    failure = null;

    if (gameManager == null || playerObject == null)
    {
        waitingForServices = true;
        return false;
    }

    if (Screen.width != 640 || Screen.height != 480)
    {
        failure = "Game View resolution is " + Screen.width + "x" + Screen.height + ", expected 640x480.";
        return false;
    }
    if (DaggerfallUnity.Settings.AssetInjection)
    {
        failure = "AssetInjection is enabled.";
        return false;
    }

    ModManager mods = ModManager.Instance;
    if (mods == null || !mods.Initialized)
    {
        waitingForServices = true;
        return false;
    }
    if (mods.LoadedModCount != 0)
    {
        failure = "ModManager reports " + mods.LoadedModCount + " loaded mods.";
        return false;
    }

    Camera mainCamera = Camera.main;
    if (mainCamera == null)
    {
        waitingForServices = true;
        return false;
    }

    Vector3 expectedPlayerPosition = new Vector3(49.2f, 26.56f, 25.4f);
    Quaternion expectedPlayerRotation = new Quaternion(0f, 0.72897f, 0f, -0.68455f);
    Vector3 expectedCameraPosition = new Vector3(49.2f, 27.46f, 25.4f);
    Quaternion expectedCameraRotation = new Quaternion(0.00956f, 0.72890f, 0.01018f, -0.68448f);

    bool poseMatches =
        Vector3.Distance(playerObject.transform.position, expectedPlayerPosition) <= 0.01f &&
        Quaternion.Angle(playerObject.transform.rotation, expectedPlayerRotation) <= 0.1f &&
        Vector3.Distance(mainCamera.transform.position, expectedCameraPosition) <= 0.01f &&
        Quaternion.Angle(mainCamera.transform.rotation, expectedCameraRotation) <= 0.1f;
    if (!poseMatches)
    {
        failure = string.Format(
            "saved pose mismatch; player={0}/{1}; camera={2}/{3}.",
            playerObject.transform.position,
            playerObject.transform.rotation.eulerAngles,
            mainCamera.transform.position,
            mainCamera.transform.rotation.eulerAngles);
        return false;
    }

    return true;
}

private static bool HasSettledWayrestAttributionState(GameManager gameManager, GameObject playerObject)
{
    if (gameManager == null || playerObject == null ||
        !PortableRuntimeV2Config.FrameWorkInstrumentationEnabled ||
        !PortableRuntimeV2FrameWorkDiagnostics.AutomaticCaptureSuppressed ||
        PortableRuntimeV2FrameWorkDiagnostics.IsCapturing ||
        PortableRuntimeV2EnemyPhysicsQueryDiagnostics.IsCapturing ||
        gameManager.StreamingWorld == null ||
        !gameManager.StreamingWorld.IsReady ||
        gameManager.StreamingWorld.IsInit)
    {
        attributionStableFrames = 0;
        lastAttributionReadyFrame = -1;
        return false;
    }

    if (!PortableRuntimeV2SourceTimingQualification.TryGetState(
        out Vector3 qualifiedPosition,
        out int mapPixelX,
        out int mapPixelY,
        out bool settled,
        out bool exterior) ||
        !settled ||
        exterior)
    {
        attributionStableFrames = 0;
        lastAttributionReadyFrame = -1;
        return false;
    }

    Camera mainCamera = gameManager.MainCamera;
    if (mainCamera == null)
    {
        attributionStableFrames = 0;
        lastAttributionReadyFrame = -1;
        return false;
    }

    int frame = Time.frameCount;
    if (frame == lastAttributionReadyFrame)
        return attributionStableFrames >= AttributionStableFramesRequired;

    Vector3 playerPosition = playerObject.transform.position;
    Quaternion playerRotation = playerObject.transform.rotation;
    Vector3 cameraPosition = mainCamera.transform.position;
    Quaternion cameraRotation = mainCamera.transform.rotation;
    bool stationary = lastAttributionReadyFrame >= 0 &&
        frame == lastAttributionReadyFrame + 1 &&
        mapPixelX == lastAttributionMapPixelX &&
        mapPixelY == lastAttributionMapPixelY &&
        Vector3.Distance(playerPosition, lastAttributionPlayerPosition) <= 0.0001f &&
        Quaternion.Angle(playerRotation, lastAttributionPlayerRotation) <= 0.01f &&
        Vector3.Distance(cameraPosition, lastAttributionCameraPosition) <= 0.0001f &&
        Quaternion.Angle(cameraRotation, lastAttributionCameraRotation) <= 0.01f;

    attributionStableFrames = stationary ? attributionStableFrames + 1 : 1;
    lastAttributionReadyFrame = frame;
    lastAttributionPlayerPosition = playerPosition;
    lastAttributionPlayerRotation = playerRotation;
    lastAttributionCameraPosition = cameraPosition;
    lastAttributionCameraRotation = cameraRotation;
    lastAttributionMapPixelX = mapPixelX;
    lastAttributionMapPixelY = mapPixelY;
    return attributionStableFrames >= AttributionStableFramesRequired;
}

private static void FreezeOpenCityWorldTime(DaggerfallUnity dfu)
{
    if (dfu == null || dfu.WorldTime == null)
        throw new InvalidOperationException("Daggerfall WorldTime is not ready for the city_inside fixed control.");

    if (!SessionState.GetBool(OpenCityTimeScaleSetKey, false))
    {
        DaggerfallUI ui = DaggerfallUI.Instance;
        FadeBehaviour fadeBehaviour = ui == null ? null : ui.FadeBehaviour;
        if (fadeBehaviour == null || fadeBehaviour.FadeTargetPanel == null)
            throw new InvalidOperationException("The city_inside HUD fade panel is not ready before the fixed-time freeze.");

        fadeBehaviour.ClearFade();
        if (fadeBehaviour.FadeInProgress || fadeBehaviour.FadeTargetPanel.BackgroundColor.a > 0.001f)
            throw new InvalidOperationException("The city_inside HUD fade did not clear before the fixed-time freeze.");

        SessionState.SetFloat(OpenCityOriginalTimeScaleKey, Time.timeScale);
        Time.timeScale = 0f;
        SessionState.SetBool(OpenCityTimeScaleSetKey, true);
        CaptureOpenCityWorldTime(dfu);
    }

    if (!Mathf.Approximately(Time.timeScale, 0f) ||
        !OpenCityWorldTimeStillMatches(dfu))
    {
        throw new InvalidOperationException("The city_inside fixed time control changed after load; no measurement is valid.");
    }
}

private static bool TryValidateOpenCityControl(
    DaggerfallUnity dfu,
    GameManager gameManager,
    GameObject playerObject,
    bool requireFrozenTime,
    out bool waitingForServices,
    out string failure)
{
    waitingForServices = false;
    failure = null;

    if (dfu == null || dfu.WorldTime == null || gameManager == null || playerObject == null)
    {
        waitingForServices = true;
        return false;
    }

    if (DaggerfallUnity.Settings == null)
    {
        waitingForServices = true;
        return false;
    }
    string gameViewFailure;
    if (!HasFocusedFixed640x480GameView(out gameViewFailure))
    {
        failure = gameViewFailure + "; Unity Screen reports " + Screen.width + "x" + Screen.height + "; " +
            DescribeEditorGameViews();
        return false;
    }
    if (DaggerfallUnity.Settings.AssetInjection)
    {
        failure = "AssetInjection is enabled.";
        return false;
    }
    if (requireFrozenTime && !Mathf.Approximately(Time.timeScale, 0f))
    {
        failure = "Unity Time.timeScale is not frozen at zero for the fixed city-light control.";
        return false;
    }
    if (requireFrozenTime && !OpenCityWorldTimeStillMatches(dfu))
    {
        failure = "WorldTime changed after the fixed city-light control was captured.";
        return false;
    }
    if (requireFrozenTime)
    {
        DaggerfallUI ui = DaggerfallUI.Instance;
        FadeBehaviour fadeBehaviour = ui == null ? null : ui.FadeBehaviour;
        if (fadeBehaviour == null || fadeBehaviour.FadeTargetPanel == null)
        {
            waitingForServices = true;
            return false;
        }
        if (fadeBehaviour.FadeInProgress || fadeBehaviour.FadeTargetPanel.BackgroundColor.a > 0.001f)
        {
            failure = "The city_inside HUD fade is active or still dark after the fixed-time freeze.";
            return false;
        }
    }

    if (gameManager.StreamingWorld == null ||
        !gameManager.StreamingWorld.IsReady ||
        gameManager.StreamingWorld.IsInit)
    {
        waitingForServices = true;
        return false;
    }

    ModManager mods = ModManager.Instance;
    if (mods == null || !mods.Initialized)
    {
        waitingForServices = true;
        return false;
    }
    if (mods.LoadedModCount != 0)
    {
        failure = "ModManager reports " + mods.LoadedModCount + " loaded mods.";
        return false;
    }

    Camera mainCamera = gameManager.MainCamera;
    if (mainCamera == null)
    {
        waitingForServices = true;
        return false;
    }

    Vector3 expectedPlayerPosition = new Vector3(202.0721f, 320.4695f, 672.0899f);
    Quaternion expectedPlayerRotation = Quaternion.Euler(0f, 125.2998f, 0f);
    Vector3 expectedCameraPosition = new Vector3(202.0721f, 321.3695f, 672.0899f);
    Quaternion expectedCameraRotation = Quaternion.Euler(359.5f, 125.2998f, 0f);
    bool poseMatches =
        Vector3.Distance(playerObject.transform.position, expectedPlayerPosition) <= 0.01f &&
        Quaternion.Angle(playerObject.transform.rotation, expectedPlayerRotation) <= 0.1f &&
        Vector3.Distance(mainCamera.transform.position, expectedCameraPosition) <= 0.01f &&
        Quaternion.Angle(mainCamera.transform.rotation, expectedCameraRotation) <= 0.1f;
    if (!poseMatches)
    {
        failure = string.Format(
            "saved pose mismatch; player={0}/{1}; camera={2}/{3}.",
            playerObject.transform.position,
            playerObject.transform.rotation.eulerAngles,
            mainCamera.transform.position,
            mainCamera.transform.rotation.eulerAngles);
        return false;
    }

    return true;
}

private static bool TryValidateLamppControl(
    DaggerfallUnity dfu,
    GameManager gameManager,
    GameObject playerObject,
    bool requireFrozenTime,
    out bool waitingForServices,
    out string failure)
{
    waitingForServices = false;
    failure = null;

    if (dfu == null || dfu.WorldTime == null || gameManager == null || playerObject == null)
    {
        waitingForServices = true;
        return false;
    }
    if (DaggerfallUnity.Settings == null)
    {
        waitingForServices = true;
        return false;
    }
    string gameViewFailure;
    if (!HasFocusedFixed640x480GameView(out gameViewFailure))
    {
        failure = gameViewFailure + "; Unity Screen reports " + Screen.width + "x" + Screen.height + "; " +
            DescribeEditorGameViews();
        return false;
    }
    if (DaggerfallUnity.Settings.AssetInjection)
    {
        failure = "AssetInjection is enabled.";
        return false;
    }
    if (!dfu.WorldTime.Now.IsCityLightsOn)
    {
        failure = "The saved lampp control does not have the stock city-light time gate enabled.";
        return false;
    }
    if (requireFrozenTime && !Mathf.Approximately(Time.timeScale, 0f))
    {
        failure = "Unity Time.timeScale is not frozen at zero for the fixed lampp control.";
        return false;
    }
    if (requireFrozenTime && !OpenCityWorldTimeStillMatches(dfu))
    {
        failure = "WorldTime changed after the fixed lampp control was captured.";
        return false;
    }
    if (requireFrozenTime)
    {
        DaggerfallUI ui = DaggerfallUI.Instance;
        FadeBehaviour fadeBehaviour = ui == null ? null : ui.FadeBehaviour;
        if (fadeBehaviour == null || fadeBehaviour.FadeTargetPanel == null)
        {
            waitingForServices = true;
            return false;
        }
        if (fadeBehaviour.FadeInProgress || fadeBehaviour.FadeTargetPanel.BackgroundColor.a > 0.001f)
        {
            failure = "The lampp HUD fade is active or still dark after the fixed-time freeze.";
            return false;
        }
    }

    if (gameManager.StreamingWorld == null ||
        !gameManager.StreamingWorld.IsReady ||
        gameManager.StreamingWorld.IsInit)
    {
        waitingForServices = true;
        return false;
    }

    ModManager mods = ModManager.Instance;
    if (mods == null || !mods.Initialized)
    {
        waitingForServices = true;
        return false;
    }
    if (mods.LoadedModCount != 0)
    {
        failure = "ModManager reports " + mods.LoadedModCount + " loaded mods.";
        return false;
    }

    Camera mainCamera = gameManager.MainCamera;
    if (mainCamera == null)
    {
        waitingForServices = true;
        return false;
    }

    Vector3 expectedPlayerPosition = new Vector3(136.102f, 320.470f, 610.640f);
    Quaternion expectedPlayerRotation = Quaternion.Euler(0f, 233.70f, 0f);
    Vector3 expectedCameraPosition = new Vector3(136.102f, 321.370f, 610.640f);
    Quaternion expectedCameraRotation = Quaternion.Euler(358.60f, 233.70f, 0f);
    bool poseMatches =
        Vector3.Distance(playerObject.transform.position, expectedPlayerPosition) <= 0.01f &&
        Quaternion.Angle(playerObject.transform.rotation, expectedPlayerRotation) <= 0.25f &&
        Vector3.Distance(mainCamera.transform.position, expectedCameraPosition) <= 0.01f &&
        Quaternion.Angle(mainCamera.transform.rotation, expectedCameraRotation) <= 0.25f;
    if (!poseMatches)
    {
        failure = string.Format(
            "saved pose mismatch; player={0}/{1}; camera={2}/{3}.",
            playerObject.transform.position,
            playerObject.transform.rotation.eulerAngles,
            mainCamera.transform.position,
            mainCamera.transform.rotation.eulerAngles);
        return false;
    }

    if (GetLamppControlPointLight() == null)
    {
        failure = "The exact saved lamp Point Light was not present at its qualified world position.";
        return false;
    }

    return true;
}

private static Light GetLamppControlPointLight()
{
    DaggerfallLight[] wrappers = UnityEngine.Object.FindObjectsOfType<DaggerfallLight>(true);
    Vector3 expectedLampPosition = new Vector3(128.625f, 323.660f, 602.950f);
    for (int i = 0; i < wrappers.Length; i++)
    {
        DaggerfallLight wrapper = wrappers[i];
        if (wrapper == null || wrapper.InteriorLight ||
            wrapper.GetComponentInParent<DaggerfallLocation>() == null)
            continue;

        Light pointLight = wrapper.GetComponent<Light>();
        if (pointLight != null &&
            Vector3.Distance(pointLight.transform.position, expectedLampPosition) <= 0.05f)
            return pointLight;
    }

    return null;
}

private static bool HasSettledLamppState(GameManager gameManager, GameObject playerObject)
{
    if (gameManager == null || playerObject == null ||
        !PortableRuntimeV2Config.FrameWorkInstrumentationEnabled ||
        !PortableRuntimeV2FrameWorkDiagnostics.AutomaticCaptureSuppressed ||
        PortableRuntimeV2FrameWorkDiagnostics.IsCapturing ||
        PortableRuntimeV2EnemyPhysicsQueryDiagnostics.IsCapturing ||
        gameManager.StreamingWorld == null ||
        !gameManager.StreamingWorld.IsReady || gameManager.StreamingWorld.IsInit)
    {
        lamppStableFrames = 0;
        lastLamppReadyFrame = -1;
        return false;
    }

    if (!PortableRuntimeV2SourceTimingQualification.TryGetState(
        out Vector3 qualifiedPosition,
        out int mapPixelX,
        out int mapPixelY,
        out bool settled,
        out bool exterior) ||
        !settled || !exterior)
    {
        lamppStableFrames = 0;
        lastLamppReadyFrame = -1;
        return false;
    }

    Camera mainCamera = gameManager.MainCamera;
    if (mainCamera == null)
    {
        lamppStableFrames = 0;
        lastLamppReadyFrame = -1;
        return false;
    }

    int frame = Time.frameCount;
    if (frame == lastLamppReadyFrame)
        return lamppStableFrames >= OpenCityStableFramesRequired;

    Vector3 playerPosition = playerObject.transform.position;
    Quaternion playerRotation = playerObject.transform.rotation;
    Vector3 cameraPosition = mainCamera.transform.position;
    Quaternion cameraRotation = mainCamera.transform.rotation;
    bool stationary = lastLamppReadyFrame >= 0 &&
        frame == lastLamppReadyFrame + 1 &&
        mapPixelX == lastLamppMapPixelX &&
        mapPixelY == lastLamppMapPixelY &&
        Vector3.Distance(playerPosition, lastLamppPlayerPosition) <= 0.0001f &&
        Quaternion.Angle(playerRotation, lastLamppPlayerRotation) <= 0.01f &&
        Vector3.Distance(cameraPosition, lastLamppCameraPosition) <= 0.0001f &&
        Quaternion.Angle(cameraRotation, lastLamppCameraRotation) <= 0.01f;

    lamppStableFrames = stationary ? lamppStableFrames + 1 : 1;
    lastLamppReadyFrame = frame;
    lastLamppPlayerPosition = playerPosition;
    lastLamppPlayerRotation = playerRotation;
    lastLamppCameraPosition = cameraPosition;
    lastLamppCameraRotation = cameraRotation;
    lastLamppMapPixelX = mapPixelX;
    lastLamppMapPixelY = mapPixelY;
    return lamppStableFrames >= OpenCityStableFramesRequired;
}

private static bool HasSettledOpenCityState(GameManager gameManager, GameObject playerObject)
{
    if (gameManager == null || playerObject == null ||
        !PortableRuntimeV2Config.FrameWorkInstrumentationEnabled ||
        !PortableRuntimeV2FrameWorkDiagnostics.AutomaticCaptureSuppressed ||
        PortableRuntimeV2FrameWorkDiagnostics.IsCapturing ||
        PortableRuntimeV2EnemyPhysicsQueryDiagnostics.IsCapturing ||
        gameManager.StreamingWorld == null ||
        !gameManager.StreamingWorld.IsReady || gameManager.StreamingWorld.IsInit)
    {
        openCityStableFrames = 0;
        lastOpenCityReadyFrame = -1;
        return false;
    }

    if (!PortableRuntimeV2SourceTimingQualification.TryGetState(
        out Vector3 qualifiedPosition,
        out int mapPixelX,
        out int mapPixelY,
        out bool settled,
        out bool exterior) ||
        !settled || !exterior)
    {
        openCityStableFrames = 0;
        lastOpenCityReadyFrame = -1;
        return false;
    }

    Camera mainCamera = gameManager.MainCamera;
    if (mainCamera == null)
    {
        openCityStableFrames = 0;
        lastOpenCityReadyFrame = -1;
        return false;
    }

    int frame = Time.frameCount;
    if (frame == lastOpenCityReadyFrame)
        return openCityStableFrames >= OpenCityStableFramesRequired;

    Vector3 playerPosition = playerObject.transform.position;
    Quaternion playerRotation = playerObject.transform.rotation;
    Vector3 cameraPosition = mainCamera.transform.position;
    Quaternion cameraRotation = mainCamera.transform.rotation;
    bool stationary = lastOpenCityReadyFrame >= 0 &&
        frame == lastOpenCityReadyFrame + 1 &&
        mapPixelX == lastOpenCityMapPixelX &&
        mapPixelY == lastOpenCityMapPixelY &&
        Vector3.Distance(playerPosition, lastOpenCityPlayerPosition) <= 0.0001f &&
        Quaternion.Angle(playerRotation, lastOpenCityPlayerRotation) <= 0.01f &&
        Vector3.Distance(cameraPosition, lastOpenCityCameraPosition) <= 0.0001f &&
        Quaternion.Angle(cameraRotation, lastOpenCityCameraRotation) <= 0.01f;

    openCityStableFrames = stationary ? openCityStableFrames + 1 : 1;
    lastOpenCityReadyFrame = frame;
    lastOpenCityPlayerPosition = playerPosition;
    lastOpenCityPlayerRotation = playerRotation;
    lastOpenCityCameraPosition = cameraPosition;
    lastOpenCityCameraRotation = cameraRotation;
    lastOpenCityMapPixelX = mapPixelX;
    lastOpenCityMapPixelY = mapPixelY;
    return openCityStableFrames >= OpenCityStableFramesRequired;
}

private static bool HasSettledSolidWallState(
    GameManager gameManager,
    GameObject playerObject,
    int targetCount,
    string targetEvidence,
    out string actorComposition)
{
    actorComposition = null;
    if (gameManager == null || playerObject == null || targetCount <= 0 ||
        string.IsNullOrEmpty(targetEvidence) ||
        PortableRuntimeV2FrameWorkDiagnostics.IsCapturing ||
        PortableRuntimeV2EnemyPhysicsQueryDiagnostics.IsCapturing ||
        gameManager.StreamingWorld == null || !gameManager.StreamingWorld.IsReady ||
        gameManager.StreamingWorld.IsInit)
    {
        ResetSolidWallSettling();
        return false;
    }

    if (!PortableRuntimeV2SourceTimingQualification.TryGetState(
        out Vector3 qualifiedPosition,
        out int mapPixelX,
        out int mapPixelY,
        out bool settled,
        out bool exterior) || !settled || !exterior)
    {
        ResetSolidWallSettling();
        return false;
    }

    Camera mainCamera = gameManager.MainCamera;
    if (mainCamera == null)
    {
        ResetSolidWallSettling();
        return false;
    }

    actorComposition = string.Format(
        "enemy:{0},staticNpc:{1},billboard:{2}",
        ActiveGameObjectDatabase.GetActiveEnemyObjects(true).Count(),
        ActiveGameObjectDatabase.GetActiveStaticNPCObjects(true).Count(),
        ActiveGameObjectDatabase.GetActiveBillboardObjects(true).Count());

    int frame = Time.frameCount;
    if (frame == lastSolidWallReadyFrame)
        return solidWallStableFrames >= SolidWallStableFramesRequired;

    Vector3 playerPosition = playerObject.transform.position;
    Quaternion playerRotation = playerObject.transform.rotation;
    Vector3 cameraPosition = mainCamera.transform.position;
    Quaternion cameraRotation = mainCamera.transform.rotation;
    bool stationary = lastSolidWallReadyFrame >= 0 &&
        frame == lastSolidWallReadyFrame + 1 &&
        mapPixelX == lastSolidWallMapPixelX &&
        mapPixelY == lastSolidWallMapPixelY &&
        Vector3.Distance(playerPosition, lastSolidWallPlayerPosition) <= 0.0001f &&
        Quaternion.Angle(playerRotation, lastSolidWallPlayerRotation) <= 0.01f &&
        Vector3.Distance(cameraPosition, lastSolidWallCameraPosition) <= 0.0001f &&
        Quaternion.Angle(cameraRotation, lastSolidWallCameraRotation) <= 0.01f &&
        string.Equals(targetEvidence, lastSolidWallTargetEvidence, StringComparison.Ordinal) &&
        string.Equals(actorComposition, lastSolidWallActorComposition, StringComparison.Ordinal);

    solidWallStableFrames = stationary ? solidWallStableFrames + 1 : 1;
    lastSolidWallReadyFrame = frame;
    lastSolidWallPlayerPosition = playerPosition;
    lastSolidWallPlayerRotation = playerRotation;
    lastSolidWallCameraPosition = cameraPosition;
    lastSolidWallCameraRotation = cameraRotation;
    lastSolidWallMapPixelX = mapPixelX;
    lastSolidWallMapPixelY = mapPixelY;
    lastSolidWallTargetEvidence = targetEvidence;
    lastSolidWallActorComposition = actorComposition;
    return solidWallStableFrames >= SolidWallStableFramesRequired;
}

private static void ResetSolidWallSettling()
{
    lastSolidWallReadyFrame = -1;
    solidWallStableFrames = 0;
    lastSolidWallTargetEvidence = null;
    lastSolidWallActorComposition = null;
}

private static void MonitorOpenCityControl()
{
    try
    {
        DaggerfallUnity dfu = DaggerfallUnity.Instance;
        GameManager gameManager = GameManager.Instance;
        bool waiting = false;
        string failure = null;
        bool controlValid = TryValidateOpenCityControl(
            dfu,
            gameManager,
            gameManager == null ? null : gameManager.PlayerObject,
            true,
            out waiting,
            out failure);
        SaveLoadManager saveLoad = SaveLoadManager.Instance;
        DaggerfallUI ui = DaggerfallUI.Instance;
        bool hudVisible = ui != null && ui.UserInterfaceManager != null &&
            ui.UserInterfaceManager.TopWindow != null &&
            ui.UserInterfaceManager.TopWindow.GetType().Name == "DaggerfallHUD";
        if (dfu == null || !dfu.IsReady || !dfu.IsPathValidated ||
            SceneManager.GetActiveScene().path != "Assets/Scenes/DaggerfallUnityGame.unity" ||
            gameManager == null || !gameManager.IsReady || !gameManager.IsPlayingGame() ||
            gameManager.PlayerEntity == null || !gameManager.PlayerEntity.GodMode ||
            gameManager.PlayerEntity.Name != OpenCityCharacterName ||
            saveLoad == null || !saveLoad.IsReady() || saveLoad.LoadInProgress ||
            !hudVisible || !controlValid)
        {
            string reason = !string.IsNullOrEmpty(failure)
                ? failure
                : waiting ? "A live city control service became unavailable."
                : "The live scene, identity, HUD, or gameplay readiness changed.";
            InvalidateOpenCityControl(reason);
            return;
        }

    }
    catch (Exception ex)
    {
        InvalidateOpenCityControl("Read-only city control monitor failed: " + ex.Message);
    }
}

private static void CaptureOpenCityWorldTime(DaggerfallUnity dfu)
{
    var now = dfu.WorldTime.Now;
    openCityFrozenYear = now.Year;
    openCityFrozenMonth = now.Month;
    openCityFrozenDay = now.Day;
    openCityFrozenHour = now.Hour;
    openCityFrozenMinute = now.Minute;
    openCityFrozenSecond = now.Second;
    SessionState.SetString(OpenCityWorldTimeCaptureKey, now.LongDateTimeString());
}

private static bool OpenCityWorldTimeStillMatches(DaggerfallUnity dfu)
{
    if (dfu == null || dfu.WorldTime == null)
        return false;

    var now = dfu.WorldTime.Now;
    return now.Year == openCityFrozenYear &&
        now.Month == openCityFrozenMonth &&
        now.Day == openCityFrozenDay &&
        now.Hour == openCityFrozenHour &&
        now.Minute == openCityFrozenMinute &&
        Mathf.Abs(now.Second - openCityFrozenSecond) <= 0.001f;
}

private static void InvalidateOpenCityControl(string reason)
{
    if (SessionState.GetString(StageKey, string.Empty) == "invalidated")
        return;

    SessionState.SetString(StageKey, "invalidated");
    SessionState.SetString(ResultKey, "INVALID; city_inside fixed control changed; " + reason);
    PortableRuntimeV2PortableHandheldProfile.TrySetLegacyObjectDistanceCullingQualificationOverride(false);
    RestoreOpenCityControlState();
    Debug.LogWarning("[Codex Load Latest] " + SessionState.GetString(ResultKey, string.Empty));
}

    internal static void RestoreOpenCityControlState()
{
    if (SessionState.GetString(SelectionModeKey, string.Empty) != "city-inside-open-city")
        return;

    if (SessionState.GetBool(OpenCityTimeScaleSetKey, false))
    {
        Time.timeScale = SessionState.GetFloat(OpenCityOriginalTimeScaleKey, 1f);
        SessionState.SetBool(OpenCityTimeScaleSetKey, false);
    }

    if (SessionState.GetBool(AutoCaptureSuppressionSetKey, false))
    {
        PortableRuntimeV2FrameWorkDiagnostics.AutomaticCaptureSuppressed =
            SessionState.GetBool(OriginalAutoCaptureSuppressionKey, false);
        SessionState.SetBool(AutoCaptureSuppressionSetKey, false);
    }

    if (SessionState.GetString(StageKey, string.Empty) == "complete")
    {
        SessionState.SetString(StageKey, "restored");
        SessionState.SetString(
            ResultKey,
            SessionState.GetString(ResultKey, string.Empty) + "; timeScaleAndCaptureOverridesRestored=true");
    }
}

private static void RestoreLatestHouseControlState()
{
    if (!SessionState.GetBool(LatestHouseWorldTimeScaleSetKey, false))
        return;

    WorldTime worldTime = UnityEngine.Object.FindObjectOfType<WorldTime>();
    if (worldTime != null)
        worldTime.TimeScale = SessionState.GetFloat(LatestHouseOriginalWorldTimeScaleKey, 12f);

    GameManager gameManager = GameManager.Instance;
    if (gameManager != null && gameManager.PlayerMotor != null)
        gameManager.PlayerMotor.FreezeMotor = 0f;

    SessionState.SetBool(LatestHouseWorldTimeScaleSetKey, false);
}


private static void OnPlayModeStateChanged(PlayModeStateChange state)
{
    if (state == PlayModeStateChange.ExitingEditMode)
    {
        SessionState.SetBool(SolidWallEnteredPlayModeKey, false);
        ResetSolidWallSettling();
        return;
    }

    if (state == PlayModeStateChange.EnteredPlayMode)
    {
        if (SessionState.GetBool(PendingKey, false) &&
            SessionState.GetString(SelectionModeKey, string.Empty) == "solid-wall-benchmark")
            SessionState.SetBool(SolidWallEnteredPlayModeKey, true);
        return;
    }

    if (state != PlayModeStateChange.ExitingPlayMode)
        return;

    SessionState.SetBool(SolidWallEnteredPlayModeKey, false);
    ResetSolidWallSettling();

    if (SessionState.GetBool(PendingKey, false))
        Fail("Play Mode stopped before latest-save loading completed.");
    else
    {
        RestoreOpenCityControlState();
        RestoreLatestHouseControlState();
    }

    SessionState.SetBool("Codex.DFU.LoadLatest.SolidWallHybridOptIn", false);
    SessionState.SetBool(PcConfigurationModeKey, false);
    PortableRuntimeV2UniversalRmbRuntimePackage.SetRuntimeOptIn(false);
    PortableRuntimeV2UniversalRmbRuntimePackage.EditorBenchmarkTargetProvisioningEnabled = false;
}

private static void Fail(string reason)
{
    wayrestAttributionWaitingForOwnerPose = false;
    SceneManager.sceneLoaded -= OnGameplaySceneLoaded;
    RestoreOpenCityControlState();
    RestoreLatestHouseControlState();
    if (SessionState.GetBool(AutoCaptureSuppressionSetKey, false))
    {
        PortableRuntimeV2FrameWorkDiagnostics.AutomaticCaptureSuppressed =
            SessionState.GetBool(OriginalAutoCaptureSuppressionKey, false);
        SessionState.SetBool(AutoCaptureSuppressionSetKey, false);
    }
    SessionState.SetBool(PendingKey, false);
    SessionState.SetBool(BenchmarkModeKey, false);
    SessionState.SetBool(PcConfigurationModeKey, false);
    SessionState.SetBool("Codex.DFU.LoadLatest.SolidWallHybridOptIn", false);
    PortableRuntimeV2UniversalRmbRuntimePackage.SetRuntimeOptIn(false);
    PortableRuntimeV2UniversalRmbRuntimePackage.EditorBenchmarkTargetProvisioningEnabled = false;
    SessionState.SetString(StageKey, "failed");
    SessionState.SetString(ResultKey, "FAIL; " + reason);
    Debug.LogError("[Codex Load Latest] " + reason);
}


private static void StartPlayModeAndLoadSolidWallBenchmarkSave(bool enableHybridOptIn)
{
    StartPlayModeAndLoadSolidWallBenchmarkSave(enableHybridOptIn, false);
}

private static void StartPlayModeAndLoadSolidWallBenchmarkSave(bool enableHybridOptIn, bool usePcConfiguration)
{
    if (EditorApplication.isPlayingOrWillChangePlaymode)
    {
        Debug.LogError("[Codex Load Latest] Stop Play Mode before starting a benchmark-save run.");
        return;
    }

    if (usePcConfiguration &&
        (DaggerfallUnity.Settings == null || !DaggerfallUnity.Settings.UniversalRmbApplyInEditor))
    {
        Debug.LogError("[Codex Load Latest] Windows Editor ApplyInEditor must be enabled in SettingsManager before this run.");
        return;
    }

    PortableRuntimeV2UniversalRmbRuntimePackage.SetRuntimeOptIn(false);
    PortableRuntimeV2UniversalRmbRuntimePackage.EditorBenchmarkTargetProvisioningEnabled = false;
    SessionState.SetBool(PendingKey, true);
    SessionState.SetBool(BenchmarkModeKey, true);
    SessionState.SetBool(PcConfigurationModeKey, usePcConfiguration);
    SessionState.SetBool("Codex.DFU.LoadLatest.SolidWallHybridOptIn", enableHybridOptIn);
    SessionState.SetString(SelectionModeKey, "solid-wall-benchmark");
    SessionState.SetString(StageKey, WaitingForStartup);
    SessionState.SetString(ResultKey, usePcConfiguration
        ? "Waiting for validated benchmark-save startup through Windows PC configuration."
        : "Waiting for validated benchmark-save startup.");
    SessionState.SetInt(SaveKey, -1);
    SessionState.SetBool(SolidWallEnteredPlayModeKey, false);
    ResetSolidWallSettling();
    deadline = 0;
    EditorApplication.EnterPlaymode();
}


[MenuItem("Daggerfall Tools/Portable Runtime V2/Start Play and Load Solid-Wall Benchmark Save with Experimental Hybrid Opt-in")]
private static void StartPlayModeAndLoadSolidWallBenchmarkSaveWithExperimentalHybridOptIn()
{
    StartPlayModeAndLoadSolidWallBenchmarkSave(true, false);
}
}

[InitializeOnLoad]
internal static class CodexRuntimeEvidenceValidity
{
    private const string InvalidKey = "Codex.DFU.RuntimeEvidence.Invalid";
    private const string ReasonKey = "Codex.DFU.RuntimeEvidence.Reason";
    private const string LoadResultKey = "Codex.DFU.LoadLatest.Result";
    private const string SelectionModeKey = "Codex.DFU.LoadLatest.SelectionMode";
    private const string SolidWallSelectionMode = "solid-wall-benchmark";
    private const string AwaySelectionMode = "away-benchmark";
    private const string AwayReadyMenuPath = "Daggerfall Tools/Portable Runtime V2/Confirm Away View and Mark Runtime Evidence READY";

    static CodexRuntimeEvidenceValidity()
    {
        EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
        EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
        UnityEditor.Compilation.CompilationPipeline.compilationStarted -= OnCompilationStarted;
        UnityEditor.Compilation.CompilationPipeline.compilationStarted += OnCompilationStarted;
        AssemblyReloadEvents.beforeAssemblyReload -= OnBeforeAssemblyReload;
        AssemblyReloadEvents.beforeAssemblyReload += OnBeforeAssemblyReload;

        if (EditorApplication.isPlayingOrWillChangePlaymode)
            Invalidate("Editor assembly/domain reloaded during Play Mode or its transition.");
    }

    public static bool IsInvalid
    {
        get { return SessionState.GetBool(InvalidKey, true); }
    }

    public static string GetStatus()
    {
        string reason = SessionState.GetString(ReasonKey, "No qualified benchmark view has been confirmed in this Editor session.");
        return IsInvalid ? "INVALID; " + reason : "READY; " + reason;
    }

    public static void MarkReadyAfterQualifiedBenchmarkViewConfirmation()
    {
        MarkReadyAfterQualifiedBenchmarkViewConfirmation(SolidWallSelectionMode);
    }

    private static void MarkReadyAfterQualifiedBenchmarkViewConfirmation(string expectedSelectionMode)
    {
        if (!EditorApplication.isPlaying || EditorApplication.isCompiling)
            throw new InvalidOperationException("A healthy Play session is required before marking runtime evidence READY.");

        string result = SessionState.GetString(LoadResultKey, string.Empty);
        string selectionMode = SessionState.GetString(SelectionModeKey, string.Empty);
        if (!IsSupportedBenchmarkSelectionMode(expectedSelectionMode) ||
            !result.StartsWith("PASS;", StringComparison.Ordinal) ||
            !string.Equals(selectionMode, expectedSelectionMode, StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                "The matching qualified " + expectedSelectionMode +
                " benchmark startup helper has not passed in this Play session.");
        }

        int targetCount;
        string stockEvidence;
        if (!DaggerfallWorkshop.PortableRuntimeV2.Editor.PortableRuntimeV2UniversalRmbAbaCaptureController
                .TryValidateProvisionedStockTargets(out targetCount, out stockEvidence))
        {
            throw new InvalidOperationException(
                "The " + expectedSelectionMode +
                " view cannot be marked READY without its provisioned exact-Stock target profile: " +
                stockEvidence);
        }

        SessionState.SetString(
            ReasonKey,
            "Qualified " + expectedSelectionMode +
            " benchmark startup passed; its saved view was visually confirmed; " +
            stockEvidence);
        SessionState.SetBool(InvalidKey, false);
    }

    internal static bool IsSupportedBenchmarkSelectionMode(string selectionMode)
    {
        return string.Equals(selectionMode, SolidWallSelectionMode, StringComparison.Ordinal) ||
            string.Equals(selectionMode, AwaySelectionMode, StringComparison.Ordinal);
    }

    [MenuItem("Daggerfall Tools/Portable Runtime V2/Confirm Solid-Wall View and Mark Runtime Evidence READY")]
    private static void ConfirmSolidWallViewAndMarkReady()
    {
        MarkReadyAfterQualifiedBenchmarkViewConfirmation(SolidWallSelectionMode);
        Debug.Log("[Codex Runtime Evidence] " + GetStatus());
    }

    [MenuItem(AwayReadyMenuPath)]
    private static void ConfirmAwayViewAndMarkReady()
    {
        MarkReadyAfterQualifiedBenchmarkViewConfirmation(AwaySelectionMode);
        Debug.Log("[Codex Runtime Evidence] " + GetStatus());
    }

    [MenuItem(AwayReadyMenuPath, true)]
    private static bool ValidateConfirmAwayViewAndMarkReady()
    {
        return EditorApplication.isPlaying &&
            !EditorApplication.isCompiling &&
            string.Equals(
                SessionState.GetString(SelectionModeKey, string.Empty),
                AwaySelectionMode,
                StringComparison.Ordinal) &&
            SessionState.GetString(LoadResultKey, string.Empty)
                .StartsWith("PASS;", StringComparison.Ordinal);
    }

    [MenuItem("Daggerfall Tools/Portable Runtime V2/Log Runtime Evidence Session Status")]
    private static void LogStatus()
    {
        Debug.Log("[Codex Runtime Evidence] " + GetStatus());
    }

    private static void OnCompilationStarted(object context)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            Invalidate("C# compilation started during Play Mode or its transition.");
    }

    private static void OnBeforeAssemblyReload()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            Invalidate("Assembly/domain reload started during Play Mode or its transition.");
    }

    private static void OnPlayModeStateChanged(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.ExitingEditMode ||
            state == PlayModeStateChange.EnteredPlayMode ||
            state == PlayModeStateChange.ExitingPlayMode ||
            state == PlayModeStateChange.EnteredEditMode)
        {
            Invalidate("Play/Stop transition invalidated the previous READY state.");
        }
    }

    private static void Invalidate(string reason)
    {
        SessionState.SetBool(InvalidKey, true);
        SessionState.SetString(ReasonKey, reason);
    }
}
internal sealed class CodexLatestSaveIdentityWindow : EditorWindow
{
    private string expectedSaveName;
    private string expectedCharacterName;
    private int expectedSaveKey = -1;

    [MenuItem("Daggerfall Tools/Portable Runtime V2/Latest Save Identity Settings...")]
    private static void OpenWindow()
    {
        CodexLatestSaveIdentityWindow window = GetWindow<CodexLatestSaveIdentityWindow>("Latest Save Identity");
        window.minSize = new Vector2(410f, 210f);
        window.LoadPreferences();
    }

    private void OnEnable()
    {
        LoadPreferences();
    }

    private void LoadPreferences()
    {
        expectedSaveName = EditorPrefs.GetString(CodexStartAndLoadLatestSave.ExpectedSaveNamePreferenceKey, string.Empty);
        expectedCharacterName = EditorPrefs.GetString(CodexStartAndLoadLatestSave.ExpectedCharacterPreferenceKey, string.Empty);
        expectedSaveKey = EditorPrefs.GetInt(CodexStartAndLoadLatestSave.ExpectedSaveKeyPreferenceKey, -1);
    }

    private void OnGUI()
    {
        EditorGUILayout.LabelField("Optional latest-save identity gate", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "The command still loads the most recent save and logs its actual key, saveName, and character. Nonblank fields validate the selected identity before gameplay loading. Use -1 for any save key.",
            MessageType.Info);

        expectedSaveName = EditorGUILayout.TextField("Expected saveName", expectedSaveName ?? string.Empty);
        expectedCharacterName = EditorGUILayout.TextField("Expected character", expectedCharacterName ?? string.Empty);
        expectedSaveKey = EditorGUILayout.IntField("Expected save key (-1 = any)", expectedSaveKey);

        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("Apply expectation"))
                SavePreferences();

            if (GUILayout.Button("Clear expectation"))
            {
                expectedSaveName = string.Empty;
                expectedCharacterName = string.Empty;
                expectedSaveKey = -1;
                SavePreferences();
            }
        }

        int lastKey = SessionState.GetInt(CodexStartAndLoadLatestSave.SaveKeyPreferenceKey, -1);
        string lastName = SessionState.GetString(CodexStartAndLoadLatestSave.SaveNamePreferenceKey, string.Empty);
        string lastCharacter = SessionState.GetString(CodexStartAndLoadLatestSave.CharacterPreferenceKey, string.Empty);
        EditorGUILayout.LabelField("Last selected", string.Format("key={0}; saveName={1}; character={2}", lastKey, lastName, lastCharacter));
    }

    private void SavePreferences()
    {
        expectedSaveName = (expectedSaveName ?? string.Empty).Trim();
        expectedCharacterName = (expectedCharacterName ?? string.Empty).Trim();
        EditorPrefs.SetString(CodexStartAndLoadLatestSave.ExpectedSaveNamePreferenceKey, expectedSaveName);
        EditorPrefs.SetString(CodexStartAndLoadLatestSave.ExpectedCharacterPreferenceKey, expectedCharacterName);
        EditorPrefs.SetInt(CodexStartAndLoadLatestSave.ExpectedSaveKeyPreferenceKey, expectedSaveKey);
        Debug.Log(string.Format(
            "[Codex Load Latest] Expected identity set: saveName={0}; character={1}; key={2}",
            string.IsNullOrEmpty(expectedSaveName) ? "<any>" : expectedSaveName,
            string.IsNullOrEmpty(expectedCharacterName) ? "<any>" : expectedCharacterName,
            expectedSaveKey < 0 ? "<any>" : expectedSaveKey.ToString()));
    }
}
