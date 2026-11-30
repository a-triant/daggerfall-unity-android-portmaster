#if UNITY_EDITOR
using System;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Serialization;
using DaggerfallWorkshop.PortableRuntimeV2;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

[InitializeOnLoad]
internal static class PortableRuntimeV2LegacyCullerQualificationMenu
{
    private const string EnableMenuPath =
        "Daggerfall Tools/Portable Runtime V2/Legacy Object Culling/Enable Wayrest Qualification";
    private const string EnableWayrestDungeonBlocksMenuPath =
        "Daggerfall Tools/Portable Runtime V2/Legacy Object Culling/Enable Wayrest Enemy + DungeonBlock Qualification";
    private const string EnableCityMenuPath =
        "Daggerfall Tools/Portable Runtime V2/Legacy Object Culling/Enable city_inside Qualification";
    private const string FinishCityMenuPath =
        "Daggerfall Tools/Portable Runtime V2/Legacy Object Culling/Finish city_inside Qualification and Restore Time";
    private const string LogCityRestoreGateMenuPath =
        "Daggerfall Tools/Portable Runtime V2/Legacy Object Culling/Log city_inside Time Restore Gate";
    private const string DisableMenuPath =
        "Daggerfall Tools/Portable Runtime V2/Legacy Object Culling/Disable Qualification and Restore";

    static PortableRuntimeV2LegacyCullerQualificationMenu()
    {
        EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
        AssemblyReloadEvents.beforeAssemblyReload += ResetOverride;
    }

    [MenuItem(EnableMenuPath)]
    private static void Enable()
    {
        if (!IsWayrestQualificationReady() ||
            !PortableRuntimeV2PortableHandheldProfile.TrySetLegacyObjectDistanceCullingQualificationOverride(true))
        {
            Debug.LogWarning("Legacy object culling qualification was not enabled: the validated Wayrest insidee session or the active RK profile/settings gate is missing.");
            return;
        }

        Debug.Log("Legacy object culling development qualification enabled for the validated Wayrest insidee session. The normal setting is unchanged; the manager will apply its stock Android ranges and category schedule.");
    }

    [MenuItem(EnableWayrestDungeonBlocksMenuPath)]
    private static void EnableWayrestDungeonBlocks()
    {
        int enemyAndDungeonBlockMask =
            (1 << (int)CulledGameObjectCategory.Enemy) |
            (1 << (int)CulledGameObjectCategory.DungeonBlock);
        if (!IsWayrestQualificationReady() ||
            !PortableRuntimeV2PortableHandheldProfile.TrySetLegacyObjectDistanceCullingQualificationCategoryMask(
                enemyAndDungeonBlockMask) ||
            !PortableRuntimeV2PortableHandheldProfile.TrySetLegacyObjectDistanceCullingQualificationOverride(true))
        {
            PortableRuntimeV2PortableHandheldProfile.TrySetLegacyObjectDistanceCullingQualificationOverride(false);
            Debug.LogWarning("Enemy plus DungeonBlock culling qualification was not enabled: the validated Wayrest insidee session, zero-owner OFF state, or active RK profile/settings gate is missing.");
            return;
        }

        Debug.Log("Mature Enemy plus selective DungeonBlock culling development qualification enabled for the validated Wayrest insidee session. Other mature categories remain off; the RDB array mode and normal object-culling setting are unchanged.");
    }

    [MenuItem(EnableCityMenuPath)]
    private static void EnableCity()
    {
        if (!IsCityQualificationReady() ||
            !PortableRuntimeV2PortableHandheldProfile.TrySetLegacyObjectDistanceCullingQualificationOverride(true))
        {
            Debug.LogWarning("Legacy object culling qualification was not enabled: the fixed city_inside control, OFF ownership state, or full non-block category mask is missing.");
            return;
        }

        Debug.Log("Legacy object culling development qualification enabled for the validated city_inside open-city control. TimeScale remains zero and the saved WorldTime is unchanged.");
    }

