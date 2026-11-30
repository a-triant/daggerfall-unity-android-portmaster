#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using DaggerfallWorkshop.PortableRuntimeV2;
using UnityEditor;
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2.Editor
{
    /// <summary>
    /// Guarded future live qualification bridge for the D-R5A production
    /// visible owner. These commands are intentionally separate from the
    /// existing D-R4B isolated preview and are not automatic gameplay hooks.
    /// </summary>
    [InitializeOnLoad]
    public static class PortableRuntimeV2StageDR5AEditorBridge
    {
        private static PortableRuntimeV2ExteriorVisibleAuthorityManager visibleAuthority;

        static PortableRuntimeV2StageDR5AEditorBridge()
        {
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
            AssemblyReloadEvents.beforeAssemblyReload += OnBeforeAssemblyReload;
            EditorApplication.quitting += OnQuitting;
        }

        public static PortableRuntimeV2ExteriorVisibleAuthorityManager CurrentVisibleAuthority
        {
            get { return visibleAuthority; }
        }

        [MenuItem("Portable Runtime V2/Stage D-R5A/Validate Current Full30 Visible Authority Target")]
        public static void ValidateCurrentFull30VisibleAuthorityTarget()
        {
            string error;
            PortableRuntimeV2ExteriorVisualContentToken token;
            if (!TryValidateCurrent(out token, out error))
                Debug.LogError("D-R5A visible authority target validation failed closed: " + error);
            else
                Debug.Log("D-R5A visible authority target validation passed for token " + token.GenerationToken.WorldGenerationId + "/" + token.GenerationToken.VisibilityRevision + ".");
        }

        /// <summary>
        /// Shared, allocation-free D-R5A validation body. The normal menu
        /// wrapper and the stopped-testable B1 qualification bridge both call
        /// this exact implementation; no second validator is introduced.
        /// </summary>
        public static bool TryValidateCurrent(
            out PortableRuntimeV2ExteriorVisualContentToken token,
            out string error)
        {
            if (!TryGuardCurrentTarget(out token, out error))
                return false;
            return PortableRuntimeV2StageDR4BEditorHarness.TryValidateCurrentTarget(out error);
        }

        [MenuItem("Portable Runtime V2/Stage D-R5A/Prepare Current Full30 Visible Set")]
        public static void PrepareCurrentFull30VisibleSet()
        {
            string error;
            if (!TryPrepareCurrent(out error))
                Debug.LogError("D-R5A Full30 visible preparation failed closed: " + error);
            else
                Debug.Log("D-R5A Full30 visible set prepared disabled; Legacy remains authoritative.");
        }

        [MenuItem("Portable Runtime V2/Stage D-R5A/Transfer Full30 Visual Authority to V2")]
        public static void TransferFull30VisualAuthorityToV2()
        {
            string error;
            PortableRuntimeV2ExteriorVisualContentToken token;
            if (!TryGuardCurrentTarget(out token, out error) || visibleAuthority == null ||
                !visibleAuthority.TryCommitToV2(token, out error))
                Debug.LogError("D-R5A Full30 authority transfer failed closed: " + error);
            else
                Debug.Log("D-R5A Full30 visual authority is now V2; commit was bounded and synchronous.");
        }

        [MenuItem("Portable Runtime V2/Stage D-R5A/Inspect Full30 Visible Authority")]
        public static void InspectFull30VisibleAuthority()
        {
            string error;
            PortableRuntimeV2ExteriorVisualContentToken token;
            if (!TryGuardCurrentTarget(out token, out error))
            {
                Debug.LogError("D-R5A visible authority inspection is guarded: " + error);
                return;
            }
            Debug.Log(string.Format(
                CultureInfo.InvariantCulture,
                "D-R5A visible authority: state={0} visualAuthority={1} renderers={2} token={3}/{4}/{5}",
                visibleAuthority == null ? PortableRuntimeV2ExteriorVisibleAuthorityState.Legacy : visibleAuthority.State,
                visibleAuthority == null ? PortableRuntimeV2ExteriorVisibleAuthorityState.Legacy : visibleAuthority.VisualAuthority,
                visibleAuthority == null ? 0 : visibleAuthority.VisibleRendererCount,
                token.GenerationToken.WorldGenerationId,
                token.GenerationToken.VisibilityRevision,
                token.ContentRevision));
        }

        [MenuItem("Portable Runtime V2/Stage D-R5A/Restore Full30 Visual Authority to Legacy")]
        public static void RestoreFull30VisualAuthorityToLegacy()
        {
            string error;
            PortableRuntimeV2ExteriorVisualContentToken ignoredToken;
            if (!TryGuardCurrentTarget(out ignoredToken, out error) || visibleAuthority == null ||
                !visibleAuthority.TryRestoreLegacy(out error))
                Debug.LogError("D-R5A Full30 Legacy restore failed closed: " + error);
            else
                Debug.Log("D-R5A Full30 Legacy visual authority restored before V2 teardown.");
        }

        [MenuItem("Portable Runtime V2/Stage D-R5A/Clear Full30 Visible Set")]
        public static void ClearFull30VisibleSet()
        {
            string error;
            PortableRuntimeV2ExteriorVisualContentToken ignoredToken;
            if (!TryGuardCurrentTarget(out ignoredToken, out error))
            {
                Debug.LogError("D-R5A Full30 visible clear is guarded: " + error);
                return;
            }
            if (visibleAuthority != null)
            {
                if (!visibleAuthority.TryClear(out error))
                {
                    Debug.LogError("D-R5A Full30 visible clear preserved the set: " + error);
                    return;
                }
                visibleAuthority.Dispose();
                visibleAuthority = null;
            }

            if (!PortableRuntimeV2StageDR4BEditorHarness.TryClearCurrent(out error))
                Debug.LogError("D-R5A packet/resource clear failed after visible teardown: " + error);
            else
                Debug.Log("D-R5A Full30 visible set and its existing D-R4B resources were cleared in safe order.");
        }

        public static bool TryPrepareCurrent(out string error)
        {
            error = null;
            if (visibleAuthority != null && !visibleAuthority.IsDisposed)
                return Fail("A D-R5A visible authority manager already exists; clear it before preparing again.", out error);

            PortableRuntimeV2ExteriorVisualContentToken token;
            if (!TryGuardCurrentTarget(out token, out error))
                return false;
            if (!PortableRuntimeV2StageDR4BEditorHarness.HasCurrentPreviewData)
                return Fail("D-R5A preparation requires the existing current D-R4B Full30 packet set.", out error);

            PortableRuntimeV2ExteriorSubmissionPacketSet packetSet =
                PortableRuntimeV2StageDR4BEditorHarness.CurrentPacketSet;
            IReadOnlyList<PortableRuntimeV2StageDR4BStockBoundaryRecord> records =
                PortableRuntimeV2StageDR4BEditorHarness.CurrentStockBoundary;
            List<PortableRuntimeV2ExteriorStockVisualBinding> bindings =
                new List<PortableRuntimeV2ExteriorStockVisualBinding>(PortableRuntimeV2ExteriorH1Contract.FullRmbCount);
            if (records == null || records.Count != PortableRuntimeV2ExteriorH1Contract.FullRmbCount)
                return Fail("D-R5A preparation requires exactly 30 current D-R4B canonical stock boundary records.", out error);

            for (int i = 0; i < records.Count; i++)
            {
                PortableRuntimeV2StageDR4BStockBoundaryRecord record = records[i];
                if (record == null || !record.BoundaryComplete || record.Visuals == null || record.Visuals.Count != 1)
                    return Fail("D-R5A preparation found a missing or ambiguous canonical Full stock boundary.", out error);
                PortableRuntimeV2StageDR4BStockVisualRecord visual = record.Visuals[0];
                if (visual == null || visual.StockRenderer == null || visual.NaturalPlacementOwner == null)
                    return Fail("D-R5A preparation found an incomplete explicit stock placement/renderer binding.", out error);
                bindings.Add(new PortableRuntimeV2ExteriorStockVisualBinding(
                    record.RmbIdentity,
                    record.LayoutX,
                    record.LayoutY,
                    visual.NaturalPlacementOwner,
                    visual.StockRenderer,
                    record.LocalToLocation,
                    visual.RendererState,
                    PortableRuntimeV2ExteriorStockVisualBoundary.CanonicalFullCombinedModels));
            }

            visibleAuthority = new PortableRuntimeV2ExteriorVisibleAuthorityManager();
            if (!visibleAuthority.TryPrepare(packetSet, bindings, token, out error))
            {
                visibleAuthority.Dispose();
                visibleAuthority = null;
                return false;
            }
            return true;
        }

        private static bool TryGuardCurrentTarget(
            out PortableRuntimeV2ExteriorVisualContentToken token,
            out string error)
        {
            token = default(PortableRuntimeV2ExteriorVisualContentToken);
            error = null;
            if (!EditorApplication.isPlaying)
                return Fail("D-R5A live commands are callable only while Play Mode is running.", out error);
            if (!PortableRuntimeV2StageDR3CLiveShadowHarness.TryCaptureCurrent(out error))
                return false;

            PortableRuntimeV2StageDR3CLiveShadowSnapshot snapshot =
                PortableRuntimeV2StageDR3CLiveShadowHarness.LastSnapshot;
            if (snapshot == null || !snapshot.HasTarget || !snapshot.Outside || snapshot.AssetInjection ||
                snapshot.MapId != PortableRuntimeV2StageDR3CLiveMapping.CanonicalMapId ||
                !string.Equals(snapshot.RegionName, "Daggerfall", StringComparison.Ordinal) ||
                !string.Equals(snapshot.LocationName, "Daggerfall", StringComparison.Ordinal) ||
                snapshot.CanonicalRmbCount != 64 || snapshot.FullRmbCount != 30 || snapshot.PartialRmbCount != 34 ||
                snapshot.FullBindingCount != PortableRuntimeV2ExteriorH1Contract.FullBindingCount ||
                snapshot.WorldGenerationId == 0 || snapshot.VisibilityRevision == 0 ||
                snapshot.ExteriorVisualContentRevision == 0)
                return Fail("D-R5A live commands require the current natural Daggerfall/Daggerfall Full30 target with AssetInjection=false.", out error);

            token = new PortableRuntimeV2ExteriorVisualContentToken(
                new PortableRuntimeV2GenerationToken(
                    new WorldGenerationId(snapshot.WorldGenerationId),
                    new VisibilityRevision(snapshot.VisibilityRevision)),
                snapshot.EffectiveSeason,
                new PortableRuntimeV2ExteriorVisualContentRevision(snapshot.ExteriorVisualContentRevision));
            if (!token.IsValid)
                return Fail("D-R5A current live target token is invalid.", out error);
            return true;
        }

        private static bool Fail(string message, out string error)
        {
            error = message;
            return false;
        }

        private static void OnPlayModeStateChanged(PlayModeStateChange state)
        {
            if (state != PlayModeStateChange.ExitingPlayMode && state != PlayModeStateChange.EnteredEditMode)
                return;
            DisposeVisibleAuthority();
        }

        private static void OnBeforeAssemblyReload()
        {
            DisposeVisibleAuthority();
        }

        private static void OnQuitting()
        {
            DisposeVisibleAuthority();
        }

        private static void DisposeVisibleAuthority()
        {
            if (visibleAuthority == null)
                return;
            visibleAuthority.Dispose();
            visibleAuthority = null;
        }
    }
}
#endif
