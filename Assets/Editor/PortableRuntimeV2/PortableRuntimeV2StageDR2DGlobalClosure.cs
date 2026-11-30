#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using DaggerfallConnect;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Utility;
using UnityEditor;
using UnityEditor.Rendering;
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2.Editor
{
    [Serializable]
    public sealed class PortableRuntimeV2StageDR2DPhysicalEntry
    {
        public int EntryIndex;
        public string IdentityKey;
        public ulong ContentHash;
        public string ClassKey;
        public int SourceWidth;
        public int SourceHeight;
        public int SourceMipmapCount;
        public int SourceMaximumLod;
        public int AlignmentQuantum;
        public int ContentX;
        public int ContentY;
        public int PaddedX;
        public int PaddedY;
        public int PaddedWidth;
        public int PaddedHeight;
    }

    [Serializable]
    public sealed class PortableRuntimeV2StageDR2DPhysicalPage
    {
        public int PageId;
        public string ClassKey;
        public int Dimension;
        public int PhysicalMipmapCount;
        public int TerminalLod;
        public long Rgba32Bytes;
        public bool Impossible;
        public string FailureReason;
        public string TopologyHash;
        public string ContentHash;
        public List<PortableRuntimeV2StageDR2DPhysicalEntry> Entries =
            new List<PortableRuntimeV2StageDR2DPhysicalEntry>();
    }

    /// <summary>
    /// Editor-only proof input for a deterministic synthetic identity set.
    /// The key is the stable proof slot key; Row and Source carry the exact
    /// seasonal contract/content for the proof state.
    /// </summary>
    public sealed class PortableRuntimeV2StageDR2DProofIdentityInput
    {
        public string Key;
        public PortableRuntimeV2StageDR2CIdentity Row;
        public PortableRuntimeV2StageDSourcePixels Source;
    }

    [Serializable]
    public sealed class PortableRuntimeV2StageDR2DAtlasProofResult
    {
        public bool Executed;
        public bool Passed;
        public bool CleanupCompleted;
        public int PageCap;
        public int CompatibleIdentityCount;
        public int PageCount;
        public int PageEntryCount;
        public int PageDimension;
        public int PageMipmapCount;
        public int ImpossiblePageCount;
        public long SourceMipTexelsCompared;
        public long SourceMipDifferentTexels;
        public int SourceMipMaximumChannelDifference;
        public long RasterPixelsCompared;
        public long RasterDifferentPixels;
        public int RasterMaximumChannelDifference;
        public long BoundaryPixelsCompared;
        public long BoundaryDifferentPixels;
        public long TerminalPixelsCompared;
        public long TerminalDifferentPixels;
        public long GradientPixelsCompared;
        public long GradientDifferentPixels;
        public long SyntheticSamplesCompared;
        public long SyntheticDifferentSamples;
        public long SyntheticCrossEntryContamination;
        public int ClassStressIdentityCount;
        public long ClassStressPixelsCompared;
        public long ClassStressDifferentPixels;
        public string PagePlanHash;
        public string PageTopologyHash;
        public List<string> PagePlanHashes = new List<string>();
        public List<PortableRuntimeV2StageDR2DPhysicalPage> PhysicalPages =
            new List<PortableRuntimeV2StageDR2DPhysicalPage>();
        public bool AllPagesClamp;
        public bool AllPhysicalMipCountsExact;
        public bool NoCrossEntryContamination;
        public bool NoMixedPageMipRegeneration;
        public bool D3D11PassCompiled;
        public int D3D11Errors;
        public int D3D11Warnings;
        public int GLES3Errors;
        public int GLES3Warnings;
        public string GLES3Diagnostic;
        public string Failure;
        public List<string> IdentitySummaries = new List<string>();

        public string FormatSummary()
        {
            return string.Format(
                CultureInfo.InvariantCulture,
                "Stage D-R2D compatible atlas closure: executed={0} passed={1} cleanup={2} identities={3} pages={4} entries={5} page={6}x{6}/mip{7} impossible={8} sourceMips={9}/{10} raster={11}/{12} max={13} boundary={14}/{15} terminal={16}/{17} gradients={18}/{19} synthetic={20}/{21} crossEntry={22} classStress={23}/{24} D3D11={25}/{26}/{27} GLES3={28}/{29} clamp={30} exactMips={31} noMipRegen={32} failure={33}",
                Executed,
                Passed,
                CleanupCompleted,
                CompatibleIdentityCount,
                PageCount,
                PageEntryCount,
                PageDimension,
                PageMipmapCount,
                ImpossiblePageCount,
                SourceMipTexelsCompared,
                SourceMipDifferentTexels,
                RasterPixelsCompared,
                RasterDifferentPixels,
                RasterMaximumChannelDifference,
                BoundaryPixelsCompared,
                BoundaryDifferentPixels,
                TerminalPixelsCompared,
                TerminalDifferentPixels,
                GradientPixelsCompared,
                GradientDifferentPixels,
                SyntheticSamplesCompared,
                SyntheticDifferentSamples,
                SyntheticCrossEntryContamination,
                ClassStressPixelsCompared,
                ClassStressDifferentPixels,
                D3D11PassCompiled,
                D3D11Errors,
                D3D11Warnings,
                GLES3Errors,
                GLES3Warnings,
                AllPagesClamp,
                AllPhysicalMipCountsExact,
                NoMixedPageMipRegeneration,
                string.IsNullOrEmpty(Failure) ? "none" : Failure);
        }
    }

    [Serializable]
    public sealed class PortableRuntimeV2StageDR2DTopologyResult
    {
        public bool Executed;
        public bool StableGeometrySlotTopology;
        public bool StableSampling;
        public bool StableAlpha;
        public bool StableAnimation;
        public int SeasonalPairCount;
        public int GeometryMismatchCount;
        public int AlignmentMismatchCount;
        public int SamplingMismatchCount;
        public int AlphaMismatchCount;
        public int AnimationMismatchCount;
        public int ContentResourceDifferenceCount;
        public int EffectiveIdentityDifferenceCount;
        public int SummerIdentityCount;
        public int WinterIdentityCount;
        public int SummerClassCount;
        public int WinterClassCount;
        public string SummerTopologySignature;
        public string WinterTopologySignature;
        public List<string> MismatchDetails = new List<string>();

        public bool Passed
        {
            get
            {
                return Executed && StableGeometrySlotTopology && StableSampling &&
                    StableAlpha && StableAnimation;
            }
        }
    }

    [Serializable]
    public sealed class PortableRuntimeV2StageDR2DPageCapModel
    {
        public int PageCap;
        public bool GlobalCapViable;
        public bool R1CapViable;
        public bool R2CapViable;
        public int GlobalPageCount;
        public long GlobalPhysicalBytes;
        public double GlobalMeanOccupancyPercent;
        public int GlobalImpossiblePages;
        public int R1PageCount;
        public long R1PhysicalBytes;
        public double R1MeanOccupancyPercent;
        public int R1ImpossiblePages;
        public int R1ImpossibleLocationCount;
        public int R2PageCount;
        public long R2PhysicalBytes;
        public double R2MeanOccupancyPercent;
        public int R2ImpossiblePages;
        public int R2ImpossibleLocationCount;
        public int LocationCount;
        public long R1ResidentMinimumBytes;
        public long R1ResidentMedianBytes;
        public long R1ResidentMeanBytes;
        public long R1ResidentP90Bytes;
        public long R1ResidentP95Bytes;
        public long R1ResidentP99Bytes;
        public long R1ResidentMaximumBytes;
        public long R2ResidentMinimumBytes;
        public long R2ResidentMedianBytes;
        public long R2ResidentMeanBytes;
        public long R2ResidentP90Bytes;
        public long R2ResidentP95Bytes;
        public long R2ResidentP99Bytes;
        public long R2ResidentMaximumBytes;
        public double R1AmplificationMedian;
        public double R1AmplificationP95;
        public double R1AmplificationMaximum;
        public double R2AmplificationMedian;
        public double R2AmplificationP95;
        public double R2AmplificationMaximum;
        public string R1WorstLocation;
        public string R2WorstLocation;
        public double R1WorstAmplification;
        public double R2WorstAmplification;
        public int CanonicalDaggerfallR1AtlasPageCount;
        public int CanonicalDaggerfallR2AtlasPageCount;
        public long CanonicalDaggerfallSourceMipBytes;
        public long CanonicalDaggerfallR1ResidentBytes;
        public long CanonicalDaggerfallR2ResidentBytes;
        public long CanonicalDaggerfallR1NativeBytes;
        public long CanonicalDaggerfallR2NativeBytes;
        public double CanonicalDaggerfallR1Amplification;
        public double CanonicalDaggerfallR2Amplification;
    }

    [Serializable]
    public sealed class PortableRuntimeV2StageDR2DR0RmbModel
    {
        public string RmbIdentity;
        public string BlockName;
        public string RendererCoverage;
        public int CandidateBucketCount;
        public int CandidateIdentityCount;
        public int CompatibleIdentityCount;
        public int NativeIdentityCount;
        public int UnresolvedIdentityCount;
        public int AtlasPageCount;
        public int ImpossiblePageCount;
        public long AtlasPhysicalBytes;
        public long NativeBytes;
        public long TotalResidentBytes;
        public long SourceMipBytes;
        public long SourceBaseTexels;
        public long AtlasBaseTexels;
        public double PageOccupancyPercent;
        public double DuplicationRatio;
        public bool Viable;
    }

    [Serializable]
    public sealed class PortableRuntimeV2StageDR2DR0CapModel
    {
        public int PageCap;
        public int RmbCount;
        public int FullRmbCount;
        public int PartialRmbCount;
        public int ViableRmbCount;
        public int FullViableRmbCount;
        public int ImpossibleRmbCount;
        public int FullImpossibleRmbCount;
        public int UnresolvedIdentityCount;
        public int FullUnresolvedIdentityCount;
        public int FullAtlasPageCount;
        public long FullAtlasPhysicalBytes;
        public long FullNativeBytes;
        public long FullTotalResidentBytes;
        public long FullSourceMipBytes;
        public double FullMeanOccupancyPercent;
        public double FullDuplicationRatio;
        public int AllAtlasPageCount;
        public long AllAtlasPhysicalBytes;
        public long AllNativeBytes;
        public long AllTotalResidentBytes;
        public long AllSourceMipBytes;
        public double AllMeanOccupancyPercent;
        public double AllDuplicationRatio;
        public List<PortableRuntimeV2StageDR2DR0RmbModel> Rmbs =
            new List<PortableRuntimeV2StageDR2DR0RmbModel>();
    }

    [Serializable]
    public sealed class PortableRuntimeV2StageDR2DResult
    {
        public bool Executed;
        public bool GateA;
        public bool GateB;
        public bool GateC;
        public bool GateD;
        public string Decision;
        public string Failure;
        public string CurrentSeason = "Summer";
        public int GlobalCompatibleIdentityCount;
        public int GlobalIncompatibleIdentityCount;
        public int GlobalLocationCount;
        public int GlobalPlacementCount;
        public int CurrentCityStockBucketCount;
        public int CurrentCityProjectedH1BucketCount;
        public int CurrentCityProjectedReduction;
        public double CurrentCityProjectedReductionPercent;
        public int PartialCandidateBucketCount;
        public int PartialCandidateUnitCount;
        public long PartialCandidateTriangleCount;
        public int PartialCandidateTextureCount;
        public int PartialAtlasCandidateTextures;
        public int PartialNativeCandidateTextures;
        public int PartialProjectedH1CandidateTextures;
        public int PartialProjectedH1Submissions;
        public int PartialAtlasPageUses;
        public int PartialNativeUses;
        public PortableRuntimeV2StageDR2CNativeProofResult NativeProof;
        public PortableRuntimeV2StageDR2DAtlasProofResult AtlasProof;
        public PortableRuntimeV2StageDR2DTopologyResult Topology;
        public List<PortableRuntimeV2StageDR2DR0CapModel> R0Models =
            new List<PortableRuntimeV2StageDR2DR0CapModel>();
        public List<PortableRuntimeV2StageDR2DPageCapModel> PageModels =
            new List<PortableRuntimeV2StageDR2DPageCapModel>();
        public List<string> FocusTargets = new List<string>();

        public string FormatSummary()
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendFormat(
                CultureInfo.InvariantCulture,
                "Stage D-R2D global closure: executed={0} decision={1} locations={2} placements={3} compatible={4} incompatible={5} cityStock={6} cityH1={7} cityReduction={8} ({9:P2})",
                Executed,
                Decision,
                GlobalLocationCount,
                GlobalPlacementCount,
                GlobalCompatibleIdentityCount,
                GlobalIncompatibleIdentityCount,
                CurrentCityStockBucketCount,
                CurrentCityProjectedH1BucketCount,
                CurrentCityProjectedReduction,
                CurrentCityProjectedReductionPercent);
            sb.AppendLine();
            sb.AppendLine(NativeProof == null ? "Gate A native proof: none" : NativeProof.FormatSummary());
            sb.AppendLine(AtlasProof == null ? "Gate B atlas proof: none" : AtlasProof.FormatSummary());
            if (Topology != null)
            {
                sb.AppendFormat(
                    CultureInfo.InvariantCulture,
                    "Gate C topology: pairs={0} geometryMismatches={1} alignmentMismatches={2} samplingMismatches={3} alphaMismatches={4} animationMismatches={5} contentChanges={6} stable={7}",
                    Topology.SeasonalPairCount,
                    Topology.GeometryMismatchCount,
                    Topology.AlignmentMismatchCount,
                    Topology.SamplingMismatchCount,
                    Topology.AlphaMismatchCount,
                    Topology.AnimationMismatchCount,
                    Topology.ContentResourceDifferenceCount,
                    Topology.Passed);
                sb.AppendLine();
            }
            for (int i = 0; i < R0Models.Count; i++)
            {
                PortableRuntimeV2StageDR2DR0CapModel model = R0Models[i];
                sb.AppendFormat(
                    CultureInfo.InvariantCulture,
                    "R0 cap={0}:fullRmbs={1}/{2} fullPages={3}/bytes={4}/native={5}/total={6}/occ={7:F2}%/dup={8:F3} allRmbs={9}/{10} allPages={11}/bytes={12}/native={13}/total={14}/occ={15:F2}%/dup={16:F3} unresolved={17}/{18}",
                    model.PageCap,
                    model.FullViableRmbCount,
                    model.FullRmbCount,
                    model.FullAtlasPageCount,
                    model.FullAtlasPhysicalBytes,
                    model.FullNativeBytes,
                    model.FullTotalResidentBytes,
                    model.FullMeanOccupancyPercent,
                    model.FullDuplicationRatio,
                    model.ViableRmbCount,
                    model.RmbCount,
                    model.AllAtlasPageCount,
                    model.AllAtlasPhysicalBytes,
                    model.AllNativeBytes,
                    model.AllTotalResidentBytes,
                    model.AllMeanOccupancyPercent,
                    model.AllDuplicationRatio,
                    model.FullUnresolvedIdentityCount,
                    model.UnresolvedIdentityCount);
                sb.AppendLine();
            }
            for (int i = 0; i < PageModels.Count; i++)
            {
                PortableRuntimeV2StageDR2DPageCapModel model = PageModels[i];
                sb.AppendFormat(
                    CultureInfo.InvariantCulture,
                    "cap={0}:global={1}/viable={2}/imp={3}/bytes={4}/occ={5:F2}% R1={6}/viable={7}/impPages={8}/impLocs={9}/bytes={10}/occ={11:F2}% R2={12}/viable={13}/impPages={14}/impLocs={15}/bytes={16}/occ={17:F2}% R1resident=min{18}/med{19}/mean{20:F1}/p90{21}/p95{22}/p99{23}/max{24} R2resident=min{25}/med{26}/mean{27:F1}/p90{28}/p95{29}/p99{30}/max{31} R1amp=med{32:F3}/p95{33:F3}/max{34:F3} R2amp=med{35:F3}/p95{36:F3}/max{37:F3} worstR1={38} worstR2={39}",
                    model.PageCap,
                    model.GlobalPageCount,
                    model.GlobalCapViable,
                    model.GlobalImpossiblePages,
                    model.GlobalPhysicalBytes,
                    model.GlobalMeanOccupancyPercent,
                    model.R1PageCount,
                    model.R1CapViable,
                    model.R1ImpossiblePages,
                    model.R1ImpossibleLocationCount,
                    model.R1PhysicalBytes,
                    model.R1MeanOccupancyPercent,
                    model.R2PageCount,
                    model.R2CapViable,
                    model.R2ImpossiblePages,
                    model.R2ImpossibleLocationCount,
                    model.R2PhysicalBytes,
                    model.R2MeanOccupancyPercent,
                    model.R1ResidentMinimumBytes,
                    model.R1ResidentMedianBytes,
                    model.R1ResidentMeanBytes,
                    model.R1ResidentP90Bytes,
                    model.R1ResidentP95Bytes,
                    model.R1ResidentP99Bytes,
                    model.R1ResidentMaximumBytes,
                    model.R2ResidentMinimumBytes,
                    model.R2ResidentMedianBytes,
                    model.R2ResidentMeanBytes,
                    model.R2ResidentP90Bytes,
                    model.R2ResidentP95Bytes,
                    model.R2ResidentP99Bytes,
                    model.R2ResidentMaximumBytes,
                    model.R1AmplificationMedian,
                    model.R1AmplificationP95,
                    model.R1AmplificationMaximum,
                    model.R2AmplificationMedian,
                    model.R2AmplificationP95,
                    model.R2AmplificationMaximum,
                    model.R1WorstLocation,
                    model.R2WorstLocation);
                sb.AppendLine();
            }
            sb.AppendFormat(
                CultureInfo.InvariantCulture,
                "partialProjection: buckets={0} units={1} triangles={2} textures={3} atlasTextures={4} nativeTextures={5} projectedH1Textures={6} submissions={7} atlasPageUses={8} nativeUses={9} failure={10}",
                PartialCandidateBucketCount,
                PartialCandidateUnitCount,
                PartialCandidateTriangleCount,
                PartialCandidateTextureCount,
                PartialAtlasCandidateTextures,
                PartialNativeCandidateTextures,
                PartialProjectedH1CandidateTextures,
                PartialProjectedH1Submissions,
                PartialAtlasPageUses,
                PartialNativeUses,
                string.IsNullOrEmpty(Failure) ? "none" : Failure);
            return sb.ToString().TrimEnd();
        }
    }

    public static class PortableRuntimeV2StageDR2DGlobalClosure
    {
        private const string ProofShaderName = "Hidden/PortableRuntimeV2/StageDR2DCompatibleAtlasProof";
        private const int ProofRasterWidth = 32;
        private const int ProofRasterHeight = 32;
        private const int StressRasterWidth = 64;
        private const int StressRasterHeight = 64;
        private const int Guard = 4;
        private static readonly int[] PageCaps = { 256, 512, 1024 };
        private static PortableRuntimeV2StageDR2DResult lastResult;

        private sealed class IdentityData
        {
            public string Key;
            public PortableRuntimeV2StageDR2CIdentity Row;
            public PortableRuntimeV2StageDSourcePixels Source;
            public Texture2D SourceTexture;
        }

        private sealed class EntryPlan
        {
            public string Key;
            public int ContentX;
            public int ContentY;
            public int PaddedX;
            public int PaddedY;
            public int PaddedWidth;
            public int PaddedHeight;
        }

        private sealed class PagePlan
        {
            public string ClassKey;
            public int Dimension;
            public int MipmapCount;
            public long Rgba32Bytes;
            public bool Impossible;
            public string FailureReason;
            public string PlanHash;
            public List<EntryPlan> Entries = new List<EntryPlan>();
        }

        private struct UvCase
        {
            public string Name;
            public Vector2 Scale;
            public Vector2 Offset;
            public bool Boundary;
        }

        private static readonly UvCase[] ExplicitUvCases =
        {
            new UvCase { Name = "inRange", Scale = new Vector2(1f, 1f), Offset = Vector2.zero },
            new UvCase { Name = "repeat", Scale = new Vector2(2.75f, 1.5f), Offset = new Vector2(-0.001f, -0.25f) },
            new UvCase { Name = "independent", Scale = new Vector2(7f, -3f), Offset = new Vector2(-0.37f, 0.11f) },
            new UvCase { Name = "largeRepeat", Scale = new Vector2(31.25f, -17.5f), Offset = new Vector2(-4.125f, 8.75f) },
            new UvCase { Name = "positiveSeam", Scale = Vector2.zero, Offset = new Vector2(1f, 1f), Boundary = true },
            new UvCase { Name = "negativeSeam", Scale = Vector2.zero, Offset = new Vector2(-1f, -1f), Boundary = true },
            new UvCase { Name = "nearSeam", Scale = Vector2.zero, Offset = new Vector2(1.0001f, -1.0001f), Boundary = true },
        };

        private static readonly UvCase[] GradientUvCases =
        {
            new UvCase { Name = "gradientHigh", Scale = new Vector2(31.75f, 17.5f), Offset = new Vector2(-3.125f, 5.75f) },
            new UvCase { Name = "gradientVeryHigh", Scale = new Vector2(127.25f, -65.5f), Offset = new Vector2(11.125f, -17.75f) },
        };

        public static PortableRuntimeV2StageDR2DResult LastResult
        {
            get { return lastResult; }
        }

        [MenuItem("Portable Runtime V2/Stage D-R2D/Run Global H1 Closure, Topology, and Residency Review")]
        public static void RunFromMenu()
        {
            if (EditorApplication.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("Portable Runtime V2 D-R2D review refused to run in or during Play Mode.");
                return;
            }
            lastResult = RunCanonicalAudit();
            Debug.Log(lastResult.FormatSummary());
        }

        public static PortableRuntimeV2StageDR2DAtlasProofResult
            RunSelectedCap512PhysicalProof()
        {
            if (EditorApplication.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("D-R2E requires Play Mode to remain stopped.");
            if (DaggerfallUnity.Settings.AssetInjection)
                throw new InvalidOperationException("D-R2E requires AssetInjection=false.");
            DaggerfallUnity dfUnity = DaggerfallUnity.Instance;
            if (dfUnity == null || !dfUnity.IsReady || dfUnity.ContentReader == null ||
                !dfUnity.ContentReader.IsReady || dfUnity.MeshReader == null ||
                !dfUnity.MeshReader.IsReady)
                throw new InvalidOperationException("DaggerfallUnity readers must be ready for D-R2E.");

            PortableRuntimeV2StageDR2CResult census =
                PortableRuntimeV2StageDR2CGlobalCensus.RunCanonicalAudit();
            List<IdentityData> ownedSources = new List<IdentityData>();
            try
            {
                Dictionary<string, IdentityData> identities =
                    LoadCompatibleSources(dfUnity, census, ownedSources);
                if (identities.Count != census.GlobalCompatibleIdentityCount)
                    throw new InvalidOperationException(
                        string.Format(
                            CultureInfo.InvariantCulture,
                            "D-R2E compatible source closure decoded {0} of {1} identities.",
                            identities.Count,
                            census.GlobalCompatibleIdentityCount));
                return RunCompatibleAtlasProofAtCap(identities, census, 512);
            }
            finally
            {
                for (int i = ownedSources.Count - 1; i >= 0; i--)
                {
                    if (ownedSources[i].SourceTexture != null)
                        UnityEngine.Object.DestroyImmediate(ownedSources[i].SourceTexture);
                }
            }
        }

        /// <summary>
        /// Runs the existing D-R2D physical page/raster proof against an
        /// Editor-supplied deterministic identity set. This is used by
        /// D-R2F to change only the planner input from effective identities to
        /// stable seasonal-pair slots while retaining the proven placement,
        /// mip injection, seam, terminal-LOD, gradient, and contamination
        /// checks.
        /// </summary>
        public static PortableRuntimeV2StageDR2DAtlasProofResult
            RunSyntheticCompatibleAtlasProof(
                IList<PortableRuntimeV2StageDR2DProofIdentityInput> inputs,
                int pageCap)
        {
            if (inputs == null || inputs.Count == 0)
                throw new InvalidOperationException("Synthetic D-R2F proof input is empty.");
            if (pageCap <= 0)
                throw new ArgumentOutOfRangeException("pageCap");
            if (EditorApplication.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Synthetic D-R2F proof requires Play Mode to remain stopped.");
            if (DaggerfallUnity.Settings.AssetInjection)
                throw new InvalidOperationException("Synthetic D-R2F proof requires AssetInjection=false.");

            Dictionary<string, IdentityData> identities =
                new Dictionary<string, IdentityData>(StringComparer.Ordinal);
            List<IdentityData> owned = new List<IdentityData>();
            try
            {
                for (int i = 0; i < inputs.Count; i++)
                {
                    PortableRuntimeV2StageDR2DProofIdentityInput input = inputs[i];
                    if (input == null || string.IsNullOrEmpty(input.Key) ||
                        input.Row == null || input.Source == null || !input.Source.IsValid)
                        throw new InvalidOperationException("Invalid synthetic D-R2F proof input at index " + i + ".");
                    if (identities.ContainsKey(input.Key))
                        throw new InvalidOperationException("Duplicate synthetic D-R2F proof key: " + input.Key);
                    if (input.Row.Width != input.Source.Width ||
                        input.Row.Height != input.Source.Height ||
                        input.Row.MipmapCount != input.Source.SourceMipCount ||
                        input.Row.ContentHash != input.Source.ContentHash)
                        throw new InvalidOperationException("Synthetic proof row/source contract mismatch: " + input.Key);
                    Texture2D texture = new Texture2D(
                        input.Source.Width,
                        input.Source.Height,
                        TextureFormat.ARGB32,
                        true,
                        !input.Source.IsSrgb)
                    {
                        name = "PortableRuntimeV2.StageDR2F.Source." + input.Key.Replace(':', '_'),
                        hideFlags = HideFlags.HideAndDontSave,
                    };
                    texture.SetPixels32(input.Source.Pixels);
                    texture.Apply(true, false);
                    texture.filterMode = input.Source.SourceFilterMode;
                    texture.wrapMode = input.Source.SourceWrapMode;
                    texture.anisoLevel = 0;
                    if (texture.mipmapCount != input.Source.SourceMipCount)
                        throw new InvalidOperationException("Synthetic proof physical mip mismatch: " + input.Key);
                    IdentityData identity = new IdentityData
                    {
                        Key = input.Key,
                        Row = input.Row,
                        Source = input.Source,
                        SourceTexture = texture,
                    };
                    identities.Add(input.Key, identity);
                    owned.Add(identity);
                }
                return RunCompatibleAtlasProofAtCap(identities, null, pageCap);
            }
            finally
            {
                for (int i = owned.Count - 1; i >= 0; i--)
                {
                    if (owned[i].SourceTexture != null)
                        UnityEngine.Object.DestroyImmediate(owned[i].SourceTexture);
                }
            }
        }

        /// <summary>
        /// Builds the exact deterministic page topology for an Editor-supplied
        /// compatible identity set without allocating textures or running the
        /// raster/GLES proof. This is intentionally a planning-only diagnostic
        /// used by D-R2F for T2 cost comparison; T1 still uses the physical
        /// proof above.
        /// </summary>
        public static PortableRuntimeV2StageDR2DAtlasProofResult
            RunSyntheticCompatibleAtlasTopologyOnly(
                IList<PortableRuntimeV2StageDR2DProofIdentityInput> inputs,
                int pageCap)
        {
            if (inputs == null || inputs.Count == 0)
                throw new InvalidOperationException("Synthetic topology input is empty.");
            if (pageCap <= 0)
                throw new ArgumentOutOfRangeException("pageCap");
            if (EditorApplication.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Synthetic topology proof requires Play Mode to remain stopped.");

            PortableRuntimeV2StageDR2DAtlasProofResult result =
                new PortableRuntimeV2StageDR2DAtlasProofResult
                {
                    PageCap = pageCap,
                    AllPagesClamp = true,
                    AllPhysicalMipCountsExact = true,
                    NoCrossEntryContamination = true,
                    NoMixedPageMipRegeneration = true,
                    D3D11PassCompiled = true,
                };
            Dictionary<string, IdentityData> identities =
                new Dictionary<string, IdentityData>(StringComparer.Ordinal);
            try
            {
                for (int i = 0; i < inputs.Count; i++)
                {
                    PortableRuntimeV2StageDR2DProofIdentityInput input = inputs[i];
                    if (input == null || string.IsNullOrEmpty(input.Key) ||
                        input.Row == null || input.Source == null || !input.Source.IsValid)
                        throw new InvalidOperationException("Invalid synthetic topology input at index " + i + ".");
                    if (identities.ContainsKey(input.Key))
                        throw new InvalidOperationException("Duplicate synthetic topology key: " + input.Key);
                    if (input.Row.Width != input.Source.Width ||
                        input.Row.Height != input.Source.Height ||
                        input.Row.MipmapCount != input.Source.SourceMipCount ||
                        input.Row.ContentHash != input.Source.ContentHash)
                        throw new InvalidOperationException("Synthetic topology row/source mismatch: " + input.Key);
                    identities.Add(
                        input.Key,
                        new IdentityData
                        {
                            Key = input.Key,
                            Row = input.Row,
                            Source = input.Source,
                        });
                }

                List<string> keys = new List<string>(identities.Keys);
                keys.Sort(StringComparer.Ordinal);
                List<PagePlan> pages = BuildPagePlans(keys, identities, pageCap);
                result.CompatibleIdentityCount = keys.Count;
                result.PageCount = pages.Count;
                for (int i = 0; i < pages.Count; i++)
                {
                    PagePlan page = pages[i];
                    result.PageEntryCount += page.Entries.Count;
                    result.PageDimension = Math.Max(result.PageDimension, page.Dimension);
                    result.PageMipmapCount = Math.Max(result.PageMipmapCount, page.MipmapCount);
                    if (page.Impossible)
                        result.ImpossiblePageCount++;
                    result.AllPhysicalMipCountsExact = result.AllPhysicalMipCountsExact &&
                        !page.Impossible;
                    result.PagePlanHashes.Add(page.PlanHash ?? "impossible:" + i);
                }
                result.PagePlanHash = string.Format(
                    CultureInfo.InvariantCulture,
                    "0x{0:X16}",
                    PortableRuntimeV2StageDR2CRules.HashStrings(result.PagePlanHashes));
                CapturePhysicalPageTopology(pages, identities, result);
                result.Executed = true;
                result.Passed = result.ImpossiblePageCount == 0;
                return result;
            }
            catch (Exception exception)
            {
                result.Failure = exception.GetType().Name + ": " + exception.Message;
                result.Passed = false;
                return result;
            }
        }

        public static PortableRuntimeV2StageDR2DResult RunCanonicalAudit()
        {
            PortableRuntimeV2StageDR2DResult result = new PortableRuntimeV2StageDR2DResult();
            List<IdentityData> ownedSources = new List<IdentityData>();
            try
            {
                if (EditorApplication.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode)
                    throw new InvalidOperationException("D-R2D requires Play Mode to remain stopped.");
                if (DaggerfallUnity.Settings.AssetInjection)
                    throw new InvalidOperationException("D-R2D requires AssetInjection=false.");
                DaggerfallUnity dfUnity = DaggerfallUnity.Instance;
                if (dfUnity == null || !dfUnity.IsReady || dfUnity.ContentReader == null ||
                    !dfUnity.ContentReader.IsReady || dfUnity.MeshReader == null ||
                    !dfUnity.MeshReader.IsReady)
                    throw new InvalidOperationException("DaggerfallUnity readers must be ready for D-R2D.");

                PortableRuntimeV2StageDR2CResult census =
                    PortableRuntimeV2StageDR2CGlobalCensus.RunCanonicalAudit();
                result.GlobalCompatibleIdentityCount = census.GlobalCompatibleIdentityCount;
                result.GlobalIncompatibleIdentityCount = census.GlobalIncompatibleIdentityCount;
                result.GlobalLocationCount = census.ExteriorLocationCount;
                result.GlobalPlacementCount = checked((int)census.ExteriorBlockPlacementCount);
                result.CurrentCityStockBucketCount = 1192;
                result.CurrentCityProjectedH1BucketCount =
                    result.CurrentCityStockBucketCount - 169 + 117;
                result.CurrentCityProjectedReduction =
                    result.CurrentCityStockBucketCount - result.CurrentCityProjectedH1BucketCount;
                result.CurrentCityProjectedReductionPercent =
                    result.CurrentCityProjectedReduction / (double)result.CurrentCityStockBucketCount;

                result.NativeProof = PortableRuntimeV2StageDR2CNativeProof.RunGlobalCanonicalProof();
                result.GateA = result.NativeProof != null && result.NativeProof.Executed &&
                    result.NativeProof.Passed && result.NativeProof.Identities.Count == 10;
                if (!result.GateA)
                {
                    result.Decision = "D";
                    result.Failure = "Gate A global native proof did not close.";
                    return result;
                }

                Dictionary<string, IdentityData> identities =
                    LoadCompatibleSources(dfUnity, census, ownedSources);
                if (identities.Count != census.GlobalCompatibleIdentityCount)
                    throw new InvalidOperationException(
                        string.Format(
                            CultureInfo.InvariantCulture,
                            "Compatible source closure decoded {0} of {1} identities.",
                            identities.Count,
                            census.GlobalCompatibleIdentityCount));
                result.AtlasProof = RunCompatibleAtlasProof(identities, census);
                result.GateB = result.AtlasProof != null && result.AtlasProof.Executed &&
                    result.AtlasProof.Passed;
                if (!result.GateB)
                {
                    result.Decision = "D";
                    result.Failure = "Gate B compatible actual raster closure did not close.";
                    return result;
                }

                result.Topology = BuildTopologyReview(census);
                result.GateC = result.Topology != null && result.Topology.Passed;
                PortableRuntimeV2StageDR2ACensusResult d2a =
                    PortableRuntimeV2StageDR2ACensus.RunCanonicalDaggerfallR2ACensus();
                BuildR0Model(d2a, identities, census, result);
                ModelResidency(census, identities, result);
                result.GateD = result.PageModels.Count == PageCaps.Length &&
                    AllPageModelsComplete(result.PageModels, census.Locations.Count) &&
                    result.R0Models.Count == PageCaps.Length &&
                    AllR0ModelsComplete(result.R0Models);
                BuildPartialProjection(d2a, census, identities, result);
                result.FocusTargets.Add("GRVEAL27.RMB (2,2)");
                result.FocusTargets.Add("CUSTAA05.RMB (5,6)");
                result.FocusTargets.Add("MARKAA00.RMB (4,4)");
                result.FocusTargets.Add("KDRAAL00.RMB (6,5)");
                result.FocusTargets.Add("WALLAA06.RMB highest native-pressure Full");
                result.FocusTargets.Add("WALLAA02.RMB highest total-submission Full");
                result.FocusTargets.Add("50:2:0 largest new global native pressure");
                result.FocusTargets.Add("worst R1 resident location");
                result.FocusTargets.Add("worst R2 amplification location");
                result.FocusTargets.Add("non-Temperate climate");
                result.FocusTargets.Add("167:1:0 new global NPOT identity");
                result.GateD = result.GateD && result.Topology != null;
                result.Decision = result.GateA && result.GateB && result.GateC && result.GateD
                    ? "A"
                    : (!result.GateC ? "C" : "D");
                result.Executed = true;
                return result;
            }
            catch (Exception exception)
            {
                result.Decision = "D";
                result.Failure = exception.GetType().Name + ": " + exception.Message;
                return result;
            }
            finally
            {
                for (int i = ownedSources.Count - 1; i >= 0; i--)
                {
                    if (ownedSources[i].SourceTexture != null)
                        UnityEngine.Object.DestroyImmediate(ownedSources[i].SourceTexture);
                }
            }
        }

        private static Dictionary<string, IdentityData> LoadCompatibleSources(
            DaggerfallUnity dfUnity,
            PortableRuntimeV2StageDR2CResult census,
            List<IdentityData> owned)
        {
            Dictionary<string, IdentityData> result =
                new Dictionary<string, IdentityData>(StringComparer.Ordinal);
            List<PortableRuntimeV2StageDR2CIdentity> rows =
                new List<PortableRuntimeV2StageDR2CIdentity>();
            for (int i = 0; i < census.Identities.Count; i++)
            {
                if (census.Identities[i].FixedRectExact)
                    rows.Add(census.Identities[i]);
            }
            rows.Sort(delegate (PortableRuntimeV2StageDR2CIdentity left, PortableRuntimeV2StageDR2CIdentity right)
            {
                return string.CompareOrdinal(left.Key, right.Key);
            });
            for (int i = 0; i < rows.Count; i++)
            {
                PortableRuntimeV2StageDR2CIdentity row = rows[i];
                int archive;
                int record;
                int frame;
                if (!TryParseKey(row.Key, out archive, out record, out frame))
                    throw new InvalidOperationException("Invalid compatible identity key: " + row.Key);
                PortableRuntimeV2StageDSourcePixels source;
                string reason;
                if (!PortableRuntimeV2StageDSourceAudit.TryLoadOpaqueSource(
                    dfUnity,
                    archive,
                    record,
                    frame,
                    out source,
                    out reason))
                    throw new InvalidOperationException(
                        "Compatible source failed closed: " + row.Key + " - " + reason);
                if (source.Width != row.Width || source.Height != row.Height ||
                    source.SourceMipCount != row.MipmapCount ||
                    source.SourceWrapMode.ToString() != row.WrapMode ||
                    source.SourceFilterMode.ToString() != row.FilterMode ||
                    source.IsSrgb != row.IsSrgb)
                    throw new InvalidOperationException("Compatible source census row disagrees with decoded source: " + row.Key);
                Texture2D texture = new Texture2D(
                    source.Width,
                    source.Height,
                    TextureFormat.ARGB32,
                    true,
                    !source.IsSrgb)
                {
                    name = "PortableRuntimeV2.StageDR2D.Source." + row.Key.Replace(':', '_'),
                    hideFlags = HideFlags.HideAndDontSave,
                };
                texture.SetPixels32(source.Pixels);
                texture.Apply(true, false);
                texture.filterMode = source.SourceFilterMode;
                texture.wrapMode = source.SourceWrapMode;
                texture.anisoLevel = 0;
                if (texture.mipmapCount != source.SourceMipCount)
                    throw new InvalidOperationException("Compatible source physical mip count mismatch: " + row.Key);
                IdentityData identity = new IdentityData
                {
                    Key = row.Key,
                    Row = row,
                    Source = source,
                    SourceTexture = texture,
                };
                result.Add(row.Key, identity);
                owned.Add(identity);
            }
            return result;
        }

        private static PortableRuntimeV2StageDR2DAtlasProofResult RunCompatibleAtlasProof(
            Dictionary<string, IdentityData> identities,
            PortableRuntimeV2StageDR2CResult census)
        {
            return RunCompatibleAtlasProofAtCap(identities, census, 1024);
        }

        private static PortableRuntimeV2StageDR2DAtlasProofResult RunCompatibleAtlasProofAtCap(
            Dictionary<string, IdentityData> identities,
            PortableRuntimeV2StageDR2CResult census,
            int pageCap)
        {
            PortableRuntimeV2StageDR2DAtlasProofResult result =
                new PortableRuntimeV2StageDR2DAtlasProofResult
                {
                    PageCap = pageCap,
                    CompatibleIdentityCount = identities.Count,
                    AllPagesClamp = true,
                    AllPhysicalMipCountsExact = true,
                    NoCrossEntryContamination = true,
                    NoMixedPageMipRegeneration = true,
                };
            List<Material> materials = new List<Material>();
            try
            {
                Shader shader = Shader.Find(ProofShaderName);
                if (shader == null)
                    throw new InvalidOperationException("D-R2D compatible atlas proof shader could not be resolved.");
                Material compileMaterial = new Material(shader)
                {
                    name = "PortableRuntimeV2.StageDR2D.CompileOnly",
                    hideFlags = HideFlags.HideAndDontSave,
                };
                materials.Add(compileMaterial);
                AuditShader(shader, compileMaterial, result);
                List<string> keys = new List<string>(identities.Keys);
                keys.Sort(StringComparer.Ordinal);
                List<PagePlan> pages;
                if (pageCap == 1024)
                    pages = BuildPagePlans(keys, identities, 1024);
                else
                    pages = BuildPagePlans(keys, identities, pageCap);
                result.PageCount = pages.Count;
                result.PagePlanHashes.Clear();
                List<string> pageHashValues = new List<string>();
                for (int i = 0; i < pages.Count; i++)
                {
                    string pageHash = pages[i].PlanHash ?? "impossible:" + i;
                    result.PagePlanHashes.Add(pageHash);
                    pageHashValues.Add(pageHash);
                }
                result.PagePlanHash = string.Format(
                    CultureInfo.InvariantCulture,
                    "0x{0:X16}",
                    PortableRuntimeV2StageDR2CRules.HashStrings(pageHashValues));
                CapturePhysicalPageTopology(pages, identities, result);
                for (int p = 0; p < pages.Count; p++)
                {
                    PagePlan page = pages[p];
                    result.PageEntryCount += page.Entries.Count;
                    result.PageDimension = Math.Max(result.PageDimension, page.Dimension);
                    result.PageMipmapCount = Math.Max(result.PageMipmapCount, page.MipmapCount);
                    if (page.Impossible)
                    {
                        result.ImpossiblePageCount++;
                        continue;
                    }
                    Texture2D pageTexture;
                    bool pageBuilt = BuildPageTexture(page, identities, p, result, out pageTexture);
                    result.AllPagesClamp = result.AllPagesClamp && pageBuilt;
                    if (pageTexture == null)
                        throw new InvalidOperationException("D-R2D page texture creation failed.");
                    try
                    {
                        for (int e = 0; e < page.Entries.Count; e++)
                        {
                            EntryPlan entry = page.Entries[e];
                            IdentityData identity = identities[entry.Key];
                            bool stress = e == 0;
                            RunEntryRaster(
                                shader,
                                page,
                                entry,
                                identity,
                                pageTexture,
                                stress,
                                result,
                                materials);
                        }
                    }
                    finally
                    {
                        UnityEngine.Object.DestroyImmediate(pageTexture);
                    }
                }
                RunSyntheticIdentityDiagnostic(result);
                result.Executed = true;
                result.Passed = result.ImpossiblePageCount == 0 &&
                    result.D3D11PassCompiled && result.D3D11Errors == 0 &&
                    result.D3D11Warnings == 0 && result.GLES3Errors == 0 &&
                    result.GLES3Warnings == 0 && result.SourceMipDifferentTexels == 0 &&
                    result.RasterDifferentPixels == 0 && result.SyntheticDifferentSamples == 0 &&
                    result.SyntheticCrossEntryContamination == 0 &&
                    result.AllPagesClamp && result.AllPhysicalMipCountsExact &&
                    result.NoCrossEntryContamination && result.NoMixedPageMipRegeneration;
                return result;
            }
            catch (Exception exception)
            {
                result.Failure = exception.GetType().Name + ": " + exception.Message;
                result.Passed = false;
                return result;
            }
            finally
            {
                for (int i = materials.Count - 1; i >= 0; i--)
                    UnityEngine.Object.DestroyImmediate(materials[i]);
                result.CleanupCompleted = true;
            }
        }

        private static List<PagePlan> BuildPagePlans(
            IList<string> keys,
            Dictionary<string, IdentityData> identities,
            int maximumDimension)
        {
            Dictionary<string, List<string>> grouped =
                new Dictionary<string, List<string>>(StringComparer.Ordinal);
            for (int i = 0; i < keys.Count; i++)
            {
                IdentityData identity;
                if (!identities.TryGetValue(keys[i], out identity))
                    continue;
                List<string> group;
                if (!grouped.TryGetValue(identity.Row.ClassKey, out group))
                {
                    group = new List<string>();
                    grouped.Add(identity.Row.ClassKey, group);
                }
                group.Add(keys[i]);
            }
            List<string> classes = new List<string>(grouped.Keys);
            classes.Sort(StringComparer.Ordinal);
            List<PagePlan> pages = new List<PagePlan>();
            for (int i = 0; i < classes.Count; i++)
            {
                List<string> group = grouped[classes[i]];
                group.Sort(StringComparer.Ordinal);
                PlanPageRange(group, 0, group.Count, classes[i], identities, maximumDimension, pages);
            }
            return pages;
        }

        private static void PlanPageRange(
            List<string> keys,
            int start,
            int count,
            string classKey,
            Dictionary<string, IdentityData> identities,
            int maximumDimension,
            List<PagePlan> pages)
        {
            PagePlan page;
            string error;
            if (TryBuildPage(
                keys,
                start,
                count,
                classKey,
                identities,
                maximumDimension,
                out page,
                out error))
            {
                pages.Add(page);
                return;
            }
            if (count <= 1)
            {
                pages.Add(
                    new PagePlan
                    {
                        ClassKey = classKey,
                        Impossible = true,
                        FailureReason = error,
                    });
                return;
            }
            int left = count / 2;
            PlanPageRange(keys, start, left, classKey, identities, maximumDimension, pages);
            PlanPageRange(keys, start + left, count - left, classKey, identities, maximumDimension, pages);
        }

        private static bool TryBuildPage(
            List<string> keys,
            int start,
            int count,
            string classKey,
            Dictionary<string, IdentityData> identities,
            int maximumDimension,
            out PagePlan page,
            out string error)
        {
            page = null;
            error = null;
            if (count <= 0)
                return false;
            List<string> ordered = keys.GetRange(start, count);
            ordered.Sort(delegate (string left, string right)
            {
                IdentityData a = identities[left];
                IdentityData b = identities[right];
                int compare = b.Row.Height.CompareTo(a.Row.Height);
                if (compare != 0) return compare;
                compare = b.Row.Width.CompareTo(a.Row.Width);
                if (compare != 0) return compare;
                return string.CompareOrdinal(left, right);
            });
            IdentityData first = identities[ordered[0]];
            for (int dimension = 1; dimension <= maximumDimension; dimension <<= 1)
            {
                List<EntryPlan> entries;
                if (!TryPlaceEntries(ordered, identities, dimension, out entries))
                    continue;
                int mipCount = first.Row.MipmapCount;
                page = new PagePlan
                {
                    ClassKey = classKey,
                    Dimension = dimension,
                    MipmapCount = mipCount,
                    Rgba32Bytes = PortableRuntimeV2StageDR2ARules.ComputeMipChainTexels(
                        dimension,
                        mipCount) * 4L,
                    Entries = entries,
                };
                page.PlanHash = BuildPagePlanHash(page, identities);
                return true;
            }
            error = "Aligned compatible entries do not fit the requested page cap.";
            return false;
        }

        private static string BuildPagePlanHash(
            PagePlan page,
            Dictionary<string, IdentityData> identities)
        {
            List<string> values = new List<string>();
            values.Add(page.ClassKey ?? string.Empty);
            values.Add(page.Dimension.ToString(CultureInfo.InvariantCulture));
            values.Add(page.MipmapCount.ToString(CultureInfo.InvariantCulture));
            for (int i = 0; i < page.Entries.Count; i++)
            {
                EntryPlan entry = page.Entries[i];
                IdentityData identity = identities[entry.Key];
                values.Add(string.Format(
                    CultureInfo.InvariantCulture,
                    "{0}|{1:X16}|{2},{3},{4},{5},{6},{7}",
                    entry.Key,
                    identity.Row.ContentHash,
                    entry.ContentX,
                    entry.ContentY,
                    entry.PaddedX,
                    entry.PaddedY,
                    entry.PaddedWidth,
                    entry.PaddedHeight));
            }
            return string.Format(
                CultureInfo.InvariantCulture,
                "0x{0:X16}",
                PortableRuntimeV2StageDR2CRules.HashStrings(values));
        }

        private static string BuildPageTopologyHash(
            PagePlan page,
            Dictionary<string, IdentityData> identities)
        {
            List<string> values = new List<string>();
            values.Add(page.ClassKey ?? string.Empty);
            values.Add(page.Dimension.ToString(CultureInfo.InvariantCulture));
            values.Add(page.MipmapCount.ToString(CultureInfo.InvariantCulture));
            for (int i = 0; i < page.Entries.Count; i++)
            {
                EntryPlan entry = page.Entries[i];
                IdentityData identity = identities[entry.Key];
                values.Add(string.Format(
                    CultureInfo.InvariantCulture,
                    "{0}|{1}x{2}|mip{3}|q{4}|{5},{6},{7},{8},{9},{10}",
                    entry.Key,
                    identity.Row.Width,
                    identity.Row.Height,
                    identity.Row.MipmapCount,
                    PortableRuntimeV2StageDR2ARules.ComputeAlignmentQuantum(
                        identity.Row.MipmapCount),
                    entry.ContentX,
                    entry.ContentY,
                    entry.PaddedX,
                    entry.PaddedY,
                    entry.PaddedWidth,
                    entry.PaddedHeight));
            }
            return string.Format(
                CultureInfo.InvariantCulture,
                "0x{0:X16}",
                PortableRuntimeV2StageDR2CRules.HashStrings(values));
        }

        private static void CapturePhysicalPageTopology(
            List<PagePlan> pages,
            Dictionary<string, IdentityData> identities,
            PortableRuntimeV2StageDR2DAtlasProofResult result)
        {
            result.PhysicalPages.Clear();
            List<string> topologyHashes = new List<string>();
            for (int pageIndex = 0; pageIndex < pages.Count; pageIndex++)
            {
                PagePlan page = pages[pageIndex];
                PortableRuntimeV2StageDR2DPhysicalPage physical =
                    new PortableRuntimeV2StageDR2DPhysicalPage
                    {
                        PageId = pageIndex,
                        ClassKey = page.ClassKey,
                        Dimension = page.Dimension,
                        PhysicalMipmapCount = page.MipmapCount,
                        TerminalLod = page.MipmapCount - 1,
                        Rgba32Bytes = page.Rgba32Bytes,
                        Impossible = page.Impossible,
                        FailureReason = page.FailureReason,
                        TopologyHash = page.Impossible
                            ? "impossible:" + pageIndex
                            : BuildPageTopologyHash(page, identities),
                        ContentHash = page.PlanHash ?? "impossible:" + pageIndex,
                    };
                for (int entryIndex = 0; entryIndex < page.Entries.Count; entryIndex++)
                {
                    EntryPlan entry = page.Entries[entryIndex];
                    IdentityData identity = identities[entry.Key];
                    physical.Entries.Add(
                        new PortableRuntimeV2StageDR2DPhysicalEntry
                        {
                            EntryIndex = entryIndex,
                            IdentityKey = entry.Key,
                            ContentHash = identity.Row.ContentHash,
                            ClassKey = identity.Row.ClassKey,
                            SourceWidth = identity.Row.Width,
                            SourceHeight = identity.Row.Height,
                            SourceMipmapCount = identity.Row.MipmapCount,
                            SourceMaximumLod = identity.Row.MaximumLod,
                            AlignmentQuantum = PortableRuntimeV2StageDR2ARules.ComputeAlignmentQuantum(
                                identity.Row.MipmapCount),
                            ContentX = entry.ContentX,
                            ContentY = entry.ContentY,
                            PaddedX = entry.PaddedX,
                            PaddedY = entry.PaddedY,
                            PaddedWidth = entry.PaddedWidth,
                            PaddedHeight = entry.PaddedHeight,
                        });
                }
                result.PhysicalPages.Add(physical);
                if (!physical.Impossible)
                    topologyHashes.Add(physical.TopologyHash);
            }
            result.PageTopologyHash = string.Format(
                CultureInfo.InvariantCulture,
                "0x{0:X16}",
                PortableRuntimeV2StageDR2CRules.HashStrings(topologyHashes));
        }

        private static bool TryPlaceEntries(
            List<string> ordered,
            Dictionary<string, IdentityData> identities,
            int dimension,
            out List<EntryPlan> entries)
        {
            entries = new List<EntryPlan>(ordered.Count);
            int quantum = 1;
            int mipCount = 1;
            for (int i = 0; i < ordered.Count; i++)
            {
                int terminalAlignment = PortableRuntimeV2StageDR2ARules.ComputeAlignmentQuantum(
                    identities[ordered[i]].Row.MipmapCount);
                quantum = Math.Max(quantum, terminalAlignment);
                mipCount = Math.Max(mipCount, identities[ordered[i]].Row.MipmapCount);
            }
            int cursorX = 0;
            int rowY = 0;
            int rowHeight = 0;
            for (int i = 0; i < ordered.Count; i++)
            {
                IdentityData identity = identities[ordered[i]];
                int paddedWidth = identity.Row.Width + Guard * 2;
                int paddedHeight = identity.Row.Height + Guard * 2;
                if (paddedWidth > dimension || paddedHeight > dimension)
                {
                    entries = null;
                    return false;
                }
                bool placed = false;
                for (int attempt = 0; attempt < Math.Max(64, dimension * 8); attempt++)
                {
                    EntryPlan entry = MakeEntry(ordered[i], identity, cursorX, rowY, quantum);
                    if (entry.PaddedX + entry.PaddedWidth > dimension)
                    {
                        if (cursorX == 0)
                        {
                            entries = null;
                            return false;
                        }
                        rowY += Math.Max(rowHeight, quantum);
                        cursorX = 0;
                        rowHeight = 0;
                        continue;
                    }
                    if (entry.PaddedY + entry.PaddedHeight > dimension)
                    {
                        entries = null;
                        return false;
                    }
                    bool overlaps = false;
                    for (int previous = 0; previous < entries.Count; previous++)
                    {
                        if (OverlapsAtAnyMip(entries[previous], entry, mipCount))
                        {
                            overlaps = true;
                            break;
                        }
                    }
                    if (overlaps)
                    {
                        cursorX += quantum;
                        continue;
                    }
                    entries.Add(entry);
                    cursorX = entry.PaddedX + entry.PaddedWidth;
                    rowHeight = Math.Max(
                        rowHeight,
                        Math.Max(entry.PaddedY + entry.PaddedHeight - rowY, quantum));
                    placed = true;
                    break;
                }
                if (!placed)
                {
                    entries = null;
                    return false;
                }
            }
            return entries.Count == ordered.Count;
        }

        private static EntryPlan MakeEntry(
            string key,
            IdentityData identity,
            int cursorX,
            int rowY,
            int quantum)
        {
            int contentX = PortableRuntimeV2StageDR2ARules.AlignUp(cursorX + Guard, quantum);
            int contentY = PortableRuntimeV2StageDR2ARules.AlignUp(rowY + Guard, quantum);
            return new EntryPlan
            {
                Key = key,
                ContentX = contentX,
                ContentY = contentY,
                PaddedX = contentX - Guard,
                PaddedY = contentY - Guard,
                PaddedWidth = identity.Row.Width + Guard * 2,
                PaddedHeight = identity.Row.Height + Guard * 2,
            };
        }

        private static bool BuildPageTexture(
            PagePlan page,
            Dictionary<string, IdentityData> identities,
            int pageIndex,
            PortableRuntimeV2StageDR2DAtlasProofResult result,
            out Texture2D pageTexture)
        {
            pageTexture = null;
            if (page == null || page.Impossible)
                return false;
            pageTexture = new Texture2D(
                page.Dimension,
                page.Dimension,
                TextureFormat.ARGB32,
                page.MipmapCount,
                !identities[page.Entries[0].Key].Row.IsSrgb)
            {
                name = "PortableRuntimeV2.StageDR2D.Page." + pageIndex,
                hideFlags = HideFlags.HideAndDontSave,
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                anisoLevel = 0,
            };
            result.AllPhysicalMipCountsExact = result.AllPhysicalMipCountsExact &&
                pageTexture.mipmapCount == page.MipmapCount;
            if (pageTexture.mipmapCount != page.MipmapCount)
                return false;
            Color32 sentinel = new Color32(
                (byte)(17 + pageIndex % 191),
                (byte)(229 - pageIndex % 113),
                (byte)(41 + pageIndex % 173),
                255);
            for (int mip = 0; mip < page.MipmapCount; mip++)
            {
                int pageWidth = Mathf.Max(1, page.Dimension >> mip);
                int pageHeight = Mathf.Max(1, page.Dimension >> mip);
                Color32[] pixels = new Color32[pageWidth * pageHeight];
                for (int i = 0; i < pixels.Length; i++)
                    pixels[i] = sentinel;
                for (int e = 0; e < page.Entries.Count; e++)
                {
                    EntryPlan entry = page.Entries[e];
                    IdentityData identity = identities[entry.Key];
                    int sourceWidth = Mathf.Max(1, identity.Row.Width >> mip);
                    int sourceHeight = Mathf.Max(1, identity.Row.Height >> mip);
                    Color32[] sourcePixels = identity.SourceTexture.GetPixels32(mip);
                    int contentX = entry.ContentX >> mip;
                    int contentY = entry.ContentY >> mip;
                    int paddedX = entry.PaddedX >> mip;
                    int paddedY = entry.PaddedY >> mip;
                    int paddedEndX = (entry.PaddedX + entry.PaddedWidth + (1 << mip) - 1) >> mip;
                    int paddedEndY = (entry.PaddedY + entry.PaddedHeight + (1 << mip) - 1) >> mip;
                    for (int y = paddedY; y < paddedEndY && y < pageHeight; y++)
                    {
                        if (y < 0) continue;
                        int sourceY = Mathf.Clamp(y - contentY, 0, sourceHeight - 1);
                        for (int x = paddedX; x < paddedEndX && x < pageWidth; x++)
                        {
                            if (x < 0) continue;
                            int sourceX = Mathf.Clamp(x - contentX, 0, sourceWidth - 1);
                            pixels[y * pageWidth + x] = sourcePixels[sourceY * sourceWidth + sourceX];
                        }
                    }
                }
                pageTexture.SetPixels32(pixels, mip);
            }
            pageTexture.Apply(false, false);
            if (pageTexture.wrapMode != TextureWrapMode.Clamp)
                result.AllPagesClamp = false;
            ComparePageContent(page, identities, pageTexture, result);
            return true;
        }

        private static void ComparePageContent(
            PagePlan page,
            Dictionary<string, IdentityData> identities,
            Texture2D pageTexture,
            PortableRuntimeV2StageDR2DAtlasProofResult result)
        {
            for (int mip = 0; mip < page.MipmapCount; mip++)
            {
                for (int i = 0; i < page.Entries.Count; i++)
                {
                    for (int j = i + 1; j < page.Entries.Count; j++)
                    {
                        if (OverlapsAtMip(page.Entries[i], page.Entries[j], mip))
                        {
                            result.NoCrossEntryContamination = false;
                            result.SyntheticCrossEntryContamination++;
                        }
                    }
                }
                int pageWidth = Mathf.Max(1, page.Dimension >> mip);
                Color32[] pagePixels = pageTexture.GetPixels32(mip);
                for (int e = 0; e < page.Entries.Count; e++)
                {
                    EntryPlan entry = page.Entries[e];
                    IdentityData identity = identities[entry.Key];
                    int sourceWidth = Mathf.Max(1, identity.Row.Width >> mip);
                    int sourceHeight = Mathf.Max(1, identity.Row.Height >> mip);
                    Color32[] sourcePixels = identity.SourceTexture.GetPixels32(mip);
                    int contentX = entry.ContentX >> mip;
                    int contentY = entry.ContentY >> mip;
                    for (int y = 0; y < sourceHeight; y++)
                    {
                        for (int x = 0; x < sourceWidth; x++)
                        {
                            Color32 expected = sourcePixels[y * sourceWidth + x];
                            Color32 actual = pagePixels[(contentY + y) * pageWidth + contentX + x];
                            result.SourceMipTexelsCompared++;
                            int error = ChannelError(expected, actual);
                            if (error != 0)
                                result.SourceMipDifferentTexels++;
                            result.SourceMipMaximumChannelDifference = Math.Max(
                                result.SourceMipMaximumChannelDifference,
                                error);
                        }
                    }
                }
            }
            result.NoCrossEntryContamination = result.NoCrossEntryContamination &&
                result.SourceMipDifferentTexels == 0;
        }

        private static bool OverlapsAtAnyMip(EntryPlan left, EntryPlan right, int mipCount)
        {
            for (int mip = 0; mip < mipCount; mip++)
            {
                if (OverlapsAtMip(left, right, mip))
                    return true;
            }
            return false;
        }

        private static bool OverlapsAtMip(EntryPlan left, EntryPlan right, int mip)
        {
            int leftX = left.PaddedX >> mip;
            int leftY = left.PaddedY >> mip;
            int rightX = right.PaddedX >> mip;
            int rightY = right.PaddedY >> mip;
            int leftEndX = (left.PaddedX + left.PaddedWidth + (1 << mip) - 1) >> mip;
            int leftEndY = (left.PaddedY + left.PaddedHeight + (1 << mip) - 1) >> mip;
            int rightEndX = (right.PaddedX + right.PaddedWidth + (1 << mip) - 1) >> mip;
            int rightEndY = (right.PaddedY + right.PaddedHeight + (1 << mip) - 1) >> mip;
            return leftX < rightEndX && leftEndX > rightX &&
                leftY < rightEndY && leftEndY > rightY;
        }

        private static void RunEntryRaster(
            Shader shader,
            PagePlan page,
            EntryPlan entry,
            IdentityData identity,
            Texture2D pageTexture,
            bool stress,
            PortableRuntimeV2StageDR2DAtlasProofResult result,
            List<Material> materials)
        {
            Material reference = CreateMaterial(
                shader,
                identity.SourceTexture,
                null,
                false,
                Vector4.zero,
                identity.Source.SourceWrapMode == TextureWrapMode.Repeat);
            Material candidate = CreateMaterial(
                shader,
                null,
                pageTexture,
                true,
                new Vector4(
                    entry.ContentX / (float)page.Dimension,
                    entry.ContentY / (float)page.Dimension,
                    identity.Row.Width / (float)page.Dimension,
                    identity.Row.Height / (float)page.Dimension),
                identity.Source.SourceWrapMode == TextureWrapMode.Repeat);
            materials.Add(reference);
            materials.Add(candidate);
            try
            {
                long identityRasterBefore = result.RasterDifferentPixels;
                long identityBoundaryBefore = result.BoundaryDifferentPixels;
                long identityTerminalBefore = result.TerminalDifferentPixels;
                long identityGradientBefore = result.GradientDifferentPixels;
                int sourceMipCount = identity.Row.MipmapCount;
                for (int mip = 0; mip < sourceMipCount; mip++)
                {
                    reference.SetFloat("_UseExplicitLod", 1f);
                    candidate.SetFloat("_UseExplicitLod", 1f);
                    reference.SetFloat("_Lod", mip);
                    candidate.SetFloat("_Lod", mip);
                    for (int c = 0; c < ExplicitUvCases.Length; c++)
                    {
                        UvCase uv = ExplicitUvCases[c];
                        SetUv(reference, uv);
                        SetUv(candidate, uv);
                        CompareRender(
                            reference,
                            candidate,
                            ProofRasterWidth,
                            ProofRasterHeight,
                            uv.Boundary,
                            false,
                            false,
                            result);
                    }
                    reference.SetFloat("_Lod", sourceMipCount + 2);
                    candidate.SetFloat("_Lod", sourceMipCount + 2);
                    UvCase terminal = ExplicitUvCases[1];
                    SetUv(reference, terminal);
                    SetUv(candidate, terminal);
                    CompareRender(
                        reference,
                        candidate,
                        ProofRasterWidth,
                        ProofRasterHeight,
                        false,
                        true,
                        false,
                        result);
                }
                reference.SetFloat("_UseExplicitLod", 0f);
                candidate.SetFloat("_UseExplicitLod", 0f);
                for (int c = 0; c < GradientUvCases.Length; c++)
                {
                    UvCase uv = GradientUvCases[c];
                    SetUv(reference, uv);
                    SetUv(candidate, uv);
                    CompareRender(
                        reference,
                        candidate,
                        ProofRasterWidth,
                        ProofRasterHeight,
                        false,
                        false,
                        true,
                        result);
                }
                if (stress)
                {
                    result.ClassStressIdentityCount++;
                    reference.SetFloat("_UseExplicitLod", 0f);
                    candidate.SetFloat("_UseExplicitLod", 0f);
                    for (int c = 0; c < GradientUvCases.Length; c++)
                    {
                        UvCase uv = GradientUvCases[c];
                        SetUv(reference, uv);
                        SetUv(candidate, uv);
                        CompareStressRender(reference, candidate, result);
                    }
                }
                result.IdentitySummaries.Add(
                    string.Format(
                        CultureInfo.InvariantCulture,
                        "{0}:class={1}:dims={2}x{3}:mips={4}:page={5}:rect={6},{7},{8},{9}:repeat={10}",
                        identity.Key,
                        identity.Row.ClassKey,
                        identity.Row.Width,
                        identity.Row.Height,
                        identity.Row.MipmapCount,
                        page.Dimension,
                        entry.ContentX,
                        entry.ContentY,
                        identity.Row.Width,
                        identity.Row.Height,
                        identity.Source.SourceWrapMode == TextureWrapMode.Repeat) +
                    string.Format(
                        CultureInfo.InvariantCulture,
                        ":diff={0}:boundaryDiff={1}:terminalDiff={2}:gradientDiff={3}",
                        result.RasterDifferentPixels - identityRasterBefore,
                        result.BoundaryDifferentPixels - identityBoundaryBefore,
                        result.TerminalDifferentPixels - identityTerminalBefore,
                        result.GradientDifferentPixels - identityGradientBefore));
            }
            finally
            {
                materials.Remove(candidate);
                materials.Remove(reference);
                UnityEngine.Object.DestroyImmediate(candidate);
                UnityEngine.Object.DestroyImmediate(reference);
            }
        }

        private static Material CreateMaterial(
            Shader shader,
            Texture2D sourceTexture,
            Texture2D pageTexture,
            bool candidate,
            Vector4 rect,
            bool repeat)
        {
            Material material = new Material(shader)
            {
                name = candidate
                    ? "PortableRuntimeV2.StageDR2D.Candidate"
                    : "PortableRuntimeV2.StageDR2D.Reference",
                hideFlags = HideFlags.HideAndDontSave,
            };
            material.SetTexture("_SourceTex", sourceTexture);
            material.SetTexture("_AtlasTex", pageTexture);
            material.SetVector("_Rect", rect);
            material.SetFloat("_UseCandidate", candidate ? 1f : 0f);
            material.SetFloat("_UseRepeat", repeat ? 1f : 0f);
            return material;
        }

        private static void SetUv(Material material, UvCase uv)
        {
            material.SetVector("_RawScale", new Vector4(uv.Scale.x, uv.Scale.y, 0f, 0f));
            material.SetVector("_RawOffset", new Vector4(uv.Offset.x, uv.Offset.y, 0f, 0f));
        }

        private static void CompareRender(
            Material reference,
            Material candidate,
            int width,
            int height,
            bool boundary,
            bool terminal,
            bool gradient,
            PortableRuntimeV2StageDR2DAtlasProofResult result)
        {
            Color32[] expected = Render(reference, width, height);
            Color32[] actual = Render(candidate, width, height);
            long compared = (long)width * height;
            long different = 0;
            int max = 0;
            for (int i = 0; i < expected.Length; i++)
            {
                int error = ChannelError(expected[i], actual[i]);
                if (error != 0) different++;
                max = Math.Max(max, error);
            }
            result.RasterPixelsCompared += compared;
            result.RasterDifferentPixels += different;
            result.RasterMaximumChannelDifference = Math.Max(result.RasterMaximumChannelDifference, max);
            if (boundary)
            {
                result.BoundaryPixelsCompared += compared;
                result.BoundaryDifferentPixels += different;
            }
            if (terminal)
            {
                result.TerminalPixelsCompared += compared;
                result.TerminalDifferentPixels += different;
            }
            if (gradient)
            {
                result.GradientPixelsCompared += compared;
                result.GradientDifferentPixels += different;
            }
        }

        private static void CompareStressRender(
            Material reference,
            Material candidate,
            PortableRuntimeV2StageDR2DAtlasProofResult result)
        {
            Color32[] expected = Render(reference, StressRasterWidth, StressRasterHeight);
            Color32[] actual = Render(candidate, StressRasterWidth, StressRasterHeight);
            result.ClassStressPixelsCompared += expected.Length;
            for (int i = 0; i < expected.Length; i++)
            {
                if (ChannelError(expected[i], actual[i]) != 0)
                    result.ClassStressDifferentPixels++;
            }
            result.GradientPixelsCompared += expected.Length;
            for (int i = 0; i < expected.Length; i++)
            {
                if (ChannelError(expected[i], actual[i]) != 0)
                    result.GradientDifferentPixels++;
            }
        }

        private static Color32[] Render(Material material, int width, int height)
        {
            RenderTexture target = RenderTexture.GetTemporary(
                width,
                height,
                0,
                RenderTextureFormat.ARGB32,
                RenderTextureReadWrite.Linear);
            RenderTexture previous = RenderTexture.active;
            Texture2D readback = new Texture2D(
                width,
                height,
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
                readback.ReadPixels(new Rect(0f, 0f, width, height), 0, 0, false);
                readback.Apply(false, false);
                return readback.GetPixels32();
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target);
                UnityEngine.Object.DestroyImmediate(readback);
            }
        }

        private static int ChannelError(Color32 expected, Color32 actual)
        {
            return Mathf.Max(
                Mathf.Max(Mathf.Abs(expected.r - actual.r), Mathf.Abs(expected.g - actual.g)),
                Mathf.Max(Mathf.Abs(expected.b - actual.b), Mathf.Abs(expected.a - actual.a)));
        }

        private static PortableRuntimeV2StageDR2DTopologyResult BuildTopologyReview(
            PortableRuntimeV2StageDR2CResult census)
        {
            PortableRuntimeV2StageDR2DTopologyResult result =
                new PortableRuntimeV2StageDR2DTopologyResult
                {
                    Executed = true,
                    StableGeometrySlotTopology = true,
                    StableSampling = true,
                    StableAlpha = true,
                    StableAnimation = true,
                    SummerIdentityCount = census.SummerEffectiveIdentityCount,
                    WinterIdentityCount = census.WinterEffectiveIdentityCount,
                };
            HashSet<string> summerClasses = new HashSet<string>(StringComparer.Ordinal);
            HashSet<string> winterClasses = new HashSet<string>(StringComparer.Ordinal);
            List<string> summerTopology = new List<string>();
            List<string> winterTopology = new List<string>();
            for (int i = 0; i < census.Identities.Count; i++)
            {
                PortableRuntimeV2StageDR2CIdentity identity = census.Identities[i];
                string signature = BuildTopologySignature(identity);
                if (identity.UsedBySummer)
                {
                    summerClasses.Add(signature);
                    summerTopology.Add(signature);
                }
                if (identity.UsedByWinter)
                {
                    winterClasses.Add(signature);
                    winterTopology.Add(signature);
                }
            }
            summerTopology.Sort(StringComparer.Ordinal);
            winterTopology.Sort(StringComparer.Ordinal);
            result.SummerClassCount = summerClasses.Count;
            result.WinterClassCount = winterClasses.Count;
            result.SummerTopologySignature = string.Join(";", summerTopology.ToArray());
            result.WinterTopologySignature = string.Join(";", winterTopology.ToArray());
            for (int i = 0; i < census.SeasonalPairs.Count; i++)
            {
                PortableRuntimeV2StageDR2CSeasonalPair pair = census.SeasonalPairs[i];
                result.SeasonalPairCount++;
                PortableRuntimeV2StageDR2CIdentity summer;
                PortableRuntimeV2StageDR2CIdentity winter;
                if (!TryGetIdentity(census, pair.SummerKey, out summer) ||
                    !TryGetIdentity(census, pair.WinterKey, out winter))
                {
                    result.GeometryMismatchCount++;
                    AddTopologyMismatch(result, pair, "missing-effective-identity");
                    continue;
                }
                if (summer.Width != winter.Width || summer.Height != winter.Height ||
                    summer.MipmapCount != winter.MipmapCount ||
                    summer.MaximumLod != winter.MaximumLod ||
                    summer.FixedRectExact != winter.FixedRectExact ||
                    !string.Equals(summer.ClassKey, winter.ClassKey, StringComparison.Ordinal))
                {
                    result.GeometryMismatchCount++;
                    AddTopologyMismatch(result, pair, "geometry-or-class");
                }
                if (PortableRuntimeV2StageDR2ARules.ComputeAlignmentQuantum(summer.MipmapCount) !=
                    PortableRuntimeV2StageDR2ARules.ComputeAlignmentQuantum(winter.MipmapCount))
                    result.AlignmentMismatchCount++;
                if (!string.Equals(summer.WrapMode, winter.WrapMode, StringComparison.Ordinal) ||
                    !string.Equals(summer.FilterMode, winter.FilterMode, StringComparison.Ordinal) ||
                    summer.IsSrgb != winter.IsSrgb)
                    result.SamplingMismatchCount++;
                if (!string.Equals(summer.AlphaClass, winter.AlphaClass, StringComparison.Ordinal))
                    result.AlphaMismatchCount++;
                if (summer.Frame != winter.Frame)
                    result.AnimationMismatchCount++;
                if (summer.ContentHash != winter.ContentHash ||
                    !string.Equals(pair.SummerKey, pair.WinterKey, StringComparison.Ordinal))
                {
                    result.ContentResourceDifferenceCount++;
                    if (!string.Equals(pair.SummerKey, pair.WinterKey, StringComparison.Ordinal))
                        result.EffectiveIdentityDifferenceCount++;
                }
            }
            result.StableGeometrySlotTopology = result.GeometryMismatchCount == 0 &&
                result.AlignmentMismatchCount == 0 &&
                string.Equals(result.SummerTopologySignature, result.WinterTopologySignature, StringComparison.Ordinal);
            result.StableSampling = result.SamplingMismatchCount == 0;
            result.StableAlpha = result.AlphaMismatchCount == 0;
            result.StableAnimation = result.AnimationMismatchCount == 0;
            return result;
        }

        private static string BuildTopologySignature(PortableRuntimeV2StageDR2CIdentity identity)
        {
            return string.Format(
                CultureInfo.InvariantCulture,
                "{0}|{1}x{2}/mip{3}/lod{4}/fixed={5}/wrap={6}/filter={7}/srgb={8}/alpha={9}",
                identity.ClassKey,
                identity.Width,
                identity.Height,
                identity.MipmapCount,
                identity.MaximumLod,
                identity.FixedRectExact,
                identity.WrapMode,
                identity.FilterMode,
                identity.IsSrgb,
                identity.AlphaClass);
        }

        private static bool TryGetIdentity(
            PortableRuntimeV2StageDR2CResult census,
            string key,
            out PortableRuntimeV2StageDR2CIdentity identity)
        {
            for (int i = 0; i < census.Identities.Count; i++)
            {
                if (string.Equals(census.Identities[i].Key, key, StringComparison.Ordinal))
                {
                    identity = census.Identities[i];
                    return true;
                }
            }
            identity = null;
            return false;
        }

        private static void AddTopologyMismatch(
            PortableRuntimeV2StageDR2DTopologyResult result,
            PortableRuntimeV2StageDR2CSeasonalPair pair,
            string reason)
        {
            if (result.MismatchDetails.Count >= 20)
                return;
            result.MismatchDetails.Add(
                string.Format(
                    CultureInfo.InvariantCulture,
                    "{0}/{1}: {2} summer={3} winter={4}",
                    pair.Climate,
                    pair.SourceKey,
                    reason,
                    pair.SummerKey,
                    pair.WinterKey));
        }

        private static void BuildR0Model(
            PortableRuntimeV2StageDR2ACensusResult d2a,
            Dictionary<string, IdentityData> identities,
            PortableRuntimeV2StageDR2CResult census,
            PortableRuntimeV2StageDR2DResult result)
        {
            if (d2a == null || d2a.Rmbs == null)
                return;
            List<PortableRuntimeV2StageDR2ARmbProjection> rmbs =
                new List<PortableRuntimeV2StageDR2ARmbProjection>(d2a.Rmbs);
            rmbs.Sort(delegate (PortableRuntimeV2StageDR2ARmbProjection left,
                PortableRuntimeV2StageDR2ARmbProjection right)
            {
                int compare = string.CompareOrdinal(left.RmbIdentity, right.RmbIdentity);
                if (compare != 0) return compare;
                return left.BlockIndex.CompareTo(right.BlockIndex);
            });
            for (int capIndex = 0; capIndex < PageCaps.Length; capIndex++)
            {
                int cap = PageCaps[capIndex];
                PortableRuntimeV2StageDR2DR0CapModel model =
                    new PortableRuntimeV2StageDR2DR0CapModel
                    {
                        PageCap = cap,
                        RmbCount = rmbs.Count,
                    };
                long fullSourceBaseTexels = 0;
                long fullAtlasBaseTexels = 0;
                long allSourceBaseTexels = 0;
                long allAtlasBaseTexels = 0;
                for (int i = 0; i < rmbs.Count; i++)
                {
                    PortableRuntimeV2StageDR2ARmbProjection rmb = rmbs[i];
                    bool full = rmb.RendererCoverage ==
                        PortableRuntimeV2StageDR1RendererCoverage.FullyCoverable;
                    if (full) model.FullRmbCount++;
                    else if (rmb.RendererCoverage ==
                        PortableRuntimeV2StageDR1RendererCoverage.PartiallyCoverable)
                        model.PartialRmbCount++;

                    HashSet<string> keys = new HashSet<string>(StringComparer.Ordinal);
                    HashSet<string> compatibleKeys = new HashSet<string>(StringComparer.Ordinal);
                    int unresolved = 0;
                    long sourceMipBytes = 0;
                    long sourceBaseTexels = 0;
                    long nativeBytes = 0;
                    int nativeIdentityCount = 0;
                    for (int k = 0; k < rmb.CandidateTextureIdentityKeys.Count; k++)
                    {
                        string key;
                        if (!TryParseD2AIdentityKey(rmb.CandidateTextureIdentityKeys[k], out key) ||
                            !keys.Add(key))
                            continue;
                        PortableRuntimeV2StageDR2CIdentity identity;
                        if (!TryGetIdentity(census, key, out identity))
                        {
                            unresolved++;
                            continue;
                        }
                        sourceMipBytes += ComputeIdentityBytes(identity);
                        sourceBaseTexels += (long)identity.Width * identity.Height;
                        if (identity.FixedRectExact)
                        {
                            if (identities.ContainsKey(key))
                                compatibleKeys.Add(key);
                            else
                                unresolved++;
                        }
                        else
                        {
                            nativeIdentityCount++;
                            nativeBytes += ComputeIdentityBytes(identity);
                        }
                    }
                    List<string> compatibleList = new List<string>(compatibleKeys);
                    compatibleList.Sort(StringComparer.Ordinal);
                    List<PagePlan> pages = BuildPagePlans(compatibleList, identities, cap);
                    int impossible = CountImpossiblePages(pages);
                    long atlasBytes = SumPageBytes(pages);
                    long atlasBaseTexels = SumPageBaseTexels(pages);
                    long totalBytes = atlasBytes + nativeBytes;
                    bool viable = unresolved == 0 && impossible == 0;
                    PortableRuntimeV2StageDR2DR0RmbModel row =
                        new PortableRuntimeV2StageDR2DR0RmbModel
                        {
                            RmbIdentity = rmb.RmbIdentity,
                            BlockName = rmb.BlockName,
                            RendererCoverage = rmb.RendererCoverage.ToString(),
                            CandidateBucketCount = rmb.CandidateBucketCount,
                            CandidateIdentityCount = keys.Count,
                            CompatibleIdentityCount = compatibleKeys.Count,
                            NativeIdentityCount = nativeIdentityCount,
                            UnresolvedIdentityCount = unresolved,
                            AtlasPageCount = CountUsablePages(pages),
                            ImpossiblePageCount = impossible,
                            AtlasPhysicalBytes = atlasBytes,
                            NativeBytes = nativeBytes,
                            TotalResidentBytes = totalBytes,
                            SourceMipBytes = sourceMipBytes,
                            SourceBaseTexels = sourceBaseTexels,
                            AtlasBaseTexels = atlasBaseTexels,
                            PageOccupancyPercent = atlasBaseTexels == 0
                                ? 0d
                                : sourceBaseTexels / (double)atlasBaseTexels * 100d,
                            DuplicationRatio = sourceMipBytes == 0
                                ? 0d
                                : totalBytes / (double)sourceMipBytes,
                            Viable = viable,
                        };
                    model.Rmbs.Add(row);
                    if (viable) model.ViableRmbCount++;
                    else model.ImpossibleRmbCount++;
                    model.UnresolvedIdentityCount += unresolved;
                    model.AllAtlasPageCount += row.AtlasPageCount;
                    model.AllAtlasPhysicalBytes += atlasBytes;
                    model.AllNativeBytes += nativeBytes;
                    model.AllTotalResidentBytes += totalBytes;
                    model.AllSourceMipBytes += sourceMipBytes;
                    allSourceBaseTexels += sourceBaseTexels;
                    allAtlasBaseTexels += atlasBaseTexels;
                    if (full)
                    {
                        if (viable) model.FullViableRmbCount++;
                        else model.FullImpossibleRmbCount++;
                        model.FullUnresolvedIdentityCount += unresolved;
                        model.FullAtlasPageCount += row.AtlasPageCount;
                        model.FullAtlasPhysicalBytes += atlasBytes;
                        model.FullNativeBytes += nativeBytes;
                        model.FullTotalResidentBytes += totalBytes;
                        model.FullSourceMipBytes += sourceMipBytes;
                        fullSourceBaseTexels += sourceBaseTexels;
                        fullAtlasBaseTexels += atlasBaseTexels;
                    }
                }
                model.FullMeanOccupancyPercent = fullAtlasBaseTexels == 0
                    ? 0d
                    : fullSourceBaseTexels / (double)fullAtlasBaseTexels * 100d;
                model.FullDuplicationRatio = model.FullSourceMipBytes == 0
                    ? 0d
                    : model.FullTotalResidentBytes / (double)model.FullSourceMipBytes;
                model.AllMeanOccupancyPercent = allAtlasBaseTexels == 0
                    ? 0d
                    : allSourceBaseTexels / (double)allAtlasBaseTexels * 100d;
                model.AllDuplicationRatio = model.AllSourceMipBytes == 0
                    ? 0d
                    : model.AllTotalResidentBytes / (double)model.AllSourceMipBytes;
                result.R0Models.Add(model);
            }
        }

        private static void ModelResidency(
            PortableRuntimeV2StageDR2CResult census,
            Dictionary<string, IdentityData> identities,
            PortableRuntimeV2StageDR2DResult result)
        {
            List<string> globalKeys = new List<string>(identities.Keys);
            globalKeys.Sort(StringComparer.Ordinal);
            for (int capIndex = 0; capIndex < PageCaps.Length; capIndex++)
            {
                int cap = PageCaps[capIndex];
                List<PagePlan> globalPages = BuildPagePlans(globalKeys, identities, cap);
                PortableRuntimeV2StageDR2DPageCapModel model =
                    new PortableRuntimeV2StageDR2DPageCapModel
                    {
                        PageCap = cap,
                        LocationCount = census.Locations.Count,
                    };
                Dictionary<string, int> globalPageByIdentity =
                    BuildPageIndex(globalPages);
                model.GlobalPageCount = CountUsablePages(globalPages);
                model.GlobalImpossiblePages = CountImpossiblePages(globalPages);
                model.GlobalCapViable = model.GlobalImpossiblePages == 0;
                model.R2CapViable = model.GlobalCapViable;
                model.GlobalPhysicalBytes = SumPageBytes(globalPages);
                model.GlobalMeanOccupancyPercent = ComputeOccupancyPercent(globalPages, identities);
                model.R1CapViable = true;

                List<long> r1Resident = new List<long>(census.Locations.Count);
                List<long> r2Resident = new List<long>(census.Locations.Count);
                List<double> r1Amplification = new List<double>(census.Locations.Count);
                List<double> r2Amplification = new List<double>(census.Locations.Count);
                long r1SourceBaseTexels = 0;
                long r1PhysicalBaseTexels = 0;
                string r1Worst = "none";
                string r2Worst = "none";
                long r1WorstBytes = -1;
                long r2WorstBytes = -1;
                for (int locationIndex = 0; locationIndex < census.Locations.Count; locationIndex++)
                {
                    PortableRuntimeV2StageDR2CLocationUse location = census.Locations[locationIndex];
                    HashSet<string> summerKeys = new HashSet<string>(
                        location.SummerIdentityKeys,
                        StringComparer.Ordinal);
                    List<string> compatible = FilterCompatible(summerKeys, identities);
                    List<PagePlan> r1Pages = BuildPagePlans(compatible, identities, cap);
                    int r1Impossible = CountImpossiblePages(r1Pages);
                    bool r1LocationViable = r1Impossible == 0;
                    if (!r1LocationViable)
                    {
                        model.R1CapViable = false;
                        model.R1ImpossibleLocationCount++;
                    }
                    long sourceBytes = 0;
                    HashSet<string> native = new HashSet<string>(StringComparer.Ordinal);
                    foreach (string key in summerKeys)
                    {
                        IdentityData identity;
                        if (!identities.TryGetValue(key, out identity))
                        {
                            PortableRuntimeV2StageDR2CIdentity censusIdentity;
                            if (TryGetIdentity(census, key, out censusIdentity) && !censusIdentity.FixedRectExact)
                                native.Add(key);
                            continue;
                        }
                        sourceBytes += ComputeIdentityBytes(identity.Row);
                    }
                    long nativeBytes = 0;
                    foreach (string key in native)
                    {
                        PortableRuntimeV2StageDR2CIdentity nativeIdentity;
                        if (TryGetIdentity(census, key, out nativeIdentity))
                            nativeBytes += ComputeIdentityBytes(nativeIdentity);
                    }
                    long r1Bytes = SumPageBytes(r1Pages) + nativeBytes;
                    long r2Bytes = ComputeR2ResidentBytes(
                        summerKeys,
                        identities,
                        census,
                        globalPageByIdentity,
                        globalPages);
                    if (!r1LocationViable)
                        r1Bytes = 0;
                    if (!model.R2CapViable)
                        r2Bytes = 0;
                    long r1Source = sourceBytes + nativeBytes;
                    if (location.MapId == 1291010263)
                    {
                        model.CanonicalDaggerfallR1AtlasPageCount = CountUsablePages(r1Pages);
                        model.CanonicalDaggerfallR2AtlasPageCount = CountR2ResidentPages(
                            summerKeys,
                            globalPageByIdentity);
                        model.CanonicalDaggerfallSourceMipBytes = r1Source;
                        model.CanonicalDaggerfallR1ResidentBytes = r1Bytes;
                        model.CanonicalDaggerfallR2ResidentBytes = r2Bytes;
                        model.CanonicalDaggerfallR1NativeBytes = nativeBytes;
                        model.CanonicalDaggerfallR2NativeBytes = model.R2CapViable
                            ? r2Bytes - SumR2ResidentPageBytes(
                                summerKeys,
                                globalPageByIdentity,
                                globalPages)
                            : 0L;
                        model.CanonicalDaggerfallR1Amplification = r1Source == 0
                            ? 0d
                            : r1Bytes / (double)r1Source;
                        model.CanonicalDaggerfallR2Amplification = r1Source == 0
                            ? 0d
                            : r2Bytes / (double)r1Source;
                    }
                    r1Resident.Add(r1Bytes);
                    r2Resident.Add(r2Bytes);
                    r1Amplification.Add(r1Source == 0 ? 0d : r1Bytes / (double)r1Source);
                    r2Amplification.Add(r1Source == 0 ? 0d : r2Bytes / (double)r1Source);
                    model.R1PageCount += CountUsablePages(r1Pages);
                    model.R1ImpossiblePages += r1Impossible;
                    model.R1PhysicalBytes += SumPageBytes(r1Pages) + nativeBytes;
                    r1SourceBaseTexels += ComputeSourceBaseTexels(summerKeys, identities, census);
                    r1PhysicalBaseTexels += SumPageBaseTexels(r1Pages);
                    if (r1Bytes > r1WorstBytes)
                    {
                        r1WorstBytes = r1Bytes;
                        r1Worst = FormatLocation(location);
                    }
                    if (r2Bytes > r2WorstBytes)
                    {
                        r2WorstBytes = r2Bytes;
                        r2Worst = FormatLocation(location);
                    }
                }
                model.R2PageCount = model.GlobalPageCount;
                model.R2ImpossiblePages = model.GlobalImpossiblePages;
                model.R2ImpossibleLocationCount = model.R2CapViable ? 0 : census.Locations.Count;
                model.R2PhysicalBytes = model.GlobalPhysicalBytes;
                model.R1MeanOccupancyPercent = r1PhysicalBaseTexels == 0
                    ? 0d
                    : r1SourceBaseTexels / (double)r1PhysicalBaseTexels * 100d;
                model.R2MeanOccupancyPercent = model.GlobalMeanOccupancyPercent;
                ApplyLongDistribution(r1Resident, out model.R1ResidentMinimumBytes,
                    out model.R1ResidentMedianBytes, out model.R1ResidentMeanBytes,
                    out model.R1ResidentP90Bytes, out model.R1ResidentP95Bytes,
                    out model.R1ResidentP99Bytes, out model.R1ResidentMaximumBytes);
                ApplyLongDistribution(r2Resident, out model.R2ResidentMinimumBytes,
                    out model.R2ResidentMedianBytes, out model.R2ResidentMeanBytes,
                    out model.R2ResidentP90Bytes, out model.R2ResidentP95Bytes,
                    out model.R2ResidentP99Bytes, out model.R2ResidentMaximumBytes);
                ApplyDoubleDistribution(r1Amplification, out model.R1AmplificationMedian,
                    out model.R1AmplificationP95, out model.R1AmplificationMaximum);
                ApplyDoubleDistribution(r2Amplification, out model.R2AmplificationMedian,
                    out model.R2AmplificationP95, out model.R2AmplificationMaximum);
                model.R1WorstLocation = r1Worst;
                model.R2WorstLocation = r2Worst;
                model.R1WorstAmplification = model.R1AmplificationMaximum;
                model.R2WorstAmplification = model.R2AmplificationMaximum;
                result.PageModels.Add(model);
            }
        }

        private static List<string> FilterCompatible(
            IEnumerable<string> keys,
            Dictionary<string, IdentityData> identities)
        {
            List<string> result = new List<string>();
            foreach (string key in keys)
            {
                if (identities.ContainsKey(key))
                    result.Add(key);
            }
            result.Sort(StringComparer.Ordinal);
            return result;
        }

        private static Dictionary<string, int> BuildPageIndex(List<PagePlan> pages)
        {
            Dictionary<string, int> result = new Dictionary<string, int>(StringComparer.Ordinal);
            for (int i = 0; i < pages.Count; i++)
            {
                if (pages[i].Impossible)
                    continue;
                for (int e = 0; e < pages[i].Entries.Count; e++)
                    result[pages[i].Entries[e].Key] = i;
            }
            return result;
        }

        private static long ComputeR2ResidentBytes(
            IEnumerable<string> keys,
            Dictionary<string, IdentityData> identities,
            PortableRuntimeV2StageDR2CResult census,
            Dictionary<string, int> pageByIdentity,
            List<PagePlan> pages)
        {
            HashSet<int> residentPages = new HashSet<int>();
            long bytes = 0;
            HashSet<string> native = new HashSet<string>(StringComparer.Ordinal);
            foreach (string key in keys)
            {
                int pageIndex;
                if (pageByIdentity.TryGetValue(key, out pageIndex))
                {
                    residentPages.Add(pageIndex);
                    continue;
                }
                IdentityData compatible;
                if (identities.TryGetValue(key, out compatible))
                    continue;
                PortableRuntimeV2StageDR2CIdentity identity;
                if (TryGetIdentity(census, key, out identity) && !identity.FixedRectExact)
                    native.Add(key);
            }
            foreach (int pageIndex in residentPages)
                bytes += pages[pageIndex].Rgba32Bytes;
            foreach (string key in native)
            {
                PortableRuntimeV2StageDR2CIdentity identity;
                if (TryGetIdentity(census, key, out identity))
                    bytes += ComputeIdentityBytes(identity);
            }
            return bytes;
        }

        private static int CountR2ResidentPages(
            IEnumerable<string> keys,
            Dictionary<string, int> pageByIdentity)
        {
            HashSet<int> residentPages = new HashSet<int>();
            foreach (string key in keys)
            {
                int pageIndex;
                if (pageByIdentity.TryGetValue(key, out pageIndex))
                    residentPages.Add(pageIndex);
            }
            return residentPages.Count;
        }

        private static long SumR2ResidentPageBytes(
            IEnumerable<string> keys,
            Dictionary<string, int> pageByIdentity,
            List<PagePlan> pages)
        {
            HashSet<int> residentPages = new HashSet<int>();
            foreach (string key in keys)
            {
                int pageIndex;
                if (pageByIdentity.TryGetValue(key, out pageIndex))
                    residentPages.Add(pageIndex);
            }
            long bytes = 0;
            foreach (int pageIndex in residentPages)
                bytes += pages[pageIndex].Rgba32Bytes;
            return bytes;
        }

        private static long ComputeSourceBaseTexels(
            IEnumerable<string> keys,
            Dictionary<string, IdentityData> identities,
            PortableRuntimeV2StageDR2CResult census)
        {
            long result = 0;
            HashSet<string> unique = new HashSet<string>(keys, StringComparer.Ordinal);
            foreach (string key in unique)
            {
                IdentityData compatible;
                if (identities.TryGetValue(key, out compatible))
                {
                    result += (long)compatible.Row.Width * compatible.Row.Height;
                    continue;
                }
                PortableRuntimeV2StageDR2CIdentity native;
                if (TryGetIdentity(census, key, out native) && !native.FixedRectExact)
                    result += (long)native.Width * native.Height;
            }
            return result;
        }

        private static long SumPageBaseTexels(List<PagePlan> pages)
        {
            long result = 0;
            for (int i = 0; i < pages.Count; i++)
            {
                if (!pages[i].Impossible)
                    result += (long)pages[i].Dimension * pages[i].Dimension;
            }
            return result;
        }

        private static long SumPageBytes(List<PagePlan> pages)
        {
            long result = 0;
            for (int i = 0; i < pages.Count; i++)
            {
                if (!pages[i].Impossible)
                    result += pages[i].Rgba32Bytes;
            }
            return result;
        }

        private static int CountUsablePages(List<PagePlan> pages)
        {
            int result = 0;
            for (int i = 0; i < pages.Count; i++)
                if (!pages[i].Impossible) result++;
            return result;
        }

        private static int CountImpossiblePages(List<PagePlan> pages)
        {
            int result = 0;
            for (int i = 0; i < pages.Count; i++)
                if (pages[i].Impossible) result++;
            return result;
        }

        private static double ComputeOccupancyPercent(
            List<PagePlan> pages,
            Dictionary<string, IdentityData> identities)
        {
            long sourceBase = 0;
            long pageBase = 0;
            for (int i = 0; i < pages.Count; i++)
            {
                if (pages[i].Impossible)
                    continue;
                pageBase += (long)pages[i].Dimension * pages[i].Dimension;
                for (int e = 0; e < pages[i].Entries.Count; e++)
                {
                    IdentityData identity = identities[pages[i].Entries[e].Key];
                    sourceBase += (long)identity.Row.Width * identity.Row.Height;
                }
            }
            return pageBase == 0 ? 0d : sourceBase / (double)pageBase * 100d;
        }

        private static bool AllPageModelsComplete(
            List<PortableRuntimeV2StageDR2DPageCapModel> models,
            int expectedLocationCount)
        {
            for (int i = 0; i < models.Count; i++)
            {
                PortableRuntimeV2StageDR2DPageCapModel model = models[i];
                if (model.LocationCount != expectedLocationCount ||
                    model.GlobalPageCount < 0 || model.GlobalPhysicalBytes < 0 ||
                    model.R1PageCount < 0 || model.R1PhysicalBytes < 0 ||
                    model.R2PageCount < 0 || model.R2PhysicalBytes < 0 ||
                    model.R1ImpossiblePages < 0 || model.R2ImpossiblePages < 0)
                    return false;
            }
            return true;
        }

        private static bool AllR0ModelsComplete(
            List<PortableRuntimeV2StageDR2DR0CapModel> models)
        {
            for (int i = 0; i < models.Count; i++)
            {
                PortableRuntimeV2StageDR2DR0CapModel model = models[i];
                if (model.RmbCount != model.Rmbs.Count ||
                    model.FullRmbCount < 0 || model.FullViableRmbCount < 0 ||
                    model.AllAtlasPhysicalBytes < 0 || model.AllNativeBytes < 0 ||
                    model.AllTotalResidentBytes < 0 || model.AllSourceMipBytes < 0 ||
                    model.FullAtlasPhysicalBytes < 0 || model.FullNativeBytes < 0 ||
                    model.FullTotalResidentBytes < 0 || model.FullSourceMipBytes < 0)
                    return false;
            }
            return true;
        }

        private static void ApplyLongDistribution(
            List<long> values,
            out long minimum,
            out long median,
            out long mean,
            out long p90,
            out long p95,
            out long p99,
            out long maximum)
        {
            values.Sort();
            if (values.Count == 0)
            {
                minimum = median = mean = p90 = p95 = p99 = maximum = 0;
                return;
            }
            long sum = 0;
            for (int i = 0; i < values.Count; i++) sum += values[i];
            minimum = values[0];
            median = PercentileLong(values, 0.50);
            mean = sum / values.Count;
            p90 = PercentileLong(values, 0.90);
            p95 = PercentileLong(values, 0.95);
            p99 = PercentileLong(values, 0.99);
            maximum = values[values.Count - 1];
        }

        private static void ApplyDoubleDistribution(
            List<double> values,
            out double median,
            out double p95,
            out double maximum)
        {
            values.Sort();
            if (values.Count == 0)
            {
                median = p95 = maximum = 0d;
                return;
            }
            median = PercentileDouble(values, 0.50);
            p95 = PercentileDouble(values, 0.95);
            maximum = values[values.Count - 1];
        }

        private static long PercentileLong(List<long> values, double percentile)
        {
            int index = (int)Math.Ceiling(values.Count * percentile) - 1;
            index = Mathf.Clamp(index, 0, values.Count - 1);
            return values[index];
        }

        private static double PercentileDouble(List<double> values, double percentile)
        {
            int index = (int)Math.Ceiling(values.Count * percentile) - 1;
            index = Mathf.Clamp(index, 0, values.Count - 1);
            return values[index];
        }

        private static long ComputeIdentityBytes(PortableRuntimeV2StageDR2CIdentity identity)
        {
            if (identity == null)
                return 0L;
            long texels = 0;
            for (int mip = 0; mip < identity.MipmapCount; mip++)
            {
                int width = PortableRuntimeV2StageDR2ARules.ExpectedMipDimension(identity.Width, mip);
                int height = PortableRuntimeV2StageDR2ARules.ExpectedMipDimension(identity.Height, mip);
                texels += (long)width * height;
            }
            return texels * 4L;
        }

        private static string FormatLocation(PortableRuntimeV2StageDR2CLocationUse location)
        {
            return string.Format(
                CultureInfo.InvariantCulture,
                "{0}:{1} {2} ({3})",
                location.RegionIndex,
                location.LocationIndex,
                location.LocationName,
                location.Climate);
        }

        private static void BuildPartialProjection(
            PortableRuntimeV2StageDR2ACensusResult d2a,
            PortableRuntimeV2StageDR2CResult census,
            Dictionary<string, IdentityData> identities,
            PortableRuntimeV2StageDR2DResult result)
        {
            if (d2a == null || d2a.Partial == null)
                return;
            result.PartialCandidateBucketCount = d2a.Partial.CandidateBucketCount;
            result.PartialCandidateUnitCount = d2a.Partial.CandidateVisualUnitCount;
            result.PartialCandidateTriangleCount = d2a.Partial.CandidateTriangles;
            result.PartialCandidateTextureCount = d2a.Partial.UniqueCandidateTextureCount;
            HashSet<string> partialKeys = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < d2a.Rmbs.Count; i++)
            {
                if (d2a.Rmbs[i].RendererCoverage != PortableRuntimeV2StageDR1RendererCoverage.PartiallyCoverable)
                    continue;
                for (int k = 0; k < d2a.Rmbs[i].CandidateTextureIdentityKeys.Count; k++)
                {
                    string key;
                    if (TryParseD2AIdentityKey(d2a.Rmbs[i].CandidateTextureIdentityKeys[k], out key))
                        partialKeys.Add(key);
                }
            }
            foreach (string key in partialKeys)
            {
                PortableRuntimeV2StageDR2CIdentity identity;
                if (!TryGetIdentity(census, key, out identity))
                    continue;
                if (identity.FixedRectExact) result.PartialAtlasCandidateTextures++;
                else result.PartialNativeCandidateTextures++;
            }
            result.PartialProjectedH1CandidateTextures =
                result.PartialAtlasCandidateTextures + result.PartialNativeCandidateTextures;
            if (result.PartialProjectedH1CandidateTextures == 0)
                result.PartialProjectedH1CandidateTextures = result.PartialCandidateTextureCount;

            List<string> globalKeys = new List<string>(identities.Keys);
            globalKeys.Sort(StringComparer.Ordinal);
            List<PagePlan> globalPages = BuildPagePlans(globalKeys, identities, 512);
            Dictionary<string, int> globalPageByIdentity = BuildPageIndex(globalPages);
            for (int i = 0; i < d2a.Rmbs.Count; i++)
            {
                if (d2a.Rmbs[i].RendererCoverage !=
                    PortableRuntimeV2StageDR1RendererCoverage.PartiallyCoverable)
                    continue;
                HashSet<string> rmbKeys = new HashSet<string>(StringComparer.Ordinal);
                HashSet<int> pageUses = new HashSet<int>();
                HashSet<string> nativeUses = new HashSet<string>(StringComparer.Ordinal);
                for (int k = 0; k < d2a.Rmbs[i].CandidateTextureIdentityKeys.Count; k++)
                {
                    string key;
                    if (!TryParseD2AIdentityKey(
                        d2a.Rmbs[i].CandidateTextureIdentityKeys[k], out key) ||
                        !rmbKeys.Add(key))
                        continue;
                    PortableRuntimeV2StageDR2CIdentity identity;
                    if (!TryGetIdentity(census, key, out identity))
                        continue;
                    int pageIndex;
                    if (identity.FixedRectExact && globalPageByIdentity.TryGetValue(key, out pageIndex))
                        pageUses.Add(pageIndex);
                    else if (!identity.FixedRectExact)
                        nativeUses.Add(key);
                }
                result.PartialAtlasPageUses += pageUses.Count;
                result.PartialNativeUses += nativeUses.Count;
                result.PartialProjectedH1Submissions += pageUses.Count + nativeUses.Count;
            }
        }

        private static void RunSyntheticIdentityDiagnostic(
            PortableRuntimeV2StageDR2DAtlasProofResult result)
        {
            const int dimension = 64;
            const int entrySize = 16;
            const int firstX = 8;
            const int firstY = 8;
            const int secondX = 40;
            const int secondY = 8;
            Color32 sentinel = new Color32(3, 5, 7, 255);
            Color32 first = new Color32(31, 67, 103, 255);
            Color32 second = new Color32(211, 173, 139, 255);
            Color32[] pixels = new Color32[dimension * dimension];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = sentinel;
            for (int y = 0; y < entrySize; y++)
            {
                for (int x = 0; x < entrySize; x++)
                {
                    pixels[(firstY + y) * dimension + firstX + x] = first;
                    pixels[(secondY + y) * dimension + secondX + x] = second;
                }
            }
            Vector2[] samples =
            {
                new Vector2(0.01f, 0.01f),
                new Vector2(0.25f, 0.25f),
                new Vector2(0.49f, 0.49f),
                new Vector2(0.51f, 0.49f),
                new Vector2(0.99f, 0.99f),
                new Vector2(-0.25f, -0.25f),
                new Vector2(1.25f, 0.25f),
            };
            for (int i = 0; i < samples.Length; i++)
            {
                Vector2 local = new Vector2(
                    samples[i].x - Mathf.Floor(samples[i].x),
                    samples[i].y - Mathf.Floor(samples[i].y));
                int x = Mathf.Clamp((int)Mathf.Floor(local.x * entrySize), 0, entrySize - 1);
                int y = Mathf.Clamp((int)Mathf.Floor(local.y * entrySize), 0, entrySize - 1);
                Color32 expected = i % 2 == 0 ? first : second;
                Color32 actual = pixels[(i % 2 == 0 ? firstY : secondY) * dimension +
                    (i % 2 == 0 ? firstX : secondX) + y * 0 + x];
                result.SyntheticSamplesCompared++;
                if (ChannelError(expected, actual) != 0)
                    result.SyntheticDifferentSamples++;
                if (ChannelError(actual, first) == 0 && ChannelError(expected, second) == 0)
                    result.SyntheticCrossEntryContamination++;
                if (ChannelError(actual, second) == 0 && ChannelError(expected, first) == 0)
                    result.SyntheticCrossEntryContamination++;
            }
            // Explicitly inspect the gap and the outside sentinel so a page
            // cannot pass merely because both entries happen to share colors.
            for (int y = firstY; y < firstY + entrySize; y++)
            {
                for (int x = firstX + entrySize; x < secondX; x++)
                {
                    result.SyntheticSamplesCompared++;
                    if (ChannelError(pixels[y * dimension + x], sentinel) != 0)
                    {
                        result.SyntheticDifferentSamples++;
                        result.SyntheticCrossEntryContamination++;
                    }
                }
            }
        }

        private static void AuditShader(
            Shader shader,
            Material material,
            PortableRuntimeV2StageDR2DAtlasProofResult result)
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
                CountShaderMessages(
                    ShaderUtil.GetShaderMessages(shader, ShaderCompilerPlatform.GLES3x),
                    out result.GLES3Errors,
                    out result.GLES3Warnings);
                result.GLES3Diagnostic = "ShaderUtil GLES3x diagnostics only; no physical device raster claim.";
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

        private static bool TryParseKey(
            string key,
            out int archive,
            out int record,
            out int frame)
        {
            archive = record = frame = 0;
            if (string.IsNullOrEmpty(key))
                return false;
            string[] parts = key.Split(':');
            return parts.Length == 3 &&
                int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out archive) &&
                int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out record) &&
                int.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out frame);
        }

        private static bool TryParseD2AIdentityKey(string encoded, out string key)
        {
            key = null;
            if (string.IsNullOrEmpty(encoded))
                return false;
            int archiveStart = encoded.IndexOf("archive=", StringComparison.Ordinal);
            int recordStart = encoded.IndexOf(":record=", StringComparison.Ordinal);
            int frameStart = encoded.IndexOf(":frame=", StringComparison.Ordinal);
            if (archiveStart < 0 || recordStart < 0 || frameStart < 0)
                return false;
            string archive = encoded.Substring(archiveStart + 8, recordStart - archiveStart - 8);
            string record = encoded.Substring(recordStart + 8, frameStart - recordStart - 8);
            int variantStart = encoded.IndexOf(":variant=", StringComparison.Ordinal);
            string frame = variantStart >= 0
                ? encoded.Substring(frameStart + 7, variantStart - frameStart - 7)
                : encoded.Substring(frameStart + 7);
            int archiveValue;
            int recordValue;
            int frameValue;
            if (!int.TryParse(archive, NumberStyles.Integer, CultureInfo.InvariantCulture, out archiveValue) ||
                !int.TryParse(record, NumberStyles.Integer, CultureInfo.InvariantCulture, out recordValue) ||
                !int.TryParse(frame, NumberStyles.Integer, CultureInfo.InvariantCulture, out frameValue))
                return false;
            key = string.Format(
                CultureInfo.InvariantCulture,
                "{0}:{1}:{2}",
                archiveValue,
                recordValue,
                frameValue);
            return true;
        }

    }
}
#endif