    [MenuItem(FinishCityMenuPath)]
    private static void FinishCity()
    {
        if (!IsCityControlRestorable())
        {
            Debug.LogWarning("city_inside time/capture overrides were kept in place because culling is active or still owns objects.");
            return;
        }

        CodexStartAndLoadLatestSave.RestoreOpenCityControlState();
        Debug.Log("city_inside qualification ended after OFF restoration; the original Unity TimeScale and automatic-capture state were restored. Saved WorldTime was not written.");
    }

    [MenuItem(LogCityRestoreGateMenuPath)]
    private static void LogCityRestoreGate()
    {
        CulledGameObjectManager manager = CulledGameObjectManager.Instance;
        string managerState = "missing";
        if (manager != null)
        {
            CulledGameObjectManager.DiagnosticSnapshot snapshot = manager.GetDiagnosticSnapshot();
            managerState = string.Format(
                "enabled={0}; settingsAvailable={1}; cullingSetting={2}; logicallyEnabled={3}; owned={4} " +
                "(billboards={5}, spawners={6}, enemies={7}, dungeonBlocks={8}, doors={9}, npcs={10}, loot={11}, unknown={12})",
                snapshot.ManagerEnabled,
                snapshot.SettingsAvailable,
                snapshot.EnableObjectCulling,
                snapshot.LogicallyEnabled,
                snapshot.OwnedObjects,
                snapshot.OwnedBillboards,
                snapshot.OwnedFoeSpawners,
                snapshot.OwnedEnemies,
                snapshot.OwnedDungeonBlocks,
                snapshot.OwnedActionDoors,
                snapshot.OwnedStaticNPCs,
                snapshot.OwnedLoot,
                snapshot.OwnedUnknown);
        }

        Debug.Log(string.Format(
            "[city_inside restore gate] playing={0}; scene={1}; selection={2}; stage={3}; legacyCullingOverride={4}; " +
            "timeScale={5}; manager={6}",
            EditorApplication.isPlaying,
            SceneManager.GetActiveScene().path,
            SessionState.GetString("Codex.DFU.LoadLatest.SelectionMode", string.Empty),
            SessionState.GetString("Codex.DFU.LoadLatest.Stage", string.Empty),
            PortableRuntimeV2PortableHandheldProfile.IsLegacyObjectDistanceCullingQualificationOverrideActive,
            Time.timeScale,
            managerState));
    }

    [MenuItem(LogCityRestoreGateMenuPath, true)]
    private static bool ValidateLogCityRestoreGate()
    {
        return EditorApplication.isPlaying &&
            SceneManager.GetActiveScene().path == "Assets/Scenes/DaggerfallUnityGame.unity" &&
            string.Equals(
                SessionState.GetString("Codex.DFU.LoadLatest.SelectionMode", string.Empty),
                "city-inside-open-city",
                StringComparison.Ordinal);
    }

    [MenuItem(EnableMenuPath, true)]
    private static bool ValidateEnable()
    {
        return !PortableRuntimeV2PortableHandheldProfile.IsLegacyObjectDistanceCullingQualificationOverrideActive &&
            IsWayrestQualificationReady();
    }

    [MenuItem(EnableWayrestDungeonBlocksMenuPath, true)]
    private static bool ValidateEnableWayrestDungeonBlocks()
    {
        return !PortableRuntimeV2PortableHandheldProfile.IsLegacyObjectDistanceCullingQualificationOverrideActive &&
            IsWayrestQualificationReady();
    }

    [MenuItem(EnableCityMenuPath, true)]
    private static bool ValidateEnableCity()
    {
        return !PortableRuntimeV2PortableHandheldProfile.IsLegacyObjectDistanceCullingQualificationOverrideActive &&
            IsCityQualificationReady();
    }

    [MenuItem(FinishCityMenuPath, true)]
    private static bool ValidateFinishCity()
    {
        return IsCityControlRestorable();
    }

    [MenuItem(DisableMenuPath)]
    private static void Disable()
    {
        PortableRuntimeV2PortableHandheldProfile.TrySetLegacyObjectDistanceCullingQualificationOverride(false);
        Debug.Log("Legacy object culling development qualification disabled. The manager will restore all objects it owns on its next Update.");
    }

