using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using DaggerfallConnect;
using DaggerfallConnect.Utility;
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    /// <summary>
    /// Identity and current climate supplied by the normal RMB streamer at its
    /// existing block-construction boundary. DaggerfallRMBBlock itself does
    /// not retain its DFBlock record or layout coordinates.
    /// </summary>
    public struct ARMRAL00RuntimeSourceContext
    {
        public string SourceArchive;
        public DFBlock SourceBlock;
        public int MapId;
        public int GridX;
        public int GridZ;
        public ClimateBases Climate;
        public ClimateSeason Season;
        public WindowStyle WindowStyle;
        public int BlockGeneration;
        public GameObject BlockRoot;
        public Transform CombinedModels;
    }

    [Serializable]
    internal sealed class ARMRAL00RuntimeManifest
    {
        public int schemaVersion;
        public string generator;
        public string qualification;
        public string sourceArchive;
        public string sourceBlock;
        public int sourceBsaRecordIndex;
        public long sourceBsaPosition;
        public int mapId;
        public int layoutX;
        public int layoutZ;
        public string sourceClimate;
        public string bakedSeason;
        public string bakedWindowStyle;
        public Vector3 sourceBoundsCenter;
        public Vector3 sourceBoundsExtents;
        public string sourceMeshSha256;
        public string sourceMeshIndexSha256;
        public int sourceVertices;
        public int sourceTriangles;
        public int sourceSubmeshes;
        public int activeStockPresentationSlots;
        public int hybridStaticSubmeshes;
        public int hybridWindowSubmeshes;
        public int hybridTotalSlots;
        public int sourceIndexCoverageCount;
        public string hybridStaticMeshSha256;
        public string hybridWindowMeshSha256;
        public string[] dynamicWindowSourceSlots;
        public string[] windowTextureAssetPaths;
        public string[] windowMaterialAssetPaths;
        public string farMaterialAssetPath;
        public string staticMeshAssetPath;
        public string windowMeshAssetPath;
        public string prefabAssetPath;
        public string manifestAssetPath;
        public string[] requiredDependencyPaths;
        public string[] assetIdentityPaths;
        public string[] assetGuids;
        public long totalPersistentAssetBytes;
        public ARMRAL00RuntimeSlotRecord[] sourceSlotCoverage;
        public ARMRAL00RuntimeDependencyRecord[] dependencies;
    }

    [Serializable]
    internal sealed class ARMRAL00RuntimeSlotRecord
    {
        public int sourceSlot;
        public string materialIdentity;
        public string textureKey;
        public int triangleCount;
        public bool hasEmissionColor;
        public Color materialEmissionColor;
        public string cookedTextureAssetPath;
        public string cookedMaterialAssetPath;
    }

    [Serializable]
    internal sealed class ARMRAL00RuntimeDependencyRecord
    {
        public string path;
        public string guid;
        public long bytes;
        public bool requiredForHybrid;
    }

    /// <summary>
    /// Small transaction interface so the owner state machine can be tested
    /// without a live city or production renderer hook.
    /// </summary>
    public interface IARMRAL00RuntimeOwnerBackend
    {
        bool Prepare(out string error);
        bool TryAcquireAuthority(out string error);
        bool Commit(out string error);
        bool RollbackOrRelease(string reason, out string error);
    }

    /// <summary>
    /// Owner-scoped PartialV2 claim for exactly one renderer. Existing
    /// DistanceCulling, FullV2, PartialV2, and stock tier claims are rejected
    /// before the registry's distance-culler takeover behavior can run.
    /// </summary>
    public sealed class ARMRAL00RuntimePartialV2Lease
    {
        private MeshRenderer renderer;
        private int rendererInstanceId;
        private int ownerId;

        public bool IsHeld
        {
            get
            {
                return renderer != null && ownerId > 0 &&
                    PortableRuntimeV2ExteriorRendererAuthorityRegistry.IsOwner(
                        renderer,
                        ownerId,
                        PortableRuntimeV2ExteriorRendererAuthorityKind.PartialV2);
            }
        }

        public int OwnerId { get { return ownerId; } }

        public bool TryAcquire(MeshRenderer target, out string error)
        {
            error = null;
            if (target == null)
            {
                error = "PartialV2 lease requires a live source renderer.";
                return false;
            }
            if (ownerId != 0)
            {
                error = "PartialV2 lease object already holds or attempted a claim.";
                return false;
            }
            PortableRuntimeV2ExteriorRendererAuthorityKind currentKind =
                PortableRuntimeV2ExteriorRendererAuthorityRegistry.GetAuthorityKind(target);
            if (currentKind != PortableRuntimeV2ExteriorRendererAuthorityKind.None)
            {
                error = "Source renderer already belongs to " + currentKind + ".";
                return false;
            }

            int candidateOwnerId = PortableRuntimeV2ExteriorRendererAuthorityRegistry.CreateOwnerId();
            if (!PortableRuntimeV2ExteriorRendererAuthorityRegistry.TryClaimVisualAuthority(
                    target,
                    candidateOwnerId,
                    PortableRuntimeV2ExteriorRendererAuthorityKind.PartialV2))
            {
                error = "PartialV2 renderer authority claim was refused.";
                return false;
            }

            renderer = target;
            rendererInstanceId = target.GetInstanceID();
            ownerId = candidateOwnerId;
            if (IsHeld)
                return true;

            Release();
            error = "PartialV2 renderer authority claim did not verify.";
            return false;
        }

        public bool Release()
        {
            if (ownerId <= 0)
                return true;

            PortableRuntimeV2ExteriorRendererAuthorityRegistry.ReleaseVisualAuthority(
                rendererInstanceId,
                ownerId,
                PortableRuntimeV2ExteriorRendererAuthorityKind.PartialV2);
            bool released = renderer == null || !PortableRuntimeV2ExteriorRendererAuthorityRegistry.IsOwner(
                renderer,
                ownerId,
                PortableRuntimeV2ExteriorRendererAuthorityKind.PartialV2);
            if (released)
            {
                renderer = null;
                rendererInstanceId = 0;
                ownerId = 0;
            }
            return released;
        }
    }

    /// <summary>
    /// Explicitly invoked, opt-in owner session for ARMRAL00. It has no
    /// Update/polling path and performs no work until both enabled by its
    /// caller and asked to acquire a validated source.
    /// </summary>
    public sealed class ARMRAL00RuntimeOwnerAdapter : IDisposable
    {
        private IARMRAL00RuntimeOwnerBackend backend;
        private bool optInEnabled;
        private bool active;
        private bool prepared;
        private bool cleanupPending;
        private bool disposed;

        public bool IsOptInEnabled { get { return optInEnabled; } }
        public bool IsActive { get { return active; } }
        public bool HasPendingCleanup { get { return cleanupPending; } }

        public static ARMRAL00RuntimeOwnerAdapter CreateForSource(
            ARMRAL00RuntimeSourceContext source)
        {
            return new ARMRAL00RuntimeOwnerAdapter(new UnityBackend(source));
        }

        // Public for deterministic isolated tests and future owner injection.
        public ARMRAL00RuntimeOwnerAdapter(IARMRAL00RuntimeOwnerBackend backend)
        {
            this.backend = backend;
        }

        /// <summary>
        /// Performs the non-mutating live-source checks needed before a
        /// lifecycle binding is retained. It does not load the catalog or
        /// prepare/activate a hybrid; TryAcquire repeats these checks before
        /// the explicit Editor-test transaction.
        /// </summary>
        public bool ValidateForLifecycleBinding(out string error)
        {
            error = null;
            if (disposed || active || prepared || cleanupPending)
            {
                error = "ARMRAL00 lifecycle validation requires a fresh, idle adapter.";
                return false;
            }

            UnityBackend unityBackend = backend as UnityBackend;
            if (unityBackend == null)
            {
                error = "ARMRAL00 lifecycle validation requires a source-backed adapter.";
                return false;
            }

            return unityBackend.ValidateSourceForLifecycleBinding(out error);
        }

        public void SetOptInEnabled(bool value)
        {
            if (disposed)
            {
                optInEnabled = false;
                return;
            }
            optInEnabled = value;
            if (!value)
                Release("opt-out", out _);
        }

        public bool TryAcquire(out string error)
        {
            error = null;
            if (!optInEnabled)
            {
                error = "ARMRAL00 runtime adapter is disabled by default; explicit opt-in is required.";
                return false;
            }
            if (disposed)
            {
                error = "ARMRAL00 runtime owner adapter has been disposed.";
                return false;
            }
            if (active || prepared || cleanupPending)
            {
                error = cleanupPending
                    ? "ARMRAL00 adapter has pending cleanup from an earlier failed rollback."
                    : "ARMRAL00 adapter already has a prepared or active transaction.";
                return false;
            }
            if (backend == null)
            {
                error = "ARMRAL00 runtime owner backend is missing.";
                return false;
            }

            try
            {
                if (!backend.Prepare(out error))
                {
                    RollbackAfterFailure("prepare-rejected", ref error);
                    return false;
                }
                prepared = true;

                if (!backend.TryAcquireAuthority(out error))
                {
                    RollbackAfterFailure("authority-rejected", ref error);
                    return false;
                }

                if (!backend.Commit(out error))
                {
                    RollbackAfterFailure("commit-rejected", ref error);
                    return false;
                }

                active = true;
                prepared = false;
                cleanupPending = false;
                return true;
            }
            catch (Exception exception)
            {
                error = "ARMRAL00 owner transaction threw " + exception.GetType().Name + ": " + exception.Message;
                RollbackAfterFailure("transaction-exception", ref error);
                return false;
            }
        }

        /// <summary>Must be called before DaggerfallMesh changes source materials.</summary>
        public bool NotifySourceMaterialsWillChange(out string error)
        {
            return Release("source-material-change", out error);
        }

        /// <summary>Call before the streamed RMB root is unloaded or deactivated.</summary>
        public bool NotifyBlockUnloading(out string error)
        {
            return Release("block-unload", out error);
        }

        /// <summary>Call before a pooled/reused RMB slot receives a replacement block.</summary>
        public bool NotifyBlockReplaced(out string error)
        {
            return Release("block-replacement", out error);
        }

        /// <summary>
        /// Climate/material callbacks occur before stock swaps. The accepted
        /// static asset is exact Temperate/Winter/Night, so any other target
        /// variant retires the hybrid before the stock owner updates windows.
        /// </summary>
        public bool NotifyClimateWillChange(
            ClimateBases climate,
            ClimateSeason season,
            WindowStyle windowStyle,
            out string error)
        {
            if (climate == ClimateBases.Temperate &&
                season == ClimateSeason.Winter &&
                windowStyle == WindowStyle.Night)
            {
                error = null;
                return true;
            }
            return Release("unsupported-climate-change", out error);
        }

        public bool Release(string reason, out string error)
        {
            error = null;
            if (!active && !prepared && !cleanupPending)
                return true;
            if (backend == null)
            {
                error = "ARMRAL00 runtime owner backend is missing while cleanup is pending.";
                cleanupPending = true;
                return false;
            }

            bool released;
            try
            {
                released = backend.RollbackOrRelease(reason, out error);
            }
            catch (Exception exception)
            {
                released = false;
                error = "ARMRAL00 release threw " + exception.GetType().Name + ": " + exception.Message;
            }

            active = false;
            prepared = false;
            cleanupPending = !released;
            if (!released && string.IsNullOrEmpty(error))
                error = "ARMRAL00 owner backend did not complete release.";
            return released;
        }

        public void Dispose()
        {
            optInEnabled = false;
            bool released = Release("dispose", out _);
            disposed = true;
            if (released)
                backend = null;
        }

        private void RollbackAfterFailure(string reason, ref string error)
        {
            string rollbackError;
            bool rolledBack = false;
            try
            {
                rolledBack = backend.RollbackOrRelease(reason, out rollbackError);
            }
            catch (Exception exception)
            {
                rollbackError = exception.GetType().Name + ": " + exception.Message;
            }

            active = false;
            prepared = false;
            cleanupPending = !rolledBack;
            if (!rolledBack)
                error = (string.IsNullOrEmpty(error) ? "ARMRAL00 transaction failed." : error) +
                    " Rollback also reported: " + (rollbackError ?? "unknown restoration failure");
        }

        private sealed class UnityBackend : IARMRAL00RuntimeOwnerBackend
        {
            private readonly ARMRAL00RuntimeSourceContext source;
            private ARMRAL00RuntimeHybridCatalog catalog;
            private ARMRAL00RuntimeManifest manifest;
            private MeshRenderer sourceRenderer;
            private MeshFilter sourceFilter;
            private DaggerfallMesh sourceWindowOwner;
            private PortableRuntimeV2CombinedModelsAtlasTarget atlasTarget;
            private PortableRuntimeV2StockCombinedModelsTierTarget tierTarget;
            private GameObject stagingRoot;
            private GameObject hybridRoot;
            private Mesh originalSourceMesh;
            private Material[] originalSourceMaterials;
            private bool originalRendererEnabled;
            private bool sourcePresentationCaptured;
            private int authorityOwnerId;
            private bool authorityAcquired;
            private readonly ARMRAL00RuntimePartialV2Lease authorityLease =
                new ARMRAL00RuntimePartialV2Lease();

            public UnityBackend(ARMRAL00RuntimeSourceContext source)
            {
                this.source = source;
            }

            public bool Prepare(out string error)
            {
                error = null;
                if (!ARMRAL00RuntimeHybridContract.IsSupportedIdentityAndVariant(source, out error))
                    return false;
                if (!CaptureLiveSource(out error))
                    return false;

                // First heavy read is source-specific and lazy. No static cache,
                // startup hook, or scene-wide preloader is introduced.
                catalog = Resources.Load<ARMRAL00RuntimeHybridCatalog>(
                    ARMRAL00RuntimeHybridCatalog.ResourcePath);
                if (!ARMRAL00RuntimeHybridContract.ValidateCatalog(catalog, out manifest, out error))
                    return false;
                if (!ValidateSourceAgainstManifest(out error))
                    return false;

                originalSourceMesh = sourceFilter.sharedMesh;
                originalSourceMaterials = sourceRenderer.sharedMaterials;
                originalRendererEnabled = sourceRenderer.enabled;
                sourcePresentationCaptured = true;

                stagingRoot = new GameObject("ARMRAL00 Runtime Hybrid Staging");
                stagingRoot.SetActive(false);
                stagingRoot.transform.SetParent(source.CombinedModels, false);
                stagingRoot.transform.localPosition = Vector3.zero;
                stagingRoot.transform.localRotation = Quaternion.identity;
                stagingRoot.transform.localScale = Vector3.one;
                hybridRoot = UnityEngine.Object.Instantiate(
                    catalog.HybridPrefab,
                    stagingRoot.transform,
                    false);
                hybridRoot.name = "ARMRAL00_OfflineHybrid (runtime-owned)";
                if (!ARMRAL00RuntimeHybridContract.ValidatePrefabInstance(hybridRoot, manifest, out error))
                    return false;
                if (!IsSourceStillReadyForCommit())
                {
                    error = "ARMRAL00 live source changed while its inactive hybrid was prepared.";
                    return false;
                }
                return true;
            }

            public bool ValidateSourceForLifecycleBinding(out string error)
            {
                if (!ARMRAL00RuntimeHybridContract.IsSupportedIdentityAndVariant(source, out error))
                    return false;

                // CaptureLiveSource only reads the source and owner state. The
                // catalog, prefab, staging root, and authority lease remain
                // untouched until TryAcquire is explicitly called.
                return CaptureLiveSource(out error);
            }

            public bool TryAcquireAuthority(out string error)
            {
                error = null;
                if (!sourcePresentationCaptured || sourceRenderer == null)
                {
                    error = "ARMRAL00 source renderer is unavailable for authority acquisition.";
                    return false;
                }
                authorityAcquired = authorityLease.TryAcquire(sourceRenderer, out error);
                authorityOwnerId = authorityLease.OwnerId;
                if (!authorityAcquired)
                    return false;
                return true;
            }

            public bool Commit(out string error)
            {
                error = null;
                if (!authorityAcquired || sourceRenderer == null || stagingRoot == null ||
                    !authorityLease.IsHeld ||
                    !IsSourceStillReadyForCommit())
                {
                    error = "ARMRAL00 source or PartialV2 lease changed before commit.";
                    return false;
                }

                // Both writes occur synchronously on Unity's main thread, with
                // no yield/camera render between them. On any failure, rollback
                // hides the staged hybrid and restores the captured source flag.
                sourceRenderer.enabled = false;
                stagingRoot.SetActive(true);
                if (sourceRenderer.enabled || !stagingRoot.activeInHierarchy ||
                    hybridRoot == null ||
                    !authorityLease.IsHeld)
                {
                    error = "ARMRAL00 atomic presentation commit did not retain its expected renderer states.";
                    return false;
                }
                return true;
            }

            public bool RollbackOrRelease(string reason, out string error)
            {
                error = null;
                if (stagingRoot != null)
                    stagingRoot.SetActive(false);

                bool hadSourceSnapshot = sourcePresentationCaptured;
                PortableRuntimeV2ExteriorRendererAuthorityKind kind = sourceRenderer == null
                    ? PortableRuntimeV2ExteriorRendererAuthorityKind.None
                    : PortableRuntimeV2ExteriorRendererAuthorityRegistry.GetAuthorityKind(sourceRenderer);
                bool stillOwns = authorityAcquired && authorityLease.IsHeld;
                bool noForeignRegistryOwner = stillOwns || kind == PortableRuntimeV2ExteriorRendererAuthorityKind.None;
                bool noForeignLocalOwner = (tierTarget == null ||
                    (!tierTarget.HasTierOwnership && !tierTarget.HasSpatialHlodOverride));

                if (sourceRenderer != null && hadSourceSnapshot &&
                    noForeignRegistryOwner && noForeignLocalOwner)
                {
                    // The adapter owns only Renderer.enabled. Source mesh,
                    // materials, AtlasTarget and DaggerfallMesh references are
                    // never reassigned. Keep any stock climate swap intact.
                    sourceRenderer.enabled = originalRendererEnabled;
                }
                else if (sourceRenderer != null && hadSourceSnapshot && !noForeignRegistryOwner)
                {
                    error = "Renderer authority changed to " + kind + "; refused to overwrite that owner.";
                }
                else if (sourceRenderer != null && hadSourceSnapshot && !noForeignLocalOwner)
                {
                    error = "Stock tier/HLOD ownership became active; refused to restore over it.";
                }

                if (authorityOwnerId > 0 || authorityLease.IsHeld)
                {
                    if (!authorityLease.Release())
                    {
                        if (string.IsNullOrEmpty(error))
                            error = "PartialV2 renderer authority release did not verify.";
                    }
                    else
                    {
                        authorityAcquired = false;
                        authorityOwnerId = 0;
                    }
                }

                bool rendererRestored = !hadSourceSnapshot || sourceRenderer == null ||
                    (noForeignRegistryOwner && noForeignLocalOwner &&
                    sourceRenderer.enabled == originalRendererEnabled);
                DestroyStagingRoot();
                catalog = null;
                manifest = null;

                if (!rendererRestored && string.IsNullOrEmpty(error))
                    error = "Captured stock renderer enabled state was not restored.";
                if (stillOwns && sourceRenderer != null &&
                    PortableRuntimeV2ExteriorRendererAuthorityRegistry.GetAuthorityKind(sourceRenderer) !=
                    PortableRuntimeV2ExteriorRendererAuthorityKind.None &&
                    string.IsNullOrEmpty(error))
                    error = "PartialV2 authority remained registered after release.";

                bool clean = string.IsNullOrEmpty(error);
                if (clean)
                {
                    authorityOwnerId = 0;
                    authorityAcquired = false;
                    sourcePresentationCaptured = false;
                    originalSourceMesh = null;
                    originalSourceMaterials = null;
                    sourceRenderer = null;
                    sourceFilter = null;
                    sourceWindowOwner = null;
                    atlasTarget = null;
                    tierTarget = null;
                }
                return clean;
            }

            private bool CaptureLiveSource(out string error)
            {
                error = null;
                bool acceptedRootName = source.BlockRoot != null &&
                    (source.BlockRoot.name == "ARMRAL00.RMB" ||
                    source.BlockRoot.name == "DaggerfallBlock [ARMRAL00.RMB]");
                if (source.BlockRoot == null || source.CombinedModels == null ||
                    source.BlockRoot.GetComponent<DaggerfallRMBBlock>() == null ||
                    !acceptedRootName ||
                    source.CombinedModels.name != "CombinedModels" ||
                    source.CombinedModels.parent == null || source.CombinedModels.parent.name != "Models" ||
                    source.CombinedModels.parent.parent != source.BlockRoot.transform)
                {
                    error = "ARMRAL00 RMB root and Models/CombinedModels hierarchy are not exact.";
                    return false;
                }

                sourceFilter = source.CombinedModels.GetComponent<MeshFilter>();
                sourceRenderer = source.CombinedModels.GetComponent<MeshRenderer>();
                sourceWindowOwner = source.CombinedModels.GetComponent<DaggerfallMesh>();
                atlasTarget = source.CombinedModels.GetComponent<PortableRuntimeV2CombinedModelsAtlasTarget>();
                tierTarget = source.CombinedModels.GetComponent<PortableRuntimeV2StockCombinedModelsTierTarget>();
                PortableRuntimeV2StaticGeometryVisibilityTarget visibilityTarget =
                    source.CombinedModels.GetComponent<PortableRuntimeV2StaticGeometryVisibilityTarget>();

                if (sourceFilter == null || sourceRenderer == null || sourceWindowOwner == null ||
                    atlasTarget == null || tierTarget == null || visibilityTarget != null ||
                    !source.CombinedModels.gameObject.activeInHierarchy || !sourceRenderer.enabled ||
                    !sourceWindowOwner.enabled || sourceWindowOwner.Climate != source.Climate ||
                    sourceWindowOwner.Season != source.Season ||
                    sourceWindowOwner.WindowStyle != source.WindowStyle || sourceFilter.sharedMesh == null ||
                    sourceRenderer.sharedMaterials == null || sourceRenderer.sharedMaterials.Length != 13 ||
                    sourceFilter.sharedMesh.subMeshCount != 13 ||
                    !atlasTarget.IsExteriorSource || !atlasTarget.IsAtlasApplied ||
                    !atlasTarget.IsAtlasPresentationActive || atlasTarget.AtlasMesh != sourceFilter.sharedMesh ||
                    !tierTarget.IsAlive || tierTarget.HasTierOwnership || tierTarget.HasSpatialHlodOverride)
                {
                    error = "ARMRAL00 stock/atlas presentation, source window owner, or tier-owner state is not the qualified eligible state.";
                    return false;
                }

                if (PortableRuntimeV2ExteriorRendererAuthorityRegistry.GetAuthorityKind(sourceRenderer) !=
                    PortableRuntimeV2ExteriorRendererAuthorityKind.None)
                {
                    error = "ARMRAL00 source renderer already has a registry authority owner.";
                    return false;
                }
                return true;
            }

            private bool ValidateSourceAgainstManifest(out string error)
            {
                error = null;
                Mesh sourceMesh = atlasTarget == null ? null : atlasTarget.StockMesh;
                Material[] sourceMaterials = atlasTarget == null ? null : atlasTarget.StockMaterials;
                int[] textureKeys = sourceWindowOwner == null ? null : sourceWindowOwner.GetDefaultTextures();
                if (sourceMesh == null || sourceMaterials == null || sourceMaterials.Length != 40 ||
                    textureKeys == null || textureKeys.Length != 40 ||
                    sourceMesh.vertexCount != manifest.sourceVertices ||
                    sourceMesh.subMeshCount != manifest.sourceSubmeshes ||
                    ARMRAL00RuntimeHybridContract.CountTriangles(sourceMesh) != manifest.sourceTriangles ||
                    !ARMRAL00RuntimeHybridContract.BoundsMatch(
                        sourceMesh.bounds,
                        manifest.sourceBoundsCenter,
                        manifest.sourceBoundsExtents) ||
                    !string.Equals(ARMRAL00RuntimeHybridContract.HashMesh(sourceMesh), manifest.sourceMeshSha256,
                        StringComparison.Ordinal) ||
                    !string.Equals(ARMRAL00RuntimeHybridContract.HashInts(sourceMesh.triangles),
                        manifest.sourceMeshIndexSha256, StringComparison.Ordinal))
                {
                    error = "Live stock source mesh/topology/hash differs from the pinned ARMRAL00 manifest.";
                    return false;
                }

                if (manifest.sourceSlotCoverage == null || manifest.sourceSlotCoverage.Length != 40)
                {
                    error = "Pinned manifest does not contain the complete 40-slot source table.";
                    return false;
                }
                for (int i = 0; i < 40; i++)
                {
                    ARMRAL00RuntimeSlotRecord slot = manifest.sourceSlotCoverage[i];
                    int key;
                    if (slot == null || slot.sourceSlot != i ||
                        !int.TryParse(slot.textureKey, NumberStyles.Integer, CultureInfo.InvariantCulture, out key) ||
                        textureKeys[i] != key || sourceMaterials[i] == null ||
                        !string.Equals(sourceMaterials[i].name, slot.materialIdentity, StringComparison.Ordinal) ||
                        ARMRAL00RuntimeHybridContract.CountTriangles(sourceMesh, i) != slot.triangleCount)
                    {
                        error = "Live source slot/key/material coverage differs at slot " + i + ".";
                        return false;
                    }
                }

                int[] windowSlots = { 1, 9, 13, 17, 21, 26 };
                int[] windowKeys = { 10748672, 7340800, 7471872, 8258304, 10355456, 9044736 };
                for (int i = 0; i < windowSlots.Length; i++)
                {
                    if (textureKeys[windowSlots[i]] != windowKeys[i])
                    {
                        error = "The source DaggerfallMesh no longer has the six qualified dynamic-window keys.";
                        return false;
                    }
                }
                return true;
            }

            private bool IsSourceStillReadyForCommit()
            {
                return source.BlockRoot != null && source.CombinedModels != null &&
                    sourceFilter != null && sourceRenderer != null && sourceWindowOwner != null &&
                    sourceWindowOwner.Climate == source.Climate &&
                    sourceWindowOwner.Season == source.Season &&
                    sourceWindowOwner.WindowStyle == source.WindowStyle &&
                    sourceRenderer.enabled == originalRendererEnabled && originalRendererEnabled &&
                    sourceFilter.sharedMesh != null && sourceRenderer.gameObject.activeInHierarchy &&
                    atlasTarget != null && atlasTarget.IsAtlasPresentationActive &&
                    atlasTarget.AtlasMesh == sourceFilter.sharedMesh &&
                    tierTarget != null && !tierTarget.HasTierOwnership && !tierTarget.HasSpatialHlodOverride;
            }

            private void DestroyStagingRoot()
            {
                if (stagingRoot != null)
                {
                    if (Application.isPlaying)
                        UnityEngine.Object.Destroy(stagingRoot);
                    else
                        UnityEngine.Object.DestroyImmediate(stagingRoot);
                }
                stagingRoot = null;
                hybridRoot = null;
            }
        }
    }

    /// <summary>Runtime identity, manifest and prefab checks; no Editor API/GUID lookup.</summary>
    public static class ARMRAL00RuntimeHybridContract
    {
        private const string ExpectedStaticShaderName = "Portable Runtime V2/RK3326/ExteriorFarProxy";
        private const string ExpectedWindowShaderName = "Daggerfall/Default";
        private const string ExpectedManifestSha256 =
            "B5210751D32ACA55C788C31E16260194B54125C23F57CE313B644E6FCB071883";
        private const string ExpectedSourceMeshSha256 =
            "A1B3E9AAA2D37009F0A5B521FCB8A7EDC1B6A17373DF2DBF8FCFA7EAC893AC14";
        private const string ExpectedSourceIndexSha256 =
            "FD933FA03A051DFC75C0D1C4C8ABE50FA5A42676F65FEB51EBA9FA0C4CADD416";
        private const string ExpectedStaticMeshSha256 =
            "21172F1FB82DEB6760B5F9BDCA1464E516A5F34042FF2F9107C604BFFDA538CD";
        private const string ExpectedWindowMeshSha256 =
            "A04A4DE3B9BC2BBD653E37181D6525AB5ECFF19DF2B02B2F89BB7576D914764C";
        private const string ExpectedAssetFolder =
            "Assets/PortableRuntimeV2/Experiments/ARMRAL00OfflineHybrid/Output/20261013_144154";

        public static bool IsSupportedSourceIdentity(
            ARMRAL00RuntimeSourceContext source,
            out string error)
        {
            error = null;
            if (!string.Equals(source.SourceArchive, "BLOCKS.BSA", StringComparison.Ordinal) ||
                source.SourceBlock.Type != DFBlock.BlockTypes.Rmb ||
                !string.Equals(source.SourceBlock.Name, "ARMRAL00.RMB", StringComparison.Ordinal) ||
                source.SourceBlock.Index != 764 || source.SourceBlock.Position != 20282553L ||
                source.MapId != 1291010263 || source.GridX != 4 || source.GridZ != 5)
            {
                error = "Only BLOCKS.BSA record 764/20282553 ARMRAL00.RMB at Daggerfall map 1291010263 grid (4,5) is supported.";
                return false;
            }

            return true;
        }

        public static bool IsSupportedIdentityAndVariant(
            ARMRAL00RuntimeSourceContext source,
            out string error)
        {
            if (!IsSupportedSourceIdentity(source, out error))
                return false;

            if (source.Climate != ClimateBases.Temperate ||
                source.Season != ClimateSeason.Winter || source.WindowStyle != WindowStyle.Night)
            {
                error = "Only the baked Temperate/Winter/Night variant is supported.";
                return false;
            }
            return true;
        }

        public static bool ValidateCatalog(
            ARMRAL00RuntimeHybridCatalog catalog,
            out string error)
        {
            ARMRAL00RuntimeManifest manifest;
            return ValidateCatalogInternal(catalog, out manifest, out error);
        }

        internal static bool ValidateCatalog(
            ARMRAL00RuntimeHybridCatalog catalog,
            out ARMRAL00RuntimeManifest manifest,
            out string error)
        {
            return ValidateCatalogInternal(catalog, out manifest, out error);
        }

        private static bool ValidateCatalogInternal(
            ARMRAL00RuntimeHybridCatalog catalog,
            out ARMRAL00RuntimeManifest manifest,
            out string error)
        {
            manifest = null;
            error = null;
            if (catalog == null || catalog.CatalogId != ARMRAL00RuntimeHybridCatalog.ExpectedCatalogId ||
                catalog.HybridPrefab == null || catalog.Manifest == null)
            {
                error = "ARMRAL00 runtime catalog or a direct prefab/manifest reference is missing or mismatched.";
                return false;
            }

            try
            {
                if (Sha256(catalog.Manifest.bytes) != ExpectedManifestSha256)
                {
                    error = "Pinned ARMRAL00 manifest SHA-256 differs.";
                    return false;
                }
                manifest = JsonUtility.FromJson<ARMRAL00RuntimeManifest>(catalog.Manifest.text);
                if (!ValidateManifestIdentity(manifest, out error))
                    return false;
                if (!ValidatePrefabObject(catalog.HybridPrefab, manifest, out error))
                    return false;
                return true;
            }
            catch (Exception exception)
            {
                manifest = null;
                error = "ARMRAL00 runtime contract rejected an unreadable asset: " +
                    exception.GetType().Name + ": " + exception.Message;
                return false;
            }
        }

        private static bool ValidateManifestIdentity(ARMRAL00RuntimeManifest m, out string error)
        {
            error = null;
            if (m == null || m.schemaVersion != 1 ||
                m.generator != "OfflineRmbLodPrototypeGenerator.ARMRAL00PersistentHybrid v1" ||
                m.qualification != "offline Editor PreviewScene; no runtime integration" ||
                m.sourceArchive != "BLOCKS.BSA" || m.sourceBlock != "ARMRAL00.RMB" ||
                m.sourceBsaRecordIndex != 764 || m.sourceBsaPosition != 20282553L ||
                m.mapId != 1291010263 || m.layoutX != 4 || m.layoutZ != 5 ||
                m.sourceClimate != "Temperate" || m.bakedSeason != "Winter" ||
                m.bakedWindowStyle != "Night" || m.sourceVertices != 5535 ||
                m.sourceTriangles != 1845 || m.sourceSubmeshes != 40 ||
                m.activeStockPresentationSlots != 13 || m.hybridStaticSubmeshes != 1 ||
                m.hybridWindowSubmeshes != 6 || m.hybridTotalSlots != 7 ||
                m.sourceIndexCoverageCount != 5535 || m.totalPersistentAssetBytes != 1418904L ||
                m.sourceMeshSha256 != ExpectedSourceMeshSha256 ||
                m.sourceMeshIndexSha256 != ExpectedSourceIndexSha256 ||
                m.hybridStaticMeshSha256 != ExpectedStaticMeshSha256 ||
                m.hybridWindowMeshSha256 != ExpectedWindowMeshSha256 ||
                m.prefabAssetPath != ExpectedAssetFolder + "/ARMRAL00_OfflineHybrid.prefab" ||
                m.manifestAssetPath != ExpectedAssetFolder + "/ARMRAL00_OfflineHybridManifest.json" ||
                m.staticMeshAssetPath != ExpectedAssetFolder + "/ARMRAL00_StaticFarColor.asset" ||
                m.windowMeshAssetPath != ExpectedAssetFolder + "/ARMRAL00_DynamicWindows.asset" ||
                m.farMaterialAssetPath != ExpectedAssetFolder + "/ARMRAL00_StaticFarColor.mat" ||
                m.dynamicWindowSourceSlots == null || m.dynamicWindowSourceSlots.Length != 6 ||
                m.sourceSlotCoverage == null || m.sourceSlotCoverage.Length != 40 ||
                m.dependencies == null || m.dependencies.Length != 18 ||
                m.requiredDependencyPaths == null || m.requiredDependencyPaths.Length != 15 ||
                m.assetIdentityPaths == null || m.assetGuids == null ||
                m.assetIdentityPaths.Length != m.assetGuids.Length)
            {
                error = "ARMRAL00 runtime manifest fields do not match the pinned one-RMB contract.";
                return false;
            }

            string[] expectedSlots = { "1", "9", "13", "17", "21", "26" };
            for (int i = 0; i < expectedSlots.Length; i++)
                if (!string.Equals(m.dynamicWindowSourceSlots[i], expectedSlots[i], StringComparison.Ordinal))
                {
                    error = "ARMRAL00 manifest dynamic-window source slots are not exact.";
                    return false;
                }
            return true;
        }

        private static bool ValidatePrefabObject(
            GameObject prefab,
            ARMRAL00RuntimeManifest manifest,
            out string error)
        {
            error = null;
            if (prefab.name != "ARMRAL00_OfflineHybrid" || !IdentityTransform(prefab.transform) ||
                prefab.GetComponentsInChildren<MeshRenderer>(true).Length != 2 ||
                prefab.GetComponentsInChildren<MeshFilter>(true).Length != 2 ||
                prefab.GetComponentsInChildren<Collider>(true).Length != 0 ||
                prefab.GetComponentsInChildren<DaggerfallMesh>(true).Length != 1)
            {
                error = "Runtime prefab root/component inventory does not match the qualified hybrid.";
                return false;
            }

            Transform staticTransform = prefab.transform.Find("ARMRAL00_StaticFarColor");
            Transform windowsTransform = prefab.transform.Find("ARMRAL00_DynamicWindows");
            if (staticTransform == null || windowsTransform == null ||
                !IdentityTransform(staticTransform) || !IdentityTransform(windowsTransform))
            {
                error = "Runtime prefab child hierarchy/transforms differ from the pinned output.";
                return false;
            }

            MeshFilter staticFilter = staticTransform.GetComponent<MeshFilter>();
            MeshRenderer staticRenderer = staticTransform.GetComponent<MeshRenderer>();
            MeshFilter windowsFilter = windowsTransform.GetComponent<MeshFilter>();
            MeshRenderer windowsRenderer = windowsTransform.GetComponent<MeshRenderer>();
            DaggerfallMesh windowsOwner = windowsTransform.GetComponent<DaggerfallMesh>();
            if (staticFilter == null || staticRenderer == null || windowsFilter == null ||
                windowsRenderer == null || windowsOwner == null || !staticRenderer.enabled ||
                !windowsRenderer.enabled || !windowsOwner.enabled || staticFilter.sharedMesh == null ||
                windowsFilter.sharedMesh == null || staticRenderer.sharedMaterials == null ||
                staticRenderer.sharedMaterials.Length != 1 || windowsRenderer.sharedMaterials == null ||
                windowsRenderer.sharedMaterials.Length != 6 ||
                staticFilter.sharedMesh.subMeshCount != 1 || windowsFilter.sharedMesh.subMeshCount != 6 ||
                CountTriangles(staticFilter.sharedMesh) != 1662 || CountTriangles(windowsFilter.sharedMesh) != 183 ||
                HashMesh(staticFilter.sharedMesh) != manifest.hybridStaticMeshSha256 ||
                HashMesh(windowsFilter.sharedMesh) != manifest.hybridWindowMeshSha256 ||
                staticRenderer.sharedMaterials[0] == null ||
                staticRenderer.sharedMaterials[0].name != "ARMRAL00_StaticFarColor" ||
                staticRenderer.sharedMaterials[0].shader == null ||
                staticRenderer.sharedMaterials[0].shader.name != ExpectedStaticShaderName ||
                staticRenderer.sharedMaterials[0].passCount != 1 ||
                !staticRenderer.sharedMaterials[0].HasProperty("_Color") ||
                staticRenderer.sharedMaterials[0].GetColor("_Color") != Color.white)
            {
                error = "Runtime prefab mesh/material bindings do not match the accepted hybrid hashes/layout.";
                return false;
            }

            int[] expectedKeys = { 10748672, 7340800, 7471872, 8258304, 10355456, 9044736 };
            int[] actualKeys = windowsOwner.GetDefaultTextures();
            string[] expectedMaterialPaths = manifest.windowMaterialAssetPaths;
            string[] expectedTexturePaths = manifest.windowTextureAssetPaths;
            if (actualKeys == null || actualKeys.Length != 6 || expectedMaterialPaths == null ||
                expectedMaterialPaths.Length != 6 || expectedTexturePaths == null || expectedTexturePaths.Length != 6 ||
                windowsOwner.Climate != ClimateBases.Temperate || windowsOwner.Season != ClimateSeason.Winter ||
                windowsOwner.WindowStyle != WindowStyle.Night)
            {
                error = "Hybrid DaggerfallMesh does not retain the exact six-window Temperate/Winter/Night owner.";
                return false;
            }

            for (int i = 0; i < expectedKeys.Length; i++)
            {
                string suffix = new[] { "01", "09", "13", "17", "21", "26" }[i];
                Material material = windowsRenderer.sharedMaterials[i];
                string expectedTextureName = "ARMRAL00_Window_Slot" + suffix + "_Texture";
                int sourceSlot = int.Parse(manifest.dynamicWindowSourceSlots[i], CultureInfo.InvariantCulture);
                ARMRAL00RuntimeSlotRecord slot = manifest.sourceSlotCoverage[sourceSlot];
                if (actualKeys[i] != expectedKeys[i] || material == null || material.shader == null ||
                    material.shader.name != ExpectedWindowShaderName ||
                    slot == null || !slot.hasEmissionColor || material.name != slot.materialIdentity ||
                    !material.IsKeywordEnabled("_EMISSION") ||
                    material.mainTexture == null || material.mainTexture.name != expectedTextureName ||
                    Path.GetFileName(expectedMaterialPaths[i]) != "ARMRAL00_Window_Slot" + suffix + "_Material.mat" ||
                    Path.GetFileName(expectedTexturePaths[i]) != expectedTextureName + ".asset" ||
                    expectedMaterialPaths[i] != slot.cookedMaterialAssetPath ||
                    expectedTexturePaths[i] != slot.cookedTextureAssetPath ||
                    !material.HasProperty("_EmissionColor") ||
                    material.GetColor("_EmissionColor") != slot.materialEmissionColor)
                {
                    error = "Hybrid window binding/key/material/texture mismatch at window " + i + ".";
                    return false;
                }
            }
            return true;
        }

        internal static bool ValidatePrefabInstance(
            GameObject instance,
            object validatedManifest,
            out string error)
        {
            ARMRAL00RuntimeManifest manifest = validatedManifest as ARMRAL00RuntimeManifest;
            if (manifest == null)
            {
                error = "Validated ARMRAL00 manifest token is missing.";
                return false;
            }
            return ValidatePrefabObject(instance, manifest, out error);
        }

        internal static int CountTriangles(Mesh mesh)
        {
            int indexCount = 0;
            for (int i = 0; i < mesh.subMeshCount; i++)
                indexCount += mesh.GetTriangles(i, true).Length;
            return indexCount / 3;
        }

        internal static int CountTriangles(Mesh mesh, int submesh)
        {
            return mesh.GetTriangles(submesh, true).Length / 3;
        }

        internal static bool BoundsMatch(Bounds bounds, Vector3 center, Vector3 extents)
        {
            return Vector3.Distance(bounds.center, center) <= 0.0001f &&
                Vector3.Distance(bounds.extents, extents) <= 0.0001f;
        }

        internal static bool IdentityTransform(Transform transform)
        {
            return transform.localPosition.sqrMagnitude <= 0.00000001f &&
                Quaternion.Angle(transform.localRotation, Quaternion.identity) <= 0.001f &&
                Vector3.Distance(transform.localScale, Vector3.one) <= 0.0001f;
        }

        internal static string HashMesh(Mesh mesh)
        {
            using (MemoryStream stream = new MemoryStream())
            {
                using (BinaryWriter writer = new BinaryWriter(stream, Encoding.UTF8, true))
                {
                    Vector3[] vertices = mesh.vertices;
                    Vector3[] normals = mesh.normals;
                    Vector2[] uv = mesh.uv;
                    Color32[] colors = mesh.colors32;
                    writer.Write(mesh.vertexCount);
                    writer.Write(mesh.subMeshCount);
                    writer.Write(vertices.Length);
                    for (int i = 0; i < vertices.Length; i++)
                    {
                        writer.Write(vertices[i].x); writer.Write(vertices[i].y); writer.Write(vertices[i].z);
                    }
                    writer.Write(normals.Length);
                    for (int i = 0; i < normals.Length; i++)
                    {
                        writer.Write(normals[i].x); writer.Write(normals[i].y); writer.Write(normals[i].z);
                    }
                    writer.Write(uv.Length);
                    for (int i = 0; i < uv.Length; i++)
                    {
                        writer.Write(uv[i].x); writer.Write(uv[i].y);
                    }
                    writer.Write(colors.Length);
                    for (int i = 0; i < colors.Length; i++)
                    {
                        writer.Write(colors[i].r); writer.Write(colors[i].g);
                        writer.Write(colors[i].b); writer.Write(colors[i].a);
                    }
                    Vector3 center = mesh.bounds.center;
                    Vector3 extents = mesh.bounds.extents;
                    writer.Write(center.x); writer.Write(center.y); writer.Write(center.z);
                    writer.Write(extents.x); writer.Write(extents.y); writer.Write(extents.z);
                    for (int i = 0; i < mesh.subMeshCount; i++)
                    {
                        int[] indices = mesh.GetTriangles(i, true);
                        writer.Write(indices.Length);
                        for (int j = 0; j < indices.Length; j++)
                            writer.Write(indices[j]);
                    }
                    writer.Flush();
                }
                using (SHA256 sha = SHA256.Create())
                    return Hex(sha.ComputeHash(stream.ToArray()));
            }
        }

        internal static string HashInts(int[] values)
        {
            using (MemoryStream stream = new MemoryStream())
            {
                using (BinaryWriter writer = new BinaryWriter(stream, Encoding.UTF8, true))
                {
                    writer.Write(values == null ? -1 : values.Length);
                    if (values != null)
                        for (int i = 0; i < values.Length; i++)
                            writer.Write(values[i]);
                    writer.Flush();
                }
                using (SHA256 sha = SHA256.Create())
                    return Hex(sha.ComputeHash(stream.ToArray()));
            }
        }

        private static string Sha256(byte[] bytes)
        {
            using (SHA256 sha = SHA256.Create())
                return Hex(sha.ComputeHash(bytes));
        }

        private static string Hex(byte[] bytes)
        {
            StringBuilder builder = new StringBuilder(bytes.Length * 2);
            for (int i = 0; i < bytes.Length; i++)
                builder.Append(bytes[i].ToString("X2", CultureInfo.InvariantCulture));
            return builder.ToString();
        }
    }
}
