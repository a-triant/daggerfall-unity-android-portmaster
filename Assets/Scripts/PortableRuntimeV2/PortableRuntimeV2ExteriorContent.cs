using System;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    /// <summary>
    /// The only exterior visual season consumed by the selected T2 runtime
    /// representation. Spring and Fall intentionally collapse into Summer.
    /// </summary>
    public enum PortableRuntimeV2ExteriorSeason : byte
    {
        Unknown = 0,
        SummerEffective = 1,
        Winter = 2,
    }

    [Serializable]
    public struct PortableRuntimeV2ExteriorVisualContentRevision :
        IEquatable<PortableRuntimeV2ExteriorVisualContentRevision>,
        IComparable<PortableRuntimeV2ExteriorVisualContentRevision>
    {
        private readonly ulong value;

        public PortableRuntimeV2ExteriorVisualContentRevision(ulong value)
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

        public int CompareTo(PortableRuntimeV2ExteriorVisualContentRevision other)
        {
            return value.CompareTo(other.value);
        }

        public bool Equals(PortableRuntimeV2ExteriorVisualContentRevision other)
        {
            return value == other.value;
        }

        public override bool Equals(object obj)
        {
            return obj is PortableRuntimeV2ExteriorVisualContentRevision &&
                Equals((PortableRuntimeV2ExteriorVisualContentRevision)obj);
        }

        public override int GetHashCode()
        {
            return unchecked((int)(value ^ (value >> 32)));
        }

        public override string ToString()
        {
            return value.ToString();
        }

        public static bool operator ==(
            PortableRuntimeV2ExteriorVisualContentRevision left,
            PortableRuntimeV2ExteriorVisualContentRevision right)
        {
            return left.Equals(right);
        }

        public static bool operator !=(
            PortableRuntimeV2ExteriorVisualContentRevision left,
            PortableRuntimeV2ExteriorVisualContentRevision right)
        {
            return !left.Equals(right);
        }
    }

    /// <summary>
    /// Token shared by the shadow manager and a prepared T2 payload. World
    /// identity and visibility remain separate from the two-state exterior
    /// content revision so ordinary visibility movement does not rebuild a
    /// local mesh or immutable texture.
    /// </summary>
    [Serializable]
    public struct PortableRuntimeV2ExteriorVisualContentToken : IEquatable<PortableRuntimeV2ExteriorVisualContentToken>
    {
        private readonly PortableRuntimeV2GenerationToken generationToken;
        private readonly PortableRuntimeV2ExteriorSeason effectiveSeason;
        private readonly PortableRuntimeV2ExteriorVisualContentRevision contentRevision;

        public PortableRuntimeV2ExteriorVisualContentToken(
            PortableRuntimeV2GenerationToken generationToken,
            PortableRuntimeV2ExteriorSeason effectiveSeason,
            PortableRuntimeV2ExteriorVisualContentRevision contentRevision)
        {
            this.generationToken = generationToken;
            this.effectiveSeason = effectiveSeason;
            this.contentRevision = contentRevision;
        }

        public PortableRuntimeV2GenerationToken GenerationToken
        {
            get { return generationToken; }
        }

        public PortableRuntimeV2ExteriorSeason EffectiveSeason
        {
            get { return effectiveSeason; }
        }

        public PortableRuntimeV2ExteriorVisualContentRevision ContentRevision
        {
            get { return contentRevision; }
        }

        public bool IsValid
        {
            get
            {
                return generationToken.IsValid &&
                    generationToken.VisibilityRevision.IsValid &&
                    effectiveSeason != PortableRuntimeV2ExteriorSeason.Unknown &&
                    contentRevision.IsValid;
            }
        }

        public bool HasSameWorldAndContentEpoch(PortableRuntimeV2ExteriorVisualContentToken other)
        {
            return generationToken.WorldGenerationId == other.generationToken.WorldGenerationId &&
                effectiveSeason == other.effectiveSeason &&
                contentRevision == other.contentRevision;
        }

        public bool HasSameVisibility(PortableRuntimeV2ExteriorVisualContentToken other)
        {
            return generationToken.VisibilityRevision == other.generationToken.VisibilityRevision;
        }

        public bool Equals(PortableRuntimeV2ExteriorVisualContentToken other)
        {
            return generationToken == other.generationToken &&
                effectiveSeason == other.effectiveSeason &&
                contentRevision == other.contentRevision;
        }

        public override bool Equals(object obj)
        {
            return obj is PortableRuntimeV2ExteriorVisualContentToken &&
                Equals((PortableRuntimeV2ExteriorVisualContentToken)obj);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = generationToken.GetHashCode();
                hash = (hash * 397) ^ (int)effectiveSeason;
                return (hash * 397) ^ contentRevision.GetHashCode();
            }
        }

        public static bool operator ==(
            PortableRuntimeV2ExteriorVisualContentToken left,
            PortableRuntimeV2ExteriorVisualContentToken right)
        {
            return left.Equals(right);
        }

        public static bool operator !=(
            PortableRuntimeV2ExteriorVisualContentToken left,
            PortableRuntimeV2ExteriorVisualContentToken right)
        {
            return !left.Equals(right);
        }
    }

    public static class PortableRuntimeV2ExteriorSeasonRules
    {
        public static PortableRuntimeV2ExteriorSeason FromMonth(int month)
        {
            if (month < 0 || month >= 12)
                throw new ArgumentOutOfRangeException("month");

            return month == 11 || month <= 1
                ? PortableRuntimeV2ExteriorSeason.Winter
                : PortableRuntimeV2ExteriorSeason.SummerEffective;
        }
    }

    /// <summary>
    /// Pure, deterministic content-revision state. It is intentionally usable
    /// without Unity lifecycle objects so the month-bucket contract can be
    /// tested without changing world time.
    /// </summary>
    public sealed class PortableRuntimeV2ExteriorVisualContentTracker
    {
        private PortableRuntimeV2ExteriorSeason currentSeason = PortableRuntimeV2ExteriorSeason.Unknown;
        private PortableRuntimeV2ExteriorVisualContentRevision currentRevision;

        public PortableRuntimeV2ExteriorSeason CurrentSeason
        {
            get { return currentSeason; }
        }

        public PortableRuntimeV2ExteriorVisualContentRevision CurrentRevision
        {
            get { return currentRevision; }
        }

        public bool HasSeason
        {
            get { return currentSeason != PortableRuntimeV2ExteriorSeason.Unknown; }
        }

        public bool ObserveMonth(int month)
        {
            return ObserveEffectiveSeason(PortableRuntimeV2ExteriorSeasonRules.FromMonth(month));
        }

        public bool ObserveEffectiveSeason(PortableRuntimeV2ExteriorSeason season)
        {
            if (season == PortableRuntimeV2ExteriorSeason.Unknown)
                throw new ArgumentException("An effective exterior season is required.", "season");

            if (currentSeason == season)
                return false;

            currentSeason = season;
            ulong nextValue;
            try
            {
                nextValue = checked(currentRevision.Value + 1UL);
            }
            catch (OverflowException)
            {
                throw new InvalidOperationException("ExteriorVisualContentRevision overflowed.");
            }
            currentRevision = new PortableRuntimeV2ExteriorVisualContentRevision(nextValue);
            return true;
        }

        public PortableRuntimeV2ExteriorVisualContentToken Capture(
            PortableRuntimeV2GenerationToken generationToken)
        {
            return new PortableRuntimeV2ExteriorVisualContentToken(
                generationToken,
                currentSeason,
                currentRevision);
        }
    }
}
