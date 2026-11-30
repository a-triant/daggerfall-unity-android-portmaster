#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using DaggerfallWorkshop;
using UnityEditor;
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2.Editor
{
    [Serializable]
    public sealed class PortableRuntimeV2StageDR2FPair
    {
        public string PairKey;
        public string SourceKey;
        public string Climate;
        public string SummerKey;
        public string WinterKey;
        public ulong SummerContentHash;
        public ulong WinterContentHash;
        public string SummerContract;
        public string WinterContract;
        public string SharedContract;
        public string OrderedPairSignature;
        public string OrderedContentSignature;
        public string StableSlotKey;
        public bool SummerFixedRect;
        public bool WinterFixedRect;
        public bool ContentChanged;
        public bool SharedTopologyEqual;
    }

    [Serializable]
    public sealed class PortableRuntimeV2StageDR2FStableSlot
    {
        public string StableSlotKey;
        public string Signature;
        public string SummerKey;
        public string WinterKey;
        public ulong SummerContentHash;
        public ulong WinterContentHash;
        public string Contract;
        public bool IsAtlas;
        public int PairCount;
        public long SummerSourceBytes;
        public long WinterSourceBytes;
    }

    [Serializable]
    public sealed class PortableRuntimeV2StageDR2FPlanStats
    {
        public string Label;
        public int PageCap;
        public bool Executed;
        public bool Passed;
        public bool TopologyStable;
        public int StableSlotCount;
        public int SummerAtlasSlotCount;
        public int WinterAtlasSlotCount;
        public int SummerNativeSlotCount;
        public int WinterNativeSlotCount;
        public int SummerPageCount;
        public int WinterPageCount;
        public int SummerImpossiblePages;
        public int WinterImpossiblePages;
        public int SummerPageEntryCount;
        public int WinterPageEntryCount;
        public int SummerMultiEntryPages;
        public int WinterMultiEntryPages;
        public long SummerAtlasBytes;
        public long WinterAtlasBytes;
        public long SummerNativeBytes;
        public long WinterNativeBytes;
        public long SummerResidentBytes;
        public long WinterResidentBytes;
        public long OfflinePayloadBytes;
        public long SummerToWinterTransitionPeakBytes;
        public long WinterToSummerTransitionPeakBytes;
        public long SummerSourceMipBytes;
        public long WinterSourceMipBytes;
        public long SummerSourceMipDifferentTexels;
        public long WinterSourceMipDifferentTexels;
        public long SummerRasterDifferentPixels;
        public long WinterRasterDifferentPixels;
        public long SummerBoundaryDifferentPixels;
        public long WinterBoundaryDifferentPixels;
        public long SummerTerminalDifferentPixels;
        public long WinterTerminalDifferentPixels;
        public long SummerGradientDifferentPixels;
        public long WinterGradientDifferentPixels;
        public long SummerSyntheticCrossEntryContamination;
        public long WinterSyntheticCrossEntryContamination;
        public string SummerTopologyHash;
        public string WinterTopologyHash;
        public string SummerContentPlanHash;
        public string WinterContentPlanHash;
        public int PageTopologyMismatchCount;
        public int SlotTopologyMismatchCount;
        public int RectTopologyMismatchCount;
        public int DimensionTopologyMismatchCount;
        public int DaggerfallSummerPageCount;
        public int DaggerfallWinterPageCount;
        public int DaggerfallSummerNativeSlotCount;
        public int DaggerfallWinterNativeSlotCount;
        public long DaggerfallSummerAtlasBytes;
        public long DaggerfallWinterAtlasBytes;
        public long DaggerfallSummerNativeBytes;
        public long DaggerfallWinterNativeBytes;
        public long DaggerfallSummerResidentBytes;
        public long DaggerfallWinterResidentBytes;
        public long DaggerfallSummerSourceMipBytes;
        public long DaggerfallWinterSourceMipBytes;
        public long DaggerfallSummerToWinterPeakBytes;
        public long DaggerfallWinterToSummerPeakBytes;
        public double DaggerfallSummerAmplification;
        public double DaggerfallWinterAmplification;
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
        public int UnresolvedDemandReferences;
    }

    [Serializable]
    public sealed class PortableRuntimeV2StageDR2FResult
    {
        public bool Executed;
        public bool Passed;
        public string Decision = "D";
        public string DecisionReason;
        public string Failure;
        public int LogicalPairCount;
        public int DistinctOrderedEffectivePairCount;
        public int DistinctOrderedContentPairCount;
        public int UnchangedLogicalPairCount;
        public int DistinctUnchangedSignatureCount;
        public int ChangedLogicalPairCount;
        public int DistinctChangedSignatureCount;
        public int SharedTopologyMismatchCount;
        public int DimensionMismatchCount;
        public int MipMismatchCount;
        public int SamplingMismatchCount;
        public int AlphaMismatchCount;
        public int AnimationMismatchCount;
        public int CurrentRepresentationMismatchCount;
        public int CurrentNativeAtlasMismatchCount;
        public int CurrentMissingBindingCount;
        public int PreviousD2EReportedRepresentationMismatchCount;
        public int PreviousD2EMissingNativeIndexBindingCount;
        public int CurrentPageMismatchCount;
        public int CurrentSlotMismatchCount;
        public int CurrentRectMismatchCount;
        public int CurrentTopologyChangingPairCount;
        public int CurrentChangedContentTopologyChangingPairCount;
        public int CurrentUnchangedContentTopologyChangingPairCount;
        public int PageOnlyMismatchCount;
        public int PageAndSlotOrRectMismatchCount;
        public int T1StablePairCount;
        public int T1TopologyMismatchPairCount;
        public int T1ChangedContentStableTopologyPairCount;
        public int T1UnchangedContentStableTopologyPairCount;
        public int T1StableSlotCount;
        public int T1AtlasSlotCount;
        public int T1NativeSlotCount;
        public int T1PromotedCompatibleSideCount;
        public int T1NativeProofIdentityCount;
        public int T1NativeProofExpectedIdentityCount;
        public int T1NativeProofDifferentPixels;
        public bool Gate0RootCause;
        public bool Gate1StockLifecycle;
        public bool Gate2PairDataset;
        public bool GateT1Physical;
        public bool GateT1Bounded;
        public string StockLifecycleSummary;
        public bool StockLocationLifecycleSourceComplete;
        public bool StockMeshClimateSourceComplete;
        public bool StockMaterialReaderSourceComplete;
        public bool StockWorldTimeBoundarySourceComplete;
        public bool StockHasDedicatedSeasonEvent;
        public string D3D11Boundary = "Windows Editor D3D11 actual raster proof only; not physical Mali-G31 qualification.";
        public string GLES3Boundary = "GLES3 shader compile/diagnostic path only; no physical Mali-G31 claim.";
        public List<string> MismatchExamples = new List<string>();
        public List<PortableRuntimeV2StageDR2FPair> Pairs =
            new List<PortableRuntimeV2StageDR2FPair>();
        public List<PortableRuntimeV2StageDR2FStableSlot> StableSlots =
            new List<PortableRuntimeV2StageDR2FStableSlot>();
        public PortableRuntimeV2StageDR2DAtlasProofResult CurrentUnionCap512Proof;
        public PortableRuntimeV2StageDR2DAtlasProofResult CurrentUnionCap1024Plan;
        public PortableRuntimeV2StageDR2DAtlasProofResult T1SummerCap512Proof;
        public PortableRuntimeV2StageDR2DAtlasProofResult T1WinterCap512Proof;
        public PortableRuntimeV2StageDR2DAtlasProofResult T1SummerCap1024Proof;
        public PortableRuntimeV2StageDR2DAtlasProofResult T1WinterCap1024Proof;
        public PortableRuntimeV2StageDR2CNativeProofResult T1NativeProof;
        public PortableRuntimeV2StageDR2FPlanStats T1Cap512;
        public PortableRuntimeV2StageDR2FPlanStats T1Cap1024;
        public PortableRuntimeV2StageDR2FPlanStats T2Cap512;
        public PortableRuntimeV2StageDR2FPlanStats T2Cap1024;

        public string FormatSummary()
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendFormat(
                CultureInfo.InvariantCulture,
                "Stage D-R2F: executed={0} passed={1} decision={2} pairs={3} effectivePairs={4} contentPairs={5} unchanged={6} changed={7} changedSignatures={8}",
                Executed,
                Passed,
                Decision,
                LogicalPairCount,
                DistinctOrderedEffectivePairCount,
                DistinctOrderedContentPairCount,
                UnchangedLogicalPairCount,
                ChangedLogicalPairCount,
                DistinctChangedSignatureCount);
            sb.AppendLine();
            sb.AppendFormat(
                CultureInfo.InvariantCulture,
                "rootCause: previousD2ERepresentation={0} missingNativeIndexBindings={1} correctedNativeAtlas={2} correctedMissing={3} page={4} slot={5} rect={6} changing={7} changedContentChanging={8} unchangedContentChanging={9} pageOnly={10} pageAndSlotOrRect={11}",
                PreviousD2EReportedRepresentationMismatchCount,
                PreviousD2EMissingNativeIndexBindingCount,
                CurrentRepresentationMismatchCount,
                CurrentMissingBindingCount,
                CurrentPageMismatchCount,
                CurrentSlotMismatchCount,
                CurrentRectMismatchCount,
                CurrentTopologyChangingPairCount,
                CurrentChangedContentTopologyChangingPairCount,
                CurrentUnchangedContentTopologyChangingPairCount,
                PageOnlyMismatchCount,
                PageAndSlotOrRectMismatchCount);
            sb.AppendLine();
            sb.AppendFormat(
                CultureInfo.InvariantCulture,
                "sharedContract: dimensions={0} mip={1} sampling={2} alpha={3} animation={4} mismatches={5}",
                DimensionMismatchCount,
                MipMismatchCount,
                SamplingMismatchCount,
                AlphaMismatchCount,
                AnimationMismatchCount,
                SharedTopologyMismatchCount);
            sb.AppendLine();
            sb.AppendFormat(
                CultureInfo.InvariantCulture,
                "T1 slots: total={0} atlas={1} native={2} promotedCompatibleSides={3} stable={4}/{5} topologyMismatches={6} nativeProof={7}/{8} nativeDifferentPixels={9}",
                T1StableSlotCount,
                T1AtlasSlotCount,
                T1NativeSlotCount,
                T1PromotedCompatibleSideCount,
                T1StablePairCount,
                LogicalPairCount,
                T1TopologyMismatchPairCount,
                T1NativeProofIdentityCount,
                T1NativeProofExpectedIdentityCount,
                T1NativeProofDifferentPixels);
            sb.AppendLine();
            AppendPlanSummary(sb, T1Cap512);
            AppendPlanSummary(sb, T1Cap1024);
            AppendPlanSummary(sb, T2Cap512);
            AppendPlanSummary(sb, T2Cap1024);
            sb.AppendFormat(
                CultureInfo.InvariantCulture,
                "stockLifecycle: complete={0} dedicatedSeasonEvent={1} summary={2}",
                Gate1StockLifecycle,
                StockHasDedicatedSeasonEvent,
                StockLifecycleSummary);
            sb.AppendLine();
            sb.Append("boundary: D3D11=" + D3D11Boundary + " GLES3=" + GLES3Boundary);
            if (!string.IsNullOrEmpty(DecisionReason))
            {
                sb.AppendLine();
                sb.Append("decisionReason=" + DecisionReason);
            }
            if (!string.IsNullOrEmpty(Failure))
            {
                sb.AppendLine();
                sb.Append("failure=" + Failure);
            }
            return sb.ToString();
        }

        private static void AppendPlanSummary(StringBuilder sb, PortableRuntimeV2StageDR2FPlanStats plan)
        {
            if (plan == null)
                return;
            sb.AppendLine();
            sb.AppendFormat(
                CultureInfo.InvariantCulture,
                "{0} cap={1}: executed={2} passed={3} stableTopology={4} slots={5} atlas={6}/{7} native={8}/{9} pages={10}/{11} bytes={12}/{13} nativeBytes={14}/{15} resident={16}/{17} offline={18} peak={19}/{20} residency=min{21}/med{22}/p90{23}/p95{24}/p99{25}/max{26} daggerfall={27}/{28} full={29} partial={30}",
                plan.Label,
                plan.PageCap,
                plan.Executed,
                plan.Passed,
                plan.TopologyStable,
                plan.StableSlotCount,
                plan.SummerAtlasSlotCount,
                plan.WinterAtlasSlotCount,
                plan.SummerNativeSlotCount,
                plan.WinterNativeSlotCount,
                plan.SummerPageCount,
                plan.WinterPageCount,
                plan.SummerAtlasBytes,
                plan.WinterAtlasBytes,
                plan.SummerNativeBytes,
                plan.WinterNativeBytes,
                plan.SummerResidentBytes,
                plan.WinterResidentBytes,
                plan.OfflinePayloadBytes,
                plan.SummerToWinterTransitionPeakBytes,
                plan.WinterToSummerTransitionPeakBytes,
                plan.ResidencyMinimumBytes,
                plan.ResidencyMedianBytes,
                plan.ResidencyP90Bytes,
                plan.ResidencyP95Bytes,
                plan.ResidencyP99Bytes,
                plan.ResidencyMaximumBytes,
                plan.DaggerfallSummerResidentBytes,
                plan.DaggerfallWinterResidentBytes,
                plan.FullH1Submissions,
                plan.PartialH1Submissions);
        }
    }

    public static class PortableRuntimeV2StageDR2FSeasonStableTopology
    {
        public const string MenuPath =
            "Portable Runtime V2/Stage D-R2F/Run Season-Stable Logical-Slot Topology Redesign and Isolated Proof";

        private const int CanonicalDaggerfallMapId = 1291010263;
        private const string TemperateClimateName = "Temperate";
        private const string SessionResultKey = "PortableRuntimeV2.StageDR2F.LastResult";
        private static PortableRuntimeV2StageDR2FResult lastResult;

        private sealed class CurrentBinding
        {
            public bool IsAtlas;
            public int PageId = -1;
            public int SlotId = -1;
            public int ContentX;
            public int ContentY;
            public int PaddedX;
            public int PaddedY;
            public int PaddedWidth;
            public int PaddedHeight;
        }

        private sealed class PlanSide
        {
            public PortableRuntimeV2StageDR2DAtlasProofResult Atlas;
            public Dictionary<string, int> PageByResource =
                new Dictionary<string, int>(StringComparer.Ordinal);
            public Dictionary<int, long> PageBytes = new Dictionary<int, long>();
            public Dictionary<int, string> PageContentHashes = new Dictionary<int, string>();
            public Dictionary<string, long> NativeBytes =
                new Dictionary<string, long>(StringComparer.Ordinal);
            public Dictionary<string, long> SourceBytes =
                new Dictionary<string, long>(StringComparer.Ordinal);
            public Dictionary<string, string> NativeContentHashes =
                new Dictionary<string, string>(StringComparer.Ordinal);
        }

        private sealed class Demand
        {
            public HashSet<int> PageIds = new HashSet<int>();
            public HashSet<string> NativeKeys = new HashSet<string>(StringComparer.Ordinal);
            public long SourceBytes;
            public long ResidentBytes;
        }

        private sealed class RmbTotals
        {
            public int Stock;
            public int Atlas;
            public int Native;
            public int Unresolved;
            public List<int> Submissions = new List<int>();
            public string Worst;
            public int WorstSubmission = -1;
        }

        public static PortableRuntimeV2StageDR2FResult LastResult
        {
            get
            {
                if (lastResult == null)
                {
                    string json = SessionState.GetString(SessionResultKey, string.Empty);
                    if (!string.IsNullOrEmpty(json))
                        lastResult = JsonUtility.FromJson<PortableRuntimeV2StageDR2FResult>(json);
                }
                if (lastResult != null)
                {
                    if (string.IsNullOrEmpty(lastResult.D3D11Boundary))
                        lastResult.D3D11Boundary = "Windows Editor D3D11 actual raster proof only; not physical Mali-G31 qualification.";
                    if (string.IsNullOrEmpty(lastResult.GLES3Boundary))
                        lastResult.GLES3Boundary = "GLES3 shader compile/diagnostic path only; no physical Mali-G31 claim.";
                }
                return lastResult;
            }
        }

        [MenuItem(MenuPath)]
        public static void RunFromMenu()
        {
            if (EditorApplication.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("Portable Runtime V2 D-R2F review refused to run in or during Play Mode.");
                return;
            }
            lastResult = RunCanonicalAudit();
            SaveSessionResult(lastResult);
            Debug.Log(lastResult.FormatSummary());
        }

        private static void SaveSessionResult(PortableRuntimeV2StageDR2FResult value)
        {
            if (value != null)
                SessionState.SetString(SessionResultKey, JsonUtility.ToJson(value));
        }

        public static PortableRuntimeV2StageDR2FResult RunCanonicalAudit()
        {
            PortableRuntimeV2StageDR2FResult result = new PortableRuntimeV2StageDR2FResult();
            try
            {
                RequireProofBoundary();
                PortableRuntimeV2StageDR2CResult census =
                    PortableRuntimeV2StageDR2CGlobalCensus.RunCanonicalAudit();
                PortableRuntimeV2StageDR2ACensusResult d2a =
                    PortableRuntimeV2StageDR2ACensus.RunCanonicalDaggerfallR2ACensus();
                BuildPairDataset(census, result);
                AuditStockLifecycle(result);

                List<string> unionCompatibleKeys = GetCompatibleKeys(census, null);
                List<PortableRuntimeV2StageDR2DProofIdentityInput> unionInputs =
                    BuildActualInputs(census, unionCompatibleKeys);
                result.CurrentUnionCap512Proof =
                    PortableRuntimeV2StageDR2DGlobalClosure.RunSyntheticCompatibleAtlasProof(
                        unionInputs,
                        512);
                result.CurrentUnionCap1024Plan =
                    PortableRuntimeV2StageDR2DGlobalClosure.RunSyntheticCompatibleAtlasTopologyOnly(
                        unionInputs,
                        1024);
                BuildRootCause(result, census, result.CurrentUnionCap512Proof);

                List<string> summerKeys = GetSeasonKeys(result.Pairs, true);
                List<string> winterKeys = GetSeasonKeys(result.Pairs, false);
                PortableRuntimeV2StageDR2DAtlasProofResult summer512Plan =
                    RunSeasonTopologyOnly(census, summerKeys, 512);
                PortableRuntimeV2StageDR2DAtlasProofResult winter512Plan =
                    RunSeasonTopologyOnly(census, winterKeys, 512);
                PortableRuntimeV2StageDR2DAtlasProofResult summer1024Plan =
                    RunSeasonTopologyOnly(census, summerKeys, 1024);
                PortableRuntimeV2StageDR2DAtlasProofResult winter1024Plan =
                    RunSeasonTopologyOnly(census, winterKeys, 1024);
                BuildT2Plans(
                    result,
                    census,
                    d2a,
                    summer512Plan,
                    winter512Plan,
                    summer1024Plan,
                    winter1024Plan,
                    summerKeys,
                    winterKeys);

                BuildStableSlots(result, census);
                List<PortableRuntimeV2StageDR2DProofIdentityInput> t1SummerInputs =
                    BuildStableAtlasInputs(result, census, true);
                List<PortableRuntimeV2StageDR2DProofIdentityInput> t1WinterInputs =
                    BuildStableAtlasInputs(result, census, false);
                result.T1SummerCap512Proof =
                    PortableRuntimeV2StageDR2DGlobalClosure.RunSyntheticCompatibleAtlasProof(
                        t1SummerInputs,
                        512);
                result.T1WinterCap512Proof =
                    PortableRuntimeV2StageDR2DGlobalClosure.RunSyntheticCompatibleAtlasProof(
                        t1WinterInputs,
                        512);
                result.T1SummerCap1024Proof =
                    PortableRuntimeV2StageDR2DGlobalClosure.RunSyntheticCompatibleAtlasProof(
                        t1SummerInputs,
                        1024);
                result.T1WinterCap1024Proof =
                    PortableRuntimeV2StageDR2DGlobalClosure.RunSyntheticCompatibleAtlasProof(
                        t1WinterInputs,
                        1024);

                BuildT1Plans(result, census, d2a);
                List<string> t1NativeKeys = GetT1NativeProofKeys(result, census);
                result.T1NativeProof =
                    PortableRuntimeV2StageDR2CNativeProof.RunNativeProofForIdentityKeys(t1NativeKeys);
                result.T1NativeProofExpectedIdentityCount = t1NativeKeys.Count + 1;
                result.T1NativeProofIdentityCount = result.T1NativeProof.Identities.Count;
                result.T1NativeProofDifferentPixels =
                    result.T1NativeProof.DifferentPixels > int.MaxValue
                        ? int.MaxValue
                        : (int)result.T1NativeProof.DifferentPixels;

                result.Gate0RootCause =
                    result.LogicalPairCount == 741 &&
                    result.PreviousD2EReportedRepresentationMismatchCount == 33 &&
                    result.PreviousD2EMissingNativeIndexBindingCount == 33 &&
                    result.CurrentMissingBindingCount == 0 &&
                    result.CurrentUnionCap512Proof != null &&
                    result.CurrentUnionCap512Proof.Executed &&
                    result.CurrentUnionCap512Proof.Passed;
                result.Gate1StockLifecycle =
                    result.StockLocationLifecycleSourceComplete &&
                    result.StockMeshClimateSourceComplete &&
                    result.StockMaterialReaderSourceComplete &&
                    result.StockWorldTimeBoundarySourceComplete;
                result.Gate2PairDataset =
                    result.LogicalPairCount == 741 &&
                    result.DistinctOrderedEffectivePairCount > 0 &&
                    result.DistinctOrderedContentPairCount > 0 &&
                    result.SharedTopologyMismatchCount == 0;
                result.GateT1Physical =
                    result.T1Cap512 != null && result.T1Cap1024 != null &&
                    result.T1Cap512.Passed && result.T1Cap1024.Passed &&
                    result.T1Cap512.TopologyStable && result.T1Cap1024.TopologyStable &&
                    result.T1NativeProof != null && result.T1NativeProof.Executed &&
                    result.T1NativeProof.Passed &&
                    result.T1NativeProofIdentityCount == result.T1NativeProofExpectedIdentityCount &&
                    result.T1StablePairCount == result.LogicalPairCount &&
                    result.T1TopologyMismatchPairCount == 0;
                result.GateT1Bounded = IsT1Bounded(result);
                result.Executed = true;
                SelectDecision(result);
                result.Passed = result.Gate0RootCause && result.Gate1StockLifecycle &&
                    result.Gate2PairDataset && result.GateT1Physical;
                return result;
            }
            catch (Exception exception)
            {
                result.Failure = exception.GetType().Name + ": " + exception.Message;
                result.Decision = "D";
                result.Passed = false;
                return result;
            }
        }

        private static void RequireProofBoundary()
        {
            if (EditorApplication.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("D-R2F requires Play Mode to remain stopped.");
            if (DaggerfallUnity.Settings.AssetInjection)
                throw new InvalidOperationException("D-R2F requires AssetInjection=false.");
            DaggerfallUnity dfUnity = DaggerfallUnity.Instance;
            if (dfUnity == null || !dfUnity.IsReady || dfUnity.ContentReader == null ||
                !dfUnity.ContentReader.IsReady || dfUnity.MeshReader == null ||
                !dfUnity.MeshReader.IsReady)
                throw new InvalidOperationException("D-R2F Daggerfall readers must be ready.");
        }

        private static void BuildPairDataset(
            PortableRuntimeV2StageDR2CResult census,
            PortableRuntimeV2StageDR2FResult result)
        {
            Dictionary<string, PortableRuntimeV2StageDR2CIdentity> identities =
                BuildIdentityIndex(census);
            HashSet<string> effectivePairs = new HashSet<string>(StringComparer.Ordinal);
            HashSet<string> contentPairs = new HashSet<string>(StringComparer.Ordinal);
            HashSet<string> unchanged = new HashSet<string>(StringComparer.Ordinal);
            HashSet<string> changed = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < census.SeasonalPairs.Count; i++)
            {
                PortableRuntimeV2StageDR2CSeasonalPair sourcePair = census.SeasonalPairs[i];
                PortableRuntimeV2StageDR2CIdentity summer = identities[sourcePair.SummerKey];
                PortableRuntimeV2StageDR2CIdentity winter = identities[sourcePair.WinterKey];
                PortableRuntimeV2StageDR2FPair pair = new PortableRuntimeV2StageDR2FPair
                {
                    PairKey = sourcePair.SourceKey + "|" + sourcePair.Climate,
                    SourceKey = sourcePair.SourceKey,
                    Climate = sourcePair.Climate,
                    SummerKey = sourcePair.SummerKey,
                    WinterKey = sourcePair.WinterKey,
                    SummerContentHash = sourcePair.SummerContentHash,
                    WinterContentHash = sourcePair.WinterContentHash,
                    SummerContract = BuildTopologyContract(summer),
                    WinterContract = BuildTopologyContract(winter),
                    SummerFixedRect = summer.FixedRectExact,
                    WinterFixedRect = winter.FixedRectExact,
                };
                pair.SharedTopologyEqual = string.Equals(
                    pair.SummerContract,
                    pair.WinterContract,
                    StringComparison.Ordinal);
                pair.SharedContract = pair.SharedTopologyEqual
                    ? pair.SummerContract
                    : pair.SummerContract + " <> " + pair.WinterContract;
                pair.OrderedPairSignature = pair.SummerKey + " -> " + pair.WinterKey;
                pair.OrderedContentSignature = string.Format(
                    CultureInfo.InvariantCulture,
                    "0x{0:X16}->0x{1:X16}|{2}",
                    pair.SummerContentHash,
                    pair.WinterContentHash,
                    pair.SharedContract);
                pair.ContentChanged = pair.SummerContentHash != pair.WinterContentHash ||
                    !string.Equals(pair.SummerKey, pair.WinterKey, StringComparison.Ordinal);
                result.Pairs.Add(pair);
                effectivePairs.Add(pair.OrderedPairSignature);
                contentPairs.Add(pair.OrderedContentSignature);
                if (pair.ContentChanged)
                {
                    changed.Add(pair.OrderedContentSignature);
                    result.ChangedLogicalPairCount++;
                }
                else
                {
                    unchanged.Add(pair.OrderedContentSignature);
                    result.UnchangedLogicalPairCount++;
                }
                if (!pair.SharedTopologyEqual)
                    result.SharedTopologyMismatchCount++;
                if (summer.Width != winter.Width || summer.Height != winter.Height)
                    result.DimensionMismatchCount++;
                if (summer.MipmapCount != winter.MipmapCount ||
                    summer.MaximumLod != winter.MaximumLod)
                    result.MipMismatchCount++;
                if (summer.WrapMode != winter.WrapMode ||
                    summer.FilterMode != winter.FilterMode ||
                    summer.IsSrgb != winter.IsSrgb)
                    result.SamplingMismatchCount++;
                if (summer.AlphaClass != winter.AlphaClass)
                    result.AlphaMismatchCount++;
                if (summer.Frame != winter.Frame)
                    result.AnimationMismatchCount++;
            }
            result.LogicalPairCount = result.Pairs.Count;
            result.DistinctOrderedEffectivePairCount = effectivePairs.Count;
            result.DistinctOrderedContentPairCount = contentPairs.Count;
            result.DistinctUnchangedSignatureCount = unchanged.Count;
            result.DistinctChangedSignatureCount = changed.Count;
            result.Pairs.Sort(delegate (PortableRuntimeV2StageDR2FPair left, PortableRuntimeV2StageDR2FPair right)
            {
                return string.CompareOrdinal(left.PairKey, right.PairKey);
            });
        }

        private static void BuildStableSlots(
            PortableRuntimeV2StageDR2FResult result,
            PortableRuntimeV2StageDR2CResult census)
        {
            Dictionary<string, PortableRuntimeV2StageDR2FStableSlot> bySignature =
                new Dictionary<string, PortableRuntimeV2StageDR2FStableSlot>(StringComparer.Ordinal);
            Dictionary<string, PortableRuntimeV2StageDR2CIdentity> identities =
                BuildIdentityIndex(census);
            for (int i = 0; i < result.Pairs.Count; i++)
            {
                PortableRuntimeV2StageDR2FPair pair = result.Pairs[i];
                string representation = pair.SummerFixedRect && pair.WinterFixedRect &&
                    pair.SharedTopologyEqual ? "atlas" : "native";
                string signature = representation + "|" + pair.OrderedContentSignature;
                PortableRuntimeV2StageDR2FStableSlot slot;
                if (!bySignature.TryGetValue(signature, out slot))
                {
                    ulong signatureHash = PortableRuntimeV2StageDR2CRules.HashStrings(
                        new List<string> { signature });
                    slot = new PortableRuntimeV2StageDR2FStableSlot
                    {
                        StableSlotKey = string.Format(
                            CultureInfo.InvariantCulture,
                            "d2f-stable-{0:X16}",
                            signatureHash),
                        Signature = signature,
                        SummerKey = pair.SummerKey,
                        WinterKey = pair.WinterKey,
                        SummerContentHash = pair.SummerContentHash,
                        WinterContentHash = pair.WinterContentHash,
                        Contract = pair.SharedContract,
                        IsAtlas = representation == "atlas",
                        PairCount = 0,
                        SummerSourceBytes = SourceBytes(identities[pair.SummerKey]),
                        WinterSourceBytes = SourceBytes(identities[pair.WinterKey]),
                    };
                    bySignature.Add(signature, slot);
                }
                slot.PairCount++;
                pair.StableSlotKey = slot.StableSlotKey;
            }
            result.StableSlots = new List<PortableRuntimeV2StageDR2FStableSlot>(bySignature.Values);
            result.StableSlots.Sort(delegate (
                PortableRuntimeV2StageDR2FStableSlot left,
                PortableRuntimeV2StageDR2FStableSlot right)
            {
                return string.CompareOrdinal(left.StableSlotKey, right.StableSlotKey);
            });
            result.T1StableSlotCount = result.StableSlots.Count;
            result.T1AtlasSlotCount = result.StableSlots.Count(x => x.IsAtlas);
            result.T1NativeSlotCount = result.StableSlots.Count(x => !x.IsAtlas);
            result.T1PromotedCompatibleSideCount = 0;
            for (int i = 0; i < result.StableSlots.Count; i++)
            {
                PortableRuntimeV2StageDR2FStableSlot slot = result.StableSlots[i];
                if (!slot.IsAtlas)
                {
                    if (identities[slot.SummerKey].FixedRectExact)
                        result.T1PromotedCompatibleSideCount++;
                    if (identities[slot.WinterKey].FixedRectExact)
                        result.T1PromotedCompatibleSideCount++;
                }
            }
        }

        private static void BuildRootCause(
            PortableRuntimeV2StageDR2FResult result,
            PortableRuntimeV2StageDR2CResult census,
            PortableRuntimeV2StageDR2DAtlasProofResult proof)
        {
            Dictionary<string, CurrentBinding> bindings =
                new Dictionary<string, CurrentBinding>(StringComparer.Ordinal);
            for (int i = 0; i < proof.PhysicalPages.Count; i++)
            {
                PortableRuntimeV2StageDR2DPhysicalPage page = proof.PhysicalPages[i];
                if (page.Impossible)
                    continue;
                for (int e = 0; e < page.Entries.Count; e++)
                {
                    PortableRuntimeV2StageDR2DPhysicalEntry entry = page.Entries[e];
                    bindings[entry.IdentityKey] = new CurrentBinding
                    {
                        IsAtlas = true,
                        PageId = page.PageId,
                        SlotId = entry.EntryIndex,
                        ContentX = entry.ContentX,
                        ContentY = entry.ContentY,
                        PaddedX = entry.PaddedX,
                        PaddedY = entry.PaddedY,
                        PaddedWidth = entry.PaddedWidth,
                        PaddedHeight = entry.PaddedHeight,
                    };
                }
            }
            for (int i = 0; i < census.Identities.Count; i++)
            {
                PortableRuntimeV2StageDR2CIdentity identity = census.Identities[i];
                if (!identity.FixedRectExact)
                    bindings[identity.Key] = new CurrentBinding { IsAtlas = false };
            }
            for (int i = 0; i < result.Pairs.Count; i++)
            {
                PortableRuntimeV2StageDR2FPair pair = result.Pairs[i];
                if (!pair.SummerFixedRect || !pair.WinterFixedRect)
                {
                    // This reproduces the literal D-R2E comparison bug:
                    // native bindings were emitted into SlotBindings but were
                    // not inserted into BindingIndex.ByIdentity, so the
                    // seasonal TryGetBinding call reported them as a
                    // representation mismatch.
                    result.PreviousD2EReportedRepresentationMismatchCount++;
                    result.PreviousD2EMissingNativeIndexBindingCount++;
                }
                CurrentBinding summer;
                CurrentBinding winter;
                bool hasSummer = bindings.TryGetValue(pair.SummerKey, out summer);
                bool hasWinter = bindings.TryGetValue(pair.WinterKey, out winter);
                bool mismatch = false;
                if (!hasSummer || !hasWinter)
                {
                    result.CurrentMissingBindingCount++;
                    result.CurrentRepresentationMismatchCount++;
                    mismatch = true;
                    AddMismatchExample(result, "missing-binding", pair, "binding absent");
                }
                else
                {
                    if (summer.IsAtlas != winter.IsAtlas)
                    {
                        result.CurrentRepresentationMismatchCount++;
                        result.CurrentNativeAtlasMismatchCount++;
                        mismatch = true;
                        AddMismatchExample(
                            result,
                            "representation-native-vs-atlas",
                            pair,
                            string.Format(
                                CultureInfo.InvariantCulture,
                                "summer={0} winter={1}",
                                summer.IsAtlas ? "atlas" : "native",
                                winter.IsAtlas ? "atlas" : "native"));
                    }
                    if (summer.IsAtlas && winter.IsAtlas && summer.PageId != winter.PageId)
                    {
                        result.CurrentPageMismatchCount++;
                        mismatch = true;
                    }
                    if (summer.SlotId != winter.SlotId)
                    {
                        result.CurrentSlotMismatchCount++;
                        mismatch = true;
                    }
                    if (summer.ContentX != winter.ContentX || summer.ContentY != winter.ContentY ||
                        summer.PaddedX != winter.PaddedX || summer.PaddedY != winter.PaddedY ||
                        summer.PaddedWidth != winter.PaddedWidth ||
                        summer.PaddedHeight != winter.PaddedHeight)
                    {
                        result.CurrentRectMismatchCount++;
                        mismatch = true;
                    }
                    if (summer.IsAtlas && winter.IsAtlas && summer.PageId != winter.PageId &&
                        summer.SlotId == winter.SlotId && SameRect(summer, winter))
                    {
                        result.PageOnlyMismatchCount++;
                        AddMismatchExample(result, "page-only", pair, "slot-and-rect-equal");
                    }
                    else if (summer.IsAtlas && winter.IsAtlas && summer.PageId != winter.PageId &&
                        (summer.SlotId != winter.SlotId || !SameRect(summer, winter)))
                    {
                        result.PageAndSlotOrRectMismatchCount++;
                        AddMismatchExample(result, "page-and-slot-or-rect", pair, "page plus placement changed");
                    }
                }
                if (mismatch)
                {
                    result.CurrentTopologyChangingPairCount++;
                    if (pair.ContentChanged)
                    {
                        result.CurrentChangedContentTopologyChangingPairCount++;
                        AddMismatchExample(result, "changed-content-topology", pair, "effective key/hash changed");
                    }
                    else
                    {
                        result.CurrentUnchangedContentTopologyChangingPairCount++;
                        AddMismatchExample(result, "unchanged-content-topology", pair, "no content/key change");
                    }
                }
            }
        }

        private static void BuildT1Plans(
            PortableRuntimeV2StageDR2FResult result,
            PortableRuntimeV2StageDR2CResult census,
            PortableRuntimeV2StageDR2ACensusResult d2a)
        {
            PlanSide summer512 = BuildStableSide(
                result.T1SummerCap512Proof,
                result.StableSlots,
                true,
                census);
            PlanSide winter512 = BuildStableSide(
                result.T1WinterCap512Proof,
                result.StableSlots,
                false,
                census);
            PlanSide summer1024 = BuildStableSide(
                result.T1SummerCap1024Proof,
                result.StableSlots,
                true,
                census);
            PlanSide winter1024 = BuildStableSide(
                result.T1WinterCap1024Proof,
                result.StableSlots,
                false,
                census);
            Dictionary<string, string> summerResources = BuildPairResourceMap(result.Pairs, true, true);
            Dictionary<string, string> winterResources = BuildPairResourceMap(result.Pairs, false, true);
            result.T1Cap512 = BuildPlanStats(
                "T1 stable seasonal-pair",
                512,
                result.StableSlots,
                summer512,
                winter512,
                result.Pairs,
                summerResources,
                winterResources,
                census,
                d2a,
                true);
            result.T1Cap1024 = BuildPlanStats(
                "T1 stable seasonal-pair",
                1024,
                result.StableSlots,
                summer1024,
                winter1024,
                result.Pairs,
                summerResources,
                winterResources,
                census,
                d2a,
                true);
            CompareT1Topology(result, result.T1Cap512, result.T1SummerCap512Proof, result.T1WinterCap512Proof);
            CompareT1Topology(result, result.T1Cap1024, result.T1SummerCap1024Proof, result.T1WinterCap1024Proof);
            result.T1StablePairCount = result.LogicalPairCount - result.T1TopologyMismatchPairCount;
            result.T1ChangedContentStableTopologyPairCount = result.ChangedLogicalPairCount;
            result.T1UnchangedContentStableTopologyPairCount = result.UnchangedLogicalPairCount;
        }

        private static void BuildT2Plans(
            PortableRuntimeV2StageDR2FResult result,
            PortableRuntimeV2StageDR2CResult census,
            PortableRuntimeV2StageDR2ACensusResult d2a,
            PortableRuntimeV2StageDR2DAtlasProofResult summer512Plan,
            PortableRuntimeV2StageDR2DAtlasProofResult winter512Plan,
            PortableRuntimeV2StageDR2DAtlasProofResult summer1024Plan,
            PortableRuntimeV2StageDR2DAtlasProofResult winter1024Plan,
            IList<string> summerKeys,
            IList<string> winterKeys)
        {
            PlanSide summer512 = BuildActualSide(summer512Plan, summerKeys, census);
            PlanSide winter512 = BuildActualSide(winter512Plan, winterKeys, census);
            PlanSide summer1024 = BuildActualSide(summer1024Plan, summerKeys, census);
            PlanSide winter1024 = BuildActualSide(winter1024Plan, winterKeys, census);
            Dictionary<string, string> summerResources = BuildPairResourceMap(result.Pairs, true, false);
            Dictionary<string, string> winterResources = BuildPairResourceMap(result.Pairs, false, false);
            result.T2Cap512 = BuildPlanStats(
                "T2 independent seasonal sets (model)",
                512,
                null,
                summer512,
                winter512,
                result.Pairs,
                summerResources,
                winterResources,
                census,
                d2a,
                false);
            result.T2Cap1024 = BuildPlanStats(
                "T2 independent seasonal sets (model)",
                1024,
                null,
                summer1024,
                winter1024,
                result.Pairs,
                summerResources,
                winterResources,
                census,
                d2a,
                false);
        }

        private static PortableRuntimeV2StageDR2FPlanStats BuildPlanStats(
            string label,
            int cap,
            IList<PortableRuntimeV2StageDR2FStableSlot> stableSlots,
            PlanSide summer,
            PlanSide winter,
            IList<PortableRuntimeV2StageDR2FPair> pairs,
            Dictionary<string, string> summerResources,
            Dictionary<string, string> winterResources,
            PortableRuntimeV2StageDR2CResult census,
            PortableRuntimeV2StageDR2ACensusResult d2a,
            bool stableTopology)
        {
            PortableRuntimeV2StageDR2FPlanStats stats = new PortableRuntimeV2StageDR2FPlanStats
            {
                Label = label,
                PageCap = cap,
                Executed = summer != null && winter != null &&
                    summer.Atlas != null && winter.Atlas != null &&
                    summer.Atlas.Executed && winter.Atlas.Executed,
                StableSlotCount = stableSlots == null ? 0 : stableSlots.Count,
                SummerAtlasSlotCount = summer == null ? 0 : summer.PageByResource.Count,
                WinterAtlasSlotCount = winter == null ? 0 : winter.PageByResource.Count,
                SummerNativeSlotCount = summer == null ? 0 : summer.NativeBytes.Count,
                WinterNativeSlotCount = winter == null ? 0 : winter.NativeBytes.Count,
                SummerPageCount = summer == null || summer.Atlas == null ? 0 : summer.Atlas.PageCount,
                WinterPageCount = winter == null || winter.Atlas == null ? 0 : winter.Atlas.PageCount,
                SummerImpossiblePages = summer == null || summer.Atlas == null ? 0 : summer.Atlas.ImpossiblePageCount,
                WinterImpossiblePages = winter == null || winter.Atlas == null ? 0 : winter.Atlas.ImpossiblePageCount,
                SummerPageEntryCount = summer == null || summer.Atlas == null ? 0 : summer.Atlas.PageEntryCount,
                WinterPageEntryCount = winter == null || winter.Atlas == null ? 0 : winter.Atlas.PageEntryCount,
                SummerAtlasBytes = SumAllPageBytes(summer),
                WinterAtlasBytes = SumAllPageBytes(winter),
                SummerNativeBytes = SumNativeBytes(summer),
                WinterNativeBytes = SumNativeBytes(winter),
                SummerSourceMipDifferentTexels = summer == null || summer.Atlas == null ? -1L : summer.Atlas.SourceMipDifferentTexels,
                WinterSourceMipDifferentTexels = winter == null || winter.Atlas == null ? -1L : winter.Atlas.SourceMipDifferentTexels,
                SummerRasterDifferentPixels = summer == null || summer.Atlas == null ? -1L : summer.Atlas.RasterDifferentPixels,
                WinterRasterDifferentPixels = winter == null || winter.Atlas == null ? -1L : winter.Atlas.RasterDifferentPixels,
                SummerBoundaryDifferentPixels = summer == null || summer.Atlas == null ? -1L : summer.Atlas.BoundaryDifferentPixels,
                WinterBoundaryDifferentPixels = winter == null || winter.Atlas == null ? -1L : winter.Atlas.BoundaryDifferentPixels,
                SummerTerminalDifferentPixels = summer == null || summer.Atlas == null ? -1L : summer.Atlas.TerminalDifferentPixels,
                WinterTerminalDifferentPixels = winter == null || winter.Atlas == null ? -1L : winter.Atlas.TerminalDifferentPixels,
                SummerGradientDifferentPixels = summer == null || summer.Atlas == null ? -1L : summer.Atlas.GradientDifferentPixels,
                WinterGradientDifferentPixels = winter == null || winter.Atlas == null ? -1L : winter.Atlas.GradientDifferentPixels,
                SummerSyntheticCrossEntryContamination = summer == null || summer.Atlas == null ? -1L : summer.Atlas.SyntheticCrossEntryContamination,
                WinterSyntheticCrossEntryContamination = winter == null || winter.Atlas == null ? -1L : winter.Atlas.SyntheticCrossEntryContamination,
                SummerTopologyHash = summer == null || summer.Atlas == null ? null : summer.Atlas.PageTopologyHash,
                WinterTopologyHash = winter == null || winter.Atlas == null ? null : winter.Atlas.PageTopologyHash,
                SummerContentPlanHash = summer == null || summer.Atlas == null ? null : summer.Atlas.PagePlanHash,
                WinterContentPlanHash = winter == null || winter.Atlas == null ? null : winter.Atlas.PagePlanHash,
            };
            stats.SummerMultiEntryPages = CountMultiEntryPages(summer);
            stats.WinterMultiEntryPages = CountMultiEntryPages(winter);
            stats.SummerResidentBytes = stats.SummerAtlasBytes + stats.SummerNativeBytes;
            stats.WinterResidentBytes = stats.WinterAtlasBytes + stats.WinterNativeBytes;
            stats.SummerSourceMipBytes = SumSourceBytes(summer);
            stats.WinterSourceMipBytes = SumSourceBytes(winter);
            stats.TopologyStable = stableTopology || SamePlanTopology(summer, winter);
            stats.OfflinePayloadBytes = ComputeOfflinePayload(summer, winter);
            if (stableTopology)
            {
                stats.SummerToWinterTransitionPeakBytes = ComputeTransitionPeak(summer, winter);
                stats.WinterToSummerTransitionPeakBytes = ComputeTransitionPeak(winter, summer);
            }
            else
            {
                stats.SummerToWinterTransitionPeakBytes = stats.SummerResidentBytes + stats.WinterResidentBytes;
                stats.WinterToSummerTransitionPeakBytes = stats.WinterResidentBytes + stats.SummerResidentBytes;
            }
            FillDemandAccounting(
                stats,
                pairs,
                summerResources,
                winterResources,
                summer,
                winter,
                census,
                d2a);
            stats.Passed = stats.Executed && stats.SummerImpossiblePages == 0 &&
                stats.WinterImpossiblePages == 0;
            return stats;
        }

        private static void FillDemandAccounting(
            PortableRuntimeV2StageDR2FPlanStats stats,
            IList<PortableRuntimeV2StageDR2FPair> pairs,
            Dictionary<string, string> summerResources,
            Dictionary<string, string> winterResources,
            PlanSide summer,
            PlanSide winter,
            PortableRuntimeV2StageDR2CResult census,
            PortableRuntimeV2StageDR2ACensusResult d2a)
        {
            PortableRuntimeV2StageDR2CLocationUse daggerfall = FindCanonicalLocation(census);
            Demand daggerfallSummer = BuildDemand(
                daggerfall == null ? null : daggerfall.SeasonalPairKeys,
                summerResources,
                summer);
            Demand daggerfallWinter = BuildDemand(
                daggerfall == null ? null : daggerfall.SeasonalPairKeys,
                winterResources,
                winter);
            stats.DaggerfallSummerPageCount = daggerfallSummer.PageIds.Count;
            stats.DaggerfallWinterPageCount = daggerfallWinter.PageIds.Count;
            stats.DaggerfallSummerNativeSlotCount = daggerfallSummer.NativeKeys.Count;
            stats.DaggerfallWinterNativeSlotCount = daggerfallWinter.NativeKeys.Count;
            stats.DaggerfallSummerAtlasBytes = SumPageIds(summer, daggerfallSummer.PageIds);
            stats.DaggerfallWinterAtlasBytes = SumPageIds(winter, daggerfallWinter.PageIds);
            stats.DaggerfallSummerNativeBytes = SumNativeKeys(summer, daggerfallSummer.NativeKeys);
            stats.DaggerfallWinterNativeBytes = SumNativeKeys(winter, daggerfallWinter.NativeKeys);
            stats.DaggerfallSummerResidentBytes = stats.DaggerfallSummerAtlasBytes + stats.DaggerfallSummerNativeBytes;
            stats.DaggerfallWinterResidentBytes = stats.DaggerfallWinterAtlasBytes + stats.DaggerfallWinterNativeBytes;
            stats.DaggerfallSummerSourceMipBytes = daggerfallSummer.SourceBytes;
            stats.DaggerfallWinterSourceMipBytes = daggerfallWinter.SourceBytes;
            stats.DaggerfallSummerAmplification = daggerfallSummer.SourceBytes == 0
                ? 0d
                : stats.DaggerfallSummerResidentBytes / (double)daggerfallSummer.SourceBytes;
            stats.DaggerfallWinterAmplification = daggerfallWinter.SourceBytes == 0
                ? 0d
                : stats.DaggerfallWinterResidentBytes / (double)daggerfallWinter.SourceBytes;
            if (stats.TopologyStable)
            {
                stats.DaggerfallSummerToWinterPeakBytes = ComputeDemandTransitionPeak(
                    daggerfallSummer,
                    daggerfallWinter,
                    summer,
                    winter);
                stats.DaggerfallWinterToSummerPeakBytes = ComputeDemandTransitionPeak(
                    daggerfallWinter,
                    daggerfallSummer,
                    winter,
                    summer);
            }
            else
            {
                stats.DaggerfallSummerToWinterPeakBytes =
                    stats.DaggerfallSummerResidentBytes + stats.DaggerfallWinterResidentBytes;
                stats.DaggerfallWinterToSummerPeakBytes =
                    stats.DaggerfallWinterResidentBytes + stats.DaggerfallSummerResidentBytes;
            }

            string climate = daggerfall == null || string.IsNullOrEmpty(daggerfall.Climate)
                ? TemperateClimateName
                : daggerfall.Climate;
            RmbTotals full = BuildRmbTotals(
                d2a,
                PortableRuntimeV2StageDR1RendererCoverage.FullyCoverable,
                climate,
                summerResources,
                summer);
            stats.FullStockCandidateBuckets = full.Stock;
            stats.FullAtlasSubmissions = full.Atlas;
            stats.FullNativeSubmissions = full.Native;
            stats.FullH1Submissions = full.Atlas + full.Native;
            stats.FullReduction = stats.FullStockCandidateBuckets - stats.FullH1Submissions;
            stats.FullReductionPercent = stats.FullStockCandidateBuckets == 0
                ? 0d
                : stats.FullReduction / (double)stats.FullStockCandidateBuckets;
            ApplyDistribution(
                full.Submissions,
                out stats.FullMinimumSubmissions,
                out stats.FullMedianSubmissions,
                out stats.FullMeanSubmissions,
                out stats.FullP90Submissions,
                out stats.FullP95Submissions,
                out stats.FullMaximumSubmissions,
                out stats.FullWorstRmb,
                full.Worst);
            stats.WholeCityProjectedSubmissions = 1192 - stats.FullStockCandidateBuckets + stats.FullH1Submissions;
            stats.WholeCityReduction = 1192 - stats.WholeCityProjectedSubmissions;
            stats.WholeCityReductionPercent = stats.WholeCityReduction / 1192d;

            RmbTotals partial = BuildRmbTotals(
                d2a,
                PortableRuntimeV2StageDR1RendererCoverage.PartiallyCoverable,
                climate,
                summerResources,
                summer);
            stats.PartialStockCandidateBuckets = partial.Stock;
            stats.PartialAtlasSubmissions = partial.Atlas;
            stats.PartialNativeSubmissions = partial.Native;
            stats.PartialH1Submissions = partial.Atlas + partial.Native;
            stats.PartialSuppressionCredit = 0;
            ApplyDistribution(
                partial.Submissions,
                out stats.PartialMinimumSubmissions,
                out stats.PartialMedianSubmissions,
                out stats.PartialMeanSubmissions,
                out stats.PartialP90Submissions,
                out stats.PartialP95Submissions,
                out stats.PartialMaximumSubmissions,
                out stats.PartialWorstRmb,
                partial.Worst);

            List<long> resident = new List<long>(census.Locations.Count);
            List<double> amplification = new List<double>(census.Locations.Count);
            long maximumResident = -1;
            double maximumAmplification = -1d;
            string worstResident = "none";
            string worstAmplification = "none";
            for (int i = 0; i < census.Locations.Count; i++)
            {
                PortableRuntimeV2StageDR2CLocationUse location = census.Locations[i];
                Demand demand = BuildDemand(location.SeasonalPairKeys, summerResources, summer);
                resident.Add(demand.ResidentBytes);
                double ratio = demand.SourceBytes == 0
                    ? 0d
                    : demand.ResidentBytes / (double)demand.SourceBytes;
                amplification.Add(ratio);
                string name = FormatLocation(location);
                if (demand.ResidentBytes > maximumResident)
                {
                    maximumResident = demand.ResidentBytes;
                    worstResident = name;
                }
                if (ratio > maximumAmplification)
                {
                    maximumAmplification = ratio;
                    worstAmplification = name;
                }
                if (demand.SourceBytes == 0)
                    stats.UnresolvedDemandReferences++;
            }
            stats.ResidencyLocationCount = resident.Count;
            ApplyLongDistribution(
                resident,
                out stats.ResidencyMinimumBytes,
                out stats.ResidencyMedianBytes,
                out stats.ResidencyMeanBytes,
                out stats.ResidencyP90Bytes,
                out stats.ResidencyP95Bytes,
                out stats.ResidencyP99Bytes,
                out stats.ResidencyMaximumBytes);
            ApplyDoubleDistribution(
                amplification,
                out stats.AmplificationMedian,
                out stats.AmplificationP95,
                out stats.AmplificationP99,
                out stats.AmplificationMaximum);
            stats.WorstResidentLocation = worstResident;
            stats.WorstAmplificationLocation = worstAmplification;
        }

        private static RmbTotals BuildRmbTotals(
            PortableRuntimeV2StageDR2ACensusResult d2a,
            PortableRuntimeV2StageDR1RendererCoverage coverage,
            string climate,
            Dictionary<string, string> pairResources,
            PlanSide side)
        {
            RmbTotals totals = new RmbTotals();
            for (int i = 0; i < d2a.Rmbs.Count; i++)
            {
                PortableRuntimeV2StageDR2ARmbProjection rmb = d2a.Rmbs[i];
                if (rmb.RendererCoverage != coverage)
                    continue;
                totals.Stock += rmb.CandidateBucketCount;
                HashSet<int> pages = new HashSet<int>();
                HashSet<string> native = new HashSet<string>(StringComparer.Ordinal);
                int unresolved = 0;
                for (int k = 0; k < rmb.CandidateTextureIdentityKeys.Count; k++)
                {
                    string rawKey;
                    if (!TryParseD2AIdentityKey(rmb.CandidateTextureIdentityKeys[k], out rawKey))
                    {
                        unresolved++;
                        continue;
                    }
                    string pairKey = rawKey + "|" + climate;
                    string resourceKey;
                    if (pairResources == null || !pairResources.TryGetValue(pairKey, out resourceKey))
                    {
                        unresolved++;
                        continue;
                    }
                    int pageId;
                    if (side.PageByResource.TryGetValue(resourceKey, out pageId))
                        pages.Add(pageId);
                    else if (side.NativeBytes.ContainsKey(resourceKey))
                        native.Add(resourceKey);
                    else
                        unresolved++;
                }
                int submissions = pages.Count + native.Count;
                totals.Atlas += pages.Count;
                totals.Native += native.Count;
                totals.Unresolved += unresolved;
                totals.Submissions.Add(submissions);
                if (submissions > totals.WorstSubmission)
                {
                    totals.Worst = rmb.RmbIdentity;
                    totals.WorstSubmission = submissions;
                }
            }
            return totals;
        }

        private static void CompareT1Topology(
            PortableRuntimeV2StageDR2FResult result,
            PortableRuntimeV2StageDR2FPlanStats stats,
            PortableRuntimeV2StageDR2DAtlasProofResult summer,
            PortableRuntimeV2StageDR2DAtlasProofResult winter)
        {
            if (summer == null || winter == null)
                return;
            int pageMismatch = 0;
            int slotMismatch = 0;
            int rectMismatch = 0;
            int dimensionMismatch = 0;
            if (summer.PageCount != winter.PageCount)
                pageMismatch++;
            int pageCount = Math.Min(summer.PhysicalPages.Count, winter.PhysicalPages.Count);
            for (int i = 0; i < pageCount; i++)
            {
                PortableRuntimeV2StageDR2DPhysicalPage left = summer.PhysicalPages[i];
                PortableRuntimeV2StageDR2DPhysicalPage right = winter.PhysicalPages[i];
                if (left.ClassKey != right.ClassKey || left.Dimension != right.Dimension ||
                    left.PhysicalMipmapCount != right.PhysicalMipmapCount ||
                    left.TerminalLod != right.TerminalLod)
                    dimensionMismatch++;
                if (left.TopologyHash != right.TopologyHash)
                    pageMismatch++;
                int entryCount = Math.Min(left.Entries.Count, right.Entries.Count);
                if (left.Entries.Count != right.Entries.Count)
                    slotMismatch++;
                for (int e = 0; e < entryCount; e++)
                {
                    PortableRuntimeV2StageDR2DPhysicalEntry a = left.Entries[e];
                    PortableRuntimeV2StageDR2DPhysicalEntry b = right.Entries[e];
                    if (a.IdentityKey != b.IdentityKey || a.EntryIndex != b.EntryIndex)
                        slotMismatch++;
                    if (a.ContentX != b.ContentX || a.ContentY != b.ContentY ||
                        a.PaddedX != b.PaddedX || a.PaddedY != b.PaddedY ||
                        a.PaddedWidth != b.PaddedWidth || a.PaddedHeight != b.PaddedHeight)
                        rectMismatch++;
                }
            }
            stats.PageTopologyMismatchCount = pageMismatch;
            stats.SlotTopologyMismatchCount = slotMismatch;
            stats.RectTopologyMismatchCount = rectMismatch;
            stats.DimensionTopologyMismatchCount = dimensionMismatch;
            stats.TopologyStable = pageMismatch == 0 && slotMismatch == 0 &&
                rectMismatch == 0 && dimensionMismatch == 0;
            result.T1TopologyMismatchPairCount = Math.Max(
                result.T1TopologyMismatchPairCount,
                stats.TopologyStable ? 0 : result.LogicalPairCount - result.T1StablePairCount);
        }

        private static bool IsT1Bounded(PortableRuntimeV2StageDR2FResult result)
        {
            if (result.T1Cap512 == null || result.T1Cap1024 == null || !result.GateT1Physical)
                return false;
            PortableRuntimeV2StageDR2FPlanStats t1 = result.T1Cap512;
            PortableRuntimeV2StageDR2FPlanStats t2 = result.T2Cap512;
            if (t1.SummerPageCount > 256 || t1.WinterPageCount > 256)
                return false;
            if (t2 != null && t2.SummerResidentBytes > 0 &&
                t1.SummerResidentBytes > t2.SummerResidentBytes * 2L)
                return false;
            if (t1.SummerToWinterTransitionPeakBytes > t1.SummerResidentBytes * 2L + 1L)
                return false;
            return true;
        }

        private static void SelectDecision(PortableRuntimeV2StageDR2FResult result)
        {
            if (!result.Gate0RootCause || !result.Gate1StockLifecycle || !result.Gate2PairDataset)
            {
                result.Decision = "D";
                result.DecisionReason = "A required D-R2F evidence gate did not close.";
            }
            else if (result.GateT1Physical && result.GateT1Bounded)
            {
                result.Decision = "A";
                result.DecisionReason = "T1 physical topology/content proof closed for both caps and its measured cap-512 resident/transition bounds stayed within the audit envelope.";
            }
            else
            {
                result.Decision = "D";
                result.DecisionReason = "T1 is not yet sufficiently bounded/proven for an architectural selection; T2 remains a model only in this audit.";
            }
        }

        private static void AuditStockLifecycle(PortableRuntimeV2StageDR2FResult result)
        {
            string location = ReadProjectSource("Scripts/Internal/DaggerfallLocation.cs");
            string mesh = ReadProjectSource("Scripts/Internal/DaggerfallMesh.cs");
            string material = ReadProjectSource("Scripts/MaterialReader.cs");
            string time = ReadProjectSource("Scripts/Internal/WorldTime.cs");
            result.StockLocationLifecycleSourceComplete =
                ContainsAll(location, "lastSeason", "ApplyTimeAndSpace", "ApplyClimateSettings", "void Update()");
            result.StockMeshClimateSourceComplete =
                ContainsAll(mesh, "SetClimate", "sharedMaterials", "defaultTextures");
            result.StockMaterialReaderSourceComplete =
                ContainsAll(material, "ChangeClimate", "ClimateSwaps.ApplyClimate", "GetCachedMaterial");
            result.StockHasDedicatedSeasonEvent =
                time.IndexOf("SeasonChanged", StringComparison.OrdinalIgnoreCase) >= 0 ||
                time.IndexOf("OnSeason", StringComparison.OrdinalIgnoreCase) >= 0;
            result.StockWorldTimeBoundarySourceComplete =
                ContainsAll(time, "OnNewHour", "OnNewDay", "OnNewMonth") &&
                !result.StockHasDedicatedSeasonEvent;
            result.StockLifecycleSummary =
                "DaggerfallLocation.Update polls WorldTime.Now.SeasonValue and city-light state; ApplyTimeAndSpace calls ApplyClimateSettings; DaggerfallMesh.SetClimate replaces MeshRenderer.sharedMaterials through MaterialReader.ChangeClimate; no exterior geometry reconstruction is present; WorldTime exposes hour/day/month/year/city-light boundaries but no dedicated season event.";
        }

        private static string ReadProjectSource(string relativePath)
        {
            string path = Path.Combine(Application.dataPath, relativePath.Replace('/', Path.DirectorySeparatorChar));
            return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        }

        private static bool ContainsAll(string source, params string[] values)
        {
            if (string.IsNullOrEmpty(source))
                return false;
            for (int i = 0; i < values.Length; i++)
                if (source.IndexOf(values[i], StringComparison.Ordinal) < 0)
                    return false;
            return true;
        }

        private static PortableRuntimeV2StageDR2DAtlasProofResult RunSeasonTopologyOnly(
            PortableRuntimeV2StageDR2CResult census,
            IList<string> keys,
            int pageCap)
        {
            return PortableRuntimeV2StageDR2DGlobalClosure.RunSyntheticCompatibleAtlasTopologyOnly(
                BuildActualInputs(census, keys),
                pageCap);
        }

        private static List<string> GetCompatibleKeys(
            PortableRuntimeV2StageDR2CResult census,
            bool? summer)
        {
            HashSet<string> keys = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < census.Identities.Count; i++)
            {
                PortableRuntimeV2StageDR2CIdentity identity = census.Identities[i];
                if (!identity.FixedRectExact)
                    continue;
                if (summer.HasValue && (summer.Value ? !identity.UsedBySummer : !identity.UsedByWinter))
                    continue;
                keys.Add(identity.Key);
            }
            List<string> result = new List<string>(keys);
            result.Sort(StringComparer.Ordinal);
            return result;
        }

        private static List<string> GetSeasonKeys(
            IList<PortableRuntimeV2StageDR2FPair> pairs,
            bool summer)
        {
            HashSet<string> keys = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < pairs.Count; i++)
                keys.Add(summer ? pairs[i].SummerKey : pairs[i].WinterKey);
            List<string> result = new List<string>(keys);
            result.Sort(StringComparer.Ordinal);
            return result;
        }

        private static List<PortableRuntimeV2StageDR2DProofIdentityInput> BuildActualInputs(
            PortableRuntimeV2StageDR2CResult census,
            IList<string> keys)
        {
            Dictionary<string, PortableRuntimeV2StageDR2CIdentity> identities = BuildIdentityIndex(census);
            List<string> ordered = new List<string>(keys);
            ordered.Sort(StringComparer.Ordinal);
            List<PortableRuntimeV2StageDR2DProofIdentityInput> result =
                new List<PortableRuntimeV2StageDR2DProofIdentityInput>();
            for (int i = 0; i < ordered.Count; i++)
            {
                PortableRuntimeV2StageDR2CIdentity row = identities[ordered[i]];
                if (!row.FixedRectExact)
                    continue;
                PortableRuntimeV2StageDSourcePixels source = LoadSource(ordered[i]);
                result.Add(new PortableRuntimeV2StageDR2DProofIdentityInput
                {
                    Key = ordered[i],
                    Row = CloneIdentity(row, ordered[i], row.ContentHash, true),
                    Source = source,
                });
            }
            return result;
        }

        private static List<PortableRuntimeV2StageDR2DProofIdentityInput> BuildStableAtlasInputs(
            PortableRuntimeV2StageDR2FResult result,
            PortableRuntimeV2StageDR2CResult census,
            bool summer)
        {
            Dictionary<string, PortableRuntimeV2StageDR2CIdentity> identities = BuildIdentityIndex(census);
            List<PortableRuntimeV2StageDR2FStableSlot> slots = result.StableSlots
                .Where(x => x.IsAtlas)
                .OrderBy(x => x.StableSlotKey, StringComparer.Ordinal)
                .ToList();
            List<PortableRuntimeV2StageDR2DProofIdentityInput> inputs =
                new List<PortableRuntimeV2StageDR2DProofIdentityInput>();
            for (int i = 0; i < slots.Count; i++)
            {
                PortableRuntimeV2StageDR2FStableSlot slot = slots[i];
                string actualKey = summer ? slot.SummerKey : slot.WinterKey;
                PortableRuntimeV2StageDR2CIdentity row = identities[actualKey];
                PortableRuntimeV2StageDSourcePixels source = LoadSource(actualKey);
                inputs.Add(new PortableRuntimeV2StageDR2DProofIdentityInput
                {
                    Key = slot.StableSlotKey,
                    Row = CloneIdentity(
                        row,
                        slot.StableSlotKey,
                        summer ? slot.SummerContentHash : slot.WinterContentHash,
                        true),
                    Source = source,
                });
            }
            return inputs;
        }

        private static PlanSide BuildActualSide(
            PortableRuntimeV2StageDR2DAtlasProofResult proof,
            IList<string> keys,
            PortableRuntimeV2StageDR2CResult census)
        {
            Dictionary<string, PortableRuntimeV2StageDR2CIdentity> identities = BuildIdentityIndex(census);
            PlanSide side = BuildAtlasSide(proof, identities);
            for (int i = 0; i < keys.Count; i++)
            {
                PortableRuntimeV2StageDR2CIdentity row;
                if (!identities.TryGetValue(keys[i], out row))
                    continue;
                if (!row.FixedRectExact)
                {
                    side.NativeBytes[keys[i]] = SourceBytes(row);
                    side.SourceBytes[keys[i]] = SourceBytes(row);
                    side.NativeContentHashes[keys[i]] = row.ContentHash.ToString("X16");
                }
            }
            return side;
        }

        private static PlanSide BuildStableSide(
            PortableRuntimeV2StageDR2DAtlasProofResult proof,
            IList<PortableRuntimeV2StageDR2FStableSlot> slots,
            bool summer,
            PortableRuntimeV2StageDR2CResult census)
        {
            Dictionary<string, PortableRuntimeV2StageDR2CIdentity> identities = BuildIdentityIndex(census);
            PlanSide side = BuildAtlasSide(proof, null);
            for (int i = 0; i < slots.Count; i++)
            {
                PortableRuntimeV2StageDR2FStableSlot slot = slots[i];
                string key = slot.StableSlotKey;
                PortableRuntimeV2StageDR2CIdentity row = identities[summer ? slot.SummerKey : slot.WinterKey];
                long sourceBytes = summer ? slot.SummerSourceBytes : slot.WinterSourceBytes;
                side.SourceBytes[key] = sourceBytes;
                if (!slot.IsAtlas)
                {
                    side.NativeBytes[key] = sourceBytes;
                    side.NativeContentHashes[key] = (summer ? slot.SummerContentHash : slot.WinterContentHash).ToString("X16");
                }
            }
            return side;
        }

        private static PlanSide BuildAtlasSide(
            PortableRuntimeV2StageDR2DAtlasProofResult proof,
            Dictionary<string, PortableRuntimeV2StageDR2CIdentity> identities)
        {
            PlanSide side = new PlanSide { Atlas = proof };
            if (proof == null)
                return side;
            for (int i = 0; i < proof.PhysicalPages.Count; i++)
            {
                PortableRuntimeV2StageDR2DPhysicalPage page = proof.PhysicalPages[i];
                if (page.Impossible)
                    continue;
                side.PageBytes[page.PageId] = page.Rgba32Bytes;
                side.PageContentHashes[page.PageId] = page.ContentHash;
                for (int e = 0; e < page.Entries.Count; e++)
                {
                    string key = page.Entries[e].IdentityKey;
                    side.PageByResource[key] = page.PageId;
                    if (identities != null && identities.ContainsKey(key))
                        side.SourceBytes[key] = SourceBytes(identities[key]);
                }
            }
            return side;
        }

        private static Dictionary<string, string> BuildPairResourceMap(
            IList<PortableRuntimeV2StageDR2FPair> pairs,
            bool summer,
            bool stable)
        {
            Dictionary<string, string> result = new Dictionary<string, string>(StringComparer.Ordinal);
            for (int i = 0; i < pairs.Count; i++)
            {
                PortableRuntimeV2StageDR2FPair pair = pairs[i];
                result[pair.PairKey] = stable
                    ? pair.StableSlotKey
                    : (summer ? pair.SummerKey : pair.WinterKey);
            }
            return result;
        }

        private static Demand BuildDemand(
            IEnumerable<string> pairKeys,
            Dictionary<string, string> pairResources,
            PlanSide side)
        {
            Demand result = new Demand();
            if (pairKeys == null || pairResources == null || side == null)
                return result;
            HashSet<string> resources = new HashSet<string>(StringComparer.Ordinal);
            foreach (string pairKey in pairKeys)
            {
                string resource;
                if (!pairResources.TryGetValue(pairKey, out resource))
                    continue;
                resources.Add(resource);
                int pageId;
                if (side.PageByResource.TryGetValue(resource, out pageId))
                    result.PageIds.Add(pageId);
                else if (side.NativeBytes.ContainsKey(resource))
                    result.NativeKeys.Add(resource);
            }
            foreach (int pageId in result.PageIds)
            {
                long bytes;
                if (side.PageBytes.TryGetValue(pageId, out bytes))
                    result.ResidentBytes += bytes;
            }
            foreach (string native in result.NativeKeys)
                result.ResidentBytes += side.NativeBytes[native];
            foreach (string resource in resources)
            {
                long bytes;
                if (side.SourceBytes.TryGetValue(resource, out bytes))
                    result.SourceBytes += bytes;
            }
            return result;
        }

        private static long ComputeOfflinePayload(PlanSide summer, PlanSide winter)
        {
            long bytes = 0;
            HashSet<int> allPages = new HashSet<int>();
            if (summer != null)
                allPages.UnionWith(summer.PageBytes.Keys);
            if (winter != null)
                allPages.UnionWith(winter.PageBytes.Keys);
            foreach (int pageId in allPages)
            {
                long summerBytes = 0L;
                long winterBytes = 0L;
                bool hasSummer = summer != null && summer.PageBytes.TryGetValue(pageId, out summerBytes);
                bool hasWinter = winter != null && winter.PageBytes.TryGetValue(pageId, out winterBytes);
                string summerHash = hasSummer && summer.PageContentHashes.ContainsKey(pageId)
                    ? summer.PageContentHashes[pageId] : string.Empty;
                string winterHash = hasWinter && winter.PageContentHashes.ContainsKey(pageId)
                    ? winter.PageContentHashes[pageId] : string.Empty;
                if (hasSummer)
                    bytes += summerBytes;
                if (hasWinter && (!hasSummer || !string.Equals(summerHash, winterHash, StringComparison.Ordinal)))
                    bytes += winterBytes;
            }
            HashSet<string> native = new HashSet<string>(StringComparer.Ordinal);
            if (summer != null)
                native.UnionWith(summer.NativeBytes.Keys);
            if (winter != null)
                native.UnionWith(winter.NativeBytes.Keys);
            foreach (string key in native)
            {
                long summerBytes = 0L;
                long winterBytes = 0L;
                bool hasSummer = summer != null && summer.NativeBytes.TryGetValue(key, out summerBytes);
                bool hasWinter = winter != null && winter.NativeBytes.TryGetValue(key, out winterBytes);
                if (hasSummer)
                    bytes += summerBytes;
                string summerHash = hasSummer && summer.NativeContentHashes.ContainsKey(key)
                    ? summer.NativeContentHashes[key] : string.Empty;
                string winterHash = hasWinter && winter.NativeContentHashes.ContainsKey(key)
                    ? winter.NativeContentHashes[key] : string.Empty;
                if (hasWinter && (!hasSummer || !string.Equals(summerHash, winterHash, StringComparison.Ordinal)))
                    bytes += winterBytes;
            }
            return bytes;
        }

        private static long ComputeTransitionPeak(PlanSide current, PlanSide next)
        {
            if (current == null || next == null)
                return 0;
            long additional = 0;
            foreach (KeyValuePair<int, long> page in next.PageBytes)
            {
                string currentHash;
                bool same = current.PageContentHashes.TryGetValue(page.Key, out currentHash) &&
                    next.PageContentHashes.ContainsKey(page.Key) &&
                    string.Equals(currentHash, next.PageContentHashes[page.Key], StringComparison.Ordinal);
                if (!same)
                    additional += page.Value;
            }
            foreach (KeyValuePair<string, long> native in next.NativeBytes)
            {
                string currentHash;
                bool same = current.NativeContentHashes.TryGetValue(native.Key, out currentHash) &&
                    next.NativeContentHashes.ContainsKey(native.Key) &&
                    string.Equals(currentHash, next.NativeContentHashes[native.Key], StringComparison.Ordinal);
                if (!same)
                    additional += native.Value;
            }
            return SumAllPageBytes(current) + SumNativeBytes(current) + additional;
        }

        private static long ComputeDemandTransitionPeak(
            Demand current,
            Demand next,
            PlanSide currentSide,
            PlanSide nextSide)
        {
            long additional = 0;
            foreach (int pageId in next.PageIds)
            {
                string currentHash;
                string nextHash;
                bool same = currentSide.PageContentHashes.TryGetValue(pageId, out currentHash) &&
                    nextSide.PageContentHashes.TryGetValue(pageId, out nextHash) &&
                    currentHash == nextHash;
                if (!same && nextSide.PageBytes.ContainsKey(pageId))
                    additional += nextSide.PageBytes[pageId];
            }
            foreach (string key in next.NativeKeys)
            {
                string currentHash;
                string nextHash;
                bool same = currentSide.NativeContentHashes.TryGetValue(key, out currentHash) &&
                    nextSide.NativeContentHashes.TryGetValue(key, out nextHash) &&
                    currentHash == nextHash;
                if (!same && nextSide.NativeBytes.ContainsKey(key))
                    additional += nextSide.NativeBytes[key];
            }
            return current.ResidentBytes + additional;
        }

        private static bool SamePlanTopology(PlanSide left, PlanSide right)
        {
            if (left == null || right == null || left.Atlas == null || right.Atlas == null)
                return false;
            return left.Atlas.PageTopologyHash == right.Atlas.PageTopologyHash;
        }

        private static long SumAllPageBytes(PlanSide side)
        {
            if (side == null)
                return 0;
            long result = 0;
            foreach (long value in side.PageBytes.Values)
                result += value;
            return result;
        }

        private static long SumNativeBytes(PlanSide side)
        {
            if (side == null)
                return 0;
            long result = 0;
            foreach (long value in side.NativeBytes.Values)
                result += value;
            return result;
        }

        private static long SumSourceBytes(PlanSide side)
        {
            if (side == null)
                return 0;
            long result = 0;
            foreach (long value in side.SourceBytes.Values)
                result += value;
            return result;
        }

        private static long SumPageIds(PlanSide side, IEnumerable<int> pageIds)
        {
            long result = 0;
            if (side == null || pageIds == null)
                return result;
            foreach (int pageId in pageIds)
            {
                long bytes;
                if (side.PageBytes.TryGetValue(pageId, out bytes))
                    result += bytes;
            }
            return result;
        }

        private static long SumNativeKeys(PlanSide side, IEnumerable<string> keys)
        {
            long result = 0;
            if (side == null || keys == null)
                return result;
            foreach (string key in keys)
            {
                long bytes;
                if (side.NativeBytes.TryGetValue(key, out bytes))
                    result += bytes;
            }
            return result;
        }

        private static int CountMultiEntryPages(PlanSide side)
        {
            if (side == null || side.Atlas == null)
                return 0;
            int result = 0;
            for (int i = 0; i < side.Atlas.PhysicalPages.Count; i++)
                if (!side.Atlas.PhysicalPages[i].Impossible && side.Atlas.PhysicalPages[i].Entries.Count > 1)
                    result++;
            return result;
        }

        private static void ApplyDistribution(
            IList<int> values,
            out int minimum,
            out int median,
            out double mean,
            out int p90,
            out int p95,
            out int maximum,
            out string worst,
            string worstName)
        {
            if (values == null || values.Count == 0)
            {
                minimum = median = p90 = p95 = maximum = 0;
                mean = 0d;
                worst = worstName ?? "none";
                return;
            }
            List<int> sorted = new List<int>(values);
            sorted.Sort();
            minimum = sorted[0];
            maximum = sorted[sorted.Count - 1];
            median = Percentile(sorted, 0.50d);
            p90 = Percentile(sorted, 0.90d);
            p95 = Percentile(sorted, 0.95d);
            long total = 0;
            for (int i = 0; i < values.Count; i++)
                total += values[i];
            mean = total / (double)values.Count;
            worst = worstName ?? "none";
        }

        private static void ApplyLongDistribution(
            IList<long> values,
            out long minimum,
            out long median,
            out long mean,
            out long p90,
            out long p95,
            out long p99,
            out long maximum)
        {
            List<long> sorted = values == null ? new List<long>() : new List<long>(values);
            sorted.Sort();
            if (sorted.Count == 0)
            {
                minimum = median = mean = p90 = p95 = p99 = maximum = 0;
                return;
            }
            minimum = sorted[0];
            maximum = sorted[sorted.Count - 1];
            median = PercentileLong(sorted, .50d);
            p90 = PercentileLong(sorted, .90d);
            p95 = PercentileLong(sorted, .95d);
            p99 = PercentileLong(sorted, .99d);
            long total = 0;
            for (int i = 0; i < sorted.Count; i++)
                total += sorted[i];
            mean = total / sorted.Count;
        }

        private static void ApplyDoubleDistribution(
            IList<double> values,
            out double median,
            out double p95,
            out double p99,
            out double maximum)
        {
            List<double> sorted = values == null ? new List<double>() : new List<double>(values);
            sorted.Sort();
            if (sorted.Count == 0)
            {
                median = p95 = p99 = maximum = 0d;
                return;
            }
            median = PercentileDouble(sorted, .50d);
            p95 = PercentileDouble(sorted, .95d);
            p99 = PercentileDouble(sorted, .99d);
            maximum = sorted[sorted.Count - 1];
        }

        private static int Percentile(IList<int> values, double percentile)
        {
            int index = (int)Math.Ceiling(values.Count * percentile) - 1;
            index = Math.Max(0, Math.Min(values.Count - 1, index));
            return values[index];
        }

        private static long PercentileLong(IList<long> values, double percentile)
        {
            int index = (int)Math.Ceiling(values.Count * percentile) - 1;
            index = Math.Max(0, Math.Min(values.Count - 1, index));
            return values[index];
        }

        private static double PercentileDouble(IList<double> values, double percentile)
        {
            int index = (int)Math.Ceiling(values.Count * percentile) - 1;
            index = Math.Max(0, Math.Min(values.Count - 1, index));
            return values[index];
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

        private static PortableRuntimeV2StageDR2CIdentity CloneIdentity(
            PortableRuntimeV2StageDR2CIdentity source,
            string key,
            ulong contentHash,
            bool fixedRect)
        {
            PortableRuntimeV2StageDR2CIdentity result = new PortableRuntimeV2StageDR2CIdentity
            {
                Key = key,
                ResourceKey = source.ResourceKey,
                TextureArchive = source.TextureArchive,
                TextureRecord = source.TextureRecord,
                Frame = source.Frame,
                Width = source.Width,
                Height = source.Height,
                MipmapCount = source.MipmapCount,
                MaximumLod = source.MaximumLod,
                ContentHash = contentHash,
                MipChain = source.MipChain,
                WrapMode = source.WrapMode,
                FilterMode = source.FilterMode,
                IsSrgb = source.IsSrgb,
                AlphaClass = source.AlphaClass,
                ClassKey = source.ClassKey,
                FixedRectExact = fixedRect,
            };
            for (int i = 0; i < source.Mips.Count; i++)
                result.Mips.Add(source.Mips[i]);
            return result;
        }

        private static PortableRuntimeV2StageDSourcePixels LoadSource(string key)
        {
            string[] parts = key.Split(':');
            if (parts.Length != 3)
                throw new InvalidOperationException("Invalid effective source key: " + key);
            int archive;
            int record;
            int frame;
            if (!int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out archive) ||
                !int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out record) ||
                !int.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out frame))
                throw new InvalidOperationException("Invalid effective source key: " + key);
            PortableRuntimeV2StageDSourcePixels source;
            string reason;
            if (!PortableRuntimeV2StageDSourceAudit.TryLoadOpaqueSource(
                DaggerfallUnity.Instance,
                archive,
                record,
                frame,
                out source,
                out reason))
                throw new InvalidOperationException("Effective source failed closure: " + key + " " + reason);
            return source;
        }

        private static long SourceBytes(PortableRuntimeV2StageDR2CIdentity identity)
        {
            if (identity == null)
                return 0;
            long texels = 0;
            if (identity.Mips != null && identity.Mips.Count > 0)
            {
                for (int i = 0; i < identity.Mips.Count; i++)
                    texels += (long)identity.Mips[i].Width * identity.Mips[i].Height;
            }
            else
            {
                for (int mip = 0; mip < identity.MipmapCount; mip++)
                {
                    int width = PortableRuntimeV2StageDR2ARules.ExpectedMipDimension(identity.Width, mip);
                    int height = PortableRuntimeV2StageDR2ARules.ExpectedMipDimension(identity.Height, mip);
                    texels += (long)width * height;
                }
            }
            return texels * 4L;
        }

        private static string BuildTopologyContract(PortableRuntimeV2StageDR2CIdentity identity)
        {
            int alignment = PortableRuntimeV2StageDR2ARules.ComputeAlignmentQuantum(identity.MipmapCount);
            return string.Format(
                CultureInfo.InvariantCulture,
                "repr={0}|dims={1}x{2}|mip={3}|lod={4}|class={5}|wrap={6}|filter={7}|srgb={8}|alpha={9}|frame={10}|align={11}|cell={12}x{13}",
                identity.FixedRectExact ? "atlas" : "native",
                identity.Width,
                identity.Height,
                identity.MipmapCount,
                identity.MaximumLod,
                identity.ClassKey,
                identity.WrapMode,
                identity.FilterMode,
                identity.IsSrgb,
                identity.AlphaClass,
                identity.Frame,
                alignment,
                identity.Width + 8,
                identity.Height + 8);
        }

        private static PortableRuntimeV2StageDR2CLocationUse FindCanonicalLocation(
            PortableRuntimeV2StageDR2CResult census)
        {
            for (int i = 0; i < census.Locations.Count; i++)
                if (census.Locations[i].MapId == CanonicalDaggerfallMapId)
                    return census.Locations[i];
            return null;
        }

        private static string FormatLocation(PortableRuntimeV2StageDR2CLocationUse location)
        {
            if (location == null)
                return "none";
            return string.Format(
                CultureInfo.InvariantCulture,
                "{0} map={1} region={2} location={3}",
                location.LocationName,
                location.MapId,
                location.RegionIndex,
                location.LocationIndex);
        }

        private static bool SameRect(CurrentBinding left, CurrentBinding right)
        {
            return left.ContentX == right.ContentX && left.ContentY == right.ContentY &&
                left.PaddedX == right.PaddedX && left.PaddedY == right.PaddedY &&
                left.PaddedWidth == right.PaddedWidth && left.PaddedHeight == right.PaddedHeight;
        }

        private static void AddMismatchExample(
            PortableRuntimeV2StageDR2FResult result,
            string category,
            PortableRuntimeV2StageDR2FPair pair,
            string detail)
        {
            if (result.MismatchExamples.Count >= 8)
                return;
            string value = string.Format(
                CultureInfo.InvariantCulture,
                "{0}: pair={1} source={2} climate={3} summer={4}/0x{5:X16} winter={6}/0x{7:X16} detail={8}",
                category,
                pair.PairKey,
                pair.SourceKey,
                pair.Climate,
                pair.SummerKey,
                pair.SummerContentHash,
                pair.WinterKey,
                pair.WinterContentHash,
                detail);
            result.MismatchExamples.Add(value);
        }

        private static List<string> GetT1NativeProofKeys(
            PortableRuntimeV2StageDR2FResult result,
            PortableRuntimeV2StageDR2CResult census)
        {
            HashSet<string> keys = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < census.Identities.Count; i++)
                if (!census.Identities[i].FixedRectExact)
                    keys.Add(census.Identities[i].Key);
            for (int i = 0; i < result.StableSlots.Count; i++)
            {
                PortableRuntimeV2StageDR2FStableSlot slot = result.StableSlots[i];
                if (!slot.IsAtlas)
                {
                    keys.Add(slot.SummerKey);
                    keys.Add(slot.WinterKey);
                }
            }
            List<string> resultKeys = new List<string>(keys);
            resultKeys.Sort(StringComparer.Ordinal);
            return resultKeys;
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
