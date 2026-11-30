#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop.PortableRuntimeV2;
using DaggerfallWorkshop.Utility;
using DaggerfallWorkshop.Utility.AssetInjection;
using UnityEditor;
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2.Editor
{
    public enum PortableRuntimeV2StageDR2AAlphaClass
    {
        Opaque = 0,
        AlphaRange = 1,
        Transparent = 2,
        Unknown = 3,
    }

    [Serializable]
    public sealed class PortableRuntimeV2StageDR2AMipDimension
    {
        public int Level;
        public int Width;
        public int Height;
        public long TexelCount;
        public int AlphaMin;
        public int AlphaMax;

        public string Compact
        {
            get
            {
                return string.Format(
                    CultureInfo.InvariantCulture,
                    "{0}:{1}x{2}[a{3}-{4}]",
                    Level,
                    Width,
                    Height,
                    AlphaMin,
                    AlphaMax);
            }
        }
    }

    [Serializable]
    public sealed class PortableRuntimeV2StageDR2ATextureIdentity
    {
        public string IdentityKey;
        public PortableRuntimeV2StageDSourceIdentity SourceIdentity;
        public int TextureArchive;
        public int TextureRecord;
        public int Frame;
        public ulong EffectiveVariantHash;
        public string EffectiveVariantIdentity;
        public string VariantDescription;
        public int Width;
        public int Height;
        public int MipmapCount;
        public int MaximumAuthoritativeLod;
        public int DeepestMipWidth;
        public int DeepestMipHeight;
        public TextureWrapMode WrapMode;
        public FilterMode FilterMode;
        public bool IsSrgb;
        public string ColorSpaceInterpretation;
        public int AlphaMin;
        public int AlphaMax;
        public PortableRuntimeV2StageDR2AAlphaClass AlphaClass;
        public bool Animated;
        public int FrameCount;
        public string FrameSemantics;
        public bool ReplacementRisk;
        public string ClimateVariant;
        public bool AuditSucceeded;
        public string AuditIssue;
        public bool WidthIsPowerOfTwo;
        public bool HeightIsPowerOfTwo;
        public bool AllMipDimensionsExpected;
        public bool OneBaseNormalizedRectExact;
        public int RequiredOriginAlignmentX;
        public int RequiredOriginAlignmentY;
        public long SourceMipTexels;
        public List<PortableRuntimeV2StageDR2AMipDimension> Mips =
            new List<PortableRuntimeV2StageDR2AMipDimension>();
        public int SourceVisualUnitCount;
        public long SourceTriangleCount;
        public int CombinedMaterialBucketCount;
        public int RmbCount;
        public List<string> RmbIdentities = new List<string>();

        public string DimensionMipClassKey
        {
            get
            {
                return PortableRuntimeV2StageDR2ARules.BuildTextureClassKey(this);
            }
        }

        public string MipDimensions
        {
            get
            {
                List<string> values = new List<string>();
                for (int i = 0; i < Mips.Count; i++)
                    values.Add(Mips[i].Compact);
                return string.Join(",", values.ToArray());
            }
        }
    }

    [Serializable]
    public sealed class PortableRuntimeV2StageDR2ATextureClass
    {
        public string ClassKey;
        public int Width;
        public int Height;
        public int MipmapCount;
        public int MaximumAuthoritativeLod;
        public TextureWrapMode WrapMode;
        public FilterMode FilterMode;
        public bool IsSrgb;
        public int RequiredOriginAlignmentX;
        public int RequiredOriginAlignmentY;
        public bool OneBaseNormalizedRectExact;
        public bool RequiresPerEntryMaxLodMetadata;
        public int IdentityCount;
        public long SourceMipTexels;
        public long SourceMipBytesRgba32;
        public List<string> IdentityKeys = new List<string>();
        public Dictionary<string, int> AlphaClassCounts =
            new Dictionary<string, int>(StringComparer.Ordinal);
    }

    [Serializable]
    public sealed class PortableRuntimeV2StageDR2AAtlasShape
    {
        public string IdentityKey;
        public int Width;
        public int Height;
        public int RequiredOriginAlignmentX;
        public int RequiredOriginAlignmentY;
        public int MipmapCount;
    }

    [Serializable]
    public sealed class PortableRuntimeV2StageDR2AAtlasEstimate
    {
        public bool Guarded;
        public int Gutter;
        public int AlignmentQuantumX;
        public int AlignmentQuantumY;
        public int PageMipmapCount;
        public int Dimension;
        public bool Fits1024;
        public bool Fits2048;
        public bool Impossible;
        public long AtlasMipTexels;
        public long AtlasRgba32Bytes;
        public long AtlasEtc2RgbEstimatedBytes;
        public int MetadataBytes;
        public string FailureReason;
    }

    [Serializable]
    public sealed class PortableRuntimeV2StageDR2ARmbProjection
    {
        public string RmbIdentity;
        public string BlockName;
        public int BlockIndex;
        public int LayoutX;
        public int LayoutY;
        public PortableRuntimeV2StageDR1RendererCoverage RendererCoverage;
        public List<string> CandidateTextureIdentityKeys = new List<string>();
        public List<string> CandidateTextureClassKeys = new List<string>();
        public int CandidateTextureCount;
        public int CandidateBucketCount;
        public int CandidateVisualUnitCount;
        public long CandidateTriangles;
        public int LegacyBucketCount;
        public int MixedBucketCount;
        public int UnknownBucketCount;
        public int LegacyVisualUnitCount;
        public long LegacyTriangles;
        public int UnknownVisualUnitCount;
        public long UnknownTriangles;
        public int MinimumSourceMipCount;
        public int MaximumSourceMipCount;
        public int MinimumMaximumLod;
        public int MaximumMaximumLod;
        public bool AllEntriesShareMaximumLod;
        public bool RequiresPerEntryMaxLodMetadata;
        public int CandidateAlignmentQuantumX;
        public int CandidateAlignmentQuantumY;
        public long SourceMipTexels;
        public long SourceMipBytesRgba32;
        public PortableRuntimeV2StageDR2AAtlasEstimate StrictPointAtlas;
        public PortableRuntimeV2StageDR2AAtlasEstimate ConservativeGuardedAtlas;
    }

    [Serializable]
    public sealed class PortableRuntimeV2StageDR2ABenefitProjection
    {
        public string Name;
        public int RmbCount;
        public int CandidateBucketCount;
        public double CandidateBucketPercent;
        public int CandidateVisualUnitCount;
        public double CandidateVisualUnitPercent;
        public long CandidateTriangles;
        public double CandidateTrianglePercent;
        public int LegacyBucketCount;
        public long LegacyTriangles;
        public int UniqueCandidateTextureCount;
        public int CompleteRendererSubmissionsPotentiallyRemovable;
        public int MinimumAtlasEntryCount;
        public int MedianAtlasEntryCount;
        public double MeanAtlasEntryCount;
        public int MaximumAtlasEntryCount;
        public int MinimumStrictAtlasDimension;
        public int MaximumStrictAtlasDimension;
        public int MinimumGuardedAtlasDimension;
        public int MaximumGuardedAtlasDimension;
        public long SourceMipTexels;
        public long SourceMipBytesRgba32;
        public long StrictAtlasMipTexels;
        public long StrictAtlasRgba32Bytes;
        public long ConservativeAtlasMipTexels;
        public long ConservativeAtlasRgba32Bytes;
    }

    [Serializable]
    public sealed class PortableRuntimeV2StageDR2AProofTarget
    {
        public string Purpose;
        public string RmbIdentity;
        public string BlockName;
        public int BlockIndex;
        public PortableRuntimeV2StageDR1RendererCoverage RendererCoverage;
        public int CandidateBucketCount;
        public int CandidateVisualUnitCount;
        public long CandidateTriangles;
        public int CandidateTextureCount;
        public int StrictAtlasDimension;
        public int GuardedAtlasDimension;
        public string TextureClassKeys;
    }

    [Serializable]
    public sealed class PortableRuntimeV2StageDR2ACensusResult
    {
        public string CensusLabel;
        public string RegionName;
        public string LocationName;
        public int MapId;
        public int ExpectedRmbCount;
        public int ActualRmbCount;
        public int D1CandidateTextureIdentityCount;
        public int DerivedCandidateTextureIdentityCount;
        public bool CandidateTextureIdentityCountReconciles;
        public int D1CandidateBucketCount;
        public int DerivedCandidateBucketCount;
        public int D1CandidateVisualUnitCount;
        public int DerivedCandidateVisualUnitCount;
        public long D1CandidateTriangles;
        public long DerivedCandidateTriangles;
        public int D1TotalCombinedMaterialBucketCount;
        public int D1TotalVisualUnitCount;
        public long D1TotalTriangles;
        public int D1FullyCoverableRmbCount;
        public int D1PartialRmbCount;
        public int FullRmbCount;
        public int PartialRmbCount;
        public int NotCoverableRmbCount;
        public int UnknownRmbCount;
        public int SourceIdentityAuditIssueCount;
        public List<string> ClassificationIssues = new List<string>();
        public List<PortableRuntimeV2StageDR2ATextureIdentity> Textures =
            new List<PortableRuntimeV2StageDR2ATextureIdentity>();
        public List<PortableRuntimeV2StageDR2ATextureClass> TextureClasses =
            new List<PortableRuntimeV2StageDR2ATextureClass>();
        public List<PortableRuntimeV2StageDR2ARmbProjection> Rmbs =
            new List<PortableRuntimeV2StageDR2ARmbProjection>();
        public PortableRuntimeV2StageDR2ABenefitProjection OptionA =
            new PortableRuntimeV2StageDR2ABenefitProjection { Name = "OptionA_FullyCoverableRmbs" };
        public PortableRuntimeV2StageDR2ABenefitProjection Partial =
            new PortableRuntimeV2StageDR2ABenefitProjection { Name = "PartialRmbs_OptionBOpportunity" };
        public List<PortableRuntimeV2StageDR2AProofTarget> ProofTargets =
            new List<PortableRuntimeV2StageDR2AProofTarget>();

        public bool ValidateReconciliation(out string error)
        {
            error = null;
            int candidateBuckets = 0;
            int candidateUnits = 0;
            long candidateTriangles = 0;
            int full = 0;
            int partial = 0;
            int notCoverable = 0;
            int unknown = 0;
            for (int i = 0; i < Rmbs.Count; i++)
            {
                PortableRuntimeV2StageDR2ARmbProjection rmb = Rmbs[i];
                candidateBuckets += rmb.CandidateBucketCount;
                candidateUnits += rmb.CandidateVisualUnitCount;
                candidateTriangles += rmb.CandidateTriangles;
                switch (rmb.RendererCoverage)
                {
                    case PortableRuntimeV2StageDR1RendererCoverage.FullyCoverable:
                        full++;
                        break;
                    case PortableRuntimeV2StageDR1RendererCoverage.PartiallyCoverable:
                        partial++;
                        break;
                    case PortableRuntimeV2StageDR1RendererCoverage.NotCoverable:
                        notCoverable++;
                        break;
                    default:
                        unknown++;
                        break;
                }
            }

            if (candidateBuckets != DerivedCandidateBucketCount ||
                candidateBuckets != D1CandidateBucketCount)
            {
                error = string.Format(
                    CultureInfo.InvariantCulture,
                    "Candidate bucket reconciliation failed: rows={0}, derived={1}, D1={2}.",
                    candidateBuckets,
                    DerivedCandidateBucketCount,
                    D1CandidateBucketCount);
                return false;
            }
            if (candidateUnits != DerivedCandidateVisualUnitCount ||
                candidateUnits != D1CandidateVisualUnitCount)
            {
                error = string.Format(
                    CultureInfo.InvariantCulture,
                    "Candidate visual-unit reconciliation failed: rows={0}, derived={1}, D1={2}.",
                    candidateUnits,
                    DerivedCandidateVisualUnitCount,
                    D1CandidateVisualUnitCount);
                return false;
            }
            if (candidateTriangles != DerivedCandidateTriangles ||
                candidateTriangles != D1CandidateTriangles)
            {
                error = string.Format(
                    CultureInfo.InvariantCulture,
                    "Candidate triangle reconciliation failed: rows={0}, derived={1}, D1={2}.",
                    candidateTriangles,
                    DerivedCandidateTriangles,
                    D1CandidateTriangles);
                return false;
            }
            if (full != FullRmbCount || partial != PartialRmbCount ||
                notCoverable != NotCoverableRmbCount || unknown != UnknownRmbCount ||
                full + partial + notCoverable + unknown != ActualRmbCount)
            {
                error = string.Format(
                    CultureInfo.InvariantCulture,
                    "Renderer coverage reconciliation failed: rows={0}/{1}/{2}/{3}, result={4}/{5}/{6}/{7}, RMBs={8}.",
                    full,
                    partial,
                    notCoverable,
                    unknown,
                    FullRmbCount,
                    PartialRmbCount,
                    NotCoverableRmbCount,
                    UnknownRmbCount,
                    ActualRmbCount);
                return false;
            }
            if (OptionA.CandidateBucketCount + Partial.CandidateBucketCount != candidateBuckets)
            {
                error = "Option-A and partial-RMB candidate bucket totals do not reconcile.";
                return false;
            }
            return true;
        }

        public string FormatSummary()
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendFormat(
                CultureInfo.InvariantCulture,
                "Stage D-R2A canonical Policy-2 census: {0}/{1} map={2} expectedRmbs={3} actualRmbs={4} d1TextureIds={5} derivedTextureIds={6} textureIdsReconcile={7}",
                RegionName,
                LocationName,
                MapId,
                ExpectedRmbCount,
                ActualRmbCount,
                D1CandidateTextureIdentityCount,
                DerivedCandidateTextureIdentityCount,
                CandidateTextureIdentityCountReconciles);
            sb.AppendLine();
            sb.AppendFormat(
                CultureInfo.InvariantCulture,
                "candidateBuckets d1={0} derived={1} candidateUnits d1={2} derived={3} candidateTriangles d1={4} derived={5}",
                D1CandidateBucketCount,
                DerivedCandidateBucketCount,
                D1CandidateVisualUnitCount,
                DerivedCandidateVisualUnitCount,
                D1CandidateTriangles,
                DerivedCandidateTriangles);
            sb.AppendLine();
            sb.AppendFormat(
                CultureInfo.InvariantCulture,
                "rendererCoverage full={0} partial={1} notCoverable={2} unknown={3} d1Full={4} d1Partial={5}",
                FullRmbCount,
                PartialRmbCount,
                NotCoverableRmbCount,
                UnknownRmbCount,
                D1FullyCoverableRmbCount,
                D1PartialRmbCount);
            sb.AppendLine();
            sb.AppendFormat(
                CultureInfo.InvariantCulture,
                "textureClasses={0} identityAuditIssues={1} classificationIssues={2}",
                TextureClasses.Count,
                SourceIdentityAuditIssueCount,
                ClassificationIssues.Count);
            sb.AppendLine();
            sb.AppendLine(FormatDistribution("dimensions", BuildDimensionDistribution()));
            sb.AppendLine(FormatDistribution("mipCounts", BuildMipCountDistribution()));
            sb.AppendLine(FormatDistribution("wrap", BuildWrapDistribution()));
            sb.AppendLine(FormatDistribution("filter", BuildFilterDistribution()));
            sb.AppendLine(FormatDistribution("colorSpace", BuildColorSpaceDistribution()));
            sb.AppendLine(FormatDistribution("alphaClass", BuildAlphaDistribution()));
            sb.AppendLine(FormatDistribution("alignment", BuildAlignmentDistribution()));
            sb.AppendLine(FormatDistribution("maxLod", BuildMaxLodDistribution()));
            sb.AppendLine(FormatDistribution("pageLodCompatibility", BuildPageLodCompatibilityDistribution()));
            sb.AppendLine(FormatAtlasDistribution());
            sb.AppendLine(FormatCostTotals());
            sb.AppendLine(FormatBenefit(OptionA));
            sb.AppendLine(FormatBenefit(Partial));
            if (ClassificationIssues.Count > 0)
            {
                sb.AppendLine("classificationIssues");
                for (int i = 0; i < ClassificationIssues.Count; i++)
                    sb.AppendLine(ClassificationIssues[i]);
            }
            return sb.ToString().TrimEnd();
        }

        public string FormatTopRmbTables()
        {
            StringBuilder sb = new StringBuilder();
            List<PortableRuntimeV2StageDR2ARmbProjection> all =
                new List<PortableRuntimeV2StageDR2ARmbProjection>(Rmbs);
            SortByCandidateBuckets(all);
            sb.AppendLine("Stage D-R2A top 10 RMBs by candidate bucket count");
            AppendTopRows(sb, all, 10);

            List<PortableRuntimeV2StageDR2ARmbProjection> full =
                new List<PortableRuntimeV2StageDR2ARmbProjection>();
            for (int i = 0; i < Rmbs.Count; i++)
            {
                if (Rmbs[i].RendererCoverage == PortableRuntimeV2StageDR1RendererCoverage.FullyCoverable)
                    full.Add(Rmbs[i]);
            }
            SortByCandidateBuckets(full);
            sb.AppendLine("Stage D-R2A top 10 fully-coverable RMBs by candidate bucket count");
            AppendTopRows(sb, full, 10);
            return sb.ToString().TrimEnd();
        }

        private static void SortByCandidateBuckets(List<PortableRuntimeV2StageDR2ARmbProjection> rmbs)
        {
            rmbs.Sort(delegate (PortableRuntimeV2StageDR2ARmbProjection left, PortableRuntimeV2StageDR2ARmbProjection right)
            {
                int compare = right.CandidateBucketCount.CompareTo(left.CandidateBucketCount);
                if (compare != 0) return compare;
                compare = right.CandidateTriangles.CompareTo(left.CandidateTriangles);
                if (compare != 0) return compare;
                return string.CompareOrdinal(left.RmbIdentity, right.RmbIdentity);
            });
        }

        private static void AppendTopRows(
            StringBuilder sb,
            List<PortableRuntimeV2StageDR2ARmbProjection> rows,
            int limit)
        {
            int count = Math.Min(limit, rows.Count);
            for (int i = 0; i < count; i++)
            {
                PortableRuntimeV2StageDR2ARmbProjection r = rows[i];
                sb.AppendFormat(
                    CultureInfo.InvariantCulture,
                    "rank={0} rmb={1} block={2}({3}) coverage={4} candidateBuckets={5} candidateUnits={6} candidateTriangles={7} candidateTextures={8} classes={9} strictAtlas={10} guardedAtlas={11} pageLod={12}",
                    i + 1,
                    r.RmbIdentity,
                    r.BlockName,
                    r.BlockIndex,
                    r.RendererCoverage,
                    r.CandidateBucketCount,
                    r.CandidateVisualUnitCount,
                    r.CandidateTriangles,
                    r.CandidateTextureCount,
                    r.CandidateTextureClassKeys.Count,
                    r.StrictPointAtlas == null ? 0 : r.StrictPointAtlas.Dimension,
                    r.ConservativeGuardedAtlas == null ? 0 : r.ConservativeGuardedAtlas.Dimension,
                    r.AllEntriesShareMaximumLod ? "same" : "heterogeneous");
                sb.AppendLine();
            }
        }

        public string FormatTextureClassTable()
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("Stage D-R2A texture/mip classes (classKey, identities, dimensions, mips, wrap, filter, color, alignment, exactRect, perEntryLod, sourceTexels)");
            for (int i = 0; i < TextureClasses.Count; i++)
            {
                PortableRuntimeV2StageDR2ATextureClass c = TextureClasses[i];
                sb.AppendFormat(
                    CultureInfo.InvariantCulture,
                    "{0} identities={1} dims={2}x{3} mips={4} maxLod={5} wrap={6} filter={7} color={8} align={9}x{10} exactRect={11} perEntryMaxLod={12} texels={13}",
                    c.ClassKey,
                    c.IdentityCount,
                    c.Width,
                    c.Height,
                    c.MipmapCount,
                    c.MaximumAuthoritativeLod,
                    c.WrapMode,
                    c.FilterMode,
                    c.IsSrgb ? "sRGB" : "Linear",
                    c.RequiredOriginAlignmentX,
                    c.RequiredOriginAlignmentY,
                    c.OneBaseNormalizedRectExact,
                    c.RequiresPerEntryMaxLodMetadata,
                    c.SourceMipTexels);
                sb.AppendLine();
            }
            return sb.ToString().TrimEnd();
        }

        public string FormatTextureIdentityTable()
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("Stage D-R2A effective Policy-2 texture identities");
            for (int i = 0; i < Textures.Count; i++)
            {
                PortableRuntimeV2StageDR2ATextureIdentity t = Textures[i];
                sb.AppendFormat(
                    CultureInfo.InvariantCulture,
                    "{0} hash=0x{1:X16} dims={2}x{3} mips={4} deepest={5}x{6} wrap={7} filter={8} color={9} alpha={10}:{11}-{12} animated={13} frames={14} risk={15} units={16} triangles={17} buckets={18} rmbs={19} align={20}x{21} exactRect={22} mipDims=[{23}] variant={24}",
                    t.IdentityKey,
                    t.EffectiveVariantHash,
                    t.Width,
                    t.Height,
                    t.MipmapCount,
                    t.DeepestMipWidth,
                    t.DeepestMipHeight,
                    t.WrapMode,
                    t.FilterMode,
                    t.ColorSpaceInterpretation,
                    t.AlphaClass,
                    t.AlphaMin,
                    t.AlphaMax,
                    t.Animated,
                    t.FrameCount,
                    t.ReplacementRisk,
                    t.SourceVisualUnitCount,
                    t.SourceTriangleCount,
                    t.CombinedMaterialBucketCount,
                    t.RmbCount,
                    t.RequiredOriginAlignmentX,
                    t.RequiredOriginAlignmentY,
                    t.OneBaseNormalizedRectExact,
                    t.MipDimensions,
                    t.VariantDescription);
                sb.AppendLine();
            }
            return sb.ToString().TrimEnd();
        }

        public string FormatRmbTable()
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("Stage D-R2A per-RMB projections (x,y,block,name,status,entries,classes,buckets,units,triangles,legacyBuckets,legacyTriangles,mips,maxLod,pageLod,strictAtlas,guardedAtlas,sourceTexels,strictTexels,guardedTexels)");
            for (int i = 0; i < Rmbs.Count; i++)
            {
                PortableRuntimeV2StageDR2ARmbProjection r = Rmbs[i];
                sb.AppendFormat(
                    CultureInfo.InvariantCulture,
                    "{0},{1},{2},{3},{4},entries={5},classes={6},candidateBuckets={7},candidateUnits={8},candidateTriangles={9},legacyBuckets={10},legacyTriangles={11},mips={12}-{13},maxLod={14}-{15},pageLod={16},strictAtlas={17},guardedAtlas={18},sourceTexels={19},strictTexels={20},guardedTexels={21}",
                    r.LayoutX,
                    r.LayoutY,
                    r.BlockName,
                    r.BlockIndex,
                    r.RendererCoverage,
                    r.CandidateTextureCount,
                    r.CandidateTextureClassKeys.Count,
                    r.CandidateBucketCount,
                    r.CandidateVisualUnitCount,
                    r.CandidateTriangles,
                    r.LegacyBucketCount,
                    r.LegacyTriangles,
                    r.MinimumSourceMipCount,
                    r.MaximumSourceMipCount,
                    r.MinimumMaximumLod,
                    r.MaximumMaximumLod,
                    r.AllEntriesShareMaximumLod,
                    r.StrictPointAtlas == null ? 0 : r.StrictPointAtlas.Dimension,
                    r.ConservativeGuardedAtlas == null ? 0 : r.ConservativeGuardedAtlas.Dimension,
                    r.SourceMipTexels,
                    r.StrictPointAtlas == null ? 0 : r.StrictPointAtlas.AtlasMipTexels,
                    r.ConservativeGuardedAtlas == null ? 0 : r.ConservativeGuardedAtlas.AtlasMipTexels);
                sb.AppendLine();
            }
            return sb.ToString().TrimEnd();
        }

        public string FormatTargets()
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("Stage D-R2A future proof targets");
            for (int i = 0; i < ProofTargets.Count; i++)
            {
                PortableRuntimeV2StageDR2AProofTarget t = ProofTargets[i];
                sb.AppendFormat(
                    CultureInfo.InvariantCulture,
                    "{0}: {1} block={2}({3}) coverage={4} candidateBuckets={5} candidateUnits={6} candidateTriangles={7} textureEntries={8} strictAtlas={9} guardedAtlas={10} classes={11}",
                    t.Purpose,
                    t.RmbIdentity,
                    t.BlockName,
                    t.BlockIndex,
                    t.RendererCoverage,
                    t.CandidateBucketCount,
                    t.CandidateVisualUnitCount,
                    t.CandidateTriangles,
                    t.CandidateTextureCount,
                    t.StrictAtlasDimension,
                    t.GuardedAtlasDimension,
                    t.TextureClassKeys);
                sb.AppendLine();
            }
            return sb.ToString().TrimEnd();
        }

        private string FormatBenefit(PortableRuntimeV2StageDR2ABenefitProjection benefit)
        {
            return string.Format(
                CultureInfo.InvariantCulture,
                "{0}: rmbs={1} buckets={2} ({3:P2}) units={4} ({5:P2}) triangles={6} ({7:P2}) textures={8} removableRenderers={9} entries=min:{10},median:{11},mean:{12:F2},max:{13} strictAtlas={14}-{15} guardedAtlas={16}-{17} sourceTexels={18} sourceBytes={19} strictAtlasTexels={20} strictAtlasBytes={21} guardedAtlasTexels={22} guardedAtlasBytes={23}",
                benefit.Name,
                benefit.RmbCount,
                benefit.CandidateBucketCount,
                benefit.CandidateBucketPercent,
                benefit.CandidateVisualUnitCount,
                benefit.CandidateVisualUnitPercent,
                benefit.CandidateTriangles,
                benefit.CandidateTrianglePercent,
                benefit.UniqueCandidateTextureCount,
                benefit.CompleteRendererSubmissionsPotentiallyRemovable,
                benefit.MinimumAtlasEntryCount,
                benefit.MedianAtlasEntryCount,
                benefit.MeanAtlasEntryCount,
                benefit.MaximumAtlasEntryCount,
                benefit.MinimumStrictAtlasDimension,
                benefit.MaximumStrictAtlasDimension,
                benefit.MinimumGuardedAtlasDimension,
                benefit.MaximumGuardedAtlasDimension,
                benefit.SourceMipTexels,
                benefit.SourceMipBytesRgba32,
                benefit.StrictAtlasMipTexels,
                benefit.StrictAtlasRgba32Bytes,
                benefit.ConservativeAtlasMipTexels,
                benefit.ConservativeAtlasRgba32Bytes);
        }

        private string FormatAtlasDistribution()
        {
            int strict256 = 0, strict512 = 0, strict1024 = 0, strictOver = 0, strictImpossible = 0;
            int guard256 = 0, guard512 = 0, guard1024 = 0, guardOver = 0, guardImpossible = 0;
            for (int i = 0; i < Rmbs.Count; i++)
            {
                CountDimension(Rmbs[i].StrictPointAtlas, ref strict256, ref strict512, ref strict1024, ref strictOver, ref strictImpossible);
                CountDimension(Rmbs[i].ConservativeGuardedAtlas, ref guard256, ref guard512, ref guard1024, ref guardOver, ref guardImpossible);
            }
            return string.Format(
                CultureInfo.InvariantCulture,
                "atlasDimensions strict<=256:{0},<=512:{1},<=1024:{2},>1024:{3},>2048OrImpossible:{4}; guarded<=256:{5},<=512:{6},<=1024:{7},>1024:{8},>2048OrImpossible:{9}",
                strict256,
                strict512,
                strict1024,
                strictOver,
                strictImpossible,
                guard256,
                guard512,
                guard1024,
                guardOver,
                guardImpossible);
        }

        private string FormatCostTotals()
        {
            long sourceTexels = 0;
            long sourceBytes = 0;
            long strictTexels = 0;
            long strictBytes = 0;
            long guardedTexels = 0;
            long guardedBytes = 0;
            long strictEtc2 = 0;
            long guardedEtc2 = 0;
            for (int i = 0; i < Rmbs.Count; i++)
            {
                sourceTexels += Rmbs[i].SourceMipTexels;
                sourceBytes += Rmbs[i].SourceMipBytesRgba32;
                if (Rmbs[i].StrictPointAtlas != null)
                {
                    strictTexels += Rmbs[i].StrictPointAtlas.AtlasMipTexels;
                    strictBytes += Rmbs[i].StrictPointAtlas.AtlasRgba32Bytes;
                    strictEtc2 += Rmbs[i].StrictPointAtlas.AtlasEtc2RgbEstimatedBytes;
                }
                if (Rmbs[i].ConservativeGuardedAtlas != null)
                {
                    guardedTexels += Rmbs[i].ConservativeGuardedAtlas.AtlasMipTexels;
                    guardedBytes += Rmbs[i].ConservativeGuardedAtlas.AtlasRgba32Bytes;
                    guardedEtc2 += Rmbs[i].ConservativeGuardedAtlas.AtlasEtc2RgbEstimatedBytes;
                }
            }
            return string.Format(
                CultureInfo.InvariantCulture,
                "globalUniqueSourceMipCost texels={0} rgba32Bytes={1}; perRmbSourceSum texels={2} rgba32Bytes={3}; strictAtlasSum texels={4} rgba32Bytes={5} etc2RgbEstimate={6}; guardedAtlasSum texels={7} rgba32Bytes={8} etc2RgbEstimate={9}",
                SumTextureMipTexels(),
                SumTextureMipTexels() * 4,
                sourceTexels,
                sourceBytes,
                strictTexels,
                strictBytes,
                strictEtc2,
                guardedTexels,
                guardedBytes,
                guardedEtc2);
        }

        private long SumTextureMipTexels()
        {
            long total = 0;
            for (int i = 0; i < Textures.Count; i++)
                total += Textures[i].SourceMipTexels;
            return total;
        }

        private Dictionary<string, int> BuildDimensionDistribution()
        {
            Dictionary<string, int> values = new Dictionary<string, int>(StringComparer.Ordinal);
            for (int i = 0; i < Textures.Count; i++)
                Increment(values, Textures[i].Width + "x" + Textures[i].Height);
            return values;
        }

        private Dictionary<string, int> BuildMipCountDistribution()
        {
            Dictionary<string, int> values = new Dictionary<string, int>(StringComparer.Ordinal);
            for (int i = 0; i < Textures.Count; i++)
                Increment(values, Textures[i].MipmapCount.ToString(CultureInfo.InvariantCulture));
            return values;
        }

        private Dictionary<string, int> BuildWrapDistribution()
        {
            Dictionary<string, int> values = new Dictionary<string, int>(StringComparer.Ordinal);
            for (int i = 0; i < Textures.Count; i++)
                Increment(values, Textures[i].WrapMode.ToString());
            return values;
        }

        private Dictionary<string, int> BuildFilterDistribution()
        {
            Dictionary<string, int> values = new Dictionary<string, int>(StringComparer.Ordinal);
            for (int i = 0; i < Textures.Count; i++)
                Increment(values, Textures[i].FilterMode.ToString());
            return values;
        }

        private Dictionary<string, int> BuildColorSpaceDistribution()
        {
            Dictionary<string, int> values = new Dictionary<string, int>(StringComparer.Ordinal);
            for (int i = 0; i < Textures.Count; i++)
                Increment(values, Textures[i].ColorSpaceInterpretation);
            return values;
        }

        private Dictionary<string, int> BuildAlphaDistribution()
        {
            Dictionary<string, int> values = new Dictionary<string, int>(StringComparer.Ordinal);
            for (int i = 0; i < Textures.Count; i++)
                Increment(values, Textures[i].AlphaClass.ToString());
            return values;
        }

        private Dictionary<string, int> BuildAlignmentDistribution()
        {
            Dictionary<string, int> values = new Dictionary<string, int>(StringComparer.Ordinal);
            for (int i = 0; i < Textures.Count; i++)
                Increment(values, Textures[i].RequiredOriginAlignmentX + "x" + Textures[i].RequiredOriginAlignmentY);
            return values;
        }

        private Dictionary<string, int> BuildMaxLodDistribution()
        {
            Dictionary<string, int> values = new Dictionary<string, int>(StringComparer.Ordinal);
            for (int i = 0; i < Textures.Count; i++)
                Increment(values, Textures[i].MaximumAuthoritativeLod.ToString(CultureInfo.InvariantCulture));
            return values;
        }

        private Dictionary<string, int> BuildPageLodCompatibilityDistribution()
        {
            Dictionary<string, int> values = new Dictionary<string, int>(StringComparer.Ordinal);
            for (int i = 0; i < Rmbs.Count; i++)
                Increment(values, Rmbs[i].AllEntriesShareMaximumLod ? "sameMaxLod" : "heterogeneousMaxLod");
            return values;
        }

        private static string FormatDistribution(string name, Dictionary<string, int> values)
        {
            List<string> keys = new List<string>(values.Keys);
            keys.Sort(StringComparer.Ordinal);
            List<string> parts = new List<string>();
            for (int i = 0; i < keys.Count; i++)
                parts.Add(keys[i] + "=" + values[keys[i]]);
            return name + "{" + string.Join(",", parts.ToArray()) + "}";
        }

        private static void Increment(Dictionary<string, int> values, string key)
        {
            int count;
            if (!values.TryGetValue(key, out count)) count = 0;
            values[key] = count + 1;
        }

        private static void CountDimension(
            PortableRuntimeV2StageDR2AAtlasEstimate estimate,
            ref int at256,
            ref int at512,
            ref int at1024,
            ref int over1024,
            ref int impossible)
        {
            if (estimate == null || estimate.Impossible || estimate.Dimension <= 0 || estimate.Dimension > 2048)
            {
                impossible++;
                return;
            }
            if (estimate.Dimension <= 256) at256++;
            else if (estimate.Dimension <= 512) at512++;
            else if (estimate.Dimension <= 1024) at1024++;
            else over1024++;
        }
    }

    public static class PortableRuntimeV2StageDR2ARules
    {
        public const int DefaultGuard = 4;
        public const int PreferredMaximumAtlasDimension = 1024;
        public const int HardMaximumAtlasDimension = 2048;
        public const int EstimatedMetadataBytesPerEntry = 32;

        public static string BuildIdentityKey(PortableRuntimeV2StageDSourceIdentity identity)
        {
            return string.Format(
                CultureInfo.InvariantCulture,
                "archive={0}:record={1}:frame={2}:variant=0x{3:X16}",
                identity.TextureArchive,
                identity.TextureRecord,
                identity.Frame,
                identity.EffectiveVariantHash);
        }

        public static string BuildTextureClassKey(PortableRuntimeV2StageDR2ATextureIdentity texture)
        {
            if (texture == null)
                return "invalid";
            return string.Format(
                CultureInfo.InvariantCulture,
                "{0}x{1}/mip{2}/wrap={3}/filter={4}/color={5}",
                texture.Width,
                texture.Height,
                texture.MipmapCount,
                texture.WrapMode,
                texture.FilterMode,
                texture.IsSrgb ? "sRGB" : "Linear");
        }

        public static int ExpectedMipDimension(int sourceDimension, int mipLevel)
        {
            if (sourceDimension <= 0 || mipLevel < 0)
                return 0;
            return Math.Max(1, sourceDimension >> mipLevel);
        }

        public static int ComputeAlignmentQuantum(int mipmapCount)
        {
            if (mipmapCount <= 1)
                return 1;
            if (mipmapCount - 1 >= 30)
                return int.MaxValue;
            return 1 << (mipmapCount - 1);
        }

        public static int AlignUp(int value, int quantum)
        {
            if (value <= 0)
                return 0;
            if (quantum <= 1)
                return value;
            long result = ((long)value + quantum - 1L) / quantum * quantum;
            return result > int.MaxValue ? int.MaxValue : (int)result;
        }

        public static bool IsPowerOfTwo(int value)
        {
            return value > 0 && (value & (value - 1)) == 0;
        }

        public static bool ValidateMipDimensions(
            int width,
            int height,
            IList<PortableRuntimeV2StageDR2AMipDimension> mips)
        {
            if (width <= 0 || height <= 0 || mips == null || mips.Count == 0)
                return false;
            for (int i = 0; i < mips.Count; i++)
            {
                if (mips[i] == null || mips[i].Level != i ||
                    mips[i].Width != ExpectedMipDimension(width, i) ||
                    mips[i].Height != ExpectedMipDimension(height, i) ||
                    mips[i].TexelCount != (long)mips[i].Width * mips[i].Height)
                    return false;
            }
            return true;
        }

        public static int ComputeMipCountForPage(int dimension, int maximumLod)
        {
            if (dimension <= 0 || maximumLod < 0)
                return 0;
            return maximumLod + 1;
        }

        public static long ComputeMipChainTexels(int dimension, int mipmapCount)
        {
            long total = 0;
            for (int mip = 0; mip < mipmapCount; mip++)
            {
                int side = ExpectedMipDimension(dimension, mip);
                total += (long)side * side;
            }
            return total;
        }

        public static long ComputeEtc2RgbBytes(int dimension, int mipmapCount)
        {
            long total = 0;
            for (int mip = 0; mip < mipmapCount; mip++)
            {
                int side = ExpectedMipDimension(dimension, mip);
                int blocks = (side + 3) / 4;
                total += (long)blocks * blocks * 8L;
            }
            return total;
        }

        public static bool TryEstimateAtlasDimension(
            IList<PortableRuntimeV2StageDR2AAtlasShape> shapes,
            bool guarded,
            int gutter,
            int maximumDimension,
            out int dimension,
            out int pageMipmapCount,
            out long atlasMipTexels,
            out string error)
        {
            dimension = 0;
            pageMipmapCount = 0;
            atlasMipTexels = 0;
            error = null;
            if (shapes == null || shapes.Count == 0)
                return true;
            if (gutter < 0 || maximumDimension <= 0 || !IsPowerOfTwo(maximumDimension))
            {
                error = "Invalid atlas estimator bounds.";
                return false;
            }

            int alignmentX = 1;
            int alignmentY = 1;
            int maxLod = 0;
            List<RectShape> rectangles = new List<RectShape>();
            for (int i = 0; i < shapes.Count; i++)
            {
                PortableRuntimeV2StageDR2AAtlasShape shape = shapes[i];
                if (shape == null || shape.Width <= 0 || shape.Height <= 0)
                {
                    error = "Atlas shape has invalid source dimensions.";
                    return false;
                }
                alignmentX = Math.Max(alignmentX, Math.Max(1, shape.RequiredOriginAlignmentX));
                alignmentY = Math.Max(alignmentY, Math.Max(1, shape.RequiredOriginAlignmentY));
                maxLod = Math.Max(maxLod, Math.Max(0, shape.MipmapCount - 1));
                int width = shape.Width + (guarded ? gutter * 2 : 0);
                int height = shape.Height + (guarded ? gutter * 2 : 0);
                width = AlignUp(width, alignmentX);
                height = AlignUp(height, alignmentY);
                if (width <= 0 || height <= 0 || width > maximumDimension || height > maximumDimension)
                {
                    error = "At least one aligned atlas cell exceeds the requested maximum dimension.";
                    return false;
                }
                rectangles.Add(new RectShape { Width = width, Height = height, Key = shape.IdentityKey ?? string.Empty });
            }

            rectangles.Sort(delegate (RectShape left, RectShape right)
            {
                int compare = right.Height.CompareTo(left.Height);
                if (compare != 0) return compare;
                compare = right.Width.CompareTo(left.Width);
                if (compare != 0) return compare;
                return string.CompareOrdinal(left.Key, right.Key);
            });

            for (int candidate = 1; candidate <= maximumDimension; candidate <<= 1)
            {
                if (!FitsShelf(rectangles, candidate, alignmentX, alignmentY))
                    continue;
                dimension = candidate;
                pageMipmapCount = ComputeMipCountForPage(candidate, maxLod);
                atlasMipTexels = ComputeMipChainTexels(candidate, pageMipmapCount);
                return true;
            }

            error = "Aligned atlas shapes do not fit the maximum dimension.";
            return false;
        }

        private sealed class RectShape
        {
            public int Width;
            public int Height;
            public string Key;
        }

private static bool FitsShelf(
            List<RectShape> rectangles,
            int pageDimension,
            int alignmentX,
            int alignmentY)
        {
            int x = 0;
            int y = 0;
            int rowHeight = 0;
            for (int i = 0; i < rectangles.Count; i++)
            {
                RectShape rect = rectangles[i];
                // A row wrap resets x, so the pre-wrap overflow check cannot prove
                // that this individual cell fits the candidate page dimension.
                if (rect.Width > pageDimension || rect.Height > pageDimension)
                    return false;

                x = AlignUp(x, alignmentX);
                if (x + rect.Width > pageDimension)
                {
                    y = AlignUp(y + rowHeight, alignmentY);
                    x = 0;
                    rowHeight = 0;
                }
                if (y + rect.Height > pageDimension)
                    return false;
                x += rect.Width;
                rowHeight = Math.Max(rowHeight, rect.Height);
            }
            return y + rowHeight <= pageDimension;
        }

        public static string DimensionBucket(int dimension, bool impossible)
        {
            if (impossible || dimension <= 0 || dimension > 2048)
                return ">2048/impossible";
            if (dimension <= 256) return "<=256";
            if (dimension <= 512) return "<=512";
            if (dimension <= 1024) return "<=1024";
            return ">1024";
        }
    }

    public static class PortableRuntimeV2StageDR2ACensus
    {
        private sealed class TextureUsage
        {
            public HashSet<string> VisualUnitIds = new HashSet<string>(StringComparer.Ordinal);
            public HashSet<string> BucketIds = new HashSet<string>(StringComparer.Ordinal);
            public HashSet<string> RmbIds = new HashSet<string>(StringComparer.Ordinal);
            public long TriangleCount;
        }

        private const int MaxMipAuditDimension = 2048;
        private const string MenuPath = "Portable Runtime V2/Stage D-R2A/Run Policy-2 Texture-Mip and Option-A Census";
        private static PortableRuntimeV2StageDR2ACensusResult lastResult;

        public static PortableRuntimeV2StageDR2ACensusResult LastResult
        {
            get { return lastResult; }
        }

        [MenuItem(MenuPath)]
        public static void RunCanonicalDaggerfallR2ACensusMenu()
        {
            if (EditorApplication.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("Portable Runtime V2 Stage D-R2A refused to run in or during Play Mode.");
                return;
            }

            try
            {
                lastResult = RunCanonicalDaggerfallR2ACensus();
                Debug.Log(lastResult.FormatSummary());
                Debug.Log(lastResult.FormatTextureClassTable());
                Debug.Log(lastResult.FormatRmbTable());
                Debug.Log(lastResult.FormatTopRmbTables());
                Debug.Log(lastResult.FormatTargets());
            }
            catch (Exception exception)
            {
                Debug.LogError("Portable Runtime V2 Stage D-R2A census failed closed: " + exception);
            }
        }

        public static PortableRuntimeV2StageDR2ACensusResult RunCanonicalDaggerfallR2ACensus()
        {
            if (EditorApplication.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Stage D-R2A requires Play Mode to remain stopped.");

            DaggerfallUnity dfUnity = DaggerfallUnity.Instance;
            if (dfUnity == null || !dfUnity.IsReady || dfUnity.ContentReader == null ||
                !dfUnity.ContentReader.IsReady || dfUnity.MeshReader == null || !dfUnity.MeshReader.IsReady ||
                dfUnity.MaterialReader == null || !dfUnity.MaterialReader.IsReady ||
                dfUnity.MaterialReader.TextureReader == null)
                throw new InvalidOperationException("DaggerfallUnity readers must be ready before the D-R2A census.");

            PortableRuntimeV2StageDR1CensusResult d1 =
                PortableRuntimeV2StageDR1Census.RunCanonicalDaggerfallCensus();
            PortableRuntimeV2StageDR1PolicyProjection d1Policy =
                d1.GetPolicy(PortableRuntimeV2StageDR1Policy.Policy2_RepeatConditionallyProven);
            if (d1Policy == null)
                throw new InvalidOperationException("D-R1 Policy-2 projection was not available.");

            PortableRuntimeV2StageDR2ACensusResult result = new PortableRuntimeV2StageDR2ACensusResult
            {
                CensusLabel = "canonical Policy-2 texture/mip and Option-A feasibility census",
                RegionName = d1.RegionName,
                LocationName = d1.LocationName,
                MapId = d1.MapId,
                ExpectedRmbCount = d1.ExpectedRmbLayoutCount,
                ActualRmbCount = d1.ActualRmbCount,
                D1CandidateTextureIdentityCount = CountD1CandidateTextureIdentities(d1.Rmbs),
                D1CandidateBucketCount = d1Policy.FullyCoverableBucketCount,
                D1CandidateVisualUnitCount = d1Policy.PotentialSourceUnitCount,
                D1CandidateTriangles = d1Policy.PotentialTriangles,
                D1TotalCombinedMaterialBucketCount = d1.Totals.UniquePerRmbCombinedMaterialBucketCount,
                D1TotalVisualUnitCount = d1.Totals.TotalCombinerInputSourceSubmeshCount,
                D1TotalTriangles = d1.Totals.TotalCombinerInputTriangles,
                D1FullyCoverableRmbCount = d1Policy.FullyCoverableRendererCount,
                D1PartialRmbCount = d1Policy.PartiallyCoverableRendererCount,
            };

            Dictionary<string, PortableRuntimeV2StageDR2ATextureIdentity> textures =
                new Dictionary<string, PortableRuntimeV2StageDR2ATextureIdentity>(StringComparer.Ordinal);
            Dictionary<string, string> stockToIdentity =
                new Dictionary<string, string>(StringComparer.Ordinal);
            Dictionary<string, TextureUsage> textureUsage =
                new Dictionary<string, TextureUsage>(StringComparer.Ordinal);
            List<PortableRuntimeV2StageDR2ARmbProjection> rmbs = new List<PortableRuntimeV2StageDR2ARmbProjection>();

            for (int r = 0; r < d1.Rmbs.Count; r++)
            {
                PortableRuntimeV2StageDR1RmbAnalysis d1Rmb = d1.Rmbs[r];
                PortableRuntimeV2StageDR2ARmbProjection rmb = BuildRmbProjection(
                    dfUnity,
                    d1Rmb,
                    textures,
                    stockToIdentity,
                    textureUsage,
                    result);
                rmbs.Add(rmb);
            }

            rmbs.Sort(CompareRmbs);
            result.Rmbs = rmbs;
            result.Textures = new List<PortableRuntimeV2StageDR2ATextureIdentity>(textures.Values);
            result.Textures.Sort(CompareTextures);
            BuildTextureUsageSummaries(result.Textures, textureUsage);
            result.TextureClasses = BuildTextureClasses(result.Textures);
            result.DerivedCandidateTextureIdentityCount = result.Textures.Count;
            result.CandidateTextureIdentityCountReconciles =
                result.DerivedCandidateTextureIdentityCount == result.D1CandidateTextureIdentityCount;
            result.DerivedCandidateBucketCount = SumCandidateBuckets(result.Rmbs);
            result.DerivedCandidateVisualUnitCount = SumCandidateUnits(result.Rmbs);
            result.DerivedCandidateTriangles = SumCandidateTriangles(result.Rmbs);
            result.FullRmbCount = CountRendererCoverage(result.Rmbs, PortableRuntimeV2StageDR1RendererCoverage.FullyCoverable);
            result.PartialRmbCount = CountRendererCoverage(result.Rmbs, PortableRuntimeV2StageDR1RendererCoverage.PartiallyCoverable);
            result.NotCoverableRmbCount = CountRendererCoverage(result.Rmbs, PortableRuntimeV2StageDR1RendererCoverage.NotCoverable);
            result.UnknownRmbCount = CountRendererCoverage(result.Rmbs, PortableRuntimeV2StageDR1RendererCoverage.Unknown);
            result.OptionA = BuildBenefit(
                "OptionA_FullyCoverableRmbs",
                result.Rmbs,
                true,
                result.D1TotalCombinedMaterialBucketCount,
                result.D1TotalVisualUnitCount,
                result.D1TotalTriangles);
            result.Partial = BuildBenefit(
                "PartialRmbs_OptionBOpportunity",
                result.Rmbs,
                false,
                result.D1TotalCombinedMaterialBucketCount,
                result.D1TotalVisualUnitCount,
                result.D1TotalTriangles);
            result.ProofTargets = BuildProofTargets(result.Rmbs);

            string reconciliationError;
            if (!result.ValidateReconciliation(out reconciliationError))
                result.ClassificationIssues.Add(reconciliationError);
            return result;
        }

        private static int CountD1CandidateTextureIdentities(
            List<PortableRuntimeV2StageDR1RmbAnalysis> rmbs)
        {
            HashSet<string> identities = new HashSet<string>(StringComparer.Ordinal);
            if (rmbs == null)
                return 0;
            for (int r = 0; r < rmbs.Count; r++)
            {
                PortableRuntimeV2StageDR1SourceVisualUnit[] units = rmbs[r].CombinerVisualUnits;
                for (int u = 0; u < units.Length; u++)
                {
                    PortableRuntimeV2StageDR1SourceVisualUnit unit = units[u];
                    if (!PortableRuntimeV2StageDR1Rules.IsPolicyPotential(
                        PortableRuntimeV2StageDR1Policy.Policy2_RepeatConditionallyProven,
                        unit))
                        continue;
                    identities.Add(string.Format(
                        CultureInfo.InvariantCulture,
                        "archive={0}:record={1}:frame={2}",
                        unit.TextureArchive,
                        unit.TextureRecord,
                        unit.Frame));
                }
            }
            return identities.Count;
        }

        private static PortableRuntimeV2StageDR2ARmbProjection BuildRmbProjection(
            DaggerfallUnity dfUnity,
            PortableRuntimeV2StageDR1RmbAnalysis d1Rmb,
            Dictionary<string, PortableRuntimeV2StageDR2ATextureIdentity> textures,
            Dictionary<string, string> stockToIdentity,
            Dictionary<string, TextureUsage> textureUsage,
            PortableRuntimeV2StageDR2ACensusResult result)
        {
            PortableRuntimeV2StageDR2ARmbProjection rmb = new PortableRuntimeV2StageDR2ARmbProjection
            {
                RmbIdentity = d1Rmb.RmbIdentity,
                BlockName = d1Rmb.BlockName,
                BlockIndex = d1Rmb.BlockIndex,
                LayoutX = d1Rmb.LayoutX,
                LayoutY = d1Rmb.LayoutY,
                RendererCoverage = ClassifyRendererCoverage(d1Rmb),
                MinimumSourceMipCount = int.MaxValue,
                MinimumMaximumLod = int.MaxValue,
            };

            HashSet<string> candidateTextureKeys = new HashSet<string>(StringComparer.Ordinal);
            HashSet<string> candidateClassKeys = new HashSet<string>(StringComparer.Ordinal);
            List<PortableRuntimeV2StageDR2AAtlasShape> shapes = new List<PortableRuntimeV2StageDR2AAtlasShape>();
            HashSet<string> addedShapes = new HashSet<string>(StringComparer.Ordinal);

            for (int u = 0; u < d1Rmb.CombinerVisualUnits.Length; u++)
            {
                PortableRuntimeV2StageDR1SourceVisualUnit unit = d1Rmb.CombinerVisualUnits[u];
                bool candidate = PortableRuntimeV2StageDR1Rules.IsPolicyPotential(
                    PortableRuntimeV2StageDR1Policy.Policy2_RepeatConditionallyProven,
                    unit);
                if (candidate)
                {
                    rmb.CandidateVisualUnitCount++;
                    rmb.CandidateTriangles += unit.SourceTriangleCount;
                    PortableRuntimeV2StageDR2ATextureIdentity texture = GetOrAuditTexture(
                        dfUnity,
                        unit,
                        textures,
                        stockToIdentity,
                        textureUsage,
                        result);
                    if (texture != null)
                    {
                        candidateTextureKeys.Add(texture.IdentityKey);
                        candidateClassKeys.Add(texture.DimensionMipClassKey);
                        TrackTextureUsage(
                            textureUsage,
                            texture.IdentityKey,
                            unit.VisualUnitId,
                            unit.SourceTriangleCount,
                            rmb.RmbIdentity,
                            null);
                        if (texture.MipmapCount > 0)
                        {
                            rmb.MinimumSourceMipCount = Math.Min(rmb.MinimumSourceMipCount, texture.MipmapCount);
                            rmb.MaximumSourceMipCount = Math.Max(rmb.MaximumSourceMipCount, texture.MipmapCount);
                            rmb.MinimumMaximumLod = Math.Min(rmb.MinimumMaximumLod, texture.MaximumAuthoritativeLod);
                            rmb.MaximumMaximumLod = Math.Max(rmb.MaximumMaximumLod, texture.MaximumAuthoritativeLod);
                            rmb.CandidateAlignmentQuantumX = Math.Max(rmb.CandidateAlignmentQuantumX, texture.RequiredOriginAlignmentX);
                            rmb.CandidateAlignmentQuantumY = Math.Max(rmb.CandidateAlignmentQuantumY, texture.RequiredOriginAlignmentY);
                            if (addedShapes.Add(texture.IdentityKey))
                            {
                                shapes.Add(new PortableRuntimeV2StageDR2AAtlasShape
                                {
                                    IdentityKey = texture.IdentityKey,
                                    Width = texture.Width,
                                    Height = texture.Height,
                                    RequiredOriginAlignmentX = texture.RequiredOriginAlignmentX,
                                    RequiredOriginAlignmentY = texture.RequiredOriginAlignmentY,
                                    MipmapCount = texture.MipmapCount,
                                });
                            }
                        }
                    }
                }
                else
                {
                    rmb.LegacyVisualUnitCount++;
                    rmb.LegacyTriangles += unit.SourceTriangleCount;
                }
            }

            if (candidateTextureKeys.Count == 0)
            {
                rmb.MinimumSourceMipCount = 0;
                rmb.MinimumMaximumLod = 0;
            }
            rmb.CandidateTextureIdentityKeys = new List<string>(candidateTextureKeys);
            rmb.CandidateTextureIdentityKeys.Sort(StringComparer.Ordinal);
            rmb.CandidateTextureClassKeys = new List<string>(candidateClassKeys);
            rmb.CandidateTextureClassKeys.Sort(StringComparer.Ordinal);
            rmb.CandidateTextureCount = rmb.CandidateTextureIdentityKeys.Count;
            rmb.AllEntriesShareMaximumLod = rmb.CandidateTextureCount == 0 ||
                rmb.MinimumMaximumLod == rmb.MaximumMaximumLod;
            rmb.RequiresPerEntryMaxLodMetadata = !rmb.AllEntriesShareMaximumLod;

            for (int b = 0; b < d1Rmb.CombinedMaterialBuckets.Length; b++)
            {
                PortableRuntimeV2StageDR1CombinedMaterialBucket bucket = d1Rmb.CombinedMaterialBuckets[b];
                PortableRuntimeV2StageDR1CoverageState state = bucket.GetCoverage(
                    PortableRuntimeV2StageDR1Policy.Policy2_RepeatConditionallyProven);
                if (PortableRuntimeV2StageDR1Rules.IsRemovableWithoutSourceSplit(state))
                {
                    rmb.CandidateBucketCount++;
                    string bucketId = string.Format(
                        CultureInfo.InvariantCulture,
                        "{0}:bucket={1}",
                        rmb.RmbIdentity,
                        bucket.StockMaterialKey);
                    for (int c = 0; c < bucket.Contributions.Count; c++)
                    {
                        PortableRuntimeV2StageDR1SourceVisualUnit contribution = bucket.Contributions[c];
                        if (!PortableRuntimeV2StageDR1Rules.IsPolicyPotential(
                            PortableRuntimeV2StageDR1Policy.Policy2_RepeatConditionallyProven,
                            contribution))
                            continue;
                        PortableRuntimeV2StageDR2ATextureIdentity texture = GetOrAuditTexture(
                            dfUnity,
                            contribution,
                            textures,
                            stockToIdentity,
                            textureUsage,
                            result);
                        if (texture != null)
                            TrackTextureUsage(
                                textureUsage,
                                texture.IdentityKey,
                                null,
                                0,
                                rmb.RmbIdentity,
                                bucketId);
                    }
                }
                else if (state == PortableRuntimeV2StageDR1CoverageState.MixedPotentialAndLegacy)
                    rmb.MixedBucketCount++;
                else if (state == PortableRuntimeV2StageDR1CoverageState.InvalidUnknown)
                    rmb.UnknownBucketCount++;
                else
                    rmb.LegacyBucketCount++;
            }

            for (int i = 0; i < rmb.CandidateTextureIdentityKeys.Count; i++)
            {
                PortableRuntimeV2StageDR2ATextureIdentity texture;
                if (!textures.TryGetValue(rmb.CandidateTextureIdentityKeys[i], out texture))
                    continue;
                rmb.SourceMipTexels += texture.SourceMipTexels;
                rmb.SourceMipBytesRgba32 += texture.SourceMipTexels * 4L;
            }

            rmb.StrictPointAtlas = MakeAtlasEstimate(shapes, false);
            rmb.ConservativeGuardedAtlas = MakeAtlasEstimate(shapes, true);
            return rmb;
        }

        private static PortableRuntimeV2StageDR2ATextureIdentity GetOrAuditTexture(
            DaggerfallUnity dfUnity,
            PortableRuntimeV2StageDR1SourceVisualUnit unit,
            Dictionary<string, PortableRuntimeV2StageDR2ATextureIdentity> textures,
            Dictionary<string, string> stockToIdentity,
            Dictionary<string, TextureUsage> textureUsage,
            PortableRuntimeV2StageDR2ACensusResult result)
        {
            string stockKey = string.Format(
                CultureInfo.InvariantCulture,
                "archive={0}:record={1}:frame={2}",
                unit.TextureArchive,
                unit.TextureRecord,
                unit.Frame);
            string identityKey;
            if (stockToIdentity.TryGetValue(stockKey, out identityKey))
            {
                PortableRuntimeV2StageDR2ATextureIdentity existing;
                if (textures.TryGetValue(identityKey, out existing))
                    return existing;
            }

            PortableRuntimeV2StageDSourcePixels source;
            string reason;
            if (!PortableRuntimeV2StageDSourceAudit.TryLoadOpaqueSource(
                dfUnity,
                unit.TextureArchive,
                unit.TextureRecord,
                unit.Frame,
                out source,
                out reason))
            {
                result.SourceIdentityAuditIssueCount++;
                result.ClassificationIssues.Add(
                    string.Format(
                        CultureInfo.InvariantCulture,
                        "Texture audit failed for {0}:{1}:{2}: {3}",
                        unit.TextureArchive,
                        unit.TextureRecord,
                        unit.Frame,
                        reason));
                PortableRuntimeV2StageDR2ATextureIdentity failed = new PortableRuntimeV2StageDR2ATextureIdentity
                {
                    IdentityKey = stockKey + ":variant=unknown",
                    TextureArchive = unit.TextureArchive,
                    TextureRecord = unit.TextureRecord,
                    Frame = unit.Frame,
                    EffectiveVariantIdentity = "unknown-effective-variant",
                    VariantDescription = reason,
                    AuditSucceeded = false,
                    AuditIssue = reason,
                    ReplacementRisk = true,
                    ClimateVariant = "unresolved",
                };
                textures[failed.IdentityKey] = failed;
                stockToIdentity[stockKey] = failed.IdentityKey;
                return failed;
            }

            PortableRuntimeV2StageDR2ATextureIdentity texture = new PortableRuntimeV2StageDR2ATextureIdentity
            {
                IdentityKey = PortableRuntimeV2StageDR2ARules.BuildIdentityKey(source.Identity),
                SourceIdentity = source.Identity,
                TextureArchive = source.Identity.TextureArchive,
                TextureRecord = source.Identity.TextureRecord,
                Frame = source.Identity.Frame,
                EffectiveVariantHash = source.Identity.EffectiveVariantHash,
                EffectiveVariantIdentity = PortableRuntimeV2StageDR2ARules.BuildIdentityKey(source.Identity),
                VariantDescription = source.VariantDescription,
                Width = source.Width,
                Height = source.Height,
                WrapMode = source.SourceWrapMode,
                FilterMode = source.SourceFilterMode,
                IsSrgb = source.IsSrgb,
                ColorSpaceInterpretation = source.IsSrgb ? "sRGB" : "Linear",
                ReplacementRisk = DaggerfallUnity.Settings.AssetInjection,
                ClimateVariant = "classic-source-no-loose-replacement",
                AuditSucceeded = true,
                FrameCount = unit.MaterialAudit == null ? 1 : Math.Max(1, unit.MaterialAudit.FrameCount),
            };
            texture.Animated = texture.FrameCount > 1;
            texture.FrameSemantics = texture.Animated ? "animated-record" : "single-frame-record";
            texture.WidthIsPowerOfTwo = PortableRuntimeV2StageDR2ARules.IsPowerOfTwo(texture.Width);
            texture.HeightIsPowerOfTwo = PortableRuntimeV2StageDR2ARules.IsPowerOfTwo(texture.Height);
            texture.AlphaClass = ComputeAlphaClass(source.Pixels, out texture.AlphaMin, out texture.AlphaMax);

            string mipError;
            int frameCount;
            if (!TryReadAuthoritativeMipChain(dfUnity, texture, source, out frameCount, out mipError))
            {
                texture.AuditSucceeded = false;
                texture.AuditIssue = mipError;
                result.SourceIdentityAuditIssueCount++;
                result.ClassificationIssues.Add(
                    string.Format(
                        CultureInfo.InvariantCulture,
                        "Mip audit failed for {0}: {1}",
                        texture.IdentityKey,
                        mipError));
            }
            else
            {
                texture.FrameCount = Math.Max(texture.FrameCount, frameCount);
                texture.Animated = texture.FrameCount > 1;
                texture.FrameSemantics = texture.Animated ? "animated-record" : "single-frame-record";
            }

            texture.MipmapCount = texture.Mips.Count > 0 ? texture.Mips.Count : source.SourceMipCount;
            texture.MaximumAuthoritativeLod = Math.Max(0, texture.MipmapCount - 1);
            texture.DeepestMipWidth = texture.Mips.Count == 0
                ? PortableRuntimeV2StageDR2ARules.ExpectedMipDimension(texture.Width, texture.MaximumAuthoritativeLod)
                : texture.Mips[texture.Mips.Count - 1].Width;
            texture.DeepestMipHeight = texture.Mips.Count == 0
                ? PortableRuntimeV2StageDR2ARules.ExpectedMipDimension(texture.Height, texture.MaximumAuthoritativeLod)
                : texture.Mips[texture.Mips.Count - 1].Height;
            texture.RequiredOriginAlignmentX = PortableRuntimeV2StageDR2ARules.ComputeAlignmentQuantum(texture.MipmapCount);
            texture.RequiredOriginAlignmentY = PortableRuntimeV2StageDR2ARules.ComputeAlignmentQuantum(texture.MipmapCount);
            texture.AllMipDimensionsExpected = PortableRuntimeV2StageDR2ARules.ValidateMipDimensions(
                texture.Width,
                texture.Height,
                texture.Mips);
            texture.OneBaseNormalizedRectExact = texture.AllMipDimensionsExpected &&
                texture.RequiredOriginAlignmentX > 0 && texture.RequiredOriginAlignmentY > 0;
            texture.SourceMipTexels = 0;
            for (int mip = 0; mip < texture.Mips.Count; mip++)
                texture.SourceMipTexels += texture.Mips[mip].TexelCount;
            if (texture.SourceMipTexels == 0 && source.SourceMipCount > 0)
            {
                for (int mip = 0; mip < source.SourceMipCount; mip++)
                    texture.SourceMipTexels += (long)
                        PortableRuntimeV2StageDR2ARules.ExpectedMipDimension(texture.Width, mip) *
                        PortableRuntimeV2StageDR2ARules.ExpectedMipDimension(texture.Height, mip);
            }

            textures[texture.IdentityKey] = texture;
            stockToIdentity[stockKey] = texture.IdentityKey;
            return texture;
        }

        private static bool TryReadAuthoritativeMipChain(
            DaggerfallUnity dfUnity,
            PortableRuntimeV2StageDR2ATextureIdentity texture,
            PortableRuntimeV2StageDSourcePixels source,
            out int frameCount,
            out string error)
        {
            frameCount = 0;
            error = null;
            TextureFile textureFile = new TextureFile();
            string path = Path.Combine(
                dfUnity.Arena2Path,
                TextureFile.IndexToFileName(texture.TextureArchive));
            if (!textureFile.Load(path, FileUsage.UseMemory, true))
            {
                error = "Authoritative texture archive could not be loaded: " + path;
                return false;
            }

            try
            {
                frameCount = textureFile.GetFrameCount(texture.TextureRecord);
                if (texture.Frame < 0 || texture.Frame >= frameCount)
                {
                    error = "Frame is outside the authoritative source record range.";
                    return false;
                }
                GetTextureSettings settings = TextureReader.CreateTextureSettings(
                    texture.TextureArchive,
                    texture.TextureRecord,
                    texture.Frame,
                    -1,
                    0,
                    false,
                    MaxMipAuditDimension);
                settings.textureFile = textureFile;
                settings.stayReadable = true;
                settings.autoEmission = false;
                settings.autoEmissionForWindows = false;
                settings.createNormalMap = false;
                settings.createEmissionMap = false;

                Texture2D decoded = null;
                try
                {
                    GetTextureResults results = dfUnity.MaterialReader.TextureReader.GetTexture2D(
                        settings,
                        SupportedAlphaTextureFormats.ARGB32,
                        TextureImport.None);
                    decoded = results.albedoMap;
                    if (decoded == null || !decoded.isReadable)
                    {
                        error = "Authoritative source mip texture was not readable.";
                        return false;
                    }
                    if (decoded.width != source.Width || decoded.height != source.Height)
                    {
                        error = string.Format(
                            CultureInfo.InvariantCulture,
                            "Effective source dimensions disagree: audit={0}x{1}, mipRead={2}x{3}.",
                            source.Width,
                            source.Height,
                            decoded.width,
                            decoded.height);
                        return false;
                    }
                    texture.Mips.Clear();
                    for (int mip = 0; mip < decoded.mipmapCount; mip++)
                    {
                        int width = PortableRuntimeV2StageDR2ARules.ExpectedMipDimension(decoded.width, mip);
                        int height = PortableRuntimeV2StageDR2ARules.ExpectedMipDimension(decoded.height, mip);
                        Color32[] pixels = decoded.GetPixels32(mip);
                        if (pixels == null || pixels.Length != width * height)
                        {
                            error = string.Format(
                                CultureInfo.InvariantCulture,
                                "Mip {0} dimensions are not the expected {1}x{2}.",
                                mip,
                                width,
                                height);
                            return false;
                        }
                        int alphaMin;
                        int alphaMax;
                        ComputeAlphaClass(pixels, out alphaMin, out alphaMax);
                        texture.Mips.Add(new PortableRuntimeV2StageDR2AMipDimension
                        {
                            Level = mip,
                            Width = width,
                            Height = height,
                            TexelCount = (long)width * height,
                            AlphaMin = alphaMin,
                            AlphaMax = alphaMax,
                        });
                    }
                    if (texture.Mips.Count != source.SourceMipCount)
                    {
                        error = string.Format(
                            CultureInfo.InvariantCulture,
                            "Authoritative mip count changed: audit={0}, mipRead={1}.",
                            source.SourceMipCount,
                            texture.Mips.Count);
                        return false;
                    }
                    return true;
                }
                finally
                {
                    if (decoded != null)
                        UnityEngine.Object.DestroyImmediate(decoded);
                }
            }
            catch (Exception exception)
            {
                error = "Authoritative mip inspection failed: " + exception.Message;
                return false;
            }
        }

        private static PortableRuntimeV2StageDR2AAlphaClass ComputeAlphaClass(
            Color32[] pixels,
            out int alphaMin,
            out int alphaMax)
        {
            alphaMin = 255;
            alphaMax = 0;
            if (pixels == null || pixels.Length == 0)
                return PortableRuntimeV2StageDR2AAlphaClass.Unknown;
            for (int i = 0; i < pixels.Length; i++)
            {
                alphaMin = Math.Min(alphaMin, pixels[i].a);
                alphaMax = Math.Max(alphaMax, pixels[i].a);
            }
            if (alphaMin == 255 && alphaMax == 255)
                return PortableRuntimeV2StageDR2AAlphaClass.Opaque;
            if (alphaMin == 0 && alphaMax == 0)
                return PortableRuntimeV2StageDR2AAlphaClass.Transparent;
            return PortableRuntimeV2StageDR2AAlphaClass.AlphaRange;
        }

        private static PortableRuntimeV2StageDR2AAtlasEstimate MakeAtlasEstimate(
            IList<PortableRuntimeV2StageDR2AAtlasShape> shapes,
            bool guarded)
        {
            PortableRuntimeV2StageDR2AAtlasEstimate estimate = new PortableRuntimeV2StageDR2AAtlasEstimate
            {
                Guarded = guarded,
                Gutter = guarded ? PortableRuntimeV2StageDR2ARules.DefaultGuard : 0,
                PageMipmapCount = 0,
            };
            if (shapes == null || shapes.Count == 0)
            {
                estimate.Dimension = 0;
                estimate.Fits1024 = true;
                estimate.Fits2048 = true;
                return estimate;
            }

            int dimension;
            int pageMipmapCount;
            long atlasMipTexels;
            string error;
            bool fits = PortableRuntimeV2StageDR2ARules.TryEstimateAtlasDimension(
                shapes,
                guarded,
                estimate.Gutter,
                PortableRuntimeV2StageDR2ARules.HardMaximumAtlasDimension,
                out dimension,
                out pageMipmapCount,
                out atlasMipTexels,
                out error);
            estimate.Dimension = fits ? dimension : -1;
            estimate.PageMipmapCount = pageMipmapCount;
            estimate.AtlasMipTexels = atlasMipTexels;
            estimate.AtlasRgba32Bytes = atlasMipTexels * 4L;
            estimate.AtlasEtc2RgbEstimatedBytes = fits
                ? PortableRuntimeV2StageDR2ARules.ComputeEtc2RgbBytes(dimension, pageMipmapCount)
                : 0;
            estimate.Fits1024 = fits && dimension <= PortableRuntimeV2StageDR2ARules.PreferredMaximumAtlasDimension;
            estimate.Fits2048 = fits && dimension <= PortableRuntimeV2StageDR2ARules.HardMaximumAtlasDimension;
            estimate.Impossible = !fits;
            estimate.FailureReason = error;
            estimate.MetadataBytes = shapes.Count * PortableRuntimeV2StageDR2ARules.EstimatedMetadataBytesPerEntry;
            return estimate;
        }

        private static void BuildTextureUsageSummaries(
            List<PortableRuntimeV2StageDR2ATextureIdentity> textures,
            Dictionary<string, TextureUsage> usageByIdentity)
        {
            for (int i = 0; i < textures.Count; i++)
            {
                PortableRuntimeV2StageDR2ATextureIdentity texture = textures[i];
                TextureUsage usage;
                if (usageByIdentity != null && usageByIdentity.TryGetValue(texture.IdentityKey, out usage))
                {
                    texture.SourceVisualUnitCount = usage.VisualUnitIds.Count;
                    texture.SourceTriangleCount = usage.TriangleCount;
                    texture.CombinedMaterialBucketCount = usage.BucketIds.Count;
                    texture.RmbIdentities = new List<string>(usage.RmbIds);
                }
                texture.RmbIdentities.Sort(StringComparer.Ordinal);
                texture.RmbCount = texture.RmbIdentities.Count;
            }
        }

        private static void TrackTextureUsage(
            Dictionary<string, TextureUsage> usageByIdentity,
            string identityKey,
            string visualUnitId,
            int triangleCount,
            string rmbIdentity,
            string bucketId)
        {
            if (usageByIdentity == null || string.IsNullOrEmpty(identityKey))
                return;
            TextureUsage usage;
            if (!usageByIdentity.TryGetValue(identityKey, out usage))
            {
                usage = new TextureUsage();
                usageByIdentity.Add(identityKey, usage);
            }
            if (!string.IsNullOrEmpty(visualUnitId) && usage.VisualUnitIds.Add(visualUnitId))
                usage.TriangleCount += Math.Max(0, triangleCount);
            if (!string.IsNullOrEmpty(rmbIdentity))
                usage.RmbIds.Add(rmbIdentity);
            if (!string.IsNullOrEmpty(bucketId))
                usage.BucketIds.Add(bucketId);
        }

        private static List<PortableRuntimeV2StageDR2ATextureClass> BuildTextureClasses(
            List<PortableRuntimeV2StageDR2ATextureIdentity> textures)
        {
            Dictionary<string, PortableRuntimeV2StageDR2ATextureClass> classes =
                new Dictionary<string, PortableRuntimeV2StageDR2ATextureClass>(StringComparer.Ordinal);
            for (int i = 0; i < textures.Count; i++)
            {
                PortableRuntimeV2StageDR2ATextureIdentity texture = textures[i];
                string key = texture.DimensionMipClassKey;
                PortableRuntimeV2StageDR2ATextureClass textureClass;
                if (!classes.TryGetValue(key, out textureClass))
                {
                    textureClass = new PortableRuntimeV2StageDR2ATextureClass
                    {
                        ClassKey = key,
                        Width = texture.Width,
                        Height = texture.Height,
                        MipmapCount = texture.MipmapCount,
                        MaximumAuthoritativeLod = texture.MaximumAuthoritativeLod,
                        WrapMode = texture.WrapMode,
                        FilterMode = texture.FilterMode,
                        IsSrgb = texture.IsSrgb,
                        RequiredOriginAlignmentX = texture.RequiredOriginAlignmentX,
                        RequiredOriginAlignmentY = texture.RequiredOriginAlignmentY,
                        OneBaseNormalizedRectExact = texture.OneBaseNormalizedRectExact,
                    };
                    classes.Add(key, textureClass);
                }
                textureClass.IdentityCount++;
                textureClass.IdentityKeys.Add(texture.IdentityKey);
                textureClass.SourceMipTexels += texture.SourceMipTexels;
                textureClass.SourceMipBytesRgba32 += texture.SourceMipTexels * 4L;
                Increment(textureClass.AlphaClassCounts, texture.AlphaClass.ToString());
                textureClass.OneBaseNormalizedRectExact &= texture.OneBaseNormalizedRectExact;
            }

            List<PortableRuntimeV2StageDR2ATextureClass> output = new List<PortableRuntimeV2StageDR2ATextureClass>(classes.Values);
            output.Sort(delegate (PortableRuntimeV2StageDR2ATextureClass left, PortableRuntimeV2StageDR2ATextureClass right)
            {
                return string.CompareOrdinal(left.ClassKey, right.ClassKey);
            });
            for (int i = 0; i < output.Count; i++)
            {
                output[i].IdentityKeys.Sort(StringComparer.Ordinal);
                output[i].RequiresPerEntryMaxLodMetadata = false;
            }
            return output;
        }

        private static PortableRuntimeV2StageDR1RendererCoverage ClassifyRendererCoverage(
            PortableRuntimeV2StageDR1RmbAnalysis rmb)
        {
            if (rmb == null || !rmb.SourceLoadSucceeded || rmb.CombinedMaterialBuckets.Length == 0)
                return PortableRuntimeV2StageDR1RendererCoverage.Unknown;
            bool anyPotential = false;
            bool anyUnknown = false;
            bool allFull = true;
            for (int i = 0; i < rmb.CombinedMaterialBuckets.Length; i++)
            {
                PortableRuntimeV2StageDR1CoverageState state = rmb.CombinedMaterialBuckets[i].GetCoverage(
                    PortableRuntimeV2StageDR1Policy.Policy2_RepeatConditionallyProven);
                if (state == PortableRuntimeV2StageDR1CoverageState.InvalidUnknown)
                    anyUnknown = true;
                if (state == PortableRuntimeV2StageDR1CoverageState.MixedPotentialAndLegacy ||
                    PortableRuntimeV2StageDR1Rules.IsRemovableWithoutSourceSplit(state))
                    anyPotential = true;
                if (!PortableRuntimeV2StageDR1Rules.IsRemovableWithoutSourceSplit(state))
                    allFull = false;
            }
            if (anyUnknown) return PortableRuntimeV2StageDR1RendererCoverage.Unknown;
            if (allFull) return PortableRuntimeV2StageDR1RendererCoverage.FullyCoverable;
            if (anyPotential) return PortableRuntimeV2StageDR1RendererCoverage.PartiallyCoverable;
            return PortableRuntimeV2StageDR1RendererCoverage.NotCoverable;
        }

        private static PortableRuntimeV2StageDR1RendererCoverage ClassifyRendererCoverage(
            PortableRuntimeV2StageDR1RmbAnalysis rmb,
            bool unused)
        {
            return ClassifyRendererCoverage(rmb);
        }

        private static int CompareRmbs(
            PortableRuntimeV2StageDR2ARmbProjection left,
            PortableRuntimeV2StageDR2ARmbProjection right)
        {
            int compare = left.LayoutY.CompareTo(right.LayoutY);
            if (compare != 0) return compare;
            compare = left.LayoutX.CompareTo(right.LayoutX);
            if (compare != 0) return compare;
            return string.CompareOrdinal(left.RmbIdentity, right.RmbIdentity);
        }

        private static int CompareTextures(
            PortableRuntimeV2StageDR2ATextureIdentity left,
            PortableRuntimeV2StageDR2ATextureIdentity right)
        {
            return string.CompareOrdinal(left.IdentityKey, right.IdentityKey);
        }

        private static int SumCandidateBuckets(List<PortableRuntimeV2StageDR2ARmbProjection> rmbs)
        {
            int total = 0;
            for (int i = 0; i < rmbs.Count; i++) total += rmbs[i].CandidateBucketCount;
            return total;
        }

        private static int SumCandidateUnits(List<PortableRuntimeV2StageDR2ARmbProjection> rmbs)
        {
            int total = 0;
            for (int i = 0; i < rmbs.Count; i++) total += rmbs[i].CandidateVisualUnitCount;
            return total;
        }

        private static long SumCandidateTriangles(List<PortableRuntimeV2StageDR2ARmbProjection> rmbs)
        {
            long total = 0;
            for (int i = 0; i < rmbs.Count; i++) total += rmbs[i].CandidateTriangles;
            return total;
        }

        private static int CountRendererCoverage(
            List<PortableRuntimeV2StageDR2ARmbProjection> rmbs,
            PortableRuntimeV2StageDR1RendererCoverage coverage)
        {
            int total = 0;
            for (int i = 0; i < rmbs.Count; i++)
                if (rmbs[i].RendererCoverage == coverage) total++;
            return total;
        }

        private static PortableRuntimeV2StageDR2ABenefitProjection BuildBenefit(
            string name,
            List<PortableRuntimeV2StageDR2ARmbProjection> rmbs,
            bool full,
            int allBuckets,
            int allUnits,
            long allTriangles)
        {
            PortableRuntimeV2StageDR2ABenefitProjection benefit = new PortableRuntimeV2StageDR2ABenefitProjection
            {
                Name = name,
            };
            List<int> entries = new List<int>();
            HashSet<string> textures = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < rmbs.Count; i++)
            {
                PortableRuntimeV2StageDR2ARmbProjection rmb = rmbs[i];
                bool include = full
                    ? rmb.RendererCoverage == PortableRuntimeV2StageDR1RendererCoverage.FullyCoverable
                    : rmb.RendererCoverage == PortableRuntimeV2StageDR1RendererCoverage.PartiallyCoverable;
                if (!include) continue;
                benefit.RmbCount++;
                benefit.CandidateBucketCount += rmb.CandidateBucketCount;
                benefit.CandidateVisualUnitCount += rmb.CandidateVisualUnitCount;
                benefit.CandidateTriangles += rmb.CandidateTriangles;
                benefit.LegacyBucketCount += rmb.LegacyBucketCount;
                benefit.LegacyTriangles += rmb.LegacyTriangles;
                entries.Add(rmb.CandidateTextureCount);
                for (int t = 0; t < rmb.CandidateTextureIdentityKeys.Count; t++)
                    textures.Add(rmb.CandidateTextureIdentityKeys[t]);
                if (full)
                    benefit.CompleteRendererSubmissionsPotentiallyRemovable++;
                benefit.SourceMipTexels += rmb.SourceMipTexels;
                benefit.SourceMipBytesRgba32 += rmb.SourceMipBytesRgba32;
                if (rmb.StrictPointAtlas != null)
                {
                    benefit.StrictAtlasMipTexels += rmb.StrictPointAtlas.AtlasMipTexels;
                    benefit.StrictAtlasRgba32Bytes += rmb.StrictPointAtlas.AtlasRgba32Bytes;
                }
                if (rmb.ConservativeGuardedAtlas != null)
                {
                    benefit.ConservativeAtlasMipTexels += rmb.ConservativeGuardedAtlas.AtlasMipTexels;
                    benefit.ConservativeAtlasRgba32Bytes += rmb.ConservativeGuardedAtlas.AtlasRgba32Bytes;
                }
            }
            benefit.UniqueCandidateTextureCount = textures.Count;
            benefit.CandidateBucketPercent = allBuckets == 0 ? 0d : (double)benefit.CandidateBucketCount / allBuckets;
            benefit.CandidateVisualUnitPercent = allUnits == 0 ? 0d : (double)benefit.CandidateVisualUnitCount / allUnits;
            benefit.CandidateTrianglePercent = allTriangles == 0 ? 0d : (double)benefit.CandidateTriangles / allTriangles;
            entries.Sort();
            if (entries.Count > 0)
            {
                benefit.MinimumAtlasEntryCount = entries[0];
                benefit.MaximumAtlasEntryCount = entries[entries.Count - 1];
                benefit.MedianAtlasEntryCount = entries[entries.Count / 2];
                long sum = 0;
                for (int i = 0; i < entries.Count; i++) sum += entries[i];
                benefit.MeanAtlasEntryCount = (double)sum / entries.Count;
            }
            int minStrict = int.MaxValue;
            int maxStrict = 0;
            int minGuarded = int.MaxValue;
            int maxGuarded = 0;
            for (int i = 0; i < rmbs.Count; i++)
            {
                PortableRuntimeV2StageDR2ARmbProjection rmb = rmbs[i];
                bool include = full
                    ? rmb.RendererCoverage == PortableRuntimeV2StageDR1RendererCoverage.FullyCoverable
                    : rmb.RendererCoverage == PortableRuntimeV2StageDR1RendererCoverage.PartiallyCoverable;
                if (!include) continue;
                if (rmb.StrictPointAtlas != null && rmb.StrictPointAtlas.Dimension > 0)
                {
                    minStrict = Math.Min(minStrict, rmb.StrictPointAtlas.Dimension);
                    maxStrict = Math.Max(maxStrict, rmb.StrictPointAtlas.Dimension);
                }
                if (rmb.ConservativeGuardedAtlas != null && rmb.ConservativeGuardedAtlas.Dimension > 0)
                {
                    minGuarded = Math.Min(minGuarded, rmb.ConservativeGuardedAtlas.Dimension);
                    maxGuarded = Math.Max(maxGuarded, rmb.ConservativeGuardedAtlas.Dimension);
                }
            }
            benefit.MinimumStrictAtlasDimension = minStrict == int.MaxValue ? 0 : minStrict;
            benefit.MaximumStrictAtlasDimension = maxStrict;
            benefit.MinimumGuardedAtlasDimension = minGuarded == int.MaxValue ? 0 : minGuarded;
            benefit.MaximumGuardedAtlasDimension = maxGuarded;
            return benefit;
        }

        private static List<PortableRuntimeV2StageDR2AProofTarget> BuildProofTargets(
            List<PortableRuntimeV2StageDR2ARmbProjection> rmbs)
        {
            List<PortableRuntimeV2StageDR2AProofTarget> targets = new List<PortableRuntimeV2StageDR2AProofTarget>();
            List<PortableRuntimeV2StageDR2ARmbProjection> full = new List<PortableRuntimeV2StageDR2ARmbProjection>();
            for (int i = 0; i < rmbs.Count; i++)
                if (rmbs[i].RendererCoverage == PortableRuntimeV2StageDR1RendererCoverage.FullyCoverable)
                    full.Add(rmbs[i]);

            SortByBucketsThenTriangles(full);
            if (full.Count > 0)
                targets.Add(MakeTarget("high fully-coverable candidate-bucket count", full[0]));
            SortByTrianglesThenBuckets(full);
            if (full.Count > 0)
                targets.Add(MakeTarget("high fully-coverable candidate-triangle count", full[0]));

            List<PortableRuntimeV2StageDR2ARmbProjection> challenging = new List<PortableRuntimeV2StageDR2ARmbProjection>(rmbs);
            challenging.Sort(delegate (PortableRuntimeV2StageDR2ARmbProjection left, PortableRuntimeV2StageDR2ARmbProjection right)
            {
                int compare = right.CandidateTextureCount.CompareTo(left.CandidateTextureCount);
                if (compare != 0) return compare;
                compare = right.CandidateBucketCount.CompareTo(left.CandidateBucketCount);
                if (compare != 0) return compare;
                return string.CompareOrdinal(left.RmbIdentity, right.RmbIdentity);
            });
            if (challenging.Count > 0)
                targets.Add(MakeTarget("maximum candidate-entry challenge", challenging[0]));

            for (int i = 0; i < rmbs.Count; i++)
            {
                if (rmbs[i].BlockName.Equals("KDRAAL00.RMB", StringComparison.OrdinalIgnoreCase))
                {
                    targets.Add(MakeTarget("KDRAAL00 historical continuity reference", rmbs[i]));
                    break;
                }
            }
            return targets;
        }

        private static void SortByBucketsThenTriangles(List<PortableRuntimeV2StageDR2ARmbProjection> rmbs)
        {
            rmbs.Sort(delegate (PortableRuntimeV2StageDR2ARmbProjection left, PortableRuntimeV2StageDR2ARmbProjection right)
            {
                int compare = right.CandidateBucketCount.CompareTo(left.CandidateBucketCount);
                if (compare != 0) return compare;
                compare = right.CandidateTriangles.CompareTo(left.CandidateTriangles);
                if (compare != 0) return compare;
                return string.CompareOrdinal(left.RmbIdentity, right.RmbIdentity);
            });
        }

        private static void SortByCandidateBuckets(List<PortableRuntimeV2StageDR2ARmbProjection> rmbs)
        {
            rmbs.Sort(delegate (PortableRuntimeV2StageDR2ARmbProjection left, PortableRuntimeV2StageDR2ARmbProjection right)
            {
                int compare = right.CandidateBucketCount.CompareTo(left.CandidateBucketCount);
                if (compare != 0) return compare;
                compare = right.CandidateTriangles.CompareTo(left.CandidateTriangles);
                if (compare != 0) return compare;
                return string.CompareOrdinal(left.RmbIdentity, right.RmbIdentity);
            });
        }

        private static void SortByTrianglesThenBuckets(List<PortableRuntimeV2StageDR2ARmbProjection> rmbs)
        {
            rmbs.Sort(delegate (PortableRuntimeV2StageDR2ARmbProjection left, PortableRuntimeV2StageDR2ARmbProjection right)
            {
                int compare = right.CandidateTriangles.CompareTo(left.CandidateTriangles);
                if (compare != 0) return compare;
                compare = right.CandidateBucketCount.CompareTo(left.CandidateBucketCount);
                if (compare != 0) return compare;
                return string.CompareOrdinal(left.RmbIdentity, right.RmbIdentity);
            });
        }

        private static PortableRuntimeV2StageDR2AProofTarget MakeTarget(
            string purpose,
            PortableRuntimeV2StageDR2ARmbProjection rmb)
        {
            return new PortableRuntimeV2StageDR2AProofTarget
            {
                Purpose = purpose,
                RmbIdentity = rmb.RmbIdentity,
                BlockName = rmb.BlockName,
                BlockIndex = rmb.BlockIndex,
                RendererCoverage = rmb.RendererCoverage,
                CandidateBucketCount = rmb.CandidateBucketCount,
                CandidateVisualUnitCount = rmb.CandidateVisualUnitCount,
                CandidateTriangles = rmb.CandidateTriangles,
                CandidateTextureCount = rmb.CandidateTextureCount,
                StrictAtlasDimension = rmb.StrictPointAtlas == null ? 0 : rmb.StrictPointAtlas.Dimension,
                GuardedAtlasDimension = rmb.ConservativeGuardedAtlas == null ? 0 : rmb.ConservativeGuardedAtlas.Dimension,
                TextureClassKeys = string.Join(",", rmb.CandidateTextureClassKeys.ToArray()),
            };
        }

        private static int CompareRmbsForOutput(
            PortableRuntimeV2StageDR2ARmbProjection left,
            PortableRuntimeV2StageDR2ARmbProjection right)
        {
            return CompareRmbs(left, right);
        }

        private static void Increment(Dictionary<string, int> values, string key)
        {
            int count;
            if (!values.TryGetValue(key, out count)) count = 0;
            values[key] = count + 1;
        }
    }
}
#endif
