#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop.Game;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DaggerfallWorkshop
{
    /// <summary>
    /// Editor-only helper for repeatable, runtime-API-driven representative atlas captures.
    /// Site identities and map IDs are taken from the newest six-site selection in the
    /// architecture report. Transitions use StreamingWorld's normal start-marker path.
    /// </summary>
    internal static class PortableRuntimeV2AtlasRepresentativeSiteHelper
    {
        private struct Site
        {
            public string Name;
            public int RegionIndex;
            public int LocationIndex;
            public int MapId;

            public Site(string name, int regionIndex, int locationIndex, int mapId)
            {
                Name = name;
                RegionIndex = regionIndex;
                LocationIndex = locationIndex;
                MapId = mapId;
            }
        }

        internal static bool IsMapPixelConsistentWithMapId(int mapPixelX, int mapPixelY, int mapId)
        {
            if (mapPixelX < 0 || mapPixelX >= 1000 || mapPixelY < 0 || mapPixelY >= 500)
                return false;

            return MapsFile.GetMapPixelID(mapPixelX, mapPixelY) == (mapId & 0x000fffff);
        }

        private struct GeometryPoint
        {
            public Vector3 Position;

            public GeometryPoint(Vector3 position)
            {
                Position = position;
            }
        }

        private static Site activeSite;
        private static int activeMapPixelX;
        private static int activeMapPixelY;
        private static bool markerRetryUsed;
        private static string activeRegionName;
        private static double transitionStartedAt;
        private static int lastTargetCount = -1;
        private static int lastAppliedCount = -1;
        private static float lastProjectedCoverage;
        private static int stableFrames;
        private static bool facingSet;
        private static Vector3 lastPlayerPosition;
        private static Quaternion lastCameraRotation;

        [MenuItem("Daggerfall Tools/Portable Runtime V2/Atlas Qualification/Visit Daggerfall")]
        private static void VisitDaggerfall()
        {
            BeginVisit(new Site("Daggerfall", 17, 1231, 1291010263));
        }

        [MenuItem("Daggerfall Tools/Portable Runtime V2/Atlas Qualification/Visit Sederania")]
        private static void VisitSederania()
        {
            BeginVisit(new Site("Sederania", 1, 514, 539388960));
        }

        [MenuItem("Daggerfall Tools/Portable Runtime V2/Atlas Qualification/Visit Ripcastle Wood")]
        private static void VisitRipcastleWood()
        {
            BeginVisit(new Site("Ripcastle Wood", 39, 143, 150037790));
        }

        [MenuItem("Daggerfall Tools/Portable Runtime V2/Atlas Qualification/Visit T'ashten Orchard")]
        private static void VisitTAshtenOrchard()
        {
            BeginVisit(new Site("T'ashten Orchard", 44, 26, 27697213));
        }

        [MenuItem("Daggerfall Tools/Portable Runtime V2/Atlas Qualification/Visit Mournoth")]
        private static void VisitMournoth()
        {
            BeginVisit(new Site("Mournoth", 52, 201, 211088757));
        }

[MenuItem("Daggerfall Tools/Portable Runtime V2/Atlas Qualification/Disable Atlas Presentation for Current Play Session")]
        private static void DisableAtlasPresentationForCurrentPlaySession()
        {
            if (!EditorApplication.isPlaying || EditorApplication.isPaused)
            {
                Debug.LogError("Disabling atlas presentation requires unpaused Play Mode.");
                return;
            }

            int targetCount;
            int restoredCount;
            int atlasAppliedCount;
            PortableRuntimeV2CombinedModelsAtlasTarget.SuppressAtlasPresentationForCurrentPlaySession(
                out targetCount,
                out restoredCount,
                out atlasAppliedCount);

            Debug.LogFormat(
                "[Atlas Representative] ATLAS_PRESENTATION_DISABLED targets={0} restored={1} atlasApplied={2}",
                targetCount,
                restoredCount,
                atlasAppliedCount);
            if (atlasAppliedCount != 0)
                Debug.LogErrorFormat(
                    "[Atlas Representative] Atlas-off attribution is invalid: {0} targets remain atlas-applied.",
                    atlasAppliedCount);
        }


        [MenuItem("Daggerfall Tools/Portable Runtime V2/Atlas Qualification/Visit Cromford")]
        private static void VisitCromford()
        {
            // The source map-table name has one trailing space; numeric identity is authoritative.
            BeginVisit(new Site("Cromford", 33, 37, 38956133));
        }

        [MenuItem("Daggerfall Tools/Portable Runtime V2/Atlas Qualification/Reframe Current Site")]
        private static void ReframeCurrentSite()
        {
            if (!EditorApplication.isPlaying)
            {
                Debug.LogError("Atlas representative framing requires Play Mode.");
                return;
            }

            GameManager gameManager = GameManager.Instance;
            DaggerfallLocation location = gameManager != null && gameManager.StreamingWorld != null
                ? gameManager.StreamingWorld.CurrentPlayerLocationObject
                : null;

            if (location == null || gameManager.PlayerMouseLook == null || Camera.main == null)
            {
                Debug.LogError("Atlas representative framing requires a live exterior location and main camera.");
                return;
            }

            int targetCount;
            int appliedCount;
            int candidateCount;
            float yaw;
            if (!TryChooseDenseFacing(location, Camera.main.transform.position, Camera.main.fieldOfView,
                out yaw, out targetCount, out appliedCount, out candidateCount))
            {
                Debug.LogError("No usable exterior CombinedModels geometry was found for framing.");
                return;
            }

            gameManager.PlayerMouseLook.SetFacing(yaw, 2.5f);
            Debug.LogFormat("[Atlas Representative] REFRAMED region={0} location={1} yaw={2:F1} pitch=2.5 targets={3} atlasApplied={4} forwardTargets={5} player={6} camera={7}",
                gameManager.PlayerGPS.CurrentRegionName,
                gameManager.PlayerGPS.CurrentLocalizedLocationName,
                yaw,
                targetCount,
                appliedCount,
                candidateCount,
                FormatVector(gameManager.PlayerController.transform.position),
                FormatVector(Camera.main.transform.position));
        }

        private static void BeginVisit(Site site)
        {
            CancelWait();

            if (!EditorApplication.isPlaying || EditorApplication.isPaused)
            {
                Debug.LogError("Atlas representative visits require unpaused Play Mode.");
                return;
            }

            DaggerfallUnity dfUnity = DaggerfallUnity.Instance;
            GameManager gameManager = GameManager.Instance;
            if (dfUnity == null || !dfUnity.IsReady || !dfUnity.IsPathValidated || gameManager == null || !gameManager.IsReady)
            {
                Debug.LogError("Atlas representative visit stopped: DFU or GameManager is not ready.");
                return;
            }

            StreamingWorld streamingWorld = gameManager.StreamingWorld;
            if (streamingWorld == null || dfUnity.ContentReader == null || dfUnity.ContentReader.MapFileReader == null)
            {
                Debug.LogError("Atlas representative visit stopped: StreamingWorld or map data is unavailable.");
                return;
            }

            var mapFile = dfUnity.ContentReader.MapFileReader;
            DFLocation location = mapFile.GetLocation(site.RegionIndex, site.LocationIndex);
            if (location.MapTableData.MapId != site.MapId ||
                !string.Equals(location.Name.TrimEnd(), site.Name.TrimEnd(), StringComparison.OrdinalIgnoreCase))
            {
                Debug.LogErrorFormat("Atlas representative identity mismatch: requested {0}:{1}:{2}:{3}, map table returned {4}:{5}:{6}:{7}.",
                    site.RegionIndex, site.LocationIndex, site.MapId, site.Name,
                    site.RegionIndex, site.LocationIndex, location.MapTableData.MapId, location.Name);
                return;
            }

            activeSite = site;
            activeRegionName = mapFile.GetRegionName(site.RegionIndex);
            transitionStartedAt = EditorApplication.timeSinceStartup;
            lastTargetCount = -1;
            lastAppliedCount = -1;
            stableFrames = 0;
            facingSet = false;
            markerRetryUsed = false;

            int longitude = (int)location.MapTableData.Longitude;
            int latitude = (int)location.MapTableData.Latitude;
            var destination = MapsFile.LongitudeLatitudeToMapPixel(longitude, latitude);
            if (!IsMapPixelConsistentWithMapId(
                destination.X, destination.Y, location.MapTableData.MapId))
            {
                int worldPixelId = location.MapTableData.MapId & 0x000fffff;
                Debug.LogErrorFormat(
                    "Atlas representative destination mismatch: {0}:{1}:{2}:{3} produced pixel {4},{5}, but MapId encodes WorldPixelID {6}.",
                    site.RegionIndex, site.LocationIndex, location.MapTableData.MapId, site.Name,
                    destination.X, destination.Y, worldPixelId);
                return;
            }

            activeMapPixelX = destination.X;
            activeMapPixelY = destination.Y;

            PlayerGPS currentGps = gameManager.PlayerGPS;
            PlayerEnterExit enterExit = gameManager.PlayerEnterExit;
            bool alreadyAtRequestedSite = currentGps != null &&
                currentGps.HasCurrentLocation && currentGps.IsPlayerInLocationRect &&
                currentGps.CurrentRegionIndex == site.RegionIndex &&
                currentGps.CurrentLocationIndex == site.LocationIndex &&
                currentGps.CurrentMapID == site.MapId &&
                gameManager.PlayerController != null && gameManager.PlayerController.isGrounded &&
                enterExit != null && !enterExit.IsPlayerInside && !enterExit.IsPlayerInsideBuilding;

            if (!alreadyAtRequestedSite)
            {
                // Use DFU's normal start-marker transition only when the current safe
                // outdoor position is not already in the requested location.
                streamingWorld.TeleportToCoordinates(
                    destination.X,
                    destination.Y,
                    StreamingWorld.RepositionMethods.RandomStartMarker);

                Debug.LogFormat("[Atlas Representative] TRANSITION requested={0}/{1} key={2}:{3}:{4}:{5} mapPixel={6},{7} reposition=RandomStartMarker",
                    activeRegionName, site.Name, site.RegionIndex, site.LocationIndex, site.MapId, site.Name,
                    destination.X, destination.Y);
            }
            else
            {
                Debug.LogFormat("[Atlas Representative] SAME-SITE region={0} location={1}; keeping safe outdoor position {2} for yaw evaluation.",
                    activeRegionName, site.Name, FormatVector(gameManager.PlayerController.transform.position));
            }

            EditorApplication.update += WaitForSettledSite;
        }

        private static void WaitForSettledSite()
        {
            if (!EditorApplication.isPlaying)
            {
                CancelWait();
                return;
            }

            if (EditorApplication.timeSinceStartup - transitionStartedAt > 120.0)
            {
                FailWait("timed out waiting for gameplay, streaming, terrain, and atlas targets to settle");
                return;
            }

            DaggerfallUnity dfUnity = DaggerfallUnity.Instance;
            GameManager gameManager = GameManager.Instance;
            if (dfUnity == null || !dfUnity.IsReady || !dfUnity.IsPathValidated ||
                gameManager == null || !gameManager.IsReady || GameManager.IsGamePaused)
            {
                ResetStability();
                return;
            }

            StreamingWorld streamingWorld = gameManager.StreamingWorld;
            PlayerGPS gps = gameManager.PlayerGPS;
            Camera mainCamera = Camera.main;
            if (streamingWorld == null || gps == null || mainCamera == null || gameManager.PlayerController == null ||
                gameManager.PlayerMouseLook == null || gameManager.PlayerEnterExit == null)
            {
                ResetStability();
                return;
            }

            if (!streamingWorld.IsReady || streamingWorld.IsInit || streamingWorld.IsRepositioningPlayer ||
                !gps.HasCurrentLocation || !gps.IsPlayerInLocationRect || !gameManager.PlayerController.isGrounded ||
                gameManager.PlayerEnterExit.IsPlayerInside || gameManager.PlayerEnterExit.IsPlayerInsideBuilding ||
                gps.CurrentRegionIndex != activeSite.RegionIndex || gps.CurrentLocationIndex != activeSite.LocationIndex ||
                gps.CurrentMapID != activeSite.MapId ||
                !string.Equals(gps.CurrentRegionName, activeRegionName, StringComparison.OrdinalIgnoreCase) ||
                !string.Equals(gps.CurrentLocation.Name.TrimEnd(), activeSite.Name.TrimEnd(), StringComparison.OrdinalIgnoreCase))
            {
                ResetStability();
                return;
            }

            DaggerfallLocation currentLocation = streamingWorld.CurrentPlayerLocationObject;
            if (currentLocation == null)
            {
                ResetStability();
                return;
            }

            DaggerfallTerrain[] terrain = UnityEngine.Object.FindObjectsOfType<DaggerfallTerrain>();
            if (terrain == null || terrain.Length < 3)
            {
                ResetStability();
                return;
            }

            PortableRuntimeV2CombinedModelsAtlasTarget[] targets =
                currentLocation.GetComponentsInChildren<PortableRuntimeV2CombinedModelsAtlasTarget>(true);
            if (targets == null || targets.Length == 0)
            {
                ResetStability();
                return;
            }

            int appliedCount = 0;
            for (int i = 0; i < targets.Length; i++)
            {
                if (targets[i] != null && targets[i].IsExteriorSource && targets[i].IsAtlasApplied)
                    appliedCount++;
            }

            Vector3 playerPosition = gameManager.PlayerController.transform.position;
            Quaternion cameraRotation = mainCamera.transform.rotation;
            bool unchanged = lastTargetCount == targets.Length && lastAppliedCount == appliedCount &&
                Vector3.Distance(lastPlayerPosition, playerPosition) <= 0.025f &&
                Quaternion.Angle(lastCameraRotation, cameraRotation) <= 0.05f;

            stableFrames = unchanged ? stableFrames + 1 : 0;
            lastTargetCount = targets.Length;
            lastAppliedCount = appliedCount;
            lastPlayerPosition = playerPosition;
            lastCameraRotation = cameraRotation;

            // Require a stationary, settled location for 30 consecutive Editor updates.
            if (stableFrames < 30)
                return;

            if (!facingSet)
            {
                float yaw;
                int forwardTargetCount;
                int currentAppliedCount;
                int totalUsableTargets;
                if (!TryChooseDenseFacing(currentLocation, mainCamera.transform.position, mainCamera.fieldOfView,
                    out yaw, out totalUsableTargets, out currentAppliedCount, out forwardTargetCount))
                {

                    if (TryRepositionAtLocationMarker())
                        return;

                    FailWait("settled location still has no dense exterior CombinedModels view after one safe marker reposition");
                    return;
                }
                gameManager.PlayerMouseLook.SetFacing(yaw, 2.5f);
                facingSet = true;
                stableFrames = 0;
                Debug.LogFormat("[Atlas Representative] FRAMED region={0} location={1} yaw={2:F1} pitch=2.5 targets={3} atlasApplied={4} forwardTargets={5}",
                    activeRegionName, activeSite.Name, yaw, totalUsableTargets, currentAppliedCount, forwardTargetCount);
                return;
            }

            int finalForwardCount;
            float finalYaw;
            int finalTargets;
            int finalApplied;
            if (!TryChooseDenseFacing(currentLocation, mainCamera.transform.position, mainCamera.fieldOfView,
                out finalYaw, out finalTargets, out finalApplied, out finalForwardCount))
            {
                FailWait("could not verify settled representative facing");
                return;
            }

            Vector3 cameraPosition = mainCamera.transform.position;
            Vector3 facing = mainCamera.transform.forward;
            string fingerprint = string.Format("scene={0};region={1};locationIndex={2};mapId={3};player={4};playerYaw={5:F3};camera={6};cameraRot={7};resolution={8}x{9}",
                SceneManager.GetActiveScene().name,
                activeSite.RegionIndex,
                activeSite.LocationIndex,
                activeSite.MapId,
                FormatVector(playerPosition),
                gameManager.PlayerMouseLook.Yaw,
                FormatVector(cameraPosition),
                FormatVector(mainCamera.transform.eulerAngles),
                Screen.width,
                Screen.height);

            Debug.LogFormat("[Atlas Representative] READY region={0} location={1} key={2}:{3}:{4}:{5} mapPixel={6},{7} worldPosition={8} cameraPosition={9} cameraForward={10} yaw={11:F2} pitch={12:F2} targets={13} atlasApplied={14} forwardTargets={15} terrainTiles={16} fingerprint={17}",
                activeRegionName,
                activeSite.Name,
                activeSite.RegionIndex,
                activeSite.LocationIndex,
                activeSite.MapId,
                activeSite.Name,
                gps.CurrentMapPixel.X,
                gps.CurrentMapPixel.Y,
                FormatVector(playerPosition),
                FormatVector(cameraPosition),
                FormatVector(facing),
                gameManager.PlayerMouseLook.Yaw,
                gameManager.PlayerMouseLook.Pitch,
                finalTargets,
                finalApplied,
                finalForwardCount,
                terrain.Length,
                fingerprint);

            CancelWait();
        }

        private static bool TryChooseDenseFacing(
            DaggerfallLocation location,
            Vector3 cameraPosition,
            float fieldOfView,
            out float yaw,
            out int usableTargetCount,
            out int appliedCount,
            out int forwardTargetCount)
        {
            yaw = 0f;
            usableTargetCount = 0;
            appliedCount = 0;
            forwardTargetCount = 0;
            lastProjectedCoverage = 0f;

            Camera camera = Camera.main;
            if (location == null || camera == null)
                return false;

            PortableRuntimeV2CombinedModelsAtlasTarget[] targets =
                location.GetComponentsInChildren<PortableRuntimeV2CombinedModelsAtlasTarget>(true);
            List<Bounds> rendererBounds = new List<Bounds>();
            for (int i = 0; i < targets.Length; i++)
            {
                PortableRuntimeV2CombinedModelsAtlasTarget target = targets[i];
                if (target == null || !target.IsExteriorSource || IsPerimeterWall(target.transform, location.transform))
                    continue;

                Renderer renderer = target.GetComponent<Renderer>();
                if (renderer == null)
                    renderer = target.GetComponentInChildren<Renderer>(true);
                if (renderer == null || !renderer.enabled || !renderer.gameObject.activeInHierarchy)
                    continue;

                rendererBounds.Add(renderer.bounds);
                usableTargetCount++;
                if (target.IsAtlasApplied)
                    appliedCount++;
            }

            if (rendererBounds.Count == 0)
                return false;

            const int gridWidth = 32;
            const int gridHeight = 18;
            const int gridCellCount = gridWidth * gridHeight;
            int[,] edges =
            {
                { 0, 1 }, { 0, 2 }, { 1, 3 }, { 2, 3 },
                { 4, 5 }, { 4, 6 }, { 5, 7 }, { 6, 7 },
                { 0, 4 }, { 1, 5 }, { 2, 6 }, { 3, 7 }
            };

            float near = Mathf.Max(0.05f, camera.nearClipPlane);
            float far = Mathf.Max(near + 1f, camera.farClipPlane);
            float aspect = Mathf.Max(0.01f, camera.aspect);
            float safeFov = Mathf.Clamp(fieldOfView, 1f, 179f);
            float tanHalfFov = Mathf.Tan(safeFov * 0.5f * Mathf.Deg2Rad);
            float orthoSize = Mathf.Max(0.01f, camera.orthographicSize);
            Vector3[] localCorners = new Vector3[8];
            float bestScore = -1f;
            int bestVisibleCount = 0;
            int bestCoveredCells = 0;
            int candidateCount = 0;

            // Score 72 absolute yaw candidates against the current camera frustum.
            // The score prioritizes the union of projected building-bound screen cells,
            // then uses the number of intersecting renderer bounds as a density tie-break.
            for (int candidateYaw = 0; candidateYaw < 360; candidateYaw += 5)
            {
                candidateCount++;
                Quaternion rotation = Quaternion.Euler(2.5f, candidateYaw, 0f);
                Quaternion inverseRotation = Quaternion.Inverse(rotation);
                Matrix4x4 view = Matrix4x4.TRS(cameraPosition, rotation, Vector3.one).inverse;
                Matrix4x4 projection = camera.orthographic
                    ? Matrix4x4.Ortho(-orthoSize * aspect, orthoSize * aspect, -orthoSize, orthoSize, near, far)
                    : Matrix4x4.Perspective(safeFov, aspect, near, far);
                Plane[] frustum = GeometryUtility.CalculateFrustumPlanes(projection * view);
                bool[] coveredCells = new bool[gridCellCount];
                int coveredCellCount = 0;
                int visibleCount = 0;

                for (int i = 0; i < rendererBounds.Count; i++)
                {
                    Bounds bounds = rendererBounds[i];
                    if ((bounds.center - cameraPosition).sqrMagnitude > 1200f * 1200f ||
                        !GeometryUtility.TestPlanesAABB(frustum, bounds))
                        continue;

                    Vector3 min = bounds.min;
                    Vector3 max = bounds.max;
                    for (int corner = 0; corner < 8; corner++)
                    {
                        Vector3 worldCorner = new Vector3(
                            (corner & 1) == 0 ? min.x : max.x,
                            (corner & 2) == 0 ? min.y : max.y,
                            (corner & 4) == 0 ? min.z : max.z);
                        localCorners[corner] = inverseRotation * (worldCorner - cameraPosition);
                    }

                    float minX = float.PositiveInfinity;
                    float minY = float.PositiveInfinity;
                    float maxX = float.NegativeInfinity;
                    float maxY = float.NegativeInfinity;
                    for (int corner = 0; corner < 8; corner++)
                    {
                        ExpandProjectedBounds(localCorners[corner], near, tanHalfFov, aspect, camera.orthographic, orthoSize,
                            ref minX, ref minY, ref maxX, ref maxY);
                    }

                    for (int edge = 0; edge < 12; edge++)
                    {
                        Vector3 a = localCorners[edges[edge, 0]];
                        Vector3 b = localCorners[edges[edge, 1]];
                        if ((a.z < near && b.z > near) || (b.z < near && a.z > near))
                        {
                            float t = (near - a.z) / (b.z - a.z);
                            ExpandProjectedBounds(Vector3.Lerp(a, b, t), near, tanHalfFov, aspect,
                                camera.orthographic, orthoSize, ref minX, ref minY, ref maxX, ref maxY);
                        }
                    }

                    float clippedMinX = Mathf.Clamp01(minX);
                    float clippedMinY = Mathf.Clamp01(minY);
                    float clippedMaxX = Mathf.Clamp01(maxX);
                    float clippedMaxY = Mathf.Clamp01(maxY);
                    if (float.IsInfinity(minX) || clippedMaxX <= clippedMinX || clippedMaxY <= clippedMinY)
                        continue;

                    visibleCount++;
                    int x0 = Mathf.Clamp(Mathf.FloorToInt(clippedMinX * gridWidth), 0, gridWidth - 1);
                    int y0 = Mathf.Clamp(Mathf.FloorToInt(clippedMinY * gridHeight), 0, gridHeight - 1);
                    int x1 = Mathf.Clamp(Mathf.CeilToInt(clippedMaxX * gridWidth) - 1, 0, gridWidth - 1);
                    int y1 = Mathf.Clamp(Mathf.CeilToInt(clippedMaxY * gridHeight) - 1, 0, gridHeight - 1);
                    for (int y = y0; y <= y1; y++)
                    {
                        for (int x = x0; x <= x1; x++)
                        {
                            int cell = y * gridWidth + x;
                            if (!coveredCells[cell])
                            {
                                coveredCells[cell] = true;
                                coveredCellCount++;
                            }
                        }
                    }
                }

                float score = coveredCellCount * 1000f + Mathf.Min(visibleCount, 999);
                if (score > bestScore)
                {
                    bestScore = score;
                    yaw = candidateYaw;
                    bestVisibleCount = visibleCount;
                    bestCoveredCells = coveredCellCount;
                }
            }

            forwardTargetCount = bestVisibleCount;
            lastProjectedCoverage = bestCoveredCells * 100f / gridCellCount;
            Debug.LogFormat("[Atlas Representative] YAW_SCORE location={0} candidates={1} selectedYaw={2} frustumBounds={3} projectedCoverage={4:F1}% atlasApplied={5}/{6}",
                location.name, candidateCount, yaw, forwardTargetCount, lastProjectedCoverage, appliedCount, usableTargetCount);
            return bestVisibleCount >= 1 && bestCoveredCells >= (gridCellCount / 12);
        }

        private static void ExpandProjectedBounds(
            Vector3 point,
            float near,
            float tanHalfFov,
            float aspect,
            bool orthographic,
            float orthoSize,
            ref float minX,
            ref float minY,
            ref float maxX,
            ref float maxY)
        {
            if (point.z < near)
                return;

            float halfHeight = orthographic ? orthoSize : point.z * tanHalfFov;
            float halfWidth = halfHeight * aspect;
            float x = 0.5f + point.x / (2f * halfWidth);
            float y = 0.5f + point.y / (2f * halfHeight);
            minX = Mathf.Min(minX, x);
            minY = Mathf.Min(minY, y);
            maxX = Mathf.Max(maxX, x);
            maxY = Mathf.Max(maxY, y);
        }

        private static bool IsPerimeterWall(Transform transform, Transform locationRoot)
        {
            for (Transform current = transform; current != null && current != locationRoot; current = current.parent)
            {
                if (current.name.StartsWith("DaggerfallBlock [", StringComparison.Ordinal) &&
                    current.name.IndexOf("WALL", StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }

            return false;
        }

        private static bool TryRepositionAtLocationMarker()
        {
            if (markerRetryUsed || !EditorApplication.isPlaying)
                return false;

            GameManager gameManager = GameManager.Instance;
            StreamingWorld streamingWorld = gameManager != null ? gameManager.StreamingWorld : null;
            if (streamingWorld == null || !streamingWorld.IsReady)
                return false;

            markerRetryUsed = true;
            facingSet = false;
            ResetStability();
            transitionStartedAt = EditorApplication.timeSinceStartup;
            streamingWorld.TeleportToCoordinates(
                activeMapPixelX,
                activeMapPixelY,
                StreamingWorld.RepositionMethods.RandomStartMarker);
            Debug.LogFormat("[Atlas Representative] REPOSITION region={0} location={1} reason=best-yaw-view-had-no-dense-CombinedModels-coverage retry=1/1 mapPixel={2},{3} reposition=RandomStartMarker",
                activeRegionName, activeSite.Name, activeMapPixelX, activeMapPixelY);
            return true;
        }

        private static void ResetStability()
        {
            stableFrames = 0;
            lastTargetCount = -1;
            lastAppliedCount = -1;
        }

        private static void FailWait(string reason)
        {
            Debug.LogErrorFormat("[Atlas Representative] INVALID region={0} location={1}: {2}.",
                activeRegionName, activeSite.Name, reason);
            CancelWait();
        }

        private static void CancelWait()
        {
            EditorApplication.update -= WaitForSettledSite;
        }

        private static string FormatVector(Vector3 vector)
        {
            return string.Format("({0:F3},{1:F3},{2:F3})", vector.x, vector.y, vector.z);
        }
    }
}
#endif