    [MenuItem(DisableMenuPath, true)]
    private static bool ValidateDisable()
    {
        if (!EditorApplication.isPlaying)
            return false;

        if (PortableRuntimeV2PortableHandheldProfile.IsLegacyObjectDistanceCullingQualificationOverrideActive)
            return true;

        if (PortableRuntimeV2PortableHandheldProfile.IsLegacyObjectDistanceCullingQualificationOverrideSpecified ||
            DaggerfallUnity.Settings == null)
            return false;

        return PortableRuntimeV2PortableHandheldProfile.ShouldRunLegacyObjectDistanceCullingProduction(
            DaggerfallUnity.Settings.EnableObjectCulling,
            PortableRuntimeV2PortableHandheldProfile.IsActive,
            PortableRuntimeV2RK3326Profile.IsActive);
    }

    private static bool IsWayrestQualificationReady()
    {
        if (!EditorApplication.isPlaying ||
            SceneManager.GetActiveScene().path != "Assets/Scenes/DaggerfallUnityGame.unity" ||
            !PortableRuntimeV2RK3326Profile.IsActive ||
            DaggerfallUnity.Settings == null || !DaggerfallUnity.Settings.EnableObjectCulling ||
            DaggerfallUnity.Instance == null || !DaggerfallUnity.Instance.IsReady ||
            !DaggerfallUnity.Instance.IsPathValidated)
            return false;

        GameManager gameManager = GameManager.Instance;
        SaveLoadManager saveLoad = SaveLoadManager.Instance;
        DaggerfallUI ui = DaggerfallUI.Instance;
        if (gameManager == null || !gameManager.IsReady || !gameManager.IsPlayingGame() ||
            gameManager.PlayerEntity == null || !gameManager.PlayerEntity.GodMode ||
            saveLoad == null || !saveLoad.IsReady() || saveLoad.LoadInProgress ||
            gameManager.StreamingWorld == null || !gameManager.StreamingWorld.IsReady || gameManager.StreamingWorld.IsInit ||
            ui == null || ui.UserInterfaceManager == null || ui.UserInterfaceManager.TopWindow == null ||
            ui.UserInterfaceManager.TopWindow.GetType().Name != "DaggerfallHUD" ||
            Screen.width != 640 || Screen.height != 480)
            return false;

        return string.Equals(
                SessionState.GetString("Codex.DFU.LoadLatest.Stage", string.Empty),
                "complete",
                StringComparison.Ordinal) &&
            SessionState.GetString("Codex.DFU.LoadLatest.Result", string.Empty).StartsWith("PASS;", StringComparison.Ordinal) &&
            string.Equals(SessionState.GetString("Codex.DFU.LoadLatest.SaveName", string.Empty), "insidee", StringComparison.Ordinal) &&
            string.Equals(SessionState.GetString("Codex.DFU.LoadLatest.Character", string.Empty), "Helseth S'tham", StringComparison.Ordinal);
    }

