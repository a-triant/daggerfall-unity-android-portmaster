using System;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    public enum PortableRuntimeV2WorldGenerationReason : byte
    {
        Unknown = 0,
        InitialWorldContextReady = 1,
        NewGameReconstruction = 2,
        SaveLoadReconstruction = 3,
        EnterBuildingInterior = 4,
        LeaveBuildingInterior = 5,
        EnterDungeon = 6,
        LeaveDungeon = 7,
        ExteriorMapContextReplacement = 8,
        ExplicitRendererReset = 9,
        Count = 10,
    }

    public enum PortableRuntimeV2VisibilityReason : byte
    {
        Unknown = 0,
        WorldGenerationChanged = 1,
        TerrainWindowUpdate = 2,
        FloatingOriginChange = 3,
        ExplicitVisibilityRefresh = 4,
        Count = 5,
    }

    /// <summary>
    /// Monotonic major world-context identity. Zero is invalid/shared and is
    /// never issued by the generation tracker.
    /// </summary>
    [Serializable]
    public struct WorldGenerationId : IEquatable<WorldGenerationId>, IComparable<WorldGenerationId>
    {
        private readonly ulong value;

        public WorldGenerationId(ulong value)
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

        public static WorldGenerationId Invalid
        {
            get { return new WorldGenerationId(0); }
        }

        /// <summary>
        /// Sentinel used only with SharedImmutable ownership. It is not an active generation.
        /// </summary>
        public static WorldGenerationId Shared
        {
            get { return Invalid; }
        }

        public int CompareTo(WorldGenerationId other)
        {
            return value.CompareTo(other.value);
        }

        public bool Equals(WorldGenerationId other)
        {
            return value == other.value;
        }

        public override bool Equals(object obj)
        {
            return obj is WorldGenerationId && Equals((WorldGenerationId)obj);
        }

        public override int GetHashCode()
        {
            return unchecked((int)(value ^ (value >> 32)));
        }

        public override string ToString()
        {
            return value.ToString();
        }

        public static bool operator ==(WorldGenerationId left, WorldGenerationId right)
        {
            return left.Equals(right);
        }

        public static bool operator !=(WorldGenerationId left, WorldGenerationId right)
        {
            return !left.Equals(right);
        }

        public static bool operator <(WorldGenerationId left, WorldGenerationId right)
        {
            return left.value < right.value;
        }

        public static bool operator >(WorldGenerationId left, WorldGenerationId right)
        {
            return left.value > right.value;
        }
    }

    /// <summary>
    /// Monotonic small streaming/visibility revision. It does not replace a
    /// WorldGenerationId and does not invalidate the whole world context.
    /// </summary>
    [Serializable]
    public struct VisibilityRevision : IEquatable<VisibilityRevision>, IComparable<VisibilityRevision>
    {
        private readonly ulong value;

        public VisibilityRevision(ulong value)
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

        public int CompareTo(VisibilityRevision other)
        {
            return value.CompareTo(other.value);
        }

        public bool Equals(VisibilityRevision other)
        {
            return value == other.value;
        }

        public override bool Equals(object obj)
        {
            return obj is VisibilityRevision && Equals((VisibilityRevision)obj);
        }

        public override int GetHashCode()
        {
            return unchecked((int)(value ^ (value >> 32)));
        }

        public override string ToString()
        {
            return value.ToString();
        }

        public static bool operator ==(VisibilityRevision left, VisibilityRevision right)
        {
            return left.Equals(right);
        }

        public static bool operator !=(VisibilityRevision left, VisibilityRevision right)
        {
            return !left.Equals(right);
        }

        public static bool operator <(VisibilityRevision left, VisibilityRevision right)
        {
            return left.value < right.value;
        }

        public static bool operator >(VisibilityRevision left, VisibilityRevision right)
        {
            return left.value > right.value;
        }
    }

    [Serializable]
    public struct PortableRuntimeV2GenerationToken : IEquatable<PortableRuntimeV2GenerationToken>
    {
        private readonly WorldGenerationId worldGenerationId;
        private readonly VisibilityRevision visibilityRevision;

        public PortableRuntimeV2GenerationToken(WorldGenerationId worldGenerationId, VisibilityRevision visibilityRevision)
        {
            this.worldGenerationId = worldGenerationId;
            this.visibilityRevision = visibilityRevision;
        }

        public WorldGenerationId WorldGenerationId
        {
            get { return worldGenerationId; }
        }

        public VisibilityRevision VisibilityRevision
        {
            get { return visibilityRevision; }
        }

        public bool IsValid
        {
            get { return worldGenerationId.IsValid; }
        }

        public bool Equals(PortableRuntimeV2GenerationToken other)
        {
            return worldGenerationId == other.worldGenerationId &&
                visibilityRevision == other.visibilityRevision;
        }

        public override bool Equals(object obj)
        {
            return obj is PortableRuntimeV2GenerationToken && Equals((PortableRuntimeV2GenerationToken)obj);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                return (worldGenerationId.GetHashCode() * 397) ^ visibilityRevision.GetHashCode();
            }
        }

        public static bool operator ==(PortableRuntimeV2GenerationToken left, PortableRuntimeV2GenerationToken right)
        {
            return left.Equals(right);
        }

        public static bool operator !=(PortableRuntimeV2GenerationToken left, PortableRuntimeV2GenerationToken right)
        {
            return !left.Equals(right);
        }
    }

    [Serializable]
    public struct PortableRuntimeV2WorldGenerationChange
    {
        public WorldGenerationId PreviousWorldGenerationId { get; private set; }
        public WorldGenerationId WorldGenerationId { get; private set; }
        public VisibilityRevision PreviousVisibilityRevision { get; private set; }
        public VisibilityRevision VisibilityRevision { get; private set; }
        public PortableRuntimeV2WorldGenerationReason Reason { get; private set; }
        public double TimestampSeconds { get; private set; }

        public bool HasChanged
        {
            get { return WorldGenerationId.IsValid; }
        }

        public PortableRuntimeV2WorldGenerationChange(
            WorldGenerationId previousWorldGenerationId,
            WorldGenerationId worldGenerationId,
            VisibilityRevision previousVisibilityRevision,
            VisibilityRevision visibilityRevision,
            PortableRuntimeV2WorldGenerationReason reason,
            double timestampSeconds)
        {
            PreviousWorldGenerationId = previousWorldGenerationId;
            WorldGenerationId = worldGenerationId;
            PreviousVisibilityRevision = previousVisibilityRevision;
            VisibilityRevision = visibilityRevision;
            Reason = reason;
            TimestampSeconds = timestampSeconds;
        }
    }

    [Serializable]
    public struct PortableRuntimeV2VisibilityRevisionChange
    {
        public VisibilityRevision PreviousVisibilityRevision { get; private set; }
        public VisibilityRevision VisibilityRevision { get; private set; }
        public WorldGenerationId WorldGenerationId { get; private set; }
        public PortableRuntimeV2VisibilityReason Reason { get; private set; }
        public double TimestampSeconds { get; private set; }

        public bool HasChanged
        {
            get { return VisibilityRevision.IsValid; }
        }

        public PortableRuntimeV2VisibilityRevisionChange(
            VisibilityRevision previousVisibilityRevision,
            VisibilityRevision visibilityRevision,
            WorldGenerationId worldGenerationId,
            PortableRuntimeV2VisibilityReason reason,
            double timestampSeconds)
        {
            PreviousVisibilityRevision = previousVisibilityRevision;
            VisibilityRevision = visibilityRevision;
            WorldGenerationId = worldGenerationId;
            Reason = reason;
            TimestampSeconds = timestampSeconds;
        }
    }

    /// <summary>
    /// Pure state machine for generation/revision contracts. It is independent
    /// of Unity lifecycle and is therefore directly testable without gameplay.
    /// </summary>
    public sealed class PortableRuntimeV2GenerationTracker
    {
        private WorldGenerationId currentWorldGenerationId = WorldGenerationId.Invalid;
        private VisibilityRevision currentVisibilityRevision;

        public WorldGenerationId CurrentWorldGenerationId
        {
            get { return currentWorldGenerationId; }
        }

        public VisibilityRevision CurrentVisibilityRevision
        {
            get { return currentVisibilityRevision; }
        }

        public bool HasWorldGeneration
        {
            get { return currentWorldGenerationId.IsValid; }
        }

        public PortableRuntimeV2GenerationToken CaptureToken()
        {
            return new PortableRuntimeV2GenerationToken(currentWorldGenerationId, currentVisibilityRevision);
        }

        public PortableRuntimeV2WorldGenerationChange AdvanceWorldGeneration(
            PortableRuntimeV2WorldGenerationReason reason,
            double timestampSeconds = 0)
        {
            ValidateWorldGenerationReason(reason);

            ulong nextValue;
            try
            {
                nextValue = checked(currentWorldGenerationId.Value + 1UL);
            }
            catch (OverflowException)
            {
                throw new InvalidOperationException("WorldGenerationId overflowed.");
            }

            VisibilityRevision previousVisibilityRevision = currentVisibilityRevision;
            VisibilityRevision nextVisibilityRevision = AdvanceVisibilityValue();
            WorldGenerationId previousWorldGenerationId = currentWorldGenerationId;
            currentWorldGenerationId = new WorldGenerationId(nextValue);
            currentVisibilityRevision = nextVisibilityRevision;

            return new PortableRuntimeV2WorldGenerationChange(
                previousWorldGenerationId,
                currentWorldGenerationId,
                previousVisibilityRevision,
                currentVisibilityRevision,
                reason,
                timestampSeconds);
        }

        public PortableRuntimeV2VisibilityRevisionChange AdvanceVisibilityRevision(
            PortableRuntimeV2VisibilityReason reason,
            double timestampSeconds = 0)
        {
            ValidateVisibilityReason(reason);

            VisibilityRevision previousVisibilityRevision = currentVisibilityRevision;
            VisibilityRevision nextVisibilityRevision = AdvanceVisibilityValue();
            currentVisibilityRevision = nextVisibilityRevision;

            return new PortableRuntimeV2VisibilityRevisionChange(
                previousVisibilityRevision,
                currentVisibilityRevision,
                currentWorldGenerationId,
                reason,
                timestampSeconds);
        }

        public bool IsCurrentGeneration(PortableRuntimeV2GenerationToken token)
        {
            return token.IsValid && HasWorldGeneration &&
                token.WorldGenerationId == currentWorldGenerationId;
        }

        public bool IsCurrent(PortableRuntimeV2GenerationToken token, bool requireVisibilityRevision)
        {
            if (!IsCurrentGeneration(token))
                return false;
            return !requireVisibilityRevision || token.VisibilityRevision == currentVisibilityRevision;
        }

        private VisibilityRevision AdvanceVisibilityValue()
        {
            ulong nextValue;
            try
            {
                nextValue = checked(currentVisibilityRevision.Value + 1UL);
            }
            catch (OverflowException)
            {
                throw new InvalidOperationException("VisibilityRevision overflowed.");
            }
            return new VisibilityRevision(nextValue);
        }

        private static void ValidateWorldGenerationReason(PortableRuntimeV2WorldGenerationReason reason)
        {
            if ((int)reason <= (int)PortableRuntimeV2WorldGenerationReason.Unknown ||
                (int)reason >= (int)PortableRuntimeV2WorldGenerationReason.Count)
                throw new ArgumentException("A world generation change requires an explicit reason.", "reason");
        }

        private static void ValidateVisibilityReason(PortableRuntimeV2VisibilityReason reason)
        {
            if ((int)reason <= (int)PortableRuntimeV2VisibilityReason.Unknown ||
                (int)reason >= (int)PortableRuntimeV2VisibilityReason.Count)
                throw new ArgumentException("A visibility revision change requires an explicit reason.", "reason");
        }
    }

    /// <summary>
    /// Process-wide generation contract. The lifecycle observer is the only
    /// Stage A diagnostics caller; production page preparation can explicitly
    /// opt into generation tokens without enabling that observer or telemetry.
    /// </summary>
    public static class PortableRuntimeV2Generation
    {
        private static readonly PortableRuntimeV2GenerationTracker tracker = new PortableRuntimeV2GenerationTracker();
        private static bool runtimePageBuildTokensEnabled;

        public static event Action<PortableRuntimeV2WorldGenerationChange> WorldGenerationChanged;
        public static event Action<PortableRuntimeV2VisibilityRevisionChange> VisibilityRevisionChanged;

        public static WorldGenerationId CurrentWorldGenerationId
        {
            get { return tracker.CurrentWorldGenerationId; }
        }

        public static VisibilityRevision CurrentVisibilityRevision
        {
            get { return tracker.CurrentVisibilityRevision; }
        }

        public static bool HasWorldGeneration
        {
            get { return tracker.HasWorldGeneration; }
        }

        public static PortableRuntimeV2GenerationToken CaptureToken()
        {
            if (!CanUseGenerationTokens())
                return default(PortableRuntimeV2GenerationToken);
            return tracker.CaptureToken();
        }

        public static bool IsCurrentGeneration(PortableRuntimeV2GenerationToken token)
        {
            return CanUseGenerationTokens() && tracker.IsCurrentGeneration(token);
        }

        public static bool IsCurrent(PortableRuntimeV2GenerationToken token, bool requireVisibilityRevision = false)
        {
            return CanUseGenerationTokens() && tracker.IsCurrent(token, requireVisibilityRevision);
        }

        /// <summary>
        /// Enables the generation contract for the bounded production page
        /// builder without enabling Stage A diagnostics or their observer.
        /// Normal runtimes remain a no-op until a production owner opts in.
        /// </summary>
        public static PortableRuntimeV2GenerationToken EnableRuntimePageBuildTokens()
        {
            runtimePageBuildTokensEnabled = true;
            if (!tracker.HasWorldGeneration)
                AdvanceWorldGeneration(PortableRuntimeV2WorldGenerationReason.InitialWorldContextReady);
            return tracker.CaptureToken();
        }

        /// <summary>
        /// Invalidates outstanding production page-build tokens before the
        /// runtime owner retires its candidate pages.
        /// </summary>
        public static void DisableRuntimePageBuildTokens()
        {
            if (!runtimePageBuildTokensEnabled)
                return;

            if (tracker.HasWorldGeneration)
                tracker.AdvanceWorldGeneration(PortableRuntimeV2WorldGenerationReason.ExplicitRendererReset);
            runtimePageBuildTokensEnabled = false;
        }

        public static PortableRuntimeV2WorldGenerationChange EnsureInitialWorldGeneration(double timestampSeconds = 0)
        {
            if (!CanUseGenerationTokens() || tracker.HasWorldGeneration)
                return default(PortableRuntimeV2WorldGenerationChange);
            return AdvanceWorldGeneration(PortableRuntimeV2WorldGenerationReason.InitialWorldContextReady, timestampSeconds);
        }

        public static PortableRuntimeV2WorldGenerationChange AdvanceWorldGeneration(
            PortableRuntimeV2WorldGenerationReason reason,
            double timestampSeconds = 0)
        {
            if (!CanUseGenerationTokens())
                return default(PortableRuntimeV2WorldGenerationChange);

            bool recordDiagnostics = PortableRuntimeV2Config.InstrumentationEnabled;
            PortableRuntimeV2OwnershipSummary before = recordDiagnostics
                ? PortableRuntimeV2Ownership.CaptureGenerationSummary(tracker.CurrentWorldGenerationId)
                : default(PortableRuntimeV2OwnershipSummary);
            PortableRuntimeV2WorldGenerationChange change = tracker.AdvanceWorldGeneration(reason, timestampSeconds);
            if (!recordDiagnostics)
                return change;

            PortableRuntimeV2OwnershipSummary after = PortableRuntimeV2Ownership.CaptureGenerationSummary(change.WorldGenerationId);

            PortableRuntimeV2Diagnostics.RecordWorldGenerationChanged(change, before, after);
            RaiseWorldGenerationChanged(change);
            return change;
        }

        public static PortableRuntimeV2VisibilityRevisionChange AdvanceVisibilityRevision(
            PortableRuntimeV2VisibilityReason reason,
            double timestampSeconds = 0)
        {
            if (!CanUseGenerationTokens())
                return default(PortableRuntimeV2VisibilityRevisionChange);

            PortableRuntimeV2VisibilityRevisionChange change = tracker.AdvanceVisibilityRevision(reason, timestampSeconds);
            if (PortableRuntimeV2Config.InstrumentationEnabled)
            {
                PortableRuntimeV2Diagnostics.RecordVisibilityRevisionChanged(change);
                RaiseVisibilityRevisionChanged(change);
            }
            return change;
        }

        private static bool CanUseGenerationTokens()
        {
            return PortableRuntimeV2Config.InstrumentationEnabled || runtimePageBuildTokensEnabled;
        }

        private static void RaiseWorldGenerationChanged(PortableRuntimeV2WorldGenerationChange change)
        {
            Action<PortableRuntimeV2WorldGenerationChange> handler = WorldGenerationChanged;
            if (handler == null)
                return;

            try
            {
                handler(change);
            }
            catch (Exception)
            {
                // Stage A observers must never alter stock lifecycle behavior.
                PortableRuntimeV2Diagnostics.RecordObserverError();
            }
        }

        private static void RaiseVisibilityRevisionChanged(PortableRuntimeV2VisibilityRevisionChange change)
        {
            Action<PortableRuntimeV2VisibilityRevisionChange> handler = VisibilityRevisionChanged;
            if (handler == null)
                return;

            try
            {
                handler(change);
            }
            catch (Exception)
            {
                PortableRuntimeV2Diagnostics.RecordObserverError();
            }
        }
    }
}
