using System;
using System.Globalization;
using DaggerfallConnect;
using DaggerfallConnect.Utility;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.PortableRuntimeV2;
using DaggerfallWorkshop.Utility;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace DaggerfallWorkshop
{
    /// <summary>
    /// Editor-only, single-page distance handoff for the exact Daggerfall
    /// CUSTAA05 (5,6) + WALLAA04 (5,7) CombinedModels pair. The stock RMB roots
    /// remain authoritative; only the two tier targets' visual renderers are
    /// exchanged for one already-cooked spatial page.
    /// </summary>
    public static class PortableRuntimeV2SpatialHlodController
    {
        private enum PresentationState : byte
        {
            Disabled,
            WaitingForLocation,
            WaitingForSources,
            Near,
            IndividualFar,
            Far,
            StockFallback,
        }

        private struct Source
        {
            public Transform BlockRoot;
            public GameObject CombinedModelsObject;
            public PortableRuntimeV2StockCombinedModelsTierTarget Target;
            public MeshRenderer StockRenderer;
            public MeshRenderer FarProxyRenderer;
            public Mesh StockMesh;
            public bool AddedTarget;
            public bool OwnershipAcquiredByHlod;
        }

        private const int DaggerfallCityMapId = 1291010263;
        private const int AnchorGridX = 5;
        private const int AnchorGridZ = 6;
        private const int WallGridX = 5;
        private const int WallGridZ = 7;
        private const int CUSTAA05BsaRecord = 60;
        private const long CUSTAA05BsaPosition = 1759801;
        private const int WALLAA04BsaRecord = 1;
        private const long WALLAA04BsaPosition = 7395;
        private const float EvaluationIntervalSeconds = 0.5f;
        private const string SummerDayPageMeshResource =
            "PortableRuntimeV2/SpatialHlod/Daggerfall_CUSTAA05_WALLAA04_SpatialHlodPage";
        private const string WinterNightPageMeshResource =
            "PortableRuntimeV2/SpatialHlod/Daggerfall_CUSTAA05_WALLAA04_SpatialHlodPage_WinterNight";
        private const string WinterDayPageMeshResource =
            "PortableRuntimeV2/SpatialHlod/Daggerfall_CUSTAA05_WALLAA04_WinterDay_SpatialHlodPage";
        private const string PageMaterialResource =
            "PortableRuntimeV2/SpatialHlod/Daggerfall_SpatialPage_OfflineFarMaterial";
        private const string PageObjectName =
            "Experimental Spatial HLOD - CUSTAA05 + WALLAA04";

#if UNITY_EDITOR
        internal const string EditorSessionStateKey =
            "PortableRuntimeV2.Experimental.CitySpatialHlod.Enabled";
        private static bool editorExperimentEnabled;
#endif

        private static readonly uint[] ExpectedCUSTAA05ModelIds =
            { 522, 522, 525, 524, 523, 523, 523, 521 };
        private static readonly uint[] ExpectedWALLAA04ModelIds =
            { 445, 445, 445, 445 };

        private static bool lifecycleHooksActive;
        private static bool resourcesChecked;
        private static string loadedPageMeshResource;
        private static ClimateSeason pageSourceSeason = ClimateSeason.Summer;
        private static WindowStyle pageSourceWindowStyle = WindowStyle.Day;
        private static bool stockFallbackLogged;
        private static bool sourceLeaseEstablished;
        private static bool forceLocationRescan;
        private static int lastObservedMapId = int.MinValue;
        private static float nextEvaluationTime;
        private static float lastBoundsDistance = -1f;
        private static float lastEvaluationMilliseconds;
        private static int evaluationCount;
        private static string lastFailure = "not initialized";
        private static PresentationState state = PresentationState.Disabled;
        private static DaggerfallLocation candidateLocation;
        private static DaggerfallLocation boundLocation;
        private static Source anchorSource;
        private static Source wallSource;
        private static Mesh pageMesh;
        private static Material pageMaterial;
        private static GameObject pageObject;
        private static MeshRenderer pageRenderer;
        private static GameObject cachedPlayerObject;
        private static PlayerGPS cachedPlayerGps;
        private static CharacterController cachedPlayerController;

        public static bool IsEditorExperimentEnabled
        {
            get
            {
#if UNITY_EDITOR
                return Application.isPlaying && editorExperimentEnabled;
#else
                return false;
#endif
            }
        }

#if UNITY_EDITOR
        public static float NearEnterDistanceForEditorValidation
        {
            get { return 0f; }
        }

        public static bool IsActiveFarPresentationForCity
        {
            get
            {
                return IsEditorExperimentEnabled &&
                    state == PresentationState.Far &&
                    sourceLeaseEstablished &&
                    boundLocation != null &&
                    boundLocation.Summary.MapID == DaggerfallCityMapId &&
                    anchorSource.Target != null && anchorSource.Target.HasSpatialHlodOverride &&
                    wallSource.Target != null && wallSource.Target.HasSpatialHlodOverride &&
                    anchorSource.Target.RequestedTier == PortableRuntimeV2ScreenSpaceTier.Far &&
                    wallSource.Target.RequestedTier == PortableRuntimeV2ScreenSpaceTier.Far &&
                    pageMesh != null && pageRenderer != null && pageRenderer.enabled &&
                    anchorSource.StockRenderer != null && !anchorSource.StockRenderer.enabled &&
                    wallSource.StockRenderer != null && !wallSource.StockRenderer.enabled &&
                    (anchorSource.FarProxyRenderer == null || !anchorSource.FarProxyRenderer.enabled) &&
                    (wallSource.FarProxyRenderer == null || !wallSource.FarProxyRenderer.enabled);
            }
        }

        public static bool IsActiveWinterNightFarPresentationForCity
        {
            get
            {
                return IsActiveFarPresentationForCity &&
                    loadedPageMeshResource == WinterNightPageMeshResource;
            }
        }

        public static bool TryGetActiveFarPageBoundsForEditor(out Bounds bounds)
        {
            bounds = default(Bounds);
            if (!IsActiveFarPresentationForCity)
                return false;

            bounds = pageRenderer.bounds;
            return true;
        }
#endif

        public static void Initialize()
        {
            if (!Application.isPlaying || !IsEditorExperimentEnabled)
                return;

            EnsureLifecycleHooks();
            if (state == PresentationState.Disabled)
                state = PresentationState.WaitingForLocation;
            nextEvaluationTime = 0f;
        }

        /// <summary>
        /// Called from the existing central RK profile tick. Work runs at a
        /// fixed 2 Hz cadence and touches at most these two cached targets.
        /// </summary>
        public static void Tick(float unscaledTime)
        {
            if (!IsEditorExperimentEnabled)
            {
                if (lifecycleHooksActive || state != PresentationState.Disabled)
                    DisableAndRestore("Editor play session opt-out");
                return;
            }

            EnsureLifecycleHooks();
            if (unscaledTime < nextEvaluationTime)
                return;
            nextEvaluationTime = unscaledTime + EvaluationIntervalSeconds;

#if UNITY_EDITOR
            float evaluationStart = Time.realtimeSinceStartup;
#endif
            evaluationCount++;
            EvaluateOnce();
#if UNITY_EDITOR
            lastEvaluationMilliseconds = (Time.realtimeSinceStartup - evaluationStart) * 1000f;
#endif
        }

        public static void DisableAndRestore(string reason)
        {
#if UNITY_EDITOR
            editorExperimentEnabled = false;
            SessionState.SetBool(EditorSessionStateKey, false);
#endif
            RestorePresentation(reason, true, true, true);
            RemoveLifecycleHooks();
            state = PresentationState.Disabled;
            candidateLocation = null;
            boundLocation = null;
            forceLocationRescan = false;
            ClearCachedPlayerReferences();
            lastFailure = reason ?? "disabled";
        }

#if UNITY_EDITOR
        public static bool IsEditorSessionOptedIn
        {
            get { return SessionState.GetBool(EditorSessionStateKey, false); }
        }

        public static void SetEditorSessionOptIn(bool enabled)
        {
            SessionState.SetBool(EditorSessionStateKey, enabled);
            editorExperimentEnabled = enabled;
            if (enabled)
            {
                // DisableAndRestore clears the cached location and deliberately
                // stops lifecycle hooks. Re-arm location discovery on a later
                // Editor opt-in so a second safe toggle cycle can bind again.
                forceLocationRescan = true;
                nextEvaluationTime = 0f;
            }
            else if (Application.isPlaying)
                DisableAndRestore("Editor menu disabled the experiment");
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetEditorPlaySessionState()
        {
            editorExperimentEnabled = SessionState.GetBool(EditorSessionStateKey, false);
            lifecycleHooksActive = false;
            resourcesChecked = false;
            loadedPageMeshResource = null;
            pageSourceSeason = ClimateSeason.Summer;
            pageSourceWindowStyle = WindowStyle.Day;
            stockFallbackLogged = false;
            sourceLeaseEstablished = false;
            forceLocationRescan = true;
            lastObservedMapId = int.MinValue;
            nextEvaluationTime = 0f;
            lastBoundsDistance = -1f;
            lastEvaluationMilliseconds = 0f;
            evaluationCount = 0;
            state = editorExperimentEnabled
                ? PresentationState.WaitingForLocation
                : PresentationState.Disabled;
            candidateLocation = null;
            boundLocation = null;
            anchorSource = default(Source);
            wallSource = default(Source);
            pageMesh = null;
            pageMaterial = null;
            pageObject = null;
            pageRenderer = null;
            cachedPlayerObject = null;
            cachedPlayerGps = null;
            cachedPlayerController = null;
            lastFailure = editorExperimentEnabled ? "awaiting Daggerfall City" : "disabled by default";
        }
#endif

        public static string GetDiagnosticStatus()
        {
            string enabled = IsEditorExperimentEnabled ? "true" : "false";
            string pageState = pageRenderer == null
                ? "missing"
                : pageRenderer.enabled ? "enabled" : "disabled";
            string summary = string.Format(
                CultureInfo.InvariantCulture,
                "[V2_SPATIAL_HLOD] enabled={0} state={1} reason={2} map={3} distanceToPageBounds={4:F2} selection=both-screen-space-Far-and-both-bounds-visible interval={5:F2}s evaluations={6} lastEvaluation={7:F4}ms page={8} pageVariant={9} pageSubmeshes={10}",
                enabled,
                state,
                SafeToken(lastFailure),
                boundLocation != null ? boundLocation.Summary.MapID.ToString(CultureInfo.InvariantCulture) : "none",
                lastBoundsDistance,
                EvaluationIntervalSeconds,
                evaluationCount,
                lastEvaluationMilliseconds,
                pageState,
                pageMesh != null ? SafeToken(pageMesh.name) : "missing",
                pageMesh != null ? pageMesh.subMeshCount : 0);

            return summary + " " + FormatSourceStatus("CUSTAA05", anchorSource) + " " +
                FormatSourceStatus("WALLAA04", wallSource);
        }

        /// <summary>
        /// Tier owner calls this before restoring one member of the pair. The
        /// stock representations are restored first, then the page is hidden,
        /// all in the same synchronous editor frame.
        /// </summary>
        internal static void BeforeTargetTierOwnershipRelease(
            PortableRuntimeV2StockCombinedModelsTierTarget target)
        {
            if (target == null ||
                (!ReferenceEquals(anchorSource.Target, target) &&
                 !ReferenceEquals(wallSource.Target, target)))
                return;

            bool anchorRestored = anchorSource.Target == null ||
                anchorSource.Target.ClearSpatialHlodOverrideForExternalRestore();
            bool wallRestored = wallSource.Target == null ||
                wallSource.Target.ClearSpatialHlodOverrideForExternalRestore();

            if (pageRenderer != null)
                pageRenderer.enabled = false;
            sourceLeaseEstablished = false;
            state = PresentationState.WaitingForSources;
            lastFailure = anchorRestored && wallRestored
                ? "tier owner is restoring stock"
                : "renderer ownership changed during tier-owner restore";
            if (!anchorRestored || !wallRestored)
                LogFallbackWarning(lastFailure);
        }

        /// <summary>
        /// A page is valid only while both exact screen-space owners select
        /// FAR. Withdraw the page synchronously before either member changes
        /// to Near or Mid, leaving the current individual FAR/Stock source
        /// visible while the ordinary tier transition proceeds.
        /// </summary>
        internal static bool BeforeTargetLeavesFar(
            PortableRuntimeV2StockCombinedModelsTierTarget target)
        {
            if (target == null || state != PresentationState.Far || !sourceLeaseEstablished ||
                (!ReferenceEquals(anchorSource.Target, target) &&
                 !ReferenceEquals(wallSource.Target, target)))
                return true;

            bool anchorAcquired = false;
            bool wallAcquired = false;
            bool anchorRestored = anchorSource.Target == null ||
                anchorSource.Target.TrySetSpatialHlodOverride(false, false, false, out anchorAcquired);
            bool wallRestored = wallSource.Target == null ||
                wallSource.Target.TrySetSpatialHlodOverride(false, false, false, out wallAcquired);
            if (!anchorRestored || !wallRestored)
            {
                if (anchorRestored && anchorSource.Target != null)
                    TrySetSourcePresentation(anchorSource, true);
                if (wallRestored && wallSource.Target != null)
                    TrySetSourcePresentation(wallSource, true);
                lastFailure = "tier transition could not safely withdraw the FAR page";
                LogFallbackWarning(lastFailure);
                return false;
            }

            if (pageRenderer != null)
                pageRenderer.enabled = false;
            sourceLeaseEstablished = false;
            state = BothTargetsRequestedFar()
                ? PresentationState.IndividualFar
                : PresentationState.Near;
            lastFailure = "screen-space tier owner is leaving FAR";
            return true;
        }

        /// <summary>
        /// The RK owner calls this before disposing its tier manager so an
        /// active page cannot overlap the manager's stock restoration.
        /// </summary>
        internal static void RestoreBeforeTierOwnerShutdown()
        {
            if (state != PresentationState.Far && !sourceLeaseEstablished)
                return;

            RestorePresentation("exterior tier owner shutdown", false, false);
            state = PresentationState.WaitingForSources;
        }

        internal static void PrepareForTierOwnerActivation()
        {
            if (!IsEditorExperimentEnabled ||
                (!anchorSource.OwnershipAcquiredByHlod && !wallSource.OwnershipAcquiredByHlod))
                return;

            // If the Editor setting was enabled while this experiment already
            // held a standalone lease, release that lease before the normal
            // FarProxy manager registers these same targets.
            RestorePresentation("exterior tier owner activation", false, false);
            if (anchorSource.OwnershipAcquiredByHlod && anchorSource.Target != null)
                anchorSource.Target.TryRestoreTierOwnership();
            if (wallSource.OwnershipAcquiredByHlod && wallSource.Target != null)
                wallSource.Target.TryRestoreTierOwnership();

            anchorSource.OwnershipAcquiredByHlod = false;
            wallSource.OwnershipAcquiredByHlod = false;
            sourceLeaseEstablished = false;
            state = PresentationState.WaitingForSources;
            nextEvaluationTime = 0f;
        }

        private static void EvaluateOnce()
        {
            GameManager gameManager = GameManager.Instance;
            DaggerfallUnity dfUnity = DaggerfallUnity.Instance;
            if (gameManager == null || !gameManager.IsReady || dfUnity == null || !dfUnity.IsReady)
            {
                RestorePresentation("gameplay not ready", false, false);
                state = PresentationState.WaitingForLocation;
                return;
            }

            PlayerGPS playerGps;
            CharacterController playerController;
            if (!TryResolvePlayerReferences(out playerGps, out playerController))
            {
                RestorePresentation(lastFailure, false, false);
                state = PresentationState.WaitingForLocation;
                return;
            }

            int currentMapId = playerGps.CurrentMapID;
            if (currentMapId != lastObservedMapId)
            {
                lastObservedMapId = currentMapId;
                forceLocationRescan = true;
            }

            if (currentMapId != DaggerfallCityMapId)
            {
                RestorePresentation("player left Daggerfall City", false, false);
                state = PresentationState.WaitingForLocation;
                forceLocationRescan = true;
                return;
            }

            if (forceLocationRescan ||
                (candidateLocation != null && !candidateLocation.gameObject.activeInHierarchy))
                FindCandidateLocation(currentMapId);
            forceLocationRescan = false;

            if (candidateLocation == null)
            {
                RestorePresentation("Daggerfall City location is not loaded", false, false);
                state = PresentationState.WaitingForLocation;
                return;
            }

            if (boundLocation != candidateLocation || !AreBoundSourcesAlive())
            {
                RestorePresentation("location or source set changed", true, true);
                boundLocation = null;
                if (!TryBindLocation(candidateLocation, dfUnity, out lastFailure))
                {
                    state = PresentationState.StockFallback;
                    LogFallbackWarning(lastFailure);
                    return;
                }
            }

            if (!ValidateBoundLocation(candidateLocation, dfUnity, out lastFailure))
            {
                HoldStockFallback(lastFailure);
                return;
            }

            if (PortableRuntimeV2RK3326Profile.IsExteriorDistanceTiersActive &&
                (!anchorSource.Target.HasTierOwnership || !wallSource.Target.HasTierOwnership))
            {
                RestorePresentation("waiting for FarProxy tier ownership", false, false);
                state = PresentationState.WaitingForSources;
                return;
            }

            if (!sourceLeaseEstablished && !SetBothSourcesToNear())
            {
                HoldStockFallback("CombinedModels renderer ownership could not be acquired safely");
                return;
            }

            Vector3 playerPosition = playerController.transform.position;
            lastBoundsDistance = Mathf.Sqrt(pageRenderer.bounds.SqrDistance(playerPosition));
            bool bothTargetsAreFar = BothTargetsRequestedFar();
            Camera camera = Camera.main;
            bool bothTargetsVisible = AreBothSourceBoundsVisible(camera);
            bool pageEligible = bothTargetsAreFar && bothTargetsVisible;
            if (pageEligible && state != PresentationState.Far)
            {
                if (!SwitchToFar())
                    HoldStockFallback("FAR handoff failed; restored detailed stock sources");
            }
            else if (!pageEligible && state == PresentationState.Far)
            {
                if (!SwitchToNear())
                    HoldStockFallback("NEAR handoff failed; restored detailed stock sources");
            }
            else if (!pageEligible)
            {
                state = bothTargetsAreFar
                    ? PresentationState.IndividualFar
                    : PresentationState.Near;
                lastFailure = bothTargetsAreFar
                    ? "Both screen-space tiers are FAR; both individual RMB bounds must be visible before selecting the spatial page."
                    : "At least one screen-space tier is NEAR or MID; per-target presentation remains selected.";
            }
        }

        private static bool BothTargetsRequestedFar()
        {
            return anchorSource.Target != null && wallSource.Target != null &&
                anchorSource.Target.RequestedTier == PortableRuntimeV2ScreenSpaceTier.Far &&
                wallSource.Target.RequestedTier == PortableRuntimeV2ScreenSpaceTier.Far;
        }

        private static bool AreBothSourceBoundsVisible(Camera camera)
        {
            if (anchorSource.StockRenderer == null || wallSource.StockRenderer == null)
                return false;

            return AreBothBoundsVisible(
                camera, anchorSource.StockRenderer.bounds, wallSource.StockRenderer.bounds);
        }

        private static bool AreBothBoundsVisible(Camera camera, Bounds anchorBounds, Bounds wallBounds)
        {
            if (camera == null)
                return false;
            float anchorArea;
            float wallArea;
            return PortableRuntimeV2ScreenSpaceBoundsMetric.TryCalculateVisibleAreaFraction(
                    camera, anchorBounds, out anchorArea) && anchorArea > 0f &&
                PortableRuntimeV2ScreenSpaceBoundsMetric.TryCalculateVisibleAreaFraction(
                    camera, wallBounds, out wallArea) && wallArea > 0f;
        }

        private static bool TryResolvePlayerReferences(
            out PlayerGPS playerGps,
            out CharacterController playerController)
        {
            playerGps = null;
            playerController = null;
            if (cachedPlayerObject != null && cachedPlayerObject.activeInHierarchy &&
                cachedPlayerGps != null && cachedPlayerController != null)
            {
                playerGps = cachedPlayerGps;
                playerController = cachedPlayerController;
                return true;
            }

            ClearCachedPlayerReferences();
            GameObject playerObject;
            try
            {
                // Unlike GameManager.PlayerGPS, this lookup returns null while
                // the startup player is not spawned and does not log/throw.
                playerObject = GameObject.FindGameObjectWithTag("Player");
            }
            catch (UnityException)
            {
                lastFailure = "Player tag is not defined; waiting for gameplay readiness";
                return false;
            }

            if (playerObject == null)
            {
                lastFailure = "Player object is not spawned yet";
                return false;
            }

            PlayerGPS resolvedGps = playerObject.GetComponent<PlayerGPS>();
            CharacterController resolvedController = playerObject.GetComponent<CharacterController>();
            if (resolvedGps == null || resolvedController == null)
            {
                lastFailure = "spawned Player is missing PlayerGPS or CharacterController";
                return false;
            }

            cachedPlayerObject = playerObject;
            cachedPlayerGps = resolvedGps;
            cachedPlayerController = resolvedController;
            playerGps = resolvedGps;
            playerController = resolvedController;
            return true;
        }

        private static void ClearCachedPlayerReferences()
        {
            cachedPlayerObject = null;
            cachedPlayerGps = null;
            cachedPlayerController = null;
        }

        private static void FindCandidateLocation(int currentMapId)
        {
            candidateLocation = null;
            DaggerfallLocation[] locations = UnityEngine.Object.FindObjectsOfType<DaggerfallLocation>();
            int matches = 0;
            for (int i = 0; i < locations.Length; i++)
            {
                DaggerfallLocation location = locations[i];
                if (location == null || !location.gameObject.activeInHierarchy ||
                    location.Summary.MapID != currentMapId)
                    continue;

                candidateLocation = location;
                matches++;
            }

            if (matches != 1)
            {
                candidateLocation = null;
                lastFailure = matches == 0
                    ? "no loaded Daggerfall City root"
                    : "multiple Daggerfall City roots are loaded";
            }
        }

        private static bool TryBindLocation(
            DaggerfallLocation location,
            DaggerfallUnity dfUnity,
            out string error)
        {
            error = null;
            if (!ValidateLocationIdentity(location, dfUnity, out error) ||
                !TryLoadReusablePageAssets(location, out error))
                return false;

            Transform anchorRoot;
            Transform wallRoot;
            if (!TryFindUniqueBlockRoot(
                    location.transform,
                    "DaggerfallBlock [CUSTAA05.RMB]",
                    AnchorGridX,
                    AnchorGridZ,
                    out anchorRoot) ||
                !TryFindUniqueBlockRoot(
                    location.transform,
                    "DaggerfallBlock [WALLAA04.RMB]",
                    WallGridX,
                    WallGridZ,
                    out wallRoot))
            {
                error = "exact CUSTAA05/WALLAA04 RMB roots are absent or duplicated";
                return false;
            }

            if (!IsPageRelativeTransform(anchorRoot, wallRoot,
                    new Vector3(0f, 0f, RMBLayout.RMBSide)))
            {
                error = "WALLAA04 is not at the offline manifest offset from CUSTAA05";
                return false;
            }

            GameObject anchorCombined = FindCombinedModels(anchorRoot);
            GameObject wallCombined = FindCombinedModels(wallRoot);
            if (anchorCombined == null || wallCombined == null)
            {
                error = "one or both exact CombinedModels visuals are not ready";
                return false;
            }

            if (!ValidateRawBlockRecords(location.Summary.LegacyLocation, dfUnity,
                    "CUSTAA05.RMB", AnchorGridX, AnchorGridZ,
                    CUSTAA05BsaRecord, CUSTAA05BsaPosition, ExpectedCUSTAA05ModelIds, out error) ||
                !ValidateRawBlockRecords(location.Summary.LegacyLocation, dfUnity,
                    "WALLAA04.RMB", WallGridX, WallGridZ,
                    WALLAA04BsaRecord, WALLAA04BsaPosition, ExpectedWALLAA04ModelIds, out error))
                return false;

            Source nextAnchor;
            Source nextWall;
            if (!TryPrepareSource(anchorRoot, anchorCombined, 10545, 3515, 10, out nextAnchor, out error))
            {
                DestroyAddedTargetIfSafe(nextAnchor);
                return false;
            }
            if (!TryPrepareSource(wallRoot, wallCombined, 696, 232, 5, out nextWall, out error))
            {
                DestroyAddedTargetIfSafe(nextAnchor);
                DestroyAddedTargetIfSafe(nextWall);
                return false;
            }

            if (!IsPageRelativeTransform(anchorRoot, nextAnchor.StockRenderer.transform, Vector3.zero) ||
                !IsPageRelativeTransform(anchorRoot, nextWall.StockRenderer.transform,
                    new Vector3(0f, 0f, RMBLayout.RMBSide)))
            {
                DestroyAddedTargetIfSafe(nextAnchor);
                DestroyAddedTargetIfSafe(nextWall);
                error = "CombinedModels transforms do not match the offline page placement basis";
                return false;
            }

            anchorSource = nextAnchor;
            wallSource = nextWall;
            boundLocation = location;
            if (!CreateOrValidatePageObject(anchorRoot, out error))
            {
                DestroyPageObject();
                DestroyAddedTargetIfSafe(anchorSource);
                DestroyAddedTargetIfSafe(wallSource);
                anchorSource = default(Source);
                wallSource = default(Source);
                boundLocation = null;
                return false;
            }

            sourceLeaseEstablished = false;
            stockFallbackLogged = false;
            state = PresentationState.WaitingForSources;
            lastFailure = "exact manifest coverage validated";
            return true;
        }

        private static bool TryPrepareSource(
            Transform blockRoot,
            GameObject combinedModels,
            int expectedVertices,
            int expectedTriangles,
            int expectedSubmeshes,
            out Source source,
            out string error)
        {
            source = default(Source);
            error = null;
            if (combinedModels.GetComponent<PortableRuntimeV2StaticGeometryVisibilityTarget>() != null)
            {
                error = "another stock visibility owner is attached; refusing a competing renderer lease";
                return false;
            }

            PortableRuntimeV2StockCombinedModelsTierTarget target =
                combinedModels.GetComponent<PortableRuntimeV2StockCombinedModelsTierTarget>();
            bool addedTarget = false;
            if (target == null)
            {
                target = combinedModels.AddComponent<PortableRuntimeV2StockCombinedModelsTierTarget>();
                addedTarget = true;
            }

            MeshRenderer stockRenderer;
            Mesh stockMesh;
            MeshRenderer proxyRenderer;
            if (target == null || !target.TryGetSpatialHlodSource(out stockRenderer, out stockMesh, out proxyRenderer) ||
                stockRenderer == null || stockMesh == null || !combinedModels.activeInHierarchy)
            {
                error = "CombinedModels renderer/mesh is not available under the tier owner";
                source = new Source { Target = target, AddedTarget = addedTarget };
                return false;
            }

            int triangles;
            if (stockMesh.vertexCount != expectedVertices || stockMesh.subMeshCount != expectedSubmeshes ||
                !TryCountTriangles(stockMesh, out triangles) || triangles != expectedTriangles)
            {
                int actualTriangles;
                TryCountTriangles(stockMesh, out actualTriangles);
                error = string.Format(
                    CultureInfo.InvariantCulture,
                    "{0} stock mesh identity mismatch (vertices={1}, triangles={2}, submeshes={3})",
                    blockRoot.name,
                    stockMesh.vertexCount,
                    actualTriangles,
                    stockMesh.subMeshCount);
                source = new Source { Target = target, AddedTarget = addedTarget };
                return false;
            }

            source = new Source
            {
                BlockRoot = blockRoot,
                CombinedModelsObject = combinedModels,
                Target = target,
                StockRenderer = stockRenderer,
                FarProxyRenderer = proxyRenderer,
                StockMesh = stockMesh,
                AddedTarget = addedTarget,
            };
            return true;
        }

        private static bool ValidateLocationIdentity(
            DaggerfallLocation location,
            DaggerfallUnity dfUnity,
            out string error)
        {
            error = null;
            if (location == null || location.Summary.MapID != DaggerfallCityMapId)
            {
                error = "location is not the canonical Daggerfall City map";
                return false;
            }
            if (dfUnity == null || !dfUnity.IsReady || dfUnity.ContentReader == null ||
                !dfUnity.Option_CombineRMB || DaggerfallUnity.Settings.AssetInjection)
            {
                error = "stock CombinedModels inputs are unavailable or asset injection is active";
                return false;
            }
            if (location.ClimateUse != LocationClimateUse.UseLocation ||
                location.CurrentClimate != ClimateBases.Temperate ||
                !IsSupportedPageClimate(location.CurrentSeason, location.WindowTextureStyle))
            {
                error = "no exact prebuilt page matches the live Temperate season/window state";
                return false;
            }
            return true;
        }

        private static bool IsSupportedPageClimate(ClimateSeason season, WindowStyle windowStyle)
        {
            return (season == ClimateSeason.Summer && windowStyle == WindowStyle.Day) ||
                (season == ClimateSeason.Winter && windowStyle == WindowStyle.Day) ||
                (season == ClimateSeason.Winter && windowStyle == WindowStyle.Night);
        }

        private static bool ValidateRawBlockRecords(
            DFLocation location,
            DaggerfallUnity dfUnity,
            string expectedName,
            int gridX,
            int gridZ,
            int expectedBsaRecord,
            long expectedBsaPosition,
            uint[] expectedModelIds,
            out string error)
        {
            error = null;
            string mapName;
            DFBlock block;
            try
            {
                mapName = dfUnity.ContentReader.BlockFileReader.CheckName(
                    dfUnity.ContentReader.MapFileReader.GetRmbBlockName(location, gridX, gridZ));
                if (!string.Equals(mapName, expectedName, StringComparison.Ordinal))
                {
                    error = string.Format(
                        CultureInfo.InvariantCulture,
                        "map grid ({0},{1}) resolves to {2}, expected {3}",
                        gridX,
                        gridZ,
                        mapName,
                        expectedName);
                    return false;
                }
                block = dfUnity.ContentReader.BlockFileReader.GetBlock(mapName);
            }
            catch (Exception exception)
            {
                error = "BSA/map identity read failed: " + exception.GetType().Name;
                return false;
            }

            if (!string.Equals(block.Name, expectedName, StringComparison.Ordinal) ||
                block.Index != expectedBsaRecord || block.Position != expectedBsaPosition ||
                block.Type != DFBlock.BlockTypes.Rmb)
            {
                error = string.Format(
                    CultureInfo.InvariantCulture,
                    "{0} BSA identity mismatch (name={1}, record={2}, position={3})",
                    expectedName,
                    block.Name,
                    block.Index,
                    block.Position);
                return false;
            }

            if (block.RmbBlock.Misc3dObjectRecords != null && block.RmbBlock.Misc3dObjectRecords.Length != 0)
            {
                error = expectedName + " has excluded miscellaneous 3D records";
                return false;
            }

            int recordIndex = 0;
            DFBlock.RmbSubRecord[] subRecords = block.RmbBlock.SubRecords;
            if (subRecords != null)
            {
                for (int subRecordIndex = 0; subRecordIndex < subRecords.Length; subRecordIndex++)
                {
                    DFBlock.RmbBlock3dObjectRecord[] models =
                        subRecords[subRecordIndex].Exterior.Block3dObjectRecords;
                    if (models == null)
                        continue;
                    for (int modelIndex = 0; modelIndex < models.Length; modelIndex++)
                    {
                        if (recordIndex >= expectedModelIds.Length ||
                            models[modelIndex].ModelIdNum != expectedModelIds[recordIndex])
                        {
                            error = expectedName + " exterior 3D record order/identity differs from the offline manifest";
                            return false;
                        }
                        recordIndex++;
                    }
                }
            }

            if (recordIndex != expectedModelIds.Length)
            {
                error = string.Format(
                    CultureInfo.InvariantCulture,
                    "{0} has {1} exterior 3D records; expected exact coverage of {2}",
                    expectedName,
                    recordIndex,
                    expectedModelIds.Length);
                return false;
            }

            return true;
        }

        private static bool TryLoadReusablePageAssets(DaggerfallLocation location, out string error)
        {
            error = null;
            string selectedMeshResource;
            string expectedMeshName;
            if (location.CurrentSeason == ClimateSeason.Summer &&
                location.WindowTextureStyle == WindowStyle.Day)
            {
                selectedMeshResource = SummerDayPageMeshResource;
                expectedMeshName = "Daggerfall_CUSTAA05_WALLAA04_SpatialHlodPage";
            }
            else if (location.CurrentSeason == ClimateSeason.Winter &&
                location.WindowTextureStyle == WindowStyle.Day)
            {
                selectedMeshResource = WinterDayPageMeshResource;
                expectedMeshName = "Daggerfall_CUSTAA05_WALLAA04_WinterDay_SpatialHlodPage";
            }
            else if (location.CurrentSeason == ClimateSeason.Winter &&
                location.WindowTextureStyle == WindowStyle.Night)
            {
                selectedMeshResource = WinterNightPageMeshResource;
                expectedMeshName = "Daggerfall_CUSTAA05_WALLAA04_SpatialHlodPage_WinterNight";
            }
            else
            {
                error = "live climate/window state has no exact prebuilt HLOD page";
                return false;
            }

            if (!string.Equals(loadedPageMeshResource, selectedMeshResource, StringComparison.Ordinal))
            {
                pageMesh = Resources.Load<Mesh>(selectedMeshResource);
                loadedPageMeshResource = selectedMeshResource;
                pageSourceSeason = location.CurrentSeason;
                pageSourceWindowStyle = location.WindowTextureStyle;
            }
            if (!resourcesChecked)
            {
                resourcesChecked = true;
                pageMaterial = Resources.Load<Material>(PageMaterialResource);
            }

            if (pageMesh == null || pageMesh.name != expectedMeshName ||
                pageMaterial == null || pageMaterial.shader == null ||
                pageMaterial.shader.name != PortableRuntimeV2StockCombinedModelsTierTarget.FarShaderName)
            {
                error = "prebuilt page mesh identity/material resource is missing or incompatible for " +
                    location.CurrentSeason + "/" + location.WindowTextureStyle;
                return false;
            }

            Bounds expected = new Bounds(
                new Vector3(51.2f, 8.9625f, 81.6f),
                new Vector3(102.4f, 17.925f, 73.6f));
            int pageTriangles;
            if (pageMesh.vertexCount != 7236 || pageMesh.subMeshCount != 1 ||
                pageMesh.indexFormat != IndexFormat.UInt16 ||
                !TryCountTriangles(pageMesh, out pageTriangles) || pageTriangles != 2412 ||
                !BoundsMatch(pageMesh.bounds, expected, 0.025f))
            {
                error = "prebuilt page mesh identity/bounds do not match the generated artifact";
                return false;
            }

            return true;
        }

        private static bool CreateOrValidatePageObject(Transform anchorRoot, out string error)
        {
            error = null;
            if (pageObject == null)
            {
                pageObject = new GameObject(PageObjectName);
                pageObject.layer = anchorSource.StockRenderer.gameObject.layer;
                pageObject.transform.SetParent(anchorRoot, false);
                pageObject.transform.localPosition = Vector3.zero;
                pageObject.transform.localRotation = Quaternion.identity;
                pageObject.transform.localScale = Vector3.one;

                MeshFilter filter = pageObject.AddComponent<MeshFilter>();
                pageRenderer = pageObject.AddComponent<MeshRenderer>();
                filter.sharedMesh = pageMesh;
                pageRenderer.sharedMaterial = pageMaterial;
                pageRenderer.shadowCastingMode = ShadowCastingMode.Off;
                pageRenderer.receiveShadows = false;
                pageRenderer.lightProbeUsage = LightProbeUsage.Off;
                pageRenderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
                pageRenderer.enabled = false;
            }

            MeshFilter pageFilter = pageObject != null ? pageObject.GetComponent<MeshFilter>() : null;
            if (pageRenderer == null || pageObject == null || pageFilter == null ||
                pageObject.transform.parent != anchorRoot || pageObject.transform.localPosition != Vector3.zero ||
                Quaternion.Angle(pageObject.transform.localRotation, Quaternion.identity) > 0.01f ||
                pageObject.transform.localScale != Vector3.one || pageFilter.sharedMesh != pageMesh ||
                pageRenderer.sharedMaterial != pageMaterial)
            {
                error = "page renderer/transform no longer matches the prebuilt asset contract";
                return false;
            }

            Bounds pageBounds = pageRenderer.bounds;
            if (!BoundsContains(pageBounds, anchorSource.StockRenderer.bounds) ||
                !BoundsContains(pageBounds, wallSource.StockRenderer.bounds))
            {
                error = "conservative page bounds do not contain both exact CombinedModels sources";
                return false;
            }

            return true;
        }

        private static bool ValidateBoundLocation(
            DaggerfallLocation location,
            DaggerfallUnity dfUnity,
            out string error)
        {
            error = null;
            if (location == null || location != boundLocation ||
                location.Summary.MapID != DaggerfallCityMapId ||
                location.ClimateUse != LocationClimateUse.UseLocation ||
                location.CurrentClimate != ClimateBases.Temperate ||
                location.CurrentSeason != pageSourceSeason ||
                location.WindowTextureStyle != pageSourceWindowStyle ||
                !IsSupportedPageClimate(location.CurrentSeason, location.WindowTextureStyle))
            {
                error = "location identity or baked page climate/window state changed";
                return false;
            }

            string sourceFailure;
            if (!ValidateLiveSource(anchorSource, 10545, 3515, 10, out sourceFailure))
            {
                error = "CUSTAA05 " + sourceFailure;
                return false;
            }
            if (!ValidateLiveSource(wallSource, 696, 232, 5, out sourceFailure))
            {
                error = "WALLAA04 " + sourceFailure;
                return false;
            }

            if (!IsPageRelativeTransform(anchorSource.BlockRoot, wallSource.BlockRoot,
                    new Vector3(0f, 0f, RMBLayout.RMBSide)) ||
                !IsPageRelativeTransform(anchorSource.BlockRoot, anchorSource.StockRenderer.transform, Vector3.zero) ||
                !IsPageRelativeTransform(anchorSource.BlockRoot, wallSource.StockRenderer.transform,
                    new Vector3(0f, 0f, RMBLayout.RMBSide)))
            {
                error = "live block/CombinedModels transforms no longer match the page placement basis";
                return false;
            }

            return CreateOrValidatePageObject(anchorSource.BlockRoot, out error);
        }

        private static bool ValidateLiveSource(
            Source source,
            int vertices,
            int triangles,
            int submeshes,
            out string error)
        {
            error = null;
            bool hasTierOwnership = source.Target != null && source.Target.HasTierOwnership;
            if (source.BlockRoot == null || source.CombinedModelsObject == null || source.Target == null ||
                !source.Target.IsAlive || source.StockRenderer == null ||
                !source.CombinedModelsObject.activeInHierarchy)
            {
                error = "CombinedModels target or live references are unavailable";
                return false;
            }

            if (source.CombinedModelsObject.GetComponent<PortableRuntimeV2StockCombinedModelsTierTarget>() != source.Target)
            {
                error = "tier target component identity changed";
                return false;
            }

            if (!source.Target.TryGetSpatialHlodSource(out MeshRenderer renderer, out Mesh mesh, out MeshRenderer proxy))
            {
                error = "tier owner could not expose its stock source";
                return false;
            }

            if (renderer != source.StockRenderer)
            {
                error = "stock CombinedModels renderer identity changed";
                return false;
            }

            if (mesh != source.StockMesh)
            {
                error = "stock CombinedModels mesh identity changed";
                return false;
            }

            if (hasTierOwnership && !source.Target.HasExpectedSpatialHlodPresentationOwnership())
            {
                error = "tier owner presentation contract mismatch (" +
                    source.Target.GetSpatialHlodOwnershipDiagnostic() + ")";
                return false;
            }

            // The tier owner may publish or retire its FarProxy after this
            // controller first binds the exact stock CombinedModels sources.
            // Refresh that secondary representation only through the live
            // owner's accessor, after its own renderer/material contract has
            // passed above. The HLOD lease still controls which one is shown.
            source.FarProxyRenderer = proxy;

            if (mesh == null || mesh.vertexCount != vertices || mesh.subMeshCount != submeshes)
            {
                error = string.Format(
                    CultureInfo.InvariantCulture,
                    "stock mesh topology changed (vertices={0}, submeshes={1})",
                    mesh != null ? mesh.vertexCount : 0,
                    mesh != null ? mesh.subMeshCount : 0);
                return false;
            }

            int actualTriangles;
            if (!TryCountTriangles(mesh, out actualTriangles) || actualTriangles != triangles)
            {
                error = string.Format(
                    CultureInfo.InvariantCulture,
                    "stock mesh triangle count changed (triangles={0})",
                    actualTriangles);
                return false;
            }

            if (!hasTierOwnership && (source.Target.HasSpatialHlodOverride ||
                !source.StockRenderer.enabled ||
                (source.FarProxyRenderer != null && source.FarProxyRenderer.enabled)))
            {
                error = "unowned source is not in the visible stock state";
                return false;
            }

            return true;
        }

        private static bool SetBothSourcesToNear()
        {
            // Keep the covering page visible until both source renderers have
            // accepted the NEAR lease. These calls are synchronous, so Unity
            // cannot render an intermediate pair state.
            if (pageRenderer != null)
                pageRenderer.enabled = true;

            bool anchorOkay = TrySetSourcePresentation(anchorSource, false);
            bool wallOkay = TrySetSourcePresentation(wallSource, false);
            if (!anchorOkay || !wallOkay)
            {
                if (pageRenderer != null)
                    pageRenderer.enabled = false;
                sourceLeaseEstablished = false;
                return false;
            }

            if (pageRenderer != null)
                pageRenderer.enabled = false;
            sourceLeaseEstablished = true;
            state = PresentationState.Near;
            return true;
        }

        private static bool SwitchToFar()
        {
            if (pageRenderer == null || !pageRenderer.gameObject.activeInHierarchy)
                return false;

            // Publish the exact prebuilt page before suppressing either source.
            pageRenderer.enabled = true;
            bool anchorOkay = TrySetSourcePresentation(anchorSource, true);
            bool wallOkay = TrySetSourcePresentation(wallSource, true);
            if (anchorOkay && wallOkay)
            {
                sourceLeaseEstablished = true;
                state = PresentationState.Far;
                return true;
            }

            // Roll back both owners while the page still covers the pair.
            bool anchorNear = TrySetSourcePresentation(anchorSource, false);
            bool wallNear = TrySetSourcePresentation(wallSource, false);
            if (anchorNear && wallNear)
                pageRenderer.enabled = false;
            sourceLeaseEstablished = anchorNear && wallNear;
            state = sourceLeaseEstablished ? PresentationState.Near : PresentationState.StockFallback;
            return false;
        }

        private static bool SwitchToNear()
        {
            if (pageRenderer == null)
                return false;

            // ValidateBoundLocation has just proved that the source renderers,
            // meshes, transforms, and owner state are still ready. Restore both
            // detailed visuals before hiding the page to avoid a blank frame.
            pageRenderer.enabled = true;
            bool anchorOkay = TrySetSourcePresentation(anchorSource, false);
            bool wallOkay = TrySetSourcePresentation(wallSource, false);
            if (!anchorOkay || !wallOkay)
                return false;

            pageRenderer.enabled = false;
            sourceLeaseEstablished = true;
            state = BothTargetsRequestedFar()
                ? PresentationState.IndividualFar
                : PresentationState.Near;
            return true;
        }

        private static bool TrySetSourcePresentation(Source source, bool pageSelected)
        {
            if (source.Target == null)
                return false;

            bool acquired;
            bool okay = source.Target.TrySetSpatialHlodOverride(
                true,
                pageSelected,
                IsEditorExperimentEnabled,
                out acquired);
            source.OwnershipAcquiredByHlod |= acquired;
            return okay;
        }

        private static void HoldStockFallback(string reason)
        {
            bool anchorOkay = TryRestoreSourceToNear(anchorSource);
            bool wallOkay = TryRestoreSourceToNear(wallSource);
            if (pageRenderer != null)
                pageRenderer.enabled = false;

            sourceLeaseEstablished = anchorOkay && wallOkay;
            state = PresentationState.StockFallback;
            lastFailure = reason;
            LogFallbackWarning(reason);
        }

        private static bool TryRestoreSourceToNear(Source source)
        {
            if (source.Target == null)
                return source.StockRenderer != null && source.StockRenderer.enabled;

            if (!source.Target.HasTierOwnership)
                return source.StockRenderer != null && source.StockRenderer.enabled;

            if (!source.Target.HasSpatialHlodOverride)
                return source.Target.HasExpectedSpatialHlodPresentationOwnership();

            bool acquired;
            bool okay = source.Target.TrySetSpatialHlodOverride(
                true,
                false,
                IsEditorExperimentEnabled,
                out acquired);
            source.OwnershipAcquiredByHlod |= acquired;
            return okay;
        }

        private static bool AreBoundSourcesAlive()
        {
            return boundLocation != null && anchorSource.BlockRoot != null && wallSource.BlockRoot != null &&
                anchorSource.Target != null && wallSource.Target != null && pageObject != null;
        }

        private static void RestorePresentation(
            string reason,
            bool clearBindings,
            bool destroyOwnedTargets,
            bool logRestoredSourceState = false)
        {
            bool anchorRestored = true;
            bool wallRestored = true;
            if (anchorSource.Target != null && anchorSource.Target.HasTierOwnership)
            {
                bool acquired;
                anchorRestored = anchorSource.Target.TrySetSpatialHlodOverride(
                    false, false, false, out acquired);
            }
            if (wallSource.Target != null && wallSource.Target.HasTierOwnership)
            {
                bool acquired;
                wallRestored = wallSource.Target.TrySetSpatialHlodOverride(
                    false, false, false, out acquired);
            }

            if (pageRenderer != null)
                pageRenderer.enabled = false;
            sourceLeaseEstablished = false;

            if (anchorRestored && anchorSource.Target != null &&
                anchorSource.Target.RequestedTier != PortableRuntimeV2ScreenSpaceTier.Far)
            {
                PortableRuntimeV2UniversalRmbRuntimeTarget hybrid =
                    anchorSource.Target.GetComponent<PortableRuntimeV2UniversalRmbRuntimeTarget>();
                if (hybrid != null)
                    anchorRestored = hybrid.AfterStockTierPresentationChange(
                        anchorSource.Target.RequestedTier, false);
            }
            if (wallRestored && wallSource.Target != null &&
                wallSource.Target.RequestedTier != PortableRuntimeV2ScreenSpaceTier.Far)
            {
                PortableRuntimeV2UniversalRmbRuntimeTarget hybrid =
                    wallSource.Target.GetComponent<PortableRuntimeV2UniversalRmbRuntimeTarget>();
                if (hybrid != null)
                    wallRestored = hybrid.AfterStockTierPresentationChange(
                        wallSource.Target.RequestedTier, false);
            }
            if (!anchorRestored || !wallRestored)
                LogFallbackWarning("safe stock restoration encountered a renderer ownership mismatch: " + reason);

            if (logRestoredSourceState)
            {
                Debug.Log(
                    "[V2_SPATIAL_HLOD] post-restore page=" +
                    (pageRenderer != null && pageRenderer.enabled ? "on" : "off") + " " +
                    FormatSourceStatus("CUSTAA05", anchorSource) + " " +
                    FormatSourceStatus("WALLAA04", wallSource));
            }

            if (destroyOwnedTargets)
            {
                ReleaseHlodOnlyOwnership(anchorSource);
                ReleaseHlodOnlyOwnership(wallSource);
                if (anchorSource.AddedTarget)
                    DestroyAddedTargetIfSafe(anchorSource);
                if (wallSource.AddedTarget)
                    DestroyAddedTargetIfSafe(wallSource);
            }

            if (clearBindings)
            {
                DestroyPageObject();
                anchorSource = default(Source);
                wallSource = default(Source);
                boundLocation = null;
            }

            lastFailure = reason ?? "restored";
        }

        private static void ReleaseHlodOnlyOwnership(Source source)
        {
            if (!source.OwnershipAcquiredByHlod || source.Target == null || !source.Target.HasTierOwnership ||
                PortableRuntimeV2RK3326Profile.IsExteriorDistanceTiersActive)
                return;

            source.Target.TryRestoreTierOwnership();
        }

        private static void DestroyAddedTargetIfSafe(Source source)
        {
            if (!source.AddedTarget || source.Target == null ||
                PortableRuntimeV2RK3326Profile.IsExteriorDistanceTiersActive)
                return;

            UnityEngine.Object.Destroy(source.Target);
        }

        private static void DestroyPageObject()
        {
            if (pageRenderer != null)
                pageRenderer.enabled = false;
            if (pageObject != null)
            {
                if (Application.isPlaying)
                    UnityEngine.Object.Destroy(pageObject);
                else
                    UnityEngine.Object.DestroyImmediate(pageObject);
            }
            pageObject = null;
            pageRenderer = null;
        }

        private static void EnsureLifecycleHooks()
        {
            if (lifecycleHooksActive)
                return;

            StreamingWorld.OnReady += OnStreamingWorldReady;
            StreamingWorld.OnUpdateTerrainsStart += OnStreamingUpdateStart;
            StreamingWorld.OnUpdateTerrainsEnd += OnStreamingUpdateEnd;
            StreamingWorld.OnClearStreamingWorld += OnStreamingWorldCleared;
            StreamingWorld.OnUpdateLocationGameObject += OnLocationUpdated;
            StreamingWorld.OnAvailableLocationGameObject += OnLocationAvailable;
            StreamingWorld.OnTeleportToCoordinates += OnTeleport;
            StreamingWorld.OnFloatingOriginChange += OnFloatingOriginChanged;
            SceneManager.sceneUnloaded += OnSceneUnloaded;
            lifecycleHooksActive = true;
        }

        private static void RemoveLifecycleHooks()
        {
            if (!lifecycleHooksActive)
                return;

            StreamingWorld.OnReady -= OnStreamingWorldReady;
            StreamingWorld.OnUpdateTerrainsStart -= OnStreamingUpdateStart;
            StreamingWorld.OnUpdateTerrainsEnd -= OnStreamingUpdateEnd;
            StreamingWorld.OnClearStreamingWorld -= OnStreamingWorldCleared;
            StreamingWorld.OnUpdateLocationGameObject -= OnLocationUpdated;
            StreamingWorld.OnAvailableLocationGameObject -= OnLocationAvailable;
            StreamingWorld.OnTeleportToCoordinates -= OnTeleport;
            StreamingWorld.OnFloatingOriginChange -= OnFloatingOriginChanged;
            SceneManager.sceneUnloaded -= OnSceneUnloaded;
            lifecycleHooksActive = false;
        }

        private static void OnStreamingWorldReady()
        {
            forceLocationRescan = true;
            nextEvaluationTime = 0f;
        }

        private static void OnStreamingUpdateStart()
        {
            RestorePresentation("StreamingWorld update started", false, false);
            state = PresentationState.WaitingForSources;
            nextEvaluationTime = 0f;
        }

        private static void OnStreamingUpdateEnd()
        {
            forceLocationRescan = true;
            nextEvaluationTime = 0f;
        }

        private static void OnStreamingWorldCleared()
        {
            RestorePresentation("StreamingWorld cleared", true, true);
            candidateLocation = null;
            state = PresentationState.WaitingForLocation;
            forceLocationRescan = true;
        }

        private static void OnLocationUpdated(GameObject locationObject, bool allowYield)
        {
            RestorePresentation("StreamingWorld location replaced", true, true);
            boundLocation = null;
            candidateLocation = locationObject != null
                ? locationObject.GetComponent<DaggerfallLocation>()
                : null;
            if (candidateLocation == null || candidateLocation.Summary.MapID != DaggerfallCityMapId)
                candidateLocation = null;
            forceLocationRescan = candidateLocation == null;
            nextEvaluationTime = 0f;
            state = PresentationState.WaitingForLocation;
        }

        private static void OnLocationAvailable()
        {
            forceLocationRescan = true;
            nextEvaluationTime = 0f;
        }

        private static void OnTeleport(DFPosition worldPosition)
        {
            RestorePresentation("StreamingWorld teleport", true, true);
            candidateLocation = null;
            state = PresentationState.WaitingForLocation;
            forceLocationRescan = true;
            nextEvaluationTime = 0f;
        }

        private static void OnFloatingOriginChanged()
        {
            // The page is parented to the CUSTAA05 block root, so the same
            // floating-origin transform moves the page and both sources.
            nextEvaluationTime = 0f;
        }

        private static void OnSceneUnloaded(Scene scene)
        {
            RestorePresentation("Unity scene unloaded", true, true);
            ClearCachedPlayerReferences();
            candidateLocation = null;
            state = PresentationState.WaitingForLocation;
            forceLocationRescan = true;
        }

        private static bool TryFindUniqueBlockRoot(
            Transform location,
            string name,
            int gridX,
            int gridZ,
            out Transform blockRoot)
        {
            blockRoot = null;
            if (location == null)
                return false;

            Transform[] children = location.GetComponentsInChildren<Transform>(true);
            Vector3 expectedLocationLocal = new Vector3(
                gridX * RMBLayout.RMBSide,
                0f,
                gridZ * RMBLayout.RMBSide);
            int matches = 0;
            for (int i = 0; i < children.Length; i++)
            {
                Transform candidate = children[i];
                if (candidate == null || !candidate.gameObject.activeInHierarchy ||
                    !string.Equals(candidate.name, name, StringComparison.Ordinal))
                    continue;

                Vector3 candidateLocationLocal = location.InverseTransformPoint(candidate.position);
                float dx = candidateLocationLocal.x - expectedLocationLocal.x;
                float dz = candidateLocationLocal.z - expectedLocationLocal.z;
                if (dx * dx + dz * dz > 0.0025f)
                    continue;

                blockRoot = candidate;
                matches++;
            }

            if (matches != 1)
            {
                blockRoot = null;
                return false;
            }
            return true;
        }

        private static GameObject FindCombinedModels(Transform blockRoot)
        {
            if (blockRoot == null)
                return null;
            Transform models = blockRoot.Find("Models");
            Transform combined = models != null ? models.Find("CombinedModels") : null;
            return combined != null ? combined.gameObject : null;
        }

        private static bool IsPageRelativeTransform(Transform basis, Transform candidate, Vector3 expectedPosition)
        {
            if (basis == null || candidate == null)
                return false;

            Vector3 relativePosition = basis.InverseTransformPoint(candidate.position);
            if ((relativePosition - expectedPosition).sqrMagnitude > 0.0004f)
                return false;

            if (Quaternion.Angle(basis.rotation, candidate.rotation) > 0.1f)
                return false;

            Vector3 basisScale = basis.lossyScale;
            Vector3 candidateScale = candidate.lossyScale;
            return (basisScale - candidateScale).sqrMagnitude <= 0.0001f;
        }

        private static bool TryCountTriangles(Mesh mesh, out int triangles)
        {
            triangles = 0;
            if (mesh == null || mesh.subMeshCount <= 0)
                return false;

            long indexCount = 0;
            for (int submesh = 0; submesh < mesh.subMeshCount; submesh++)
            {
                if (mesh.GetTopology(submesh) != MeshTopology.Triangles)
                    return false;
                indexCount += mesh.GetIndexCount(submesh);
            }

            if (indexCount <= 0 || indexCount % 3 != 0 || indexCount / 3 > int.MaxValue)
                return false;
            triangles = (int)(indexCount / 3);
            return true;
        }

        private static bool BoundsContains(Bounds outer, Bounds inner)
        {
            const float epsilon = 0.05f;
            Vector3 min = outer.min - Vector3.one * epsilon;
            Vector3 max = outer.max + Vector3.one * epsilon;
            return inner.min.x >= min.x && inner.min.y >= min.y && inner.min.z >= min.z &&
                inner.max.x <= max.x && inner.max.y <= max.y && inner.max.z <= max.z;
        }

        private static bool BoundsMatch(Bounds actual, Bounds expected, float tolerance)
        {
            Vector3 toleranceVector = Vector3.one * tolerance;
            return (actual.center - expected.center).sqrMagnitude <= tolerance * tolerance &&
                (actual.size - expected.size).sqrMagnitude <= toleranceVector.sqrMagnitude;
        }

        private static string FormatSourceStatus(string name, Source source)
        {
            if (source.Target == null)
                return name + "[missing]";

            bool stockEnabled = source.StockRenderer != null && source.StockRenderer.enabled;
            bool proxyEnabled = source.FarProxyRenderer != null && source.FarProxyRenderer.enabled;
            return string.Format(
                CultureInfo.InvariantCulture,
                "{0}[stock={1}/{2};proxy={3}/{4};mesh={5}/{6};owner={7};hlod={8};tierState={9}]",
                name,
                stockEnabled ? "on" : "off",
                source.StockMesh != null ? source.StockMesh.subMeshCount : 0,
                proxyEnabled ? "on" : "off",
                source.FarProxyRenderer != null && source.FarProxyRenderer.GetComponent<MeshFilter>() != null &&
                    source.FarProxyRenderer.GetComponent<MeshFilter>().sharedMesh != null
                    ? source.FarProxyRenderer.GetComponent<MeshFilter>().sharedMesh.subMeshCount
                    : 0,
                source.StockMesh != null ? source.StockMesh.vertexCount : 0,
                source.StockMesh != null ? source.StockMesh.subMeshCount : 0,
                source.Target.HasTierOwnership,
                source.Target.HasSpatialHlodOverride,
                source.Target.GetSpatialHlodOwnershipDiagnostic());
        }

        private static string SafeToken(string value)
        {
            return string.IsNullOrEmpty(value) ? "none" : value.Replace(' ', '_').Replace(';', '_');
        }

        private static void LogFallbackWarning(string reason)
        {
            if (stockFallbackLogged)
                return;
            stockFallbackLogged = true;
            Debug.LogWarning("[V2_SPATIAL_HLOD] Stock presentation retained/restored: " + reason);
        }
    }
}
