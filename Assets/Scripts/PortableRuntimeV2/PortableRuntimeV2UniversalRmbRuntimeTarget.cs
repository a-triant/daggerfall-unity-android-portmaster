using System;
using System.Collections.Generic;
using DaggerfallConnect;
using UnityEngine;
using UnityEngine.Rendering;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    /// <summary>
    /// Optional owner for one streamed exterior CombinedModels renderer. It
    /// keeps the stock renderer as the static-material authority, adds only
    /// the catalog-pinned stock-window renderer, and restores the exact stock
    /// mesh/material state before climate changes or package opt-out.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("")]
    public sealed class PortableRuntimeV2UniversalRmbRuntimeTarget : MonoBehaviour
    {
        private const int DeferredReleaseRetryBudgetPerFrame = 16;
        private static readonly List<PortableRuntimeV2UniversalRmbRuntimeTarget> PendingDeferredReleaseTargets =
            new List<PortableRuntimeV2UniversalRmbRuntimeTarget>();
        private static PortableRuntimeV2UniversalRmbRuntimeReleasePump releasePump;
        private static int pendingDeferredReleaseRetryCursor;
#if UNITY_EDITOR
        private static int editorTargetLifecycleVersion;

        public static int EditorTargetLifecycleVersion
        {
            get { return editorTargetLifecycleVersion; }
        }

        private static void RecordEditorTargetLifecycleChange()
        {
            unchecked
            {
                editorTargetLifecycleVersion++;
            }
        }
#endif

        private string sourceArchive;
        private DFBlock sourceBlock;
        private bool configured;
        private DaggerfallMesh sourceOwner;
        private MeshFilter sourceFilter;
        private MeshRenderer sourceRenderer;
        private PortableRuntimeV2CombinedModelsAtlasTarget atlasTarget;
        private PortableRuntimeV2StockCombinedModelsTierTarget tierTarget;
        private bool stockTierRejectionInspected;
        private PortableRuntimeV2StockCombinedModelsFarFailureReport stockTierRejection;
        private Mesh stockMesh;
        private Material[] stockMaterials;
        private bool stockRendererEnabled;
        private bool atlasPresentationLeaseActive;
        private bool hybridUsesStockTierAuthority;
        private GameObject windowsObject;
        private MeshFilter windowsFilter;
        private MeshRenderer windowsRenderer;
        private PortableRuntimeV2UniversalRmbRuntimePackage.Lease activeLease;
        private Mesh activeTierStaticMesh;
        private string lastMidTierFallbackReason;
        private int authorityOwnerId;
        private int sourceRendererInstanceId;
        private bool subscribed;
        private bool deferredOptOutRelease;

        public bool IsHybridActive { get { return activeLease != null; } }
        public bool IsHybridReleasePending { get { return deferredOptOutRelease; } }
        public string LastFallbackReason { get; private set; }
        internal string LastMidTierFallbackReason { get { return lastMidTierFallbackReason; } }
        internal bool NeedsStockTierRejectionInspection { get { return !stockTierRejectionInspected; } }

#if UNITY_EDITOR
        public bool TryGetEditorMatchedReplaySourceIdentity(
            out string identity,
            out string error)
        {
            identity = null;
            error = null;
            List<string> missing = new List<string>(10);
            if (!configured)
                missing.Add("configured=false");
            if (sourceOwner == null)
                missing.Add("sourceOwner=null");
            if (sourceFilter == null)
                missing.Add("sourceFilter=null");
            if (sourceRenderer == null)
                missing.Add("sourceRenderer=null");
            if (sourceOwner != null && !sourceOwner.HasClimateAssignment)
                missing.Add("climateAssignment=missing");
            if (string.IsNullOrEmpty(sourceArchive))
                missing.Add("sourceArchive=missing");
            if (sourceBlock.Type != DFBlock.BlockTypes.Rmb)
                missing.Add("blockType=" + sourceBlock.Type);
            if (sourceBlock.Index < 0)
                missing.Add("blockIndex=" + sourceBlock.Index);
            if (sourceBlock.Position < 0)
                missing.Add("blockPosition=" + sourceBlock.Position);
            if (string.IsNullOrEmpty(sourceBlock.Name))
                missing.Add("blockName=missing");

            if (missing.Count > 0)
            {
                error = "runtime target '" + name + "'#" + GetInstanceID() +
                    " lacks configured RMB source identity or climate assignment; missing=" +
                    string.Join(",", missing.ToArray());
                return false;
            }

            identity = "archive=" + sourceArchive +
                "|blockType=" + sourceBlock.Type +
                "|blockIndex=" + sourceBlock.Index.ToString(System.Globalization.CultureInfo.InvariantCulture) +
                "|blockPosition=" + sourceBlock.Position.ToString(System.Globalization.CultureInfo.InvariantCulture) +
                "|blockName=" + sourceBlock.Name +
                "|climate=" + sourceOwner.Climate +
                "|season=" + sourceOwner.Season +
                "|windowStyle=" + sourceOwner.WindowStyle;
            return true;
        }
#endif

        private void OnEnable()
        {
#if UNITY_EDITOR
            RecordEditorTargetLifecycleChange();
#endif
            RemovePendingDeferredReleaseRetry(this);
            Subscribe();
        }

        private void OnDisable()
        {
#if UNITY_EDITOR
            RecordEditorTargetLifecycleChange();
#endif
            Unsubscribe();
            deferredOptOutRelease = !ReleaseHybrid("runtime-target-disabled");
            if (deferredOptOutRelease)
                QueueDeferredReleaseRetry();
            ClearStockTierRejection();
        }

        private void OnDestroy()
        {
            Unsubscribe();
            if (!ReleaseHybrid("runtime-target-destroyed"))
                QueueDeferredReleaseRetry();
            else
                RemovePendingDeferredReleaseRetry(this);
            ClearStockTierRejection();
        }

        internal static void RetryPendingDeferredReleases()
        {
            int attempts = 0;
            while (PendingDeferredReleaseTargets.Count > 0 &&
                   attempts < DeferredReleaseRetryBudgetPerFrame)
            {
                if (pendingDeferredReleaseRetryCursor >= PendingDeferredReleaseTargets.Count)
                    pendingDeferredReleaseRetryCursor = 0;

                int index = pendingDeferredReleaseRetryCursor;
                PortableRuntimeV2UniversalRmbRuntimeTarget target =
                    PendingDeferredReleaseTargets[index];
                attempts++;

                if (ReferenceEquals(target, null) ||
                    target.ReleaseHybrid("runtime-target-deferred-release-retry"))
                {
                    PendingDeferredReleaseTargets.RemoveAt(index);
                    if (pendingDeferredReleaseRetryCursor >= PendingDeferredReleaseTargets.Count)
                        pendingDeferredReleaseRetryCursor = 0;
                }
                else
                {
                    pendingDeferredReleaseRetryCursor =
                        (index + 1) % PendingDeferredReleaseTargets.Count;
                }
            }

            if (PendingDeferredReleaseTargets.Count == 0)
            {
                pendingDeferredReleaseRetryCursor = 0;
                DestroyReleasePumpIfIdle();
            }
        }

        private void QueueDeferredReleaseRetry()
        {
            for (int i = 0; i < PendingDeferredReleaseTargets.Count; i++)
                if (ReferenceEquals(PendingDeferredReleaseTargets[i], this))
                    return;

            PendingDeferredReleaseTargets.Add(this);
            if (releasePump != null)
                return;

            GameObject pumpObject = new GameObject("Portable Runtime V2 Universal RMB Release Pump");
            pumpObject.hideFlags = HideFlags.HideAndDontSave;
            if (Application.isPlaying)
                DontDestroyOnLoad(pumpObject);
            releasePump = pumpObject.AddComponent<PortableRuntimeV2UniversalRmbRuntimeReleasePump>();
        }

        private static void RemovePendingDeferredReleaseRetry(
            PortableRuntimeV2UniversalRmbRuntimeTarget target)
        {
            if (ReferenceEquals(target, null))
                return;

            for (int i = PendingDeferredReleaseTargets.Count - 1; i >= 0; i--)
            {
                if (!ReferenceEquals(PendingDeferredReleaseTargets[i], target))
                    continue;

                PendingDeferredReleaseTargets.RemoveAt(i);
                if (i < pendingDeferredReleaseRetryCursor)
                    pendingDeferredReleaseRetryCursor--;
            }

            if (pendingDeferredReleaseRetryCursor < 0 ||
                pendingDeferredReleaseRetryCursor >= PendingDeferredReleaseTargets.Count)
                pendingDeferredReleaseRetryCursor = 0;

            if (PendingDeferredReleaseTargets.Count == 0)
                DestroyReleasePumpIfIdle();
        }

        private static void DestroyReleasePumpIfIdle()
        {
            if (PendingDeferredReleaseTargets.Count != 0 || releasePump == null)
                return;

            GameObject pumpObject = releasePump.gameObject;
            releasePump = null;
            if (pumpObject == null)
                return;

            if (Application.isPlaying)
                Destroy(pumpObject);
            else
                DestroyImmediate(pumpObject);
        }

        private void LateUpdate()
        {
            if (!deferredOptOutRelease)
                return;

            if (!ReleaseHybrid("runtime-opt-out-owner-yielded"))
                return;

            if (PortableRuntimeV2UniversalRmbRuntimePackage.RuntimeOptInEnabled &&
                isActiveAndEnabled && configured && sourceOwner != null &&
                sourceOwner.HasClimateAssignment)
                TryApplyCurrentCondition();
        }

        public void ConfigureForSource(string archive, DFBlock block)
        {
            sourceArchive = archive;
            sourceBlock = block;
            configured = true;
            sourceOwner = GetComponent<DaggerfallMesh>();
            sourceFilter = GetComponent<MeshFilter>();
            sourceRenderer = GetComponent<MeshRenderer>();

            if (sourceOwner != null && sourceOwner.HasClimateAssignment)
                TryApplyCurrentCondition();
        }

        internal bool BeforeSourceMaterialsChange()
        {
            if (!ReleaseHybrid("stock-source-changing"))
                return false;

            ClearStockTierRejection();
            return true;
        }

        internal void AfterSourceMaterialsChange(bool climateAssigned)
        {
            if (climateAssigned)
                TryApplyCurrentCondition();
            else
                ReleaseHybrid("stock-climate-unavailable");
        }

        internal bool TryPrepareForExteriorDistanceCulling(
            out bool resumeHybrid,
            out string reason)
        {
            resumeHybrid = activeLease != null;
            reason = null;
            if (!resumeHybrid)
                return true;

            tierTarget = GetComponent<PortableRuntimeV2StockCombinedModelsTierTarget>();
            if (tierTarget != null && tierTarget.HasTierOwnership)
            {
                // The qualified tier owner already coordinates this renderer's
                // enable state. Let it remain the authority; the culler will
                // observe that claim and leave the renderer untouched.
                resumeHybrid = false;
                return true;
            }

            if (ReleaseHybrid("exterior-distance-culling"))
                return true;

            resumeHybrid = false;
            reason = LastFallbackReason ?? "hybrid-culling-handoff-release-failed";
            return false;
        }

        internal void ResumeAfterExteriorDistanceCulling(bool resumeHybrid)
        {
            if (!resumeHybrid || !isActiveAndEnabled || !configured ||
                sourceOwner == null || !sourceOwner.HasClimateAssignment)
                return;

            TryApplyCurrentCondition();
        }

        internal void OnStockTierOwnershipReady()
        {
            ClearStockTierRejection();
            if (!isActiveAndEnabled || activeLease != null || !configured ||
                !PortableRuntimeV2UniversalRmbRuntimePackage.RuntimeOptInEnabled ||
                sourceOwner == null || !sourceOwner.HasClimateAssignment)
                return;

            TryApplyCurrentCondition();
        }

        internal void OnStockTierRegistrationRejected(
            PortableRuntimeV2StockCombinedModelsFarFailureReport report)
        {
            tierTarget = GetComponent<PortableRuntimeV2StockCombinedModelsTierTarget>();
            if (stockTierRejectionInspected || tierTarget == null || tierTarget.HasTierOwnership)
                return;

            stockTierRejectionInspected = true;
            stockTierRejection = report;
            if (!isActiveAndEnabled || activeLease != null || !configured ||
                !PortableRuntimeV2UniversalRmbRuntimePackage.RuntimeOptInEnabled ||
                sourceOwner == null || !sourceOwner.HasClimateAssignment)
                return;

            TryApplyCurrentCondition();
        }

        internal PortableRuntimeV2StockCombinedModelsFarFailureReport StockTierRejection
        {
            get { return stockTierRejection; }
        }

        internal bool BeforeStockTierOwnershipRelease()
        {
            return ReleaseHybrid("stock-tier-ownership-releasing");
        }

        /// <summary>
        /// Hands an accepted ownerless Hybrid lease back to the Stock tier
        /// target after the exact Stock FAR rejection has been proven to touch
        /// only catalogued dynamic-window slots. Stock regains the renderer
        /// before the tier owner claims it; the tier owner's ready callback
        /// then reacquires Hybrid under Stock-tier authority.
        /// </summary>
        internal bool TryYieldWindowOnlyFallbackToStockTierOwnership(
            out PortableRuntimeV2StockCombinedModelsFarFailureReport validatedRejection,
            out string reason)
        {
            validatedRejection = stockTierRejection;
            reason = null;
            tierTarget = GetComponent<PortableRuntimeV2StockCombinedModelsTierTarget>();
            if (!stockTierRejectionInspected || activeLease == null || tierTarget == null ||
                tierTarget.HasTierOwnership)
            {
                reason = "stock-tier-window-fallback-owner-not-ready";
                return false;
            }
            if (!TierRejectionIsConfinedToWindowSlots(activeLease.Entry, out reason))
                return false;

            if (!ReleaseHybrid("stock-tier-window-fallback-owner-handoff"))
            {
                if (string.IsNullOrEmpty(reason))
                    reason = LastFallbackReason ?? "stock-tier-window-fallback-release-failed";
                return false;
            }

            return true;
        }

        /// <summary>
        /// Releases an active Hybrid lease only after the Stock tier target has
        /// resolved an exact partial FAR catalog entry and proved that every
        /// FAR rejection is confined to that entry's classified exceptional
        /// slots. This keeps unsupported window/emissive keywords narrow and
        /// does not relax any ordinary material or source-identity gate.
        /// </summary>
        internal bool TryYieldCataloguedPartialFarFallbackToStockTierOwnership(
            PortableRuntimeV2StockCombinedModelsFarFailureReport exactRejection,
            PortableRuntimeV2ExteriorFarPartialLodCatalog.Entry partialEntry,
            out PortableRuntimeV2StockCombinedModelsFarFailureReport validatedRejection,
            out string reason)
        {
            validatedRejection = stockTierRejection;
            reason = null;
            tierTarget = GetComponent<PortableRuntimeV2StockCombinedModelsTierTarget>();
            if (!stockTierRejectionInspected || activeLease == null || activeLease.Entry == null ||
                tierTarget == null || tierTarget.HasTierOwnership)
            {
                reason = "stock-tier-partial-far-owner-not-ready";
                return false;
            }

            if (partialEntry == null ||
                !PortableRuntimeV2StockCombinedModelsTierTarget.IsPartialFarFailureSetAllowed(
                    exactRejection, partialEntry.PartialSlotMask))
            {
                reason = "stock-tier-partial-far-rejection-not-confined-to-catalogued-exception-slots";
                return false;
            }

            PortableRuntimeV2UniversalRmbRuntimeCatalog.Entry hybridEntry = activeLease.Entry;
            if (!string.Equals(hybridEntry.Block, partialEntry.BlockName, StringComparison.OrdinalIgnoreCase) ||
                hybridEntry.Record != partialEntry.BlockRecordIndex ||
                hybridEntry.Position != partialEntry.BlockPosition ||
                hybridEntry.SourceSubmeshCount != partialEntry.SourceSubmeshCount ||
                !string.Equals(hybridEntry.Climate, partialEntry.Climate.ToString(), StringComparison.Ordinal) ||
                !string.Equals(hybridEntry.Season, partialEntry.Season.ToString(), StringComparison.Ordinal) ||
                sourceOwner == null || sourceOwner.Climate != partialEntry.Climate ||
                sourceOwner.Season != partialEntry.Season || sourceOwner.WindowStyle != partialEntry.WindowStyle)
            {
                reason = "stock-tier-partial-far-source-condition-does-not-match-active-hybrid-lease";
                return false;
            }

            if (!PortableRuntimeV2StockCombinedModelsTierTarget.IsPartialFarFailureSetAllowed(
                    stockTierRejection, partialEntry.PartialSlotMask) ||
                stockTierRejection.Primary != exactRejection.Primary ||
                stockTierRejection.SlotIndex != exactRejection.SlotIndex ||
                (stockTierRejection.ReasonMask & ~exactRejection.ReasonMask) != 0 ||
                (stockTierRejection.FailureSlotMask & ~exactRejection.FailureSlotMask) != 0 ||
                stockTierRejection.MeshFailure != exactRejection.MeshFailure)
            {
                reason = "stock-tier-partial-far-rejection-is-stale-or-does-not-match-current-probe";
                return false;
            }

            validatedRejection = exactRejection;
            if (!ReleaseHybrid("stock-tier-catalogued-partial-far-handoff"))
            {
                if (string.IsNullOrEmpty(reason))
                    reason = LastFallbackReason ?? "stock-tier-partial-far-release-failed";
                return false;
            }

            return true;
        }

        internal bool BeforeStockTierPresentationChange(PortableRuntimeV2ScreenSpaceTier tier)
        {
            if (tier != PortableRuntimeV2ScreenSpaceTier.Far)
                return true;

            return ReleaseHybrid("stock-tier-far-presentation");
        }

        internal bool BeforeStockTierVisibilitySuppression(bool suppressed)
        {
            if (!suppressed)
                return true;

            return ReleaseHybrid("stock-tier-visibility-suppression");
        }

        internal bool AfterStockTierPresentationChange(
            PortableRuntimeV2ScreenSpaceTier tier,
            bool visibilitySuppressed)
        {
            if (visibilitySuppressed || tier == PortableRuntimeV2ScreenSpaceTier.Far)
                return true;
            if (!isActiveAndEnabled || !configured ||
                !PortableRuntimeV2UniversalRmbRuntimePackage.RuntimeOptInEnabled ||
                sourceOwner == null || !sourceOwner.HasClimateAssignment)
                return true;

            if (activeLease == null)
                TryApplyCurrentCondition();

            return activeLease == null || TryApplyStaticMeshForTier(tier);
        }

        private void OnRuntimeOptInChanged(bool enabled)
        {
            if (enabled)
            {
                if (configured && sourceOwner != null && sourceOwner.HasClimateAssignment)
                {
                    tierTarget = GetComponent<PortableRuntimeV2StockCombinedModelsTierTarget>();
                    if (!stockTierRejectionInspected && tierTarget != null &&
                        !tierTarget.HasTierOwnership &&
                        tierTarget.LastFarFailure.Primary != PortableRuntimeV2StockCombinedModelsFarFailureReason.None)
                    {
                        PortableRuntimeV2StockCombinedModelsFarFailureReport report;
                        tierTarget.TryInspectTierEligibilityForHybridFallback(out report);
                        OnStockTierRegistrationRejected(report);
                    }
                    TryApplyCurrentCondition();
                }
            }
            else
            {
                deferredOptOutRelease = !ReleaseHybrid("runtime-opt-in-disabled");
            }
        }

private void TryApplyCurrentCondition(bool allowEditModeValidation = false)
        {
            if (activeLease != null && !ReleaseHybrid("runtime-condition-refresh"))
                return;

            if (!PortableRuntimeV2UniversalRmbRuntimePackage.RuntimeOptInEnabled)
            {
                Fail("runtime-opt-in-disabled");
                return;
            }
            if (!Application.isPlaying && !allowEditModeValidation)
            {
                Fail("runtime-selection-requires-play-mode");
                return;
            }
            if (!configured || sourceBlock.Type != DFBlock.BlockTypes.Rmb ||
                sourceBlock.Index < 0 || sourceBlock.Position < 0 ||
                string.IsNullOrEmpty(sourceBlock.Name) || string.IsNullOrEmpty(sourceArchive))
            {
                Fail("live-source-identity-unavailable");
                return;
            }
            if (sourceOwner == null || !sourceOwner.HasClimateAssignment)
            {
                Fail("live-climate-assignment-unavailable");
                return;
            }
            if (!ValidatePresentationBoundary(out string boundaryError))
            {
                Fail(boundaryError);
                return;
            }

            Mesh sourceMesh = sourceFilter.sharedMesh;
            Material[] materials = sourceRenderer.sharedMaterials;
            if (atlasTarget != null && atlasTarget.IsExteriorSource &&
                !atlasTarget.TryGetStockPresentation(out sourceMesh, out materials))
            {
                Fail("atlas-stock-presentation-unavailable");
                return;
            }

            int[] textureKeys = sourceOwner.GetDefaultTextures();
            if (sourceMesh == null || materials == null || textureKeys == null ||
                sourceMesh.subMeshCount != materials.Length || materials.Length != textureKeys.Length)
            {
                Fail("live-source-mesh-material-key-mismatch");
                return;
            }

            PortableRuntimeV2UniversalRmbRuntimePackage.Lease lease;
            string reason;
            if (!PortableRuntimeV2UniversalRmbRuntimePackage.TryAcquireForSource(
                    sourceBlock,
                    sourceArchive,
                    sourceMesh,
                    textureKeys,
                    sourceOwner.Climate,
                    sourceOwner.Season,
                    out lease,
                    out reason))
            {
                Fail(reason ?? "exact-condition-not-accepted");
                return;
            }

            if (atlasTarget != null && atlasTarget.IsExteriorSource)
            {
                if (!atlasTarget.TryBeginHybridRuntimePresentationLease(
                        out Mesh yieldedMesh,
                        out Material[] yieldedMaterials) ||
                    !ReferenceEquals(yieldedMesh, sourceMesh) ||
                    !MaterialArraysEqual(yieldedMaterials, materials))
                {
                    atlasTarget.TryEndHybridRuntimePresentationLease();
                    lease.Dispose();
                    Fail("atlas-stock-presentation-handoff-mismatch");
                    return;
                }

                atlasPresentationLeaseActive = true;
            }

            if (!TryCommitLease(lease, out reason))
            {
                bool atlasEnded = EndAtlasPresentationLease();
                if (lease != null)
                    lease.Dispose();
                if (!atlasEnded)
                {
                    Fail("atlas-stock-presentation-restore-failed-after-transaction-rejection");
                    return;
                }
                Fail(reason ?? "renderer-transaction-rejected");
                return;
            }

            LastFallbackReason = null;
        }

        private bool ValidatePresentationBoundary(out string reason)
        {
            reason = null;
            sourceOwner = GetComponent<DaggerfallMesh>();
            sourceFilter = GetComponent<MeshFilter>();
            sourceRenderer = GetComponent<MeshRenderer>();

            if (!string.Equals(gameObject.name, "CombinedModels", StringComparison.Ordinal) ||
                sourceOwner == null || sourceFilter == null || sourceRenderer == null ||
                GetComponents<MeshRenderer>().Length != 1)
            {
                reason = "not-a-single-stock-combined-models-boundary";
                return false;
            }
            if (!gameObject.activeInHierarchy || !sourceRenderer.enabled ||
                sourceFilter.sharedMesh == null || sourceRenderer.sharedMaterials == null)
            {
                reason = "stock-presentation-not-live";
                return false;
            }
            if (sourceRenderer.HasPropertyBlock() || sourceRenderer.isPartOfStaticBatch)
            {
                reason = "stock-renderer-has-unqualified-per-renderer-or-static-batch-state";
                return false;
            }
            atlasTarget = GetComponent<PortableRuntimeV2CombinedModelsAtlasTarget>();
            if (atlasTarget != null && !atlasTarget.IsExteriorSource)
            {
                reason = "non-exterior-atlas-target-is-not-supported";
                return false;
            }

            tierTarget = GetComponent<PortableRuntimeV2StockCombinedModelsTierTarget>();
            bool tierOwnsPresentation = tierTarget != null && tierTarget.HasTierOwnership;
            if (tierTarget != null && !tierOwnsPresentation)
            {
                ulong windowCompatibleReasonMask =
                    (1UL << (int)PortableRuntimeV2StockCombinedModelsFarFailureReason.DynamicWindow) |
                    (1UL << (int)PortableRuntimeV2StockCombinedModelsFarFailureReason.Emission);
                if (!stockTierRejectionInspected)
                {
                    reason = "stock-tier-owner-not-ready";
                    return false;
                }
                if (atlasTarget == null || !atlasTarget.IsExteriorSource)
                {
                    reason = "stock-tier-atlas-handoff-unavailable";
                    return false;
                }
                if (stockTierRejection.SlotIndex < 0 || stockTierRejection.SlotIndex >= 63 ||
                    stockTierRejection.FailureSlotMask == 0 ||
                    !HasWindowCompatibleStockTierRejectionReasons(
                        stockTierRejection, windowCompatibleReasonMask))
                {
                    reason = "stock-tier-rejection-not-window-only";
                    return false;
                }
            }

            PortableRuntimeV2ExteriorRendererAuthorityKind authorityKind =
                PortableRuntimeV2ExteriorRendererAuthorityRegistry.GetAuthorityKind(sourceRenderer);
            if (tierOwnsPresentation)
            {
                if (atlasTarget == null || !atlasTarget.IsExteriorSource ||
                    authorityKind != PortableRuntimeV2ExteriorRendererAuthorityKind.StockTierPresentation)
                {
                    reason = "stock-tier-atlas-handoff-unavailable";
                    return false;
                }
            }
            else if (authorityKind != PortableRuntimeV2ExteriorRendererAuthorityKind.None)
            {
                reason = "stock-renderer-already-has-registered-authority";
                return false;
            }

            if (GetComponent<PortableRuntimeV2StaticGeometryVisibilityTarget>() != null)
            {
                reason = "static-visibility-target-retains-renderer-authority";
                return false;
            }

            return true;
        }

        private bool TryCommitLease(
            PortableRuntimeV2UniversalRmbRuntimePackage.Lease lease,
            out string reason)
        {
            reason = null;
            if (lease == null || lease.Entry == null || lease.StaticMesh == null ||
                lease.StockWindowMesh == null || lease.SharedStaticMaterial == null ||
                !ValidatePresentationBoundary(out reason))
            {
                if (string.IsNullOrEmpty(reason))
                    reason = "candidate-lease-or-stock-renderer-missing";
                return false;
            }

            if (atlasTarget != null && atlasTarget.IsExteriorSource &&
                !atlasPresentationLeaseActive)
            {
                reason = "atlas-runtime-presentation-lease-not-held";
                return false;
            }

            if (tierTarget != null && !tierTarget.HasTierOwnership &&
                !TierRejectionIsConfinedToWindowSlots(lease.Entry, out reason))
                return false;

            Material[] originalMaterials = sourceRenderer.sharedMaterials;
            if (!lease.TryBuildStockWindowMaterials(originalMaterials, out Material[] windowMaterials))
            {
                reason = "stock-window-material-relay-mismatch";
                return false;
            }
            if (lease.Entry.DynamicWindowSourceSlots == null ||
                lease.StockWindowMesh.subMeshCount != lease.Entry.DynamicWindowSourceSlots.Length ||
                windowMaterials.Length != lease.Entry.DynamicWindowSourceSlots.Length)
            {
                reason = "stock-window-mesh-slot-mismatch";
                return false;
            }

            Mesh originalMesh = sourceFilter.sharedMesh;
            bool originalEnabled = sourceRenderer.enabled;
            bool hasDynamicWindows = windowMaterials.Length > 0;
            GameObject stagedWindows = null;
            MeshFilter stagedFilter = null;
            MeshRenderer stagedRenderer = null;
            int candidateOwnerId = 0;
            bool authorityClaimed = false;
            bool sourceMutated = false;
            bool committed = false;
            bool useTierAuthority = tierTarget != null && tierTarget.HasTierOwnership;

            try
            {
                if (hasDynamicWindows)
                {
                    stagedWindows = new GameObject("PortableRuntimeV2 Universal RMB Dynamic Windows");
                    stagedWindows.layer = gameObject.layer;
                    stagedWindows.SetActive(false);
                    stagedWindows.transform.SetParent(transform, false);
                    stagedWindows.transform.localPosition = Vector3.zero;
                    stagedWindows.transform.localRotation = Quaternion.identity;
                    stagedWindows.transform.localScale = Vector3.one;
                    stagedFilter = stagedWindows.AddComponent<MeshFilter>();
                    stagedRenderer = stagedWindows.AddComponent<MeshRenderer>();
                    stagedFilter.sharedMesh = lease.StockWindowMesh;
                    stagedRenderer.sharedMaterials = windowMaterials;
                    CopyRendererState(sourceRenderer, stagedRenderer);
                }

                if (atlasPresentationLeaseActive &&
                    (atlasTarget == null || !atlasTarget.TrySetHybridRuntimePresentation(
                        lease.StaticMesh,
                        lease.SharedStaticMaterial)))
                {
                    reason = "atlas-hybrid-presentation-claim-failed";
                    return false;
                }

                if (!useTierAuthority)
                {
                    candidateOwnerId = PortableRuntimeV2ExteriorRendererAuthorityRegistry.CreateOwnerId();
                    if (!PortableRuntimeV2ExteriorRendererAuthorityRegistry.TryClaimVisualAuthority(
                            sourceRenderer,
                            candidateOwnerId,
                            PortableRuntimeV2ExteriorRendererAuthorityKind.PartialV2))
                    {
                        reason = "stock-renderer-authority-claim-failed";
                        return false;
                    }
                    authorityClaimed = true;
                }

                sourceMutated = true;
                sourceFilter.sharedMesh = lease.StaticMesh;
                sourceRenderer.sharedMaterials = new[] { lease.SharedStaticMaterial };
                if (stagedWindows != null)
                    stagedWindows.SetActive(true);

                bool ownsExpectedAuthority = useTierAuthority
                    ? tierTarget != null && tierTarget.HasTierOwnership &&
                        PortableRuntimeV2ExteriorRendererAuthorityRegistry.GetAuthorityKind(sourceRenderer) ==
                            PortableRuntimeV2ExteriorRendererAuthorityKind.StockTierPresentation
                    : PortableRuntimeV2ExteriorRendererAuthorityRegistry.IsOwner(
                        sourceRenderer,
                        candidateOwnerId,
                        PortableRuntimeV2ExteriorRendererAuthorityKind.PartialV2);

                bool windowPresentationValid = hasDynamicWindows
                    ? stagedFilter != null && stagedRenderer != null &&
                        stagedFilter.sharedMesh == lease.StockWindowMesh &&
                        stagedRenderer.sharedMaterials.Length == windowMaterials.Length &&
                        stagedWindows.activeInHierarchy && stagedRenderer.enabled == originalEnabled
                    : stagedWindows == null && stagedFilter == null && stagedRenderer == null;
                if (sourceFilter.sharedMesh != lease.StaticMesh ||
                    sourceRenderer.sharedMaterials.Length != 1 ||
                    sourceRenderer.sharedMaterials[0] != lease.SharedStaticMaterial ||
                    !windowPresentationValid ||
                    !ownsExpectedAuthority)
                {
                    reason = "renderer-transaction-postcondition-failed";
                    return false;
                }

                stockMesh = originalMesh;
                stockMaterials = (Material[])originalMaterials.Clone();
                stockRendererEnabled = originalEnabled;
                windowsObject = stagedWindows;
                windowsFilter = stagedFilter;
                windowsRenderer = stagedRenderer;
                activeLease = lease;
                activeTierStaticMesh = lease.StaticMesh;
                authorityOwnerId = candidateOwnerId;
                sourceRendererInstanceId = sourceRenderer.GetInstanceID();
                hybridUsesStockTierAuthority = useTierAuthority;
                committed = true;
                return true;
            }
            catch (Exception)
            {
                reason = "renderer-transaction-exception";
                return false;
            }
            finally
            {
                if (!committed)
                {
                    if (sourceMutated && sourceFilter != null && sourceRenderer != null)
                    {
                        sourceFilter.sharedMesh = originalMesh;
                        sourceRenderer.sharedMaterials = originalMaterials;
                        if (!useTierAuthority)
                            sourceRenderer.enabled = originalEnabled;
                    }
                    DestroyWindowsObject(stagedWindows, stagedFilter, stagedRenderer);
                    if (authorityClaimed)
                        PortableRuntimeV2ExteriorRendererAuthorityRegistry.ReleaseVisualAuthority(
                            sourceRenderer,
                            candidateOwnerId,
                            PortableRuntimeV2ExteriorRendererAuthorityKind.PartialV2);
                }
            }
        }

        private bool TierRejectionIsConfinedToWindowSlots(
            PortableRuntimeV2UniversalRmbRuntimeCatalog.Entry entry,
            out string reason)
        {
            reason = null;
            ulong windowCompatibleReasonMask =
                (1UL << (int)PortableRuntimeV2StockCombinedModelsFarFailureReason.DynamicWindow) |
                (1UL << (int)PortableRuntimeV2StockCombinedModelsFarFailureReason.Emission);
            if (!stockTierRejectionInspected || entry == null ||
                entry.DynamicWindowSourceSlots == null || entry.DynamicWindowSourceSlots.Length == 0 ||
                stockTierRejection.SlotIndex < 0 || stockTierRejection.SlotIndex >= 63 ||
                !HasWindowCompatibleStockTierRejectionReasons(
                    stockTierRejection, windowCompatibleReasonMask))
            {
                reason = "stock-tier-rejection-not-window-only";
                return false;
            }

            ulong windowSlotMask = 0;
            for (int i = 0; i < entry.DynamicWindowSourceSlots.Length; i++)
            {
                int slot = entry.DynamicWindowSourceSlots[i];
                if (slot < 0 || slot >= 63)
                {
                    reason = "stock-tier-window-slot-mask-out-of-range";
                    return false;
                }
                windowSlotMask |= 1UL << slot;
            }

            ulong primarySlotBit = 1UL << stockTierRejection.SlotIndex;
            if ((stockTierRejection.FailureSlotMask & ~windowSlotMask) != 0 ||
                (stockTierRejection.FailureSlotMask & primarySlotBit) == 0 ||
                (windowSlotMask & (1UL << stockTierRejection.SlotIndex)) == 0)
            {
                reason = "stock-tier-rejection-is-not-fully-confined-to-preserved-window-slots";
                return false;
            }

            // The Hybrid lease keeps the exact Stock window mesh and materials
            // on its companion renderer, including their emissive state.
            return true;
        }

        private static bool HasWindowCompatibleStockTierRejectionReasons(
            PortableRuntimeV2StockCombinedModelsFarFailureReport rejection,
            ulong windowCompatibleReasonMask)
        {
            int primaryReason = (int)rejection.Primary;
            if (primaryReason <= 0 || primaryReason >= 64)
                return false;

            ulong primaryReasonBit = 1UL << primaryReason;
            return (primaryReasonBit & windowCompatibleReasonMask) != 0 &&
                   (rejection.ReasonMask & primaryReasonBit) != 0 &&
                   (rejection.ReasonMask & windowCompatibleReasonMask) != 0 &&
                   (rejection.ReasonMask & ~windowCompatibleReasonMask) == 0;
        }

        private bool TryApplyStaticMeshForTier(PortableRuntimeV2ScreenSpaceTier tier)
        {
            if (activeLease == null || activeLease.Entry == null || activeTierStaticMesh == null ||
                sourceFilter == null || sourceRenderer == null)
                return true;

            Mesh selectedMesh = activeLease.StaticMesh;
            lastMidTierFallbackReason = null;
            if (tier == PortableRuntimeV2ScreenSpaceTier.Mid)
            {
                string midCatalogResourcePath;
                if (!PortableRuntimeV2UniversalRmbMidLodCatalog.TryGetCandidatePaths(
                    activeLease.Entry, out _, out _, out midCatalogResourcePath))
                {
                    selectedMesh = null;
                    lastMidTierFallbackReason = "mid-source-identity-cannot-form-resource-path";
                }
                else
                {
                    PortableRuntimeV2UniversalRmbMidLodCatalog midCatalog =
                        Resources.Load<PortableRuntimeV2UniversalRmbMidLodCatalog>(midCatalogResourcePath);
                    selectedMesh = SelectMidMeshOrNullOnMismatch(
                        activeLease.Entry, activeLease.StaticMesh, midCatalog,
                        out lastMidTierFallbackReason);
                }
            }

            if (selectedMesh == null)
            {
                if (tier != PortableRuntimeV2ScreenSpaceTier.Mid)
                {
                    Fail("selected-hybrid-tier-mesh-unavailable");
                    return false;
                }

                string midFailure = lastMidTierFallbackReason ?? "mid-candidate-unavailable";
                return FallbackToStockForMid(midFailure);
            }

            if (selectedMesh == activeTierStaticMesh)
                return true;

            if (sourceFilter.sharedMesh != activeTierStaticMesh)
            {
                Fail("renderer-presentation-changed-before-mid-tier-mesh-switch");
                return false;
            }
            Material[] currentMaterials = sourceRenderer.sharedMaterials;
            if (currentMaterials == null || currentMaterials.Length != 1 ||
                currentMaterials[0] != activeLease.SharedStaticMaterial)
            {
                Fail("renderer-material-changed-before-mid-tier-mesh-switch");
                return false;
            }

            PortableRuntimeV2ExteriorRendererAuthorityKind authority =
                PortableRuntimeV2ExteriorRendererAuthorityRegistry.GetAuthorityKind(sourceRenderer);
            bool authorityOwned = hybridUsesStockTierAuthority
                ? tierTarget != null && tierTarget.HasTierOwnership &&
                    authority == PortableRuntimeV2ExteriorRendererAuthorityKind.StockTierPresentation
                : authorityOwnerId > 0 && PortableRuntimeV2ExteriorRendererAuthorityRegistry.IsOwner(
                    sourceRenderer, authorityOwnerId, PortableRuntimeV2ExteriorRendererAuthorityKind.PartialV2);
            if (!authorityOwned)
            {
                Fail("renderer-authority-changed-before-mid-tier-mesh-switch");
                return false;
            }

            bool switched;
            if (atlasPresentationLeaseActive && atlasTarget != null)
            {
                switched = atlasTarget.TrySwapHybridRuntimeMesh(
                    activeTierStaticMesh, selectedMesh, activeLease.SharedStaticMaterial);
            }
            else
            {
                sourceFilter.sharedMesh = selectedMesh;
                switched = sourceFilter.sharedMesh == selectedMesh;
            }

            if (!switched)
            {
                Fail("atlas-hybrid-mesh-swap-rejected");
                return false;
            }

            activeTierStaticMesh = selectedMesh;
            return true;
        }

        private bool FallbackToStockForMid(string failureReason)
        {
            string reason = string.IsNullOrEmpty(failureReason)
                ? "mid-candidate-rejected"
                : failureReason;
            if (!ReleaseHybrid("mid-candidate-stock-fallback"))
                return false;

            // The stock tier owner already selected its source presentation.
            // Releasing the Hybrid lease restores that exact mesh/material
            // sequence and retires dynamic companions before this tier change
            // is acknowledged.
            lastMidTierFallbackReason = reason;
            LastFallbackReason = "mid-tier-stock-fallback:" + reason;
            return true;
        }

        private static Mesh SelectMidMeshOrNullOnMismatch(
            PortableRuntimeV2UniversalRmbRuntimeCatalog.Entry entry,
            Mesh acceptedHybridMesh,
            PortableRuntimeV2UniversalRmbMidLodCatalog midCatalog,
            out string fallbackReason)
        {
            fallbackReason = null;
            if (acceptedHybridMesh == null)
            {
                fallbackReason = "accepted-hybrid-mesh-unavailable";
                return null;
            }
            if (midCatalog == null)
            {
                fallbackReason = "mid-catalog-unavailable";
                return null;
            }

            Mesh midMesh;
            string midFailure;
            if (midCatalog.TryGetMidMesh(entry, acceptedHybridMesh, out midMesh, out midFailure))
                return midMesh;

            fallbackReason = midFailure ?? "mid-candidate-rejected";
            return null;
        }

        private bool ReleaseHybrid(string cause)
        {
            if (activeLease == null)
            {
                bool atlasEnded = EndAtlasPresentationLease();
                if (atlasEnded)
                    deferredOptOutRelease = false;
                return atlasEnded;
            }

            PortableRuntimeV2ExteriorRendererAuthorityKind authority = sourceRenderer == null
                ? PortableRuntimeV2ExteriorRendererAuthorityKind.None
                : PortableRuntimeV2ExteriorRendererAuthorityRegistry.GetAuthorityKind(sourceRenderer);
            bool ownsAuthority = sourceRenderer != null && authorityOwnerId > 0 &&
                PortableRuntimeV2ExteriorRendererAuthorityRegistry.IsOwner(
                    sourceRenderer,
                    authorityOwnerId,
                    PortableRuntimeV2ExteriorRendererAuthorityKind.PartialV2);
            bool tierAuthorityStillOwned = hybridUsesStockTierAuthority &&
                sourceRenderer != null && tierTarget != null && tierTarget.HasTierOwnership &&
                authority == PortableRuntimeV2ExteriorRendererAuthorityKind.StockTierPresentation;
            bool tierAuthorityYielded = hybridUsesStockTierAuthority && sourceRenderer != null &&
                authority == PortableRuntimeV2ExteriorRendererAuthorityKind.None &&
                (tierTarget == null || !tierTarget.HasTierOwnership);
            if (sourceRenderer != null && hybridUsesStockTierAuthority &&
                !tierAuthorityStillOwned && !tierAuthorityYielded)
            {
                Fail("renderer-authority-changed-before-" + cause);
                return false;
            }
            if (sourceRenderer != null && !hybridUsesStockTierAuthority &&
                authority != PortableRuntimeV2ExteriorRendererAuthorityKind.None && !ownsAuthority)
            {
                Fail("renderer-authority-changed-before-" + cause);
                return false;
            }

            Material[] currentMaterials = sourceRenderer == null ? null : sourceRenderer.sharedMaterials;
            bool stillOwnsStaticPresentation = sourceFilter == null || sourceFilter.sharedMesh == activeTierStaticMesh;
            bool presentationAlreadyStock = false;
            if (sourceRenderer != null)
            {
                stillOwnsStaticPresentation &= currentMaterials != null && currentMaterials.Length == 1 &&
                    currentMaterials[0] == activeLease.SharedStaticMaterial;
                presentationAlreadyStock = sourceFilter != null && sourceFilter.sharedMesh == stockMesh &&
                    MaterialArraysEqual(currentMaterials, stockMaterials);
            }
            if (sourceRenderer != null && !stillOwnsStaticPresentation && !presentationAlreadyStock)
            {
                Fail("renderer-presentation-changed-before-" + cause);
                return false;
            }

            bool restoredStockPresentation = false;
            if (sourceFilter != null && sourceRenderer != null && !presentationAlreadyStock)
            {
                sourceFilter.sharedMesh = stockMesh;
                sourceRenderer.sharedMaterials = stockMaterials;
                if (!hybridUsesStockTierAuthority)
                    sourceRenderer.enabled = stockRendererEnabled;
                restoredStockPresentation = true;
            }

            if (atlasPresentationLeaseActive && atlasTarget != null &&
                !atlasTarget.TryEndHybridRuntimePresentationLease())
            {
                // Keep the package and windows lease live if Atlas cannot
                // verify the yielded stock boundary after our restoration.
                if (restoredStockPresentation && sourceFilter != null && sourceRenderer != null)
                {
                    bool canReassertHybrid = !atlasPresentationLeaseActive || atlasTarget == null ||
                        atlasTarget.TrySetHybridRuntimePresentation(activeTierStaticMesh, activeLease.SharedStaticMaterial);
                    if (canReassertHybrid)
                    {
                        sourceFilter.sharedMesh = activeTierStaticMesh;
                        sourceRenderer.sharedMaterials = new[] { activeLease.SharedStaticMaterial };
                        if (!hybridUsesStockTierAuthority)
                            sourceRenderer.enabled = stockRendererEnabled;
                    }
                }
                Fail("atlas-stock-presentation-restore-failed-before-" + cause);
                return false;
            }

            DestroyWindowsObject(windowsObject, windowsFilter, windowsRenderer);
            if (!hybridUsesStockTierAuthority && authorityOwnerId > 0)
            {
                if (sourceRenderer != null)
                    PortableRuntimeV2ExteriorRendererAuthorityRegistry.ReleaseVisualAuthority(
                        sourceRenderer,
                        authorityOwnerId,
                        PortableRuntimeV2ExteriorRendererAuthorityKind.PartialV2);
                else
                    PortableRuntimeV2ExteriorRendererAuthorityRegistry.ReleaseVisualAuthority(
                        sourceRendererInstanceId,
                        authorityOwnerId,
                        PortableRuntimeV2ExteriorRendererAuthorityKind.PartialV2);
            }

            PortableRuntimeV2UniversalRmbRuntimePackage.Lease oldLease = activeLease;
            activeLease = null;
            activeTierStaticMesh = null;
            lastMidTierFallbackReason = null;
            stockMesh = null;
            stockMaterials = null;
            windowsObject = null;
            windowsFilter = null;
            windowsRenderer = null;
            authorityOwnerId = 0;
            sourceRendererInstanceId = 0;
            atlasPresentationLeaseActive = false;
            hybridUsesStockTierAuthority = false;
            oldLease.Dispose();
            deferredOptOutRelease = false;
            LastFallbackReason = null;
            return true;
        }

        private bool EndAtlasPresentationLease()
        {
            if (!atlasPresentationLeaseActive)
                return true;

            if (atlasTarget == null)
            {
                atlasPresentationLeaseActive = false;
                return true;
            }

            if (!atlasTarget.TryEndHybridRuntimePresentationLease())
                return false;

            atlasPresentationLeaseActive = false;
            return true;
        }

        private static bool MaterialArraysEqual(Material[] first, Material[] second)
        {
            if (first == null || second == null || first.Length != second.Length)
                return false;

            for (int i = 0; i < first.Length; i++)
                if (!ReferenceEquals(first[i], second[i]))
                    return false;

            return true;
        }

        private void DestroyWindowsObject(
            GameObject root,
            MeshFilter filter,
            MeshRenderer renderer)
        {
            if (root == null)
                return;
            if (renderer != null)
            {
                renderer.enabled = false;
                renderer.sharedMaterials = Array.Empty<Material>();
            }
            if (filter != null)
                filter.sharedMesh = null;
            root.SetActive(false);
            if (Application.isPlaying)
                Destroy(root);
            else
                DestroyImmediate(root);
        }

        private static void CopyRendererState(MeshRenderer source, MeshRenderer target)
        {
            target.shadowCastingMode = source.shadowCastingMode;
            target.receiveShadows = source.receiveShadows;
            target.lightProbeUsage = source.lightProbeUsage;
            target.reflectionProbeUsage = source.reflectionProbeUsage;
            target.probeAnchor = source.probeAnchor;
            target.lightmapIndex = source.lightmapIndex;
            target.realtimeLightmapIndex = source.realtimeLightmapIndex;
            target.lightmapScaleOffset = source.lightmapScaleOffset;
            target.realtimeLightmapScaleOffset = source.realtimeLightmapScaleOffset;
            target.sortingLayerID = source.sortingLayerID;
            target.sortingOrder = source.sortingOrder;
            target.motionVectorGenerationMode = source.motionVectorGenerationMode;
            target.allowOcclusionWhenDynamic = source.allowOcclusionWhenDynamic;
            target.enabled = source.enabled;
        }

        private void Fail(string reason)
        {
            LastFallbackReason = string.IsNullOrEmpty(reason) ? "candidate-rejected" : reason;
        }

        private void ClearStockTierRejection()
        {
            stockTierRejectionInspected = false;
            stockTierRejection = default(PortableRuntimeV2StockCombinedModelsFarFailureReport);
            stockTierRejection.SlotIndex = -1;
        }

        private void Unsubscribe()
        {
            if (!subscribed)
                return;
            PortableRuntimeV2UniversalRmbRuntimePackage.RuntimeOptInChanged -= OnRuntimeOptInChanged;
            subscribed = false;
        }

        private void Subscribe()
        {
            if (subscribed)
                return;
            PortableRuntimeV2UniversalRmbRuntimePackage.RuntimeOptInChanged += OnRuntimeOptInChanged;
            subscribed = true;
        }

#if UNITY_EDITOR
        /// <summary>
        /// Focused EditMode seam for renderer rollback and window-material
        /// ownership. It consumes the lease only when the transaction passes.
        /// </summary>
        public bool TryApplyLeaseForEditorValidation(
            PortableRuntimeV2UniversalRmbRuntimePackage.Lease lease,
            out string reason)
        {
            Subscribe();
            if (!PortableRuntimeV2UniversalRmbRuntimePackage.RuntimeOptInEnabled)
            {
                reason = "runtime-opt-in-disabled";
                if (lease != null)
                    lease.Dispose();
                return false;
            }

            if (!TryCommitLease(lease, out reason))
            {
                if (lease != null)
                    lease.Dispose();
                Fail(reason);
                return false;
            }

            LastFallbackReason = null;
            return true;
        }

        public void EndEditorValidation()
        {
            Unsubscribe();
            ReleaseHybrid("editor-validation-ended");
        }
#endif
    
#if UNITY_EDITOR
        /// <summary>
        /// Invokes the same exact-source selector and renderer transaction for
        /// EditMode validation. Only the Play Mode guard is skipped; runtime
        /// opt-in, source identity, climate, dependencies, fallback, and
        /// renderer authority checks remain unchanged.
        /// </summary>
        public bool TryApplyCurrentConditionForEditorValidation(out string reason)
        {
            if (Application.isPlaying)
            {
                reason = "editor-validation-requires-edit-mode";
                return false;
            }

            if (!configured)
            {
                reason = "live-source-identity-unavailable";
                Fail(reason);
                return false;
            }

            TryApplyCurrentCondition(true);
            reason = LastFallbackReason;
            return activeLease != null;
        }
#endif
}

    [AddComponentMenu("")]
    internal sealed class PortableRuntimeV2UniversalRmbRuntimeReleasePump : MonoBehaviour
    {
        private void Update()
        {
            PortableRuntimeV2UniversalRmbRuntimeTarget.RetryPendingDeferredReleases();
        }
    }
}
