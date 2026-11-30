using System;
using DaggerfallConnect;
using UnityEngine;
using DaggerfallWorkshop.Utility;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    /// <summary>
    /// Development/source boundary for the Stage B proof. It reads an RMB
    /// block from the authoritative ContentReader path and carries only the
    /// caller-supplied context and block-root transform needed for equivalence.
    /// It never reads a Unity MeshFilter or legacy renderer.
    /// </summary>
    public sealed class PortableRuntimeV2RmbSourceTarget
    {
        public DFBlock BlockData;
        public string TargetIdentity;
        public string RegionName;
        public string LocationName;
        public int WorldContextKey;
        public int RegionIndex;
        public int LocationIndex;
        public int LayoutX;
        public int LayoutY;
        public Matrix4x4 BlockToWorldMatrix;

        public bool IsValid
        {
            get
            {
                return BlockData.Type == DFBlock.BlockTypes.Rmb &&
                    !string.IsNullOrEmpty(BlockData.Name) &&
                    !string.IsNullOrEmpty(TargetIdentity);
            }
        }
    }

    public static class PortableRuntimeV2SourceStore
    {
        public static bool TryLoadRmbBlock(
            string blockName,
            string targetIdentity,
            int worldContextKey,
            int regionIndex,
            int locationIndex,
            int layoutX,
            int layoutY,
            Matrix4x4 blockToWorldMatrix,
            out PortableRuntimeV2RmbSourceTarget target,
            out string error)
        {
            target = null;
            error = null;
            if (string.IsNullOrEmpty(blockName))
            {
                error = "An RMB source selector requires a block name.";
                return false;
            }
            if (DaggerfallUnity.Instance == null || !DaggerfallUnity.Instance.IsReady)
            {
                error = "DaggerfallUnity source readers are not ready.";
                return false;
            }

            DFBlock blockData;
            if (!RMBLayout.GetBlockData(blockName, out blockData))
            {
                error = "Authoritative RMB source block could not be loaded: " + blockName;
                return false;
            }
            if (blockData.Type != DFBlock.BlockTypes.Rmb)
            {
                error = "Source selector did not resolve an RMB block: " + blockName;
                return false;
            }

            target = new PortableRuntimeV2RmbSourceTarget
            {
                BlockData = blockData,
                TargetIdentity = string.IsNullOrEmpty(targetIdentity) ? blockData.Name : targetIdentity,
                RegionName = string.Empty,
                LocationName = string.Empty,
                WorldContextKey = worldContextKey,
                RegionIndex = regionIndex,
                LocationIndex = locationIndex,
                LayoutX = layoutX,
                LayoutY = layoutY,
                BlockToWorldMatrix = blockToWorldMatrix,
            };
            return true;
        }

        public static PortableRuntimeV2RecordId CreateRecordId(
            PortableRuntimeV2RmbSourceTarget target,
            int sourceRecordIndex,
            int modelId,
            int sourcePlacementIndex,
            int templateId)
        {
            if (target == null)
                throw new ArgumentNullException("target");
            return new PortableRuntimeV2RecordId(
                PortableRuntimeV2RecordDomain.ExteriorRmb,
                target.WorldContextKey,
                target.RegionIndex,
                target.LocationIndex,
                target.BlockData.Index,
                sourceRecordIndex,
                modelId,
                templateId,
                sourcePlacementIndex);
        }
    }
}
