#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using DaggerfallWorkshop;
using UnityEditor;
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2.Editor
{
    [Serializable]
    public sealed class PortableRuntimeV2StageDR2ESlotBinding
    {
        public string IdentityKey;
        public bool IsAtlas;
        public int PageId = -1;
        public int SlotId = -1;
        public string TopologyId;
        public string ContentResourceId;
        public string ClassKey;
        public int Dimension;
        public int PhysicalMipmapCount;
        public int SourceWidth;
        public int SourceHeight;
        public int SourceMipmapCount;
        public int SourceMaximumLod;
        public int ContentX;
        public int ContentY;
        public int PaddedX;
        public int PaddedY;
        public int PaddedWidth;
        public int PaddedHeight;
    }

    [Serializable]
    public sealed class PortableRuntimeV2StageDR2EPageDistribution
    {
        public int Dimension;
        public int MipmapCount;
        public int Count;

        public string Format()
        {
            return string.Format(
                CultureInfo.InvariantCulture,
                "{0}x{0}/mip{1}={2}",
                Dimension,
                MipmapCount,
                Count);
        }
    }

    [Serializable]
    public sealed class PortableRuntimeV2StageDR2ERmbActual
    {
        public string RmbIdentity;
        public string BlockName;
        public int StockCandidateBucketCount;
        public int AtlasPageBindingCount;
        public int NativeBindingCount;
        public int TotalH1Submissions;
        public int UnresolvedIdentityCount;
        public List<int> AtlasPageIds = new List<int>();
        public List<string> NativeIdentityKeys = new List<string>();
    }

    [Serializable]
    public sealed class PortableRuntimeV2StageDR2EResult
    {
        public bool Executed;
        public bool Passed;
        public string Decision;
        public string Failure;
        public int PageCap;
        public int GlobalPageCount;
        public int GlobalImpossiblePageCount;
        public int CompatibleIdentityCount;
        public int AssignedCompatibleIdentityCount;
        public int MissingCompatibleIdentityCount;
        public int DuplicateCompatibleIdentityCount;
        public int NativeIdentityCount;
        public int NativeBindingOverlapCount;
        public bool AllPhysicalDimensionsWithinCap;
        public bool AllPhysicalMipCountsExact;
        public bool AllEntriesWithinPage;
        public bool AllMipCollisionSafe;
        public int PaddedPairChecks;
        public int PaddedCollisionCount;
        public int MultiEntryPageCount;
        public string PageTopologyHash;
        public string PageContentPlanHash;
        public List<PortableRuntimeV2StageDR2EPageDistribution> PageDistributions =
            new List<PortableRuntimeV2StageDR2EPageDistribution>();
        public List<PortableRuntimeV2StageDR2ESlotBinding> SlotBindings =
            new List<PortableRuntimeV2StageDR2ESlotBinding>();
        public List<string> PageTopologyIds = new List<string>();
        public List<string> PageContentResourceIds = new List<string>();
        public PortableRuntimeV2StageDR2DAtlasProofResult CompatibleProof;
        public PortableRuntimeV2StageDR2CNativeProofResult NativeProof;

        public int SeasonalPairCount;
        public int SeasonalTopologyStablePairCount;
        public int SeasonalTopologyChangingPairCount;
        public int SeasonalContentChangeCount;
        public int SeasonalContentOnlyChangeCount;
        public int SeasonalRepresentationMismatchCount;
        public int SeasonalPageMismatchCount;
        public int SeasonalSlotMismatchCount;
        public int SeasonalRectMismatchCount;
        public int SeasonalDimensionMismatchCount;
        public int SeasonalMipMismatchCount;
        public int SeasonalSamplingMismatchCount;
        public int SeasonalAlphaMismatchCount;
        public int SeasonalAnimationMismatchCount;

        public string CanonicalDaggerfallLocation;
        public int CanonicalDaggerfallCompatibleIdentityCount;
        public int CanonicalDaggerfallNativeIdentityCount;
        public int CanonicalDaggerfallAtlasPageCount;
        public List<int> CanonicalDaggerfallPageIds = new List<int>();
        public long CanonicalDaggerfallAtlasBytes;
        public long CanonicalDaggerfallNativeBytes;
        public long CanonicalDaggerfallResidentBytes;
        public long CanonicalDaggerfallSourceMipBytes;
        public double CanonicalDaggerfallAmplification;

        public int FullStockCandidateBuckets;
        public int FullAtlasSubmissions;
        public int FullNativeSubmissions;
        public int FullH1Submissions;
        public int FullReduction;
        public double FullReductionPercent;
        public int FullMinimumSubmissions;
        public int FullMedianSubmissions;
        public double FullMeanSubmissions;
        public int FullP90Submissions;
        public int FullP95Submissions;
        public int FullMaximumSubmissions;
        public string FullWorstRmb;
        public List<PortableRuntimeV2StageDR2ERmbActual> FullRmbs =
            new List<PortableRuntimeV2StageDR2ERmbActual>();

        public int WholeCityStockBuckets = 1192;
        public int WholeCityProjectedSubmissions;
        public int WholeCityReduction;
        public double WholeCityReductionPercent;

        public int PartialStockCandidateBuckets;
        public int PartialAtlasSubmissions;
        public int PartialNativeSubmissions;
        public int PartialH1Submissions;
        public int PartialSuppressionCredit;
        public int PartialMinimumSubmissions;
        public int PartialMedianSubmissions;
        public double PartialMeanSubmissions;
        public int PartialP90Submissions;
        public int PartialP95Submissions;
        public int PartialMaximumSubmissions;
        public string PartialWorstRmb;
        public List<PortableRuntimeV2StageDR2ERmbActual> PartialRmbs =
            new List<PortableRuntimeV2StageDR2ERmbActual>();

        public int ResidencyLocationCount;
        public long ResidencyMinimumBytes;
        public long ResidencyMedianBytes;
        public long ResidencyMeanBytes;
        public long ResidencyP90Bytes;
        public long ResidencyP95Bytes;
        public long ResidencyP99Bytes;
        public long ResidencyMaximumBytes;
        public double AmplificationMedian;
        public double AmplificationP95;
        public double AmplificationP99;
        public double AmplificationMaximum;
        public string WorstResidentLocation;
        public string WorstAmplificationLocation;

        public bool GatePhysicalPlan
        {
            get
            {
                return Executed && CompatibleProof != null && CompatibleProof.Passed &&
                    NativeProof != null && NativeProof.Passed &&
                    GlobalImpossiblePageCount == 0 &&
                    AssignedCompatibleIdentityCount == CompatibleIdentityCount &&
                    MissingCompatibleIdentityCount == 0 &&
                    DuplicateCompatibleIdentityCount == 0 &&
                    NativeBindingOverlapCount == 0 &&
                    AllPhysicalDimensionsWithinCap && AllPhysicalMipCountsExact &&
                    AllEntriesWithinPage && AllMipCollisionSafe;
            }
        }

        public bool GateSeasonalTopology
        {
            get
            {
                return SeasonalPairCount > 0 && SeasonalTopologyChangingPairCount == 0 &&
                    SeasonalRepresentationMismatchCount == 0 &&
                    SeasonalPageMismatchCount == 0 && SeasonalSlotMismatchCount == 0 &&
                    SeasonalRectMismatchCount == 0 && SeasonalDimensionMismatchCount == 0 &&
                    SeasonalMipMismatchCount == 0 && SeasonalSamplingMismatchCount == 0 &&
                    SeasonalAlphaMismatchCount == 0 && SeasonalAnimationMismatchCount == 0;
            }
        }

        public string FormatSummary()
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendFormat(
                CultureInfo.InvariantCulture,
                "Stage D-R2E selected R2 cap-{0}: executed={1} decision={2} passed={3} pages={4} impossible={5} compatible={6}/{7} native={8} pageHash={9} topologyHash={10}",
                PageCap,
                Executed,
                Decision,
                Passed,
                GlobalPageCount,
                GlobalImpossiblePageCount,
                AssignedCompatibleIdentityCount,
                CompatibleIdentityCount,
                NativeIdentityCount,
                PageContentPlanHash,
                PageTopologyHash);
            sb.AppendLine();
            sb.AppendFormat(
                CultureInfo.InvariantCulture,
                "physical: dimensions={0} mipCounts={1} entries={2} multiEntryPages={3} paddedChecks={4} collisions={5} proofSource={6}/{7} proofRaster={8}/{9} seams={10}/{11} terminal={12}/{13} gradients={14}/{15} crossEntry={16}",
                AllPhysicalDimensionsWithinCap,
                AllPhysicalMipCountsExact,
                AssignedCompatibleIdentityCount,
                MultiEntryPageCount,
                PaddedPairChecks,
                PaddedCollisionCount,
                CompatibleProof == null ? 0L : CompatibleProof.SourceMipTexelsCompared,
                CompatibleProof == null ? -1L : CompatibleProof.SourceMipDifferentTexels,
                CompatibleProof == null ? 0L : CompatibleProof.RasterPixelsCompared,
                CompatibleProof == null ? -1L : CompatibleProof.RasterDifferentPixels,
                CompatibleProof == null ? 0L : CompatibleProof.BoundaryPixelsCompared,
                CompatibleProof == null ? -1L : CompatibleProof.BoundaryDifferentPixels,
                CompatibleProof == null ? 0L : CompatibleProof.TerminalPixelsCompared,
                CompatibleProof == null ? -1L : CompatibleProof.TerminalDifferentPixels,
                CompatibleProof == null ? 0L : CompatibleProof.GradientPixelsCompared,
                CompatibleProof == null ? -1L : CompatibleProof.GradientDifferentPixels,
                CompatibleProof == null ? -1L : CompatibleProof.SyntheticCrossEntryContamination);
            sb.AppendLine();
            sb.AppendFormat(
                CultureInfo.InvariantCulture,
                "seasonal: pairs={0} stable={1} changing={2} contentChanges={3} contentOnly={4} representation={5} page={6} slot={7} rect={8} dims={9} mip={10} sampling={11} alpha={12} animation={13}",
                SeasonalPairCount,
                SeasonalTopologyStablePairCount,
                SeasonalTopologyChangingPairCount,
                SeasonalContentChangeCount,
                SeasonalContentOnlyChangeCount,
                SeasonalRepresentationMismatchCount,
                SeasonalPageMismatchCount,
                SeasonalSlotMismatchCount,
                SeasonalRectMismatchCount,
                SeasonalDimensionMismatchCount,
                SeasonalMipMismatchCount,
                SeasonalSamplingMismatchCount,
                SeasonalAlphaMismatchCount,
                SeasonalAnimationMismatchCount);
            sb.AppendLine();
            sb.AppendFormat(
                CultureInfo.InvariantCulture,
                "Daggerfall: location={0} compatible={1} native={2} pages={3} atlasBytes={4} nativeBytes={5} residentBytes={6} sourceBytes={7} amplification={8:F3} pageIds={9}",
                CanonicalDaggerfallLocation,
                CanonicalDaggerfallCompatibleIdentityCount,
                CanonicalDaggerfallNativeIdentityCount,
                CanonicalDaggerfallAtlasPageCount,
                CanonicalDaggerfallAtlasBytes,
                CanonicalDaggerfallNativeBytes,
                CanonicalDaggerfallResidentBytes,
                CanonicalDaggerfallSourceMipBytes,
                CanonicalDaggerfallAmplification,
                string.Join(",", CanonicalDaggerfallPageIds.Select(x => x.ToString(CultureInfo.InvariantCulture)).ToArray()));
            sb.AppendLine();
            sb.AppendFormat(
                CultureInfo.InvariantCulture,
                "Full: stock={0} atlas={1} native={2} total={3} reduction={4} ({5:P2}) submissions=min{6}/med{7}/mean{8:F2}/p90{9}/p95{10}/max{11} worst={12}",
                FullStockCandidateBuckets,
                FullAtlasSubmissions,
                FullNativeSubmissions,
                FullH1Submissions,
                FullReduction,
                FullReductionPercent,
                FullMinimumSubmissions,
                FullMedianSubmissions,
                FullMeanSubmissions,
                FullP90Submissions,
                FullP95Submissions,
                FullMaximumSubmissions,
                FullWorstRmb);
            sb.AppendLine();
            sb.AppendFormat(
                CultureInfo.InvariantCulture,
                "Whole-city: stock={0} projected={1} reduction={2} ({3:P2}); Partial: stock={4} atlas={5} native={6} total={7} suppression={8} submissions=min{9}/med{10}/mean{11:F2}/p90{12}/p95{13}/max{14} worst={15}",
                WholeCityStockBuckets,
                WholeCityProjectedSubmissions,
                WholeCityReduction,
                WholeCityReductionPercent,
                PartialStockCandidateBuckets,
                PartialAtlasSubmissions,
                PartialNativeSubmissions,
                PartialH1Submissions,
                PartialSuppressionCredit,
                PartialMinimumSubmissions,
                PartialMedianSubmissions,
                PartialMeanSubmissions,
                PartialP90Submissions,
                PartialP95Submissions,
                PartialMaximumSubmissions,
                PartialWorstRmb);
            sb.AppendLine();
            sb.AppendFormat(
                CultureInfo.InvariantCulture,
                "R2 residency: locations={0} bytes=min{1}/med{2}/mean{3}/p90{4}/p95{5}/p99{6}/max{7} amplification=med{8:F3}/p95{9:F3}/p99{10:F3}/max{11:F3} worstResident={12} worstAmplification={13}",
                ResidencyLocationCount,
                ResidencyMinimumBytes,
                ResidencyMedianBytes,
                ResidencyMeanBytes,
                ResidencyP90Bytes,
                ResidencyP95Bytes,
                ResidencyP99Bytes,
                ResidencyMaximumBytes,
                AmplificationMedian,
                AmplificationP95,
                AmplificationP99,
                AmplificationMaximum,
                WorstResidentLocation,
                WorstAmplificationLocation);
            if (!string.IsNullOrEmpty(Failure))
            {
                sb.AppendLine();
                sb.Append("failure=" + Failure);
            }
            return sb.ToString();
        }
    }

    public static class PortableRuntimeV2StageDR2ESelectedTopology
    {
        private const int SelectedPageCap = 512;
        private const int CanonicalDaggerfallMapId = 1291010263;
        private static PortableRuntimeV2StageDR2EResult lastResult;

        private sealed class LocationAccounting
        {
            public long SourceBytes;
            public long ResidentBytes;
            public double Amplification;
            public HashSet<int> PageIds = new HashSet<int>();
            public HashSet<string> NativeKeys = new HashSet<string>(StringComparer.Ordinal);
        }

        private sealed class BindingIndex
        {
            public Dictionary<string, PortableRuntimeV2StageDR2ESlotBinding> ByIdentity =
                new Dictionary<string, PortableRuntimeV2StageDR2ESlotBinding>(StringComparer.Ordinal);
            public Dictionary<int, PortableRuntimeV2StageDR2DPhysicalPage> Pages =
                new Dictionary<int, PortableRuntimeV2StageDR2DPhysicalPage>();
        }

        public static PortableRuntimeV2StageDR2EResult LastResult
        {
            get { return lastResult; }
        }

        [MenuItem("Portable Runtime V2/Stage D-R2E/Run Selected R2 Cap-512 Physical Topology Closure")]
        public static void RunFromMenu()
        {
            if (EditorApplication.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("Portable Runtime V2 D-R2E review refused to run in or during Play Mode.");
                return;
            }
            lastResult = RunCanonicalAudit();
            Debug.Log(lastResult.FormatSummary());
        }

        public static PortableRuntimeV2StageDR2EResult RunCanonicalAudit()
        {
            PortableRuntimeV2StageDR2EResult result =
                new PortableRuntimeV2StageDR2EResult
                {
                    PageCap = SelectedPageCap,
                    Decision = "D",
                };
            try
            {
                RequireProofBoundary();
                PortableRuntimeV2StageDR2CResult census =
                    PortableRuntimeV2StageDR2CGlobalCensus.RunCanonicalAudit();
                result.NativeProof = PortableRuntimeV2StageDR2CNativeProof.RunGlobalCanonicalProof();
                result.CompatibleProof =
                    PortableRuntimeV2StageDR2DGlobalClosure.RunSelectedCap512PhysicalProof();
                if (result.CompatibleProof == null)
                    throw new InvalidOperationException("D-R2E selected cap-512 proof returned no result.");
                BindingIndex index = BuildPhysicalPlan(result, census);
                BuildSeasonalTopology(result, census, index);
                PortableRuntimeV2StageDR2ACensusResult d2a =
                    PortableRuntimeV2StageDR2ACensus.RunCanonicalDaggerfallR2ACensus();
                BuildCanonicalDaggerfall(result, census, index);
                BuildSubmissionAccounting(result, census, index, d2a);
                BuildResidencyAccounting(result, census, index);
                result.Executed = true;
                result.Passed = result.GatePhysicalPlan && result.GateSeasonalTopology &&
                    result.FullRmbs.Count == 30 && result.PartialRmbs.Count == 34 &&
                    result.FullH1Submissions >= 0 && result.PartialH1Submissions >= 0 &&
                    result.ResidencyLocationCount == census.Locations.Count;
                result.Decision = result.Passed ? "A" :
                    (!result.GatePhysicalPlan ? "C" :
                        (!result.GateSeasonalTopology ? "C" : "D"));
                return result;
            }
            catch (Exception exception)
            {
                result.Failure = exception.GetType().Name + ": " + exception.Message;
                result.Passed = false;
                result.Decision = "D";
                return result;
            }
        }

        private static void RequireProofBoundary()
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
        }

        private static BindingIndex BuildPhysicalPlan(
            PortableRuntimeV2StageDR2EResult result,
            PortableRuntimeV2StageDR2CResult census)
        {
            PortableRuntimeV2StageDR2DAtlasProofResult proof = result.CompatibleProof;
            BindingIndex index = new BindingIndex();
            result.PageContentPlanHash = proof.PagePlanHash;
            result.PageTopologyHash = proof.PageTopologyHash;
            result.GlobalPageCount = proof.PageCount;
            result.GlobalImpossiblePageCount = proof.ImpossiblePageCount;
            result.CompatibleIdentityCount = census.GlobalCompatibleIdentityCount;
            result.AllPhysicalDimensionsWithinCap = true;
            result.AllPhysicalMipCountsExact = proof.AllPhysicalMipCountsExact;
            result.AllEntriesWithinPage = true;
            result.AllMipCollisionSafe = true;
            result.PaddedPairChecks = 0;
            result.PaddedCollisionCount = 0;
            result.MultiEntryPageCount = 0;

            SortedDictionary<string, int> distributions =
                new SortedDictionary<string, int>(StringComparer.Ordinal);
            for (int pageIndex = 0; pageIndex < proof.PhysicalPages.Count; pageIndex++)
            {
                PortableRuntimeV2StageDR2DPhysicalPage page = proof.PhysicalPages[pageIndex];
                index.Pages[page.PageId] = page;
                if (page.Impossible)
                    continue;
                if (page.Entries.Count > 1)
                    result.MultiEntryPageCount++;
                if (page.Dimension <= 0 || page.Dimension > SelectedPageCap)
                    result.AllPhysicalDimensionsWithinCap = false;
                string distributionKey = string.Format(
                    CultureInfo.InvariantCulture,
                    "{0}x{0}/mip{1}",
                    page.Dimension,
                    page.PhysicalMipmapCount);
                int distributionCount;
                if (!distributions.TryGetValue(distributionKey, out distributionCount))
                    distributionCount = 0;
                distributions[distributionKey] = distributionCount + 1;
                for (int entryIndex = 0; entryIndex < page.Entries.Count; entryIndex++)
                {
                    PortableRuntimeV2StageDR2DPhysicalEntry entry = page.Entries[entryIndex];
                    result.AllPhysicalMipCountsExact = result.AllPhysicalMipCountsExact &&
                        entry.SourceMipmapCount == page.PhysicalMipmapCount &&
                        entry.SourceMaximumLod == page.TerminalLod;
                    result.AllEntriesWithinPage = result.AllEntriesWithinPage &&
                        entry.PaddedX >= 0 && entry.PaddedY >= 0 &&
                        entry.PaddedX + entry.PaddedWidth <= page.Dimension &&
                        entry.PaddedY + entry.PaddedHeight <= page.Dimension &&
                        entry.ContentX >= 0 && entry.ContentY >= 0 &&
                        entry.ContentX + entry.SourceWidth <= page.Dimension &&
                        entry.ContentY + entry.SourceHeight <= page.Dimension;
                    PortableRuntimeV2StageDR2ESlotBinding binding =
                        new PortableRuntimeV2StageDR2ESlotBinding
                        {
                            IdentityKey = entry.IdentityKey,
                            IsAtlas = true,
                            PageId = page.PageId,
                            SlotId = entry.EntryIndex,
                            TopologyId = BuildPageTopologyId(page),
                            ContentResourceId = BuildPageContentResourceId(page, "Summer"),
                            ClassKey = entry.ClassKey,
                            Dimension = page.Dimension,
                            PhysicalMipmapCount = page.PhysicalMipmapCount,
                            SourceWidth = entry.SourceWidth,
                            SourceHeight = entry.SourceHeight,
                            SourceMipmapCount = entry.SourceMipmapCount,
                            SourceMaximumLod = entry.SourceMaximumLod,
                            ContentX = entry.ContentX,
                            ContentY = entry.ContentY,
                            PaddedX = entry.PaddedX,
                            PaddedY = entry.PaddedY,
                            PaddedWidth = entry.PaddedWidth,
                            PaddedHeight = entry.PaddedHeight,
                        };
                    if (index.ByIdentity.ContainsKey(entry.IdentityKey))
                        result.DuplicateCompatibleIdentityCount++;
                    else
                        index.ByIdentity.Add(entry.IdentityKey, binding);
                }
                for (int mip = 0; mip < page.PhysicalMipmapCount; mip++)
                {
                    for (int left = 0; left < page.Entries.Count; left++)
                    {
                        for (int right = left + 1; right < page.Entries.Count; right++)
                        {
                            result.PaddedPairChecks++;
                            if (OverlapsAtMip(
                                page.Entries[left],
                                page.Entries[right],
                                mip))
                            {
                                result.PaddedCollisionCount++;
                            }
                        }
                    }
                }
            }
            result.AllMipCollisionSafe = result.PaddedCollisionCount == 0 &&
                proof.NoCrossEntryContamination &&
                proof.SyntheticCrossEntryContamination == 0;
            foreach (KeyValuePair<string, int> pair in distributions)
            {
                int separator = pair.Key.IndexOf("/mip", StringComparison.Ordinal);
                int xSeparator = pair.Key.IndexOf('x');
                int dimension = int.Parse(pair.Key.Substring(0, xSeparator), CultureInfo.InvariantCulture);
                int mipmapCount = int.Parse(
                    pair.Key.Substring(separator + 4),
                    CultureInfo.InvariantCulture);
                result.PageDistributions.Add(
                    new PortableRuntimeV2StageDR2EPageDistribution
                    {
                        Dimension = dimension,
                        MipmapCount = mipmapCount,
                        Count = pair.Value,
                    });
            }

            List<string> compatibleKeys = new List<string>();
            for (int i = 0; i < census.Identities.Count; i++)
            {
                PortableRuntimeV2StageDR2CIdentity identity = census.Identities[i];
                if (identity.FixedRectExact)
                    compatibleKeys.Add(identity.Key);
            }
            compatibleKeys.Sort(StringComparer.Ordinal);
            for (int i = 0; i < compatibleKeys.Count; i++)
            {
                PortableRuntimeV2StageDR2ESlotBinding binding;
                if (index.ByIdentity.TryGetValue(compatibleKeys[i], out binding))
                {
                    result.AssignedCompatibleIdentityCount++;
                    result.SlotBindings.Add(binding);
                }
                else
                    result.MissingCompatibleIdentityCount++;
            }
            List<string> nativeKeys = new List<string>();
            for (int i = 0; i < census.Identities.Count; i++)
            {
                PortableRuntimeV2StageDR2CIdentity identity = census.Identities[i];
                if (!identity.FixedRectExact)
                {
                    nativeKeys.Add(identity.Key);
                    if (index.ByIdentity.ContainsKey(identity.Key))
                        result.NativeBindingOverlapCount++;
                    result.SlotBindings.Add(
                        new PortableRuntimeV2StageDR2ESlotBinding
                        {
                            IdentityKey = identity.Key,
                            IsAtlas = false,
                            TopologyId = BuildNativeTopologyId(identity),
                            ContentResourceId = BuildNativeContentResourceId(identity),
                            ClassKey = identity.ClassKey,
                            Dimension = identity.Width,
                            PhysicalMipmapCount = identity.MipmapCount,
                            SourceWidth = identity.Width,
                            SourceHeight = identity.Height,
                            SourceMipmapCount = identity.MipmapCount,
                            SourceMaximumLod = identity.MaximumLod,
                        });
                }
            }
            nativeKeys.Sort(StringComparer.Ordinal);
            result.NativeIdentityCount = nativeKeys.Count;
            result.SlotBindings.Sort(delegate (
                PortableRuntimeV2StageDR2ESlotBinding left,
                PortableRuntimeV2StageDR2ESlotBinding right)
            {
                return string.CompareOrdinal(left.IdentityKey, right.IdentityKey);
            });
            for (int i = 0; i < proof.PhysicalPages.Count; i++)
            {
                PortableRuntimeV2StageDR2DPhysicalPage page = proof.PhysicalPages[i];
                if (page.Impossible)
                    continue;
                result.PageTopologyIds.Add(BuildPageTopologyId(page));
                result.PageContentResourceIds.Add(BuildPageContentResourceId(page, "Summer"));
            }
            return index;
        }

        private static void BuildSeasonalTopology(
            PortableRuntimeV2StageDR2EResult result,
            PortableRuntimeV2StageDR2CResult census,
            BindingIndex index)
        {
            Dictionary<string, PortableRuntimeV2StageDR2CIdentity> identities =
                BuildIdentityIndex(census);
            for (int i = 0; i < census.SeasonalPairs.Count; i++)
            {
                PortableRuntimeV2StageDR2CSeasonalPair pair = census.SeasonalPairs[i];
                result.SeasonalPairCount++;
                PortableRuntimeV2StageDR2CIdentity summer;
                PortableRuntimeV2StageDR2CIdentity winter;
                PortableRuntimeV2StageDR2ESlotBinding summerBinding = null;
                PortableRuntimeV2StageDR2ESlotBinding winterBinding = null;
                bool hasSummer = identities.TryGetValue(pair.SummerKey, out summer) &&
                    TryGetBinding(index, pair.SummerKey, out summerBinding);
                bool hasWinter = identities.TryGetValue(pair.WinterKey, out winter) &&
                    TryGetBinding(index, pair.WinterKey, out winterBinding);
                bool mismatch = false;
                if (!hasSummer || !hasWinter)
                {
                    result.SeasonalRepresentationMismatchCount++;
                    mismatch = true;
                }
                else
                {
                    if (summerBinding.IsAtlas != winterBinding.IsAtlas)
                    {
                        result.SeasonalRepresentationMismatchCount++;
                        mismatch = true;
                    }
                    if (summerBinding.IsAtlas &&
                        summerBinding.PageId != winterBinding.PageId)
                    {
                        result.SeasonalPageMismatchCount++;
                        mismatch = true;
                    }
                    if (summerBinding.SlotId != winterBinding.SlotId)
                    {
                        result.SeasonalSlotMismatchCount++;
                        mismatch = true;
                    }
                    if (summerBinding.ContentX != winterBinding.ContentX ||
                        summerBinding.ContentY != winterBinding.ContentY ||
                        summerBinding.PaddedX != winterBinding.PaddedX ||
                        summerBinding.PaddedY != winterBinding.PaddedY ||
                        summerBinding.PaddedWidth != winterBinding.PaddedWidth ||
                        summerBinding.PaddedHeight != winterBinding.PaddedHeight)
                    {
                        result.SeasonalRectMismatchCount++;
                        mismatch = true;
                    }
                    if (summer.Width != winter.Width || summer.Height != winter.Height ||
                        summer.ClassKey != winter.ClassKey)
                    {
                        result.SeasonalDimensionMismatchCount++;
                        mismatch = true;
                    }
                    if (summer.MipmapCount != winter.MipmapCount ||
                        summer.MaximumLod != winter.MaximumLod ||
                        summerBinding.PhysicalMipmapCount != winterBinding.PhysicalMipmapCount)
                    {
                        result.SeasonalMipMismatchCount++;
                        mismatch = true;
                    }
                    if (summer.WrapMode != winter.WrapMode ||
                        summer.FilterMode != winter.FilterMode ||
                        summer.IsSrgb != winter.IsSrgb)
                    {
                        result.SeasonalSamplingMismatchCount++;
                        mismatch = true;
                    }
                    if (summer.AlphaClass != winter.AlphaClass)
                    {
                        result.SeasonalAlphaMismatchCount++;
                        mismatch = true;
                    }
                    if (summer.Frame != winter.Frame)
                    {
                        result.SeasonalAnimationMismatchCount++;
                        mismatch = true;
                    }
                }
                bool contentChanged = pair.SummerContentHash != pair.WinterContentHash ||
                    pair.SummerKey != pair.WinterKey;
                if (contentChanged)
                    result.SeasonalContentChangeCount++;
                if (mismatch)
                    result.SeasonalTopologyChangingPairCount++;
                else
                {
                    result.SeasonalTopologyStablePairCount++;
                    if (contentChanged)
                        result.SeasonalContentOnlyChangeCount++;
                }
            }
        }

        private static void BuildCanonicalDaggerfall(
            PortableRuntimeV2StageDR2EResult result,
            PortableRuntimeV2StageDR2CResult census,
            BindingIndex index)
        {
            PortableRuntimeV2StageDR2CLocationUse location = null;
            for (int i = 0; i < census.Locations.Count; i++)
            {
                if (census.Locations[i].MapId == CanonicalDaggerfallMapId)
                {
                    location = census.Locations[i];
                    break;
                }
            }
            if (location == null)
                throw new InvalidOperationException("Canonical Daggerfall location was not found.");
            result.CanonicalDaggerfallLocation = FormatLocation(location);
            LocationAccounting accounting = BuildLocationAccounting(
                location.SummerIdentityKeys,
                census,
                index,
                result);
            result.CanonicalDaggerfallCompatibleIdentityCount = accounting.PageIds.Count == 0
                ? 0
                : CountCompatible(location.SummerIdentityKeys, census);
            result.CanonicalDaggerfallNativeIdentityCount = accounting.NativeKeys.Count;
            result.CanonicalDaggerfallPageIds = new List<int>(accounting.PageIds);
            result.CanonicalDaggerfallPageIds.Sort();
            result.CanonicalDaggerfallAtlasPageCount = result.CanonicalDaggerfallPageIds.Count;
            result.CanonicalDaggerfallAtlasBytes = SumPageBytes(
                result.CanonicalDaggerfallPageIds,
                index.Pages);
            result.CanonicalDaggerfallNativeBytes = SumNativeBytes(
                accounting.NativeKeys,
                census);
            result.CanonicalDaggerfallResidentBytes = result.CanonicalDaggerfallAtlasBytes +
                result.CanonicalDaggerfallNativeBytes;
            result.CanonicalDaggerfallSourceMipBytes = accounting.SourceBytes;
            result.CanonicalDaggerfallAmplification = accounting.SourceBytes == 0
                ? 0d
                : result.CanonicalDaggerfallResidentBytes /
                    (double)accounting.SourceBytes;
        }

        private static void BuildSubmissionAccounting(
            PortableRuntimeV2StageDR2EResult result,
            PortableRuntimeV2StageDR2CResult census,
            BindingIndex index,
            PortableRuntimeV2StageDR2ACensusResult d2a)
        {
            BuildRmbRows(
                d2a,
                PortableRuntimeV2StageDR1RendererCoverage.FullyCoverable,
                census,
                index,
                result.FullRmbs,
                result);
            BuildRmbRows(
                d2a,
                PortableRuntimeV2StageDR1RendererCoverage.PartiallyCoverable,
                census,
                index,
                result.PartialRmbs,
                result);
            ApplyRmbDistribution(result.FullRmbs, out result.FullMinimumSubmissions,
                out result.FullMedianSubmissions, out result.FullMeanSubmissions,
                out result.FullP90Submissions, out result.FullP95Submissions,
                out result.FullMaximumSubmissions, out result.FullWorstRmb);
            ApplyRmbDistribution(result.PartialRmbs, out result.PartialMinimumSubmissions,
                out result.PartialMedianSubmissions, out result.PartialMeanSubmissions,
                out result.PartialP90Submissions, out result.PartialP95Submissions,
                out result.PartialMaximumSubmissions, out result.PartialWorstRmb);
            result.FullStockCandidateBuckets = SumStockBuckets(result.FullRmbs);
            result.FullAtlasSubmissions = SumAtlasSubmissions(result.FullRmbs);
            result.FullNativeSubmissions = SumNativeSubmissions(result.FullRmbs);
            result.FullH1Submissions = result.FullAtlasSubmissions + result.FullNativeSubmissions;
            result.FullReduction = result.FullStockCandidateBuckets - result.FullH1Submissions;
            result.FullReductionPercent = result.FullStockCandidateBuckets == 0
                ? 0d
                : result.FullReduction / (double)result.FullStockCandidateBuckets;
            result.WholeCityProjectedSubmissions = result.WholeCityStockBuckets -
                result.FullStockCandidateBuckets + result.FullH1Submissions;
            result.WholeCityReduction = result.WholeCityStockBuckets -
                result.WholeCityProjectedSubmissions;
            result.WholeCityReductionPercent = result.WholeCityStockBuckets == 0
                ? 0d
                : result.WholeCityReduction / (double)result.WholeCityStockBuckets;
            result.PartialStockCandidateBuckets = SumStockBuckets(result.PartialRmbs);
            result.PartialAtlasSubmissions = SumAtlasSubmissions(result.PartialRmbs);
            result.PartialNativeSubmissions = SumNativeSubmissions(result.PartialRmbs);
            result.PartialH1Submissions = result.PartialAtlasSubmissions +
                result.PartialNativeSubmissions;
            result.PartialSuppressionCredit = 0;
        }

        private static void BuildRmbRows(
            PortableRuntimeV2StageDR2ACensusResult d2a,
            PortableRuntimeV2StageDR1RendererCoverage coverage,
            PortableRuntimeV2StageDR2CResult census,
            BindingIndex index,
            List<PortableRuntimeV2StageDR2ERmbActual> output,
            PortableRuntimeV2StageDR2EResult result)
        {
            for (int i = 0; i < d2a.Rmbs.Count; i++)
            {
                PortableRuntimeV2StageDR2ARmbProjection rmb = d2a.Rmbs[i];
                if (rmb.RendererCoverage != coverage)
                    continue;
                HashSet<int> pageIds = new HashSet<int>();
                HashSet<string> nativeKeys = new HashSet<string>(StringComparer.Ordinal);
                int unresolved = 0;
                for (int k = 0; k < rmb.CandidateTextureIdentityKeys.Count; k++)
                {
                    string key;
                    if (!TryParseD2AIdentityKey(rmb.CandidateTextureIdentityKeys[k], out key))
                    {
                        unresolved++;
                        continue;
                    }
                    PortableRuntimeV2StageDR2ESlotBinding binding;
                    if (TryGetBinding(index, key, out binding))
                    {
                        if (binding.IsAtlas)
                            pageIds.Add(binding.PageId);
                        else
                            nativeKeys.Add(key);
                        continue;
                    }
                    PortableRuntimeV2StageDR2CIdentity identity;
                    if (TryGetIdentity(census, key, out identity) && !identity.FixedRectExact)
                        nativeKeys.Add(key);
                    else
                        unresolved++;
                }
                PortableRuntimeV2StageDR2ERmbActual row =
                    new PortableRuntimeV2StageDR2ERmbActual
                    {
                        RmbIdentity = rmb.RmbIdentity,
                        BlockName = rmb.BlockName,
                        StockCandidateBucketCount = rmb.CandidateBucketCount,
                        AtlasPageBindingCount = pageIds.Count,
                        NativeBindingCount = nativeKeys.Count,
                        TotalH1Submissions = pageIds.Count + nativeKeys.Count,
                        UnresolvedIdentityCount = unresolved,
                        AtlasPageIds = new List<int>(pageIds),
                        NativeIdentityKeys = new List<string>(nativeKeys),
                    };
                row.AtlasPageIds.Sort();
                row.NativeIdentityKeys.Sort(StringComparer.Ordinal);
                output.Add(row);
                if (unresolved > 0)
                    result.Failure = "Selected page submission accounting has unresolved identity references.";
            }
            output.Sort(delegate (
                PortableRuntimeV2StageDR2ERmbActual left,
                PortableRuntimeV2StageDR2ERmbActual right)
            {
                return string.CompareOrdinal(left.RmbIdentity, right.RmbIdentity);
            });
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

        private static void BuildResidencyAccounting(
            PortableRuntimeV2StageDR2EResult result,
            PortableRuntimeV2StageDR2CResult census,
            BindingIndex index)
        {
            List<long> residentBytes = new List<long>(census.Locations.Count);
            List<double> amplification = new List<double>(census.Locations.Count);
            long maximumResident = -1;
            double maximumAmplification = -1d;
            string worstResident = "none";
            string worstAmplification = "none";
            for (int i = 0; i < census.Locations.Count; i++)
            {
                PortableRuntimeV2StageDR2CLocationUse location = census.Locations[i];
                LocationAccounting accounting = BuildLocationAccounting(
                    location.SummerIdentityKeys,
                    census,
                    index,
                    result);
                residentBytes.Add(accounting.ResidentBytes);
                amplification.Add(accounting.Amplification);
                string name = FormatLocation(location);
                if (accounting.ResidentBytes > maximumResident)
                {
                    maximumResident = accounting.ResidentBytes;
                    worstResident = name;
                }
                if (accounting.Amplification > maximumAmplification)
                {
                    maximumAmplification = accounting.Amplification;
                    worstAmplification = name;
                }
            }
            result.ResidencyLocationCount = residentBytes.Count;
            ApplyLongDistribution(residentBytes, out result.ResidencyMinimumBytes,
                out result.ResidencyMedianBytes, out result.ResidencyMeanBytes,
                out result.ResidencyP90Bytes, out result.ResidencyP95Bytes,
                out result.ResidencyP99Bytes, out result.ResidencyMaximumBytes);
            ApplyDoubleDistribution(amplification, out result.AmplificationMedian,
                out result.AmplificationP95, out result.AmplificationP99,
                out result.AmplificationMaximum);
            result.WorstResidentLocation = worstResident;
            result.WorstAmplificationLocation = worstAmplification;
        }

        private static LocationAccounting BuildLocationAccounting(
            IEnumerable<string> keys,
            PortableRuntimeV2StageDR2CResult census,
            BindingIndex index,
            PortableRuntimeV2StageDR2EResult result)
        {
            LocationAccounting accounting = new LocationAccounting();
            HashSet<string> unique = new HashSet<string>(keys, StringComparer.Ordinal);
            foreach (string key in unique)
            {
                PortableRuntimeV2StageDR2CIdentity identity;
                if (!TryGetIdentity(census, key, out identity))
                {
                    result.Failure = "Selected page residency has an unresolved census identity: " + key;
                    continue;
                }
                accounting.SourceBytes += ComputeIdentityBytes(identity);
                PortableRuntimeV2StageDR2ESlotBinding binding;
                if (TryGetBinding(index, key, out binding))
                {
                    if (binding.IsAtlas)
                        accounting.PageIds.Add(binding.PageId);
                    else
                        accounting.NativeKeys.Add(key);
                }
                else if (!identity.FixedRectExact)
                    accounting.NativeKeys.Add(key);
                else
                    result.Failure = "Selected page residency has an unresolved compatible identity: " + key;
            }
            accounting.ResidentBytes = SumPageBytes(accounting.PageIds, index.Pages) +
                SumNativeBytes(accounting.NativeKeys, census);
            accounting.Amplification = accounting.SourceBytes == 0
                ? 0d
                : accounting.ResidentBytes / (double)accounting.SourceBytes;
            return accounting;
        }

        private static string BuildPageTopologyId(
            PortableRuntimeV2StageDR2DPhysicalPage page)
        {
            return string.Format(
                CultureInfo.InvariantCulture,
                "r2e-v1-cap{0}-class[{1}]-page{2}-dim{3}-mip{4}-topology[{5}]",
                SelectedPageCap,
                page.ClassKey,
                page.PageId,
                page.Dimension,
                page.PhysicalMipmapCount,
                page.TopologyHash);
        }

        private static string BuildPageContentResourceId(
            PortableRuntimeV2StageDR2DPhysicalPage page,
            string season)
        {
            return BuildPageTopologyId(page) + "-content-" + season + "[" + page.ContentHash + "]";
        }

        private static string BuildNativeTopologyId(
            PortableRuntimeV2StageDR2CIdentity identity)
        {
            return string.Format(
                CultureInfo.InvariantCulture,
                "native-v1-{0}x{1}-mip{2}-lod{3}-class[{4}]-wrap[{5}]-filter[{6}]-srgb[{7}]-alpha[{8}]",
                identity.Width,
                identity.Height,
                identity.MipmapCount,
                identity.MaximumLod,
                identity.ClassKey,
                identity.WrapMode,
                identity.FilterMode,
                identity.IsSrgb,
                identity.AlphaClass);
        }

        private static string BuildNativeContentResourceId(
            PortableRuntimeV2StageDR2CIdentity identity)
        {
            return BuildNativeTopologyId(identity) + "-content[" + identity.ContentHash.ToString("X16") + "]";
        }

        private static Dictionary<string, PortableRuntimeV2StageDR2CIdentity> BuildIdentityIndex(
            PortableRuntimeV2StageDR2CResult census)
        {
            Dictionary<string, PortableRuntimeV2StageDR2CIdentity> result =
                new Dictionary<string, PortableRuntimeV2StageDR2CIdentity>(StringComparer.Ordinal);
            for (int i = 0; i < census.Identities.Count; i++)
                result[census.Identities[i].Key] = census.Identities[i];
            return result;
        }

        private static bool TryGetBinding(
            BindingIndex index,
            string key,
            out PortableRuntimeV2StageDR2ESlotBinding binding)
        {
            return index.ByIdentity.TryGetValue(key, out binding);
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

        private static int CountCompatible(
            IEnumerable<string> keys,
            PortableRuntimeV2StageDR2CResult census)
        {
            int count = 0;
            foreach (string key in new HashSet<string>(keys, StringComparer.Ordinal))
            {
                PortableRuntimeV2StageDR2CIdentity identity;
                if (TryGetIdentity(census, key, out identity) && identity.FixedRectExact)
                    count++;
            }
            return count;
        }

        private static long SumPageBytes(
            IEnumerable<int> pageIds,
            Dictionary<int, PortableRuntimeV2StageDR2DPhysicalPage> pages)
        {
            long result = 0;
            foreach (int pageId in pageIds)
            {
                PortableRuntimeV2StageDR2DPhysicalPage page;
                if (pages.TryGetValue(pageId, out page) && !page.Impossible)
                    result += page.Rgba32Bytes;
            }
            return result;
        }

        private static long SumNativeBytes(
            IEnumerable<string> keys,
            PortableRuntimeV2StageDR2CResult census)
        {
            long result = 0;
            foreach (string key in new HashSet<string>(keys, StringComparer.Ordinal))
            {
                PortableRuntimeV2StageDR2CIdentity identity;
                if (TryGetIdentity(census, key, out identity))
                    result += ComputeIdentityBytes(identity);
            }
            return result;
        }

        private static long ComputeIdentityBytes(
            PortableRuntimeV2StageDR2CIdentity identity)
        {
            long texels = 0;
            for (int mip = 0; mip < identity.MipmapCount; mip++)
            {
                int width = PortableRuntimeV2StageDR2ARules.ExpectedMipDimension(identity.Width, mip);
                int height = PortableRuntimeV2StageDR2ARules.ExpectedMipDimension(identity.Height, mip);
                texels += (long)width * height;
            }
            return texels * 4L;
        }

        private static bool OverlapsAtMip(
            PortableRuntimeV2StageDR2DPhysicalEntry left,
            PortableRuntimeV2StageDR2DPhysicalEntry right,
            int mip)
        {
            int leftX = left.PaddedX >> mip;
            int leftY = left.PaddedY >> mip;
            int rightX = right.PaddedX >> mip;
            int rightY = right.PaddedY >> mip;
            int quantum = 1 << mip;
            int leftEndX = (left.PaddedX + left.PaddedWidth + quantum - 1) >> mip;
            int leftEndY = (left.PaddedY + left.PaddedHeight + quantum - 1) >> mip;
            int rightEndX = (right.PaddedX + right.PaddedWidth + quantum - 1) >> mip;
            int rightEndY = (right.PaddedY + right.PaddedHeight + quantum - 1) >> mip;
            return leftX < rightEndX && leftEndX > rightX &&
                leftY < rightEndY && leftEndY > rightY;
        }

        private static string FormatLocation(
            PortableRuntimeV2StageDR2CLocationUse location)
        {
            return string.Format(
                CultureInfo.InvariantCulture,
                "{0}:{1} {2} ({3})",
                location.RegionIndex,
                location.LocationIndex,
                location.LocationName,
                location.Climate);
        }

        private static void ApplyRmbDistribution(
            List<PortableRuntimeV2StageDR2ERmbActual> rows,
            out int minimum,
            out int median,
            out double mean,
            out int p90,
            out int p95,
            out int maximum,
            out string worst)
        {
            List<int> values = new List<int>();
            worst = "none";
            int worstValue = -1;
            for (int i = 0; i < rows.Count; i++)
            {
                values.Add(rows[i].TotalH1Submissions);
                if (rows[i].TotalH1Submissions > worstValue)
                {
                    worstValue = rows[i].TotalH1Submissions;
                    worst = rows[i].RmbIdentity;
                }
            }
            values.Sort();
            if (values.Count == 0)
            {
                minimum = median = p90 = p95 = maximum = 0;
                mean = 0d;
                return;
            }
            long total = 0;
            for (int i = 0; i < values.Count; i++) total += values[i];
            minimum = values[0];
            median = PercentileInt(values, 0.50);
            mean = total / (double)values.Count;
            p90 = PercentileInt(values, 0.90);
            p95 = PercentileInt(values, 0.95);
            maximum = values[values.Count - 1];
        }

        private static int SumStockBuckets(List<PortableRuntimeV2StageDR2ERmbActual> rows)
        {
            int result = 0;
            for (int i = 0; i < rows.Count; i++) result += rows[i].StockCandidateBucketCount;
            return result;
        }

        private static int SumAtlasSubmissions(List<PortableRuntimeV2StageDR2ERmbActual> rows)
        {
            int result = 0;
            for (int i = 0; i < rows.Count; i++) result += rows[i].AtlasPageBindingCount;
            return result;
        }

        private static int SumNativeSubmissions(List<PortableRuntimeV2StageDR2ERmbActual> rows)
        {
            int result = 0;
            for (int i = 0; i < rows.Count; i++) result += rows[i].NativeBindingCount;
            return result;
        }

        private static int PercentileInt(List<int> values, double percentile)
        {
            int index = (int)Math.Ceiling(values.Count * percentile) - 1;
            index = Mathf.Clamp(index, 0, values.Count - 1);
            return values[index];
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
            out double p99,
            out double maximum)
        {
            values.Sort();
            if (values.Count == 0)
            {
                median = p95 = p99 = maximum = 0d;
                return;
            }
            median = PercentileDouble(values, 0.50);
            p95 = PercentileDouble(values, 0.95);
            p99 = PercentileDouble(values, 0.99);
            maximum = values[values.Count - 1];
        }
    }
}
#endif