    private static bool IsCityQualificationReady()
    {
        if (!EditorApplication.isPlaying ||
            SceneManager.GetActiveScene().path != "Assets/Scenes/DaggerfallUnityGame.unity" ||
            !PortableRuntimeV2RK3326Profile.IsActive ||
            DaggerfallUnity.Settings == null || !DaggerfallUnity.Settings.EnableObjectCulling ||
            DaggerfallUnity.Instance == null || !DaggerfallUnity.Instance.IsReady ||
            !DaggerfallUnity.Instance.IsPathValidated || DaggerfallUnity.Instance.WorldTime == null ||
            !Mathf.Approximately(Time.timeScale, 0f) ||
            !string.Equals(
                DaggerfallUnity.Instance.WorldTime.Now.LongDateTimeString(),
                SessionState.GetString(CodexStartAndLoadLatestSave.OpenCityWorldTimeCaptureKey, string.Empty),
                StringComparison.Ordinal))
            return false;

        GameManager gameManager = GameManager.Instance;
        SaveLoadManager saveLoad = SaveLoadManager.Instance;
        DaggerfallUI ui = DaggerfallUI.Instance;
        if (gameManager == null || !gameManager.IsReady || !gameManager.IsPlayingGame() ||
            gameManager.IsPlayerInside || gameManager.PlayerEntity == null || !gameManager.PlayerEntity.GodMode ||
            saveLoad == null || !saveLoad.IsReady() || saveLoad.LoadInProgress ||
            gameManager.StreamingWorld == null || !gameManager.StreamingWorld.IsReady || gameManager.StreamingWorld.IsInit ||
            ui == null || ui.UserInterfaceManager == null || ui.UserInterfaceManager.TopWindow == null ||
            ui.UserInterfaceManager.TopWindow.GetType().Name != "DaggerfallHUD" ||
            Screen.width != 640 || Screen.height != 480 ||
            !PortableRuntimeV2Config.FrameWorkInstrumentationEnabled ||
            !PortableRuntimeV2FrameWorkDiagnostics.AutomaticCaptureSuppressed ||
            PortableRuntimeV2FrameWorkDiagnostics.IsCapturing ||
            PortableRuntimeV2EnemyPhysicsQueryDiagnostics.IsCapturing)
            return false;

        if (!string.Equals(
                SessionState.GetString("Codex.DFU.LoadLatest.Stage", string.Empty),
                "complete",
                StringComparison.Ordinal) ||
            !SessionState.GetString("Codex.DFU.LoadLatest.Result", string.Empty).StartsWith("PASS;", StringComparison.Ordinal) ||
            !string.Equals(
                SessionState.GetString("Codex.DFU.LoadLatest.SelectionMode", string.Empty),
                "city-inside-open-city",
                StringComparison.Ordinal) ||
            !string.Equals(
                SessionState.GetString("Codex.DFU.LoadLatest.SaveName", string.Empty),
                CodexStartAndLoadLatestSave.OpenCitySaveName,
                StringComparison.Ordinal) ||
            !string.Equals(
                SessionState.GetString("Codex.DFU.LoadLatest.Character", string.Empty),
                CodexStartAndLoadLatestSave.OpenCityCharacterName,
                StringComparison.Ordinal) ||
            PortableRuntimeV2PortableHandheldProfile.LegacyObjectDistanceCullingQualificationCategoryMask !=
                PortableRuntimeV2PortableHandheldProfile.LegacyObjectDistanceCullingQualificationAllNonBlockMask)
            return false;

        CulledGameObjectManager manager = CulledGameObjectManager.Instance;
        if (manager == null)
            return false;

        CulledGameObjectManager.DiagnosticSnapshot snapshot = manager.GetDiagnosticSnapshot();
        return snapshot.OwnedObjects == 0 &&
            snapshot.OwnedDungeonBlocks == 0 &&
            snapshot.OwnedUnknown == 0;
    }

    private static bool IsCityControlRestorable()
    {
        if (!EditorApplication.isPlaying ||
            !string.Equals(
                SessionState.GetString("Codex.DFU.LoadLatest.SelectionMode", string.Empty),
                "city-inside-open-city",
                StringComparison.Ordinal) ||
            !string.Equals(
                SessionState.GetString("Codex.DFU.LoadLatest.Stage", string.Empty),
                "complete",
                StringComparison.Ordinal) ||
            PortableRuntimeV2PortableHandheldProfile.IsLegacyObjectDistanceCullingQualificationOverrideActive)
            return false;

        CulledGameObjectManager manager = CulledGameObjectManager.Instance;
        if (manager == null)
            return false;

        CulledGameObjectManager.DiagnosticSnapshot snapshot = manager.GetDiagnosticSnapshot();
        return snapshot.OwnedObjects == 0 && snapshot.OwnedDungeonBlocks == 0 && snapshot.OwnedUnknown == 0;
    }

    private static void OnPlayModeStateChanged(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.ExitingPlayMode)
            ResetOverride();
    }

    private static void ResetOverride()
    {
        CulledGameObjectManager manager = CulledGameObjectManager.Instance;
        if (manager != null)
            manager.RestoreAllCulledObjectsForEditorLifecycle();

        PortableRuntimeV2PortableHandheldProfile.ResetLegacyObjectDistanceCullingQualificationOverrideToBuildDefault();
        CodexStartAndLoadLatestSave.RestoreOpenCityControlState();
    }
}
#endif
