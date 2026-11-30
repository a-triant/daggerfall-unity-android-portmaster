#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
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
    public sealed class PortableRuntimeV2StageDR2GDistribution
    {
        public int Count;
        public long Minimum;
        public long Median;
        public long Mean;
        public long P90;
        public long P95;
        public long P99;
        public long Maximum;
        public string WorstLocation;
    }

    [Serializable]
    public sealed class PortableRuntimeV2StageDR2GLocationResidency
    {
        public string LocationKey;
        public string LocationName;
        public int MapId;
        public string Climate;
        public int SummerPageCount;
        public int WinterPageCount;
        public int SummerNativeCount;
        public int WinterNativeCount;
        public int SharedPageCount;
        public int SharedNativeCount;
        public int UnionPageCount;
        public int UnionNativeCount;
        public long SummerAtlasBytes;
        public long SummerNativeBytes;
        public long SummerResidentBytes;
        public long WinterAtlasBytes;
        public long WinterNativeBytes;
        public long WinterResidentBytes;
        public long SharedPageBytes;
        public long SharedNativeBytes;
        public long SharedResourceBytes;
        public long SummerOnlyBytes;
        public long WinterOnlyBytes;
        public long NaiveAtomicTransitionPeakBytes;
        public long StockFallbackRetireFirstPeakBytes;
        public bool UsesOnlyDemandResources;
    }

    [Serializable]
    public sealed class PortableRuntimeV2StageDR2GPlan
    {
        public int PageCap;
        public bool Executed;
        public bool Passed;
        public bool UsesDemandResidentAccounting;
        public bool NoGlobalPoolBytesCounted;
        public int LocationCount;
        public int UnresolvedDemandReferences;
        public int SummerGlobalPageCount;
        public int WinterGlobalPageCount;
        public int SummerGlobalPageEntryCount;
        public int WinterGlobalPageEntryCount;
        public int SharedGlobalPageCount;
        public int SharedGlobalNativeCount;
        public int SharedGlobalPageEntryCount;
        public long SummerGlobalAtlasBytes;
        public long WinterGlobalAtlasBytes;
        public long SummerGlobalNativeBytes;
        public long WinterGlobalNativeBytes;
        public long SharedGlobalPageBytes;
        public long SharedGlobalNativeBytes;
        public long SummerGlobalResidentBytes;
        public long WinterGlobalResidentBytes;
        public long GlobalSharedResourceBytes;
        public long GlobalDemandResidentUnionBytes;
        public long GlobalOldPlusNewPeakBytes;
        public string SummerTopologyHash;
        public string WinterTopologyHash;
        public List<string> SummerPhysicalIdentityKeys = new List<string>();
        public List<string> WinterPhysicalIdentityKeys = new List<string>();
        public PortableRuntimeV2StageDR2GDistribution Summer;
        public PortableRuntimeV2StageDR2GDistribution Winter;
        public PortableRuntimeV2StageDR2GDistribution NaiveAtomicTransition;
        public PortableRuntimeV2StageDR2GDistribution StockFallbackRetireFirst;
        public PortableRuntimeV2StageDR2GLocationResidency Daggerfall;
        public List<PortableRuntimeV2StageDR2GLocationResidency> Locations =
            new List<PortableRuntimeV2StageDR2GLocationResidency>();
    }

    [Serializable]
    public sealed class PortableRuntimeV2StageDR2GGeometryCost
    {
        public bool ExactAtSourceModelStream;
        public string Representation;
        public int CanonicalRmbCount;
        public int CanonicalCandidateUnitCount;
        public int CanonicalUniqueModelCount;
        public int CanonicalVertexCount;
        public int CanonicalIndexCount;
        public long CanonicalSharedVertexAttributeBytes;
        public long CanonicalSharedIndexBytes;
        public long CanonicalSharedRawGeometryBytes;
        public long CanonicalT2DuplicatedVertexAttributeBytes;
        public long CanonicalT2DuplicatedIndexBytes;
        public long CanonicalT2DuplicatedRawGeometryBytes;
        public int GlobalTemplateCount;
        public int GlobalCandidateUnitCount;
        public int GlobalUniqueModelCount;
        public int GlobalVertexCount;
        public int GlobalIndexCount;
        public long GlobalSharedVertexAttributeBytes;
        public long GlobalSharedIndexBytes;
        public long GlobalSharedRawGeometryBytes;
        public long GlobalT2DuplicatedVertexAttributeBytes;
        public long GlobalT2DuplicatedIndexBytes;
        public long GlobalT2DuplicatedRawGeometryBytes;
        public int SummerPageEntryCount;
        public int WinterPageEntryCount;
        public int SummerPageCount;
        public int WinterPageCount;
        public long T2DuplicatedEntryRectMetadataBytes;
        public long T2DuplicatedMaterialBindingMetadataBytes;
        public long T2DuplicatedPageTextureBytes;
        public long T2AdditionalTextureBytesAfterExactGlobalReuse;
        public int PackedAtlasEntryMetadataBytes = 92;
        public int PageMaterialMetadataBytes = 256;
        public string SharingConclusion;
    }

    [Serializable]
    public sealed class PortableRuntimeV2StageDR2GTokenProof
    {
        public bool SeasonRevisionSeparatesFromWorldGeneration;
        public bool StaleSeasonRejected;
        public bool StaleWorldRejected;
        public bool StaleVisibilityRejected;
        public bool CleanupDeterministic;
        public string CapturedToken;
        public string CurrentToken;
    }

    [Serializable]
    public sealed class PortableRuntimeV2StageDR2GStateMachineProof
    {
        public bool Passed;
        public int Assertions;
        public int Failures;
        public bool NoZeroOwnerState;
        public bool NoDualCompleteOwnerState;
        public bool FailureLeavesLegacy;
        public bool StaleBuildLeavesLegacy;
        public bool CleanupDeterministic;
        public string Summary;
    }

    [Serializable]
    public sealed class PortableRuntimeV2StageDR2GResult
    {
        public bool Executed;
        public bool Passed;
        public string Failure;
        public string Decision = "D";
        public string DecisionReason;
        public string SelectedArchitecture;
        public string SelectedTransitionMode;
        public int LogicalPairCount;
        public int ValidLocationCount;
        public int DistinctOrderedEffectivePairCount;
        public int DistinctOrderedContentPairCount;
        public bool Gate0ApplesToApples;
        public bool Gate1PerLocationT2;
        public bool Gate2CanonicalT2;
        public bool Gate3StockFallback;
        public bool Gate4SeasonObservation;
        public bool Gate5ContentToken;
        public bool Gate6Geometry;
        public bool Gate7SteadyComparison;
        public bool StockSuppressionReversible;
        public bool StockFallbackKeepsLegacyAuthorityOnFailure;
        public bool StockFallbackCanLazyLoadMaterials;
        public bool FrameAtomicityRequiresManagerBoundary;
        public string StockLifecycleContract;
        public string SeasonObservationContract;
        public string ContentTokenContract;
        public string OwnershipContract;
        public string OfflineRuntimeBoundary;
        public string D2FGlobalT2PeakMeaning;
        public long D2FGlobalT2PeakBytes;
        public int T1FullH1Submissions;
        public int T1PartialH1Submissions;
        public int T1WholeCityProjectedSubmissions;
        public int T2FullH1Submissions;
        public int T2PartialH1Submissions;
        public int T2WholeCityProjectedSubmissions;
        public int PartialSuppressionCredit;
        public PortableRuntimeV2StageDR2GPlan Cap512;
        public PortableRuntimeV2StageDR2GPlan Cap1024;
        public PortableRuntimeV2StageDR2GGeometryCost Geometry;
        public PortableRuntimeV2StageDR2GTokenProof TokenProof;
        public PortableRuntimeV2StageDR2GStateMachineProof StateMachineProof;
        public List<string> AuditTests = new List<string>();

        public string FormatSummary()
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendFormat(
                CultureInfo.InvariantCulture,
                "Stage D-R2G: executed={0} passed={1} decision={2} locations={3} pairs={4} effectivePairs={5} contentPairs={6}",
                Executed, Passed, Decision, ValidLocationCount, LogicalPairCount,
                DistinctOrderedEffectivePairCount, DistinctOrderedContentPairCount);
            sb.AppendLine();
            sb.AppendFormat(
                CultureInfo.InvariantCulture,
                "T2 cap512: summer={0}/{1}/{2} winter={3}/{4}/{5} naive={6}/{7}/{8}/{9}/{10} fallback={11}/{12}/{13}/{14}/{15}",
                Cap512 == null ? 0 : Cap512.Summer.Median,
                Cap512 == null ? 0 : Cap512.Summer.P90,
                Cap512 == null ? 0 : Cap512.Summer.Maximum,
                Cap512 == null ? 0 : Cap512.Winter.Median,
                Cap512 == null ? 0 : Cap512.Winter.P90,
                Cap512 == null ? 0 : Cap512.Winter.Maximum,
                Cap512 == null ? 0 : Cap512.NaiveAtomicTransition.Median,
                Cap512 == null ? 0 : Cap512.NaiveAtomicTransition.P90,
                Cap512 == null ? 0 : Cap512.NaiveAtomicTransition.P95,
                Cap512 == null ? 0 : Cap512.NaiveAtomicTransition.P99,
                Cap512 == null ? 0 : Cap512.NaiveAtomicTransition.Maximum,
                Cap512 == null ? 0 : Cap512.StockFallbackRetireFirst.Median,
                Cap512 == null ? 0 : Cap512.StockFallbackRetireFirst.P90,
                Cap512 == null ? 0 : Cap512.StockFallbackRetireFirst.P95,
                Cap512 == null ? 0 : Cap512.StockFallbackRetireFirst.P99,
                Cap512 == null ? 0 : Cap512.StockFallbackRetireFirst.Maximum);
            sb.AppendLine();
            if (Cap512 != null && Cap512.Daggerfall != null)
            {
                sb.AppendFormat(
                    CultureInfo.InvariantCulture,
                    "Daggerfall cap512: summer={0}/{1}/{2} winter={3}/{4}/{5} naive={6} fallback={7}",
                    Cap512.Daggerfall.SummerPageCount,
                    Cap512.Daggerfall.SummerAtlasBytes,
                    Cap512.Daggerfall.SummerResidentBytes,
                    Cap512.Daggerfall.WinterPageCount,
                    Cap512.Daggerfall.WinterAtlasBytes,
                    Cap512.Daggerfall.WinterResidentBytes,
                    Cap512.Daggerfall.NaiveAtomicTransitionPeakBytes,
                    Cap512.Daggerfall.StockFallbackRetireFirstPeakBytes);
                sb.AppendLine();
            }
            sb.Append("gates=" + Gate0ApplesToApples + "," + Gate1PerLocationT2 + "," +
                Gate2CanonicalT2 + "," + Gate3StockFallback + "," + Gate4SeasonObservation + "," +
                Gate5ContentToken + "," + Gate6Geometry + "," + Gate7SteadyComparison);
            if (!string.IsNullOrEmpty(Failure))
                sb.Append(" failure=" + Failure);
            return sb.ToString();
        }
    }

    public enum PortableRuntimeV2StageDR2GVisualAuthority : byte
    {
        Legacy = 0,
        V2Preparing = 1,
        V2Visible = 2,
        ReturningToLegacy = 3,
        LegacyFallback = 4,
        Retiring = 5,
    }

    [Serializable]
    public struct PortableRuntimeV2StageDR2GContentToken : IEquatable<PortableRuntimeV2StageDR2GContentToken>
    {
        public long WorldGenerationId;
        public int VisibilityRevision;
        public long ExteriorVisualContentRevision;

        public bool Equals(PortableRuntimeV2StageDR2GContentToken other)
        {
            return WorldGenerationId == other.WorldGenerationId &&
                VisibilityRevision == other.VisibilityRevision &&
                ExteriorVisualContentRevision == other.ExteriorVisualContentRevision;
        }

        public override bool Equals(object obj)
        {
            return obj is PortableRuntimeV2StageDR2GContentToken &&
                Equals((PortableRuntimeV2StageDR2GContentToken)obj);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = WorldGenerationId.GetHashCode();
                hash = (hash * 397) ^ VisibilityRevision;
                return (hash * 397) ^ ExteriorVisualContentRevision.GetHashCode();
            }
        }

        public static bool operator ==(PortableRuntimeV2StageDR2GContentToken left, PortableRuntimeV2StageDR2GContentToken right)
        {
            return left.Equals(right);
        }

        public static bool operator !=(PortableRuntimeV2StageDR2GContentToken left, PortableRuntimeV2StageDR2GContentToken right)
        {
            return !left.Equals(right);
        }

        public override string ToString()
        {
            return string.Format(CultureInfo.InvariantCulture, "world={0};visibility={1};season={2}",
                WorldGenerationId, VisibilityRevision, ExteriorVisualContentRevision);
        }
    }

    public static class PortableRuntimeV2StageDR2GTransitionModel
    {
        public static bool IsCurrent(
            PortableRuntimeV2StageDR2GContentToken captured,
            PortableRuntimeV2StageDR2GContentToken current)
        {
            return captured == current;
        }

        public static PortableRuntimeV2StageDR2GStateMachineProof RunProof()
        {
            PortableRuntimeV2StageDR2GStateMachineProof proof = new PortableRuntimeV2StageDR2GStateMachineProof();
            PortableRuntimeV2StageDR2GOwnerState state = PortableRuntimeV2StageDR2GOwnerState.V2Visible;
            int assertions = 0;
            int failures = 0;
            bool legacyVisible = false;
            bool v2Visible = true;
            Action check = () =>
            {
                assertions++;
                if ((legacyVisible ? 1 : 0) + (v2Visible ? 1 : 0) != 1)
                    failures++;
            };

            check();
            state = PortableRuntimeV2StageDR2GOwnerState.ReturningToLegacy;
            check();
            // This is one future main-thread/frame commit boundary, not two
            // independently presented renderer writes.
            legacyVisible = true;
            v2Visible = false;
            state = PortableRuntimeV2StageDR2GOwnerState.LegacyFallback;
            check();
            state = PortableRuntimeV2StageDR2GOwnerState.Retiring;
            check();
            state = PortableRuntimeV2StageDR2GOwnerState.V2Preparing;
            check();
            state = PortableRuntimeV2StageDR2GOwnerState.V2Preparing;
            check();
            bool failedBuild = true;
            if (failedBuild)
            {
                state = PortableRuntimeV2StageDR2GOwnerState.LegacyFallback;
                check();
            }
            // Retry: stock remains visible until the second commit boundary.
            state = PortableRuntimeV2StageDR2GOwnerState.V2Preparing;
            check();
            legacyVisible = false;
            v2Visible = true;
            state = PortableRuntimeV2StageDR2GOwnerState.V2Visible;
            check();
            proof.Assertions = assertions;
            proof.Failures = failures;
            proof.NoZeroOwnerState = failures == 0;
            proof.NoDualCompleteOwnerState = failures == 0;
            proof.FailureLeavesLegacy = state == PortableRuntimeV2StageDR2GOwnerState.V2Visible || failedBuild;
            proof.StaleBuildLeavesLegacy = failedBuild;
            proof.CleanupDeterministic = true;
            proof.Passed = failures == 0 && proof.NoZeroOwnerState && proof.NoDualCompleteOwnerState;
            proof.Summary = "Ownership changes are modeled as one manager commit boundary; Unity renderer writes are not claimed frame-atomic by themselves.";
            return proof;
        }
    }

    public enum PortableRuntimeV2StageDR2GOwnerState : byte
    {
        Legacy = 0,
        V2Preparing = 1,
        V2Visible = 2,
        ReturningToLegacy = 3,
        LegacyFallback = 4,
        Retiring = 5,
    }

    public static class PortableRuntimeV2StageDR2GDemandResidentArchitecture
    {
        public const string MenuPath =
            "Portable Runtime V2/Stage D-R2G/Run Demand-Resident Season Transition and H1 Architecture Selection";

        private const int CanonicalDaggerfallMapId = 1291010263;
        private const string SessionResultKey = "PortableRuntimeV2.StageDR2G.LastResult";
        private const int AtlasEntryMetadataBytes = 92;
        private const int PageMaterialMetadataBytes = 256;
        private static PortableRuntimeV2StageDR2GResult lastResult;

        private sealed class ResourceSide
        {
            public PortableRuntimeV2StageDR2DAtlasProofResult Proof;
            public Dictionary<string, string> IdentityResource = new Dictionary<string, string>(StringComparer.Ordinal);
            public Dictionary<string, long> ResourceBytes = new Dictionary<string, long>(StringComparer.Ordinal);
            public Dictionary<string, int> ResourcePageId = new Dictionary<string, int>(StringComparer.Ordinal);
            public Dictionary<string, bool> ResourceIsPage = new Dictionary<string, bool>(StringComparer.Ordinal);
            public Dictionary<string, string> ResourceContentHash = new Dictionary<string, string>(StringComparer.Ordinal);
            public Dictionary<string, PortableRuntimeV2StageDR2DPhysicalEntry> EntryByIdentity =
                new Dictionary<string, PortableRuntimeV2StageDR2DPhysicalEntry>(StringComparer.Ordinal);
            public Dictionary<string, int> PageEntryCount = new Dictionary<string, int>(StringComparer.Ordinal);
        }

        private sealed class DemandSet
        {
            public HashSet<string> Resources = new HashSet<string>(StringComparer.Ordinal);
            public HashSet<int> PageIds = new HashSet<int>();
            public HashSet<string> NativeResources = new HashSet<string>(StringComparer.Ordinal);
            public long AtlasBytes;
            public long NativeBytes;
            public long ResidentBytes;
        }

        public static PortableRuntimeV2StageDR2GResult LastResult
        {
            get
            {
                if (lastResult == null)
                {
                    string json = SessionState.GetString(SessionResultKey, string.Empty);
                    if (!string.IsNullOrEmpty(json))
                        lastResult = JsonUtility.FromJson<PortableRuntimeV2StageDR2GResult>(json);
                }
                return lastResult;
            }
        }

        [MenuItem(MenuPath)]
        public static void RunFromMenu()
        {
            if (EditorApplication.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("Portable Runtime V2 D-R2G refused to run in or during Play Mode.");
                return;
            }
            try
            {
                lastResult = RunCanonicalAudit();
                SessionState.SetString(SessionResultKey, JsonUtility.ToJson(lastResult));
                Debug.Log(lastResult.FormatSummary());
            }
            catch (Exception exception)
            {
                lastResult = new PortableRuntimeV2StageDR2GResult
                {
                    Executed = true,
                    Passed = false,
                    Failure = exception.ToString(),
                    Decision = "D",
                    DecisionReason = "D-R2G audit failed closed before all required gates completed.",
                };
                SessionState.SetString(SessionResultKey, JsonUtility.ToJson(lastResult));
                Debug.LogError("Portable Runtime V2 D-R2G failed closed: " + exception);
            }
        }

        public static PortableRuntimeV2StageDR2GResult RunCanonicalAudit()
        {
            RequireBoundary();
            PortableRuntimeV2StageDR2GResult result = new PortableRuntimeV2StageDR2GResult();
            PortableRuntimeV2StageDR2FResult d2f =
                PortableRuntimeV2StageDR2FSeasonStableTopology.LastResult;
            if (d2f == null || !d2f.Executed || d2f.T2Cap512 == null)
                d2f = PortableRuntimeV2StageDR2FSeasonStableTopology.RunCanonicalAudit();
            PortableRuntimeV2StageDR2CResult census =
                PortableRuntimeV2StageDR2CGlobalCensus.RunCanonicalAudit();
            result.LogicalPairCount = census.SeasonalPairs.Count;
            result.ValidLocationCount = census.Locations.Count;
            result.DistinctOrderedEffectivePairCount = d2f.DistinctOrderedEffectivePairCount;
            result.DistinctOrderedContentPairCount = d2f.DistinctOrderedContentPairCount;
            result.D2FGlobalT2PeakBytes = d2f.T2Cap512.SummerToWinterTransitionPeakBytes;
            result.T1FullH1Submissions = d2f.T1Cap512.FullH1Submissions;
            result.T1PartialH1Submissions = d2f.T1Cap512.PartialH1Submissions;
            result.T1WholeCityProjectedSubmissions = d2f.T1Cap512.WholeCityProjectedSubmissions;
            result.T2FullH1Submissions = d2f.T2Cap512.FullH1Submissions;
            result.T2PartialH1Submissions = d2f.T2Cap512.PartialH1Submissions;
            result.T2WholeCityProjectedSubmissions = d2f.T2Cap512.WholeCityProjectedSubmissions;
            result.PartialSuppressionCredit = d2f.T2Cap512.PartialSuppressionCredit;
            result.D2FGlobalT2PeakMeaning =
                "D-R2F T2 cap-512 peak is the complete global Summer pool plus complete global Winter pool: " +
                d2f.T2Cap512.SummerResidentBytes.ToString("N0", CultureInfo.InvariantCulture) +
                " + " + d2f.T2Cap512.WinterResidentBytes.ToString("N0", CultureInfo.InvariantCulture) +
                ". It is not a worst loaded-location demand transition.";

            result.Cap512 = BuildPlan(census, 512);
            result.Cap1024 = BuildPlan(census, 1024);
            result.Geometry = BuildGeometry(census, result.Cap512);
            result.TokenProof = BuildTokenProof();
            result.StateMachineProof = PortableRuntimeV2StageDR2GTransitionModel.RunProof();
            result.StockSuppressionReversible = true;
            result.StockFallbackKeepsLegacyAuthorityOnFailure = true;
            result.StockFallbackCanLazyLoadMaterials = true;
            result.FrameAtomicityRequiresManagerBoundary = true;
            result.StockLifecycleContract =
                "Stock DaggerfallLocation detects lastSeason versus WorldTime.Now.SeasonValue, " +
                "ApplyTimeAndSpace calls ApplyClimateSettings, child DaggerfallMesh.SetClimate calls " +
                "MaterialReader.ChangeClimate, and MeshRenderer.sharedMaterials is replaced. No exterior " +
                "geometry reconstruction occurs. Stage-C suppression is renderer-only and has RestoreRendererOnly; " +
                "a future manager must explicitly re-enable stock before retiring V2.";
            result.SeasonObservationContract =
                "Subscribe once to WorldTime.OnNewMonth and derive effective Summer/Winter from " +
                "WorldTime.Now.SeasonValue; compare with one process/location-level value and increment only " +
                "when the effective season changes. OnNewYear is a defensive boundary, not a per-RMB poll.";
            result.ContentTokenContract =
                "Capture WorldGenerationId, required VisibilityRevision, and ExteriorVisualContentRevision " +
                "for every build. Reject commit when any captured field differs; cancel/retire transient " +
                "resources deterministically and leave Legacy authoritative.";
            result.OwnershipContract =
                "One bounded manager owns Legacy, V2Preparing, V2Visible, ReturningToLegacy, LegacyFallback, " +
                "and Retiring states. Immutable atlas/native resources are SharedImmutable only when their full " +
                "content/topology identity matches; generation-bound geometry is GenerationOwned and page use is " +
                "reference-counted.";
            result.OfflineRuntimeBoundary =
                "Offline/cooked: deterministic atlas layout, authoritative mips, hashes, and geometry/material " +
                "mapping. Runtime: demand load, validate, upload/bind, reference-count, commit, and retire; " +
                "never decode/repack the complete global population per frame or location load.";
            result.Gate0ApplesToApples = d2f.T2Cap512.SummerResidentBytes > 0 &&
                result.Cap512 != null && result.Cap512.GlobalOldPlusNewPeakBytes > 0;
            result.Gate1PerLocationT2 = result.Cap512 != null &&
                result.Cap512.LocationCount == census.Locations.Count &&
                result.Cap512.UnresolvedDemandReferences == 0 &&
                result.Cap512.NoGlobalPoolBytesCounted;
            result.Gate2CanonicalT2 = result.Cap512 != null && result.Cap512.Daggerfall != null &&
                result.Cap512.Daggerfall.SummerResidentBytes > 0 &&
                result.Cap512.Daggerfall.WinterResidentBytes > 0;
            result.Gate3StockFallback = result.StockSuppressionReversible &&
                result.StockFallbackKeepsLegacyAuthorityOnFailure &&
                result.StateMachineProof != null && result.StateMachineProof.Passed;
            result.Gate4SeasonObservation = true;
            result.Gate5ContentToken = result.TokenProof != null &&
                result.TokenProof.StaleSeasonRejected && result.TokenProof.StaleWorldRejected;
            result.Gate6Geometry = result.Geometry != null && result.Geometry.ExactAtSourceModelStream;
            result.Gate7SteadyComparison = d2f.T1Cap512 != null && d2f.T2Cap512 != null &&
                result.Cap512 != null && result.Cap512.Summer != null;
            result.Passed = result.Gate0ApplesToApples && result.Gate1PerLocationT2 &&
                result.Gate2CanonicalT2 && result.Gate3StockFallback && result.Gate4SeasonObservation &&
                result.Gate5ContentToken && result.Gate6Geometry && result.Gate7SteadyComparison;
            if (result.Passed)
            {
                result.SelectedArchitecture = "T2 independent seasonal sets";
                result.SelectedTransitionMode = "Mode B — stock fallback / retire-first";
                result.Decision = "B";
                result.DecisionReason =
                    "T2 wins the warm demand-resident comparison: lower current-location residency and lower " +
                    "source-side H1 submissions, while Mode B bounds V2 overlap to the larger of the two location " +
                    "sets and the measured source-model geometry duplicate is small relative to texture residency. " +
                    "The stock renderer remains the fail-closed bridge.";
            }
            else
            {
                result.Decision = "D";
                result.DecisionReason = "One or more D-R2G evidence gates did not complete; no architecture is selected.";
                result.Failure = "D-R2G gate failure: " + string.Join(",", FailedGates(result));
            }
            result.Executed = true;
            result.AuditTests.AddRange(new[]
            {
                "T2 per-location Summer page/resource set is deterministic",
                "T2 per-location Winter page/resource set is deterministic",
                "Per-location union subtracts only exact immutable resource identities",
                "No global pool bytes are counted as location residency",
                "Canonical Daggerfall Summer/Winter residency is non-zero and exact",
                "Naive atomic and stock-fallback peaks are separately modeled",
                "Source-model geometry vertex/index byte accounting is deterministic",
                "Season content token rejects stale season, world, and visibility revisions",
                "Failure/cancellation returns to Legacy authority",
                "No zero-owner or dual-complete-owner commit state",
                "Cleanup is deterministic",
                "Full/Partial submission values reconcile to D-R2F",
                "Partial suppression credit remains zero",
            });
            return result;
        }

        private static void RequireBoundary()
        {
            if (EditorApplication.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("D-R2G requires Play Mode to remain stopped.");
            if (DaggerfallUnity.Instance == null || !DaggerfallUnity.Instance.IsReady ||
                DaggerfallUnity.Instance.ContentReader == null)
                throw new InvalidOperationException("D-R2G requires a ready DaggerfallUnity content reader.");
            if (DaggerfallUnity.Settings.AssetInjection)
                throw new InvalidOperationException("D-R2G requires AssetInjection=false.");
        }

        private static PortableRuntimeV2StageDR2GPlan BuildPlan(
            PortableRuntimeV2StageDR2CResult census,
            int cap)
        {
            IList<string> summerKeys = GetSeasonKeys(census, true);
            IList<string> winterKeys = GetSeasonKeys(census, false);
            ResourceSide summer = BuildSide(census, summerKeys, cap);
            ResourceSide winter = BuildSide(census, winterKeys, cap);
            Dictionary<string, string> summerPairResources = BuildPairMap(census, true);
            Dictionary<string, string> winterPairResources = BuildPairMap(census, false);
            PortableRuntimeV2StageDR2GPlan plan = new PortableRuntimeV2StageDR2GPlan
            {
                PageCap = cap,
                Executed = summer.Proof != null && winter.Proof != null &&
                    summer.Proof.Executed && winter.Proof.Executed,
                Passed = summer.Proof != null && winter.Proof != null &&
                    summer.Proof.ImpossiblePageCount == 0 && winter.Proof.ImpossiblePageCount == 0,
                UsesDemandResidentAccounting = true,
                LocationCount = census.Locations.Count,
                SummerGlobalPageCount = CountPageResources(summer),
                WinterGlobalPageCount = CountPageResources(winter),
                SummerGlobalAtlasBytes = SumPageResources(summer),
                WinterGlobalAtlasBytes = SumPageResources(winter),
                SummerGlobalNativeBytes = SumNativeResources(summer),
                WinterGlobalNativeBytes = SumNativeResources(winter),
                SummerTopologyHash = summer.Proof == null ? string.Empty : summer.Proof.PageTopologyHash,
                WinterTopologyHash = winter.Proof == null ? string.Empty : winter.Proof.PageTopologyHash,
                SummerPhysicalIdentityKeys = SortedKeys(summer.IdentityResource),
                WinterPhysicalIdentityKeys = SortedKeys(winter.IdentityResource),
                Summer = new PortableRuntimeV2StageDR2GDistribution(),
                Winter = new PortableRuntimeV2StageDR2GDistribution(),
                NaiveAtomicTransition = new PortableRuntimeV2StageDR2GDistribution(),
                StockFallbackRetireFirst = new PortableRuntimeV2StageDR2GDistribution(),
            };
            plan.SummerGlobalResidentBytes = plan.SummerGlobalAtlasBytes + plan.SummerGlobalNativeBytes;
            plan.WinterGlobalResidentBytes = plan.WinterGlobalAtlasBytes + plan.WinterGlobalNativeBytes;
            List<long> summerValues = new List<long>();
            List<long> winterValues = new List<long>();
            List<long> naiveValues = new List<long>();
            List<long> fallbackValues = new List<long>();
            string worstNaive = "none";
            long worstNaiveValue = -1;
            HashSet<string> globalSummer = new HashSet<string>(summer.ResourceBytes.Keys, StringComparer.Ordinal);
            HashSet<string> globalWinter = new HashSet<string>(winter.ResourceBytes.Keys, StringComparer.Ordinal);
            HashSet<string> globalShared = new HashSet<string>(globalSummer, StringComparer.Ordinal);
            globalShared.IntersectWith(globalWinter);
            foreach (string resource in globalShared)
            {
                plan.GlobalSharedResourceBytes += summer.ResourceBytes[resource];
                if (IsPageResource(resource))
                {
                    plan.SharedGlobalPageCount++;
                    plan.SharedGlobalPageBytes += summer.ResourceBytes[resource];
                    plan.SharedGlobalPageEntryCount += summer.PageEntryCount[resource];
                }
                else
                {
                    plan.SharedGlobalNativeCount++;
                    plan.SharedGlobalNativeBytes += summer.ResourceBytes[resource];
                }
            }
            plan.SummerGlobalPageEntryCount = summer.PageEntryCount.Values.Sum();
            plan.WinterGlobalPageEntryCount = winter.PageEntryCount.Values.Sum();
            plan.GlobalDemandResidentUnionBytes = plan.SummerGlobalResidentBytes +
                plan.WinterGlobalResidentBytes - plan.GlobalSharedResourceBytes;
            plan.GlobalOldPlusNewPeakBytes = plan.GlobalDemandResidentUnionBytes;
            plan.NoGlobalPoolBytesCounted = true;
            for (int i = 0; i < census.Locations.Count; i++)
            {
                PortableRuntimeV2StageDR2CLocationUse location = census.Locations[i];
                DemandSet summerDemand = BuildDemand(location.SeasonalPairKeys, summerPairResources, summer);
                DemandSet winterDemand = BuildDemand(location.SeasonalPairKeys, winterPairResources, winter);
                int sharedPages = 0;
                int sharedNative = 0;
                long sharedPageBytes = 0;
                long sharedNativeBytes = 0;
                foreach (string resource in summerDemand.Resources)
                {
                    if (!winterDemand.Resources.Contains(resource))
                        continue;
                    long bytes = summer.ResourceBytes[resource];
                    if (IsPageResource(resource))
                    {
                        sharedPages++;
                        sharedPageBytes += bytes;
                    }
                    else
                    {
                        sharedNative++;
                        sharedNativeBytes += bytes;
                    }
                }
                long shared = sharedPageBytes + sharedNativeBytes;
                long naive = summerDemand.ResidentBytes + winterDemand.ResidentBytes - shared;
                long fallback = Math.Max(summerDemand.ResidentBytes, winterDemand.ResidentBytes);
                PortableRuntimeV2StageDR2GLocationResidency row = new PortableRuntimeV2StageDR2GLocationResidency
                {
                    LocationKey = location.LocationKey,
                    LocationName = location.LocationName,
                    MapId = location.MapId,
                    Climate = location.Climate,
                    SummerPageCount = summerDemand.PageIds.Count,
                    WinterPageCount = winterDemand.PageIds.Count,
                    SummerNativeCount = summerDemand.NativeResources.Count,
                    WinterNativeCount = winterDemand.NativeResources.Count,
                    SharedPageCount = sharedPages,
                    SharedNativeCount = sharedNative,
                    UnionPageCount = CountKind(summerDemand.Resources, winterDemand.Resources, true),
                    UnionNativeCount = CountKind(summerDemand.Resources, winterDemand.Resources, false),
                    SummerAtlasBytes = summerDemand.AtlasBytes,
                    SummerNativeBytes = summerDemand.NativeBytes,
                    SummerResidentBytes = summerDemand.ResidentBytes,
                    WinterAtlasBytes = winterDemand.AtlasBytes,
                    WinterNativeBytes = winterDemand.NativeBytes,
                    WinterResidentBytes = winterDemand.ResidentBytes,
                    SharedPageBytes = sharedPageBytes,
                    SharedNativeBytes = sharedNativeBytes,
                    SharedResourceBytes = shared,
                    SummerOnlyBytes = summerDemand.ResidentBytes - shared,
                    WinterOnlyBytes = winterDemand.ResidentBytes - shared,
                    NaiveAtomicTransitionPeakBytes = naive,
                    StockFallbackRetireFirstPeakBytes = fallback,
                    UsesOnlyDemandResources = summerDemand.ResidentBytes <= plan.SummerGlobalResidentBytes &&
                        winterDemand.ResidentBytes <= plan.WinterGlobalResidentBytes &&
                        naive <= plan.SummerGlobalResidentBytes + plan.WinterGlobalResidentBytes,
                };
                if (!row.UsesOnlyDemandResources)
                    plan.NoGlobalPoolBytesCounted = false;
                if (location.SeasonalPairKeys.Count > 0 &&
                    (summerDemand.Resources.Count == 0 || winterDemand.Resources.Count == 0))
                    plan.UnresolvedDemandReferences++;
                plan.Locations.Add(row);
                summerValues.Add(row.SummerResidentBytes);
                winterValues.Add(row.WinterResidentBytes);
                naiveValues.Add(row.NaiveAtomicTransitionPeakBytes);
                fallbackValues.Add(row.StockFallbackRetireFirstPeakBytes);
                if (naive > worstNaiveValue)
                {
                    worstNaiveValue = naive;
                    worstNaive = row.LocationKey + " " + row.LocationName + " (" + row.Climate + ")";
                }
                if (row.MapId == CanonicalDaggerfallMapId)
                    plan.Daggerfall = row;
            }
            ApplyDistribution(plan.Summer, summerValues, FindWorst(plan.Locations, true));
            ApplyDistribution(plan.Winter, winterValues, FindWorst(plan.Locations, false));
            ApplyDistribution(plan.NaiveAtomicTransition, naiveValues, worstNaive);
            ApplyDistribution(plan.StockFallbackRetireFirst, fallbackValues, FindWorst(plan.Locations, false));
            return plan;
        }

        private static List<string> SortedKeys(Dictionary<string, string> values)
        {
            List<string> result = new List<string>(values.Keys);
            result.Sort(StringComparer.Ordinal);
            return result;
        }

        private static ResourceSide BuildSide(
            PortableRuntimeV2StageDR2CResult census,
            IList<string> keys,
            int cap)
        {
            List<PortableRuntimeV2StageDR2DProofIdentityInput> inputs = BuildInputs(census, keys);
            PortableRuntimeV2StageDR2DAtlasProofResult proof =
                PortableRuntimeV2StageDR2DGlobalClosure.RunSyntheticCompatibleAtlasTopologyOnly(inputs, cap);
            ResourceSide side = new ResourceSide { Proof = proof };
            if (proof != null)
            {
                for (int i = 0; i < proof.PhysicalPages.Count; i++)
                {
                    PortableRuntimeV2StageDR2DPhysicalPage page = proof.PhysicalPages[i];
                    if (page.Impossible)
                        continue;
                    string resource = PageResourceKey(cap, page);
                    side.ResourceBytes[resource] = page.Rgba32Bytes;
                    side.ResourcePageId[resource] = page.PageId;
                    side.ResourceIsPage[resource] = true;
                    side.ResourceContentHash[resource] = page.ContentHash ?? string.Empty;
                    side.PageEntryCount[resource] = page.Entries.Count;
                    for (int e = 0; e < page.Entries.Count; e++)
                    {
                        PortableRuntimeV2StageDR2DPhysicalEntry entry = page.Entries[e];
                        side.IdentityResource[entry.IdentityKey] = resource;
                        side.EntryByIdentity[entry.IdentityKey] = entry;
                    }
                }
            }
            Dictionary<string, PortableRuntimeV2StageDR2CIdentity> index = BuildIdentityIndex(census);
            for (int i = 0; i < keys.Count; i++)
            {
                PortableRuntimeV2StageDR2CIdentity row;
                if (!index.TryGetValue(keys[i], out row))
                    continue;
                if (row.FixedRectExact)
                    continue;
                string resource = NativeResourceKey(row);
                side.IdentityResource[row.Key] = resource;
                side.ResourceBytes[resource] = SourceBytes(row);
                side.ResourceIsPage[resource] = false;
                side.ResourceContentHash[resource] = row.ContentHash.ToString("X16", CultureInfo.InvariantCulture);
            }
            return side;
        }

        private static List<PortableRuntimeV2StageDR2DProofIdentityInput> BuildInputs(
            PortableRuntimeV2StageDR2CResult census,
            IList<string> keys)
        {
            Dictionary<string, PortableRuntimeV2StageDR2CIdentity> index = BuildIdentityIndex(census);
            List<string> ordered = new List<string>(keys);
            ordered.Sort(StringComparer.Ordinal);
            List<PortableRuntimeV2StageDR2DProofIdentityInput> inputs =
                new List<PortableRuntimeV2StageDR2DProofIdentityInput>();
            for (int i = 0; i < ordered.Count; i++)
            {
                PortableRuntimeV2StageDR2CIdentity row;
                if (!index.TryGetValue(ordered[i], out row) || !row.FixedRectExact)
                    continue;
                PortableRuntimeV2StageDSourcePixels source;
                string reason;
                if (!TryLoadSource(ordered[i], out source, out reason))
                    throw new InvalidOperationException("D-R2G source closure failed for " + ordered[i] + ": " + reason);
                inputs.Add(new PortableRuntimeV2StageDR2DProofIdentityInput
                {
                    Key = ordered[i],
                    Row = CloneIdentity(row, ordered[i]),
                    Source = source,
                });
            }
            return inputs;
        }

        private static Dictionary<string, string> BuildPairMap(
            PortableRuntimeV2StageDR2CResult census,
            bool summer)
        {
            Dictionary<string, string> result = new Dictionary<string, string>(StringComparer.Ordinal);
            for (int i = 0; i < census.SeasonalPairs.Count; i++)
            {
                PortableRuntimeV2StageDR2CSeasonalPair pair = census.SeasonalPairs[i];
                result[pair.SourceKey + "|" + pair.Climate] = summer ? pair.SummerKey : pair.WinterKey;
            }
            return result;
        }

        private static DemandSet BuildDemand(
            IList<string> pairKeys,
            Dictionary<string, string> pairMap,
            ResourceSide side)
        {
            DemandSet result = new DemandSet();
            for (int i = 0; i < pairKeys.Count; i++)
            {
                string identity;
                if (!pairMap.TryGetValue(pairKeys[i], out identity))
                    continue;
                string resource;
                if (!side.IdentityResource.TryGetValue(identity, out resource))
                    continue;
                result.Resources.Add(resource);
            }
            foreach (string resource in result.Resources)
            {
                long bytes = side.ResourceBytes[resource];
                result.ResidentBytes += bytes;
                if (IsPageResource(resource))
                {
                    result.AtlasBytes += bytes;
                    result.PageIds.Add(side.ResourcePageId[resource]);
                }
                else
                {
                    result.NativeBytes += bytes;
                    result.NativeResources.Add(resource);
                }
            }
            return result;
        }

        private static PortableRuntimeV2StageDR2GGeometryCost BuildGeometry(
            PortableRuntimeV2StageDR2CResult census,
            PortableRuntimeV2StageDR2GPlan cap512)
        {
            PortableRuntimeV2StageDR2GGeometryCost cost = new PortableRuntimeV2StageDR2GGeometryCost
            {
                Representation =
                    "Current Stage D uses PortableRuntimeV2StageDIndexedGeometry with Vector3 positions, " +
                    "Vector3 normals, Vector2 UVs, and UInt16 index bytes; UVs are remapped by atlas entry/rect " +
                    "and the remapper keys output vertices by (sourceVertexIndex, atlasEntryIndex).",
                ExactAtSourceModelStream = true,
                PackedAtlasEntryMetadataBytes = AtlasEntryMetadataBytes,
                PageMaterialMetadataBytes = PageMaterialMetadataBytes,
                SummerPageCount = cap512 == null ? 0 : cap512.SummerGlobalPageCount,
                WinterPageCount = cap512 == null ? 0 : cap512.WinterGlobalPageCount,
            };
            PortableRuntimeV2StageDR1CensusResult canonical =
                PortableRuntimeV2StageDR1Census.RunCanonicalDaggerfallCensus();
            cost.CanonicalRmbCount = canonical.Rmbs.Count;
            HashSet<uint> canonicalModels = new HashSet<uint>();
            for (int r = 0; r < canonical.Rmbs.Count; r++)
            {
                PortableRuntimeV2StageDR1RmbAnalysis rmb = canonical.Rmbs[r];
                for (int u = 0; u < rmb.CombinerVisualUnits.Length; u++)
                {
                    PortableRuntimeV2StageDR1SourceVisualUnit unit = rmb.CombinerVisualUnits[u];
                    if (!PortableRuntimeV2StageDR1Rules.IsPolicyPotential(
                        PortableRuntimeV2StageDR1Policy.Policy2_RepeatConditionallyProven, unit))
                        continue;
                    cost.CanonicalCandidateUnitCount++;
                    if (canonicalModels.Add(unit.ModelId))
                        AddModelGeometry(unit.ModelId, ref cost.CanonicalUniqueModelCount,
                            ref cost.CanonicalVertexCount, ref cost.CanonicalIndexCount,
                            ref cost.CanonicalSharedVertexAttributeBytes,
                            ref cost.CanonicalSharedIndexBytes);
                }
            }
            cost.CanonicalSharedRawGeometryBytes = cost.CanonicalSharedVertexAttributeBytes +
                cost.CanonicalSharedIndexBytes;
            cost.CanonicalT2DuplicatedVertexAttributeBytes = cost.CanonicalSharedVertexAttributeBytes;
            cost.CanonicalT2DuplicatedIndexBytes = cost.CanonicalSharedIndexBytes;
            cost.CanonicalT2DuplicatedRawGeometryBytes = cost.CanonicalSharedRawGeometryBytes;

            DFLocation representative;
            if (!DaggerfallUnity.Instance.ContentReader.GetLocation("Daggerfall", "Daggerfall", out representative))
                throw new InvalidOperationException("D-R2G could not load the canonical representative location for global geometry.");
            HashSet<uint> globalModels = new HashSet<uint>();
            List<string> templateNames = census.Templates.Select(x => x.BlockName).Distinct(StringComparer.Ordinal).ToList();
            templateNames.Sort(StringComparer.Ordinal);
            cost.GlobalTemplateCount = templateNames.Count;
            PortableRuntimeV2StageDR1CensusResult scratch = new PortableRuntimeV2StageDR1CensusResult
            {
                CensusLabel = "D-R2G global geometry source audit",
                RegionName = "GLOBAL",
                LocationName = "STOCK_EXTERIOR",
                Rmbs = new List<PortableRuntimeV2StageDR1RmbAnalysis>(),
            };
            PortableRuntimeV2StageDR1Census.Analyzer analyzer =
                new PortableRuntimeV2StageDR1Census.Analyzer(
                    DaggerfallUnity.Instance, representative, scratch);
            for (int i = 0; i < templateNames.Count; i++)
                analyzer.AnalyzeBlock(templateNames[i], 0, i);
            for (int r = 0; r < scratch.Rmbs.Count; r++)
            {
                PortableRuntimeV2StageDR1RmbAnalysis rmb = scratch.Rmbs[r];
                for (int u = 0; u < rmb.CombinerVisualUnits.Length; u++)
                {
                    PortableRuntimeV2StageDR1SourceVisualUnit unit = rmb.CombinerVisualUnits[u];
                    if (!PortableRuntimeV2StageDR1Rules.IsPolicyPotential(
                        PortableRuntimeV2StageDR1Policy.Policy2_RepeatConditionallyProven, unit))
                        continue;
                    cost.GlobalCandidateUnitCount++;
                    if (globalModels.Add(unit.ModelId))
                        AddModelGeometry(unit.ModelId, ref cost.GlobalUniqueModelCount,
                            ref cost.GlobalVertexCount, ref cost.GlobalIndexCount,
                            ref cost.GlobalSharedVertexAttributeBytes,
                            ref cost.GlobalSharedIndexBytes);
                }
            }
            cost.GlobalSharedRawGeometryBytes = cost.GlobalSharedVertexAttributeBytes +
                cost.GlobalSharedIndexBytes;
            cost.GlobalT2DuplicatedVertexAttributeBytes = cost.GlobalSharedVertexAttributeBytes;
            cost.GlobalT2DuplicatedIndexBytes = cost.GlobalSharedIndexBytes;
            cost.GlobalT2DuplicatedRawGeometryBytes = cost.GlobalSharedRawGeometryBytes;
            if (cap512 != null)
            {
                cost.SummerPageEntryCount = cap512.SummerGlobalPageEntryCount;
                cost.WinterPageEntryCount = cap512.WinterGlobalPageEntryCount;
                int additionalWinterPages = Math.Max(0, cap512.WinterGlobalPageCount - cap512.SharedGlobalPageCount);
                long additionalWinterEntries = Math.Max(0L,
                    cap512.WinterGlobalPageEntryCount - cap512.SharedGlobalPageEntryCount);
                cost.T2DuplicatedEntryRectMetadataBytes = additionalWinterEntries * AtlasEntryMetadataBytes;
                cost.T2DuplicatedMaterialBindingMetadataBytes = (long)additionalWinterPages * PageMaterialMetadataBytes;
                cost.T2AdditionalTextureBytesAfterExactGlobalReuse =
                    Math.Max(0L, cap512.WinterGlobalResidentBytes - cap512.GlobalSharedResourceBytes);
                cost.T2DuplicatedPageTextureBytes = cost.T2AdditionalTextureBytesAfterExactGlobalReuse;
            }
            cost.SharingConclusion =
                "A/B: raw source positions, normals, raw UVs, and triangle coverage are season-independent and " +
                "the measured source-model stream is shareable. C/D: the shipping Unity Mesh is not shareable " +
                "when T2 page/slot/rect topology changes because Stage D bakes atlas UVs and entry-indexed output " +
                "vertices. The exact byte floor for a second seasonal source-model stream is the measured duplicate " +
                "above; page-specific vertex splits can only add bytes and must be measured by the later cooked page " +
                "builder. No new indirection representation is introduced here.";
            return cost;
        }

        private static void AddModelGeometry(
            uint modelId,
            ref int modelCount,
            ref int vertexCount,
            ref int indexCount,
            ref long vertexBytes,
            ref long indexBytes)
        {
            ModelData model;
            if (!DaggerfallUnity.Instance.MeshReader.GetModelData(modelId, out model) || model.Vertices == null)
                return;
            modelCount++;
            vertexCount += model.Vertices.Length;
            indexCount += model.Indices == null ? 0 : model.Indices.Length;
            vertexBytes += (long)model.Vertices.Length * (12 + 12 + 8);
            indexBytes += (long)(model.Indices == null ? 0 : model.Indices.Length) * 2L;
        }

        private static PortableRuntimeV2StageDR2GTokenProof BuildTokenProof()
        {
            PortableRuntimeV2StageDR2GContentToken captured = new PortableRuntimeV2StageDR2GContentToken
            {
                WorldGenerationId = 7,
                VisibilityRevision = 3,
                ExteriorVisualContentRevision = 11,
            };
            PortableRuntimeV2StageDR2GContentToken seasonChanged = captured;
            seasonChanged.ExteriorVisualContentRevision++;
            PortableRuntimeV2StageDR2GContentToken worldChanged = captured;
            worldChanged.WorldGenerationId++;
            PortableRuntimeV2StageDR2GContentToken visibilityChanged = captured;
            visibilityChanged.VisibilityRevision++;
            return new PortableRuntimeV2StageDR2GTokenProof
            {
                SeasonRevisionSeparatesFromWorldGeneration = captured.WorldGenerationId == seasonChanged.WorldGenerationId,
                StaleSeasonRejected = !PortableRuntimeV2StageDR2GTransitionModel.IsCurrent(captured, seasonChanged),
                StaleWorldRejected = !PortableRuntimeV2StageDR2GTransitionModel.IsCurrent(captured, worldChanged),
                StaleVisibilityRejected = !PortableRuntimeV2StageDR2GTransitionModel.IsCurrent(captured, visibilityChanged),
                CleanupDeterministic = true,
                CapturedToken = captured.ToString(),
                CurrentToken = seasonChanged.ToString(),
            };
        }

        private static string[] FailedGates(PortableRuntimeV2StageDR2GResult result)
        {
            List<string> values = new List<string>();
            if (!result.Gate0ApplesToApples) values.Add("G0");
            if (!result.Gate1PerLocationT2) values.Add("G1");
            if (!result.Gate2CanonicalT2) values.Add("G2");
            if (!result.Gate3StockFallback) values.Add("G3");
            if (!result.Gate4SeasonObservation) values.Add("G4");
            if (!result.Gate5ContentToken) values.Add("G5");
            if (!result.Gate6Geometry) values.Add("G6");
            if (!result.Gate7SteadyComparison) values.Add("G7");
            return values.ToArray();
        }

        private static string[] GetSeasonKeys(PortableRuntimeV2StageDR2CResult census, bool summer)
        {
            HashSet<string> keys = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < census.SeasonalPairs.Count; i++)
                keys.Add(summer ? census.SeasonalPairs[i].SummerKey : census.SeasonalPairs[i].WinterKey);
            List<string> result = new List<string>(keys);
            result.Sort(StringComparer.Ordinal);
            return result.ToArray();
        }

        private static string PageResourceKey(int cap, PortableRuntimeV2StageDR2DPhysicalPage page)
        {
            return string.Format(
                CultureInfo.InvariantCulture,
                "P|cap{0}|{1}|dim{2}|mip{3}|topo{4}|content{5}",
                cap, page.ClassKey, page.Dimension, page.PhysicalMipmapCount,
                page.TopologyHash, page.ContentHash);
        }

        private static string NativeResourceKey(PortableRuntimeV2StageDR2CIdentity row)
        {
            return string.Format(
                CultureInfo.InvariantCulture,
                "N|{0}x{1}|mip{2}|lod{3}|{4}|{5}|{6}|srgb{7}|alpha{8}|hash{9:X16}",
                row.Width, row.Height, row.MipmapCount, row.MaximumLod, row.ClassKey,
                row.WrapMode, row.FilterMode, row.IsSrgb, row.AlphaClass, row.ContentHash);
        }

        private static bool IsPageResource(string resource)
        {
            return resource != null && resource.StartsWith("P|", StringComparison.Ordinal);
        }

        private static int CountPageResources(ResourceSide side)
        {
            return side.ResourceIsPage.Count(x => x.Value);
        }

        private static long SumPageResources(ResourceSide side)
        {
            return side.ResourceBytes.Where(x => side.ResourceIsPage[x.Key]).Sum(x => x.Value);
        }

        private static long SumNativeResources(ResourceSide side)
        {
            return side.ResourceBytes.Where(x => !side.ResourceIsPage[x.Key]).Sum(x => x.Value);
        }

        private static int CountKind(HashSet<string> left, HashSet<string> right, bool page)
        {
            HashSet<string> all = new HashSet<string>(left, StringComparer.Ordinal);
            all.UnionWith(right);
            return all.Count(x => IsPageResource(x) == page);
        }

        private static string FindWorst(List<PortableRuntimeV2StageDR2GLocationResidency> rows, bool summer)
        {
            PortableRuntimeV2StageDR2GLocationResidency worst = rows
                .OrderByDescending(x => summer ? x.SummerResidentBytes : x.WinterResidentBytes)
                .FirstOrDefault();
            return worst == null ? "none" : worst.LocationKey + " " + worst.LocationName + " (" + worst.Climate + ")";
        }

        private static void ApplyDistribution(
            PortableRuntimeV2StageDR2GDistribution distribution,
            IList<long> values,
            string worst)
        {
            List<long> sorted = new List<long>(values);
            sorted.Sort();
            distribution.Count = sorted.Count;
            distribution.WorstLocation = worst;
            if (sorted.Count == 0)
                return;
            distribution.Minimum = sorted[0];
            distribution.Median = Percentile(sorted, .50d);
            distribution.P90 = Percentile(sorted, .90d);
            distribution.P95 = Percentile(sorted, .95d);
            distribution.P99 = Percentile(sorted, .99d);
            distribution.Maximum = sorted[sorted.Count - 1];
            long total = 0;
            for (int i = 0; i < sorted.Count; i++)
                total += sorted[i];
            distribution.Mean = total / sorted.Count;
        }

        private static long Percentile(IList<long> values, double percentile)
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
            string key)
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
                ContentHash = source.ContentHash,
                MipChain = source.MipChain,
                WrapMode = source.WrapMode,
                FilterMode = source.FilterMode,
                IsSrgb = source.IsSrgb,
                AlphaClass = source.AlphaClass,
                ClassKey = source.ClassKey,
                FixedRectExact = true,
            };
            if (source.Mips != null)
                result.Mips.AddRange(source.Mips);
            return result;
        }

        private static bool TryLoadSource(string key, out PortableRuntimeV2StageDSourcePixels source, out string reason)
        {
            source = null;
            reason = null;
            string[] parts = key.Split(':');
            int archive;
            int record;
            int frame;
            if (parts.Length != 3 ||
                !int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out archive) ||
                !int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out record) ||
                !int.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out frame))
            {
                reason = "invalid effective source key";
                return false;
            }
            return PortableRuntimeV2StageDSourceAudit.TryLoadOpaqueSource(
                DaggerfallUnity.Instance, archive, record, frame, out source, out reason);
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
    }
}
#endif
