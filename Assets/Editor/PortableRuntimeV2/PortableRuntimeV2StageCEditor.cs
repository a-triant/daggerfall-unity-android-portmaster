#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Utility;

namespace DaggerfallWorkshop.PortableRuntimeV2.Editor
{
    /// <summary>
    /// Read-only Stage C audit for the real selected RMB renderer boundary.
    /// It evaluates the suppression gate but never applies suppression.
    /// </summary>
    public static class PortableRuntimeV2StageCEditor
    {
        [MenuItem("Portable Runtime V2/Stage C/Audit Selected RMB Suppression Barrier")]
        public static void AuditSelectedRmbSuppressionBarrier()
        {
            GameObject selected = Selection.activeGameObject;
            DaggerfallRMBBlock block = selected == null ? null : selected.GetComponentInParent<DaggerfallRMBBlock>();
            PortableRuntimeV2Page page = PortableRuntimeV2StageBEditor.CurrentTransientPage;
            if (block == null || page == null)
            {
                Debug.LogWarning("Portable Runtime V2 Stage C: select the loaded RMB block with a committed transient Stage B page first. Suppression was not evaluated.");
                return;
            }

            MeshRenderer combinedRenderer = null;
            MeshRenderer[] renderers = block.GetComponentsInChildren<MeshRenderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i].gameObject.name == "CombinedModels")
                {
                    combinedRenderer = renderers[i];
                    break;
                }
            }

            PortableRuntimeV2PageValidationInput validationInput = new PortableRuntimeV2PageValidationInput
            {
                Manifest = page.Manifest,
                Geometry = page.Geometry,
                PageLocalBounds = page.Manifest.PageLocalBounds,
                PageWorldBounds = page.Manifest.PageWorldBounds,
                Records = page.Manifest.Records,
                TriangleCoverage = page.Manifest.TriangleCoverage,
                InitialVertexTarget = page.Manifest.InitialVertexLimit,
                InitialIndexTarget = page.Manifest.InitialIndexLimit,
                HardVertexCeiling = page.Manifest.VertexLimit,
                HardIndexCeiling = page.Manifest.IndexLimit,
                RequireUInt16Indices = page.Manifest.UsesUInt16Indices,
                ExpectedCanonicalPageHash = page.Manifest.CanonicalPageHash,
                ExpectedGenerationToken = page.Manifest.GenerationToken,
            };

            PortableRuntimeV2LegacyRendererBinding binding = null;
            if (combinedRenderer != null)
            {
                PortableRuntimeV2RecordId[] sourceIds = new PortableRuntimeV2RecordId[page.Manifest.Records.Length];
                for (int i = 0; i < sourceIds.Length; i++)
                    sourceIds[i] = page.Manifest.Records[i].RecordId;
                binding = new PortableRuntimeV2LegacyRendererBinding
                {
                    RendererIdentity = combinedRenderer.name,
                    HasExactSourceOwnership = true,
                    SourceRecordIds = sourceIds,
                };
            }

            PortableRuntimeV2GenerationToken currentToken = PortableRuntimeV2Generation.CaptureToken();
            PortableRuntimeV2SuppressionDecision decision = PortableRuntimeV2LegacySuppressionBarrier.Evaluate(
                validationInput,
                currentToken,
                page.IsCommitted,
                binding);

            Debug.Log(string.Format(
                "Portable Runtime V2 Stage C suppression audit: target={0}, renderer={1}, committed={2}, candidates={3}, fallbacks={4}, rejected={5}, collision={6}, state={7}, reason={8}. Renderer.enabled was not changed.",
                page.Manifest.TargetIdentity,
                combinedRenderer == null ? "<no CombinedModels renderer>" : combinedRenderer.name,
                page.IsCommitted,
                page.Manifest.CandidateRecordCount,
                page.Manifest.FallbackRecordCount,
                page.Manifest.RejectedRecordCount,
                page.Manifest.CollisionAuthority,
                decision.State,
                decision.Reason));
        }
    }
}
#endif
