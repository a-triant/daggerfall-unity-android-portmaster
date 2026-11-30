using System;
using System.Collections.Generic;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    /// <summary>
    /// Categories that future V2 resources may own. Stock Unity resources are
    /// intentionally not a member of this contract.
    /// </summary>
    public enum PortableRuntimeV2ResourceCategory : byte
    {
        Page = 0,
        Mesh = 1,
        Material = 2,
        Texture = 3,
        RenderTexture = 4,
        NativeBuffer = 5,
        StagingAllocation = 6,
        BuildReservation = 7,
        Lease = 8,
        Binding = 9,
        Count = 10,
    }

    public enum PortableRuntimeV2OwnershipKind : byte
    {
        GenerationOwned = 0,
        SharedImmutable = 1,
    }

    /// <summary>
    /// Stable caller-provided resource identity. It is deliberately separate
    /// from UnityEngine.Object.GetInstanceID().
    /// </summary>
    [Serializable]
    public struct PortableRuntimeV2ResourceKey : IEquatable<PortableRuntimeV2ResourceKey>
    {
        private readonly ulong value;

        public PortableRuntimeV2ResourceKey(ulong value)
        {
            this.value = value;
        }

        public ulong Value
        {
            get { return value; }
        }

        public bool IsValid
        {
            get { return value != 0; }
        }

        /// <summary>
        /// Creates a deterministic key for a stable textual identity. The
        /// complete identity should still be retained by the future pack/index.
        /// </summary>
        public static PortableRuntimeV2ResourceKey FromStableString(string stableIdentity)
        {
            if (string.IsNullOrEmpty(stableIdentity))
                throw new ArgumentException("A resource key requires a stable identity.", "stableIdentity");

            ulong hash = 14695981039346656037UL;
            for (int i = 0; i < stableIdentity.Length; i++)
            {
                hash ^= stableIdentity[i];
                hash *= 1099511628211UL;
            }

            if (hash == 0)
                hash = 1;
            return new PortableRuntimeV2ResourceKey(hash);
        }

        public bool Equals(PortableRuntimeV2ResourceKey other)
        {
            return value == other.value;
        }

        public override bool Equals(object obj)
        {
            return obj is PortableRuntimeV2ResourceKey && Equals((PortableRuntimeV2ResourceKey)obj);
        }

        public override int GetHashCode()
        {
            return unchecked((int)(value ^ (value >> 32)));
        }

        public override string ToString()
        {
            return value.ToString();
        }

        public static bool operator ==(PortableRuntimeV2ResourceKey left, PortableRuntimeV2ResourceKey right)
        {
            return left.Equals(right);
        }

        public static bool operator !=(PortableRuntimeV2ResourceKey left, PortableRuntimeV2ResourceKey right)
        {
            return !left.Equals(right);
        }
    }

    /// <summary>
    /// Explicit owner for a future V2 resource. Shared immutable resources use
    /// the Shared sentinel and never masquerade as an active generation.
    /// </summary>
    [Serializable]
    public struct PortableRuntimeV2ResourceOwner : IEquatable<PortableRuntimeV2ResourceOwner>
    {
        private readonly PortableRuntimeV2OwnershipKind kind;
        private readonly WorldGenerationId worldGenerationId;

        private PortableRuntimeV2ResourceOwner(
            PortableRuntimeV2OwnershipKind kind,
            WorldGenerationId worldGenerationId)
        {
            this.kind = kind;
            this.worldGenerationId = worldGenerationId;
        }

        public PortableRuntimeV2OwnershipKind Kind
        {
            get { return kind; }
        }

        public WorldGenerationId WorldGenerationId
        {
            get { return worldGenerationId; }
        }

        public bool IsValid
        {
            get
            {
                return kind == PortableRuntimeV2OwnershipKind.SharedImmutable ||
                    (kind == PortableRuntimeV2OwnershipKind.GenerationOwned && worldGenerationId.IsValid);
            }
        }

        public static PortableRuntimeV2ResourceOwner ForGeneration(WorldGenerationId worldGenerationId)
        {
            if (!worldGenerationId.IsValid)
                throw new ArgumentException("Generation-owned resources require a valid WorldGenerationId.", "worldGenerationId");
            return new PortableRuntimeV2ResourceOwner(
                PortableRuntimeV2OwnershipKind.GenerationOwned,
                worldGenerationId);
        }

        public static PortableRuntimeV2ResourceOwner SharedImmutable
        {
            get
            {
                return new PortableRuntimeV2ResourceOwner(
                    PortableRuntimeV2OwnershipKind.SharedImmutable,
                    WorldGenerationId.Shared);
            }
        }

        public bool Equals(PortableRuntimeV2ResourceOwner other)
        {
            return kind == other.kind && worldGenerationId == other.worldGenerationId;
        }

        public override bool Equals(object obj)
        {
            return obj is PortableRuntimeV2ResourceOwner && Equals((PortableRuntimeV2ResourceOwner)obj);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                return ((int)kind * 397) ^ worldGenerationId.GetHashCode();
            }
        }

        public static bool operator ==(PortableRuntimeV2ResourceOwner left, PortableRuntimeV2ResourceOwner right)
        {
            return left.Equals(right);
        }

        public static bool operator !=(PortableRuntimeV2ResourceOwner left, PortableRuntimeV2ResourceOwner right)
        {
            return !left.Equals(right);
        }
    }

    /// <summary>
    /// A balanced lease returned by the ownership registry. Releasing a copy
    /// twice is detected by the registry.
    /// </summary>
    [Serializable]
    public struct PortableRuntimeV2ResourceLease
    {
        private readonly ulong leaseId;
        private readonly PortableRuntimeV2ResourceKey resourceKey;
        private readonly PortableRuntimeV2ResourceCategory category;
        private readonly PortableRuntimeV2ResourceOwner owner;

        internal PortableRuntimeV2ResourceLease(
            ulong leaseId,
            PortableRuntimeV2ResourceKey resourceKey,
            PortableRuntimeV2ResourceCategory category,
            PortableRuntimeV2ResourceOwner owner)
        {
            this.leaseId = leaseId;
            this.resourceKey = resourceKey;
            this.category = category;
            this.owner = owner;
        }

        public ulong LeaseId
        {
            get { return leaseId; }
        }

        public PortableRuntimeV2ResourceKey ResourceKey
        {
            get { return resourceKey; }
        }

        public PortableRuntimeV2ResourceCategory Category
        {
            get { return category; }
        }

        public PortableRuntimeV2ResourceOwner Owner
        {
            get { return owner; }
        }

        public bool IsValid
        {
            get { return leaseId != 0; }
        }
    }

    [Serializable]
    public struct PortableRuntimeV2OwnershipSummary
    {
        public int ResourceCount { get; private set; }
        public int LeaseCount { get; private set; }
        public long Bytes { get; private set; }
        public int StaleResourceCount { get; private set; }
        public long StaleBytes { get; private set; }

        public bool IsZero
        {
            get { return ResourceCount == 0 && LeaseCount == 0 && Bytes == 0; }
        }

        internal PortableRuntimeV2OwnershipSummary(
            int resourceCount,
            int leaseCount,
            long bytes,
            int staleResourceCount,
            long staleBytes)
        {
            ResourceCount = resourceCount;
            LeaseCount = leaseCount;
            Bytes = bytes;
            StaleResourceCount = staleResourceCount;
            StaleBytes = staleBytes;
        }
    }

    [Serializable]
    public sealed class PortableRuntimeV2OwnershipSnapshot
    {
        private readonly int[] resourceCountsByCategory;
        private readonly long[] bytesByCategory;

        internal PortableRuntimeV2OwnershipSnapshot(
            WorldGenerationId filterGenerationId,
            bool includesSharedImmutable,
            int resourceCount,
            int leaseCount,
            long bytes,
            int staleResourceCount,
            long staleBytes,
            int[] resourceCountsByCategory,
            long[] bytesByCategory)
        {
            FilterGenerationId = filterGenerationId;
            IncludesSharedImmutable = includesSharedImmutable;
            ResourceCount = resourceCount;
            LeaseCount = leaseCount;
            Bytes = bytes;
            StaleResourceCount = staleResourceCount;
            StaleBytes = staleBytes;
            this.resourceCountsByCategory = resourceCountsByCategory;
            this.bytesByCategory = bytesByCategory;
        }

        public WorldGenerationId FilterGenerationId { get; private set; }
        public bool IncludesSharedImmutable { get; private set; }
        public int ResourceCount { get; private set; }
        public int LeaseCount { get; private set; }
        public long Bytes { get; private set; }
        public int StaleResourceCount { get; private set; }
        public long StaleBytes { get; private set; }

        public int GetResourceCount(PortableRuntimeV2ResourceCategory category)
        {
            ValidateCategory(category);
            return resourceCountsByCategory[(int)category];
        }

        public long GetBytes(PortableRuntimeV2ResourceCategory category)
        {
            ValidateCategory(category);
            return bytesByCategory[(int)category];
        }

        public PortableRuntimeV2OwnershipSummary ToSummary()
        {
            return new PortableRuntimeV2OwnershipSummary(
                ResourceCount,
                LeaseCount,
                Bytes,
                StaleResourceCount,
                StaleBytes);
        }

        private static void ValidateCategory(PortableRuntimeV2ResourceCategory category)
        {
            if ((int)category < 0 || (int)category >= (int)PortableRuntimeV2ResourceCategory.Count)
                throw new ArgumentOutOfRangeException("category");
        }
    }

    /// <summary>
    /// Small generation-aware ownership registry. It accounts only for handles
    /// explicitly acquired through this API; stock objects cannot be registered
    /// as a special case or through Unity instance IDs.
    /// </summary>
    public sealed class PortableRuntimeV2OwnershipRegistry
    {
        private struct ResourceIdentity : IEquatable<ResourceIdentity>
        {
            public PortableRuntimeV2ResourceKey Key;
            public PortableRuntimeV2ResourceCategory Category;

            public ResourceIdentity(PortableRuntimeV2ResourceKey key, PortableRuntimeV2ResourceCategory category)
            {
                Key = key;
                Category = category;
            }

            public bool Equals(ResourceIdentity other)
            {
                return Key == other.Key && Category == other.Category;
            }

            public override bool Equals(object obj)
            {
                return obj is ResourceIdentity && Equals((ResourceIdentity)obj);
            }

            public override int GetHashCode()
            {
                unchecked
                {
                    return (Key.GetHashCode() * 397) ^ (int)Category;
                }
            }
        }

        private sealed class ResourceEntry
        {
            public ResourceIdentity Identity;
            public PortableRuntimeV2ResourceOwner Owner;
            public long Bytes;
            public int ReferenceCount;
        }

        private struct LeaseEntry
        {
            public ResourceIdentity Identity;

            public LeaseEntry(ResourceIdentity identity)
            {
                Identity = identity;
            }
        }

        private readonly Dictionary<ResourceIdentity, ResourceEntry> resources =
            new Dictionary<ResourceIdentity, ResourceEntry>();
        private readonly Dictionary<ulong, LeaseEntry> leases =
            new Dictionary<ulong, LeaseEntry>();
        private ulong nextLeaseId = 1;

        public PortableRuntimeV2ResourceLease Acquire(
            PortableRuntimeV2ResourceKey resourceKey,
            PortableRuntimeV2ResourceCategory category,
            PortableRuntimeV2ResourceOwner owner,
            long bytes)
        {
            ValidateCategory(category);
            if (!resourceKey.IsValid)
                throw new ArgumentException("A resource lease requires a valid resource key.", "resourceKey");
            if (!owner.IsValid)
                throw new ArgumentException("A resource lease requires an explicit V2 owner.", "owner");
            if (bytes < 0)
                throw new ArgumentOutOfRangeException("bytes");

            ResourceIdentity identity = new ResourceIdentity(resourceKey, category);
            ResourceEntry entry;
            if (resources.TryGetValue(identity, out entry))
            {
                if (entry.Owner != owner)
                    throw new InvalidOperationException("A V2 resource cannot be shared across different owners.");
                if (entry.Bytes != bytes)
                    throw new InvalidOperationException("A V2 resource cannot change its accounted byte size while leased.");
                entry.ReferenceCount = checked(entry.ReferenceCount + 1);
            }
            else
            {
                entry = new ResourceEntry
                {
                    Identity = identity,
                    Owner = owner,
                    Bytes = bytes,
                    ReferenceCount = 1,
                };
                resources.Add(identity, entry);
            }

            ulong leaseId = NextLeaseId();
            leases.Add(leaseId, new LeaseEntry(identity));
            return new PortableRuntimeV2ResourceLease(leaseId, resourceKey, category, owner);
        }

        public void Release(PortableRuntimeV2ResourceLease lease)
        {
            if (!lease.IsValid)
                throw new InvalidOperationException("Cannot release an invalid V2 resource lease.");

            LeaseEntry leaseEntry;
            if (!leases.TryGetValue(lease.LeaseId, out leaseEntry))
                throw new InvalidOperationException("V2 resource lease was already released or is unknown.");

            ResourceEntry resourceEntry;
            if (!resources.TryGetValue(leaseEntry.Identity, out resourceEntry))
                throw new InvalidOperationException("V2 ownership registry is missing a leased resource entry.");

            if (resourceEntry.Owner != lease.Owner ||
                resourceEntry.Identity.Key != lease.ResourceKey ||
                resourceEntry.Identity.Category != lease.Category)
            {
                throw new InvalidOperationException("V2 resource lease identity does not match its registry entry.");
            }

            if (resourceEntry.ReferenceCount <= 0)
                throw new InvalidOperationException("V2 ownership reference count was already non-positive.");

            leases.Remove(lease.LeaseId);
            resourceEntry.ReferenceCount--;
            if (resourceEntry.ReferenceCount == 0)
                resources.Remove(leaseEntry.Identity);
        }

        public bool IsStale(PortableRuntimeV2ResourceLease lease, WorldGenerationId activeGenerationId)
        {
            if (!lease.IsValid)
                throw new InvalidOperationException("Cannot classify an invalid V2 resource lease.");
            LeaseEntry leaseEntry;
            if (!leases.TryGetValue(lease.LeaseId, out leaseEntry))
                throw new InvalidOperationException("V2 resource lease was already released or is unknown.");

            if (leaseEntry.Identity.Key != lease.ResourceKey ||
                leaseEntry.Identity.Category != lease.Category)
            {
                throw new InvalidOperationException("V2 resource lease identity does not match its registry entry.");
            }

            ResourceEntry resourceEntry;
            if (!resources.TryGetValue(leaseEntry.Identity, out resourceEntry) ||
                resourceEntry.Owner != lease.Owner)
            {
                throw new InvalidOperationException("V2 resource lease owner does not match its registry entry.");
            }

            if (lease.Owner.Kind == PortableRuntimeV2OwnershipKind.SharedImmutable)
                return false;
            return !activeGenerationId.IsValid || lease.Owner.WorldGenerationId != activeGenerationId;
        }

        public PortableRuntimeV2OwnershipSnapshot CaptureGenerationSnapshot(
            WorldGenerationId generationId,
            bool includeSharedImmutable = false)
        {
            int[] counts = new int[(int)PortableRuntimeV2ResourceCategory.Count];
            long[] bytesByCategory = new long[(int)PortableRuntimeV2ResourceCategory.Count];
            int resourceCount = 0;
            int leaseCount = 0;
            long bytes = 0;

            foreach (KeyValuePair<ResourceIdentity, ResourceEntry> pair in resources)
            {
                ResourceEntry entry = pair.Value;
                bool selected = entry.Owner.Kind == PortableRuntimeV2OwnershipKind.SharedImmutable
                    ? includeSharedImmutable
                    : generationId.IsValid && entry.Owner.WorldGenerationId == generationId;
                if (!selected)
                    continue;

                resourceCount++;
                counts[(int)entry.Identity.Category]++;
                bytes = checked(bytes + entry.Bytes);
                bytesByCategory[(int)entry.Identity.Category] =
                    checked(bytesByCategory[(int)entry.Identity.Category] + entry.Bytes);
                leaseCount = checked(leaseCount + entry.ReferenceCount);
            }

            return new PortableRuntimeV2OwnershipSnapshot(
                generationId,
                includeSharedImmutable,
                resourceCount,
                leaseCount,
                bytes,
                0,
                0,
                counts,
                bytesByCategory);
        }

        public PortableRuntimeV2OwnershipSnapshot CaptureAllSnapshot(WorldGenerationId activeGenerationId)
        {
            int[] counts = new int[(int)PortableRuntimeV2ResourceCategory.Count];
            long[] bytesByCategory = new long[(int)PortableRuntimeV2ResourceCategory.Count];
            int resourceCount = 0;
            int leaseCount = 0;
            long bytes = 0;
            int staleResourceCount = 0;
            long staleBytes = 0;

            foreach (KeyValuePair<ResourceIdentity, ResourceEntry> pair in resources)
            {
                ResourceEntry entry = pair.Value;
                resourceCount++;
                counts[(int)entry.Identity.Category]++;
                bytes = checked(bytes + entry.Bytes);
                bytesByCategory[(int)entry.Identity.Category] =
                    checked(bytesByCategory[(int)entry.Identity.Category] + entry.Bytes);
                leaseCount = checked(leaseCount + entry.ReferenceCount);

                bool stale = entry.Owner.Kind == PortableRuntimeV2OwnershipKind.GenerationOwned &&
                    (!activeGenerationId.IsValid || entry.Owner.WorldGenerationId != activeGenerationId);
                if (stale)
                {
                    staleResourceCount++;
                    staleBytes = checked(staleBytes + entry.Bytes);
                }
            }

            return new PortableRuntimeV2OwnershipSnapshot(
                WorldGenerationId.Invalid,
                true,
                resourceCount,
                leaseCount,
                bytes,
                staleResourceCount,
                staleBytes,
                counts,
                bytesByCategory);
        }

        public PortableRuntimeV2OwnershipSummary CaptureGenerationSummary(WorldGenerationId generationId)
        {
            return CaptureGenerationSnapshot(generationId, false).ToSummary();
        }

        public PortableRuntimeV2OwnershipSummary CaptureAllSummary(WorldGenerationId activeGenerationId)
        {
            return CaptureAllSnapshot(activeGenerationId).ToSummary();
        }

        private ulong NextLeaseId()
        {
            if (nextLeaseId == 0)
                throw new InvalidOperationException("V2 ownership lease ID overflowed.");
            ulong leaseId = nextLeaseId;
            nextLeaseId++;
            return leaseId;
        }

        private static void ValidateCategory(PortableRuntimeV2ResourceCategory category)
        {
            if ((int)category < 0 || (int)category >= (int)PortableRuntimeV2ResourceCategory.Count)
                throw new ArgumentOutOfRangeException("category");
        }
    }

    /// <summary>
    /// Process-wide development registry. The static façade is a safe no-op in
    /// non-development builds; the instance registry remains available for
    /// contract tests and future isolated owners.
    /// </summary>
    public static class PortableRuntimeV2Ownership
    {
        private static readonly PortableRuntimeV2OwnershipRegistry registry =
            new PortableRuntimeV2OwnershipRegistry();

        public static PortableRuntimeV2ResourceLease Acquire(
            PortableRuntimeV2ResourceKey resourceKey,
            PortableRuntimeV2ResourceCategory category,
            PortableRuntimeV2ResourceOwner owner,
            long bytes)
        {
            if (!PortableRuntimeV2Config.InstrumentationEnabled)
                return default(PortableRuntimeV2ResourceLease);
            return registry.Acquire(resourceKey, category, owner, bytes);
        }

        public static void Release(PortableRuntimeV2ResourceLease lease)
        {
            if (!lease.IsValid)
                return;
            registry.Release(lease);
        }

        public static bool IsStale(PortableRuntimeV2ResourceLease lease, WorldGenerationId activeGenerationId)
        {
            if (!PortableRuntimeV2Config.InstrumentationEnabled)
                return false;
            return registry.IsStale(lease, activeGenerationId);
        }

        public static PortableRuntimeV2OwnershipSnapshot CaptureGenerationSnapshot(
            WorldGenerationId generationId,
            bool includeSharedImmutable = false)
        {
            if (!PortableRuntimeV2Config.InstrumentationEnabled)
                return EmptySnapshot(generationId, includeSharedImmutable);
            return registry.CaptureGenerationSnapshot(generationId, includeSharedImmutable);
        }

        public static PortableRuntimeV2OwnershipSummary CaptureGenerationSummary(WorldGenerationId generationId)
        {
            if (!PortableRuntimeV2Config.InstrumentationEnabled)
                return default(PortableRuntimeV2OwnershipSummary);
            return registry.CaptureGenerationSummary(generationId);
        }

        public static PortableRuntimeV2OwnershipSnapshot CaptureAllSnapshot(WorldGenerationId activeGenerationId)
        {
            if (!PortableRuntimeV2Config.InstrumentationEnabled)
                return EmptySnapshot(WorldGenerationId.Invalid, true);
            return registry.CaptureAllSnapshot(activeGenerationId);
        }

        private static PortableRuntimeV2OwnershipSnapshot EmptySnapshot(
            WorldGenerationId filterGenerationId,
            bool includesSharedImmutable)
        {
            return new PortableRuntimeV2OwnershipSnapshot(
                filterGenerationId,
                includesSharedImmutable,
                0,
                0,
                0,
                0,
                0,
                new int[(int)PortableRuntimeV2ResourceCategory.Count],
                new long[(int)PortableRuntimeV2ResourceCategory.Count]);
        }
    }
}
