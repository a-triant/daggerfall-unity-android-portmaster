#if UNITY_EDITOR || DEVELOPMENT_BUILD || PORTABLE_RUNTIME_V2_FRAMEWORK_DIAGNOSTICS || PORTABLE_RUNTIME_V2_VISIBILITY_SNAPSHOT_ONLY_DIAGNOSTICS
using System;
using System.Globalization;
using System.Collections.Generic;
using System.Text;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    /// <summary>
    /// One-shot, bounded renderer-bounds census for manual visibility
    /// diagnostics. This reports frustum candidates, not submitted draws or
    /// visible pixels, and never changes renderer or gameplay state.
    /// </summary>
    public static class PortableRuntimeV2VisibilityDiagnosticSnapshot
    {
        private const int MaximumVisitedGameObjects = 16384;
        private const int MaximumLoadedScenes = 64;
        private const int MaximumTierTargetDiagnosticRows = 128;
        private const int MaximumFailureMaterialSlotsPerTarget = 8;
        private const int MaximumKeywordsPerFailureSlot = 12;
        private const string CombinedModelsName = "CombinedModels";
        private const string FarProxyName = "PortableRuntimeV2 FAR CombinedModels";

        private struct Census
        {
            internal int VisitedGameObjects;
            internal bool Truncated;
            internal int InvalidBounds;
            internal int MeshRenderersEnabled;
            internal int MeshRendererForceOff;
            internal int MeshRendererFrustumCandidates;
            internal int SkinnedRenderersEnabled;
            internal int SkinnedFrustumCandidates;
            internal int OtherMeshRenderers;
            internal int OtherMeshFrustumCandidates;
            internal int FlatBillboards;
            internal int FlatBillboardCandidates;
            internal int NatureBatches;
            internal int NatureBatchCandidates;
            internal int TerrainNatureBatches;
            internal int TerrainNatureBatchCandidates;
            internal int LocationNatureBatches;
            internal int LocationNatureBatchCandidates;
            internal int UnclassifiedNatureBatches;
            internal int UnclassifiedNatureBatchCandidates;
            internal int TerrainTiles;
            internal int TerrainTileCandidates;
            internal int CombinedModels;
            internal int CombinedModelsFrustumCandidates;
            internal int CombinedModelsWithoutTierTarget;
            internal int UnsupportedCombinedModelsFrustumCandidates;
            internal int TierComponents;
            internal int RegisteredTierTargets;
            internal int ProfileTrackedTierTargets;
            internal int ManagerRegisteredTierTargets;
            internal int QueuedTierTargets;
            internal int UnattemptedTierTargets;
            internal int RejectedTierRegistrations;
            internal int TierRegistrationRequests;
            internal int TierManagerRegistrationAttempts;
            internal int TierTargetRowsOmitted;
            internal List<string> TierTargetDiagnosticRows;
            internal int PendingFarBuilds;
            internal int FarFallbackTargets;
            internal int FarFailureTargets;
            internal int StockRenderersEnabled;
            internal int FarProxyRenderersEnabled;
            internal int NearFrustumCandidates;
            internal int MidFrustumCandidates;
            internal int FarFrustumCandidates;
            internal int CandidateSourceSubmeshSlots;
            internal int RequestedNearTargets;
            internal int RequestedMidTargets;
            internal int RequestedFarTargets;
            internal int ActiveArraySourceRenderers;
            internal int ActiveStockSourceRenderers;
            internal int SuppressedOriginalRenderers;
            internal int FarSuppressedOriginalRenderers;
            internal int FarActiveStockFallbackRenderers;
            internal int ActiveOfflineFarCatalogProxies;
            internal int ActiveGenericFarRuntimeProxies;
            internal int CameraFrustumFarProxies;
            internal int ActiveHybridTargets;
            internal int HybridTargets;
            internal int FarFallbackWithoutPrimaryReason;
            internal int[] FarFallbackPrimaryReasonCounts;
            internal int LegacyCullerPresentCount;
            internal bool LegacyManagerEnabled;
            internal bool LegacySettingAvailable;
            internal bool LegacyEnableObjectCulling;
            internal bool LegacyCullerLogicallyEnabled;
            internal bool LegacyPortableHandheldSuppression;
            internal int LegacyOwnedObjects;
            internal int LegacyOwnedBillboards;
            internal int LegacyOwnedFoeSpawners;
            internal int LegacyOwnedEnemies;
            internal int LegacyOwnedDungeonBlocks;
            internal int LegacyOwnedActionDoors;
            internal int LegacyOwnedStaticNPCs;
            internal int LegacyOwnedLoot;
            internal int LegacyOwnedUnknown;
        }

        private static readonly Transform[] traversalStack =
            new Transform[MaximumVisitedGameObjects];
        private static readonly List<GameObject> rootScratch =
            new List<GameObject>(MaximumVisitedGameObjects);
        private static readonly Plane[] frustumPlanes = new Plane[6];
        private static int traversalCount;

        public static void CaptureAndLog(string captureLabel)
        {
            Camera camera = Camera.main;
            bool hasFrustum = camera != null && camera.enabled &&
                camera.gameObject.activeInHierarchy;
            if (hasFrustum)
                GeometryUtility.CalculateFrustumPlanes(camera, frustumPlanes);

            Census census = new Census
            {
                FarFallbackPrimaryReasonCounts = new int[64],
                TierTargetDiagnosticRows = new List<string>(32),
            };
            int cameraMask = hasFrustum ? camera.cullingMask : 0;
            string scanError = null;
            try
            {
                ScanLoadedScenes(camera, hasFrustum, cameraMask, ref census);
            }
            catch (Exception exception)
            {
                census.Truncated = true;
                scanError = exception.GetType().Name;
            }
            finally
            {
                ClearTraversalScratch();
            }

            CaptureLegacySettingsState(ref census);

            StringBuilder summary = new StringBuilder(2048);
            summary.Append("visibility.snapshot label=")
                .Append(string.IsNullOrEmpty(captureLabel) ? "manual" : captureLabel)
                .Append(" timestampUtc=")
                .Append(DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture))
                .Append(" frame=")
                .Append(Time.frameCount)
                .Append(" scope=active-loaded-scenes boundsCandidatesOnly=true")
                .Append(" truncated=")
                .Append(census.Truncated)
                .Append(" scanError=")
                .Append(scanError ?? "none");
            if (hasFrustum)
            {
                summary.Append(" cameraId=")
                    .Append(camera.GetInstanceID())
                    .Append(" cameraName=\"")
                    .Append(EscapeLogValue(camera.name))
                    .Append('"');
                summary.AppendFormat(
                    CultureInfo.InvariantCulture,
                    " cameraPos=({0:0.0},{1:0.0},{2:0.0}) cameraForward=({3:0.00},{4:0.00},{5:0.00}) far={6:0.0} mask=0x{7:X8} occlusionFlag={8}",
                    camera.transform.position.x,
                    camera.transform.position.y,
                    camera.transform.position.z,
                    camera.transform.forward.x,
                    camera.transform.forward.y,
                    camera.transform.forward.z,
                    camera.farClipPlane,
                    cameraMask,
                    camera.useOcclusionCulling);
            }
            else
            {
                summary.Append(" cameraId=UNAVAILABLE cameraName=\"UNAVAILABLE\" camera=UNAVAILABLE frustum=UNAVAILABLE");
            }

            summary.AppendFormat(
                CultureInfo.InvariantCulture,
                " scan.visited={0} invalidBounds={1} mesh.enabled={2} mesh.forceOff={3} mesh.frustum={4} skinned.enabled={5} skinned.frustum={6} otherMesh={7}/{8} flatBillboard={9}/{10} natureBatch={11}/{12} nature.terrain={13}/{14} nature.location={15}/{16} nature.unclassified={17}/{18} terrain={19}/{20}",
                census.VisitedGameObjects,
                census.InvalidBounds,
                census.MeshRenderersEnabled,
                census.MeshRendererForceOff,
                census.MeshRendererFrustumCandidates,
                census.SkinnedRenderersEnabled,
                census.SkinnedFrustumCandidates,
                census.OtherMeshRenderers,
                census.OtherMeshFrustumCandidates,
                census.FlatBillboards,
                census.FlatBillboardCandidates,
                census.NatureBatches,
                census.NatureBatchCandidates,
                census.TerrainNatureBatches,
                census.TerrainNatureBatchCandidates,
                census.LocationNatureBatches,
                census.LocationNatureBatchCandidates,
                census.UnclassifiedNatureBatches,
                census.UnclassifiedNatureBatchCandidates,
                census.TerrainTiles,
                census.TerrainTileCandidates);
            summary.AppendFormat(
                CultureInfo.InvariantCulture,
                " legacy.cullerPresent={0} legacy.managerEnabled={1} legacy.settingKnown={2} legacy.EnableObjectCulling={3} legacy.logicallyEnabled={4} legacy.portableSuppressed={5} legacy.owned={6} legacy.ownedBillboard={7} legacy.ownedFoeSpawner={8} legacy.ownedEnemy={9} legacy.ownedDungeonBlock={10} legacy.ownedActionDoor={11} legacy.ownedStaticNPC={12} legacy.ownedLoot={13} legacy.ownedUnknown={14}",
                census.LegacyCullerPresentCount,
                census.LegacyManagerEnabled,
                census.LegacySettingAvailable,
                census.LegacySettingAvailable ? census.LegacyEnableObjectCulling.ToString() : "UNAVAILABLE",
                census.LegacyCullerLogicallyEnabled,
                census.LegacyPortableHandheldSuppression,
                census.LegacyOwnedObjects,
                census.LegacyOwnedBillboards,
                census.LegacyOwnedFoeSpawners,
                census.LegacyOwnedEnemies,
                census.LegacyOwnedDungeonBlocks,
                census.LegacyOwnedActionDoors,
                census.LegacyOwnedStaticNPCs,
                census.LegacyOwnedLoot,
                census.LegacyOwnedUnknown);
            summary.AppendFormat(
                CultureInfo.InvariantCulture,
                " combined.tracked={0} combined.sourceRendererActive={1} combined.frustumCandidates={2} combined.noTierTarget={3} combined.unsupportedFrustum={4} tier.components={5} tier.registered={6} tier.requested.NEAR={7} tier.requested.MID={8} tier.requested.FAR={9} tier.frustum.NEAR={10} tier.frustum.MID={11} tier.frustum.FAR={12} tier.activeFarProxy={13} tier.pendingFar={14} tier.stockFallback={15} tier.proxyFailure={16} candidateSourceSubmeshSlotsApprox={17}",
                census.CombinedModels,
                census.StockRenderersEnabled,
                census.CombinedModelsFrustumCandidates,
                census.CombinedModelsWithoutTierTarget,
                census.UnsupportedCombinedModelsFrustumCandidates,
                census.TierComponents,
                census.RegisteredTierTargets,
                census.RequestedNearTargets,
                census.RequestedMidTargets,
                census.RequestedFarTargets,
                census.NearFrustumCandidates,
                census.MidFrustumCandidates,
                census.FarFrustumCandidates,
                census.FarProxyRenderersEnabled,
                census.PendingFarBuilds,
                census.FarFallbackTargets,
                census.FarFailureTargets,
                census.CandidateSourceSubmeshSlots);
            summary.AppendFormat(
                CultureInfo.InvariantCulture,
                " farTierSchema=1 rmb.tierTargetsLoaded={0} rmb.tierTargetsOwned={1} rmb.ownerTracked={2} farProxy.activeOfflineCatalog={3} farProxy.activeGenericRuntime={4} farProxy.cameraFrustumCandidates={5} originalRenderer.suppressed={6} originalRenderer.suppressedFAR={7} farFallback.activeSourceRenderer={8} sourceRenderer.activeArray={9} sourceRenderer.activeStock={10} hybrid.targetsLoaded={11} hybrid.active={12} farFallback.withoutPrimaryReason={13}",
                census.TierComponents,
                census.RegisteredTierTargets,
                PortableRuntimeV2RK3326Profile.TrackedExteriorTierTargetsForDiagnostics,
                census.ActiveOfflineFarCatalogProxies,
                census.ActiveGenericFarRuntimeProxies,
                census.CameraFrustumFarProxies,
                census.SuppressedOriginalRenderers,
                census.FarSuppressedOriginalRenderers,
                census.FarActiveStockFallbackRenderers,
                census.ActiveArraySourceRenderers,
                census.ActiveStockSourceRenderers,
                census.HybridTargets,
                census.ActiveHybridTargets,
                census.FarFallbackWithoutPrimaryReason);
            summary.AppendFormat(
                CultureInfo.InvariantCulture,
                " tier.registration.profileTracked={0} managerRegistered={1} queued={2} unattempted={3} rejected={4} requests={5} managerAttempts={6} targetRowsOmitted={7}",
                census.ProfileTrackedTierTargets,
                census.ManagerRegisteredTierTargets,
                census.QueuedTierTargets,
                census.UnattemptedTierTargets,
                census.RejectedTierRegistrations,
                census.TierRegistrationRequests,
                census.TierManagerRegistrationAttempts,
                census.TierTargetRowsOmitted);
            AppendFarFallbackReasons(summary, census.FarFallbackPrimaryReasonCounts);
            AppendTierOwnerConfiguration(summary);
            AppendTierRuntimeCounters(summary);
            Debug.Log(summary.ToString());
            if (census.TierTargetDiagnosticRows != null)
            {
                for (int i = 0; i < census.TierTargetDiagnosticRows.Count; i++)
                    Debug.Log(census.TierTargetDiagnosticRows[i]);
            }
            if (census.TierTargetRowsOmitted > 0)
            {
                Debug.Log(string.Format(
                    CultureInfo.InvariantCulture,
                    "visibility.snapshot.targetsOmitted count={0} limit={1}",
                    census.TierTargetRowsOmitted,
                    MaximumTierTargetDiagnosticRows));
            }
        }

        private static void AppendFarFallbackReasons(StringBuilder summary, int[] reasonCounts)
        {
            summary.Append(" farFallback.primaryReasons=");
            bool wroteReason = false;
            if (reasonCounts != null)
            {
                int reasonLimit = Math.Min(
                    reasonCounts.Length,
                    (int)PortableRuntimeV2StockCombinedModelsFarFailureReason.RendererAuthorityConflict + 1);
                for (int reasonIndex = 1; reasonIndex < reasonLimit; reasonIndex++)
                {
                    int count = reasonCounts[reasonIndex];
                    if (count <= 0)
                        continue;

                    if (wroteReason)
                        summary.Append(',');
                    summary.Append(((PortableRuntimeV2StockCombinedModelsFarFailureReason)reasonIndex).ToString())
                        .Append(':')
                        .Append(count.ToString(CultureInfo.InvariantCulture));
                    wroteReason = true;
                }
            }

            if (!wroteReason)
                summary.Append("none");
        }

        private static void AppendTierOwnerConfiguration(StringBuilder summary)
        {
            SettingsManager settings = DaggerfallUnity.HasInstance
                ? DaggerfallUnity.Settings
                : null;
            bool settingsAvailable = settings != null;
            bool profileActive = settingsAvailable && PortableRuntimeV2RK3326Profile.IsActive;
            bool configuredDistanceTiers = settingsAvailable && settings.RK3326ExteriorDistanceTiersEnabled;
            bool pcConfigurationGate = settingsAvailable &&
                PortableRuntimeV2UniversalRmbRuntimePackage.ShouldEnablePcRuntimeConfiguration(
                    Application.platform,
                    Application.isPlaying,
                    settings.UniversalRmbRuntimeEnabled,
                    settings.UniversalRmbApplyInEditor);
            bool distanceTierGate = profileActive && configuredDistanceTiers ||
                PortableRuntimeV2UniversalRmbRuntimePackage.IsPcRuntimeConfigurationActive;
            PortableRuntimeV2ScreenSpaceTierStatus managerStatus =
                PortableRuntimeV2RK3326Profile.ExteriorTierManagerStatusForDiagnostics;

            summary.AppendFormat(
                CultureInfo.InvariantCulture,
                " tier.config.platform={0} appPlaying={1} settings={2} rkProfileSetting={3} rkApplyInEditor={4} rkProfileActive={5} handheldProfileActive={6} farTierSetting={7} distanceTierGate={8} ownerActive={9} managerPresent={10} managerReady={11} manager.registered={12} manager.requested.NEAR={13} manager.requested.MID={14} manager.requested.FAR={15} manager.failedChanges={16} hybrid.enabledSetting={17} hybrid.applyInEditor={18} hybrid.androidPcOwnerGate={19} hybrid.runtimeOptIn={20} hybrid.pcConfigurationActive={21}",
                Application.platform,
                Application.isPlaying,
                settingsAvailable,
                settingsAvailable ? settings.RK3326ProfileEnabled.ToString() : "UNAVAILABLE",
                settingsAvailable ? settings.RK3326ApplyInEditor.ToString() : "UNAVAILABLE",
                profileActive,
                settingsAvailable && PortableRuntimeV2PortableHandheldProfile.IsActive,
                settingsAvailable ? configuredDistanceTiers.ToString() : "UNAVAILABLE",
                distanceTierGate,
                PortableRuntimeV2RK3326Profile.ExteriorTierOwnerActiveForDiagnostics,
                PortableRuntimeV2RK3326Profile.ExteriorTierManagerPresentForDiagnostics,
                PortableRuntimeV2RK3326Profile.ExteriorTierManagerReadyForDiagnostics,
                managerStatus.RegisteredTargetCount,
                managerStatus.NearTargetCount,
                managerStatus.MidTargetCount,
                managerStatus.FarTargetCount,
                managerStatus.FailedTierChanges,
                settingsAvailable ? settings.UniversalRmbRuntimeEnabled.ToString() : "UNAVAILABLE",
                settingsAvailable ? settings.UniversalRmbApplyInEditor.ToString() : "UNAVAILABLE",
                pcConfigurationGate,
                PortableRuntimeV2UniversalRmbRuntimePackage.RuntimeOptInEnabled,
                PortableRuntimeV2UniversalRmbRuntimePackage.IsPcRuntimeConfigurationActive);
        }

        private static void AppendTierRuntimeCounters(StringBuilder summary)
        {
            summary.AppendFormat(
                CultureInfo.InvariantCulture,
                " farProxy.lifetime.live={0} pending={1} genericBuildsSucceeded={2} genericBuildsFailed={3} genericBuildsDenied={4} offlineCatalog.fullSelections={5} offlineCatalog.partialSelections={6}",
                PortableRuntimeV2StockCombinedModelsTierTarget.LiveFarProxyCount,
                PortableRuntimeV2StockCombinedModelsTierTarget.PendingFarBuildCount,
                PortableRuntimeV2StockCombinedModelsTierTarget.SuccessfulFarProxyBuilds,
                PortableRuntimeV2StockCombinedModelsTierTarget.FailedFarProxyBuilds,
                PortableRuntimeV2StockCombinedModelsTierTarget.DeniedFarProxyBuilds,
                PortableRuntimeV2StockCombinedModelsTierTarget.SuccessfulOfflineFarLodSelections,
                PortableRuntimeV2StockCombinedModelsTierTarget.SuccessfulOfflineFarPartialLodSelections);
        }

        private static void CaptureLegacyCullerState(
            ref Census census,
            CulledGameObjectManager manager)
        {
            census.LegacyCullerPresentCount++;
            if (census.LegacyCullerPresentCount > 1)
                return;

            CulledGameObjectManager.DiagnosticSnapshot state = manager.GetDiagnosticSnapshot();
            census.LegacyManagerEnabled = state.ManagerEnabled;
            census.LegacySettingAvailable = state.SettingsAvailable;
            census.LegacyEnableObjectCulling = state.EnableObjectCulling;
            census.LegacyCullerLogicallyEnabled = state.LogicallyEnabled;
            census.LegacyPortableHandheldSuppression = state.PortableHandheldSuppressionActive;
            census.LegacyOwnedObjects = state.OwnedObjects;
            census.LegacyOwnedBillboards = state.OwnedBillboards;
            census.LegacyOwnedFoeSpawners = state.OwnedFoeSpawners;
            census.LegacyOwnedEnemies = state.OwnedEnemies;
            census.LegacyOwnedDungeonBlocks = state.OwnedDungeonBlocks;
            census.LegacyOwnedActionDoors = state.OwnedActionDoors;
            census.LegacyOwnedStaticNPCs = state.OwnedStaticNPCs;
            census.LegacyOwnedLoot = state.OwnedLoot;
            census.LegacyOwnedUnknown = state.OwnedUnknown;
        }

        private static void CaptureLegacySettingsState(ref Census census)
        {
            census.LegacyPortableHandheldSuppression =
                PortableRuntimeV2PortableHandheldProfile.IsActive;
            if (DaggerfallUnity.HasInstance && DaggerfallUnity.Settings != null)
            {
                census.LegacySettingAvailable = true;
                census.LegacyEnableObjectCulling = DaggerfallUnity.Settings.EnableObjectCulling;
            }
        }

        private static void ScanLoadedScenes(
            Camera camera,
            bool hasFrustum,
            int cameraMask,
            ref Census census)
        {
            int sceneCount = SceneManager.sceneCount;
            if (sceneCount > MaximumLoadedScenes)
                census.Truncated = true;
            int scenesToInspect = Mathf.Min(sceneCount, MaximumLoadedScenes);
            for (int sceneIndex = 0; sceneIndex < scenesToInspect; sceneIndex++)
            {
                Scene scene = SceneManager.GetSceneAt(sceneIndex);
                if (!scene.IsValid() || !scene.isLoaded)
                    continue;

                if (scene.rootCount > MaximumVisitedGameObjects)
                {
                    census.Truncated = true;
                    continue;
                }

                rootScratch.Clear();
                scene.GetRootGameObjects(rootScratch);
                for (int rootIndex = rootScratch.Count - 1; rootIndex >= 0; rootIndex--)
                    Push(rootScratch[rootIndex] != null
                        ? rootScratch[rootIndex].transform
                        : null, ref census);

                while (traversalCount > 0 &&
                    census.VisitedGameObjects < MaximumVisitedGameObjects)
                {
                    Transform current = traversalStack[--traversalCount];
                    traversalStack[traversalCount] = null;
                    if (current == null || !current.gameObject.activeInHierarchy)
                        continue;

                    census.VisitedGameObjects++;
                    InspectGameObject(
                        current.gameObject,
                        camera,
                        hasFrustum,
                        cameraMask,
                        ref census);

                    for (int childIndex = current.childCount - 1; childIndex >= 0; childIndex--)
                        Push(current.GetChild(childIndex), ref census);
                }

                if (traversalCount > 0)
                {
                    census.Truncated = true;
                    ClearTraversalStack();
                }
            }
        }

        private static void InspectGameObject(
            GameObject gameObject,
            Camera camera,
            bool hasFrustum,
            int cameraMask,
            ref Census census)
        {
            string objectName = gameObject.name;
            bool isCombinedModels = string.Equals(
                objectName, CombinedModelsName, System.StringComparison.Ordinal);
            bool isFarProxy = string.Equals(
                objectName, FarProxyName, System.StringComparison.Ordinal);

            MeshRenderer meshRenderer = gameObject.GetComponent<MeshRenderer>();
            SkinnedMeshRenderer skinnedRenderer = gameObject.GetComponent<SkinnedMeshRenderer>();
            DaggerfallBillboardBatch natureBatch =
                gameObject.GetComponent<DaggerfallBillboardBatch>();
            DaggerfallBillboard flatBillboard =
                gameObject.GetComponent<DaggerfallBillboard>();
            Terrain terrain = gameObject.GetComponent<Terrain>();
            CulledGameObjectManager legacyCuller =
                gameObject.GetComponent<CulledGameObjectManager>();
            PortableRuntimeV2StockCombinedModelsTierTarget tierTarget =
                gameObject.GetComponent<PortableRuntimeV2StockCombinedModelsTierTarget>();

            if (legacyCuller != null)
                CaptureLegacyCullerState(ref census, legacyCuller);

            bool meshCandidate = IsRendererFrustumCandidate(
                meshRenderer, camera, hasFrustum, cameraMask, ref census);
            if (meshRenderer != null && meshRenderer.enabled)
            {
                census.MeshRenderersEnabled++;
                if (meshRenderer.forceRenderingOff)
                    census.MeshRendererForceOff++;
                if (meshCandidate)
                    census.MeshRendererFrustumCandidates++;

                if (!isCombinedModels && !isFarProxy && natureBatch == null)
                {
                    census.OtherMeshRenderers++;
                    if (meshCandidate)
                        census.OtherMeshFrustumCandidates++;
                }
            }

            if (isCombinedModels)
                InspectCombinedModels(
                    gameObject,
                    meshRenderer,
                    tierTarget,
                    camera,
                    hasFrustum,
                    cameraMask,
                    ref census);

            if (skinnedRenderer != null && skinnedRenderer.enabled)
            {
                census.SkinnedRenderersEnabled++;
                if (IsRendererFrustumCandidate(
                        skinnedRenderer, camera, hasFrustum, cameraMask, ref census))
                    census.SkinnedFrustumCandidates++;
            }

            if (flatBillboard != null && flatBillboard.isActiveAndEnabled)
            {
                census.FlatBillboards++;
                if (IsRendererFrustumCandidate(
                        meshRenderer, camera, hasFrustum, cameraMask, ref census))
                    census.FlatBillboardCandidates++;
            }

            if (natureBatch != null && natureBatch.isActiveAndEnabled)
            {
                census.NatureBatches++;
                bool natureBatchCandidate = IsRendererFrustumCandidate(
                    meshRenderer, camera, hasFrustum, cameraMask, ref census);
                if (natureBatchCandidate)
                    census.NatureBatchCandidates++;

                if (gameObject.GetComponentInParent<DaggerfallTerrain>() != null)
                {
                    census.TerrainNatureBatches++;
                    if (natureBatchCandidate)
                        census.TerrainNatureBatchCandidates++;
                }
                else if (gameObject.GetComponentInParent<DaggerfallLocation>() != null)
                {
                    census.LocationNatureBatches++;
                    if (natureBatchCandidate)
                        census.LocationNatureBatchCandidates++;
                }
                else
                {
                    census.UnclassifiedNatureBatches++;
                    if (natureBatchCandidate)
                        census.UnclassifiedNatureBatchCandidates++;
                }
            }

            if (terrain != null && terrain.isActiveAndEnabled)
            {
                census.TerrainTiles++;
                if (IsTerrainFrustumCandidate(
                        terrain, camera, hasFrustum, cameraMask, ref census))
                    census.TerrainTileCandidates++;
            }
        }

        private static void InspectCombinedModels(
            GameObject gameObject,
            MeshRenderer stockRenderer,
            PortableRuntimeV2StockCombinedModelsTierTarget tierTarget,
            Camera camera,
            bool hasFrustum,
            int cameraMask,
            ref Census census)
        {
            census.CombinedModels++;
            if (stockRenderer != null && stockRenderer.enabled)
                census.StockRenderersEnabled++;

            bool sourceRendererActive = stockRenderer != null && stockRenderer.enabled &&
                stockRenderer.gameObject.activeInHierarchy && !stockRenderer.forceRenderingOff;
            PortableRuntimeV2CombinedModelsAtlasTarget atlasTarget =
                gameObject.GetComponent<PortableRuntimeV2CombinedModelsAtlasTarget>();
            bool arrayPresentationActive = atlasTarget != null &&
                atlasTarget.IsAtlasPresentationActive;
            if (sourceRendererActive)
            {
                if (arrayPresentationActive)
                    census.ActiveArraySourceRenderers++;
                else
                    census.ActiveStockSourceRenderers++;
            }

            PortableRuntimeV2UniversalRmbRuntimeTarget hybridTarget =
                gameObject.GetComponent<PortableRuntimeV2UniversalRmbRuntimeTarget>();
            if (hybridTarget != null)
            {
                census.HybridTargets++;
                if (hybridTarget.IsHybridActive)
                    census.ActiveHybridTargets++;
            }

            if (tierTarget == null)
            {
                census.CombinedModelsWithoutTierTarget++;
                AppendTierTargetDiagnosticRow(
                    gameObject,
                    stockRenderer,
                    null,
                    null,
                    PortableRuntimeV2ScreenSpaceTier.Near,
                    false,
                    false,
                    GetSourceSubmeshCount(gameObject, null),
                    ref census);
                bool unsupportedCandidate = IsRendererFrustumCandidate(
                    stockRenderer, camera, hasFrustum, cameraMask, ref census);
                if (unsupportedCandidate)
                {
                    census.UnsupportedCombinedModelsFrustumCandidates++;
                    census.CombinedModelsFrustumCandidates++;
                    MeshFilter filter = gameObject.GetComponent<MeshFilter>();
                    if (filter != null && filter.sharedMesh != null)
                        census.CandidateSourceSubmeshSlots += filter.sharedMesh.subMeshCount;
                }
                return;
            }

            census.TierComponents++;
            MeshRenderer targetStockRenderer;
            MeshRenderer proxyRenderer;
            PortableRuntimeV2ScreenSpaceTier requestedTier;
            bool ownsPresentation;
            bool pendingFarBuild;
            PortableRuntimeV2StockCombinedModelsFarFailureReason farFailure;
            int sourceSubmeshCount;
            tierTarget.GetVisibilityDiagnosticState(
                out targetStockRenderer,
                out proxyRenderer,
                out requestedTier,
                out ownsPresentation,
                out pendingFarBuild,
                out farFailure,
                out sourceSubmeshCount);

            AppendTierTargetDiagnosticRow(
                gameObject,
                targetStockRenderer,
                proxyRenderer,
                tierTarget,
                requestedTier,
                ownsPresentation,
                pendingFarBuild,
                sourceSubmeshCount,
                ref census);

            int trackedIndex;
            bool profileTracked;
            bool managerRegistered;
            bool queued;
            PortableRuntimeV2RK3326Profile.GetExteriorTierRegistrationDiagnosticState(
                tierTarget,
                out trackedIndex,
                out profileTracked,
                out managerRegistered,
                out queued);
            if (profileTracked)
                census.ProfileTrackedTierTargets++;
            if (managerRegistered)
                census.ManagerRegisteredTierTargets++;
            if (queued)
                census.QueuedTierTargets++;
            if (tierTarget.TierManagerRegistrationAttemptCountForDiagnostics == 0)
                census.UnattemptedTierTargets++;
            if (tierTarget.TierRegistrationStateForDiagnostics ==
                PortableRuntimeV2ExteriorTierRegistrationDiagnosticState.ManagerRejected)
                census.RejectedTierRegistrations++;
            census.TierRegistrationRequests += tierTarget.TierRegistrationRequestCountForDiagnostics;
            census.TierManagerRegistrationAttempts +=
                tierTarget.TierManagerRegistrationAttemptCountForDiagnostics;

            switch (requestedTier)
            {
                case PortableRuntimeV2ScreenSpaceTier.Near:
                    census.RequestedNearTargets++;
                    break;
                case PortableRuntimeV2ScreenSpaceTier.Mid:
                    census.RequestedMidTargets++;
                    break;
                case PortableRuntimeV2ScreenSpaceTier.Far:
                    census.RequestedFarTargets++;
                    break;
            }

            if (ownsPresentation)
                census.RegisteredTierTargets++;
            if (pendingFarBuild)
                census.PendingFarBuilds++;

            bool proxyEnabled = proxyRenderer != null && proxyRenderer.enabled &&
                proxyRenderer.gameObject.activeInHierarchy;
            if (proxyEnabled)
            {
                census.FarProxyRenderersEnabled++;
                if (tierTarget.UsesOfflineFarLod)
                    census.ActiveOfflineFarCatalogProxies++;
                else
                    census.ActiveGenericFarRuntimeProxies++;
            }

            bool originalRendererSuppressed = ownsPresentation && targetStockRenderer != null &&
                (!targetStockRenderer.enabled || targetStockRenderer.forceRenderingOff);
            if (originalRendererSuppressed)
            {
                census.SuppressedOriginalRenderers++;
                if (requestedTier == PortableRuntimeV2ScreenSpaceTier.Far)
                    census.FarSuppressedOriginalRenderers++;
            }

            if (requestedTier == PortableRuntimeV2ScreenSpaceTier.Far && !proxyEnabled &&
                sourceRendererActive)
                census.FarActiveStockFallbackRenderers++;

            if (requestedTier == PortableRuntimeV2ScreenSpaceTier.Far && !proxyEnabled)
            {
                census.FarFallbackTargets++;
                if (farFailure != PortableRuntimeV2StockCombinedModelsFarFailureReason.None)
                {
                    census.FarFailureTargets++;
                    int reasonIndex = (int)farFailure;
                    if (census.FarFallbackPrimaryReasonCounts != null &&
                        reasonIndex > 0 && reasonIndex < census.FarFallbackPrimaryReasonCounts.Length)
                        census.FarFallbackPrimaryReasonCounts[reasonIndex]++;
                }
                else
                {
                    census.FarFallbackWithoutPrimaryReason++;
                }
            }

            bool stockCandidate = IsRendererFrustumCandidate(
                targetStockRenderer, camera, hasFrustum, cameraMask, ref census);
            bool proxyCandidate = IsRendererFrustumCandidate(
                proxyRenderer, camera, hasFrustum, cameraMask, ref census);
            if (proxyCandidate)
                census.CameraFrustumFarProxies++;
            bool combinedCandidate = stockCandidate || proxyCandidate;
            if (!combinedCandidate)
                return;

            census.CombinedModelsFrustumCandidates++;
            census.CandidateSourceSubmeshSlots += sourceSubmeshCount;
            switch (requestedTier)
            {
                case PortableRuntimeV2ScreenSpaceTier.Near:
                    census.NearFrustumCandidates++;
                    break;
                case PortableRuntimeV2ScreenSpaceTier.Mid:
                    census.MidFrustumCandidates++;
                    break;
                case PortableRuntimeV2ScreenSpaceTier.Far:
                    census.FarFrustumCandidates++;
                    break;
            }
        }

        private static void AppendTierTargetDiagnosticRow(
            GameObject gameObject,
            MeshRenderer stockRenderer,
            MeshRenderer farProxyRenderer,
            PortableRuntimeV2StockCombinedModelsTierTarget tierTarget,
            PortableRuntimeV2ScreenSpaceTier requestedTier,
            bool ownsPresentation,
            bool pendingFarBuild,
            int sourceSubmeshCount,
            ref Census census)
        {
            if (census.TierTargetDiagnosticRows == null)
                census.TierTargetDiagnosticRows = new List<string>(32);
            if (census.TierTargetDiagnosticRows.Count >= MaximumTierTargetDiagnosticRows)
            {
                census.TierTargetRowsOmitted++;
                return;
            }

            StringBuilder row = new StringBuilder(768);
            row.Append("visibility.snapshot.target id=")
                .Append(gameObject.GetInstanceID())
                .Append(" rmb=\"")
                .Append(EscapeLogValue(GetRmbIdentity(gameObject.transform)))
                .Append("\" position=")
                .Append(FormatVector(gameObject.transform.position));

            MeshFilter sourceFilter = gameObject.GetComponent<MeshFilter>();
            Mesh currentMesh = sourceFilter != null ? sourceFilter.sharedMesh : null;
            PortableRuntimeV2CombinedModelsAtlasTarget atlasTarget =
                gameObject.GetComponent<PortableRuntimeV2CombinedModelsAtlasTarget>();
            Mesh stockMesh = atlasTarget != null && atlasTarget.IsExteriorSource
                ? atlasTarget.StockMesh
                : currentMesh;
            row.Append(" sourceRenderer=")
                .Append(stockRenderer == null ? "missing" : stockRenderer.enabled ? "enabled" : "disabled")
                .Append(" sourceForceOff=")
                .Append(stockRenderer != null && stockRenderer.forceRenderingOff)
                .Append(" sourceActive=")
                .Append(stockRenderer != null && stockRenderer.gameObject.activeInHierarchy)
                .Append(" currentMeshId=")
                .Append(currentMesh != null ? currentMesh.GetInstanceID().ToString(CultureInfo.InvariantCulture) : "UNAVAILABLE")
                .Append(" stockMeshId=")
                .Append(stockMesh != null ? stockMesh.GetInstanceID().ToString(CultureInfo.InvariantCulture) : "UNAVAILABLE")
                .Append(" stockSubmeshes=")
                .Append(stockMesh != null ? stockMesh.subMeshCount.ToString(CultureInfo.InvariantCulture) : "UNAVAILABLE")
                .Append(" sourceSubmeshes=")
                .Append(sourceSubmeshCount.ToString(CultureInfo.InvariantCulture));

            DaggerfallLocation location = gameObject.GetComponentInParent<DaggerfallLocation>();
            if (location != null)
            {
                DaggerfallLocation.LocationSummary locationSummary = location.Summary;
                row.Append(" region=\"")
                    .Append(EscapeLogValue(locationSummary.RegionName))
                    .Append("\" location=\"")
                    .Append(EscapeLogValue(locationSummary.LocationName))
                    .Append("\" mapId=")
                    .Append(locationSummary.MapID)
                    .Append(" worldCoord=(")
                    .Append(locationSummary.WorldCoordX)
                    .Append(',')
                    .Append(locationSummary.WorldCoordZ)
                    .Append(") climate=")
                    .Append(locationSummary.WorldClimate);
            }
            else
                row.Append(" region=UNAVAILABLE location=UNAVAILABLE mapId=UNAVAILABLE climate=UNAVAILABLE");

            if (tierTarget == null)
            {
                row.Append(" tierComponent=missing preOwnerDecision=target-not-provisioned");
                census.TierTargetDiagnosticRows.Add(row.ToString());
                return;
            }

            int trackedIndex;
            bool profileTracked;
            bool managerRegistered;
            bool queued;
            PortableRuntimeV2RK3326Profile.GetExteriorTierRegistrationDiagnosticState(
                tierTarget,
                out trackedIndex,
                out profileTracked,
                out managerRegistered,
                out queued);

            row.Append(" tierComponent=present tierComponentId=")
                .Append(tierTarget.GetInstanceID())
                .Append(" enabled=")
                .Append(tierTarget.enabled)
                .Append(" active=")
                .Append(tierTarget.gameObject.activeInHierarchy)
                .Append(" registrationState=")
                .Append(tierTarget.TierRegistrationStateForDiagnostics)
                .Append(" requests=")
                .Append(tierTarget.TierRegistrationRequestCountForDiagnostics)
                .Append(" managerAttempts=")
                .Append(tierTarget.TierManagerRegistrationAttemptCountForDiagnostics)
                .Append(" profileTracked=")
                .Append(profileTracked)
                .Append(" trackedIndex=")
                .Append(trackedIndex)
                .Append(" managerRegistered=")
                .Append(managerRegistered)
                .Append(" queued=")
                .Append(queued)
                .Append(" presentationOwned=")
                .Append(ownsPresentation)
                .Append(" requestedTier=")
                .Append(requestedTier)
                .Append(" requestedTierSource=")
                .Append(managerRegistered ? "manager" : "unregistered-default")
                .Append(" farBuildPending=")
                .Append(pendingFarBuild);

#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_VISIBILITY_SNAPSHOT_ONLY_DIAGNOSTICS
            row.Append(" registrationCoroutinePending=")
                .Append(tierTarget.HasPendingTierRegistrationCoroutineForDiagnostics);
#endif

            string managerError = tierTarget.TierManagerRegistrationErrorForDiagnostics;
            row.Append(" managerError=\"")
                .Append(EscapeLogValue(managerError))
                .Append("\"");

            PortableRuntimeV2StockCombinedModelsFarFailureReport failure = tierTarget.LastFarFailure;
            row.AppendFormat(
                CultureInfo.InvariantCulture,
                " farFailure.primary={0} reasonMask=0x{1:X16} slotMask=0x{2:X16} slot={3} meshFailure={4}",
                failure.Primary,
                failure.ReasonMask,
                failure.FailureSlotMask,
                failure.SlotIndex,
                failure.MeshFailure);

            PortableRuntimeV2UniversalRmbRuntimeTarget hybridTarget =
                gameObject.GetComponent<PortableRuntimeV2UniversalRmbRuntimeTarget>();
            row.Append(" arrayTarget=")
                .Append(atlasTarget != null)
                .Append(" arrayApplied=")
                .Append(atlasTarget != null && atlasTarget.IsAtlasPresentationActive)
                .Append(" farProxyRenderer=")
                .Append(farProxyRenderer != null && farProxyRenderer.enabled &&
                    farProxyRenderer.gameObject.activeInHierarchy)
                .Append(" hybridTarget=")
                .Append(hybridTarget != null)
                .Append(" hybridActive=")
                .Append(hybridTarget != null && hybridTarget.IsHybridActive);

            AppendFailureMaterialDetails(row, stockRenderer, atlasTarget, failure);
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_VISIBILITY_SNAPSHOT_ONLY_DIAGNOSTICS
            PortableRuntimeV2ExteriorTierRegistrationTrace.AppendTargetHistory(
                row, tierTarget.GetInstanceID());
            string partialCatalogProbe = tierTarget.FarPartialCatalogProbeForDiagnostics;
            if (!string.IsNullOrEmpty(partialCatalogProbe))
            {
                row.Append(" farPartialCatalogProbe=\"")
                    .Append(EscapeLogValue(partialCatalogProbe))
                    .Append('"');
            }
#endif
            census.TierTargetDiagnosticRows.Add(row.ToString());
        }

        private static int GetSourceSubmeshCount(
            GameObject gameObject,
            PortableRuntimeV2StockCombinedModelsTierTarget tierTarget)
        {
            if (tierTarget != null)
            {
                MeshRenderer renderer;
                MeshRenderer proxy;
                PortableRuntimeV2ScreenSpaceTier tier;
                bool owns;
                bool pending;
                PortableRuntimeV2StockCombinedModelsFarFailureReason reason;
                int submeshCount;
                tierTarget.GetVisibilityDiagnosticState(
                    out renderer,
                    out proxy,
                    out tier,
                    out owns,
                    out pending,
                    out reason,
                    out submeshCount);
                return submeshCount;
            }

            MeshFilter filter = gameObject.GetComponent<MeshFilter>();
            return filter != null && filter.sharedMesh != null
                ? filter.sharedMesh.subMeshCount
                : 0;
        }

        private static string GetRmbIdentity(Transform current)
        {
            const string prefix = "DaggerfallBlock [";
            while (current != null)
            {
                string objectName = current.name;
                if (objectName.StartsWith(prefix, StringComparison.Ordinal) &&
                    objectName.EndsWith("]", StringComparison.Ordinal) &&
                    objectName.Length > prefix.Length + 1)
                    return objectName.Substring(prefix.Length, objectName.Length - prefix.Length - 1);
                current = current.parent;
            }
            return "UNAVAILABLE";
        }

        private static string FormatVector(Vector3 value)
        {
            return string.Format(
                CultureInfo.InvariantCulture,
                "({0:0.00},{1:0.00},{2:0.00})",
                value.x,
                value.y,
                value.z);
        }

        private static void AppendFailureMaterialDetails(
            StringBuilder row,
            MeshRenderer renderer,
            PortableRuntimeV2CombinedModelsAtlasTarget atlasTarget,
            PortableRuntimeV2StockCombinedModelsFarFailureReport failure)
        {
            ulong materialSlots = failure.FailureSlotMask & ~(1UL << 63);
            if (materialSlots == 0)
            {
                row.Append(" failingMaterials=none");
                return;
            }

            Material[] materials = null;
            string materialSource = "unavailable";
            if (atlasTarget != null && atlasTarget.IsExteriorSource)
            {
                Mesh ignoredStockMesh;
                if (atlasTarget.TryGetStockPresentation(out ignoredStockMesh, out materials))
                    materialSource = "validated-stock-presentation";
                else
                    materialSource = "stock-presentation-identity-mismatch";
            }
            else if (renderer != null)
            {
                materials = renderer.sharedMaterials;
                materialSource = "current-renderer";
            }

            row.Append(" failingMaterials=[");
            row.Append("source=").Append(materialSource).Append(';');
            bool wroteSlot = false;
            int emitted = 0;
            for (int slot = 0; slot < 63; slot++)
            {
                if ((materialSlots & (1UL << slot)) == 0)
                    continue;
                if (emitted >= MaximumFailureMaterialSlotsPerTarget)
                {
                    row.Append(";+more");
                    break;
                }

                if (wroteSlot)
                    row.Append(';');
                wroteSlot = true;
                emitted++;
                row.Append("slot=").Append(slot).Append(':');
                Material material = materials != null && slot < materials.Length ? materials[slot] : null;
                if (material == null)
                {
                    row.Append("material=UNAVAILABLE");
                    continue;
                }

                row.Append("id=").Append(material.GetInstanceID())
                    .Append(" name=\"").Append(EscapeLogValue(material.name)).Append('"')
                    .Append(" shader=\"")
                    .Append(EscapeLogValue(material.shader != null ? material.shader.name : null))
                    .Append("\" keywords=[");
                string[] keywords = material.shaderKeywords;
                int keywordLimit = keywords == null
                    ? 0
                    : Math.Min(keywords.Length, MaximumKeywordsPerFailureSlot);
                for (int keywordIndex = 0; keywordIndex < keywordLimit; keywordIndex++)
                {
                    if (keywordIndex > 0)
                        row.Append(',');
                    row.Append(EscapeLogValue(keywords[keywordIndex]));
                }
                if (keywords != null && keywords.Length > keywordLimit)
                    row.Append(",+more");
                row.Append(']');
            }

            if ((failure.FailureSlotMask & (1UL << 63)) != 0)
            {
                if (wroteSlot)
                    row.Append(';');
                row.Append("source-level");
            }
            row.Append(']');
        }

        private static bool IsRendererFrustumCandidate(
            Renderer renderer,
            Camera camera,
            bool hasFrustum,
            int cameraMask,
            ref Census census)
        {
            if (renderer == null || !renderer.gameObject.activeInHierarchy || !renderer.enabled ||
                renderer.forceRenderingOff || !hasFrustum ||
                (cameraMask & (1 << renderer.gameObject.layer)) == 0)
                return false;

            Bounds bounds = renderer.bounds;
            if (!IsFinite(bounds))
            {
                census.InvalidBounds++;
                return false;
            }

            return GeometryUtility.TestPlanesAABB(frustumPlanes, bounds);
        }

        private static bool IsTerrainFrustumCandidate(
            Terrain terrain,
            Camera camera,
            bool hasFrustum,
            int cameraMask,
            ref Census census)
        {
            if (terrain == null || !terrain.isActiveAndEnabled || !hasFrustum ||
                (cameraMask & (1 << terrain.gameObject.layer)) == 0 ||
                terrain.terrainData == null)
                return false;

            Bounds localBounds = terrain.terrainData.bounds;
            Vector3 localMin = localBounds.min;
            Vector3 localMax = localBounds.max;
            Vector3 worldMin = new Vector3(
                float.PositiveInfinity, float.PositiveInfinity, float.PositiveInfinity);
            Vector3 worldMax = new Vector3(
                float.NegativeInfinity, float.NegativeInfinity, float.NegativeInfinity);
            for (int x = 0; x < 2; x++)
            {
                for (int y = 0; y < 2; y++)
                {
                    for (int z = 0; z < 2; z++)
                    {
                        Vector3 localCorner = new Vector3(
                            x == 0 ? localMin.x : localMax.x,
                            y == 0 ? localMin.y : localMax.y,
                            z == 0 ? localMin.z : localMax.z);
                        Vector3 worldCorner = terrain.transform.TransformPoint(localCorner);
                        worldMin = Vector3.Min(worldMin, worldCorner);
                        worldMax = Vector3.Max(worldMax, worldCorner);
                    }
                }
            }

            Bounds worldBounds = new Bounds((worldMin + worldMax) * 0.5f, worldMax - worldMin);
            if (!IsFinite(worldBounds))
            {
                census.InvalidBounds++;
                return false;
            }

            return GeometryUtility.TestPlanesAABB(frustumPlanes, worldBounds);
        }

        private static bool IsFinite(Bounds bounds)
        {
            return IsFinite(bounds.center) && IsFinite(bounds.extents);
        }

        private static string EscapeLogValue(string value)
        {
            return string.IsNullOrEmpty(value)
                ? "UNAVAILABLE"
                : value.Replace("\\", "\\\\").Replace("\"", "\\\"");
        }

        private static bool IsFinite(Vector3 value)
        {
            return IsFinite(value.x) && IsFinite(value.y) && IsFinite(value.z);
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }

        private static void Push(Transform transform, ref Census census)
        {
            if (transform == null)
                return;
            if (traversalCount >= traversalStack.Length)
            {
                census.Truncated = true;
                return;
            }

            traversalStack[traversalCount++] = transform;
        }

        private static void ClearTraversalScratch()
        {
            ClearTraversalStack();
            rootScratch.Clear();
        }

        private static void ClearTraversalStack()
        {
            while (traversalCount > 0)
                traversalStack[--traversalCount] = null;
        }
    }
}
#endif
