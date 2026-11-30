#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using DaggerfallConnect;
using DaggerfallWorkshop.Utility;
using UnityEditor;
using UnityEditor.Rendering;
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2.Editor
{
    [Serializable]
    public sealed class PortableRuntimeV2StageDR2BFixedRectMismatch
    {
        public int Axis;
        public int Mip;
        public int BaseDimension;
        public int SourceDimension;
        public double FixedExtent;
        public double Boundary;
        public double Delta;
        public int SourceIndex;
        public int CandidateIndex;

        public override string ToString()
        {
            return string.Format(
                CultureInfo.InvariantCulture,
                "axis={0} mip={1} baseDim={2} sourceDim={3} fixedExtent={4:0.########} boundary={5:0.########} delta={6:0.########} sourceIndex={7} candidateLocalIndex={8}",
                Axis,
                Mip,
                BaseDimension,
                SourceDimension,
                FixedExtent,
                Boundary,
                Delta,
                SourceIndex,
                CandidateIndex);
        }
    }

    [Serializable]
    public sealed class PortableRuntimeV2StageDR2BRmbFailure
    {
        public string RmbIdentity;
        public string BlockName;
        public int LayoutX;
        public int LayoutY;
        public bool FullPolicyRenderer;
        public int CandidateBucketCount;
        public int CandidateVisualUnitCount;
        public long CandidateTriangles;
        public int SummerBadReferenceCount;
        public int WinterBadReferenceCount;
        public List<string> BadEffectiveIdentityKeys = new List<string>();

        public string Compact
        {
            get
            {
                return string.Format(
                    CultureInfo.InvariantCulture,
                    "{0} ({1},{2}) {3} badIds={4} refs=summer{5}/winter{6}",
                    BlockName,
                    LayoutX,
                    LayoutY,
                    FullPolicyRenderer ? "Full" : "Partial",
                    BadEffectiveIdentityKeys.Count,
                    SummerBadReferenceCount,
                    WinterBadReferenceCount);
            }
        }
    }

    [Serializable]
    public sealed class PortableRuntimeV2StageDR2BTargetSummary
    {
        public string Name;
        public int LayoutX;
        public int LayoutY;
        public int SummerEffectiveEntryCount;
        public int WinterEffectiveEntryCount;
        public List<string> SummerClasses = new List<string>();
        public List<string> WinterClasses = new List<string>();
        public List<int> SummerMaximumLods = new List<int>();
        public List<int> WinterMaximumLods = new List<int>();
        public bool UsesRejectedSummerClass;
        public bool UsesRejectedWinterClass;
    }

    [Serializable]
    public sealed class PortableRuntimeV2StageDR2BFixedRectAuditResult
    {
        public bool PlayModeStopped;
        public bool AssetInjectionDisabled;
        public int CandidateVisualUnitCount;
        public long CandidateTriangleCount;
        public int CandidateBucketCount;
        public int FullRmbCount;
        public int PartialRmbCount;
        public int SourceMaterialIdentityCount;
        public int SummerEffectiveMaterialIdentityCount;
        public int WinterEffectiveMaterialIdentityCount;
        public int UnionEffectiveMaterialIdentityCount;
        public int IntersectionEffectiveMaterialIdentityCount;
        public int SummerChangedSourceIdentityCount;
        public int WinterChangedSourceIdentityCount;
        public int SummerChangedSourceReferenceCount;
        public int WinterChangedSourceReferenceCount;
        public int SummerUnchangedPairCount;
        public int SummerRemapOnlyPairCount;
        public int SummerContentChangingPairCount;
        public int SummerDimensionChangingPairCount;
        public int SummerMipCountChangingPairCount;
        public int SummerMaximumLodChangingPairCount;
        public int SummerSamplingChangingPairCount;
        public int WinterUnchangedPairCount;
        public int WinterRemapOnlyPairCount;
        public int WinterContentChangingPairCount;
        public int WinterDimensionChangingPairCount;
        public int WinterMipCountChangingPairCount;
        public int WinterMaximumLodChangingPairCount;
        public int WinterSamplingChangingPairCount;
        public int SeasonSwapSourceIdentityDifferenceCount;
        public int SeasonSwapContentDifferenceCount;
        public int SeasonPlanDifferenceCount;
        public int DecodedEffectiveIdentityCount;
        public int FailedEffectiveIdentityCount;
        public int BadEffectiveIdentityCount;
        public int BadSummerReferenceCount;
        public int BadWinterReferenceCount;
        public int CompatibleSummerVisualUnitCount;
        public int CompatibleWinterVisualUnitCount;
        public long CompatibleSummerTriangles;
        public long CompatibleWinterTriangles;
        public int CompatibleSummerBucketCount;
        public int CompatibleWinterBucketCount;
        public int CompatibleFullRmbCount;
        public int CompatibleFullBucketCount;
        public int CompatibleFullVisualUnitCount;
        public long CompatibleFullTriangles;
        public List<string> UnionClassKeys = new List<string>();
        public List<string> BadClassKeys = new List<string>();
        public List<string> BadEffectiveIdentityKeys = new List<string>();
        public List<PortableRuntimeV2StageDR2BRmbFailure> AffectedRmbs =
            new List<PortableRuntimeV2StageDR2BRmbFailure>();
        public List<string> CompatibleFullRmbIdentities = new List<string>();
        public List<PortableRuntimeV2StageDR2BTargetSummary> Targets =
            new List<PortableRuntimeV2StageDR2BTargetSummary>();
        public List<string> FirstMismatchDetails = new List<string>();

        public bool Gate1BPass
        {
            get { return BadEffectiveIdentityCount == 0 && FailedEffectiveIdentityCount == 0; }
        }

        public string FormatSummary()
        {
            StringBuilder summary = new StringBuilder();
            summary.AppendFormat(
                CultureInfo.InvariantCulture,
                "Stage D-R2B fixed normalized rect audit: source={0} summer={1} winter={2} union={3} intersection={4} decoded={5}/{6}",
                SourceMaterialIdentityCount,
                SummerEffectiveMaterialIdentityCount,
                WinterEffectiveMaterialIdentityCount,
                UnionEffectiveMaterialIdentityCount,
                IntersectionEffectiveMaterialIdentityCount,
                DecodedEffectiveIdentityCount,
                UnionEffectiveMaterialIdentityCount);
            summary.AppendLine();
            summary.AppendFormat(
                CultureInfo.InvariantCulture,
                "Gate1A summer=unchanged{0}/remapOnly{1}/content{2}/dimensions{3}/mips{4}/maxLod{5}/sampling{6}; winter=unchanged{7}/remapOnly{8}/content{9}/dimensions{10}/mips{11}/maxLod{12}/sampling{13}; seasonSwap=identity{14}/content{15}; rmbPlanDifferences={16}",
                SummerUnchangedPairCount,
                SummerRemapOnlyPairCount,
                SummerContentChangingPairCount,
                SummerDimensionChangingPairCount,
                SummerMipCountChangingPairCount,
                SummerMaximumLodChangingPairCount,
                SummerSamplingChangingPairCount,
                WinterUnchangedPairCount,
                WinterRemapOnlyPairCount,
                WinterContentChangingPairCount,
                WinterDimensionChangingPairCount,
                WinterMipCountChangingPairCount,
                WinterMaximumLodChangingPairCount,
                WinterSamplingChangingPairCount,
                SeasonSwapSourceIdentityDifferenceCount,
                SeasonSwapContentDifferenceCount,
                SeasonPlanDifferenceCount);
            summary.AppendLine();
            summary.AppendFormat(
                CultureInfo.InvariantCulture,
                "Gate1B pass={0} badIds={1} badClasses={2} affectedRmbs={3} affectedFull={4} affectedPartial={5} badRefs=summer{6}/winter{7}",
                Gate1BPass,
                BadEffectiveIdentityCount,
                string.Join(",", BadClassKeys.ToArray()),
                AffectedRmbs.Count,
                CountAffected(true),
                CountAffected(false),
                BadSummerReferenceCount,
                BadWinterReferenceCount);
            summary.AppendLine();
            summary.AppendFormat(
                CultureInfo.InvariantCulture,
                "compatibleFixedRect summer=units{0}/triangles{1}/buckets{2}; winter=units{3}/triangles{4}/buckets{5}; fullRmbs={6} buckets={7} units={8} triangles={9}",
                CompatibleSummerVisualUnitCount,
                CompatibleSummerTriangles,
                CompatibleSummerBucketCount,
                CompatibleWinterVisualUnitCount,
                CompatibleWinterTriangles,
                CompatibleWinterBucketCount,
                CompatibleFullRmbCount,
                CompatibleFullBucketCount,
                CompatibleFullVisualUnitCount,
                CompatibleFullTriangles);
            summary.AppendLine();
            summary.AppendLine("badIds=" + string.Join(",", BadEffectiveIdentityKeys.ToArray()));
            summary.AppendLine("affectedRmbs=" + string.Join(";", CompactAffectedRmbs().ToArray()));
            if (FirstMismatchDetails.Count > 0)
                summary.AppendLine("firstMismatches=" + string.Join(";", FirstMismatchDetails.ToArray()));
            return summary.ToString();
        }

        private int CountAffected(bool full)
        {
            int count = 0;
            for (int i = 0; i < AffectedRmbs.Count; i++)
            {
                if (AffectedRmbs[i].FullPolicyRenderer == full)
                    count++;
            }
            return count;
        }

        private List<string> CompactAffectedRmbs()
        {
            List<string> values = new List<string>();
            for (int i = 0; i < AffectedRmbs.Count; i++)
                values.Add(AffectedRmbs[i].Compact);
            return values;
        }
    }

    /// <summary>
    /// Pure fixed-rect/Point rules for the D-R2B gate. The base origin is
    /// assumed to be aligned to the terminal source LOD; an aligned origin
    /// only adds an integer offset and therefore does not change local texel
    /// selection.
    /// </summary>
    public static class PortableRuntimeV2StageDR2BFixedRectRules
    {
        public const string ProofShaderName = "Hidden/PortableRuntimeV2/StageDR2BFixedRectProof";

        public static int ExpectedMipDimension(int dimension, int mip)
        {
            return Math.Max(1, dimension >> mip);
        }

        public static int ComputeAlignmentQuantum(int mipCount)
        {
            return PortableRuntimeV2StageDR2ARules.ComputeAlignmentQuantum(mipCount);
        }

        public static bool IsBaseOriginTerminalLodAligned(int origin, int mipCount)
        {
            int quantum = ComputeAlignmentQuantum(mipCount);
            return origin >= 0 && quantum > 0 && origin % quantum == 0;
        }

        public static double Repeat(double value)
        {
            return value - Math.Floor(value);
        }

        public static int SourcePointIndex(double rawUv, int sourceDimension)
        {
            return (int)Math.Floor(Repeat(rawUv) * sourceDimension);
        }

        public static int FixedRectLocalPointIndex(
            double rawUv,
            int baseDimension,
            int mip)
        {
            double fixedExtent = baseDimension / (double)(1 << mip);
            return (int)Math.Floor(Repeat(rawUv) * fixedExtent);
        }

        public static bool TryFindAxisMismatch(
            int baseDimension,
            int mip,
            out PortableRuntimeV2StageDR2BFixedRectMismatch mismatch)
        {
            mismatch = null;
            if (baseDimension <= 0 || mip < 0 || mip >= 30)
                return false;

            int sourceDimension = ExpectedMipDimension(baseDimension, mip);
            double fixedExtent = baseDimension / (double)(1 << mip);
            for (int k = 0; k <= sourceDimension; k++)
            {
                double boundary = k / (double)sourceDimension;
                double epsilon = Math.Min(1e-7, 0.25 / Math.Max(1, sourceDimension));
                for (int deltaIndex = 0; deltaIndex < 3; deltaIndex++)
                {
                    double delta = deltaIndex == 0 ? -epsilon :
                        (deltaIndex == 1 ? 0.0 : epsilon);
                    double raw = boundary + delta;
                    double repeated = Repeat(raw);
                    int sourceIndex = (int)Math.Floor(repeated * sourceDimension);
                    int candidateIndex = (int)Math.Floor(repeated * fixedExtent);
                    if (sourceIndex != candidateIndex)
                    {
                        mismatch = new PortableRuntimeV2StageDR2BFixedRectMismatch
                        {
                            Axis = 0,
                            Mip = mip,
                            BaseDimension = baseDimension,
                            SourceDimension = sourceDimension,
                            FixedExtent = fixedExtent,
                            Boundary = boundary,
                            Delta = delta,
                            SourceIndex = sourceIndex,
                            CandidateIndex = candidateIndex,
                        };
                        return true;
                    }
                }
            }
            return false;
        }

        public static bool IsFixedNormalizedRectExact(
            int width,
            int height,
            int mipCount,
            out string detail)
        {
            detail = null;
            for (int axis = 0; axis < 2; axis++)
            {
                int dimension = axis == 0 ? width : height;
                for (int mip = 0; mip < mipCount; mip++)
                {
                    PortableRuntimeV2StageDR2BFixedRectMismatch mismatch;
                    if (TryFindAxisMismatch(dimension, mip, out mismatch))
                    {
                        mismatch.Axis = axis;
                        detail = mismatch.ToString();
                        return false;
                    }
                }
            }
            return true;
        }

        public static string BuildClassKey(
            int width,
            int height,
            int mipCount,
            TextureWrapMode wrap,
            FilterMode filter,
            bool isSrgb)
        {
            return string.Format(
                CultureInfo.InvariantCulture,
                "{0}x{1}/mip{2}/wrap={3}/filter={4}/color={5}",
                width,
                height,
                mipCount,
                wrap,
                filter,
                isSrgb ? "sRGB" : "Linear");
        }

        public static int ComputeShortPhysicalMipCount(int maximumSourceLod)
        {
            return maximumSourceLod < 0 ? 0 : maximumSourceLod + 1;
        }

        public static bool HasExactlyShortPhysicalMipCount(
            int physicalMipCount,
            int maximumSourceLod)
        {
            return physicalMipCount == ComputeShortPhysicalMipCount(maximumSourceLod);
        }

        public static bool HasNoPhysicalMipBelowSourceTerminal(
            int physicalMipCount,
            int sourceMipCount)
        {
            return physicalMipCount > 0 && sourceMipCount > 0 && physicalMipCount == sourceMipCount;
        }

        public static string BuildDeterministicSeasonalKey(
            string season,
            IList<string> effectiveIdentityKeys)
        {
            List<string> keys = new List<string>(effectiveIdentityKeys ?? new string[0]);
            keys.Sort(StringComparer.Ordinal);
            return (season ?? string.Empty) + "|" + string.Join(",", keys.ToArray());
        }

        public static int ComputeSourceSideReduction(
            int stockBucketCount,
            int v2Submissions)
        {
            return stockBucketCount - v2Submissions;
        }

        public static bool IsCorrectedClimateClosure(
            int summerCount,
            int winterCount,
            int unionCount,
            int intersectionCount)
        {
            return summerCount == 105 && winterCount == 105 &&
                unionCount == 138 && intersectionCount == 72;
        }

        public static bool IsProofOnlyShaderName(string shaderName)
        {
            return !string.IsNullOrEmpty(shaderName) &&
                shaderName.StartsWith("Hidden/", StringComparison.Ordinal);
        }

        public static bool CanPromoteS1(
            PortableRuntimeV2StageDR2BFixedRectAuditResult audit)
        {
            return audit != null && audit.Gate1BPass && audit.FailedEffectiveIdentityCount == 0;
        }
    }

    public static class PortableRuntimeV2StageDR2BFixedRectAudit
    {
        private sealed class ClosureData
        {
            public PortableRuntimeV2StageDR1CensusResult Census;
            public PortableRuntimeV2StageDR1PolicyProjection Policy;
            public Dictionary<string, string> SummerBySource =
                new Dictionary<string, string>(StringComparer.Ordinal);
            public Dictionary<string, string> WinterBySource =
                new Dictionary<string, string>(StringComparer.Ordinal);
            public HashSet<string> SourceKeys = new HashSet<string>(StringComparer.Ordinal);
            public HashSet<string> SummerKeys = new HashSet<string>(StringComparer.Ordinal);
            public HashSet<string> WinterKeys = new HashSet<string>(StringComparer.Ordinal);
            public HashSet<string> UnionKeys = new HashSet<string>(StringComparer.Ordinal);
            public HashSet<string> IntersectionKeys = new HashSet<string>(StringComparer.Ordinal);
            public Dictionary<string, PortableRuntimeV2StageDSourcePixels> Sources =
                new Dictionary<string, PortableRuntimeV2StageDSourcePixels>(StringComparer.Ordinal);
        }

        private sealed class PairCounts
        {
            public int Unchanged;
            public int RemapOnly;
            public int ContentChanging;
            public int DimensionChanging;
            public int MipCountChanging;
            public int MaximumLodChanging;
            public int SamplingChanging;
        }

        private static PortableRuntimeV2StageDR2BFixedRectAuditResult lastResult;

        public static PortableRuntimeV2StageDR2BFixedRectAuditResult LastResult
        {
            get { return lastResult; }
        }

        [MenuItem("Portable Runtime V2/Stage D-R2B/Run Fixed Rect NPOT Closure Audit")]
        public static void RunFromMenu()
        {
            if (EditorApplication.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("Portable Runtime V2 D-R2B audit refused to run in or during Play Mode.");
                return;
            }
            try
            {
                lastResult = RunCanonicalAudit();
                Debug.Log(lastResult.FormatSummary());
            }
            catch (Exception exception)
            {
                Debug.LogError("Portable Runtime V2 D-R2B audit failed closed: " + exception);
            }
        }

        public static PortableRuntimeV2StageDR2BFixedRectAuditResult RunCanonicalAudit()
        {
            if (EditorApplication.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("D-R2B requires Play Mode to remain stopped.");

            DaggerfallUnity dfUnity = DaggerfallUnity.Instance;
            if (dfUnity == null || !dfUnity.IsReady || dfUnity.ContentReader == null ||
                !dfUnity.ContentReader.IsReady || dfUnity.MaterialReader == null ||
                !dfUnity.MaterialReader.IsReady || dfUnity.MaterialReader.TextureReader == null)
                throw new InvalidOperationException("DaggerfallUnity readers must be ready for D-R2B.");
            if (DaggerfallUnity.Settings.AssetInjection)
                throw new InvalidOperationException("D-R2B requires AssetInjection=false.");

            ClosureData closure = BuildClosure(dfUnity);
            PortableRuntimeV2StageDR2BFixedRectAuditResult result =
                new PortableRuntimeV2StageDR2BFixedRectAuditResult
                {
                    PlayModeStopped = true,
                    AssetInjectionDisabled = true,
                    CandidateVisualUnitCount = closure.Policy.PotentialSourceUnitCount,
                    CandidateTriangleCount = closure.Policy.PotentialTriangles,
                    CandidateBucketCount = closure.Policy.TotalBucketCount,
                    FullRmbCount = closure.Policy.FullyCoverableRendererCount,
                    PartialRmbCount = closure.Policy.PartiallyCoverableRendererCount,
                    SourceMaterialIdentityCount = closure.SourceKeys.Count,
                    SummerEffectiveMaterialIdentityCount = closure.SummerKeys.Count,
                    WinterEffectiveMaterialIdentityCount = closure.WinterKeys.Count,
                    UnionEffectiveMaterialIdentityCount = closure.UnionKeys.Count,
                    IntersectionEffectiveMaterialIdentityCount = closure.IntersectionKeys.Count,
                    DecodedEffectiveIdentityCount = CountDecodedKeys(closure, closure.UnionKeys),
                };

            ComputeChangedSourceCounts(closure, result);
            ComputePairCounts(closure, closure.SummerBySource, true, result);
            ComputePairCounts(closure, closure.WinterBySource, false, result);
            ComputeSeasonSwapCounts(closure, result);
            ComputeSeasonPlanDifferences(closure, result);
            ComputeFixedRectClosure(closure, result);
            ComputeRmbOpportunities(closure, result);
            BuildClassLists(closure, result);
            BuildTargets(closure, result);
            lastResult = result;
            return result;
        }

        private static int CountDecodedKeys(ClosureData closure, IEnumerable<string> keys)
        {
            int count = 0;
            foreach (string key in keys)
            {
                if (closure.Sources.ContainsKey(key))
                    count++;
            }
            return count;
        }

        private static ClosureData BuildClosure(DaggerfallUnity dfUnity)
        {
            DFLocation location;
            if (!dfUnity.ContentReader.GetLocation("Daggerfall", "Daggerfall", out location))
                throw new InvalidOperationException("Canonical Daggerfall/Daggerfall location could not be loaded.");

            ClosureData closure = new ClosureData
            {
                Census = PortableRuntimeV2StageDR1Census.RunCanonicalDaggerfallCensus(),
            };
            closure.Policy = closure.Census.GetPolicy(
                PortableRuntimeV2StageDR1Policy.Policy2_RepeatConditionallyProven);
            if (closure.Policy == null)
                throw new InvalidOperationException("D-R1 Policy-2 projection is unavailable.");

            ClimateBases climate = ClimateSwaps.FromAPIClimateBase(location.Climate.ClimateType);
            for (int r = 0; r < closure.Census.Rmbs.Count; r++)
            {
                PortableRuntimeV2StageDR1SourceVisualUnit[] units =
                    closure.Census.Rmbs[r].CombinerVisualUnits;
                for (int u = 0; u < units.Length; u++)
                {
                    PortableRuntimeV2StageDR1SourceVisualUnit unit = units[u];
                    if (!PortableRuntimeV2StageDR1Rules.IsPolicyPotential(
                        PortableRuntimeV2StageDR1Policy.Policy2_RepeatConditionallyProven,
                        unit))
                        continue;

                    string sourceKey = PortableRuntimeV2StageDR2ACorrectiveClimateRules.BuildStockMaterialKey(
                        unit.TextureArchive,
                        unit.TextureRecord,
                        unit.Frame);
                    string summerKey = PortableRuntimeV2StageDR2ACorrectiveClimateRules.BuildEffectiveMaterialKey(
                        unit.TextureArchive,
                        unit.TextureRecord,
                        unit.Frame,
                        climate,
                        ClimateSeason.Summer);
                    string winterKey = PortableRuntimeV2StageDR2ACorrectiveClimateRules.BuildEffectiveMaterialKey(
                        unit.TextureArchive,
                        unit.TextureRecord,
                        unit.Frame,
                        climate,
                        ClimateSeason.Winter);
                    closure.SourceKeys.Add(sourceKey);
                    closure.SummerKeys.Add(summerKey);
                    closure.WinterKeys.Add(winterKey);
                    closure.SummerBySource[sourceKey] = summerKey;
                    closure.WinterBySource[sourceKey] = winterKey;
                }
            }

            closure.UnionKeys = new HashSet<string>(closure.SummerKeys, StringComparer.Ordinal);
            closure.UnionKeys.UnionWith(closure.WinterKeys);
            closure.IntersectionKeys = new HashSet<string>(closure.SummerKeys, StringComparer.Ordinal);
            closure.IntersectionKeys.IntersectWith(closure.WinterKeys);

            HashSet<string> decodeKeys = new HashSet<string>(closure.UnionKeys, StringComparer.Ordinal);
            decodeKeys.UnionWith(closure.SourceKeys);
            foreach (string key in decodeKeys)
            {
                string[] parts = key.Split(':');
                PortableRuntimeV2StageDSourcePixels source;
                string reason;
                if (!PortableRuntimeV2StageDSourceAudit.TryLoadOpaqueSource(
                    dfUnity,
                    int.Parse(parts[0], CultureInfo.InvariantCulture),
                    int.Parse(parts[1], CultureInfo.InvariantCulture),
                    int.Parse(parts[2], CultureInfo.InvariantCulture),
                    out source,
                    out reason))
                {
                    throw new InvalidOperationException("Effective/source identity failed closed: " + key + " - " + reason);
                }
                closure.Sources[key] = source;
            }
            return closure;
        }

        private static void ComputeChangedSourceCounts(
            ClosureData closure,
            PortableRuntimeV2StageDR2BFixedRectAuditResult result)
        {
            foreach (KeyValuePair<string, string> pair in closure.SummerBySource)
            {
                if (!string.Equals(pair.Key, pair.Value, StringComparison.Ordinal))
                    result.SummerChangedSourceIdentityCount++;
            }
            foreach (KeyValuePair<string, string> pair in closure.WinterBySource)
            {
                if (!string.Equals(pair.Key, pair.Value, StringComparison.Ordinal))
                    result.WinterChangedSourceIdentityCount++;
            }
        }

        private static void ComputePairCounts(
            ClosureData closure,
            Dictionary<string, string> mapping,
            bool summer,
            PortableRuntimeV2StageDR2BFixedRectAuditResult result)
        {
            PairCounts counts = new PairCounts();
            foreach (KeyValuePair<string, string> pair in mapping)
            {
                PortableRuntimeV2StageDSourcePixels source = closure.Sources[pair.Key];
                PortableRuntimeV2StageDSourcePixels effective = closure.Sources[pair.Value];
                bool archiveOrIdentityChanged = !string.Equals(pair.Key, pair.Value, StringComparison.Ordinal);
                bool contentChanged = source.ContentHash != effective.ContentHash;
                bool dimensionChanged = source.Width != effective.Width || source.Height != effective.Height;
                bool mipChanged = source.SourceMipCount != effective.SourceMipCount;
                bool maxLodChanged = source.SourceMipCount - 1 != effective.SourceMipCount - 1;
                bool samplingChanged = source.SourceWrapMode != effective.SourceWrapMode ||
                    source.SourceFilterMode != effective.SourceFilterMode ||
                    source.IsSrgb != effective.IsSrgb;
                if (!archiveOrIdentityChanged && !contentChanged && !dimensionChanged &&
                    !mipChanged && !maxLodChanged && !samplingChanged)
                    counts.Unchanged++;
                else if (archiveOrIdentityChanged && !contentChanged && !dimensionChanged &&
                    !mipChanged && !maxLodChanged && !samplingChanged)
                    counts.RemapOnly++;
                if (contentChanged) counts.ContentChanging++;
                if (dimensionChanged) counts.DimensionChanging++;
                if (mipChanged) counts.MipCountChanging++;
                if (maxLodChanged) counts.MaximumLodChanging++;
                if (samplingChanged) counts.SamplingChanging++;
            }

            if (summer)
            {
                result.SummerUnchangedPairCount = counts.Unchanged;
                result.SummerRemapOnlyPairCount = counts.RemapOnly;
                result.SummerContentChangingPairCount = counts.ContentChanging;
                result.SummerDimensionChangingPairCount = counts.DimensionChanging;
                result.SummerMipCountChangingPairCount = counts.MipCountChanging;
                result.SummerMaximumLodChangingPairCount = counts.MaximumLodChanging;
                result.SummerSamplingChangingPairCount = counts.SamplingChanging;
            }
            else
            {
                result.WinterUnchangedPairCount = counts.Unchanged;
                result.WinterRemapOnlyPairCount = counts.RemapOnly;
                result.WinterContentChangingPairCount = counts.ContentChanging;
                result.WinterDimensionChangingPairCount = counts.DimensionChanging;
                result.WinterMipCountChangingPairCount = counts.MipCountChanging;
                result.WinterMaximumLodChangingPairCount = counts.MaximumLodChanging;
                result.WinterSamplingChangingPairCount = counts.SamplingChanging;
            }
        }

        private static void ComputeSeasonSwapCounts(
            ClosureData closure,
            PortableRuntimeV2StageDR2BFixedRectAuditResult result)
        {
            foreach (string sourceKey in closure.SourceKeys)
            {
                string summerKey = closure.SummerBySource[sourceKey];
                string winterKey = closure.WinterBySource[sourceKey];
                if (!string.Equals(summerKey, winterKey, StringComparison.Ordinal))
                    result.SeasonSwapSourceIdentityDifferenceCount++;
                if (closure.Sources[summerKey].ContentHash != closure.Sources[winterKey].ContentHash)
                    result.SeasonSwapContentDifferenceCount++;
            }
        }

        private static void ComputeSeasonPlanDifferences(
            ClosureData closure,
            PortableRuntimeV2StageDR2BFixedRectAuditResult result)
        {
            for (int r = 0; r < closure.Census.Rmbs.Count; r++)
            {
                string summer = BuildSeasonPlanSignature(closure, closure.Census.Rmbs[r], true);
                string winter = BuildSeasonPlanSignature(closure, closure.Census.Rmbs[r], false);
                if (!string.Equals(summer, winter, StringComparison.Ordinal))
                    result.SeasonPlanDifferenceCount++;
            }
        }

        private static string BuildSeasonPlanSignature(
            ClosureData closure,
            PortableRuntimeV2StageDR1RmbAnalysis rmb,
            bool summer)
        {
            HashSet<string> entries = new HashSet<string>(StringComparer.Ordinal);
            HashSet<string> classes = new HashSet<string>(StringComparer.Ordinal);
            HashSet<int> maximumLods = new HashSet<int>();
            PortableRuntimeV2StageDR1SourceVisualUnit[] units = rmb.CombinerVisualUnits;
            for (int u = 0; u < units.Length; u++)
            {
                PortableRuntimeV2StageDR1SourceVisualUnit unit = units[u];
                if (!PortableRuntimeV2StageDR1Rules.IsPolicyPotential(
                    PortableRuntimeV2StageDR1Policy.Policy2_RepeatConditionallyProven,
                    unit))
                    continue;
                string sourceKey = PortableRuntimeV2StageDR2ACorrectiveClimateRules.BuildStockMaterialKey(
                    unit.TextureArchive,
                    unit.TextureRecord,
                    unit.Frame);
                string effectiveKey = summer ? closure.SummerBySource[sourceKey] : closure.WinterBySource[sourceKey];
                PortableRuntimeV2StageDSourcePixels source = closure.Sources[effectiveKey];
                entries.Add(effectiveKey);
                classes.Add(PortableRuntimeV2StageDR2ACorrectiveClimateRules.BuildSourceClassKey(source));
                maximumLods.Add(source.SourceMipCount - 1);
            }
            return entries.Count + "|" +
                string.Join(",", Sorted(classes)) + "|" +
                string.Join(",", SortedInts(maximumLods));
        }

        private static void ComputeFixedRectClosure(
            ClosureData closure,
            PortableRuntimeV2StageDR2BFixedRectAuditResult result)
        {
            Dictionary<string, string> details = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (string key in closure.UnionKeys)
            {
                PortableRuntimeV2StageDSourcePixels source = closure.Sources[key];
                string detail;
                if (!PortableRuntimeV2StageDR2BFixedRectRules.IsFixedNormalizedRectExact(
                    source.Width,
                    source.Height,
                    source.SourceMipCount,
                    out detail))
                {
                    result.BadEffectiveIdentityKeys.Add(key);
                    details[key] = detail;
                    result.BadClassKeys.Add(
                        PortableRuntimeV2StageDR2ACorrectiveClimateRules.BuildSourceClassKey(source));
                }
            }
            result.BadEffectiveIdentityKeys.Sort(StringComparer.Ordinal);
            result.BadClassKeys = UniqueSorted(result.BadClassKeys);
            result.BadEffectiveIdentityCount = result.BadEffectiveIdentityKeys.Count;
            foreach (KeyValuePair<string, string> pair in details)
                result.FirstMismatchDetails.Add(pair.Key + "[" + pair.Value + "]");
            result.FirstMismatchDetails.Sort(StringComparer.Ordinal);
        }

        private static void ComputeRmbOpportunities(
            ClosureData closure,
            PortableRuntimeV2StageDR2BFixedRectAuditResult result)
        {
            HashSet<string> bad = new HashSet<string>(result.BadEffectiveIdentityKeys, StringComparer.Ordinal);
            for (int r = 0; r < closure.Census.Rmbs.Count; r++)
            {
                PortableRuntimeV2StageDR1RmbAnalysis rmb = closure.Census.Rmbs[r];
                bool full = IsFullPolicyRmb(rmb);
                int candidateBuckets = 0;
                int candidateUnits = 0;
                long candidateTriangles = 0;
                bool rmbBad = false;
                int summerBadRefs = 0;
                int winterBadRefs = 0;
                HashSet<string> badInRmb = new HashSet<string>(StringComparer.Ordinal);

                PortableRuntimeV2StageDR1SourceVisualUnit[] units = rmb.CombinerVisualUnits;
                for (int u = 0; u < units.Length; u++)
                {
                    PortableRuntimeV2StageDR1SourceVisualUnit unit = units[u];
                    if (!PortableRuntimeV2StageDR1Rules.IsPolicyPotential(
                        PortableRuntimeV2StageDR1Policy.Policy2_RepeatConditionallyProven,
                        unit))
                        continue;
                    candidateUnits++;
                    candidateTriangles += unit.SourceTriangleCount;
                    string sourceKey = PortableRuntimeV2StageDR2ACorrectiveClimateRules.BuildStockMaterialKey(
                        unit.TextureArchive,
                        unit.TextureRecord,
                        unit.Frame);
                    string summerKey = closure.SummerBySource[sourceKey];
                    string winterKey = closure.WinterBySource[sourceKey];
                    if (bad.Contains(summerKey))
                    {
                        summerBadRefs++;
                        badInRmb.Add(summerKey);
                    }
                    if (bad.Contains(winterKey))
                    {
                        winterBadRefs++;
                        badInRmb.Add(winterKey);
                    }
                    if (!bad.Contains(summerKey))
                    {
                        result.CompatibleSummerVisualUnitCount++;
                        result.CompatibleSummerTriangles += unit.SourceTriangleCount;
                    }
                    if (!bad.Contains(winterKey))
                    {
                        result.CompatibleWinterVisualUnitCount++;
                        result.CompatibleWinterTriangles += unit.SourceTriangleCount;
                    }
                }

                for (int b = 0; b < rmb.CombinedMaterialBuckets.Length; b++)
                {
                    PortableRuntimeV2StageDR1CombinedMaterialBucket bucket = rmb.CombinedMaterialBuckets[b];
                    PortableRuntimeV2StageDR1CoverageState state = bucket.GetCoverage(
                        PortableRuntimeV2StageDR1Policy.Policy2_RepeatConditionallyProven);
                    if (state == PortableRuntimeV2StageDR1CoverageState.FullyPotentialV2_InRange ||
                        state == PortableRuntimeV2StageDR1CoverageState.FullyPotentialV2_IfRepeatProven)
                    {
                        candidateBuckets++;
                    }
                }

                if (summerBadRefs > 0)
                {
                    result.BadSummerReferenceCount += summerBadRefs;
                }
                if (winterBadRefs > 0)
                {
                    result.BadWinterReferenceCount += winterBadRefs;
                }

                int compatibleSummerBuckets = CountCompatibleBuckets(
                    closure,
                    rmb,
                    bad,
                    true);
                int compatibleWinterBuckets = CountCompatibleBuckets(
                    closure,
                    rmb,
                    bad,
                    false);
                result.CompatibleSummerBucketCount += compatibleSummerBuckets;
                result.CompatibleWinterBucketCount += compatibleWinterBuckets;

                if (badInRmb.Count > 0)
                {
                    rmbBad = true;
                    PortableRuntimeV2StageDR2BRmbFailure failure =
                        new PortableRuntimeV2StageDR2BRmbFailure
                        {
                            RmbIdentity = rmb.RmbIdentity,
                            BlockName = rmb.BlockName,
                            LayoutX = rmb.LayoutX,
                            LayoutY = rmb.LayoutY,
                            FullPolicyRenderer = full,
                            CandidateBucketCount = candidateBuckets,
                            CandidateVisualUnitCount = candidateUnits,
                            CandidateTriangles = candidateTriangles,
                            SummerBadReferenceCount = summerBadRefs,
                            WinterBadReferenceCount = winterBadRefs,
                            BadEffectiveIdentityKeys = new List<string>(badInRmb),
                        };
                    failure.BadEffectiveIdentityKeys.Sort(StringComparer.Ordinal);
                    result.AffectedRmbs.Add(failure);
                }

                if (full && !rmbBad)
                {
                    result.CompatibleFullRmbCount++;
                    result.CompatibleFullBucketCount += candidateBuckets;
                    result.CompatibleFullVisualUnitCount += candidateUnits;
                    result.CompatibleFullTriangles += candidateTriangles;
                    result.CompatibleFullRmbIdentities.Add(rmb.RmbIdentity);
                }
            }
            result.CompatibleFullRmbIdentities.Sort(StringComparer.Ordinal);
            result.AffectedRmbs.Sort(CompareRmbFailures);
        }

        private static int CountCompatibleBuckets(
            ClosureData closure,
            PortableRuntimeV2StageDR1RmbAnalysis rmb,
            HashSet<string> bad,
            bool summer)
        {
            int count = 0;
            for (int b = 0; b < rmb.CombinedMaterialBuckets.Length; b++)
            {
                PortableRuntimeV2StageDR1CombinedMaterialBucket bucket = rmb.CombinedMaterialBuckets[b];
                PortableRuntimeV2StageDR1CoverageState state = bucket.GetCoverage(
                    PortableRuntimeV2StageDR1Policy.Policy2_RepeatConditionallyProven);
                if (state != PortableRuntimeV2StageDR1CoverageState.FullyPotentialV2_InRange &&
                    state != PortableRuntimeV2StageDR1CoverageState.FullyPotentialV2_IfRepeatProven)
                    continue;

                bool bucketBad = false;
                for (int c = 0; c < bucket.Contributions.Count; c++)
                {
                    PortableRuntimeV2StageDR1SourceVisualUnit unit = bucket.Contributions[c];
                    if (!PortableRuntimeV2StageDR1Rules.IsPolicyPotential(
                        PortableRuntimeV2StageDR1Policy.Policy2_RepeatConditionallyProven,
                        unit))
                        continue;
                    string sourceKey = PortableRuntimeV2StageDR2ACorrectiveClimateRules.BuildStockMaterialKey(
                        unit.TextureArchive,
                        unit.TextureRecord,
                        unit.Frame);
                    string effectiveKey = summer ? closure.SummerBySource[sourceKey] : closure.WinterBySource[sourceKey];
                    if (bad.Contains(effectiveKey))
                    {
                        bucketBad = true;
                        break;
                    }
                }
                if (!bucketBad)
                    count++;
            }
            return count;
        }

        private static bool IsFullPolicyRmb(PortableRuntimeV2StageDR1RmbAnalysis rmb)
        {
            for (int b = 0; b < rmb.CombinedMaterialBuckets.Length; b++)
            {
                PortableRuntimeV2StageDR1CoverageState state = rmb.CombinedMaterialBuckets[b].GetCoverage(
                    PortableRuntimeV2StageDR1Policy.Policy2_RepeatConditionallyProven);
                if (state != PortableRuntimeV2StageDR1CoverageState.FullyPotentialV2_InRange &&
                    state != PortableRuntimeV2StageDR1CoverageState.FullyPotentialV2_IfRepeatProven)
                    return false;
            }
            return true;
        }

        private static void BuildClassLists(
            ClosureData closure,
            PortableRuntimeV2StageDR2BFixedRectAuditResult result)
        {
            foreach (string key in closure.UnionKeys)
            {
                PortableRuntimeV2StageDSourcePixels source = closure.Sources[key];
                result.UnionClassKeys.Add(
                    PortableRuntimeV2StageDR2ACorrectiveClimateRules.BuildSourceClassKey(source));
            }
            result.UnionClassKeys = UniqueSorted(result.UnionClassKeys);
        }

        private static void BuildTargets(
            ClosureData closure,
            PortableRuntimeV2StageDR2BFixedRectAuditResult result)
        {
            AddTarget(closure, result, "GRVEAL27.RMB", 2, 2, 625);
            AddTarget(closure, result, "CUSTAA05.RMB", 5, 6, 60);
            AddTarget(closure, result, "MARKAA00.RMB", 4, 4, 15);
            AddTarget(closure, result, "KDRAAL00.RMB", 6, 5, 379);
        }

        private static void AddTarget(
            ClosureData closure,
            PortableRuntimeV2StageDR2BFixedRectAuditResult result,
            string blockName,
            int layoutX,
            int layoutY,
            int blockIndex)
        {
            PortableRuntimeV2StageDR1RmbAnalysis target = null;
            for (int i = 0; i < closure.Census.Rmbs.Count; i++)
            {
                PortableRuntimeV2StageDR1RmbAnalysis candidate = closure.Census.Rmbs[i];
                if (candidate.LayoutX == layoutX && candidate.LayoutY == layoutY &&
                    string.Equals(candidate.BlockName, blockName, StringComparison.Ordinal))
                {
                    target = candidate;
                    break;
                }
            }
            if (target == null)
                return;

            PortableRuntimeV2StageDR2BTargetSummary summary = new PortableRuntimeV2StageDR2BTargetSummary
            {
                Name = blockName,
                LayoutX = layoutX,
                LayoutY = layoutY,
            };
            FillTargetSeason(closure, target, true, summary, result.BadEffectiveIdentityKeys);
            FillTargetSeason(closure, target, false, summary, result.BadEffectiveIdentityKeys);
            result.Targets.Add(summary);
        }

        private static void FillTargetSeason(
            ClosureData closure,
            PortableRuntimeV2StageDR1RmbAnalysis rmb,
            bool summer,
            PortableRuntimeV2StageDR2BTargetSummary summary,
            List<string> badKeys)
        {
            HashSet<string> entries = new HashSet<string>(StringComparer.Ordinal);
            HashSet<string> classes = new HashSet<string>(StringComparer.Ordinal);
            HashSet<int> lods = new HashSet<int>();
            PortableRuntimeV2StageDR1SourceVisualUnit[] units = rmb.CombinerVisualUnits;
            for (int u = 0; u < units.Length; u++)
            {
                PortableRuntimeV2StageDR1SourceVisualUnit unit = units[u];
                if (!PortableRuntimeV2StageDR1Rules.IsPolicyPotential(
                    PortableRuntimeV2StageDR1Policy.Policy2_RepeatConditionallyProven,
                    unit))
                    continue;
                string sourceKey = PortableRuntimeV2StageDR2ACorrectiveClimateRules.BuildStockMaterialKey(
                    unit.TextureArchive,
                    unit.TextureRecord,
                    unit.Frame);
                string effectiveKey = summer ? closure.SummerBySource[sourceKey] : closure.WinterBySource[sourceKey];
                PortableRuntimeV2StageDSourcePixels source = closure.Sources[effectiveKey];
                entries.Add(effectiveKey);
                classes.Add(PortableRuntimeV2StageDR2ACorrectiveClimateRules.BuildSourceClassKey(source));
                lods.Add(source.SourceMipCount - 1);
            }
            if (summer)
            {
                summary.SummerEffectiveEntryCount = entries.Count;
                summary.SummerClasses = Sorted(classes);
                summary.SummerMaximumLods = SortedInts(lods);
                summary.UsesRejectedSummerClass = ContainsRejected(entries, badKeys);
            }
            else
            {
                summary.WinterEffectiveEntryCount = entries.Count;
                summary.WinterClasses = Sorted(classes);
                summary.WinterMaximumLods = SortedInts(lods);
                summary.UsesRejectedWinterClass = ContainsRejected(entries, badKeys);
            }
        }

        private static bool ContainsRejected(HashSet<string> entries, List<string> badKeys)
        {
            for (int i = 0; i < badKeys.Count; i++)
            {
                if (entries.Contains(badKeys[i]))
                    return true;
            }
            return false;
        }

        private static int CompareRmbFailures(
            PortableRuntimeV2StageDR2BRmbFailure left,
            PortableRuntimeV2StageDR2BRmbFailure right)
        {
            int compare = left.LayoutY.CompareTo(right.LayoutY);
            if (compare != 0) return compare;
            compare = left.LayoutX.CompareTo(right.LayoutX);
            if (compare != 0) return compare;
            return string.CompareOrdinal(left.BlockName, right.BlockName);
        }

        private static List<string> Sorted(IEnumerable<string> values)
        {
            List<string> result = new List<string>(values);
            result.Sort(StringComparer.Ordinal);
            return result;
        }

        private static List<int> SortedInts(IEnumerable<int> values)
        {
            List<int> result = new List<int>(values);
            result.Sort();
            return result;
        }

        private static List<string> UniqueSorted(List<string> values)
        {
            HashSet<string> unique = new HashSet<string>(values, StringComparer.Ordinal);
            return Sorted(unique);
        }
    }

    [Serializable]
    public sealed class PortableRuntimeV2StageDR2BRasterProofResult
    {
        public bool Executed;
        public bool CleanupCompleted;
        public string GraphicsDevice;
        public bool D3D11PassCompiled;
        public int D3D11Errors;
        public int D3D11Warnings;
        public int GLES3Errors;
        public int GLES3Warnings;
        public string GLES3Diagnostic;
        public long ComparedPixels;
        public long DifferentPixels;
        public int MaximumChannelDifference;
        public long SourceMipTexelsCompared;
        public long SourceMipDifferentTexels;
        public int SourceMipMaximumChannelDifference;
        public int IdentitiesWithRasterMismatch;
        public int ControlIdentitiesCompared;
        public long ControlComparedPixels;
        public long ControlDifferentPixels;
        public List<string> IdentitySummaries = new List<string>();
        public string Failure;

        public string FormatSummary()
        {
            return string.Format(
                CultureInfo.InvariantCulture,
                "Stage D-R2B actual raster: executed={0} device={1} d3d11Compiled={2} d3d11Errors={3} d3d11Warnings={4} gles3Errors={5} gles3Warnings={6} comparedPixels={7} differentPixels={8} maxChannelDifference={9} sourceMipTexels={10} sourceMipDifferent={11} sourceMipMaxChannelDifference={12} identityMismatches={13} cleanup={14} controlIds={15} controlPixels={16} controlDifferent={17} failure={18} identities={19}",
                Executed,
                GraphicsDevice,
                D3D11PassCompiled,
                D3D11Errors,
                D3D11Warnings,
                GLES3Errors,
                GLES3Warnings,
                ComparedPixels,
                DifferentPixels,
                MaximumChannelDifference,
                SourceMipTexelsCompared,
                SourceMipDifferentTexels,
                SourceMipMaximumChannelDifference,
                IdentitiesWithRasterMismatch,
                CleanupCompleted,
                ControlIdentitiesCompared,
                ControlComparedPixels,
                ControlDifferentPixels,
                string.IsNullOrEmpty(Failure) ? "none" : Failure,
                string.Join(";", IdentitySummaries.ToArray()));
        }
    }

    /// <summary>
    /// Isolated D3D11 Editor raster proof for the corrected fixed-rect gate.
    /// It uses only transient textures/materials and a proof-only shader.
    /// </summary>
    public static class PortableRuntimeV2StageDR2BRasterProof
    {
        private const int RasterWidth = 128;
        private const int RasterHeight = 128;
        private static readonly Vector4[] UvCases =
        {
            new Vector4(1f, 1f, 0f, 0f),
            new Vector4(2.75f, 1.5f, -0.001f, -0.25f),
            new Vector4(7f, -3f, -0.37f, 0.11f),
            new Vector4(13f, 9f, -4.125f, -2.375f),
        };

        [MenuItem("Portable Runtime V2/Stage D-R2B/Run Fixed Rect Raster Proof")]
        public static void RunFromMenu()
        {
            Debug.Log(RunCanonicalProof().FormatSummary());
        }

        public static PortableRuntimeV2StageDR2BRasterProofResult RunCanonicalProof()
        {
            PortableRuntimeV2StageDR2BRasterProofResult result =
                new PortableRuntimeV2StageDR2BRasterProofResult
                {
                    GraphicsDevice = SystemInfo.graphicsDeviceType.ToString(),
                };
            List<Texture2D> ownedTextures = new List<Texture2D>();
            List<Material> ownedMaterials = new List<Material>();
            try
            {
                if (EditorApplication.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode)
                    throw new InvalidOperationException("Raster proof requires Play Mode to remain stopped.");
                if (DaggerfallUnity.Settings.AssetInjection)
                    throw new InvalidOperationException("Raster proof requires AssetInjection=false.");
                DaggerfallUnity dfUnity = DaggerfallUnity.Instance;
                if (dfUnity == null || !dfUnity.IsReady)
                    throw new InvalidOperationException("DaggerfallUnity is not ready for raster proof.");

                PortableRuntimeV2StageDR2BFixedRectAuditResult audit =
                    PortableRuntimeV2StageDR2BFixedRectAudit.RunCanonicalAudit();
                Shader shader = Shader.Find(PortableRuntimeV2StageDR2BFixedRectRules.ProofShaderName);
                if (shader == null)
                    throw new InvalidOperationException("D-R2B proof shader could not be resolved.");

                Material compileMaterial = new Material(shader)
                {
                    name = "PortableRuntimeV2.StageDR2B.FixedRect.CompileOnly",
                    hideFlags = HideFlags.HideAndDontSave,
                };
                ownedMaterials.Add(compileMaterial);
                AuditShader(shader, compileMaterial, result);

                List<string> rasterKeys = new List<string>(audit.BadEffectiveIdentityKeys);
                const string powerOfTwoControlKey = "33:0:0";
                if (!rasterKeys.Contains(powerOfTwoControlKey))
                    rasterKeys.Add(powerOfTwoControlKey);
                for (int identityIndex = 0; identityIndex < rasterKeys.Count; identityIndex++)
                {
                    string key = rasterKeys[identityIndex];
                    bool controlIdentity = string.Equals(key, powerOfTwoControlKey, StringComparison.Ordinal);
                    PortableRuntimeV2StageDSourcePixels source;
                    string reason;
                    string[] parts = key.Split(':');
                    if (!PortableRuntimeV2StageDSourceAudit.TryLoadOpaqueSource(
                        dfUnity,
                        int.Parse(parts[0], CultureInfo.InvariantCulture),
                        int.Parse(parts[1], CultureInfo.InvariantCulture),
                        int.Parse(parts[2], CultureInfo.InvariantCulture),
                        out source,
                        out reason))
                        throw new InvalidOperationException("Raster source failed: " + key + " - " + reason);

                    Texture2D sourceTexture = CreateAuthoritativeSourceTexture(source);
                    ownedTextures.Add(sourceTexture);
                    if (sourceTexture.mipmapCount != source.SourceMipCount)
                        throw new InvalidOperationException("Unity source mip count mismatch for " + key);
                    int pageDimension = NextPowerOfTwo(Math.Max(source.Width, source.Height));
                    Texture2D pageTexture = CreateAuthoredShortPage(source, sourceTexture, pageDimension);
                    ownedTextures.Add(pageTexture);
                    if (!PortableRuntimeV2StageDR2BFixedRectRules.HasNoPhysicalMipBelowSourceTerminal(
                        pageTexture.mipmapCount,
                        source.SourceMipCount))
                        throw new InvalidOperationException("Proof page has an unexpected physical mip tail for " + key);
                    CompareAuthoredMipContent(sourceTexture, pageTexture, source.SourceMipCount, result);

                    Material reference = CreateMaterial(shader, sourceTexture, null, false, Vector4.zero);
                    Material candidate = CreateMaterial(
                        shader,
                        null,
                        pageTexture,
                        true,
                        new Vector4(0f, 0f, source.Width / (float)pageDimension, source.Height / (float)pageDimension));
                    ownedMaterials.Add(reference);
                    ownedMaterials.Add(candidate);

                    long identityCompared = 0;
                    long identityDifferent = 0;
                    int identityMaximumError = 0;
                    for (int mip = 0; mip < source.SourceMipCount; mip++)
                    {
                        reference.SetFloat("_Lod", mip);
                        candidate.SetFloat("_Lod", mip);
                        for (int uvCase = 0; uvCase < UvCases.Length; uvCase++)
                        {
                            Vector4 uv = UvCases[uvCase];
                            reference.SetVector("_RawScale", uv);
                            candidate.SetVector("_RawScale", uv);
                            reference.SetVector("_RawOffset", new Vector4(uv.z, uv.w, 0f, 0f));
                            candidate.SetVector("_RawOffset", new Vector4(uv.z, uv.w, 0f, 0f));
                            Color32[] expected = Render(reference);
                            Color32[] actual = Render(candidate);
                            AddImageMetrics(
                                expected,
                                actual,
                                ref identityCompared,
                                ref identityDifferent,
                                ref identityMaximumError);
                        }
                    }

                    if (controlIdentity)
                    {
                        result.ControlIdentitiesCompared++;
                        result.ControlComparedPixels += identityCompared;
                        result.ControlDifferentPixels += identityDifferent;
                    }
                    else
                    {
                        result.ComparedPixels += identityCompared;
                        result.DifferentPixels += identityDifferent;
                        result.MaximumChannelDifference = Math.Max(
                            result.MaximumChannelDifference,
                            identityMaximumError);
                        if (identityDifferent > 0)
                            result.IdentitiesWithRasterMismatch++;
                    }
                    result.IdentitySummaries.Add(
                        string.Format(
                            CultureInfo.InvariantCulture,
                            "{0}:kind={1}:class={2}:mips={3}:pixels={4}:different={5}:maxChannelDifference={6}",
                            key,
                            controlIdentity ? "powerOfTwoControl" : "rejected",
                            PortableRuntimeV2StageDR2ACorrectiveClimateRules.BuildSourceClassKey(source),
                            source.SourceMipCount,
                            identityCompared,
                            identityDifferent,
                            identityMaximumError));
                }

                result.Executed = true;
                return result;
            }
            catch (Exception exception)
            {
                result.Failure = exception.GetType().Name + ": " + exception.Message;
                return result;
            }
            finally
            {
                for (int i = ownedMaterials.Count - 1; i >= 0; i--)
                    DestroyTransient(ownedMaterials[i]);
                for (int i = ownedTextures.Count - 1; i >= 0; i--)
                    DestroyTransient(ownedTextures[i]);
                result.CleanupCompleted = true;
            }
        }

        private static Texture2D CreateAuthoritativeSourceTexture(
            PortableRuntimeV2StageDSourcePixels source)
        {
            Texture2D texture = new Texture2D(
                source.Width,
                source.Height,
                TextureFormat.ARGB32,
                true,
                !source.IsSrgb)
            {
                name = "PortableRuntimeV2.StageDR2B.Source." + source.Identity.TextureArchive + "." + source.Identity.TextureRecord,
                hideFlags = HideFlags.HideAndDontSave,
            };
            texture.SetPixels32(source.Pixels);
            texture.Apply(true, false);
            texture.filterMode = source.SourceFilterMode;
            texture.wrapMode = source.SourceWrapMode;
            texture.anisoLevel = 0;
            return texture;
        }

        private static Texture2D CreateAuthoredShortPage(
            PortableRuntimeV2StageDSourcePixels source,
            Texture2D sourceTexture,
            int pageDimension)
        {
            Texture2D page = new Texture2D(
                pageDimension,
                pageDimension,
                TextureFormat.ARGB32,
                source.SourceMipCount,
                !source.IsSrgb)
            {
                name = "PortableRuntimeV2.StageDR2B.ShortPage." + source.Identity.TextureArchive + "." + source.Identity.TextureRecord,
                hideFlags = HideFlags.HideAndDontSave,
            };
            Color32 sentinel = new Color32(17, 231, 47, 255);
            for (int mip = 0; mip < source.SourceMipCount; mip++)
            {
                int pageWidth = Mathf.Max(1, pageDimension >> mip);
                int pageHeight = Mathf.Max(1, pageDimension >> mip);
                Color32[] pixels = new Color32[pageWidth * pageHeight];
                for (int i = 0; i < pixels.Length; i++)
                    pixels[i] = sentinel;
                int sourceWidth = Mathf.Max(1, sourceTexture.width >> mip);
                int sourceHeight = Mathf.Max(1, sourceTexture.height >> mip);
                Color32[] sourcePixels = sourceTexture.GetPixels32(mip);
                for (int y = 0; y < sourceHeight; y++)
                {
                    for (int x = 0; x < sourceWidth; x++)
                        pixels[y * pageWidth + x] = sourcePixels[y * sourceWidth + x];
                }
                page.SetPixels32(pixels, mip);
            }
            page.Apply(false, false);
            page.filterMode = FilterMode.Point;
            page.wrapMode = TextureWrapMode.Clamp;
            page.anisoLevel = 0;
            return page;
        }

        private static Material CreateMaterial(
            Shader shader,
            Texture2D sourceTexture,
            Texture2D pageTexture,
            bool candidate,
            Vector4 rect)
        {
            Material material = new Material(shader)
            {
                name = candidate
                    ? "PortableRuntimeV2.StageDR2B.Candidate"
                    : "PortableRuntimeV2.StageDR2B.Reference",
                hideFlags = HideFlags.HideAndDontSave,
            };
            material.SetTexture("_SourceTex", sourceTexture);
            material.SetTexture("_AtlasTex", pageTexture);
            material.SetVector("_Rect", rect);
            material.SetFloat("_UseCandidate", candidate ? 1f : 0f);
            return material;
        }

        private static void CompareAuthoredMipContent(
            Texture2D sourceTexture,
            Texture2D pageTexture,
            int sourceMipCount,
            PortableRuntimeV2StageDR2BRasterProofResult result)
        {
            for (int mip = 0; mip < sourceMipCount; mip++)
            {
                int sourceWidth = Mathf.Max(1, sourceTexture.width >> mip);
                int sourceHeight = Mathf.Max(1, sourceTexture.height >> mip);
                int pageWidth = Mathf.Max(1, pageTexture.width >> mip);
                Color32[] sourcePixels = sourceTexture.GetPixels32(mip);
                Color32[] pagePixels = pageTexture.GetPixels32(mip);
                for (int y = 0; y < sourceHeight; y++)
                {
                    for (int x = 0; x < sourceWidth; x++)
                    {
                        Color32 expected = sourcePixels[y * sourceWidth + x];
                        Color32 actual = pagePixels[y * pageWidth + x];
                        result.SourceMipTexelsCompared++;
                        int error = Mathf.Max(
                            Mathf.Max(Mathf.Abs(expected.r - actual.r), Mathf.Abs(expected.g - actual.g)),
                            Mathf.Max(Mathf.Abs(expected.b - actual.b), Mathf.Abs(expected.a - actual.a)));
                        if (error != 0)
                            result.SourceMipDifferentTexels++;
                        result.SourceMipMaximumChannelDifference = Math.Max(
                            result.SourceMipMaximumChannelDifference,
                            error);
                    }
                }
            }
            if (result.SourceMipDifferentTexels != 0)
                throw new InvalidOperationException("Authoritative source mip content was not copied byte-exactly.");
        }

        private static Color32[] Render(Material material)
        {
            RenderTexture target = RenderTexture.GetTemporary(
                RasterWidth,
                RasterHeight,
                0,
                RenderTextureFormat.ARGB32,
                RenderTextureReadWrite.Linear);
            RenderTexture previous = RenderTexture.active;
            Texture2D readback = new Texture2D(
                RasterWidth,
                RasterHeight,
                TextureFormat.RGBA32,
                false,
                true)
            {
                hideFlags = HideFlags.HideAndDontSave,
            };
            try
            {
                Graphics.Blit(Texture2D.blackTexture, target, material, 0);
                RenderTexture.active = target;
                readback.ReadPixels(new Rect(0f, 0f, RasterWidth, RasterHeight), 0, 0, false);
                readback.Apply(false, false);
                return readback.GetPixels32();
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target);
                DestroyTransient(readback);
            }
        }

        private static void AddImageMetrics(
            Color32[] expected,
            Color32[] actual,
            ref long compared,
            ref long different,
            ref int maximumError)
        {
            if (expected == null || actual == null || expected.Length != actual.Length)
                throw new InvalidOperationException("D-R2B raster dimensions differ.");
            compared += expected.Length;
            for (int i = 0; i < expected.Length; i++)
            {
                int error = Mathf.Max(
                    Mathf.Max(Mathf.Abs(expected[i].r - actual[i].r), Mathf.Abs(expected[i].g - actual[i].g)),
                    Mathf.Max(Mathf.Abs(expected[i].b - actual[i].b), Mathf.Abs(expected[i].a - actual[i].a)));
                if (error != 0)
                    different++;
                maximumError = Math.Max(maximumError, error);
            }
        }

        private static void AuditShader(
            Shader shader,
            Material material,
            PortableRuntimeV2StageDR2BRasterProofResult result)
        {
            try
            {
                ShaderUtil.CompilePass(material, 0, true);
                result.D3D11PassCompiled = ShaderUtil.IsPassCompiled(material, 0);
                CountShaderMessages(
                    ShaderUtil.GetShaderMessages(shader, ShaderCompilerPlatform.D3D),
                    out result.D3D11Errors,
                    out result.D3D11Warnings);
            }
            catch (Exception exception)
            {
                result.D3D11PassCompiled = false;
                result.D3D11Errors++;
                result.Failure = "D3D11 compile: " + exception.GetType().Name + ": " + exception.Message;
            }
            try
            {
                int errors;
                int warnings;
                CountShaderMessages(
                    ShaderUtil.GetShaderMessages(shader, ShaderCompilerPlatform.GLES3x),
                    out errors,
                    out warnings);
                result.GLES3Errors = errors;
                result.GLES3Warnings = warnings;
                result.GLES3Diagnostic = "ShaderUtil GLES3x diagnostics only; no device raster claim.";
            }
            catch (Exception exception)
            {
                result.GLES3Errors++;
                result.GLES3Diagnostic = exception.GetType().Name + ": " + exception.Message;
            }
        }

        private static void CountShaderMessages(
            ShaderMessage[] messages,
            out int errors,
            out int warnings)
        {
            errors = 0;
            warnings = 0;
            if (messages == null)
                return;
            for (int i = 0; i < messages.Length; i++)
            {
                string severity = messages[i].severity.ToString();
                if (severity.IndexOf("Error", StringComparison.OrdinalIgnoreCase) >= 0)
                    errors++;
                else if (severity.IndexOf("Warning", StringComparison.OrdinalIgnoreCase) >= 0)
                    warnings++;
            }
        }

        private static int NextPowerOfTwo(int value)
        {
            int result = 1;
            while (result < value)
                result <<= 1;
            return result;
        }

        private static void DestroyTransient(UnityEngine.Object value)
        {
            if (value != null)
                UnityEngine.Object.DestroyImmediate(value);
        }
    }
}
#endif
