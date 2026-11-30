#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Utility;
using UnityEditor;
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2.Editor
{
    [Serializable]
    public sealed class PortableRuntimeV2StageDR2CClimateUse
    {
        public string Climate;
        public int LocationCount;
        public long BlockPlacementCount;
        public int SummerEffectiveIdentityCount;
        public int WinterEffectiveIdentityCount;
        public List<string> SummerIdentityKeys = new List<string>();
        public List<string> WinterIdentityKeys = new List<string>();
    }

    [Serializable]
    public sealed class PortableRuntimeV2StageDR2CSeasonalPair
    {
        public string SourceKey;
        public string Climate;
        public string SummerKey;
        public string WinterKey;
        public ulong SourceContentHash;
        public ulong SummerContentHash;
        public ulong WinterContentHash;
    }

    [Serializable]
    public sealed class PortableRuntimeV2StageDR2CLocationUse
    {
        public string LocationKey;
        public int RegionIndex;
        public int LocationIndex;
        public int MapId;
        public string LocationName;
        public string Climate;
        public List<string> BlockNames = new List<string>();
        public List<PortableRuntimeV2StageDR2CBlockPlacementUse> BlockPlacements =
            new List<PortableRuntimeV2StageDR2CBlockPlacementUse>();
        public List<string> SummerIdentityKeys = new List<string>();
        public List<string> WinterIdentityKeys = new List<string>();
        public List<string> SeasonalPairKeys = new List<string>();
    }

    [Serializable]
    public sealed class PortableRuntimeV2StageDR2CBlockPlacementUse
    {
        public string BlockName;
        public long PlacementCount;
    }

    [Serializable]
    public sealed class PortableRuntimeV2StageDR2CIdentityMip
    {
        public int Level;
        public int Width;
        public int Height;
    }

    [Serializable]
    public sealed class PortableRuntimeV2StageDR2CIdentity
    {
        public string Key;
        public string ResourceKey;
        public int TextureArchive;
        public int TextureRecord;
        public int Frame;
        public int Width;
        public int Height;
        public int MipmapCount;
        public int MaximumLod;
        public ulong ContentHash;
        public string MipChain;
        public string WrapMode;
        public string FilterMode;
        public bool IsSrgb;
        public string AlphaClass;
        public string ClassKey;
        public bool UsedBySummer;
        public bool UsedByWinter;
        public long SummerReferenceCount;
        public long WinterReferenceCount;
        public long SummerTriangleReferences;
        public long WinterTriangleReferences;
        public int TemplateCount;
        public long PlacementCount;
        public bool FixedRectExact;
        public string FirstMismatch;
        public List<string> ClimateSeasonUses = new List<string>();
        public List<PortableRuntimeV2StageDR2CIdentityMip> Mips =
            new List<PortableRuntimeV2StageDR2CIdentityMip>();
    }

    [Serializable]
    public sealed class PortableRuntimeV2StageDR2CTextureClass
    {
        public string ClassKey;
        public int Width;
        public int Height;
        public int MipmapCount;
        public int MaximumLod;
        public string WrapMode;
        public string FilterMode;
        public bool IsSrgb;
        public string AlphaClass;
        public int IdentityCount;
        public long SourceMipTexels;
        public long SourceMipBytesRgba32;
        public bool FixedRectExact;
        public List<string> IdentityKeys = new List<string>();
    }

    [Serializable]
    public sealed class PortableRuntimeV2StageDR2CTemplateUsage
    {
        public string BlockName;
        public int BlockIndex;
        public long PlacementCount;
        public int UniqueLocationCount;
        public int CandidateBucketCount;
        public int CandidateUnitCount;
        public long CandidateTriangleCount;
        public int IncompatibleIdentityCount;
        public int IncompatibleBucketCount;
        public int IncompatibleUnitCount;
        public long IncompatibleTriangleCount;
        public List<string> ClimateBases = new List<string>();
        public List<string> IncompatibleIdentityKeys = new List<string>();
    }

    [Serializable]
    public sealed class PortableRuntimeV2StageDR2CDistribution
    {
        public string Bucket;
        public int TemplateCount;
        public long PlacementCount;
        public double Percentage;
    }

    [Serializable]
    public sealed class PortableRuntimeV2StageDR2CAtlasPagePlan
    {
        public string ClassKey;
        public int IdentityCount;
        public int Dimension;
        public int MipmapCount;
        public long MipTexels;
        public long Rgba32Bytes;
        public bool Impossible;
        public string FailureReason;
        public List<string> IdentityKeys = new List<string>();
    }

    [Serializable]
    public sealed class PortableRuntimeV2StageDR2CH1RmbPlan
    {
        public string Season;
        public string BlockName;
        public int LayoutX;
        public int LayoutY;
        public PortableRuntimeV2StageDR1RendererCoverage Coverage;
        public int OriginalStockBucketCount;
        public int OriginalStockCandidateBucketCount;
        public int OwnedCandidateBucketCount;
        public int UnownedCandidateBucketCount;
        public int AmbiguousCandidateBucketCount;
        public bool OwnershipExact;
        public int CandidateUnitCount;
        public long CandidateTriangleCount;
        public int AtlasPageSubmissions;
        public int NativeNpotSubmissions;
        public int TotalH1Submissions;
        public long AtlasPageRgba32Bytes;
        public long NativeSubmissionRgba32Bytes;
        public long CurrentSeasonTextureMemoryBytes;
        public List<string> NativeIdentityKeys = new List<string>();
        public List<PortableRuntimeV2StageDR2CAtlasPagePlan> AtlasPages =
            new List<PortableRuntimeV2StageDR2CAtlasPagePlan>();

        public string PageDimensions
        {
            get
            {
                List<string> values = new List<string>();
                for (int i = 0; i < AtlasPages.Count; i++)
                {
                    PortableRuntimeV2StageDR2CAtlasPagePlan page = AtlasPages[i];
                    values.Add(string.Format(
                        CultureInfo.InvariantCulture,
                        "{0}:{1}x{1}/mip{2}/ids{3}",
                        page.ClassKey,
                        page.Dimension,
                        page.MipmapCount,
                        page.IdentityCount));
                }
                return string.Join(";", values.ToArray());
            }
        }
    }

    [Serializable]
    public sealed class PortableRuntimeV2StageDR2CH1SeasonPlan
    {
        public string Season;
        public string Climate;
        public int FullRmbCount;
        public int AllRmbCount;
        public int OriginalStockCandidateBuckets;
        public int OwnedCandidateBuckets;
        public int UnownedCandidateBuckets;
        public int AmbiguousCandidateBuckets;
        public bool OwnershipExact;
        public int AtlasPageSubmissions;
        public int NativeNpotSubmissions;
        public int TotalH1Submissions;
        public int ReductionFromStockBuckets;
        public double ReductionPercentage;
        public int MinimumFullRmbSubmissions;
        public int MedianFullRmbSubmissions;
        public double MeanFullRmbSubmissions;
        public int P90FullRmbSubmissions;
        public int MaximumFullRmbSubmissions;
        public string WorstFullRmb;
        public long AllRmbAtlasPageRgba32Bytes;
        public long AllRmbNativeSubmissionBytes;
        public long AllRmbCurrentSeasonTextureBytes;
        public long FullRmbAtlasPageRgba32Bytes;
        public long FullRmbNativeSubmissionBytes;
        public long FullRmbCurrentSeasonTextureBytes;
        public long UniqueNativeSharedRgba32Bytes;
        public long UniqueAtlasCompatibleSourceRgba32Bytes;
        public List<string> UniqueNativeIdentityKeys = new List<string>();
        public List<string> UniqueAtlasIdentityKeys = new List<string>();
        public List<PortableRuntimeV2StageDR2CH1RmbPlan> Rmbs =
            new List<PortableRuntimeV2StageDR2CH1RmbPlan>();
        public List<PortableRuntimeV2StageDR2CH1RmbPlan> FullRmbs =
            new List<PortableRuntimeV2StageDR2CH1RmbPlan>();
    }

    [Serializable]
    public sealed class PortableRuntimeV2StageDR2CTargetPlan
    {
        public string Purpose;
        public string BlockName;
        public int LayoutX;
        public int LayoutY;
        public PortableRuntimeV2StageDR1RendererCoverage Coverage;
        public PortableRuntimeV2StageDR2CH1RmbPlan Summer;
        public PortableRuntimeV2StageDR2CH1RmbPlan Winter;
    }

    [Serializable]
    public sealed class PortableRuntimeV2StageDR2CStockSlotOutcomeRow
    {
        public string BlockName;
        public string Climate;
        public string Season;
        public int StockMaterialKey;
        public string EffectiveIdentityKey;
        public string Outcome;
        public long SlotPlacementReferences;
        public long SourceUnitPlacementReferences;
        public long TriangleReferences;
    }

    [Serializable]
    public sealed class PortableRuntimeV2StageDR2CSourceReasonRow
    {
        public string Climate;
        public string Season;
        public string Membership;
        public string SourceClass;
        public string PrimaryReason;
        public string StockBucketOutcome;
        public long SourceUnitPlacementReferences;
        public long TriangleReferences;
        public int RmbTemplateCount;
    }

    [Serializable]
    public sealed class PortableRuntimeV2StageDR2CResult
    {
        public string CensusLabel;
        public string EnumerationMethod;
        public bool EnumerationComplete;
        public bool ClimateClosureComplete;
        public bool EffectiveIdentityClosureComplete;
        public bool FixedRectClassificationComplete;
        public string FailureReason;
        public int RegionCount;
        public int ExteriorLocationCount;
        public long ExteriorBlockPlacementCount;
        public int UniqueExteriorRmbTemplateCount;
        public int TemplateLoadFailureCount;
        public int ClassicSourceIdentityCount;
        public int SummerEffectiveIdentityCount;
        public int WinterEffectiveIdentityCount;
        public int UnionEffectiveIdentityCount;
        public int IntersectionEffectiveIdentityCount;
        public int DecodedEffectiveIdentityCount;
        public int FailedEffectiveIdentityCount;
        public int GlobalTextureClassCount;
        public int GlobalCompatibleIdentityCount;
        public int GlobalIncompatibleIdentityCount;
        public int GlobalIncompatibleClassCount;
        public int GlobalDistinctIncompatibleDimensionCount;
        public long SummerSourceMipBytes;
        public long WinterSourceMipBytes;
        public long UnionSourceMipBytes;
        public long SummerCompatibleSourceMipBytes;
        public long WinterCompatibleSourceMipBytes;
        public long UnionCompatibleSourceMipBytes;
        public long SummerNativeNpotMipBytes;
        public long WinterNativeNpotMipBytes;
        public long UnionNativeNpotMipBytes;
        public long GlobalPhysicalAtlasPageRgba32Bytes;
        public int GlobalPhysicalAtlasPageCount;
        public int GlobalImpossibleAtlasPageCount;
        public int UniqueTemplateCandidateBucketCount;
        public int UniqueTemplateCandidateUnitCount;
        public long UniqueTemplateCandidateTriangleCount;
        public int UniqueTemplateIncompatibleBucketCount;
        public int UniqueTemplateIncompatibleUnitCount;
        public long UniqueTemplateIncompatibleTriangleCount;
        public long PlacementWeightedIncompatibleBucketCount;
        public long PlacementWeightedIncompatibleUnitCount;
        public long PlacementWeightedIncompatibleTriangleCount;
        public string CensusIdentityHash;
        public string NpotSupport;
        public bool NpotCapabilitySufficient;
        public string NpotCapabilityContract;
        public List<PortableRuntimeV2StageDR2CClimateUse> ClimateUses =
            new List<PortableRuntimeV2StageDR2CClimateUse>();
        public List<PortableRuntimeV2StageDR2CSeasonalPair> SeasonalPairs =
            new List<PortableRuntimeV2StageDR2CSeasonalPair>();
        public List<PortableRuntimeV2StageDR2CLocationUse> Locations =
            new List<PortableRuntimeV2StageDR2CLocationUse>();
        public List<PortableRuntimeV2StageDR2CIdentity> Identities =
            new List<PortableRuntimeV2StageDR2CIdentity>();
        public List<PortableRuntimeV2StageDR2CTextureClass> TextureClasses =
            new List<PortableRuntimeV2StageDR2CTextureClass>();
        public List<PortableRuntimeV2StageDR2CTemplateUsage> Templates =
            new List<PortableRuntimeV2StageDR2CTemplateUsage>();
        public List<PortableRuntimeV2StageDR2CDistribution> UniqueTemplateIncompatibleDistribution =
            new List<PortableRuntimeV2StageDR2CDistribution>();
        public List<PortableRuntimeV2StageDR2CDistribution> PlacementWeightedIncompatibleDistribution =
            new List<PortableRuntimeV2StageDR2CDistribution>();
        public List<PortableRuntimeV2StageDR2CAtlasPagePlan> GlobalAtlasPages =
            new List<PortableRuntimeV2StageDR2CAtlasPagePlan>();
        public List<PortableRuntimeV2StageDR2CH1SeasonPlan> H1Seasons =
            new List<PortableRuntimeV2StageDR2CH1SeasonPlan>();
        public List<PortableRuntimeV2StageDR2CTargetPlan> H1Targets =
            new List<PortableRuntimeV2StageDR2CTargetPlan>();
        public bool FullCorpusOutcomeProjectionComplete;
        public string FullCorpusOutcomeProjectionFailure;
        public long FullCorpusStockSlotPlacementReferences;
        public long FullCorpusSourceVisualUnitPlacementReferences;
        public long FullCorpusUnresolvedTemplatePlacementSeasons;
        public long FullCorpusUnresolvedSourceObjectPlacementSeasons;
        public List<PortableRuntimeV2StageDR2CStockSlotOutcomeRow> StockSlotOutcomes =
            new List<PortableRuntimeV2StageDR2CStockSlotOutcomeRow>();
        public List<PortableRuntimeV2StageDR2CSourceReasonRow> SourceReasonHistogram =
            new List<PortableRuntimeV2StageDR2CSourceReasonRow>();

        public string FormatSummary()
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendFormat(
                CultureInfo.InvariantCulture,
                "Stage D-R2C global exterior census: regions={0} locations={1} placements={2} uniqueTemplates={3} templateFailures={4} enumerationComplete={5}",
                RegionCount,
                ExteriorLocationCount,
                ExteriorBlockPlacementCount,
                UniqueExteriorRmbTemplateCount,
                TemplateLoadFailureCount,
                EnumerationComplete);
            sb.AppendLine();
            sb.AppendFormat(
                CultureInfo.InvariantCulture,
                "classicSourceIds={0} summer={1} winter={2} union={3} intersection={4} decoded={5}/{6} climateClosure={7}",
                ClassicSourceIdentityCount,
                SummerEffectiveIdentityCount,
                WinterEffectiveIdentityCount,
                UnionEffectiveIdentityCount,
                IntersectionEffectiveIdentityCount,
                DecodedEffectiveIdentityCount,
                UnionEffectiveIdentityCount - FailedEffectiveIdentityCount,
                ClimateClosureComplete);
            sb.AppendLine();
            sb.AppendFormat(
                CultureInfo.InvariantCulture,
                "fixedRect compatible={0} incompatible={1} classes={2} incompatibleClasses={3} dimensions={4} classificationComplete={5}",
                GlobalCompatibleIdentityCount,
                GlobalIncompatibleIdentityCount,
                GlobalTextureClassCount,
                GlobalIncompatibleClassCount,
                GlobalDistinctIncompatibleDimensionCount,
                FixedRectClassificationComplete);
            sb.AppendLine();
            sb.AppendFormat(
                CultureInfo.InvariantCulture,
                "uniqueTemplate candidates=buckets:{0}/units:{1}/triangles:{2}; incompatible=buckets:{3}/units:{4}/triangles:{5}",
                UniqueTemplateCandidateBucketCount,
                UniqueTemplateCandidateUnitCount,
                UniqueTemplateCandidateTriangleCount,
                UniqueTemplateIncompatibleBucketCount,
                UniqueTemplateIncompatibleUnitCount,
                UniqueTemplateIncompatibleTriangleCount);
            sb.AppendLine();
            sb.AppendFormat(
                CultureInfo.InvariantCulture,
                "NPOT support={0} sufficient={1}; atlasPages={2} impossiblePages={3} atlasBytes={4} nativeUnionBytes={5}",
                NpotSupport,
                NpotCapabilitySufficient,
                GlobalPhysicalAtlasPageCount,
                GlobalImpossibleAtlasPageCount,
                GlobalPhysicalAtlasPageRgba32Bytes,
                UnionNativeNpotMipBytes);
            sb.AppendLine();
            for (int i = 0; i < H1Seasons.Count; i++)
            {
                PortableRuntimeV2StageDR2CH1SeasonPlan season = H1Seasons[i];
                sb.AppendFormat(
                    CultureInfo.InvariantCulture,
                    "H1 {0}: Full30 stockBuckets={1} atlas={2} native={3} total={4} reduction={5} ({6:P2}) min/median/mean/p90/max={7}/{8}/{9:F2}/{10}/{11} ownership={12}/{13} unowned={14} ambiguous={15} exact={16} worst={17}",
                    season.Season,
                    season.OriginalStockCandidateBuckets,
                    season.AtlasPageSubmissions,
                    season.NativeNpotSubmissions,
                    season.TotalH1Submissions,
                    season.ReductionFromStockBuckets,
                    season.ReductionPercentage,
                    season.MinimumFullRmbSubmissions,
                    season.MedianFullRmbSubmissions,
                    season.MeanFullRmbSubmissions,
                    season.P90FullRmbSubmissions,
                    season.MaximumFullRmbSubmissions,
                    season.OwnedCandidateBuckets,
                    season.OriginalStockCandidateBuckets,
                    season.UnownedCandidateBuckets,
                    season.AmbiguousCandidateBuckets,
                    season.OwnershipExact,
                    season.WorstFullRmb);
                sb.AppendLine();
            }
            sb.AppendLine();
            sb.AppendFormat(
                CultureInfo.InvariantCulture,
                "full corpus accounting complete={0} stockSlotUses={1} sourceUnitUses={2} unresolvedTemplateSeasons={3} unresolvedSourceObjectSeasons={4} slotRows={5} reasonRows={6}; fixedRectPageJoin=pending",
                FullCorpusOutcomeProjectionComplete,
                FullCorpusStockSlotPlacementReferences,
                FullCorpusSourceVisualUnitPlacementReferences,
                FullCorpusUnresolvedTemplatePlacementSeasons,
                FullCorpusUnresolvedSourceObjectPlacementSeasons,
                StockSlotOutcomes == null ? 0 : StockSlotOutcomes.Count,
                SourceReasonHistogram == null ? 0 : SourceReasonHistogram.Count);
            return sb.ToString().TrimEnd();
        }
    }

    public static class PortableRuntimeV2StageDR2CRules
    {
        public const string MenuPath =
            "Portable Runtime V2/Stage D-R2C/Run Global Exterior NPOT Census and H1 Model";

        public static string BuildEffectiveKey(int archive, int record, int frame)
        {
            return PortableRuntimeV2StageDR2ACorrectiveClimateRules.BuildStockMaterialKey(
                archive,
                record,
                frame);
        }

        public static string BuildNativeResourceKey(
            string effectiveKey,
            ulong variantHash)
        {
            return string.Format(
                CultureInfo.InvariantCulture,
                "native|{0}|variant=0x{1:X16}",
                effectiveKey ?? string.Empty,
                variantHash);
        }

        public static bool TryMapClimate(
            DFLocation.ClimateBaseType climateType,
            out ClimateBases climate)
        {
            switch (climateType)
            {
                case DFLocation.ClimateBaseType.Desert:
                    climate = ClimateBases.Desert;
                    return true;
                case DFLocation.ClimateBaseType.Mountain:
                    climate = ClimateBases.Mountain;
                    return true;
                case DFLocation.ClimateBaseType.Temperate:
                    climate = ClimateBases.Temperate;
                    return true;
                case DFLocation.ClimateBaseType.Swamp:
                    climate = ClimateBases.Swamp;
                    return true;
                default:
                    climate = ClimateBases.Temperate;
                    return false;
            }
        }

        public static string DistributionBucket(int incompatibleIdentityCount)
        {
            if (incompatibleIdentityCount <= 0) return "0";
            if (incompatibleIdentityCount == 1) return "1";
            if (incompatibleIdentityCount == 2) return "2";
            if (incompatibleIdentityCount == 3) return "3";
            if (incompatibleIdentityCount == 4) return "4";
            return "5+";
        }

        public static int Percentile(IList<int> values, double percentile)
        {
            if (values == null || values.Count == 0)
                return 0;
            List<int> sorted = new List<int>(values);
            sorted.Sort();
            int index = (int)Math.Ceiling(sorted.Count * percentile) - 1;
            index = Math.Max(0, Math.Min(sorted.Count - 1, index));
            return sorted[index];
        }

        public static bool IsNpotCapabilitySufficient(string support)
        {
            return string.Equals(support, "Full", StringComparison.OrdinalIgnoreCase);
        }

        public static bool IsNativeSubmissionExactContract(
            int width,
            int height,
            int mipmapCount,
            TextureWrapMode wrap,
            FilterMode filter,
            bool isSrgb,
            string alphaClass)
        {
            return width > 0 && height > 0 && mipmapCount > 0 &&
                wrap == TextureWrapMode.Repeat &&
                filter == FilterMode.Point &&
                isSrgb &&
                string.Equals(alphaClass, "Opaque", StringComparison.Ordinal);
        }

        public static string BuildMipChainKey(int width, int height, int mipmapCount)
        {
            List<string> values = new List<string>();
            for (int mip = 0; mip < mipmapCount; mip++)
            {
                int mipWidth = PortableRuntimeV2StageDR2ARules.ExpectedMipDimension(width, mip);
                int mipHeight = PortableRuntimeV2StageDR2ARules.ExpectedMipDimension(height, mip);
                values.Add(string.Format(
                    CultureInfo.InvariantCulture,
                    "{0}:{1}x{2}",
                    mip,
                    mipWidth,
                    mipHeight));
            }
            return string.Join(";", values.ToArray());
        }

        public static string BuildClimateSeasonKey(
            ClimateBases climate,
            string season)
        {
            return climate + "/" + (season ?? string.Empty);
        }

        public static bool IsPolicyCandidate(
            PortableRuntimeV2StageDR1SourceVisualUnit unit)
        {
            return PortableRuntimeV2StageDR1Rules.IsPolicyPotential(
                PortableRuntimeV2StageDR1Policy.Policy2_RepeatConditionallyProven,
                unit);
        }

        public static ulong HashStrings(IList<string> values)
        {
            ulong hash = 14695981039346656037UL;
            if (values == null)
                return hash;
            for (int i = 0; i < values.Count; i++)
            {
                string value = values[i] ?? string.Empty;
                for (int c = 0; c < value.Length; c++)
                {
                    hash ^= value[c];
                    hash *= 1099511628211UL;
                }
                hash ^= 10UL;
                hash *= 1099511628211UL;
            }
            return hash;
        }


public static string ClassifyIdentityOutcome(
            PortableRuntimeV2StageDR1CoverageState coverage,
            bool fixedRectExact,
            bool nativeContract,
            bool npotCapabilitySufficient)
        {
            if (!fixedRectExact && npotCapabilitySufficient && nativeContract)
                return "NATIVE_NPOT_CONTRACT_CANDIDATE";

            if (coverage == PortableRuntimeV2StageDR1CoverageState.FullyPotentialV2_IfRepeatProven)
                return "STOCK_RETAINED_REPEAT_MIP_PROOF_PENDING";

            if (fixedRectExact)
                return "FIXED_RECT_ATLAS_CANDIDATE_PAGE_OWNER_JOIN_PENDING";

            return "STOCK_RETAINED_FIXED_RECT_CONTRACT_MISMATCH";
        }
}

    public static class PortableRuntimeV2StageDR2CGlobalCensus
    {
        private sealed class Placement
        {
            public string BlockName;
            public string LocationKey;
            public ClimateBases Climate;
            public string ClimateName;
        }

        private sealed class LocationState
        {
            public string LocationKey;
            public int RegionIndex;
            public int LocationIndex;
            public int MapId;
            public string LocationName;
            public string Climate;
            public HashSet<string> BlockNames = new HashSet<string>(StringComparer.Ordinal);
            public Dictionary<string, long> BlockPlacementCounts =
                new Dictionary<string, long>(StringComparer.Ordinal);
        }

        private sealed class ClimateState
        {
            public string Name;
            public HashSet<string> LocationKeys = new HashSet<string>(StringComparer.Ordinal);
            public HashSet<string> SummerKeys = new HashSet<string>(StringComparer.Ordinal);
            public HashSet<string> WinterKeys = new HashSet<string>(StringComparer.Ordinal);
            public long PlacementCount;
        }

        private sealed class TemplateState
        {
            public string BlockName;
            public PortableRuntimeV2StageDR1RmbAnalysis Analysis;
            public long PlacementCount;
            public HashSet<string> LocationKeys = new HashSet<string>(StringComparer.Ordinal);
            public HashSet<string> ClimateNames = new HashSet<string>(StringComparer.Ordinal);
            public HashSet<string> ReachableEffectiveKeys = new HashSet<string>(StringComparer.Ordinal);
            public Dictionary<string, HashSet<string>> UnitEffectiveKeys =
                new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
            public Dictionary<int, HashSet<string>> BucketEffectiveKeys =
                new Dictionary<int, HashSet<string>>();
            public HashSet<string> IncompatibleEffectiveKeys = new HashSet<string>(StringComparer.Ordinal);
        }

        private sealed class IdentityState
        {
            public string Key;
            public bool Summer;
            public bool Winter;
            public long SummerReferences;
            public long WinterReferences;
            public long SummerTriangles;
            public long WinterTriangles;
            public HashSet<string> Templates = new HashSet<string>(StringComparer.Ordinal);
            public HashSet<string> ClimateSeasonUses = new HashSet<string>(StringComparer.Ordinal);
        }

        private sealed class SeasonalPairState
        {
            public string SourceKey;
            public string Climate;
            public string SummerKey;
            public string WinterKey;
        }

        private const string LastResultSessionStateKey =
            "PortableRuntimeV2.StageDR2C.LastResult";
        private const int LastResultPersistenceVersion = 3;

        [Serializable]
        private sealed class PersistedLastResultEnvelope
        {
            public int SchemaVersion;
            public string PayloadJson;
            public string PayloadSha256;
        }

        private static PortableRuntimeV2StageDR2CResult lastResult;

        public static PortableRuntimeV2StageDR2CResult LastResult
        {
            get
            {
                if (lastResult == null)
                {
                    PortableRuntimeV2StageDR2CResult restored;
                    string error;
                    if (TryRestoreLastResult(out restored, out error))
                        lastResult = restored;
                }
                return lastResult;
            }
        }

        internal static string LastResultSessionStateKeyForTests
        {
            get { return LastResultSessionStateKey; }
        }
        internal static int LastResultPersistenceVersionForTests
        {
            get { return LastResultPersistenceVersion; }
        }


        internal static void ClearLastResultForTests()
        {
            lastResult = null;
            SessionState.EraseString(LastResultSessionStateKey);
        }

        internal static void ClearStaticLastResultForTests()
        {
            lastResult = null;
        }

        internal static bool PersistLastResultForTests(
            PortableRuntimeV2StageDR2CResult result,
            out string error)
        {
            return TryPersistLastResult(result, out error);
        }

        internal static string SerializePersistedResultForTests(
            PortableRuntimeV2StageDR2CResult result,
            int schemaVersion)
        {
            string payload = JsonUtility.ToJson(result);
            return JsonUtility.ToJson(new PersistedLastResultEnvelope
            {
                SchemaVersion = schemaVersion,
                PayloadJson = payload,
                PayloadSha256 = ComputePayloadSha256(payload),
            });
        }

        internal static void SetPersistedLastResultForTests(string envelopeJson)
        {
            lastResult = null;
            if (string.IsNullOrEmpty(envelopeJson))
                SessionState.EraseString(LastResultSessionStateKey);
            else
                SessionState.SetString(LastResultSessionStateKey, envelopeJson);
        }

        internal static bool TryRestoreLastResultForTests(
            out PortableRuntimeV2StageDR2CResult result,
            out string error)
        {
            return TryRestoreLastResult(out result, out error);
        }

        [MenuItem(PortableRuntimeV2StageDR2CRules.MenuPath)]
        public static void RunFromMenu()
        {
            if (EditorApplication.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("Portable Runtime V2 D-R2C census refused to run in or during Play Mode.");
                return;
            }
            lastResult = null;
            SessionState.EraseString(LastResultSessionStateKey);
            try
            {
                lastResult = RunCanonicalAudit();
                string persistenceError;
                if (!TryPersistLastResult(lastResult, out persistenceError))
                {
                    lastResult = null;
                    Debug.LogError(
                        "Portable Runtime V2 D-R2C census result was not persisted: " +
                        persistenceError);
                    return;
                }
                Debug.Log(lastResult.FormatSummary());
            }
            catch (Exception exception)
            {
                lastResult = null;
                SessionState.EraseString(LastResultSessionStateKey);
                Debug.LogError("Portable Runtime V2 D-R2C census failed closed: " + exception);
            }
        }

        private static bool TryPersistLastResult(
            PortableRuntimeV2StageDR2CResult result,
            out string error)
        {
            error = null;
            if (!TryValidatePersistedResult(result, out error))
                return false;

            string payload;
            try
            {
                payload = JsonUtility.ToJson(result);
            }
            catch (Exception exception)
            {
                error = "D-R2C result could not be serialized: " + exception.Message;
                return false;
            }
            if (string.IsNullOrEmpty(payload))
            {
                error = "D-R2C result serialized to an empty payload.";
                return false;
            }

            PersistedLastResultEnvelope envelope = new PersistedLastResultEnvelope
            {
                SchemaVersion = LastResultPersistenceVersion,
                PayloadJson = payload,
                PayloadSha256 = ComputePayloadSha256(payload),
            };
            try
            {
                SessionState.SetString(LastResultSessionStateKey, JsonUtility.ToJson(envelope));
            }
            catch (Exception exception)
            {
                SessionState.EraseString(LastResultSessionStateKey);
                error = "D-R2C result could not be stored in SessionState: " + exception.Message;
                return false;
            }

            PortableRuntimeV2StageDR2CResult restored;
            if (!TryRestoreLastResult(out restored, out error))
            {
                SessionState.EraseString(LastResultSessionStateKey);
                return false;
            }
            return true;
        }

        private static bool TryRestoreLastResult(
            out PortableRuntimeV2StageDR2CResult result,
            out string error)
        {
            result = null;
            error = null;
            string envelopeJson = SessionState.GetString(LastResultSessionStateKey, string.Empty);
            if (string.IsNullOrEmpty(envelopeJson))
            {
                error = "No persisted D-R2C result is available in this Editor session.";
                return false;
            }

            PersistedLastResultEnvelope envelope;
            try
            {
                envelope = JsonUtility.FromJson<PersistedLastResultEnvelope>(envelopeJson);
            }
            catch (Exception exception)
            {
                error = "Persisted D-R2C result envelope could not be decoded: " + exception.Message;
                return false;
            }
            if (envelope == null || envelope.SchemaVersion != LastResultPersistenceVersion)
            {
                error = "Persisted D-R2C result has an unsupported schema version.";
                return false;
            }
            if (string.IsNullOrEmpty(envelope.PayloadJson) ||
                string.IsNullOrEmpty(envelope.PayloadSha256))
            {
                error = "Persisted D-R2C result envelope is incomplete.";
                return false;
            }
            if (!string.Equals(
                    ComputePayloadSha256(envelope.PayloadJson),
                    envelope.PayloadSha256,
                    StringComparison.Ordinal))
            {
                error = "Persisted D-R2C result payload hash does not match.";
                return false;
            }

            try
            {
                result = JsonUtility.FromJson<PortableRuntimeV2StageDR2CResult>(envelope.PayloadJson);
            }
            catch (Exception exception)
            {
                result = null;
                error = "Persisted D-R2C result payload could not be decoded: " + exception.Message;
                return false;
            }
            if (result == null)
            {
                error = "Persisted D-R2C result payload decoded to null.";
                return false;
            }

            // The payload hash authenticates the exact stored bytes. Unity's
            // JsonUtility may normalize valid numeric text while rebuilding
            // the DTO, so textual reserialization is not an integrity gate.
            if (!TryValidatePersistedResult(result, out error))
            {
                result = null;
                return false;
            }
            return true;
        }

        private static string ComputePayloadSha256(string payload)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(payload ?? string.Empty);
            using (SHA256 sha256 = SHA256.Create())
            {
                byte[] hash = sha256.ComputeHash(bytes);
                StringBuilder hex = new StringBuilder(hash.Length * 2);
                for (int i = 0; i < hash.Length; i++)
                    hex.Append(hash[i].ToString("x2", CultureInfo.InvariantCulture));
                return hex.ToString();
            }
        }

        private static bool TryValidatePersistedResult(
            PortableRuntimeV2StageDR2CResult result,
            out string error)
        {
            error = null;
            if (result == null)
                return FailPersistence("Persisted D-R2C result is null.", out error);
            if (!result.EnumerationComplete || !result.ClimateClosureComplete ||
                !result.EffectiveIdentityClosureComplete || !result.FixedRectClassificationComplete)
                return FailPersistence("Persisted D-R2C result is not a complete successful classification.", out error);
            if (!string.IsNullOrEmpty(result.FailureReason))
                return FailPersistence("Persisted D-R2C result carries a failure reason.", out error);
            if (string.IsNullOrEmpty(result.CensusLabel) ||
                string.IsNullOrEmpty(result.EnumerationMethod) ||
                string.IsNullOrEmpty(result.CensusIdentityHash))
                return FailPersistence("Persisted D-R2C result is missing its qualification identity.", out error);
            if (result.SummerEffectiveIdentityCount < 0 || result.WinterEffectiveIdentityCount < 0 ||
                result.IntersectionEffectiveIdentityCount < 0 ||
                result.IntersectionEffectiveIdentityCount > result.SummerEffectiveIdentityCount ||
                result.IntersectionEffectiveIdentityCount > result.WinterEffectiveIdentityCount ||
                result.UnionEffectiveIdentityCount != result.SummerEffectiveIdentityCount +
                    result.WinterEffectiveIdentityCount - result.IntersectionEffectiveIdentityCount ||
                result.DecodedEffectiveIdentityCount + result.FailedEffectiveIdentityCount !=
                    result.UnionEffectiveIdentityCount ||
                result.FailedEffectiveIdentityCount != 0 ||
                result.DecodedEffectiveIdentityCount != result.UnionEffectiveIdentityCount)
                return FailPersistence("Persisted D-R2C identity counts are inconsistent.", out error);

            if (result.Identities == null ||
                result.Identities.Count != result.UnionEffectiveIdentityCount)
                return FailPersistence("Persisted D-R2C identity closure is incomplete.", out error);
            HashSet<string> identityKeys = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < result.Identities.Count; i++)
            {
                PortableRuntimeV2StageDR2CIdentity identity = result.Identities[i];
                if (identity == null || string.IsNullOrEmpty(identity.Key) ||
                    !identityKeys.Add(identity.Key) || identity.ClimateSeasonUses == null ||
                    identity.Mips == null)
                    return FailPersistence("Persisted D-R2C identity rows are incomplete or duplicated.", out error);
            }

            if (result.H1Seasons == null || result.H1Seasons.Count != 2 ||
                result.ClimateUses == null || result.SeasonalPairs == null ||
                result.Locations == null || result.TextureClasses == null ||
                result.Templates == null || result.UniqueTemplateIncompatibleDistribution == null ||
                result.PlacementWeightedIncompatibleDistribution == null ||
                result.GlobalAtlasPages == null || result.H1Targets == null)
                return FailPersistence("Persisted D-R2C classification lists are incomplete.", out error);
            long persistedLocationPlacements = 0;
            HashSet<string> locationKeys = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < result.Locations.Count; i++)
            {
                PortableRuntimeV2StageDR2CLocationUse location = result.Locations[i];
                if (location == null || string.IsNullOrEmpty(location.LocationKey) ||
                    !locationKeys.Add(location.LocationKey) || location.BlockNames == null ||
                    location.BlockPlacements == null ||
                    location.BlockPlacements.Count != location.BlockNames.Count)
                    return FailPersistence("Persisted D-R2C location placement rows are incomplete or duplicated.", out error);

                HashSet<string> blockNames = new HashSet<string>(StringComparer.Ordinal);
                for (int b = 0; b < location.BlockNames.Count; b++)
                {
                    if (string.IsNullOrEmpty(location.BlockNames[b]) ||
                        !blockNames.Add(location.BlockNames[b]))
                        return FailPersistence("Persisted D-R2C location block names are incomplete or duplicated.", out error);
                }

                HashSet<string> countedBlockNames = new HashSet<string>(StringComparer.Ordinal);
                for (int b = 0; b < location.BlockPlacements.Count; b++)
                {
                    PortableRuntimeV2StageDR2CBlockPlacementUse placement = location.BlockPlacements[b];
                    if (placement == null || string.IsNullOrEmpty(placement.BlockName) ||
                        placement.PlacementCount <= 0 || !countedBlockNames.Add(placement.BlockName))
                        return FailPersistence("Persisted D-R2C location block placement counts are incomplete or duplicated.", out error);
                    persistedLocationPlacements += placement.PlacementCount;
                }
                if (!blockNames.SetEquals(countedBlockNames))
                    return FailPersistence("Persisted D-R2C location block placement counts do not match the block-name set.", out error);
            }
            if (result.ExteriorLocationCount != result.Locations.Count ||
                result.ExteriorBlockPlacementCount != persistedLocationPlacements)
                return FailPersistence("Persisted D-R2C location placement totals do not reconcile.", out error);

            if (result.StockSlotOutcomes == null || result.SourceReasonHistogram == null ||
                result.FullCorpusStockSlotPlacementReferences < 0 ||
                result.FullCorpusSourceVisualUnitPlacementReferences < 0 ||
                result.FullCorpusUnresolvedTemplatePlacementSeasons < 0 ||
                result.FullCorpusUnresolvedSourceObjectPlacementSeasons < 0)
                return FailPersistence("Persisted D-R2C full-corpus outcome rows are missing or have negative totals.", out error);

            long persistedStockSlotReferences = 0;
            for (int i = 0; i < result.StockSlotOutcomes.Count; i++)
            {
                PortableRuntimeV2StageDR2CStockSlotOutcomeRow row = result.StockSlotOutcomes[i];
                if (row == null || row.SlotPlacementReferences < 0 ||
                    row.SourceUnitPlacementReferences < 0 || row.TriangleReferences < 0)
                    return FailPersistence("Persisted D-R2C stock-slot outcome rows are incomplete.", out error);
                persistedStockSlotReferences += row.SlotPlacementReferences;
            }

            long persistedSourceUnitReferences = 0;
            for (int i = 0; i < result.SourceReasonHistogram.Count; i++)
            {
                PortableRuntimeV2StageDR2CSourceReasonRow row = result.SourceReasonHistogram[i];
                if (row == null || row.SourceUnitPlacementReferences < 0 ||
                    row.TriangleReferences < 0 || row.RmbTemplateCount < 0)
                    return FailPersistence("Persisted D-R2C source-reason rows are incomplete.", out error);
                persistedSourceUnitReferences += row.SourceUnitPlacementReferences;
            }

            if (persistedStockSlotReferences != result.FullCorpusStockSlotPlacementReferences ||
                persistedSourceUnitReferences != result.FullCorpusSourceVisualUnitPlacementReferences)
                return FailPersistence("Persisted D-R2C full-corpus outcome totals do not reconcile.", out error);

            HashSet<string> seasons = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < result.H1Seasons.Count; i++)
            {
                PortableRuntimeV2StageDR2CH1SeasonPlan season = result.H1Seasons[i];
                if (season == null || string.IsNullOrEmpty(season.Season) ||
                    (season.Season != "Summer" && season.Season != "Winter") ||
                    !seasons.Add(season.Season) || string.IsNullOrEmpty(season.Climate) ||
                    !season.OwnershipExact || season.AllRmbCount != 64 ||
                    season.FullRmbCount != 30 || season.Rmbs == null ||
                    season.Rmbs.Count != 64 || season.FullRmbs == null ||
                    season.FullRmbs.Count != 30)
                    return FailPersistence("Persisted D-R2C H1 season plan is incomplete.", out error);

                HashSet<string> allRmbs = new HashSet<string>(StringComparer.Ordinal);
                HashSet<string> fullRmbs = new HashSet<string>(StringComparer.Ordinal);
                for (int r = 0; r < season.Rmbs.Count; r++)
                {
                    PortableRuntimeV2StageDR2CH1RmbPlan plan = season.Rmbs[r];
                    if (plan == null || plan.Season != season.Season ||
                        string.IsNullOrEmpty(plan.BlockName) ||
                        (plan.Coverage != PortableRuntimeV2StageDR1RendererCoverage.FullyCoverable &&
                         plan.Coverage != PortableRuntimeV2StageDR1RendererCoverage.PartiallyCoverable) ||
                        plan.NativeIdentityKeys == null || plan.AtlasPages == null ||
                        !allRmbs.Add(BuildPersistedRmbIdentity(plan)))
                        return FailPersistence("Persisted D-R2C H1 RMB rows are incomplete or duplicated.", out error);
                    if (plan.Coverage == PortableRuntimeV2StageDR1RendererCoverage.FullyCoverable)
                        fullRmbs.Add(BuildPersistedRmbIdentity(plan));
                    for (int p = 0; p < plan.AtlasPages.Count; p++)
                    {
                        PortableRuntimeV2StageDR2CAtlasPagePlan page = plan.AtlasPages[p];
                        if (page == null || page.IdentityKeys == null)
                            return FailPersistence("Persisted D-R2C atlas page plan is incomplete.", out error);
                    }
                }

                HashSet<string> declaredFullRmbs = new HashSet<string>(StringComparer.Ordinal);
                for (int r = 0; r < season.FullRmbs.Count; r++)
                {
                    PortableRuntimeV2StageDR2CH1RmbPlan plan = season.FullRmbs[r];
                    string identity = plan == null ? string.Empty : BuildPersistedRmbIdentity(plan);
                    if (plan == null || plan.Coverage != PortableRuntimeV2StageDR1RendererCoverage.FullyCoverable ||
                        !declaredFullRmbs.Add(identity))
                        return FailPersistence("Persisted D-R2C Full RMB list is incomplete or duplicated.", out error);
                }
                if (fullRmbs.Count != 30 || allRmbs.Count - fullRmbs.Count != 34 ||
                    !fullRmbs.SetEquals(declaredFullRmbs))
                    return FailPersistence("Persisted D-R2C H1 Full30/Partial34 classification is inconsistent.", out error);
            }
            if (!seasons.Contains("Summer") || !seasons.Contains("Winter"))
                return FailPersistence("Persisted D-R2C result is missing a season plan.", out error);
            return true;
        }

        private static string BuildPersistedRmbIdentity(PortableRuntimeV2StageDR2CH1RmbPlan plan)
        {
            return plan == null
                ? string.Empty
                : PortableRuntimeV2StageDR3CLiveMapping.BuildRmbIdentity(
                    plan.LayoutX,
                    plan.LayoutY,
                    plan.BlockName);
        }

        private static bool FailPersistence(string message, out string error)
        {
            error = message;
            return false;
        }

        public static PortableRuntimeV2StageDR2CResult RunCanonicalAudit()
        {
            if (EditorApplication.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Stage D-R2C requires Play Mode to remain stopped.");

            DaggerfallUnity dfUnity = DaggerfallUnity.Instance;
            if (dfUnity == null || !dfUnity.IsReady || dfUnity.ContentReader == null ||
                !dfUnity.ContentReader.IsReady || dfUnity.MeshReader == null ||
                !dfUnity.MeshReader.IsReady || dfUnity.ContentReader.MapFileReader == null)
                throw new InvalidOperationException("DaggerfallUnity, ContentReader, MeshReader, and MapsFile must be ready.");
            if (DaggerfallUnity.Settings.AssetInjection)
                throw new InvalidOperationException("Stage D-R2C requires AssetInjection=false.");

            PortableRuntimeV2StageDR2CResult result = new PortableRuntimeV2StageDR2CResult
            {
                CensusLabel = "global stock exterior RMB template census",
                EnumerationMethod =
                    "MapsFile.RegionCount -> GetRegion -> every region location -> GetLocation -> ExteriorData.BlockNames; unique block names are analyzed once through the accepted D-R1 ContentReader/MeshReader paths; placement climate is retained separately.",
                RegionCount = dfUnity.ContentReader.MapFileReader.RegionCount,
                NpotSupport = SystemInfo.npotSupport.ToString(),
                NpotCapabilitySufficient = PortableRuntimeV2StageDR2CRules.IsNpotCapabilitySufficient(
                    SystemInfo.npotSupport.ToString()),
                NpotCapabilityContract =
                    "H1 is valid only when Unity reports Full NPOT support; otherwise retain legacy rendering/fail closed. This Editor value is not physical Mali-G31 qualification.",
            };

            Dictionary<string, DFLocation> representatives =
                new Dictionary<string, DFLocation>(StringComparer.Ordinal);
            Dictionary<string, TemplateState> templateStates =
                new Dictionary<string, TemplateState>(StringComparer.Ordinal);
            Dictionary<string, ClimateState> climates =
                new Dictionary<string, ClimateState>(StringComparer.Ordinal);
            Dictionary<string, LocationState> locations =
                new Dictionary<string, LocationState>(StringComparer.Ordinal);
            List<Placement> placements = new List<Placement>();
            Dictionary<string, SeasonalPairState> seasonalPairs =
                new Dictionary<string, SeasonalPairState>(StringComparer.Ordinal);
            HashSet<string> classicSourceKeys = new HashSet<string>(StringComparer.Ordinal);
            bool climateComplete = true;

            EnumerateExterior(
                dfUnity,
                representatives,
                templateStates,
                climates,
                locations,
                placements,
                result,
                ref climateComplete);
            result.ClimateClosureComplete = climateComplete;
            result.UniqueExteriorRmbTemplateCount = representatives.Count;
            result.EnumerationComplete = result.ExteriorLocationCount > 0 &&
                result.ExteriorBlockPlacementCount > 0 &&
                representatives.Count > 0 &&
                result.TemplateLoadFailureCount == 0 &&
                climateComplete;

            List<string> templateNames = new List<string>(representatives.Keys);
            templateNames.Sort(StringComparer.Ordinal);
            if (templateNames.Count == 0)
                throw new InvalidOperationException("No stock exterior RMB templates were enumerated.");

            DFLocation firstLocation = representatives[templateNames[0]];
            PortableRuntimeV2StageDR1CensusResult d1 = new PortableRuntimeV2StageDR1CensusResult
            {
                CensusLabel = "global stock exterior unique RMB template census",
                RegionName = "GLOBAL",
                LocationName = "STOCK_EXTERIOR",
                ExpectedRmbLayoutCount = templateNames.Count,
                Rmbs = new List<PortableRuntimeV2StageDR1RmbAnalysis>(),
            };
            PortableRuntimeV2StageDR1Census.Analyzer analyzer =
                new PortableRuntimeV2StageDR1Census.Analyzer(dfUnity, firstLocation, d1);
            for (int i = 0; i < templateNames.Count; i++)
                analyzer.AnalyzeBlock(templateNames[i], 0, i);
            analyzer.Finish();

            Dictionary<string, PortableRuntimeV2StageDR1RmbAnalysis> analyses =
                new Dictionary<string, PortableRuntimeV2StageDR1RmbAnalysis>(StringComparer.Ordinal);
            for (int i = 0; i < d1.Rmbs.Count; i++)
            {
                PortableRuntimeV2StageDR1RmbAnalysis analysis = d1.Rmbs[i];
                analyses[analysis.BlockName] = analysis;
                TemplateState state = templateStates[analysis.BlockName];
                state.Analysis = analysis;
                if (!analysis.SourceLoadSucceeded)
                    result.TemplateLoadFailureCount++;
                for (int u = 0; u < analysis.CombinerVisualUnits.Length; u++)
                {
                    PortableRuntimeV2StageDR1SourceVisualUnit unit = analysis.CombinerVisualUnits[u];
                    if (!PortableRuntimeV2StageDR2CRules.IsPolicyCandidate(unit))
                        continue;
                    string sourceKey = PortableRuntimeV2StageDR2CRules.BuildEffectiveKey(
                        unit.TextureArchive,
                        unit.TextureRecord,
                        unit.Frame);
                    classicSourceKeys.Add(sourceKey);
                }
            }
            result.ClassicSourceIdentityCount = classicSourceKeys.Count;

            Dictionary<string, IdentityState> identityStates =
                new Dictionary<string, IdentityState>(StringComparer.Ordinal);
            HashSet<string> summerKeys = new HashSet<string>(StringComparer.Ordinal);
            HashSet<string> winterKeys = new HashSet<string>(StringComparer.Ordinal);
            HashSet<string> unionKeys = new HashSet<string>(StringComparer.Ordinal);
            HashSet<string> intersectionKeys;

            for (int i = 0; i < placements.Count; i++)
            {
                Placement placement = placements[i];
                TemplateState template;
                if (!templateStates.TryGetValue(placement.BlockName, out template) ||
                    template.Analysis == null)
                    continue;
                template.LocationKeys.Add(placement.LocationKey);
                template.ClimateNames.Add(placement.ClimateName);
                for (int u = 0; u < template.Analysis.CombinerVisualUnits.Length; u++)
                {
                    PortableRuntimeV2StageDR1SourceVisualUnit unit =
                        template.Analysis.CombinerVisualUnits[u];
                    if (!PortableRuntimeV2StageDR2CRules.IsPolicyCandidate(unit))
                        continue;
                    string summerKey = PortableRuntimeV2StageDR2ACorrectiveClimateRules.BuildEffectiveMaterialKey(
                        unit.TextureArchive,
                        unit.TextureRecord,
                        unit.Frame,
                        placement.Climate,
                        ClimateSeason.Summer);
                    string winterKey = PortableRuntimeV2StageDR2ACorrectiveClimateRules.BuildEffectiveMaterialKey(
                        unit.TextureArchive,
                        unit.TextureRecord,
                        unit.Frame,
                        placement.Climate,
                        ClimateSeason.Winter);
                    AddIdentityUse(
                        identityStates,
                        summerKey,
                        placement,
                        template.BlockName,
                        unit.SourceTriangleCount,
                        true);
                    AddIdentityUse(
                        identityStates,
                        winterKey,
                        placement,
                        template.BlockName,
                        unit.SourceTriangleCount,
                        false);
                    string sourceKey = PortableRuntimeV2StageDR2CRules.BuildEffectiveKey(
                        unit.TextureArchive,
                        unit.TextureRecord,
                        unit.Frame);
                    string pairKey = sourceKey + "|" + placement.ClimateName;
                    SeasonalPairState pair;
                    if (!seasonalPairs.TryGetValue(pairKey, out pair))
                    {
                        pair = new SeasonalPairState
                        {
                            SourceKey = sourceKey,
                            Climate = placement.ClimateName,
                            SummerKey = summerKey,
                            WinterKey = winterKey,
                        };
                        seasonalPairs.Add(pairKey, pair);
                    }
                    summerKeys.Add(summerKey);
                    winterKeys.Add(winterKey);
                    unionKeys.Add(summerKey);
                    unionKeys.Add(winterKey);
                    template.ReachableEffectiveKeys.Add(summerKey);
                    template.ReachableEffectiveKeys.Add(winterKey);
                    AddSetValue(template.UnitEffectiveKeys, unit.VisualUnitId, summerKey);
                    AddSetValue(template.UnitEffectiveKeys, unit.VisualUnitId, winterKey);
                    HashSet<string> bucketKeys;
                    if (!template.BucketEffectiveKeys.TryGetValue(unit.StockMaterialKey, out bucketKeys))
                    {
                        bucketKeys = new HashSet<string>(StringComparer.Ordinal);
                        template.BucketEffectiveKeys.Add(unit.StockMaterialKey, bucketKeys);
                    }
                    bucketKeys.Add(summerKey);
                    bucketKeys.Add(winterKey);
                }
            }

            intersectionKeys = new HashSet<string>(summerKeys, StringComparer.Ordinal);
            intersectionKeys.IntersectWith(winterKeys);
            result.SummerEffectiveIdentityCount = summerKeys.Count;
            result.WinterEffectiveIdentityCount = winterKeys.Count;
            result.UnionEffectiveIdentityCount = unionKeys.Count;
            result.IntersectionEffectiveIdentityCount = intersectionKeys.Count;

            Dictionary<string, PortableRuntimeV2StageDSourcePixels> sources =
                DecodeSources(dfUnity, unionKeys, result);
            result.DecodedEffectiveIdentityCount = sources.Count;
            result.FailedEffectiveIdentityCount = unionKeys.Count - sources.Count;
            result.EffectiveIdentityClosureComplete =
                result.FailedEffectiveIdentityCount == 0 &&
                result.DecodedEffectiveIdentityCount == result.UnionEffectiveIdentityCount;

            Dictionary<string, PortableRuntimeV2StageDR2CIdentity> identityRows =
                BuildIdentityRows(
                    identityStates,
                    sources,
                    summerKeys,
                    winterKeys,
                    unionKeys,
                    result);
            result.FixedRectClassificationComplete =
                result.EffectiveIdentityClosureComplete &&
                identityRows.Count == unionKeys.Count;

            BuildClassRows(identityRows, result);
            BuildTemplateRows(templateStates, analyses, identityRows, result);
            BuildPlacementWeightedRows(placements, templateStates, identityRows, result);
            BuildFullCorpusOutcomeProjection(placements, templateStates, identityRows, result);
            BuildGlobalAtlasPlan(identityRows, unionKeys, result);
            BuildDistributions(templateStates, result);
            BuildClimateRows(climates, result.Identities, result);
            BuildSeasonalPairRows(seasonalPairs, sources, result);
            BuildLocationRows(locations, placements, templateStates, identityRows, result);
            result.CensusIdentityHash = BuildCensusHash(templateStates, identityRows, placements);

            if (!result.EnumerationComplete)
                result.FailureReason = "Authoritative global enumeration or template analysis was incomplete.";
            else if (!result.ClimateClosureComplete)
                result.FailureReason = "At least one exterior location exposed an unknown climate base.";
            else if (!result.EffectiveIdentityClosureComplete)
                result.FailureReason = "At least one stock-reachable effective identity failed the accepted opaque source audit.";

            BuildH1Model(dfUnity, identityRows, result);
            return result;
        }

        private static void EnumerateExterior(
            DaggerfallUnity dfUnity,
            Dictionary<string, DFLocation> representatives,
            Dictionary<string, TemplateState> templateStates,
            Dictionary<string, ClimateState> climates,
            Dictionary<string, LocationState> locations,
            List<Placement> placements,
            PortableRuntimeV2StageDR2CResult result,
            ref bool climateComplete)
        {
            MapsFile maps = dfUnity.ContentReader.MapFileReader;
            HashSet<string> locationKeys = new HashSet<string>(StringComparer.Ordinal);
            for (int regionIndex = 0; regionIndex < maps.RegionCount; regionIndex++)
            {
                DFRegion region = maps.GetRegion(regionIndex);
                for (int locationIndex = 0; locationIndex < (int)region.LocationCount; locationIndex++)
                {
                    DFLocation location = maps.GetLocation(regionIndex, locationIndex);
                    if (!location.Loaded)
                        continue;
                    string[] blockNames = location.Exterior.ExteriorData.BlockNames;
                    int width = location.Exterior.ExteriorData.Width;
                    int height = location.Exterior.ExteriorData.Height;
                    if (blockNames == null || blockNames.Length == 0 || width <= 0 || height <= 0 ||
                        blockNames.Length != width * height)
                        continue;

                    result.ExteriorLocationCount++;
                    string locationKey = string.Format(
                        CultureInfo.InvariantCulture,
                        "{0}:{1}:{2}:{3}",
                        regionIndex,
                        locationIndex,
                        location.MapTableData.MapId,
                        location.Name ?? string.Empty);
                    locationKeys.Add(locationKey);
                    LocationState locationState;
                    if (!locations.TryGetValue(locationKey, out locationState))
                    {
                        locationState = new LocationState
                        {
                            LocationKey = locationKey,
                            RegionIndex = regionIndex,
                            LocationIndex = locationIndex,
                            MapId = location.MapTableData.MapId,
                            LocationName = location.Name ?? string.Empty,
                        };
                        locations.Add(locationKey, locationState);
                    }
                    ClimateBases climate;
                    bool knownClimate = PortableRuntimeV2StageDR2CRules.TryMapClimate(
                        location.Climate.ClimateType,
                        out climate);
                    string climateName = knownClimate
                        ? climate.ToString()
                        : location.Climate.ClimateType.ToString();
                    locationState.Climate = climateName;
                    ClimateState climateState;
                    if (!climates.TryGetValue(climateName, out climateState))
                    {
                        climateState = new ClimateState { Name = climateName };
                        climates.Add(climateName, climateState);
                    }
                    if (climateState.LocationKeys.Add(locationKey))
                        climateState.PlacementCount += 0;
                    if (!knownClimate)
                    {
                        climateComplete = false;
                        continue;
                    }
                    climateState.LocationKeys.Add(locationKey);
                    for (int blockIndex = 0; blockIndex < blockNames.Length; blockIndex++)
                    {
                        string blockName = blockNames[blockIndex];
                        if (string.IsNullOrEmpty(blockName))
                            continue;
                        locationState.BlockNames.Add(blockName);
                        long locationBlockCount;
                        locationState.BlockPlacementCounts.TryGetValue(blockName, out locationBlockCount);
                        locationState.BlockPlacementCounts[blockName] = locationBlockCount + 1L;
                        if (!representatives.ContainsKey(blockName))
                        {
                            representatives.Add(blockName, location);
                            templateStates.Add(
                                blockName,
                                new TemplateState { BlockName = blockName });
                        }
                        TemplateState template = templateStates[blockName];
                        template.PlacementCount++;
                        template.LocationKeys.Add(locationKey);
                        template.ClimateNames.Add(climateName);
                        climateState.PlacementCount++;
                        result.ExteriorBlockPlacementCount++;
                        placements.Add(
                            new Placement
                            {
                                BlockName = blockName,
                                LocationKey = locationKey,
                                Climate = climate,
                                ClimateName = climateName,
                            });
                    }
                }
            }
        }

        private static void AddIdentityUse(
            Dictionary<string, IdentityState> identities,
            string key,
            Placement placement,
            string templateName,
            int triangleCount,
            bool summer)
        {
            IdentityState state;
            if (!identities.TryGetValue(key, out state))
            {
                state = new IdentityState { Key = key };
                identities.Add(key, state);
            }
            state.Templates.Add(templateName);
            state.ClimateSeasonUses.Add(
                PortableRuntimeV2StageDR2CRules.BuildClimateSeasonKey(
                    placement.Climate,
                    summer ? "Summer" : "Winter"));
            if (summer)
            {
                state.Summer = true;
                state.SummerReferences++;
                state.SummerTriangles += triangleCount;
            }
            else
            {
                state.Winter = true;
                state.WinterReferences++;
                state.WinterTriangles += triangleCount;
            }
        }

        private static void AddSetValue(
            Dictionary<string, HashSet<string>> values,
            string key,
            string value)
        {
            HashSet<string> set;
            if (!values.TryGetValue(key, out set))
            {
                set = new HashSet<string>(StringComparer.Ordinal);
                values.Add(key, set);
            }
            set.Add(value);
        }

        private static Dictionary<string, PortableRuntimeV2StageDSourcePixels> DecodeSources(
            DaggerfallUnity dfUnity,
            HashSet<string> unionKeys,
            PortableRuntimeV2StageDR2CResult result)
        {
            Dictionary<string, PortableRuntimeV2StageDSourcePixels> sources =
                new Dictionary<string, PortableRuntimeV2StageDSourcePixels>(StringComparer.Ordinal);
            List<string> ordered = new List<string>(unionKeys);
            ordered.Sort(StringComparer.Ordinal);
            for (int i = 0; i < ordered.Count; i++)
            {
                int archive;
                int record;
                int frame;
                if (!TryParseKey(ordered[i], out archive, out record, out frame))
                {
                    result.FailureReason = "Invalid effective identity key: " + ordered[i];
                    continue;
                }
                PortableRuntimeV2StageDSourcePixels source;
                string reason;
                if (PortableRuntimeV2StageDSourceAudit.TryLoadOpaqueSource(
                    dfUnity,
                    archive,
                    record,
                    frame,
                    out source,
                    out reason))
                {
                    sources[ordered[i]] = source;
                }
                else
                {
                    result.FailureReason = string.IsNullOrEmpty(result.FailureReason)
                        ? "Effective source audit failed for " + ordered[i] + ": " + reason
                        : result.FailureReason;
                }
            }
            return sources;
        }

        private static Dictionary<string, PortableRuntimeV2StageDR2CIdentity> BuildIdentityRows(
            Dictionary<string, IdentityState> identityStates,
            Dictionary<string, PortableRuntimeV2StageDSourcePixels> sources,
            HashSet<string> summerKeys,
            HashSet<string> winterKeys,
            HashSet<string> unionKeys,
            PortableRuntimeV2StageDR2CResult result)
        {
            Dictionary<string, PortableRuntimeV2StageDR2CIdentity> rows =
                new Dictionary<string, PortableRuntimeV2StageDR2CIdentity>(StringComparer.Ordinal);
            List<string> ordered = new List<string>(unionKeys);
            ordered.Sort(StringComparer.Ordinal);
            Dictionary<string, PortableRuntimeV2StageDR2CTextureClass> classRows =
                new Dictionary<string, PortableRuntimeV2StageDR2CTextureClass>(StringComparer.Ordinal);
            for (int i = 0; i < ordered.Count; i++)
            {
                string key = ordered[i];
                PortableRuntimeV2StageDSourcePixels source;
                if (!sources.TryGetValue(key, out source))
                    continue;
                string detail;
                bool fixedRect = PortableRuntimeV2StageDR2BFixedRectRules.IsFixedNormalizedRectExact(
                    source.Width,
                    source.Height,
                    source.SourceMipCount,
                    out detail);
                IdentityState use;
                if (!identityStates.TryGetValue(key, out use))
                    use = new IdentityState { Key = key };
                PortableRuntimeV2StageDR2CIdentity row = new PortableRuntimeV2StageDR2CIdentity
                {
                    Key = key,
                    ResourceKey = PortableRuntimeV2StageDR2CRules.BuildNativeResourceKey(
                        key,
                        source.Identity.EffectiveVariantHash),
                    TextureArchive = source.Identity.TextureArchive,
                    TextureRecord = source.Identity.TextureRecord,
                    Frame = source.Identity.Frame,
                    Width = source.Width,
                    Height = source.Height,
                    MipmapCount = source.SourceMipCount,
                    MaximumLod = source.SourceMipCount - 1,
                    ContentHash = source.ContentHash,
                    MipChain = PortableRuntimeV2StageDR2CRules.BuildMipChainKey(
                        source.Width,
                        source.Height,
                        source.SourceMipCount),
                    WrapMode = source.SourceWrapMode.ToString(),
                    FilterMode = source.SourceFilterMode.ToString(),
                    IsSrgb = source.IsSrgb,
                    AlphaClass = "Opaque",
                    ClassKey = PortableRuntimeV2StageDR2ACorrectiveClimateRules.BuildSourceClassKey(source),
                    UsedBySummer = summerKeys.Contains(key),
                    UsedByWinter = winterKeys.Contains(key),
                    SummerReferenceCount = use.SummerReferences,
                    WinterReferenceCount = use.WinterReferences,
                    SummerTriangleReferences = use.SummerTriangles,
                    WinterTriangleReferences = use.WinterTriangles,
                    TemplateCount = use.Templates.Count,
                    PlacementCount = use.SummerReferences + use.WinterReferences,
                    FixedRectExact = fixedRect,
                    FirstMismatch = detail,
                };
                row.ClimateSeasonUses = new List<string>(use.ClimateSeasonUses);
                row.ClimateSeasonUses.Sort(StringComparer.Ordinal);
                for (int mip = 0; mip < source.SourceMipCount; mip++)
                {
                    row.Mips.Add(
                        new PortableRuntimeV2StageDR2CIdentityMip
                        {
                            Level = mip,
                            Width = PortableRuntimeV2StageDR2ARules.ExpectedMipDimension(source.Width, mip),
                            Height = PortableRuntimeV2StageDR2ARules.ExpectedMipDimension(source.Height, mip),
                        });
                }
                rows.Add(key, row);
                PortableRuntimeV2StageDR2CTextureClass classRow;
                if (!classRows.TryGetValue(row.ClassKey, out classRow))
                {
                    classRow = new PortableRuntimeV2StageDR2CTextureClass
                    {
                        ClassKey = row.ClassKey,
                        Width = row.Width,
                        Height = row.Height,
                        MipmapCount = row.MipmapCount,
                        MaximumLod = row.MaximumLod,
                        WrapMode = row.WrapMode,
                        FilterMode = row.FilterMode,
                        IsSrgb = row.IsSrgb,
                        AlphaClass = row.AlphaClass,
                        FixedRectExact = row.FixedRectExact,
                    };
                    classRows.Add(row.ClassKey, classRow);
                }
                classRow.IdentityCount++;
                classRow.IdentityKeys.Add(key);
                classRow.SourceMipTexels +=
                    PortableRuntimeV2StageDR2ACorrectiveClimateRules.ComputeSourceMipTexels(source);
                classRow.SourceMipBytesRgba32 = classRow.SourceMipTexels * 4L;
            }
            List<string> classKeys = new List<string>(classRows.Keys);
            classKeys.Sort(StringComparer.Ordinal);
            for (int i = 0; i < classKeys.Count; i++)
            {
                classRows[classKeys[i]].IdentityKeys.Sort(StringComparer.Ordinal);
                result.TextureClasses.Add(classRows[classKeys[i]]);
            }
            result.Identities = new List<PortableRuntimeV2StageDR2CIdentity>(rows.Values);
            result.Identities.Sort(CompareIdentityRows);
            return rows;
        }

        private static void BuildSeasonalPairRows(
            Dictionary<string, SeasonalPairState> pairStates,
            Dictionary<string, PortableRuntimeV2StageDSourcePixels> sources,
            PortableRuntimeV2StageDR2CResult result)
        {
            List<string> keys = new List<string>(pairStates.Keys);
            keys.Sort(StringComparer.Ordinal);
            for (int i = 0; i < keys.Count; i++)
            {
                SeasonalPairState state = pairStates[keys[i]];
                PortableRuntimeV2StageDSourcePixels summer;
                PortableRuntimeV2StageDSourcePixels winter;
                if (!sources.TryGetValue(state.SummerKey, out summer) ||
                    !sources.TryGetValue(state.WinterKey, out winter))
                    continue;
                PortableRuntimeV2StageDSourcePixels source;
                bool hasSource = sources.TryGetValue(state.SourceKey, out source);
                result.SeasonalPairs.Add(
                    new PortableRuntimeV2StageDR2CSeasonalPair
                    {
                        SourceKey = state.SourceKey,
                        Climate = state.Climate,
                        SummerKey = state.SummerKey,
                        WinterKey = state.WinterKey,
                        SourceContentHash = hasSource ? source.ContentHash : 0UL,
                        SummerContentHash = summer.ContentHash,
                        WinterContentHash = winter.ContentHash,
                    });
            }
        }

        private static void BuildLocationRows(
            Dictionary<string, LocationState> locations,
            List<Placement> placements,
            Dictionary<string, TemplateState> templates,
            Dictionary<string, PortableRuntimeV2StageDR2CIdentity> identities,
            PortableRuntimeV2StageDR2CResult result)
        {
            Dictionary<string, PortableRuntimeV2StageDR2CLocationUse> rows =
                new Dictionary<string, PortableRuntimeV2StageDR2CLocationUse>(StringComparer.Ordinal);
            Dictionary<string, HashSet<string>> summer =
                new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
            Dictionary<string, HashSet<string>> winter =
                new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
            Dictionary<string, HashSet<string>> seasonalPairs =
                new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
            for (int i = 0; i < placements.Count; i++)
            {
                Placement placement = placements[i];
                TemplateState template;
                if (!templates.TryGetValue(placement.BlockName, out template) ||
                    template == null || template.Analysis == null)
                    continue;
                HashSet<string> summerKeys;
                if (!summer.TryGetValue(placement.LocationKey, out summerKeys))
                {
                    summerKeys = new HashSet<string>(StringComparer.Ordinal);
                    summer.Add(placement.LocationKey, summerKeys);
                }
                HashSet<string> winterKeys;
                if (!winter.TryGetValue(placement.LocationKey, out winterKeys))
                {
                    winterKeys = new HashSet<string>(StringComparer.Ordinal);
                    winter.Add(placement.LocationKey, winterKeys);
                }
                HashSet<string> pairKeys;
                if (!seasonalPairs.TryGetValue(placement.LocationKey, out pairKeys))
                {
                    pairKeys = new HashSet<string>(StringComparer.Ordinal);
                    seasonalPairs.Add(placement.LocationKey, pairKeys);
                }
                for (int u = 0; u < template.Analysis.CombinerVisualUnits.Length; u++)
                {
                    PortableRuntimeV2StageDR1SourceVisualUnit unit =
                        template.Analysis.CombinerVisualUnits[u];
                    if (!PortableRuntimeV2StageDR2CRules.IsPolicyCandidate(unit))
                        continue;
                    summerKeys.Add(
                        PortableRuntimeV2StageDR2ACorrectiveClimateRules.BuildEffectiveMaterialKey(
                            unit.TextureArchive,
                            unit.TextureRecord,
                            unit.Frame,
                            placement.Climate,
                            ClimateSeason.Summer));
                    winterKeys.Add(
                        PortableRuntimeV2StageDR2ACorrectiveClimateRules.BuildEffectiveMaterialKey(
                            unit.TextureArchive,
                            unit.TextureRecord,
                            unit.Frame,
                            placement.Climate,
                            ClimateSeason.Winter));
                    pairKeys.Add(
                        PortableRuntimeV2StageDR2CRules.BuildEffectiveKey(
                            unit.TextureArchive,
                            unit.TextureRecord,
                            unit.Frame) + "|" + placement.ClimateName);
                }
            }
            List<string> locationKeys = new List<string>(locations.Keys);
            locationKeys.Sort(StringComparer.Ordinal);
            for (int i = 0; i < locationKeys.Count; i++)
            {
                LocationState location = locations[locationKeys[i]];
                HashSet<string> summerKeys;
                HashSet<string> winterKeys;
                HashSet<string> pairKeys;
                if (!summer.TryGetValue(location.LocationKey, out summerKeys))
                    summerKeys = new HashSet<string>(StringComparer.Ordinal);
                if (!winter.TryGetValue(location.LocationKey, out winterKeys))
                    winterKeys = new HashSet<string>(StringComparer.Ordinal);
                if (!seasonalPairs.TryGetValue(location.LocationKey, out pairKeys))
                    pairKeys = new HashSet<string>(StringComparer.Ordinal);
                PortableRuntimeV2StageDR2CLocationUse row =
                    new PortableRuntimeV2StageDR2CLocationUse
                    {
                        LocationKey = location.LocationKey,
                        RegionIndex = location.RegionIndex,
                        LocationIndex = location.LocationIndex,
                        MapId = location.MapId,
                        LocationName = location.LocationName,
                        Climate = location.Climate,
                        BlockNames = new List<string>(location.BlockNames),
                        SummerIdentityKeys = new List<string>(summerKeys),
                        WinterIdentityKeys = new List<string>(winterKeys),
                        SeasonalPairKeys = new List<string>(pairKeys),
                    };
                row.BlockNames.Sort(StringComparer.Ordinal);
                List<string> blockNames = new List<string>(location.BlockPlacementCounts.Keys);
                blockNames.Sort(StringComparer.Ordinal);
                for (int b = 0; b < blockNames.Count; b++)
                {
                    row.BlockPlacements.Add(
                        new PortableRuntimeV2StageDR2CBlockPlacementUse
                        {
                            BlockName = blockNames[b],
                            PlacementCount = location.BlockPlacementCounts[blockNames[b]],
                        });
                }
                row.SummerIdentityKeys.Sort(StringComparer.Ordinal);
                row.WinterIdentityKeys.Sort(StringComparer.Ordinal);
                row.SeasonalPairKeys.Sort(StringComparer.Ordinal);
                result.Locations.Add(row);
            }
        }

        private static void BuildClassRows(
            Dictionary<string, PortableRuntimeV2StageDR2CIdentity> rows,
            PortableRuntimeV2StageDR2CResult result)
        {
            result.GlobalTextureClassCount = result.TextureClasses.Count;
            Dictionary<string, bool> incompatibleClasses =
                new Dictionary<string, bool>(StringComparer.Ordinal);
            HashSet<string> incompatibleDimensions = new HashSet<string>(StringComparer.Ordinal);
            long summerBytes = 0;
            long winterBytes = 0;
            long unionBytes = 0;
            long summerCompatible = 0;
            long winterCompatible = 0;
            long unionCompatible = 0;
            long summerNative = 0;
            long winterNative = 0;
            long unionNative = 0;
            for (int i = 0; i < result.Identities.Count; i++)
            {
                PortableRuntimeV2StageDR2CIdentity row = result.Identities[i];
                long bytes = ComputeMipBytes(row.Width, row.Height, row.MipmapCount);
                if (row.UsedBySummer) summerBytes += bytes;
                if (row.UsedByWinter) winterBytes += bytes;
                unionBytes += bytes;
                if (row.FixedRectExact)
                {
                    result.GlobalCompatibleIdentityCount++;
                    if (row.UsedBySummer) summerCompatible += bytes;
                    if (row.UsedByWinter) winterCompatible += bytes;
                    unionCompatible += bytes;
                }
                else
                {
                    result.GlobalIncompatibleIdentityCount++;
                    incompatibleClasses[row.ClassKey] = true;
                    incompatibleDimensions.Add(row.Width + "x" + row.Height);
                    if (row.UsedBySummer) summerNative += bytes;
                    if (row.UsedByWinter) winterNative += bytes;
                    unionNative += bytes;
                }
            }
            for (int i = 0; i < result.TextureClasses.Count; i++)
            {
                PortableRuntimeV2StageDR2CTextureClass row = result.TextureClasses[i];
                if (!row.FixedRectExact)
                    incompatibleClasses[row.ClassKey] = true;
            }
            result.GlobalIncompatibleClassCount = incompatibleClasses.Count;
            result.GlobalDistinctIncompatibleDimensionCount = incompatibleDimensions.Count;
            result.SummerSourceMipBytes = summerBytes;
            result.WinterSourceMipBytes = winterBytes;
            result.UnionSourceMipBytes = unionBytes;
            result.SummerCompatibleSourceMipBytes = summerCompatible;
            result.WinterCompatibleSourceMipBytes = winterCompatible;
            result.UnionCompatibleSourceMipBytes = unionCompatible;
            result.SummerNativeNpotMipBytes = summerNative;
            result.WinterNativeNpotMipBytes = winterNative;
            result.UnionNativeNpotMipBytes = unionNative;
        }

        private static void BuildTemplateRows(
            Dictionary<string, TemplateState> templateStates,
            Dictionary<string, PortableRuntimeV2StageDR1RmbAnalysis> analyses,
            Dictionary<string, PortableRuntimeV2StageDR2CIdentity> identities,
            PortableRuntimeV2StageDR2CResult result)
        {
            List<string> names = new List<string>(templateStates.Keys);
            names.Sort(StringComparer.Ordinal);
            for (int i = 0; i < names.Count; i++)
            {
                TemplateState state = templateStates[names[i]];
                PortableRuntimeV2StageDR1RmbAnalysis analysis;
                if (!analyses.TryGetValue(names[i], out analysis) || analysis == null)
                    continue;
                PortableRuntimeV2StageDR2CTemplateUsage row =
                    new PortableRuntimeV2StageDR2CTemplateUsage
                    {
                        BlockName = names[i],
                        BlockIndex = analysis.BlockIndex,
                        PlacementCount = state.PlacementCount,
                        UniqueLocationCount = state.LocationKeys.Count,
                        CandidateBucketCount = analysis.CombinedMaterialBuckets.Length,
                    };
                for (int u = 0; u < analysis.CombinerVisualUnits.Length; u++)
                {
                    PortableRuntimeV2StageDR1SourceVisualUnit unit = analysis.CombinerVisualUnits[u];
                    if (PortableRuntimeV2StageDR2CRules.IsPolicyCandidate(unit))
                    {
                        row.CandidateUnitCount++;
                        row.CandidateTriangleCount += unit.SourceTriangleCount;
                    }
                }
                row.IncompatibleIdentityKeys = new List<string>(state.IncompatibleEffectiveKeys);
                row.IncompatibleIdentityKeys.Sort(StringComparer.Ordinal);
                row.IncompatibleIdentityCount = row.IncompatibleIdentityKeys.Count;
                for (int b = 0; b < analysis.CombinedMaterialBuckets.Length; b++)
                {
                    HashSet<string> keys;
                    if (!state.BucketEffectiveKeys.TryGetValue(
                        analysis.CombinedMaterialBuckets[b].StockMaterialKey,
                        out keys))
                        continue;
                    if (ContainsIncompatible(keys, identities))
                        row.IncompatibleBucketCount++;
                }
                for (int u = 0; u < analysis.CombinerVisualUnits.Length; u++)
                {
                    PortableRuntimeV2StageDR1SourceVisualUnit unit = analysis.CombinerVisualUnits[u];
                    if (!PortableRuntimeV2StageDR2CRules.IsPolicyCandidate(unit))
                        continue;
                    HashSet<string> keys;
                    if (!state.UnitEffectiveKeys.TryGetValue(unit.VisualUnitId, out keys) ||
                        !ContainsIncompatible(keys, identities))
                        continue;
                    row.IncompatibleUnitCount++;
                    row.IncompatibleTriangleCount += unit.SourceTriangleCount;
                }
                row.ClimateBases = new List<string>(state.ClimateNames);
                row.ClimateBases.Sort(StringComparer.Ordinal);
                result.Templates.Add(row);
                result.UniqueTemplateCandidateBucketCount += row.CandidateBucketCount;
                result.UniqueTemplateCandidateUnitCount += row.CandidateUnitCount;
                result.UniqueTemplateCandidateTriangleCount += row.CandidateTriangleCount;
                result.UniqueTemplateIncompatibleBucketCount += row.IncompatibleBucketCount;
                result.UniqueTemplateIncompatibleUnitCount += row.IncompatibleUnitCount;
                result.UniqueTemplateIncompatibleTriangleCount += row.IncompatibleTriangleCount;
            }
            // Populate the internal incompatible sets after the public rows have been emitted.
            for (int i = 0; i < names.Count; i++)
            {
                TemplateState state = templateStates[names[i]];
                List<string> keys = new List<string>(state.ReachableEffectiveKeys);
                for (int k = 0; k < keys.Count; k++)
                {
                    PortableRuntimeV2StageDR2CIdentity identity;
                    if (identities.TryGetValue(keys[k], out identity) && !identity.FixedRectExact)
                        state.IncompatibleEffectiveKeys.Add(keys[k]);
                }
            }
            // Rebuild rows now that incompatibility sets are populated.
            result.Templates.Clear();
            result.UniqueTemplateCandidateBucketCount = 0;
            result.UniqueTemplateCandidateUnitCount = 0;
            result.UniqueTemplateCandidateTriangleCount = 0;
            result.UniqueTemplateIncompatibleBucketCount = 0;
            result.UniqueTemplateIncompatibleUnitCount = 0;
            result.UniqueTemplateIncompatibleTriangleCount = 0;
            for (int i = 0; i < names.Count; i++)
            {
                TemplateState state = templateStates[names[i]];
                PortableRuntimeV2StageDR1RmbAnalysis analysis = analyses[names[i]];
                PortableRuntimeV2StageDR2CTemplateUsage row =
                    new PortableRuntimeV2StageDR2CTemplateUsage
                    {
                        BlockName = names[i],
                        BlockIndex = analysis.BlockIndex,
                        PlacementCount = state.PlacementCount,
                        UniqueLocationCount = state.LocationKeys.Count,
                        CandidateBucketCount = analysis.CombinedMaterialBuckets.Length,
                        IncompatibleIdentityCount = state.IncompatibleEffectiveKeys.Count,
                        IncompatibleIdentityKeys = new List<string>(state.IncompatibleEffectiveKeys),
                    };
                for (int u = 0; u < analysis.CombinerVisualUnits.Length; u++)
                {
                    PortableRuntimeV2StageDR1SourceVisualUnit unit = analysis.CombinerVisualUnits[u];
                    if (!PortableRuntimeV2StageDR2CRules.IsPolicyCandidate(unit))
                        continue;
                    row.CandidateUnitCount++;
                    row.CandidateTriangleCount += unit.SourceTriangleCount;
                    HashSet<string> keys;
                    if (state.UnitEffectiveKeys.TryGetValue(unit.VisualUnitId, out keys) &&
                        ContainsIncompatible(keys, identities))
                    {
                        row.IncompatibleUnitCount++;
                        row.IncompatibleTriangleCount += unit.SourceTriangleCount;
                    }
                }
                for (int b = 0; b < analysis.CombinedMaterialBuckets.Length; b++)
                {
                    HashSet<string> keys;
                    if (state.BucketEffectiveKeys.TryGetValue(
                        analysis.CombinedMaterialBuckets[b].StockMaterialKey,
                        out keys) && ContainsIncompatible(keys, identities))
                        row.IncompatibleBucketCount++;
                }
                row.IncompatibleIdentityKeys.Sort(StringComparer.Ordinal);
                row.ClimateBases = new List<string>(state.ClimateNames);
                row.ClimateBases.Sort(StringComparer.Ordinal);
                result.Templates.Add(row);
                result.UniqueTemplateCandidateBucketCount += row.CandidateBucketCount;
                result.UniqueTemplateCandidateUnitCount += row.CandidateUnitCount;
                result.UniqueTemplateCandidateTriangleCount += row.CandidateTriangleCount;
                result.UniqueTemplateIncompatibleBucketCount += row.IncompatibleBucketCount;
                result.UniqueTemplateIncompatibleUnitCount += row.IncompatibleUnitCount;
                result.UniqueTemplateIncompatibleTriangleCount += row.IncompatibleTriangleCount;
            }
        }

        private static bool ContainsIncompatible(
            HashSet<string> keys,
            Dictionary<string, PortableRuntimeV2StageDR2CIdentity> identities)
        {
            if (keys == null)
                return false;
            foreach (string key in keys)
            {
                PortableRuntimeV2StageDR2CIdentity identity;
                if (identities.TryGetValue(key, out identity) && !identity.FixedRectExact)
                    return true;
            }
            return false;
        }

        private static void BuildPlacementWeightedRows(
            List<Placement> placements,
            Dictionary<string, TemplateState> templates,
            Dictionary<string, PortableRuntimeV2StageDR2CIdentity> identities,
            PortableRuntimeV2StageDR2CResult result)
        {
            Dictionary<string, int> counts = new Dictionary<string, int>(StringComparer.Ordinal);
            List<int> distribution = new List<int>();
            for (int i = 0; i < placements.Count; i++)
            {
                Placement placement = placements[i];
                TemplateState template;
                if (!templates.TryGetValue(placement.BlockName, out template) || template.Analysis == null)
                    continue;
                HashSet<string> incompatible = new HashSet<string>(StringComparer.Ordinal);
                int bucketCount = 0;
                int unitCount = 0;
                long triangleCount = 0;
                for (int u = 0; u < template.Analysis.CombinerVisualUnits.Length; u++)
                {
                    PortableRuntimeV2StageDR1SourceVisualUnit unit = template.Analysis.CombinerVisualUnits[u];
                    if (!PortableRuntimeV2StageDR2CRules.IsPolicyCandidate(unit))
                        continue;
                    string summerKey = PortableRuntimeV2StageDR2ACorrectiveClimateRules.BuildEffectiveMaterialKey(
                        unit.TextureArchive, unit.TextureRecord, unit.Frame,
                        placement.Climate, ClimateSeason.Summer);
                    string winterKey = PortableRuntimeV2StageDR2ACorrectiveClimateRules.BuildEffectiveMaterialKey(
                        unit.TextureArchive, unit.TextureRecord, unit.Frame,
                        placement.Climate, ClimateSeason.Winter);
                    PortableRuntimeV2StageDR2CIdentity summer;
                    PortableRuntimeV2StageDR2CIdentity winter;
                    if (identities.TryGetValue(summerKey, out summer) && !summer.FixedRectExact)
                        incompatible.Add(summerKey);
                    if (identities.TryGetValue(winterKey, out winter) && !winter.FixedRectExact)
                        incompatible.Add(winterKey);
                    bool unitBad = (identities.ContainsKey(summerKey) && !identities[summerKey].FixedRectExact) ||
                        (identities.ContainsKey(winterKey) && !identities[winterKey].FixedRectExact);
                    if (unitBad)
                    {
                        unitCount++;
                        triangleCount += unit.SourceTriangleCount;
                    }
                }
                HashSet<int> badBuckets = new HashSet<int>();
                for (int b = 0; b < template.Analysis.CombinedMaterialBuckets.Length; b++)
                {
                    PortableRuntimeV2StageDR1CombinedMaterialBucket materialBucket =
                        template.Analysis.CombinedMaterialBuckets[b];
                    for (int u = 0; u < materialBucket.Contributions.Count; u++)
                    {
                        PortableRuntimeV2StageDR1SourceVisualUnit unit = materialBucket.Contributions[u];
                        if (!PortableRuntimeV2StageDR2CRules.IsPolicyCandidate(unit))
                            continue;
                        string summerKey = PortableRuntimeV2StageDR2ACorrectiveClimateRules.BuildEffectiveMaterialKey(
                            unit.TextureArchive, unit.TextureRecord, unit.Frame,
                            placement.Climate, ClimateSeason.Summer);
                        string winterKey = PortableRuntimeV2StageDR2ACorrectiveClimateRules.BuildEffectiveMaterialKey(
                            unit.TextureArchive, unit.TextureRecord, unit.Frame,
                            placement.Climate, ClimateSeason.Winter);
                        if ((identities.ContainsKey(summerKey) && !identities[summerKey].FixedRectExact) ||
                            (identities.ContainsKey(winterKey) && !identities[winterKey].FixedRectExact))
                        {
                            badBuckets.Add(materialBucket.StockMaterialKey);
                            break;
                        }
                    }
                }
                bucketCount = badBuckets.Count;
                int count = incompatible.Count;
                distribution.Add(count);
                string bucket = PortableRuntimeV2StageDR2CRules.DistributionBucket(count);
                int existing;
                counts.TryGetValue(bucket, out existing);
                counts[bucket] = existing + 1;
                result.PlacementWeightedIncompatibleBucketCount += bucketCount;
                result.PlacementWeightedIncompatibleUnitCount += unitCount;
                result.PlacementWeightedIncompatibleTriangleCount += triangleCount;
            }
            List<string> keys = new List<string>(counts.Keys);
            keys.Sort(CompareDistributionBuckets);
            for (int i = 0; i < keys.Count; i++)
            {
                result.PlacementWeightedIncompatibleDistribution.Add(
                    new PortableRuntimeV2StageDR2CDistribution
                    {
                        Bucket = keys[i],
                        TemplateCount = counts[keys[i]],
                        PlacementCount = counts[keys[i]],
                        Percentage = placements.Count == 0 ? 0d : (double)counts[keys[i]] / placements.Count,
                    });
            }
        }

        private static void BuildFullCorpusOutcomeProjection(
            List<Placement> placements,
            Dictionary<string, TemplateState> templates,
            Dictionary<string, PortableRuntimeV2StageDR2CIdentity> identities,
            PortableRuntimeV2StageDR2CResult result)
        {
            result.StockSlotOutcomes.Clear();
            result.SourceReasonHistogram.Clear();
            result.FullCorpusStockSlotPlacementReferences = 0;
            result.FullCorpusSourceVisualUnitPlacementReferences = 0;
            result.FullCorpusUnresolvedTemplatePlacementSeasons = 0;
            result.FullCorpusUnresolvedSourceObjectPlacementSeasons = 0;

            Dictionary<string, PortableRuntimeV2StageDR2CStockSlotOutcomeRow> slotRows =
                new Dictionary<string, PortableRuntimeV2StageDR2CStockSlotOutcomeRow>(StringComparer.Ordinal);
            Dictionary<string, PortableRuntimeV2StageDR2CSourceReasonRow> reasonRows =
                new Dictionary<string, PortableRuntimeV2StageDR2CSourceReasonRow>(StringComparer.Ordinal);
            Dictionary<string, HashSet<string>> reasonTemplates =
                new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
            List<string> failures = new List<string>();
            bool complete = result.EnumerationComplete &&
                result.ClimateClosureComplete &&
                result.EffectiveIdentityClosureComplete &&
                result.FixedRectClassificationComplete;
            long expectedSourceUnitReferences = 0;
            string[] seasonNames = { "Summer", "Winter" };

            if (!result.EnumerationComplete)
                failures.Add("Exterior enumeration or template analysis was incomplete.");
            if (!result.ClimateClosureComplete)
                failures.Add("Unknown climates were skipped by the authoritative census.");
            if (!result.EffectiveIdentityClosureComplete)
                failures.Add("At least one effective texture identity is unresolved.");
            if (!result.FixedRectClassificationComplete)
                failures.Add("Fixed-rectangle classification is incomplete.");

            for (int p = 0; p < placements.Count; p++)
            {
                Placement placement = placements[p];
                TemplateState template;
                if (!templates.TryGetValue(placement.BlockName, out template) ||
                    template == null || template.Analysis == null)
                {
                    result.FullCorpusOutcomeProjectionComplete = false;
                    result.FullCorpusUnresolvedTemplatePlacementSeasons += seasonNames.Length;
                    result.FullCorpusUnresolvedSourceObjectPlacementSeasons += seasonNames.Length;
                    complete = false;
                    continue;
                }

                PortableRuntimeV2StageDR1RmbAnalysis analysis = template.Analysis;
                bool sourceObjectClosureComplete =
                    analysis.SourceObjects != null && analysis.AllVisualUnits != null;
                HashSet<string> sourceObjectUnitIds =
                    new HashSet<string>(StringComparer.Ordinal);
                if (analysis.SourceObjects != null)
                {
                    for (int o = 0; o < analysis.SourceObjects.Length; o++)
                    {
                        PortableRuntimeV2StageDR1SourceObject sourceObject =
                            analysis.SourceObjects[o];
                        if (sourceObject == null || sourceObject.VisualUnits == null)
                        {
                            sourceObjectClosureComplete = false;
                            continue;
                        }

                        for (int u = 0; u < sourceObject.VisualUnits.Count; u++)
                        {
                            PortableRuntimeV2StageDR1SourceVisualUnit unit =
                                sourceObject.VisualUnits[u];
                            if (unit == null || string.IsNullOrEmpty(unit.VisualUnitId) ||
                                !sourceObjectUnitIds.Add(unit.VisualUnitId))
                                sourceObjectClosureComplete = false;
                        }
                    }
                }

                if (analysis.AllVisualUnits != null)
                {
                    HashSet<string> allVisualUnitIds =
                        new HashSet<string>(StringComparer.Ordinal);
                    for (int u = 0; u < analysis.AllVisualUnits.Length; u++)
                    {
                        PortableRuntimeV2StageDR1SourceVisualUnit unit = analysis.AllVisualUnits[u];
                        if (unit == null || string.IsNullOrEmpty(unit.VisualUnitId) ||
                            !allVisualUnitIds.Add(unit.VisualUnitId))
                            sourceObjectClosureComplete = false;
                    }
                    if (!allVisualUnitIds.SetEquals(sourceObjectUnitIds))
                        sourceObjectClosureComplete = false;
                }

                if (!sourceObjectClosureComplete)
                {
                    result.FullCorpusUnresolvedSourceObjectPlacementSeasons += seasonNames.Length;
                    complete = false;
                }

                if (analysis.AllVisualUnits == null || analysis.CombinedMaterialBuckets == null)
                {
                    failures.Add("Template " + placement.BlockName + " has incomplete D-R1 unit or bucket data.");
                    result.FullCorpusUnresolvedTemplatePlacementSeasons += seasonNames.Length;
                    complete = false;
                    continue;
                }

                for (int s = 0; s < seasonNames.Length; s++)
                {
                    ClimateSeason season = s == 0 ? ClimateSeason.Summer : ClimateSeason.Winter;
                    HashSet<string> bucketVisualUnitIds = new HashSet<string>(StringComparer.Ordinal);

                    for (int b = 0; b < analysis.CombinedMaterialBuckets.Length; b++)
                    {
                        PortableRuntimeV2StageDR1CombinedMaterialBucket bucket =
                            analysis.CombinedMaterialBuckets[b];
                        if (bucket == null || bucket.Contributions == null)
                        {
                            failures.Add("Template " + placement.BlockName + " has a null stock material bucket.");
                            complete = false;
                            continue;
                        }

                        string effectiveIdentityKey;
                        string outcome = ClassifyStockSlotOutcome(
                            bucket,
                            placement.Climate,
                            season,
                            identities,
                            result,
                            out effectiveIdentityKey);
                        string slotKey = string.Join(
                            "|",
                            placement.BlockName,
                            placement.ClimateName,
                            seasonNames[s],
                            bucket.StockMaterialKey.ToString(CultureInfo.InvariantCulture),
                            outcome,
                            effectiveIdentityKey ?? string.Empty);
                        PortableRuntimeV2StageDR2CStockSlotOutcomeRow slotRow;
                        if (!slotRows.TryGetValue(slotKey, out slotRow))
                        {
                            slotRow = new PortableRuntimeV2StageDR2CStockSlotOutcomeRow
                            {
                                BlockName = placement.BlockName,
                                Climate = placement.ClimateName,
                                Season = seasonNames[s],
                                StockMaterialKey = bucket.StockMaterialKey,
                                EffectiveIdentityKey = effectiveIdentityKey ?? string.Empty,
                                Outcome = outcome,
                            };
                            slotRows.Add(slotKey, slotRow);
                        }

                        slotRow.SlotPlacementReferences++;
                        slotRow.SourceUnitPlacementReferences += bucket.Contributions.Count;
                        slotRow.TriangleReferences += bucket.TotalTriangles;
                        result.FullCorpusStockSlotPlacementReferences++;

                        for (int c = 0; c < bucket.Contributions.Count; c++)
                        {
                            PortableRuntimeV2StageDR1SourceVisualUnit unit = bucket.Contributions[c];
                            if (unit == null)
                            {
                                failures.Add("Template " + placement.BlockName + " contains a null source contribution.");
                                complete = false;
                                continue;
                            }

                            if (!bucketVisualUnitIds.Add(unit.VisualUnitId ?? string.Empty))
                            {
                                failures.Add("Template " + placement.BlockName + " repeats a D-R1 visual-unit identity.");
                                complete = false;
                            }

                            AccumulateSourceReason(
                                reasonRows,
                                reasonTemplates,
                                placement.ClimateName,
                                seasonNames[s],
                                "CombinedMaterialBucket",
                                unit.OriginalSourceClass.ToString(),
                                GetPrimarySourceReason(unit),
                                outcome,
                                placement.BlockName,
                                unit.SourceTriangleCount);
                            result.FullCorpusSourceVisualUnitPlacementReferences++;
                        }
                    }

                    int localUnitReferences = 0;
                    for (int u = 0; u < analysis.AllVisualUnits.Length; u++)
                    {
                        PortableRuntimeV2StageDR1SourceVisualUnit unit = analysis.AllVisualUnits[u];
                        if (unit == null)
                        {
                            failures.Add("Template " + placement.BlockName + " contains a null D-R1 visual unit.");
                            complete = false;
                            continue;
                        }

                        if (unit.CombinerEligibleContribution &&
                            bucketVisualUnitIds.Contains(unit.VisualUnitId ?? string.Empty))
                        {
                            localUnitReferences++;
                            continue;
                        }

                        bool wasExpectedInCombinedModels = unit.CombinerEligibleContribution;
                        string membership = wasExpectedInCombinedModels
                            ? "CombinedModelsUnmapped"
                            : "StandaloneStock";
                        string outcome = wasExpectedInCombinedModels
                            ? "UNMAPPED_COMBINED_UNIT"
                            : "OUTSIDE_COMBINED_MODELS";
                        if (wasExpectedInCombinedModels)
                        {
                            failures.Add("Template " + placement.BlockName + " has a combiner unit without a stock bucket.");
                            complete = false;
                        }

                        AccumulateSourceReason(
                            reasonRows,
                            reasonTemplates,
                            placement.ClimateName,
                            seasonNames[s],
                            membership,
                            unit.OriginalSourceClass.ToString(),
                            GetPrimarySourceReason(unit),
                            outcome,
                            placement.BlockName,
                            unit.SourceTriangleCount);
                        result.FullCorpusSourceVisualUnitPlacementReferences++;
                        localUnitReferences++;
                    }

                    expectedSourceUnitReferences += analysis.AllVisualUnits.Length;
                    if (localUnitReferences != analysis.AllVisualUnits.Length ||
                        analysis.CombinerVisualUnits == null ||
                        bucketVisualUnitIds.Count != analysis.CombinerVisualUnits.Length)
                    {
                        failures.Add("Template " + placement.BlockName + " source units do not reconcile with its stock buckets.");
                        complete = false;
                    }
                }
            }

            if (result.FullCorpusUnresolvedSourceObjectPlacementSeasons > 0)
            {
                failures.Add("D-R1 source-object visual-unit closure is incomplete for one or more placement-seasons.");
                complete = false;
            }

            foreach (KeyValuePair<string, PortableRuntimeV2StageDR2CStockSlotOutcomeRow> pair in slotRows)
                result.StockSlotOutcomes.Add(pair.Value);
            foreach (KeyValuePair<string, PortableRuntimeV2StageDR2CSourceReasonRow> pair in reasonRows)
            {
                pair.Value.RmbTemplateCount = reasonTemplates[pair.Key].Count;
                result.SourceReasonHistogram.Add(pair.Value);
            }

            result.StockSlotOutcomes.Sort(delegate(
                PortableRuntimeV2StageDR2CStockSlotOutcomeRow left,
                PortableRuntimeV2StageDR2CStockSlotOutcomeRow right)
            {
                int compare = StringComparer.Ordinal.Compare(left.Climate, right.Climate);
                if (compare != 0) return compare;
                compare = StringComparer.Ordinal.Compare(left.Season, right.Season);
                if (compare != 0) return compare;
                compare = StringComparer.Ordinal.Compare(left.BlockName, right.BlockName);
                if (compare != 0) return compare;
                compare = left.StockMaterialKey.CompareTo(right.StockMaterialKey);
                if (compare != 0) return compare;
                return StringComparer.Ordinal.Compare(left.Outcome, right.Outcome);
            });
            result.SourceReasonHistogram.Sort(delegate(
                PortableRuntimeV2StageDR2CSourceReasonRow left,
                PortableRuntimeV2StageDR2CSourceReasonRow right)
            {
                int compare = StringComparer.Ordinal.Compare(left.Climate, right.Climate);
                if (compare != 0) return compare;
                compare = StringComparer.Ordinal.Compare(left.Season, right.Season);
                if (compare != 0) return compare;
                compare = StringComparer.Ordinal.Compare(left.Membership, right.Membership);
                if (compare != 0) return compare;
                compare = StringComparer.Ordinal.Compare(left.PrimaryReason, right.PrimaryReason);
                if (compare != 0) return compare;
                return StringComparer.Ordinal.Compare(left.StockBucketOutcome, right.StockBucketOutcome);
            });

            long slotRowReferences = 0;
            for (int i = 0; i < result.StockSlotOutcomes.Count; i++)
                slotRowReferences += result.StockSlotOutcomes[i].SlotPlacementReferences;
            long reasonRowReferences = 0;
            for (int i = 0; i < result.SourceReasonHistogram.Count; i++)
                reasonRowReferences += result.SourceReasonHistogram[i].SourceUnitPlacementReferences;
            if (slotRowReferences != result.FullCorpusStockSlotPlacementReferences)
            {
                failures.Add("Aggregated stock-slot rows do not match the counted stock-slot references.");
                complete = false;
            }
            if (reasonRowReferences != result.FullCorpusSourceVisualUnitPlacementReferences ||
                reasonRowReferences != expectedSourceUnitReferences)
            {
                failures.Add("Source-reason rows do not reconcile with D-R1 visual-unit placements.");
                complete = false;
            }

            result.FullCorpusOutcomeProjectionComplete = complete;
            result.FullCorpusOutcomeProjectionFailure = failures.Count == 0
                ? string.Empty
                : string.Join("; ", failures.ToArray());
        }

        private static void AccumulateSourceReason(
            Dictionary<string, PortableRuntimeV2StageDR2CSourceReasonRow> rows,
            Dictionary<string, HashSet<string>> templatesByRow,
            string climate,
            string season,
            string membership,
            string sourceClass,
            string primaryReason,
            string stockBucketOutcome,
            string blockName,
            int triangleCount)
        {
            string key = string.Join(
                "|",
                climate ?? string.Empty,
                season ?? string.Empty,
                membership ?? string.Empty,
                sourceClass ?? string.Empty,
                primaryReason ?? string.Empty,
                stockBucketOutcome ?? string.Empty);
            PortableRuntimeV2StageDR2CSourceReasonRow row;
            if (!rows.TryGetValue(key, out row))
            {
                row = new PortableRuntimeV2StageDR2CSourceReasonRow
                {
                    Climate = climate ?? string.Empty,
                    Season = season ?? string.Empty,
                    Membership = membership ?? string.Empty,
                    SourceClass = sourceClass ?? string.Empty,
                    PrimaryReason = primaryReason ?? string.Empty,
                    StockBucketOutcome = stockBucketOutcome ?? string.Empty,
                };
                rows.Add(key, row);
                templatesByRow.Add(key, new HashSet<string>(StringComparer.Ordinal));
            }

            row.SourceUnitPlacementReferences++;
            row.TriangleReferences += triangleCount;
            templatesByRow[key].Add(blockName ?? string.Empty);
        }

        private static string GetPrimarySourceReason(
            PortableRuntimeV2StageDR1SourceVisualUnit unit)
        {
            if (unit == null || unit.InvalidSource ||
                unit.PotentialVisualClass == PortableRuntimeV2StageDR1PotentialVisualClass.RejectedInvalidSource)
            {
                return "RejectedInvalidSource";
            }

            if (unit.SpecialMaterial &&
                unit.PotentialVisualClass == PortableRuntimeV2StageDR1PotentialVisualClass.LegacyVisual_Unknown)
            {
                return "LegacyVisual_SpecialMaterialFlag";
            }

            return unit.PotentialVisualClass.ToString();
        }

private static string ClassifyStockSlotOutcome(
            PortableRuntimeV2StageDR1CombinedMaterialBucket bucket,
            ClimateBases climate,
            ClimateSeason season,
            Dictionary<string, PortableRuntimeV2StageDR2CIdentity> identities,
            PortableRuntimeV2StageDR2CResult result,
            out string effectiveIdentityKey)
        {
            effectiveIdentityKey = string.Empty;
            PortableRuntimeV2StageDR1CoverageState coverage =
                bucket.GetCoverage(PortableRuntimeV2StageDR1Policy.Policy2_RepeatConditionallyProven);
            switch (coverage)
            {
                case PortableRuntimeV2StageDR1CoverageState.InvalidUnknown:
                    return "STOCK_RETAINED_INVALID_OR_UNKNOWN";
                case PortableRuntimeV2StageDR1CoverageState.MixedPotentialAndLegacy:
                    return "STOCK_RETAINED_MIXED_NO_SOURCE_SPLIT";
                case PortableRuntimeV2StageDR1CoverageState.FullyLegacy:
                    return "STOCK_RETAINED_LEGACY_SOURCE_CLASS";
            }

            effectiveIdentityKey = PortableRuntimeV2StageDR2ACorrectiveClimateRules.BuildEffectiveMaterialKey(
                bucket.TextureArchive,
                bucket.TextureRecord,
                bucket.Frame,
                climate,
                season);
            PortableRuntimeV2StageDR2CIdentity identity;
            if (identities == null || !identities.TryGetValue(effectiveIdentityKey, out identity) || identity == null)
                return "STOCK_RETAINED_EFFECTIVE_IDENTITY_MISSING";

            TextureWrapMode wrap;
            FilterMode filter;
            bool nativeContract = Enum.TryParse(identity.WrapMode, true, out wrap) &&
                Enum.TryParse(identity.FilterMode, true, out filter) &&
                PortableRuntimeV2StageDR2CRules.IsNativeSubmissionExactContract(
                    identity.Width,
                    identity.Height,
                    identity.MipmapCount,
                    wrap,
                    filter,
                    identity.IsSrgb,
                    identity.AlphaClass);

            return PortableRuntimeV2StageDR2CRules.ClassifyIdentityOutcome(
                coverage,
                identity.FixedRectExact,
                nativeContract,
                result.NpotCapabilitySufficient);
        }

        private static void BuildDistributions(
            Dictionary<string, TemplateState> templates,
            PortableRuntimeV2StageDR2CResult result)
        {
            Dictionary<string, int> counts = new Dictionary<string, int>(StringComparer.Ordinal);
            Dictionary<string, long> placements = new Dictionary<string, long>(StringComparer.Ordinal);
            foreach (TemplateState state in templates.Values)
            {
                string bucket = PortableRuntimeV2StageDR2CRules.DistributionBucket(
                    state.IncompatibleEffectiveKeys.Count);
                int count;
                counts.TryGetValue(bucket, out count);
                counts[bucket] = count + 1;
                long placementCount;
                placements.TryGetValue(bucket, out placementCount);
                placements[bucket] = placementCount + state.PlacementCount;
            }
            List<string> keys = new List<string>(counts.Keys);
            keys.Sort(CompareDistributionBuckets);
            for (int i = 0; i < keys.Count; i++)
            {
                result.UniqueTemplateIncompatibleDistribution.Add(
                    new PortableRuntimeV2StageDR2CDistribution
                    {
                        Bucket = keys[i],
                        TemplateCount = counts[keys[i]],
                        PlacementCount = placements[keys[i]],
                        Percentage = templates.Count == 0 ? 0d : (double)counts[keys[i]] / templates.Count,
                    });
            }
        }

        private static int CompareDistributionBuckets(string left, string right)
        {
            return BucketOrder(left).CompareTo(BucketOrder(right));
        }

        private static int BucketOrder(string value)
        {
            if (value == "0") return 0;
            if (value == "1") return 1;
            if (value == "2") return 2;
            if (value == "3") return 3;
            if (value == "4") return 4;
            return 5;
        }

        private static void BuildClimateRows(
            Dictionary<string, ClimateState> climates,
            List<PortableRuntimeV2StageDR2CIdentity> identities,
            PortableRuntimeV2StageDR2CResult result)
        {
            for (int i = 0; i < identities.Count; i++)
            {
                PortableRuntimeV2StageDR2CIdentity identity = identities[i];
                for (int c = 0; c < identity.ClimateSeasonUses.Count; c++)
                {
                    string[] parts = identity.ClimateSeasonUses[c].Split('/');
                    if (parts.Length != 2)
                        continue;
                    ClimateState state;
                    if (!climates.TryGetValue(parts[0], out state))
                    {
                        state = new ClimateState { Name = parts[0] };
                        climates.Add(parts[0], state);
                    }
                    if (parts[1] == "Summer") state.SummerKeys.Add(identity.Key);
                    else if (parts[1] == "Winter") state.WinterKeys.Add(identity.Key);
                }
            }
            List<string> names = new List<string>(climates.Keys);
            names.Sort(StringComparer.Ordinal);
            for (int i = 0; i < names.Count; i++)
            {
                ClimateState state = climates[names[i]];
                PortableRuntimeV2StageDR2CClimateUse row =
                    new PortableRuntimeV2StageDR2CClimateUse
                    {
                        Climate = names[i],
                        LocationCount = state.LocationKeys.Count,
                        BlockPlacementCount = state.PlacementCount,
                        SummerIdentityKeys = new List<string>(state.SummerKeys),
                        WinterIdentityKeys = new List<string>(state.WinterKeys),
                    };
                row.SummerIdentityKeys.Sort(StringComparer.Ordinal);
                row.WinterIdentityKeys.Sort(StringComparer.Ordinal);
                row.SummerEffectiveIdentityCount = row.SummerIdentityKeys.Count;
                row.WinterEffectiveIdentityCount = row.WinterIdentityKeys.Count;
                result.ClimateUses.Add(row);
            }
        }

        private static void BuildGlobalAtlasPlan(
            Dictionary<string, PortableRuntimeV2StageDR2CIdentity> identities,
            HashSet<string> unionKeys,
            PortableRuntimeV2StageDR2CResult result)
        {
            HashSet<string> compatible = new HashSet<string>(StringComparer.Ordinal);
            foreach (string key in unionKeys)
            {
                PortableRuntimeV2StageDR2CIdentity row;
                if (identities.TryGetValue(key, out row) && row.FixedRectExact)
                    compatible.Add(key);
            }
            result.GlobalAtlasPages = PlanAtlasPages(
                compatible,
                identities,
                true,
                PortableRuntimeV2StageDR2ARules.DefaultGuard,
                PortableRuntimeV2StageDR2ARules.PreferredMaximumAtlasDimension);
            for (int i = 0; i < result.GlobalAtlasPages.Count; i++)
            {
                PortableRuntimeV2StageDR2CAtlasPagePlan page = result.GlobalAtlasPages[i];
                result.GlobalPhysicalAtlasPageCount++;
                if (page.Impossible)
                    result.GlobalImpossibleAtlasPageCount++;
                else
                    result.GlobalPhysicalAtlasPageRgba32Bytes += page.Rgba32Bytes;
            }
        }

        private static List<PortableRuntimeV2StageDR2CAtlasPagePlan> PlanAtlasPages(
            IEnumerable<string> identityKeys,
            Dictionary<string, PortableRuntimeV2StageDR2CIdentity> identities,
            bool guarded,
            int gutter,
            int maximumDimension)
        {
            Dictionary<string, List<string>> grouped =
                new Dictionary<string, List<string>>(StringComparer.Ordinal);
            foreach (string key in identityKeys)
            {
                PortableRuntimeV2StageDR2CIdentity identity;
                if (!identities.TryGetValue(key, out identity))
                    continue;
                List<string> values;
                if (!grouped.TryGetValue(identity.ClassKey, out values))
                {
                    values = new List<string>();
                    grouped.Add(identity.ClassKey, values);
                }
                values.Add(key);
            }
            List<string> classKeys = new List<string>(grouped.Keys);
            classKeys.Sort(StringComparer.Ordinal);
            List<PortableRuntimeV2StageDR2CAtlasPagePlan> pages =
                new List<PortableRuntimeV2StageDR2CAtlasPagePlan>();
            for (int i = 0; i < classKeys.Count; i++)
            {
                List<string> keys = grouped[classKeys[i]];
                keys.Sort(StringComparer.Ordinal);
                PlanAtlasRange(
                    keys,
                    0,
                    keys.Count,
                    classKeys[i],
                    identities,
                    guarded,
                    gutter,
                    maximumDimension,
                    pages);
            }
            return pages;
        }

        private static void PlanAtlasRange(
            List<string> keys,
            int start,
            int count,
            string classKey,
            Dictionary<string, PortableRuntimeV2StageDR2CIdentity> identities,
            bool guarded,
            int gutter,
            int maximumDimension,
            List<PortableRuntimeV2StageDR2CAtlasPagePlan> pages)
        {
            List<PortableRuntimeV2StageDR2AAtlasShape> shapes = new List<PortableRuntimeV2StageDR2AAtlasShape>();
            for (int i = 0; i < count; i++)
            {
                PortableRuntimeV2StageDR2CIdentity identity = identities[keys[start + i]];
                shapes.Add(
                    new PortableRuntimeV2StageDR2AAtlasShape
                    {
                        IdentityKey = identity.Key,
                        Width = identity.Width,
                        Height = identity.Height,
                        RequiredOriginAlignmentX = PortableRuntimeV2StageDR2ARules.ComputeAlignmentQuantum(identity.MipmapCount),
                        RequiredOriginAlignmentY = PortableRuntimeV2StageDR2ARules.ComputeAlignmentQuantum(identity.MipmapCount),
                        MipmapCount = identity.MipmapCount,
                    });
            }
            int dimension;
            int mipmapCount;
            long mipTexels;
            string error;
            if (PortableRuntimeV2StageDR2ARules.TryEstimateAtlasDimension(
                shapes,
                guarded,
                gutter,
                maximumDimension,
                out dimension,
                out mipmapCount,
                out mipTexels,
                out error))
            {
                pages.Add(
                    new PortableRuntimeV2StageDR2CAtlasPagePlan
                    {
                        ClassKey = classKey,
                        IdentityCount = count,
                        Dimension = dimension,
                        MipmapCount = mipmapCount,
                        MipTexels = mipTexels,
                        Rgba32Bytes = mipTexels * 4L,
                        IdentityKeys = keys.GetRange(start, count),
                    });
                return;
            }
            if (count <= 1)
            {
                pages.Add(
                    new PortableRuntimeV2StageDR2CAtlasPagePlan
                    {
                        ClassKey = classKey,
                        IdentityCount = count,
                        Impossible = true,
                        FailureReason = error,
                        IdentityKeys = keys.GetRange(start, count),
                    });
                return;
            }
            int left = count / 2;
            PlanAtlasRange(
                keys,
                start,
                left,
                classKey,
                identities,
                guarded,
                gutter,
                maximumDimension,
                pages);
            PlanAtlasRange(
                keys,
                start + left,
                count - left,
                classKey,
                identities,
                guarded,
                gutter,
                maximumDimension,
                pages);
        }

        private static void BuildH1Model(
            DaggerfallUnity dfUnity,
            Dictionary<string, PortableRuntimeV2StageDR2CIdentity> identities,
            PortableRuntimeV2StageDR2CResult result)
        {
            if (!result.EnumerationComplete || !result.EffectiveIdentityClosureComplete)
                return;
            DFLocation location;
            if (!dfUnity.ContentReader.GetLocation("Daggerfall", "Daggerfall", out location))
                return;
            ClimateBases climate;
            if (!PortableRuntimeV2StageDR2CRules.TryMapClimate(location.Climate.ClimateType, out climate))
                return;
            PortableRuntimeV2StageDR1CensusResult census =
                PortableRuntimeV2StageDR1Census.RunCanonicalDaggerfallCensus();
            BuildH1Season("Summer", ClimateSeason.Summer, climate, census, identities, result);
            BuildH1Season("Winter", ClimateSeason.Winter, climate, census, identities, result);
            BuildTargets(result);
        }

        private static void BuildH1Season(
            string seasonName,
            ClimateSeason season,
            ClimateBases climate,
            PortableRuntimeV2StageDR1CensusResult census,
            Dictionary<string, PortableRuntimeV2StageDR2CIdentity> identities,
            PortableRuntimeV2StageDR2CResult result)
        {
            PortableRuntimeV2StageDR2CH1SeasonPlan seasonPlan =
                new PortableRuntimeV2StageDR2CH1SeasonPlan
                {
                    Season = seasonName,
                    Climate = climate.ToString(),
                    OwnershipExact = true,
                };
            HashSet<string> uniqueNative = new HashSet<string>(StringComparer.Ordinal);
            HashSet<string> uniqueAtlas = new HashSet<string>(StringComparer.Ordinal);
            List<int> fullSubmissionCounts = new List<int>();
            for (int r = 0; r < census.Rmbs.Count; r++)
            {
                PortableRuntimeV2StageDR1RmbAnalysis rmb = census.Rmbs[r];
                PortableRuntimeV2StageDR2CH1RmbPlan plan = BuildH1RmbPlan(
                    seasonName,
                    season,
                    climate,
                    rmb,
                    identities,
                    uniqueNative,
                    uniqueAtlas);
                seasonPlan.Rmbs.Add(plan);
                seasonPlan.AllRmbCount++;
                seasonPlan.AllRmbAtlasPageRgba32Bytes += plan.AtlasPageRgba32Bytes;
                seasonPlan.AllRmbNativeSubmissionBytes += plan.NativeSubmissionRgba32Bytes;
                seasonPlan.AllRmbCurrentSeasonTextureBytes += plan.CurrentSeasonTextureMemoryBytes;
                if (plan.Coverage == PortableRuntimeV2StageDR1RendererCoverage.FullyCoverable)
                {
                    seasonPlan.FullRmbs.Add(plan);
                    fullSubmissionCounts.Add(plan.TotalH1Submissions);
                    seasonPlan.FullRmbCount++;
                    seasonPlan.OriginalStockCandidateBuckets += plan.OriginalStockCandidateBucketCount;
                    seasonPlan.OwnedCandidateBuckets += plan.OwnedCandidateBucketCount;
                    seasonPlan.UnownedCandidateBuckets += plan.UnownedCandidateBucketCount;
                    seasonPlan.AmbiguousCandidateBuckets += plan.AmbiguousCandidateBucketCount;
                    seasonPlan.OwnershipExact &= plan.OwnershipExact;
                    seasonPlan.AtlasPageSubmissions += plan.AtlasPageSubmissions;
                    seasonPlan.NativeNpotSubmissions += plan.NativeNpotSubmissions;
                    seasonPlan.TotalH1Submissions += plan.TotalH1Submissions;
                    seasonPlan.FullRmbAtlasPageRgba32Bytes += plan.AtlasPageRgba32Bytes;
                    seasonPlan.FullRmbNativeSubmissionBytes += plan.NativeSubmissionRgba32Bytes;
                    seasonPlan.FullRmbCurrentSeasonTextureBytes += plan.CurrentSeasonTextureMemoryBytes;
                }
            }
            seasonPlan.UniqueNativeIdentityKeys = new List<string>(uniqueNative);
            seasonPlan.UniqueNativeIdentityKeys.Sort(StringComparer.Ordinal);
            seasonPlan.UniqueAtlasIdentityKeys = new List<string>(uniqueAtlas);
            seasonPlan.UniqueAtlasIdentityKeys.Sort(StringComparer.Ordinal);
            for (int i = 0; i < seasonPlan.UniqueNativeIdentityKeys.Count; i++)
                seasonPlan.UniqueNativeSharedRgba32Bytes += ComputeIdentityBytes(
                    identities[seasonPlan.UniqueNativeIdentityKeys[i]]);
            for (int i = 0; i < seasonPlan.UniqueAtlasIdentityKeys.Count; i++)
                seasonPlan.UniqueAtlasCompatibleSourceRgba32Bytes += ComputeIdentityBytes(
                    identities[seasonPlan.UniqueAtlasIdentityKeys[i]]);
            seasonPlan.ReductionFromStockBuckets =
                seasonPlan.OriginalStockCandidateBuckets - seasonPlan.TotalH1Submissions;
            seasonPlan.ReductionPercentage = seasonPlan.OriginalStockCandidateBuckets == 0
                ? 0d
                : (double)seasonPlan.ReductionFromStockBuckets / seasonPlan.OriginalStockCandidateBuckets;
            if (fullSubmissionCounts.Count > 0)
            {
                long sum = 0;
                for (int i = 0; i < fullSubmissionCounts.Count; i++) sum += fullSubmissionCounts[i];
                seasonPlan.MinimumFullRmbSubmissions = FindMinimum(fullSubmissionCounts);
                seasonPlan.MedianFullRmbSubmissions = PortableRuntimeV2StageDR2CRules.Percentile(fullSubmissionCounts, 0.50);
                seasonPlan.MeanFullRmbSubmissions = (double)sum / fullSubmissionCounts.Count;
                seasonPlan.P90FullRmbSubmissions = PortableRuntimeV2StageDR2CRules.Percentile(fullSubmissionCounts, 0.90);
                seasonPlan.MaximumFullRmbSubmissions = FindMaximum(fullSubmissionCounts);
                PortableRuntimeV2StageDR2CH1RmbPlan worst = null;
                for (int i = 0; i < seasonPlan.FullRmbs.Count; i++)
                {
                    PortableRuntimeV2StageDR2CH1RmbPlan candidate = seasonPlan.FullRmbs[i];
                    if (worst == null || candidate.TotalH1Submissions > worst.TotalH1Submissions ||
                        (candidate.TotalH1Submissions == worst.TotalH1Submissions &&
                         string.CompareOrdinal(candidate.BlockName, worst.BlockName) < 0))
                        worst = candidate;
                }
                seasonPlan.WorstFullRmb = worst == null
                    ? string.Empty
                    : string.Format(
                        CultureInfo.InvariantCulture,
                        "({0},{1}) {2} total={3} native={4}",
                        worst.LayoutX,
                        worst.LayoutY,
                        worst.BlockName,
                        worst.TotalH1Submissions,
                        worst.NativeNpotSubmissions);
            }
            result.H1Seasons.Add(seasonPlan);
        }

        private static PortableRuntimeV2StageDR2CH1RmbPlan BuildH1RmbPlan(
            string seasonName,
            ClimateSeason season,
            ClimateBases climate,
            PortableRuntimeV2StageDR1RmbAnalysis rmb,
            Dictionary<string, PortableRuntimeV2StageDR2CIdentity> identities,
            HashSet<string> uniqueNative,
            HashSet<string> uniqueAtlas)
        {
            PortableRuntimeV2StageDR2CH1RmbPlan plan =
                new PortableRuntimeV2StageDR2CH1RmbPlan
                {
                    Season = seasonName,
                    BlockName = rmb.BlockName,
                    LayoutX = rmb.LayoutX,
                    LayoutY = rmb.LayoutY,
                    Coverage = ClassifyCoverage(rmb),
                    OriginalStockBucketCount = rmb.CombinedMaterialBuckets.Length,
                };
            HashSet<string> compatibleKeys = new HashSet<string>(StringComparer.Ordinal);
            HashSet<string> nativeKeys = new HashSet<string>(StringComparer.Ordinal);
            for (int u = 0; u < rmb.CombinerVisualUnits.Length; u++)
            {
                PortableRuntimeV2StageDR1SourceVisualUnit unit = rmb.CombinerVisualUnits[u];
                if (!PortableRuntimeV2StageDR2CRules.IsPolicyCandidate(unit))
                    continue;
                plan.CandidateUnitCount++;
                plan.CandidateTriangleCount += unit.SourceTriangleCount;
                string key = PortableRuntimeV2StageDR2ACorrectiveClimateRules.BuildEffectiveMaterialKey(
                    unit.TextureArchive,
                    unit.TextureRecord,
                    unit.Frame,
                    climate,
                    season);
                PortableRuntimeV2StageDR2CIdentity identity;
                if (!identities.TryGetValue(key, out identity))
                    continue;
                if (identity.FixedRectExact)
                    compatibleKeys.Add(key);
                else
                    nativeKeys.Add(key);
            }
            plan.NativeIdentityKeys = new List<string>(nativeKeys);
            plan.NativeIdentityKeys.Sort(StringComparer.Ordinal);
            plan.NativeNpotSubmissions = plan.NativeIdentityKeys.Count;
            for (int i = 0; i < plan.NativeIdentityKeys.Count; i++)
            {
                uniqueNative.Add(plan.NativeIdentityKeys[i]);
                plan.NativeSubmissionRgba32Bytes += ComputeIdentityBytes(
                    identities[plan.NativeIdentityKeys[i]]);
            }
            foreach (string key in compatibleKeys)
                uniqueAtlas.Add(key);
            plan.AtlasPages = PlanAtlasPages(
                compatibleKeys,
                identities,
                true,
                PortableRuntimeV2StageDR2ARules.DefaultGuard,
                PortableRuntimeV2StageDR2ARules.PreferredMaximumAtlasDimension);
            plan.AtlasPageSubmissions = plan.AtlasPages.Count;
            for (int i = 0; i < plan.AtlasPages.Count; i++)
                if (!plan.AtlasPages[i].Impossible)
                    plan.AtlasPageRgba32Bytes += plan.AtlasPages[i].Rgba32Bytes;
            plan.TotalH1Submissions = plan.AtlasPageSubmissions + plan.NativeNpotSubmissions;
            plan.CurrentSeasonTextureMemoryBytes =
                plan.AtlasPageRgba32Bytes + plan.NativeSubmissionRgba32Bytes;
            AuditH1Ownership(rmb, plan, identities, climate, season);
            return plan;
        }

        private static void AuditH1Ownership(
            PortableRuntimeV2StageDR1RmbAnalysis rmb,
            PortableRuntimeV2StageDR2CH1RmbPlan plan,
            Dictionary<string, PortableRuntimeV2StageDR2CIdentity> identities,
            ClimateBases climate,
            ClimateSeason season)
        {
            Dictionary<string, string> ownerByIdentity =
                new Dictionary<string, string>(StringComparer.Ordinal);
            for (int i = 0; i < plan.NativeIdentityKeys.Count; i++)
                ownerByIdentity[plan.NativeIdentityKeys[i]] = "native:" + plan.NativeIdentityKeys[i];
            for (int i = 0; i < plan.AtlasPages.Count; i++)
            {
                PortableRuntimeV2StageDR2CAtlasPagePlan page = plan.AtlasPages[i];
                for (int k = 0; k < page.IdentityKeys.Count; k++)
                {
                    string key = page.IdentityKeys[k];
                    string owner = "atlas:" + i;
                    string existing;
                    if (ownerByIdentity.TryGetValue(key, out existing) && existing != owner)
                        ownerByIdentity[key] = existing + "|" + owner;
                    else
                        ownerByIdentity[key] = owner;
                }
            }

            plan.OriginalStockCandidateBucketCount = 0;
            plan.OwnedCandidateBucketCount = 0;
            plan.UnownedCandidateBucketCount = 0;
            plan.AmbiguousCandidateBucketCount = 0;
            for (int b = 0; b < rmb.CombinedMaterialBuckets.Length; b++)
            {
                PortableRuntimeV2StageDR1CombinedMaterialBucket bucket =
                    rmb.CombinedMaterialBuckets[b];
                HashSet<string> owners = new HashSet<string>(StringComparer.Ordinal);
                bool hasCandidate = false;
                for (int c = 0; c < bucket.Contributions.Count; c++)
                {
                    PortableRuntimeV2StageDR1SourceVisualUnit unit = bucket.Contributions[c];
                    if (!PortableRuntimeV2StageDR2CRules.IsPolicyCandidate(unit))
                        continue;
                    hasCandidate = true;
                    string key = PortableRuntimeV2StageDR2ACorrectiveClimateRules.BuildEffectiveMaterialKey(
                        unit.TextureArchive,
                        unit.TextureRecord,
                        unit.Frame,
                        climate,
                        season);
                    string owner;
                    if (ownerByIdentity.TryGetValue(key, out owner))
                        owners.Add(owner);
                }
                if (!hasCandidate)
                    continue;
                plan.OriginalStockCandidateBucketCount++;
                if (owners.Count == 1)
                    plan.OwnedCandidateBucketCount++;
                else if (owners.Count == 0)
                    plan.UnownedCandidateBucketCount++;
                else
                    plan.AmbiguousCandidateBucketCount++;
            }
            plan.OwnershipExact =
                plan.OwnedCandidateBucketCount == plan.OriginalStockCandidateBucketCount &&
                plan.UnownedCandidateBucketCount == 0 &&
                plan.AmbiguousCandidateBucketCount == 0;
        }

        private static PortableRuntimeV2StageDR1RendererCoverage ClassifyCoverage(
            PortableRuntimeV2StageDR1RmbAnalysis rmb)
        {
            bool allFull = true;
            bool anyPotential = false;
            bool unknown = false;
            for (int i = 0; i < rmb.CombinedMaterialBuckets.Length; i++)
            {
                PortableRuntimeV2StageDR1CoverageState state =
                    rmb.CombinedMaterialBuckets[i].GetCoverage(
                        PortableRuntimeV2StageDR1Policy.Policy2_RepeatConditionallyProven);
                if (state == PortableRuntimeV2StageDR1CoverageState.InvalidUnknown)
                    unknown = true;
                if (state == PortableRuntimeV2StageDR1CoverageState.MixedPotentialAndLegacy ||
                    PortableRuntimeV2StageDR1Rules.IsRemovableWithoutSourceSplit(state))
                    anyPotential = true;
                if (!PortableRuntimeV2StageDR1Rules.IsRemovableWithoutSourceSplit(state))
                    allFull = false;
            }
            if (unknown) return PortableRuntimeV2StageDR1RendererCoverage.Unknown;
            if (allFull) return PortableRuntimeV2StageDR1RendererCoverage.FullyCoverable;
            if (anyPotential) return PortableRuntimeV2StageDR1RendererCoverage.PartiallyCoverable;
            return PortableRuntimeV2StageDR1RendererCoverage.NotCoverable;
        }

        private static void BuildTargets(PortableRuntimeV2StageDR2CResult result)
        {
            string[] names = { "GRVEAL27.RMB", "CUSTAA05.RMB", "MARKAA00.RMB", "KDRAAL00.RMB" };
            int[] xs = { 2, 5, 4, 6 };
            int[] ys = { 2, 6, 4, 5 };
            string[] purposes = { "named Full target", "named Full target", "named Partial stress target", "historical continuity target" };
            for (int i = 0; i < names.Length; i++)
                AddTarget(purposes[i], names[i], xs[i], ys[i], result);

            PortableRuntimeV2StageDR2CH1RmbPlan highestNative = null;
            PortableRuntimeV2StageDR2CH1RmbPlan highestTotal = null;
            for (int s = 0; s < result.H1Seasons.Count; s++)
            {
                PortableRuntimeV2StageDR2CH1SeasonPlan season = result.H1Seasons[s];
                for (int r = 0; r < season.FullRmbs.Count; r++)
                {
                    PortableRuntimeV2StageDR2CH1RmbPlan plan = season.FullRmbs[r];
                    if (highestNative == null || plan.NativeNpotSubmissions > highestNative.NativeNpotSubmissions)
                        highestNative = plan;
                    if (highestTotal == null || plan.TotalH1Submissions > highestTotal.TotalH1Submissions)
                        highestTotal = plan;
                }
            }
            if (highestNative != null)
                AddTarget("highest-native-count Full RMB", highestNative.BlockName, highestNative.LayoutX, highestNative.LayoutY, result);
            if (highestTotal != null)
                AddTarget("highest-total-submission Full RMB", highestTotal.BlockName, highestTotal.LayoutX, highestTotal.LayoutY, result);
        }

        private static void AddTarget(
            string purpose,
            string blockName,
            int layoutX,
            int layoutY,
            PortableRuntimeV2StageDR2CResult result)
        {
            PortableRuntimeV2StageDR2CTargetPlan target =
                new PortableRuntimeV2StageDR2CTargetPlan
                {
                    Purpose = purpose,
                    BlockName = blockName,
                    LayoutX = layoutX,
                    LayoutY = layoutY,
                };
            for (int s = 0; s < result.H1Seasons.Count; s++)
            {
                PortableRuntimeV2StageDR2CH1SeasonPlan season = result.H1Seasons[s];
                for (int r = 0; r < season.Rmbs.Count; r++)
                {
                    PortableRuntimeV2StageDR2CH1RmbPlan plan = season.Rmbs[r];
                    if (plan.LayoutX == layoutX && plan.LayoutY == layoutY &&
                        string.Equals(plan.BlockName, blockName, StringComparison.OrdinalIgnoreCase))
                    {
                        if (string.Equals(season.Season, "Summer", StringComparison.Ordinal)) target.Summer = plan;
                        else target.Winter = plan;
                        target.Coverage = plan.Coverage;
                    }
                }
            }
            result.H1Targets.Add(target);
        }

        private static string BuildCensusHash(
            Dictionary<string, TemplateState> templates,
            Dictionary<string, PortableRuntimeV2StageDR2CIdentity> identities,
            List<Placement> placements)
        {
            List<string> values = new List<string>();
            List<string> names = new List<string>(templates.Keys);
            names.Sort(StringComparer.Ordinal);
            for (int i = 0; i < names.Count; i++)
            {
                TemplateState state = templates[names[i]];
                values.Add(names[i] + "|" + state.PlacementCount + "|" + state.LocationKeys.Count);
            }
            List<string> identityKeys = new List<string>(identities.Keys);
            identityKeys.Sort(StringComparer.Ordinal);
            for (int i = 0; i < identityKeys.Count; i++)
            {
                PortableRuntimeV2StageDR2CIdentity identity = identities[identityKeys[i]];
                values.Add(identityKeys[i] + "|" + identity.Width + "x" + identity.Height + "|" + identity.MipmapCount + "|" + identity.FixedRectExact);
            }
            values.Add("placements=" + placements.Count);
            List<string> locationPlacementKeys = new List<string>(placements.Count);
            for (int i = 0; i < placements.Count; i++)
            {
                Placement placement = placements[i];
                locationPlacementKeys.Add(
                    (placement.LocationKey ?? string.Empty) + "|" +
                    (placement.ClimateName ?? string.Empty) + "|" +
                    (placement.BlockName ?? string.Empty));
            }
            locationPlacementKeys.Sort(StringComparer.Ordinal);
            for (int i = 0; i < locationPlacementKeys.Count; i++)
                values.Add("locationPlacement=" + locationPlacementKeys[i]);
            return string.Format(
                CultureInfo.InvariantCulture,
                "0x{0:X16}",
                PortableRuntimeV2StageDR2CRules.HashStrings(values));
        }

        private static bool TryParseKey(string key, out int archive, out int record, out int frame)
        {
            archive = 0;
            record = 0;
            frame = 0;
            if (string.IsNullOrEmpty(key)) return false;
            string[] parts = key.Split(':');
            if (parts.Length != 3) return false;
            return int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out archive) &&
                int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out record) &&
                int.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out frame);
        }

        private static long ComputeMipBytes(int width, int height, int mipmapCount)
        {
            long texels = 0;
            for (int mip = 0; mip < mipmapCount; mip++)
            {
                int w = PortableRuntimeV2StageDR2ARules.ExpectedMipDimension(width, mip);
                int h = PortableRuntimeV2StageDR2ARules.ExpectedMipDimension(height, mip);
                texels += (long)w * h;
            }
            return texels * 4L;
        }

        private static long ComputeIdentityBytes(PortableRuntimeV2StageDR2CIdentity identity)
        {
            return identity == null ? 0L : ComputeMipBytes(identity.Width, identity.Height, identity.MipmapCount);
        }

        private static int FindMinimum(IList<int> values)
        {
            int minimum = int.MaxValue;
            for (int i = 0; i < values.Count; i++) minimum = Math.Min(minimum, values[i]);
            return minimum == int.MaxValue ? 0 : minimum;
        }

        private static int FindMaximum(IList<int> values)
        {
            int maximum = 0;
            for (int i = 0; i < values.Count; i++) maximum = Math.Max(maximum, values[i]);
            return maximum;
        }

        private static int CompareIdentityRows(
            PortableRuntimeV2StageDR2CIdentity left,
            PortableRuntimeV2StageDR2CIdentity right)
        {
            return string.CompareOrdinal(left.Key, right.Key);
        }
    }
}
#endif
