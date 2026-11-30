#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Utility;

namespace DaggerfallWorkshop.PortableRuntimeV2.Editor
{
    /// <summary>
    /// Narrow editor-only selector for the Stage B proof. It uses loaded RMB
    /// objects only to identify a block and its authoritative root transform;
    /// geometry always comes from ContentReader/MeshReader.GetModelData.
    /// </summary>
    public static class PortableRuntimeV2StageBEditor
    {
        private static PortableRuntimeV2PageRegistry registry;

        public static PortableRuntimeV2Page CurrentTransientPage
        {
            get { return registry == null ? null : registry.CurrentPage; }
        }

        [MenuItem("Portable Runtime V2/Stage B/Build Selected RMB Proof Page")]
        public static void BuildSelectedRmbProofPage()
        {
            GameObject selected = Selection.activeGameObject;
            DaggerfallRMBBlock block = selected == null ? null : selected.GetComponentInParent<DaggerfallRMBBlock>();
            if (block == null)
            {
                Debug.LogWarning("Portable Runtime V2 Stage B: select a loaded DaggerfallRMBBlock in Play Mode. MANUAL TARGET VALIDATION PENDING.");
                return;
            }

            DaggerfallLocation location = block.GetComponentInParent<DaggerfallLocation>();
            if (location == null || !location.Summary.LegacyLocation.Loaded)
            {
                Debug.LogWarning("Portable Runtime V2 Stage B: selected block has no loaded authoritative DaggerfallLocation. MANUAL TARGET VALIDATION PENDING.");
                return;
            }

            int layoutX = Mathf.RoundToInt(block.transform.localPosition.x / RMBLayout.RMBSide);
            int layoutY = Mathf.RoundToInt(block.transform.localPosition.z / RMBLayout.RMBSide);
            DFLocation sourceLocation = location.Summary.LegacyLocation;
            int width = sourceLocation.Exterior.ExteriorData.Width;
            int height = sourceLocation.Exterior.ExteriorData.Height;
            if (layoutX < 0 || layoutY < 0 || layoutX >= width || layoutY >= height)
            {
                Debug.LogWarning("Portable Runtime V2 Stage B: selected RMB block position is outside the authoritative location block range.");
                return;
            }

            string blockName = sourceLocation.Exterior.ExteriorData.BlockNames[layoutY * width + layoutX];
            string targetIdentity = string.Format(
                "{0}/{1}/map{2}/block({3},{4})/{5}",
                sourceLocation.RegionName,
                sourceLocation.Name,
                sourceLocation.MapTableData.MapId,
                layoutX,
                layoutY,
                blockName);
            PortableRuntimeV2RmbSourceTarget target;
            string error;
            if (!PortableRuntimeV2SourceStore.TryLoadRmbBlock(
                blockName,
                targetIdentity,
                sourceLocation.MapTableData.MapId,
                sourceLocation.RegionIndex,
                sourceLocation.LocationIndex,
                layoutX,
                layoutY,
                block.transform.localToWorldMatrix,
                out target,
                out error))
            {
                Debug.LogWarning("Portable Runtime V2 Stage B source selection failed: " + error);
                return;
            }
            target.RegionName = sourceLocation.RegionName;
            target.LocationName = sourceLocation.Name;

            PortableRuntimeV2GenerationToken token = PortableRuntimeV2Generation.CaptureToken();
            if (!token.IsValid)
            {
                Debug.LogWarning("Portable Runtime V2 Stage B: no current Stage A generation token is available. Enter Play Mode with the configured development data, then retry.");
                return;
            }

            if (registry == null)
                registry = new PortableRuntimeV2PageRegistry();
            PortableRuntimeV2PageBuildResult result = registry.Build(
                target,
                token,
                new PortableRuntimeV2PageBuildOptions { CreateUnityMesh = true });
            if (!result.Succeeded)
            {
                Debug.LogWarning("Portable Runtime V2 Stage B proof rejected: " + result.FailureReason);
                return;
            }

            Debug.Log(FormatSummary(result.Manifest));
        }

        [MenuItem("Portable Runtime V2/Stage B/Clear Transient Proof Page")]
        public static void ClearTransientProofPage()
        {
            if (registry != null)
            {
                registry.Dispose();
                registry = null;
            }
            Debug.Log("Portable Runtime V2 Stage B transient proof-page resources released.");
        }

        private static string FormatSummary(PortableRuntimeV2PageManifest manifest)
        {
            return string.Format(
                "Portable Runtime V2 Stage B proof visible as transient data only: target={0}, candidates={1}, fallbacks={2}, rejected={3}, sourceTriangles={4}, outputTriangles={5}, vertices={6}, indices={7}, reduction={8:P2}, localBounds={9}, worldBounds={10}, generation={11}.",
                manifest.TargetIdentity,
                manifest.CandidateRecordCount,
                manifest.FallbackRecordCount,
                manifest.RejectedRecordCount,
                manifest.SourceTriangleCount,
                manifest.OutputTriangleCount,
                manifest.OutputUniqueVertexCount,
                manifest.IndexCount,
                manifest.VertexReductionRatio,
                manifest.PageLocalBounds.ToUnityBounds(),
                manifest.PageWorldBounds.ToUnityBounds(),
                manifest.GenerationToken.WorldGenerationId.Value);
        }
    }
}
#endif
