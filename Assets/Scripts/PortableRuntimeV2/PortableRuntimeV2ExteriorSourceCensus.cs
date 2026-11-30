using System;
using System.Collections.Generic;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using UnityEngine;
using DaggerfallWorkshop.Utility;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    public enum PortableRuntimeV2ExteriorSourceCollection : byte
    {
        SubrecordObject = 1,
        Misc3dObject = 2,
    }

    public enum PortableRuntimeV2ExteriorSourceClassification : byte
    {
        Incomplete = 0,
        Rejected = 1,
        PageCompatible = 2,
        ExactStockFallback = 3,
    }

    public enum PortableRuntimeV2ExteriorSourceCensusStatus : byte
    {
        Incomplete = 0,
        Rejected = 1,
        Complete = 2,
    }

    /// <summary>
    /// Identity context for one occurrence of an RMB block in a real location.
    /// ContentIdentityVersion must change whenever the effective source content
    /// for this world generation can change.
    /// </summary>
    public struct PortableRuntimeV2ExteriorSourceCensusContext
    {
        public WorldGenerationId WorldGenerationId;
        public int MapId;
        public int RegionIndex;
        public int LocationIndex;
        public int LayoutX;
        public int LayoutY;
        public ulong ContentIdentityVersion;
        public Matrix4x4 BlockToWorldMatrix;

        public bool IsValid
        {
            get
            {
                return WorldGenerationId.IsValid && MapId >= 0 && RegionIndex >= 0 &&
                    LocationIndex >= 0 && LayoutX >= 0 && LayoutY >= 0 &&
                    ContentIdentityVersion != 0 && IsFinite(BlockToWorldMatrix);
            }
        }

        private static bool IsFinite(Matrix4x4 matrix)
        {
            for (int row = 0; row < 4; row++)
            {
                for (int column = 0; column < 4; column++)
                {
                    float value = matrix[row, column];
                    if (float.IsNaN(value) || float.IsInfinity(value))
                        return false;
                }
            }
            return true;
        }
    }

    /// <summary>
    /// Stable, collection-aware source key. The full key includes the RMB
    /// occurrence coordinates and content version; StableHash is only an index
    /// aid and callers must retain the complete value for equality.
    /// </summary>
    [Serializable]
    public struct PortableRuntimeV2ExteriorSourceRecordId : IEquatable<PortableRuntimeV2ExteriorSourceRecordId>
    {
        public const int CurrentSchemaVersion = 1;
        public const int MiscSourceRecordIndex = 32;

        private readonly int schemaVersion;
        private readonly ulong worldGenerationId;
        private readonly int mapId;
        private readonly int regionIndex;
        private readonly int locationIndex;
        private readonly int layoutX;
        private readonly int layoutY;
        private readonly int blockIndex;
        private readonly string blockName;
        private readonly PortableRuntimeV2ExteriorSourceCollection collection;
        private readonly int recordIndex;
        private readonly int placementIndex;
        private readonly uint modelId;
        private readonly ulong contentIdentityVersion;

        public PortableRuntimeV2ExteriorSourceRecordId(
            PortableRuntimeV2ExteriorSourceCensusContext context,
            DFBlock blockData,
            PortableRuntimeV2ExteriorSourceCollection collection,
            int recordIndex,
            int placementIndex,
            uint modelId)
        {
            if (!context.IsValid)
                throw new ArgumentException("Exterior source identity context is invalid.", "context");
            if (blockData.Type != DFBlock.BlockTypes.Rmb || blockData.Index < 0 ||
                string.IsNullOrEmpty(blockData.Name))
                throw new ArgumentException("Exterior source identity requires a named RMB block.", "blockData");
            if (collection != PortableRuntimeV2ExteriorSourceCollection.SubrecordObject &&
                collection != PortableRuntimeV2ExteriorSourceCollection.Misc3dObject)
                throw new ArgumentOutOfRangeException("collection");
            if ((collection == PortableRuntimeV2ExteriorSourceCollection.SubrecordObject && recordIndex < 0) ||
                (collection == PortableRuntimeV2ExteriorSourceCollection.Misc3dObject && recordIndex != -1) ||
                placementIndex < 0)
                throw new ArgumentOutOfRangeException("recordIndex");

            schemaVersion = CurrentSchemaVersion;
            worldGenerationId = context.WorldGenerationId.Value;
            mapId = context.MapId;
            regionIndex = context.RegionIndex;
            locationIndex = context.LocationIndex;
            layoutX = context.LayoutX;
            layoutY = context.LayoutY;
            blockIndex = blockData.Index;
            blockName = blockData.Name;
            this.collection = collection;
            this.recordIndex = recordIndex;
            this.placementIndex = placementIndex;
            this.modelId = modelId;
            contentIdentityVersion = context.ContentIdentityVersion;
        }

        public int SchemaVersion { get { return schemaVersion; } }
        public ulong WorldGenerationId { get { return worldGenerationId; } }
        public int MapId { get { return mapId; } }
        public int RegionIndex { get { return regionIndex; } }
        public int LocationIndex { get { return locationIndex; } }
        public int LayoutX { get { return layoutX; } }
        public int LayoutY { get { return layoutY; } }
        public int BlockIndex { get { return blockIndex; } }
        public string BlockName { get { return blockName; } }
        public PortableRuntimeV2ExteriorSourceCollection Collection { get { return collection; } }
        public int RecordIndex { get { return recordIndex; } }
        public int PlacementIndex { get { return placementIndex; } }
        public uint ModelId { get { return modelId; } }
        public ulong ContentIdentityVersion { get { return contentIdentityVersion; } }

        public bool IsValid
        {
            get
            {
                return schemaVersion == CurrentSchemaVersion && worldGenerationId != 0 &&
                    mapId >= 0 && regionIndex >= 0 && locationIndex >= 0 &&
                    layoutX >= 0 && layoutY >= 0 && blockIndex >= 0 &&
                    !string.IsNullOrEmpty(blockName) &&
                    (collection == PortableRuntimeV2ExteriorSourceCollection.SubrecordObject ||
                     collection == PortableRuntimeV2ExteriorSourceCollection.Misc3dObject) &&
                    ((collection == PortableRuntimeV2ExteriorSourceCollection.SubrecordObject && recordIndex >= 0) ||
                     (collection == PortableRuntimeV2ExteriorSourceCollection.Misc3dObject && recordIndex == -1)) &&
                    placementIndex >= 0 && contentIdentityVersion != 0;
            }
        }

        public ulong StableHash
        {
            get
            {
                ulong hash = 14695981039346656037UL;
                hash = Mix(hash, schemaVersion);
                hash = Mix(hash, worldGenerationId);
                hash = Mix(hash, mapId);
                hash = Mix(hash, regionIndex);
                hash = Mix(hash, locationIndex);
                hash = Mix(hash, layoutX);
                hash = Mix(hash, layoutY);
                hash = Mix(hash, blockIndex);
                hash = MixString(hash, blockName);
                hash = Mix(hash, (int)collection);
                hash = Mix(hash, recordIndex);
                hash = Mix(hash, placementIndex);
                hash = Mix(hash, modelId);
                hash = Mix(hash, contentIdentityVersion);
                return hash;
            }
        }

        public bool Equals(PortableRuntimeV2ExteriorSourceRecordId other)
        {
            return schemaVersion == other.schemaVersion &&
                worldGenerationId == other.worldGenerationId && mapId == other.mapId &&
                regionIndex == other.regionIndex && locationIndex == other.locationIndex &&
                layoutX == other.layoutX && layoutY == other.layoutY &&
                blockIndex == other.blockIndex &&
                string.Equals(blockName, other.blockName, StringComparison.Ordinal) &&
                collection == other.collection && recordIndex == other.recordIndex &&
                placementIndex == other.placementIndex && modelId == other.modelId &&
                contentIdentityVersion == other.contentIdentityVersion;
        }

        public override bool Equals(object obj)
        {
            return obj is PortableRuntimeV2ExteriorSourceRecordId &&
                Equals((PortableRuntimeV2ExteriorSourceRecordId)obj);
        }

        public override int GetHashCode()
        {
            ulong hash = StableHash;
            return unchecked((int)(hash ^ (hash >> 32)));
        }

        public override string ToString()
        {
            return string.Format(
                "V{0}:G{1}:M{2}:R{3}:L{4}:XY({5},{6}):B{7}/{8}:C{9}:R{10}:P{11}:Model{12}:Content{13}",
                schemaVersion, worldGenerationId, mapId, regionIndex, locationIndex,
                layoutX, layoutY, blockIndex, blockName, collection, recordIndex,
                placementIndex, modelId, contentIdentityVersion);
        }

        public static bool operator ==(
            PortableRuntimeV2ExteriorSourceRecordId left,
            PortableRuntimeV2ExteriorSourceRecordId right)
        {
            return left.Equals(right);
        }

        public static bool operator !=(
            PortableRuntimeV2ExteriorSourceRecordId left,
            PortableRuntimeV2ExteriorSourceRecordId right)
        {
            return !left.Equals(right);
        }

        private static ulong Mix(ulong hash, ulong value)
        {
            hash ^= value;
            return hash * 1099511628211UL;
        }

        private static ulong Mix(ulong hash, int value)
        {
            return Mix(hash, unchecked((uint)value));
        }

        private static ulong Mix(ulong hash, uint value)
        {
            return Mix(hash, (ulong)value);
        }

        private static ulong MixString(ulong hash, string value)
        {
            if (value == null)
                return Mix(hash, 0UL);
            hash = Mix(hash, (ulong)value.Length);
            for (int i = 0; i < value.Length; i++)
                hash = Mix(hash, (ulong)value[i]);
            return hash;
        }
    }

    /// <summary>
    /// Locator for an RMB source occurrence. Misc3dObject uses RecordIndex=-1
    /// because it is a flat block-level collection; PlacementIndex is its array
    /// index. The companion PortableRuntimeV2RecordId reserves source record
    /// index 32 for that collection, after valid subrecord indices 0–31.
    /// </summary>
    public struct PortableRuntimeV2ExteriorSourceLocator
    {
        public PortableRuntimeV2ExteriorSourceCollection Collection;
        public int RecordIndex;
        public int PlacementIndex;
        public uint ModelId;

        public bool IsValid
        {
            get
            {
                return PlacementIndex >= 0 &&
                    ((Collection == PortableRuntimeV2ExteriorSourceCollection.SubrecordObject && RecordIndex >= 0) ||
                     (Collection == PortableRuntimeV2ExteriorSourceCollection.Misc3dObject && RecordIndex == -1));
            }
        }
    }

    public sealed class PortableRuntimeV2ExteriorSourceCensusRecord
    {
        public PortableRuntimeV2ExteriorSourceRecordId SourceId { get; internal set; }
        public PortableRuntimeV2RecordId RecordId { get; internal set; }
        public PortableRuntimeV2ExteriorSourceLocator Locator { get; internal set; }
        public Matrix4x4 AuthoritativeTransform { get; internal set; }
        public PortableRuntimeV2ExteriorSourceClassification Classification { get; internal set; }
        public string ClassificationReason { get; internal set; }
    }

    /// <summary>
    /// Source-only classifier seam. The default implementation delegates to
    /// the existing Stage B validation and fallback rules; tests may inject a
    /// deterministic classifier without loading game data.
    /// </summary>
    public interface IPortableRuntimeV2ExteriorSourceCensusClassifier
    {
        PortableRuntimeV2ExteriorSourceClassification Classify(
            DFBlock.RmbBlock3dObjectRecord source,
            Matrix4x4 modelTransform,
            Matrix4x4 blockToWorldMatrix,
            out string reason);
    }

    /// <summary>
    /// Applies the original Stage B source validation and fallback predicate.
    /// PageCompatible here is a source-geometry/semantic classification only;
    /// effective texture replacement identity still needs the Stage D audit.
    /// </summary>
    public sealed class PortableRuntimeV2StageBExteriorSourceCensusClassifier :
        IPortableRuntimeV2ExteriorSourceCensusClassifier
    {
        public PortableRuntimeV2ExteriorSourceClassification Classify(
            DFBlock.RmbBlock3dObjectRecord source,
            Matrix4x4 modelTransform,
            Matrix4x4 blockToWorldMatrix,
            out string reason)
        {
            reason = null;
            if (!DaggerfallUnity.HasInstance)
            {
                reason = "DaggerfallUnity source readers are unavailable.";
                return PortableRuntimeV2ExteriorSourceClassification.Incomplete;
            }

            DaggerfallUnity dfUnity = DaggerfallUnity.Instance;
            if (dfUnity == null || !dfUnity.IsReady || dfUnity.MeshReader == null)
            {
                reason = "DaggerfallUnity/MeshReader is not ready.";
                return PortableRuntimeV2ExteriorSourceClassification.Incomplete;
            }

            ModelData modelData;
            if (!dfUnity.MeshReader.GetModelData(source.ModelIdNum, out modelData))
            {
                reason = "MeshReader.GetModelData returned no canonical model data.";
                return PortableRuntimeV2ExteriorSourceClassification.Rejected;
            }

            string validationError;
            if (!PortableRuntimeV2PageBuilder.ValidateSourceModel(
                source, modelData, modelTransform, blockToWorldMatrix, out validationError))
            {
                reason = validationError;
                return PortableRuntimeV2ExteriorSourceClassification.Rejected;
            }

            PortableRuntimeV2SourceRecordManifest stageBManifest = new PortableRuntimeV2SourceRecordManifest
            {
                AuthoritativeTransform = modelTransform,
                HasNegativeDeterminant = modelTransform.determinant < 0,
            };
            string fallbackReason;
            if (PortableRuntimeV2PageBuilder.TryGetFallbackReason(
                dfUnity, source, modelData, stageBManifest, out fallbackReason))
            {
                reason = fallbackReason;
                return PortableRuntimeV2ExteriorSourceClassification.ExactStockFallback;
            }

            reason = "Ordinary opaque static exterior model record under Stage B fallback rules.";
            return PortableRuntimeV2ExteriorSourceClassification.PageCompatible;
        }
    }

    public sealed class PortableRuntimeV2ExteriorSourceCensusResult
    {
        private readonly PortableRuntimeV2ExteriorSourceCensusRecord[] records;

        internal PortableRuntimeV2ExteriorSourceCensusResult(
            PortableRuntimeV2ExteriorSourceCensusStatus status,
            string reason,
            PortableRuntimeV2ExteriorSourceCensusRecord[] records)
        {
            Status = status;
            Reason = reason;
            this.records = records ?? new PortableRuntimeV2ExteriorSourceCensusRecord[0];
            int candidates = 0;
            int fallbacks = 0;
            int incomplete = 0;
            int rejected = 0;
            for (int i = 0; i < this.records.Length; i++)
            {
                switch (this.records[i].Classification)
                {
                    case PortableRuntimeV2ExteriorSourceClassification.PageCompatible:
                        candidates++;
                        break;
                    case PortableRuntimeV2ExteriorSourceClassification.ExactStockFallback:
                        fallbacks++;
                        break;
                    case PortableRuntimeV2ExteriorSourceClassification.Incomplete:
                        incomplete++;
                        break;
                    case PortableRuntimeV2ExteriorSourceClassification.Rejected:
                        rejected++;
                        break;
                }
            }
            PageCompatibleCount = candidates;
            ExactStockFallbackCount = fallbacks;
            IncompleteCount = incomplete;
            RejectedCount = rejected;
        }

        public PortableRuntimeV2ExteriorSourceCensusStatus Status { get; private set; }
        public string Reason { get; private set; }
        public int PageCompatibleCount { get; private set; }
        public int ExactStockFallbackCount { get; private set; }
        public int IncompleteCount { get; private set; }
        public int RejectedCount { get; private set; }
        public bool IsComplete { get { return Status == PortableRuntimeV2ExteriorSourceCensusStatus.Complete; } }
        public bool HasExactEffectiveTextureIdentity { get { return false; } }
        public bool CanGrantVisualAuthority { get { return false; } }
        public IReadOnlyList<PortableRuntimeV2ExteriorSourceCensusRecord> Records { get { return records; } }
    }

    /// <summary>
    /// Bounded source-only inventory of stock RMB exterior 3D objects. It
    /// never reads or changes scene renderers, meshes, or colliders.
    /// </summary>
    public static class PortableRuntimeV2ExteriorSourceCensus
    {
        public const int MaximumSubrecordCount = 32;
        public const int MaximumObjectsPerSourceArray = 255;
        public const int MaximumVisualRecords =
            MaximumSubrecordCount * MaximumObjectsPerSourceArray + MaximumObjectsPerSourceArray;
        public const int MiscPortableRecordSourceIndex = 32;
        private const float MiscPropsOffsetY = -4f;

        private sealed class PendingSource
        {
            public PortableRuntimeV2ExteriorSourceRecordId SourceId;
            public PortableRuntimeV2RecordId RecordId;
            public PortableRuntimeV2ExteriorSourceLocator Locator;
            public DFBlock.RmbBlock3dObjectRecord Source;
            public Matrix4x4 Transform;
        }

        public static PortableRuntimeV2ExteriorSourceCensusResult Build(
            DFBlock blockData,
            PortableRuntimeV2ExteriorSourceCensusContext context,
            IPortableRuntimeV2ExteriorSourceCensusClassifier classifier = null)
        {
            if (blockData.Type != DFBlock.BlockTypes.Rmb || blockData.Index < 0 ||
                string.IsNullOrEmpty(blockData.Name))
                return MakeResult(PortableRuntimeV2ExteriorSourceCensusStatus.Rejected,
                    "Census source is not a named RMB block with a valid block index.", null);
            if (!context.IsValid)
                return MakeResult(PortableRuntimeV2ExteriorSourceCensusStatus.Incomplete,
                    "Map/location/world/content identity context is incomplete or invalid.", null);

            DFBlock.RmbBlockDesc rmb = blockData.RmbBlock;
            DFBlock.RmbSubRecord[] subRecords = rmb.SubRecords;
            DFBlock.RmbBlock3dObjectRecord[] miscObjects = rmb.Misc3dObjectRecords;
            bool structureComplete = true;
            string structureReason = null;
            int sourceCount = 0;

            if (subRecords == null)
            {
                structureComplete = false;
                structureReason = "RMB subrecord array is missing.";
            }
            else if (subRecords.Length > MaximumSubrecordCount)
            {
                return MakeResult(PortableRuntimeV2ExteriorSourceCensusStatus.Incomplete,
                    "RMB subrecord count exceeds the bounded source census limit.", null);
            }
            else if (rmb.FldHeader.NumBlockDataRecords != subRecords.Length)
            {
                structureComplete = false;
                structureReason = "RMB subrecord array does not match the block header count.";
            }

            if (subRecords != null)
            {
                for (int recordIndex = 0; recordIndex < subRecords.Length; recordIndex++)
                {
                    DFBlock.RmbBlock3dObjectRecord[] objects = subRecords[recordIndex].Exterior.Block3dObjectRecords;
                    if (objects == null)
                    {
                        structureComplete = false;
                        if (structureReason == null)
                            structureReason = "RMB exterior 3D object array is missing.";
                        continue;
                    }
                    if (objects.Length > MaximumObjectsPerSourceArray)
                        return MakeResult(PortableRuntimeV2ExteriorSourceCensusStatus.Incomplete,
                            "RMB exterior 3D object array exceeds its bounded source limit.", null);
                    if (objects.Length != subRecords[recordIndex].Exterior.Header.Num3dObjectRecords)
                    {
                        structureComplete = false;
                        if (structureReason == null)
                            structureReason = "RMB exterior 3D object array does not match its subrecord header count.";
                    }
                    if (objects.Length > MaximumVisualRecords - sourceCount)
                        return MakeResult(PortableRuntimeV2ExteriorSourceCensusStatus.Incomplete,
                            "RMB visual count exceeds the bounded source census limit.", null);
                    sourceCount += objects.Length;
                }
            }

            if (miscObjects == null)
            {
                structureComplete = false;
                if (structureReason == null)
                    structureReason = "RMB miscellaneous 3D object array is missing.";
            }
            else
            {
                if (miscObjects.Length > MaximumObjectsPerSourceArray)
                    return MakeResult(PortableRuntimeV2ExteriorSourceCensusStatus.Incomplete,
                        "RMB miscellaneous 3D object array exceeds its bounded source limit.", null);
                if (miscObjects.Length != rmb.FldHeader.NumMisc3dObjectRecords)
                {
                    structureComplete = false;
                    if (structureReason == null)
                        structureReason = "RMB miscellaneous 3D object array does not match its block header count.";
                }
                if (miscObjects.Length > MaximumVisualRecords - sourceCount)
                    return MakeResult(PortableRuntimeV2ExteriorSourceCensusStatus.Incomplete,
                        "RMB visual count exceeds the bounded source census limit.", null);
                sourceCount += miscObjects.Length;
            }

            classifier = classifier ?? new PortableRuntimeV2StageBExteriorSourceCensusClassifier();
            List<PendingSource> pending = new List<PendingSource>(sourceCount);
            HashSet<PortableRuntimeV2ExteriorSourceRecordId> uniqueIds =
                new HashSet<PortableRuntimeV2ExteriorSourceRecordId>();
            string identityError = null;

            if (subRecords != null)
            {
                for (int recordIndex = 0; recordIndex < subRecords.Length; recordIndex++)
                {
                    DFBlock.RmbBlock3dObjectRecord[] objects = subRecords[recordIndex].Exterior.Block3dObjectRecords;
                    if (objects == null)
                        continue;
                    for (int placementIndex = 0; placementIndex < objects.Length; placementIndex++)
                    {
                        DFBlock.RmbBlock3dObjectRecord source = objects[placementIndex];
                        Matrix4x4 transform = RMBLayout.GetExteriorModelMatrix(subRecords[recordIndex], source);
                        AddPending(
                            blockData, context, uniqueIds, pending, source,
                            PortableRuntimeV2ExteriorSourceCollection.SubrecordObject,
                            recordIndex, recordIndex, placementIndex, transform, ref identityError);
                    }
                }
            }

            if (miscObjects != null)
            {
                for (int placementIndex = 0; placementIndex < miscObjects.Length; placementIndex++)
                {
                    DFBlock.RmbBlock3dObjectRecord source = miscObjects[placementIndex];
                    Matrix4x4 transform = GetMiscObjectTransform(source);
                    AddPending(
                        blockData, context, uniqueIds, pending, source,
                        PortableRuntimeV2ExteriorSourceCollection.Misc3dObject,
                        -1, MiscPortableRecordSourceIndex, placementIndex, transform, ref identityError);
                }
            }

            if (pending.Count != sourceCount)
            {
                structureComplete = false;
                if (structureReason == null)
                    structureReason = "RMB source arrays changed while the bounded census was being built.";
            }

            PortableRuntimeV2ExteriorSourceCensusRecord[] records =
                new PortableRuntimeV2ExteriorSourceCensusRecord[pending.Count];
            int incompleteCount = 0;
            int rejectedCount = 0;
            for (int i = 0; i < pending.Count; i++)
            {
                PendingSource item = pending[i];
                PortableRuntimeV2ExteriorSourceClassification classification;
                string reason;
                try
                {
                    classification = classifier.Classify(
                        item.Source, item.Transform, context.BlockToWorldMatrix, out reason);
                }
                catch (Exception exception)
                {
                    classification = PortableRuntimeV2ExteriorSourceClassification.Rejected;
                    reason = "Source classifier threw: " + exception.GetType().Name;
                }

                if (identityError != null)
                {
                    classification = PortableRuntimeV2ExteriorSourceClassification.Rejected;
                    reason = identityError;
                }
                if (classification == PortableRuntimeV2ExteriorSourceClassification.Incomplete)
                    incompleteCount++;
                else if (classification == PortableRuntimeV2ExteriorSourceClassification.Rejected)
                    rejectedCount++;
                else if (classification != PortableRuntimeV2ExteriorSourceClassification.PageCompatible &&
                    classification != PortableRuntimeV2ExteriorSourceClassification.ExactStockFallback)
                {
                    classification = PortableRuntimeV2ExteriorSourceClassification.Rejected;
                    reason = "Source classifier returned an unknown classification.";
                    rejectedCount++;
                }

                records[i] = new PortableRuntimeV2ExteriorSourceCensusRecord
                {
                    SourceId = item.SourceId,
                    RecordId = item.RecordId,
                    Locator = item.Locator,
                    AuthoritativeTransform = item.Transform,
                    Classification = classification,
                    ClassificationReason = reason ?? string.Empty,
                };
            }

            PortableRuntimeV2ExteriorSourceCensusStatus status =
                !structureComplete || incompleteCount > 0
                    ? PortableRuntimeV2ExteriorSourceCensusStatus.Incomplete
                    : rejectedCount > 0
                        ? PortableRuntimeV2ExteriorSourceCensusStatus.Rejected
                        : PortableRuntimeV2ExteriorSourceCensusStatus.Complete;
            string resultReason = identityError ?? structureReason;
            if (resultReason == null && incompleteCount > 0)
                resultReason = "One or more source visuals could not be classified completely.";
            if (resultReason == null && rejectedCount > 0)
                resultReason = "One or more source visuals failed source validation.";
            return MakeResult(status, resultReason, records);
        }

        private static void AddPending(
            DFBlock blockData,
            PortableRuntimeV2ExteriorSourceCensusContext context,
            HashSet<PortableRuntimeV2ExteriorSourceRecordId> uniqueIds,
            List<PendingSource> pending,
            DFBlock.RmbBlock3dObjectRecord source,
            PortableRuntimeV2ExteriorSourceCollection collection,
            int locatorRecordIndex,
            int portableRecordIndex,
            int placementIndex,
            Matrix4x4 transform,
            ref string identityError)
        {
            PortableRuntimeV2ExteriorSourceRecordId sourceId = new PortableRuntimeV2ExteriorSourceRecordId(
                context, blockData, collection, locatorRecordIndex, placementIndex, source.ModelIdNum);
            if (!uniqueIds.Add(sourceId) && identityError == null)
                identityError = "The RMB census produced a duplicate full source identity.";

            PortableRuntimeV2ExteriorSourceLocator locator = new PortableRuntimeV2ExteriorSourceLocator
            {
                Collection = collection,
                RecordIndex = locatorRecordIndex,
                PlacementIndex = placementIndex,
                ModelId = source.ModelIdNum,
            };
            PortableRuntimeV2RecordId pageBuilderId = new PortableRuntimeV2RecordId(
                PortableRuntimeV2RecordDomain.ExteriorRmb,
                context.MapId,
                context.RegionIndex,
                context.LocationIndex,
                blockData.Index,
                portableRecordIndex,
                unchecked((int)source.ModelIdNum),
                unchecked((int)source.ModelIdNum),
                placementIndex);
            pending.Add(new PendingSource
            {
                SourceId = sourceId,
                RecordId = pageBuilderId,
                Locator = locator,
                Source = source,
                Transform = transform,
            });
        }

        private static Matrix4x4 GetMiscObjectTransform(DFBlock.RmbBlock3dObjectRecord source)
        {
            Vector3 position = new Vector3(
                source.XPos,
                -source.YPos + MiscPropsOffsetY,
                source.ZPos + BlocksFile.RMBDimension) * MeshReader.GlobalScale;
            Vector3 rotation = new Vector3(
                -source.XRotation / BlocksFile.RotationDivisor,
                -source.YRotation / BlocksFile.RotationDivisor,
                -source.ZRotation / BlocksFile.RotationDivisor);
            return Matrix4x4.TRS(
                position,
                Quaternion.Euler(rotation),
                RMBLayout.GetModelScaleVector(source));
        }

        private static PortableRuntimeV2ExteriorSourceCensusResult MakeResult(
            PortableRuntimeV2ExteriorSourceCensusStatus status,
            string reason,
            PortableRuntimeV2ExteriorSourceCensusRecord[] records)
        {
            return new PortableRuntimeV2ExteriorSourceCensusResult(status, reason, records);
        }
    }
}
