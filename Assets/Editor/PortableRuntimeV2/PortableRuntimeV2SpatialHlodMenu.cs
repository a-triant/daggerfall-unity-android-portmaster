#if UNITY_EDITOR
using System;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Serialization;
using DaggerfallWorkshop.PortableRuntimeV2;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DaggerfallWorkshop
{
    internal static class PortableRuntimeV2SpatialHlodMenu
    {
        private const string MenuRoot = "Daggerfall Tools/Portable Runtime V2/Experimental City HLOD/";
        private const string RestoreCityMovementTimeMenuPath =
            MenuRoot + "Restore city_inside Time for Bounded HLOD Movement";
        private const string CaptureSuppressionRestorePendingKey =
            "PortableRuntimeV2.Experimental.CitySpatialHlod.CaptureSuppressionRestorePending";
        private const int DaggerfallCityMapId = 1291010263;
        private const float NearTestDistanceFromPageBounds = 120f;
        private static bool hasCapturedFarPose;
        private static int capturedFarWorldX;
        private static int capturedFarWorldZ;
        private static int capturedFarMapPixelX;
        private static int capturedFarMapPixelY;
        private static PlayerMouseLook cameraProbe;
        private static float cameraProbeOriginalYaw;
        private static float cameraProbeOriginalPitch;
        private static Vector3 cameraProbePlayerPosition;

        static PortableRuntimeV2SpatialHlodMenu()
        {
            EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
        }

        [MenuItem(MenuRoot + "Enable for Play Session")]
        private static void EnableForPlaySession()
        {
            PortableRuntimeV2SpatialHlodController.SetEditorSessionOptIn(true);
            Debug.Log("[V2_SPATIAL_HLOD] Enabled for the next/current Editor Play session.");
        }

        [MenuItem(MenuRoot + "Disable and Restore Stock")]
        private static void DisableAndRestoreStock()
        {
            PortableRuntimeV2SpatialHlodController.SetEditorSessionOptIn(false);
            RestoreAutomaticCaptureSuppression();
            Debug.Log("[V2_SPATIAL_HLOD] Disabled; stock presentation restoration was requested.");
        }

        [MenuItem(MenuRoot + "Log Current State")]
        private static void LogCurrentState()
        {
            Debug.Log(PortableRuntimeV2SpatialHlodController.GetDiagnosticStatus());
        }

        [MenuItem(RestoreCityMovementTimeMenuPath)]
        private static void RestoreCityMovementTime()
        {
            string blocker = GetCityMovementTimeRestoreBlocker();
            if (!string.IsNullOrEmpty(blocker))
            {
                Debug.LogWarning("[V2_SPATIAL_HLOD] Bounded movement time restore blocked: " + blocker);
                return;
            }

            global::CodexStartAndLoadLatestSave.RestoreOpenCityControlState();
            // The city helper restores its pre-save suppression preference as
            // part of releasing the frozen control. Hold auto-capture off
            // during the bounded movement/rotation probe, then restore that
            // original preference when HLOD is disabled or Play Mode ends.
            SessionState.SetBool(CaptureSuppressionRestorePendingKey, true);
            PortableRuntimeV2FrameWorkDiagnostics.AutomaticCaptureSuppressed = true;
            Debug.Log(
                "[V2_SPATIAL_HLOD] Bounded movement time restored from the city_inside helper. " +
                "The stock billboard culler remains its owner; saved WorldTime and save data were not written.");
        }

        private static void OnPlayModeStateChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.EnteredEditMode)
                RestoreAutomaticCaptureSuppression();
        }

        private static void RestoreAutomaticCaptureSuppression()
        {
            if (!SessionState.GetBool(CaptureSuppressionRestorePendingKey, false))
                return;

            PortableRuntimeV2FrameWorkDiagnostics.AutomaticCaptureSuppressed =
                SessionState.GetBool(
                    global::CodexStartAndLoadLatestSave.OriginalAutoCaptureSuppressionKey,
                    false);
            SessionState.SetBool(CaptureSuppressionRestorePendingKey, false);
        }

        [MenuItem(RestoreCityMovementTimeMenuPath, true)]
        private static bool ValidateRestoreCityMovementTime()
        {
            return EditorApplication.isPlaying &&
                SceneManager.GetActiveScene().path == "Assets/Scenes/DaggerfallUnityGame.unity" &&
                string.Equals(
                    SessionState.GetString("Codex.DFU.LoadLatest.SelectionMode", string.Empty),
                    "city-inside-open-city",
                    StringComparison.Ordinal);
        }

        [MenuItem(MenuRoot + "Validation/Capture FAR Pose and Teleport NEAR")]
        private static void CaptureFarPoseAndTeleportNear()
        {
            if (hasCapturedFarPose)
            {
                Debug.Log("[V2_SPATIAL_HLOD_TEST] A FAR pose is already captured for this Play session.");
                return;
            }

            string blocker = GetCityTeleportBlocker(true);
            if (!string.IsNullOrEmpty(blocker))
            {
                Debug.Log("[V2_SPATIAL_HLOD_TEST] FAR-to-NEAR request blocked: " + blocker);
                return;
            }

            GameManager gameManager = GameManager.Instance;
            PlayerGPS playerGps = gameManager.PlayerGPS;
            var mapPixel = playerGps.CurrentMapPixel;
            if (playerGps.CurrentMapID != DaggerfallCityMapId)
            {
                Debug.Log("[V2_SPATIAL_HLOD_TEST] FAR pose is not in the expected Daggerfall City map id.");
                return;
            }

            if (!TryBuildNearTarget(gameManager, out int targetWorldX, out int targetWorldZ,
                    out float predictedDistance, out string targetError))
            {
                Debug.Log("[V2_SPATIAL_HLOD_TEST] NEAR target rejected: " + targetError);
                return;
            }

            capturedFarWorldX = playerGps.WorldX;
            capturedFarWorldZ = playerGps.WorldZ;
            capturedFarMapPixelX = mapPixel.X;
            capturedFarMapPixelY = mapPixel.Y;
            hasCapturedFarPose = true;

            Debug.LogFormat(
                "[V2_SPATIAL_HLOD_TEST] CAPTURED_FAR world={0},{1} mapPixel={2},{3} mapId={4}; " +
                "teleporting through StreamingWorld to NEAR world={5},{6} predictedBoundsDistance={7:F1}m",
                capturedFarWorldX, capturedFarWorldZ, mapPixel.X, mapPixel.Y, playerGps.CurrentMapID,
                targetWorldX, targetWorldZ, predictedDistance);
            gameManager.StreamingWorld.TeleportToWorldCoordinates(targetWorldX, targetWorldZ);
        }

        [MenuItem(MenuRoot + "Validation/Return to Captured FAR Pose")]
        private static void ReturnToCapturedFarPose()
        {
            if (!hasCapturedFarPose)
            {
                Debug.Log("[V2_SPATIAL_HLOD_TEST] No FAR pose has been captured in this Play session.");
                return;
            }

            string blocker = GetCityTeleportBlocker(false);
            if (!string.IsNullOrEmpty(blocker))
            {
                Debug.Log("[V2_SPATIAL_HLOD_TEST] Return-to-FAR request blocked: " + blocker);
                return;
            }

            GameManager gameManager = GameManager.Instance;
            Debug.LogFormat(
                "[V2_SPATIAL_HLOD_TEST] Returning through StreamingWorld to captured FAR world={0},{1} mapPixel={2},{3}.",
                capturedFarWorldX, capturedFarWorldZ, capturedFarMapPixelX, capturedFarMapPixelY);
            gameManager.StreamingWorld.TeleportToWorldCoordinates(capturedFarWorldX, capturedFarWorldZ);
        }

        [MenuItem(MenuRoot + "Validation/Teleport NEAR from Captured FAR Pose")]
        private static void TeleportNearFromCapturedFarPose()
        {
            if (!hasCapturedFarPose)
            {
                Debug.Log("[V2_SPATIAL_HLOD_TEST] No FAR pose has been captured in this Play session.");
                return;
            }

            string blocker = GetCityTeleportBlocker(true);
            if (!string.IsNullOrEmpty(blocker))
            {
                Debug.Log("[V2_SPATIAL_HLOD_TEST] FAR-to-NEAR request blocked: " + blocker);
                return;
            }

            GameManager gameManager = GameManager.Instance;
            if (!TryBuildNearTarget(gameManager, out int targetWorldX, out int targetWorldZ,
                    out float predictedDistance, out string targetError))
            {
                Debug.Log("[V2_SPATIAL_HLOD_TEST] NEAR target rejected: " + targetError);
                return;
            }

            Debug.LogFormat(
                "[V2_SPATIAL_HLOD_TEST] Returning through StreamingWorld to NEAR world={0},{1} " +
                "predictedBoundsDistance={2:F1}m (FAR start remains {3},{4}).",
                targetWorldX, targetWorldZ, predictedDistance, capturedFarWorldX, capturedFarWorldZ);
            gameManager.StreamingWorld.TeleportToWorldCoordinates(targetWorldX, targetWorldZ);
        }

        [MenuItem(MenuRoot + "Validation/Rotate Camera 90 Degrees In Place")]
        private static void RotateCameraInPlaceForHlodCheck()
        {
            if (cameraProbe != null)
            {
                Debug.Log("[V2_SPATIAL_HLOD_TEST] A camera rotation probe is already active; restore its facing first.");
                return;
            }

            string blocker = GetCityTeleportBlocker(true);
            if (!string.IsNullOrEmpty(blocker))
            {
                Debug.Log("[V2_SPATIAL_HLOD_TEST] Camera rotation probe blocked: " + blocker);
                return;
            }

            GameManager gameManager = GameManager.Instance;
            cameraProbe = gameManager.PlayerController.GetComponentInChildren<PlayerMouseLook>();
            if (cameraProbe == null)
            {
                Debug.Log("[V2_SPATIAL_HLOD_TEST] PlayerMouseLook is missing; no camera rotation was applied.");
                return;
            }

            cameraProbeOriginalYaw = cameraProbe.Yaw;
            cameraProbeOriginalPitch = cameraProbe.Pitch;
            cameraProbePlayerPosition = gameManager.PlayerController.transform.position;
            cameraProbe.SetFacing(Mathf.Repeat(cameraProbeOriginalYaw + 90f, 360f), cameraProbeOriginalPitch);
            Debug.LogFormat(
                "[V2_SPATIAL_HLOD_TEST] CAMERA_ROTATED yaw={0:F1}->{1:F1} pitch={2:F1} playerPosition={3}; " +
                "HLOD selection remains player-distance based.",
                cameraProbeOriginalYaw, cameraProbe.Yaw, cameraProbe.Pitch, FormatVector(cameraProbePlayerPosition));
        }

        [MenuItem(MenuRoot + "Validation/Restore Camera Facing")]
        private static void RestoreCameraFacingAfterHlodCheck()
        {
            if (cameraProbe == null)
            {
                Debug.Log("[V2_SPATIAL_HLOD_TEST] No camera rotation probe is active.");
                return;
            }

            GameManager gameManager = GameManager.Instance;
            if (!EditorApplication.isPlaying || gameManager == null || gameManager.PlayerController == null)
            {
                Debug.Log("[V2_SPATIAL_HLOD_TEST] Gameplay ended before camera facing restoration; stopping the probe.");
                cameraProbe = null;
                return;
            }

            Vector3 currentPlayerPosition = gameManager.PlayerController.transform.position;
            string statusWhileRotated = PortableRuntimeV2SpatialHlodController.GetDiagnosticStatus();
            bool playerStayedInPlace =
                Vector3.SqrMagnitude(currentPlayerPosition - cameraProbePlayerPosition) <= 0.0001f;
            Debug.LogFormat(
                "[V2_SPATIAL_HLOD_TEST] CAMERA_ROTATION_RESULT playerStayedInPlace={0} playerPosition={1} status={2}",
                playerStayedInPlace, FormatVector(currentPlayerPosition), statusWhileRotated);

            cameraProbe.SetFacing(cameraProbeOriginalYaw, cameraProbeOriginalPitch);
            Debug.LogFormat(
                "[V2_SPATIAL_HLOD_TEST] CAMERA_FACING_RESTORED yaw={0:F1} pitch={1:F1}.",
                cameraProbeOriginalYaw, cameraProbeOriginalPitch);
            cameraProbe = null;
        }

        private static string FormatVector(Vector3 value)
        {
            return string.Format(
                System.Globalization.CultureInfo.InvariantCulture,
                "({0:F2},{1:F2},{2:F2})",
                value.x, value.y, value.z);
        }

        private static bool TryBuildNearTarget(
            GameManager gameManager,
            out int worldX,
            out int worldZ,
            out float predictedDistance,
            out string error)
        {
            worldX = 0;
            worldZ = 0;
            predictedDistance = -1f;
            error = null;

            if (!PortableRuntimeV2SpatialHlodController.TryGetActiveFarPageBoundsForEditor(out Bounds pageBounds))
            {
                error = "the exact Winter/Night FAR page is not active";
                return false;
            }

            PlayerGPS playerGps = gameManager.PlayerGPS;
            CharacterController playerController = gameManager.PlayerController;
            if (playerGps == null || playerController == null ||
                Vector3.SqrMagnitude(playerGps.transform.position - playerController.transform.position) > 0.01f)
            {
                error = "PlayerGPS and CharacterController are missing or do not share the expected player root";
                return false;
            }

            Vector3 playerPosition = playerController.transform.position;
            Vector3 closestPoint = pageBounds.ClosestPoint(playerPosition);
            Vector3 outward = playerPosition - closestPoint;
            outward.y = 0f;
            if (outward.sqrMagnitude < 0.0001f)
            {
                error = "the current player pose does not provide a safe horizontal approach direction";
                return false;
            }

            Vector3 targetPosition = closestPoint + outward.normalized * NearTestDistanceFromPageBounds;
            targetPosition.y = playerPosition.y;
            predictedDistance = Vector3.Distance(targetPosition, pageBounds.ClosestPoint(targetPosition));
            if (predictedDistance >= PortableRuntimeV2SpatialHlodController.NearEnterDistanceForEditorValidation)
            {
                error = string.Format(
                    "computed target distance {0:F1}m does not safely enter the NEAR threshold",
                    predictedDistance);
                return false;
            }

            var currentPixel = playerGps.CurrentMapPixel;
            float worldUnitsPerSceneUnit = StreamingWorld.SceneMapRatio;
            worldX = playerGps.WorldX + Mathf.RoundToInt(
                (targetPosition.x - playerGps.transform.position.x) * worldUnitsPerSceneUnit);
            worldZ = playerGps.WorldZ + Mathf.RoundToInt(
                (targetPosition.z - playerGps.transform.position.z) * worldUnitsPerSceneUnit);

            var targetPixel = MapsFile.WorldCoordToMapPixel(worldX, worldZ);
            if (targetPixel.X != currentPixel.X || targetPixel.Y != currentPixel.Y)
            {
                error = string.Format(
                    "computed target changes map pixel {0},{1} to {2},{3}; refusing to leave the current streamed city tile",
                    currentPixel.X, currentPixel.Y, targetPixel.X, targetPixel.Y);
                return false;
            }

            return true;
        }

        private static string GetCityTeleportBlocker(bool requireActiveFarPage)
        {
            if (!EditorApplication.isPlaying ||
                SceneManager.GetActiveScene().path != "Assets/Scenes/DaggerfallUnityGame.unity")
                return "the validated Daggerfall game scene is not active";

            if (!string.Equals(
                    SessionState.GetString("Codex.DFU.LoadLatest.SelectionMode", string.Empty),
                    "city-inside-open-city",
                    StringComparison.Ordinal) ||
                !string.Equals(
                    SessionState.GetString("Codex.DFU.LoadLatest.Stage", string.Empty),
                    "restored",
                    StringComparison.Ordinal) ||
                !SessionState.GetString("Codex.DFU.LoadLatest.Result", string.Empty).StartsWith(
                    "PASS;",
                    StringComparison.Ordinal) ||
                !string.Equals(
                    SessionState.GetString("Codex.DFU.LoadLatest.SaveName", string.Empty),
                    CodexStartAndLoadLatestSave.OpenCitySaveName,
                    StringComparison.Ordinal) ||
                !string.Equals(
                    SessionState.GetString("Codex.DFU.LoadLatest.Character", string.Empty),
                    CodexStartAndLoadLatestSave.OpenCityCharacterName,
                    StringComparison.Ordinal))
                return "the city_inside helper identity, restored-time stage, or PASS state is missing";

            DaggerfallUnity daggerfallUnity = DaggerfallUnity.Instance;
            GameManager gameManager = GameManager.Instance;
            SaveLoadManager saveLoadManager = SaveLoadManager.Instance;
            DaggerfallUI ui = DaggerfallUI.Instance;
            if (daggerfallUnity == null || !daggerfallUnity.IsReady || !daggerfallUnity.IsPathValidated ||
                daggerfallUnity.WorldTime == null ||
                gameManager == null || !gameManager.IsReady || !gameManager.IsPlayingGame() ||
                gameManager.IsPlayerInside || gameManager.PlayerEntity == null ||
                gameManager.PlayerEntity.Name != CodexStartAndLoadLatestSave.OpenCityCharacterName ||
                !gameManager.PlayerEntity.GodMode ||
                saveLoadManager == null || !saveLoadManager.IsReady() || saveLoadManager.LoadInProgress ||
                gameManager.StreamingWorld == null || !gameManager.StreamingWorld.IsReady ||
                gameManager.StreamingWorld.IsInit ||
                gameManager.PlayerController == null || gameManager.PlayerGPS == null ||
                ui == null || ui.UserInterfaceManager == null || ui.UserInterfaceManager.TopWindow == null ||
                ui.UserInterfaceManager.TopWindow.GetType().Name != "DaggerfallHUD")
                return "gameplay, player, HUD, or streaming readiness changed";

            if (Time.timeScale <= 0f ||
                !PortableRuntimeV2FrameWorkDiagnostics.AutomaticCaptureSuppressed ||
                PortableRuntimeV2FrameWorkDiagnostics.IsCapturing ||
                PortableRuntimeV2EnemyPhysicsQueryDiagnostics.IsCapturing)
                return "natural-time movement or settled instrumentation state is unavailable";

            if (PortableRuntimeV2PortableHandheldProfile.IsLegacyObjectDistanceCullingQualificationOverrideActive)
                return "the legacy culling qualification override is active";

            if (requireActiveFarPage &&
                !PortableRuntimeV2SpatialHlodController.IsActiveWinterNightFarPresentationForCity)
                return "the exact Winter/Night page is not the active FAR presentation";

            CulledGameObjectManager manager = CulledGameObjectManager.Instance;
            if (manager == null)
                return "the stock culler manager is missing";

            CulledGameObjectManager.DiagnosticSnapshot snapshot = manager.GetDiagnosticSnapshot();
            bool onlyStockBillboardOwnership =
                snapshot.ManagerEnabled && snapshot.SettingsAvailable && snapshot.EnableObjectCulling &&
                snapshot.LogicallyEnabled && snapshot.OwnedObjects == snapshot.OwnedBillboards &&
                snapshot.OwnedFoeSpawners == 0 && snapshot.OwnedEnemies == 0 &&
                snapshot.OwnedDungeonBlocks == 0 && snapshot.OwnedActionDoors == 0 &&
                snapshot.OwnedStaticNPCs == 0 && snapshot.OwnedLoot == 0 && snapshot.OwnedUnknown == 0;
            if (!onlyStockBillboardOwnership)
                return "the stock culler no longer has its normal billboards-only ownership";

            return null;
        }

        private static string GetCityMovementTimeRestoreBlocker()
        {
            if (!EditorApplication.isPlaying ||
                SceneManager.GetActiveScene().path != "Assets/Scenes/DaggerfallUnityGame.unity")
                return "the validated Daggerfall game scene is not active";

            if (!string.Equals(
                    SessionState.GetString("Codex.DFU.LoadLatest.SelectionMode", string.Empty),
                    "city-inside-open-city",
                    StringComparison.Ordinal) ||
                !string.Equals(
                    SessionState.GetString("Codex.DFU.LoadLatest.Stage", string.Empty),
                    "complete",
                    StringComparison.Ordinal) ||
                !SessionState.GetString("Codex.DFU.LoadLatest.Result", string.Empty).StartsWith(
                    "PASS;",
                    StringComparison.Ordinal) ||
                !string.Equals(
                    SessionState.GetString("Codex.DFU.LoadLatest.SaveName", string.Empty),
                    CodexStartAndLoadLatestSave.OpenCitySaveName,
                    StringComparison.Ordinal) ||
                !string.Equals(
                    SessionState.GetString("Codex.DFU.LoadLatest.Character", string.Empty),
                    CodexStartAndLoadLatestSave.OpenCityCharacterName,
                    StringComparison.Ordinal))
                return "the city_inside helper identity or completed PASS state is missing";

            DaggerfallUnity daggerfallUnity = DaggerfallUnity.Instance;
            GameManager gameManager = GameManager.Instance;
            SaveLoadManager saveLoadManager = SaveLoadManager.Instance;
            DaggerfallUI ui = DaggerfallUI.Instance;
            if (daggerfallUnity == null || !daggerfallUnity.IsReady || !daggerfallUnity.IsPathValidated ||
                daggerfallUnity.WorldTime == null ||
                gameManager == null || !gameManager.IsReady || !gameManager.IsPlayingGame() ||
                gameManager.IsPlayerInside || gameManager.PlayerEntity == null ||
                !gameManager.PlayerEntity.GodMode ||
                saveLoadManager == null || !saveLoadManager.IsReady() || saveLoadManager.LoadInProgress ||
                gameManager.StreamingWorld == null || !gameManager.StreamingWorld.IsReady ||
                gameManager.StreamingWorld.IsInit ||
                ui == null || ui.UserInterfaceManager == null || ui.UserInterfaceManager.TopWindow == null ||
                ui.UserInterfaceManager.TopWindow.GetType().Name != "DaggerfallHUD")
                return "gameplay, player, HUD, or streaming readiness changed";

            if (!Mathf.Approximately(Time.timeScale, 0f) ||
                !PortableRuntimeV2FrameWorkDiagnostics.AutomaticCaptureSuppressed ||
                PortableRuntimeV2FrameWorkDiagnostics.IsCapturing ||
                PortableRuntimeV2EnemyPhysicsQueryDiagnostics.IsCapturing)
                return "the frozen city control or settled instrumentation state changed";

            if (!PortableRuntimeV2SpatialHlodController.IsActiveWinterNightFarPresentationForCity)
                return "the exact Winter/Night page is no longer the validated active FAR presentation";

            if (PortableRuntimeV2PortableHandheldProfile.IsLegacyObjectDistanceCullingQualificationOverrideActive)
                return "the legacy culling qualification override is active";

            CulledGameObjectManager manager = CulledGameObjectManager.Instance;
            if (manager == null)
                return "the stock culler manager is missing";

            CulledGameObjectManager.DiagnosticSnapshot snapshot = manager.GetDiagnosticSnapshot();
            bool onlyStockBillboardOwnership =
                snapshot.ManagerEnabled && snapshot.SettingsAvailable && snapshot.EnableObjectCulling &&
                snapshot.LogicallyEnabled && snapshot.OwnedObjects == snapshot.OwnedBillboards &&
                snapshot.OwnedFoeSpawners == 0 && snapshot.OwnedEnemies == 0 &&
                snapshot.OwnedDungeonBlocks == 0 && snapshot.OwnedActionDoors == 0 &&
                snapshot.OwnedStaticNPCs == 0 && snapshot.OwnedLoot == 0 && snapshot.OwnedUnknown == 0;
            if (!onlyStockBillboardOwnership)
                return string.Format(
                    "the legacy culler is not in its normal billboards-only ownership state " +
                    "(enabled={0}, settings={1}, logical={2}, owned={3}, billboards={4}, " +
                    "spawners={5}, enemies={6}, dungeonBlocks={7}, doors={8}, npcs={9}, loot={10}, unknown={11})",
                    snapshot.ManagerEnabled,
                    snapshot.SettingsAvailable && snapshot.EnableObjectCulling,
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

            return null;
        }
    }
}
#endif
