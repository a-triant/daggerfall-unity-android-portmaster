using System;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    /// <summary>
    /// Identifies the source domain used by a future canonical record.
    /// </summary>
    public enum PortableRuntimeV2RecordDomain : byte
    {
        Unknown = 0,
        ExteriorRmb = 1,
        DungeonRdb = 2,
        BuildingInterior = 3,
    }

    /// <summary>
    /// Stable source identity primitive for future canonical records.
    ///
    /// The fields are source keys supplied by DFU readers/layout code. This type
    /// does not define a second coordinate or placement interpretation and does
    /// not use Unity object instance IDs.
    /// </summary>
    [Serializable]
    public struct PortableRuntimeV2RecordId : IEquatable<PortableRuntimeV2RecordId>
    {
        public const int UnknownIndex = -1;

        private readonly PortableRuntimeV2RecordDomain domain;
        private readonly long worldContextKey;
        private readonly int regionIndex;
        private readonly int locationIndex;
        private readonly int blockIndex;
        private readonly int sourceRecordIndex;
        private readonly int modelId;
        private readonly int templateId;
        private readonly int sourcePlacementIndex;

        public PortableRuntimeV2RecordId(
            PortableRuntimeV2RecordDomain domain,
            long worldContextKey,
            int regionIndex,
            int locationIndex,
            int blockIndex,
            int sourceRecordIndex,
            int modelId,
            int templateId,
            int sourcePlacementIndex)
        {
            if (domain == PortableRuntimeV2RecordDomain.Unknown)
                throw new ArgumentException("A canonical record must declare a source domain.", "domain");
            if (sourceRecordIndex < 0)
                throw new ArgumentOutOfRangeException("sourceRecordIndex");
            if (sourcePlacementIndex < 0)
                throw new ArgumentOutOfRangeException("sourcePlacementIndex");

            this.domain = domain;
            this.worldContextKey = worldContextKey;
            this.regionIndex = regionIndex;
            this.locationIndex = locationIndex;
            this.blockIndex = blockIndex;
            this.sourceRecordIndex = sourceRecordIndex;
            this.modelId = modelId;
            this.templateId = templateId;
            this.sourcePlacementIndex = sourcePlacementIndex;
        }

        public PortableRuntimeV2RecordDomain Domain
        {
            get { return domain; }
        }

        /// <summary>
        /// Opaque world-context key supplied by the authoritative source path.
        /// V2 does not assign coordinate semantics to this value.
        /// </summary>
        public long WorldContextKey
        {
            get { return worldContextKey; }
        }

        public int RegionIndex
        {
            get { return regionIndex; }
        }

        public int LocationIndex
        {
            get { return locationIndex; }
        }

        public int BlockIndex
        {
            get { return blockIndex; }
        }

        public int SourceRecordIndex
        {
            get { return sourceRecordIndex; }
        }

        public int ModelId
        {
            get { return modelId; }
        }

        public int TemplateId
        {
            get { return templateId; }
        }

        public int SourcePlacementIndex
        {
            get { return sourcePlacementIndex; }
        }

        public bool IsValid
        {
            get
            {
                return domain != PortableRuntimeV2RecordDomain.Unknown &&
                    sourceRecordIndex >= 0 &&
                    sourcePlacementIndex >= 0;
            }
        }

        /// <summary>
        /// Deterministic non-cryptographic identity hash for indexes and diagnostics.
        /// It is not a substitute for storing the complete record ID.
        /// </summary>
        public ulong StableHash
        {
            get
            {
                ulong hash = 14695981039346656037UL;
                hash = Mix(hash, (int)domain);
                hash = Mix(hash, worldContextKey);
                hash = Mix(hash, regionIndex);
                hash = Mix(hash, locationIndex);
                hash = Mix(hash, blockIndex);
                hash = Mix(hash, sourceRecordIndex);
                hash = Mix(hash, modelId);
                hash = Mix(hash, templateId);
                hash = Mix(hash, sourcePlacementIndex);
                return hash;
            }
        }

        public bool Equals(PortableRuntimeV2RecordId other)
        {
            return domain == other.domain &&
                worldContextKey == other.worldContextKey &&
                regionIndex == other.regionIndex &&
                locationIndex == other.locationIndex &&
                blockIndex == other.blockIndex &&
                sourceRecordIndex == other.sourceRecordIndex &&
                modelId == other.modelId &&
                templateId == other.templateId &&
                sourcePlacementIndex == other.sourcePlacementIndex;
        }

        public override bool Equals(object obj)
        {
            return obj is PortableRuntimeV2RecordId && Equals((PortableRuntimeV2RecordId)obj);
        }

        public override int GetHashCode()
        {
            ulong hash = StableHash;
            return unchecked((int)(hash ^ (hash >> 32)));
        }

        public override string ToString()
        {
            return string.Format(
                "{0}:W{1}:R{2}:L{3}:B{4}:S{5}:M{6}:T{7}:P{8}",
                domain,
                worldContextKey,
                regionIndex,
                locationIndex,
                blockIndex,
                sourceRecordIndex,
                modelId,
                templateId,
                sourcePlacementIndex);
        }

        public static bool operator ==(PortableRuntimeV2RecordId left, PortableRuntimeV2RecordId right)
        {
            return left.Equals(right);
        }

        public static bool operator !=(PortableRuntimeV2RecordId left, PortableRuntimeV2RecordId right)
        {
            return !left.Equals(right);
        }

        private static ulong Mix(ulong hash, long value)
        {
            hash ^= unchecked((ulong)value);
            return hash * 1099511628211UL;
        }

        private static ulong Mix(ulong hash, int value)
        {
            return Mix(hash, (long)value);
        }
    }
}
