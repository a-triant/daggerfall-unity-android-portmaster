#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Utility;
using UnityEditor;
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2.Editor
{
    public enum PortableRuntimeV2StageDR1SourceClass
    {
        RmbSubrecordExteriorModel = 0,
        RmbMisc3dProp = 1,
        StandaloneSpecialOrReplacement = 2,
    }

    public enum PortableRuntimeV2StageDR1PotentialVisualClass
    {
        PotentialV2_InRangeOpaque = 0,
        PotentialV2_RepeatOpaquePendingMipProof = 1,
        LegacyVisual_SpecialMaterial = 2,
        LegacyVisual_Animated = 3,
        LegacyVisual_CutoutOrTransparent = 4,
        LegacyVisual_WindowEmissiveSpectral = 5,
        LegacyVisual_CustomOrReplacementRisk = 6,
        LegacyVisual_MirroredOrUnsupported = 7,
        LegacyVisual_Unknown = 8,
        RejectedInvalidSource = 9,
    }

    public enum PortableRuntimeV2StageDR1CoverageState
    {
        FullyPotentialV2_InRange = 0,
        FullyPotentialV2_IfRepeatProven = 1,
        MixedPotentialAndLegacy = 2,
        FullyLegacy = 3,
        InvalidUnknown = 4,
    }

    public enum PortableRuntimeV2StageDR1Policy
    {
        Policy0_CurrentProvenLive = 0,
        Policy1_InRangeVisuals = 1,
        Policy2_RepeatConditionallyProven = 2,
    }

    public enum PortableRuntimeV2StageDR1RendererCoverage
    {
        FullyCoverable = 0,
        PartiallyCoverable = 1,
        NotCoverable = 2,
        Unknown = 3,
    }

    /// <summary>
    /// Pure identity, fan-triangle, and stock-bucket rules for Stage D-R1.
    /// These methods deliberately do not inspect Unity objects or mutate stock
    /// runtime state, which makes them suitable for focused EditMode tests.
    /// </summary>
    public static class PortableRuntimeV2StageDR1Rules
    {
        public const int BuildingDoorArchive = 74;
        public const int DungeonEntranceDoorArchive = 56;
        public const int DungeonRuinEntranceDoorArchive = 331;
        public const int ScourgExteriorArchive = 156;
        public const int DungeonExitDoorArchive = 95;

        public static int CountPlaneTriangles(int pointCount)
        {
            return pointCount < 3 ? 0 : pointCount - 2;
        }

        public static bool IsDoorDesignatedSubmesh(int textureArchive, int textureRecord)
        {
            int baseTextureArchive = textureArchive - (textureArchive / 100) * 100;
            int doorArchive = textureArchive;
            if (doorArchive > 100 &&
                doorArchive != DungeonRuinEntranceDoorArchive &&
                doorArchive != ScourgExteriorArchive)
            {
                doorArchive = baseTextureArchive;
            }

            switch (doorArchive)
            {
                case BuildingDoorArchive:
                case DungeonEntranceDoorArchive:
                case DungeonExitDoorArchive:
                    return true;
                case DungeonRuinEntranceDoorArchive:
                    return textureRecord > 0;
                default:
                    return false;
            }
        }

        public static int MakeStockMaterialKey(int textureArchive, int textureRecord)
        {
            return MaterialReader.MakeTextureKey(
                (short)textureArchive,
                (byte)textureRecord,
                (byte)0);
        }

        public static string BuildSourceObjectId(
            string rmbIdentity,
            PortableRuntimeV2StageDR1SourceClass originalSourceClass,
            PortableRuntimeV2StageDR1SourceClass analysisSourceClass,
            int subrecordIndex,
            int objectIndex,
            uint modelId)
        {
            return string.Format(
                CultureInfo.InvariantCulture,
                "{0}|original={1}|class={2}|subrecord={3}|object={4}|model={5:X8}",
                rmbIdentity ?? string.Empty,
                originalSourceClass,
                analysisSourceClass,
                subrecordIndex,
                objectIndex,
                modelId);
        }

        public static string BuildVisualUnitId(
            string sourceObjectId,
            PortableRuntimeV2StageDR1SourceClass originalSourceClass,
            PortableRuntimeV2StageDR1SourceClass analysisSourceClass,
            int submeshIndex,
            int textureArchive,
            int textureRecord,
            int frame)
        {
            return string.Format(
                CultureInfo.InvariantCulture,
                "{0}|original={1}|class={2}|submesh={3}|tex={4}:{5}:{6}",
                sourceObjectId ?? string.Empty,
                originalSourceClass,
                analysisSourceClass,
                submeshIndex,
                textureArchive,
                textureRecord,
                frame);
        }

        public static bool IsPolicyPotential(
            PortableRuntimeV2StageDR1Policy policy,
            PortableRuntimeV2StageDR1SourceVisualUnit unit)
        {
            if (unit == null || unit.InvalidSource || unit.CustomReplacementRisk)
                return false;

            if (policy == PortableRuntimeV2StageDR1Policy.Policy0_CurrentProvenLive)
                return false;

            if (unit.PotentialVisualClass == PortableRuntimeV2StageDR1PotentialVisualClass.PotentialV2_InRangeOpaque)
                return true;

            return policy == PortableRuntimeV2StageDR1Policy.Policy2_RepeatConditionallyProven &&
                unit.PotentialVisualClass == PortableRuntimeV2StageDR1PotentialVisualClass.PotentialV2_RepeatOpaquePendingMipProof;
        }

        public static PortableRuntimeV2StageDR1CoverageState ClassifyBucket(
            IList<PortableRuntimeV2StageDR1SourceVisualUnit> contributions,
            PortableRuntimeV2StageDR1Policy policy)
        {
            if (contributions == null || contributions.Count == 0)
                return PortableRuntimeV2StageDR1CoverageState.InvalidUnknown;

            bool anyPotential = false;
            bool anyLegacy = false;
            bool anyUnknown = false;
            bool anyRepeat = false;
            bool allInRange = true;

            for (int i = 0; i < contributions.Count; i++)
            {
                PortableRuntimeV2StageDR1SourceVisualUnit unit = contributions[i];
                if (unit == null || unit.InvalidSource ||
                    unit.PotentialVisualClass == PortableRuntimeV2StageDR1PotentialVisualClass.LegacyVisual_Unknown ||
                    unit.PotentialVisualClass == PortableRuntimeV2StageDR1PotentialVisualClass.RejectedInvalidSource)
                {
                    anyUnknown = true;
                    continue;
                }

                bool potential = IsPolicyPotential(policy, unit);
                if (potential)
                {
                    anyPotential = true;
                    if (unit.PotentialVisualClass != PortableRuntimeV2StageDR1PotentialVisualClass.PotentialV2_InRangeOpaque)
                    {
                        anyRepeat = true;
                        allInRange = false;
                    }
                }
                else
                {
                    anyLegacy = true;
                }
            }

            if (anyUnknown)
                return PortableRuntimeV2StageDR1CoverageState.InvalidUnknown;
            if (!anyPotential)
                return PortableRuntimeV2StageDR1CoverageState.FullyLegacy;
            if (anyLegacy)
                return PortableRuntimeV2StageDR1CoverageState.MixedPotentialAndLegacy;
            if (anyRepeat || !allInRange)
                return PortableRuntimeV2StageDR1CoverageState.FullyPotentialV2_IfRepeatProven;
            return PortableRuntimeV2StageDR1CoverageState.FullyPotentialV2_InRange;
        }

        public static bool IsRemovableWithoutSourceSplit(PortableRuntimeV2StageDR1CoverageState state)
        {
            return state == PortableRuntimeV2StageDR1CoverageState.FullyPotentialV2_InRange ||
                state == PortableRuntimeV2StageDR1CoverageState.FullyPotentialV2_IfRepeatProven;
        }

        public static string CoverageStateName(PortableRuntimeV2StageDR1CoverageState state)
        {
            return state.ToString();
        }
    }

    [Serializable]
    public sealed class PortableRuntimeV2StageDR1MaterialAudit
    {
        public int TextureArchive;
        public int TextureRecord;
        public int Frame;
        public int StockMaterialKey;
        public bool HasMaterial;
        public bool SourceOpaqueProven;
        public bool SourceUnknown;
        public bool Animated;
        public bool CutoutOrTransparent;
        public bool Window;
        public bool Emissive;
        public bool Spectral;
        public bool NormalMapped;
        public bool SpecialMaterial;
        public bool WrapModeKnown;
        public TextureWrapMode WrapMode;
        public FilterMode FilterMode;
        public int SourceMipCount;
        public int FrameCount;
        public string ShaderName;
        public string ExplicitReason;

        public string Flags
        {
            get
            {
                List<string> flags = new List<string>();
                if (Animated) flags.Add("animated");
                if (CutoutOrTransparent) flags.Add("cutout/transparent");
                if (Window) flags.Add("window");
                if (Emissive) flags.Add("emissive");
                if (Spectral) flags.Add("spectral");
                if (NormalMapped) flags.Add("normal");
                if (!WrapModeKnown) flags.Add("wrap-unknown");
                else if (WrapMode == TextureWrapMode.Repeat) flags.Add("repeat");
                else if (WrapMode == TextureWrapMode.Clamp) flags.Add("clamp");
                else flags.Add("mirror/unsupported");
                return flags.Count == 0 ? "none" : string.Join(",", flags.ToArray());
            }
        }
    }

    [Serializable]
    public sealed class PortableRuntimeV2StageDR1SourceVisualUnit
    {
        public string VisualUnitId;
        public string SourceObjectId;
        public PortableRuntimeV2StageDR1SourceClass SourceClass;
        public PortableRuntimeV2StageDR1SourceClass OriginalSourceClass;
        public string RmbIdentity;
        public int SubrecordIndex;
        public int ObjectIndex;
        public uint ModelId;
        public int SourceSubmeshIndex;
        public string ModelDataIdentity;
        public Matrix4x4 AuthoritativeTransform;
        public int SourceTriangleCount;
        public int SourceIndexStart;
        public int SourceIndexCount;
        public int SourcePlaneCount;
        public int ModelDoorCount;
        public int DoorPlaneCount;
        public int DoorTriangleCount;
        public int ShellPlaneCount;
        public int ShellTriangleCount;
        public bool ParentRecordHasDoorSemantics;
        public int TextureArchive;
        public int TextureRecord;
        public int Frame;
        public int StockMaterialKey;
        public bool Repeat;
        public bool Clamp;
        public bool OrdinaryOpaque;
        public bool SpecialMaterial;
        public bool Animated;
        public bool CutoutOrTransparent;
        public bool Window;
        public bool Emissive;
        public bool Spectral;
        public bool MirroredOrUnsupported;
        public bool CustomReplacementRisk;
        public bool InvalidSource;
        public bool UVsFinite;
        public bool UVsInRange;
        public bool CombinerEligibleContribution;
        public string SemanticAuthority = "Legacy";
        public string CollisionAuthority = "Legacy";
        public PortableRuntimeV2StageDR1PotentialVisualClass PotentialVisualClass;
        public string ExplicitReason;
        public PortableRuntimeV2StageDR1MaterialAudit MaterialAudit;
    }

    [Serializable]
    public sealed class PortableRuntimeV2StageDR1SourceObject
    {
        public string SourceObjectId;
        public string RmbIdentity;
        public PortableRuntimeV2StageDR1SourceClass SourceClass;
        public PortableRuntimeV2StageDR1SourceClass OriginalSourceClass;
        public int SubrecordIndex;
        public int ObjectIndex;
        public uint ModelId;
        public string ModelDataIdentity;
        public Matrix4x4 AuthoritativeTransform;
        public bool CombinerEligible;
        public bool InvalidSource;
        public bool ReplacementEligibilityProven;
        public bool HasDoorSemantics;
        public bool DoorProvenanceExact;
        public int ModelDoorCount;
        public int SourceSubmeshCount;
        public int SourceTriangleCount;
        public int SourceMaterialCount;
        public string StandaloneReason;
        public List<PortableRuntimeV2StageDR1SourceVisualUnit> VisualUnits = new List<PortableRuntimeV2StageDR1SourceVisualUnit>();
    }

    [Serializable]
    public sealed class PortableRuntimeV2StageDR1CombinedMaterialBucket
    {
        public string RmbIdentity;
        public int StockMaterialKey;
        public int TextureArchive;
        public int TextureRecord;
        public int Frame;
        public List<string> SourceVisualUnitIds = new List<string>();
        public List<PortableRuntimeV2StageDR1SourceVisualUnit> Contributions = new List<PortableRuntimeV2StageDR1SourceVisualUnit>();
        public int ModelContributionCount;
        public int PropContributionCount;
        public int SourceSubmeshContributionCount;
        public int TotalTriangles;
        public int OrdinaryInRangeTriangles;
        public int RepeatPendingTriangles;
        public int SpecialFallbackTriangles;
        public int DoorSemanticContributionCount;
        public int ShellTriangleCount;
        public bool HasPotentialContribution;
        public bool HasLegacyContribution;
        public bool HasUnknownContribution;

        public PortableRuntimeV2StageDR1CoverageState GetCoverage(PortableRuntimeV2StageDR1Policy policy)
        {
            return PortableRuntimeV2StageDR1Rules.ClassifyBucket(Contributions, policy);
        }
    }

    [Serializable]
    public sealed class PortableRuntimeV2StageDR1RmbAnalysis
    {
        public string RmbIdentity;
        public string BlockName;
        public int BlockIndex;
        public int LayoutX;
        public int LayoutY;
        public PortableRuntimeV2StageDR1SourceObject[] SourceObjects = new PortableRuntimeV2StageDR1SourceObject[0];
        public PortableRuntimeV2StageDR1SourceVisualUnit[] AllVisualUnits = new PortableRuntimeV2StageDR1SourceVisualUnit[0];
        public PortableRuntimeV2StageDR1SourceVisualUnit[] CombinerVisualUnits = new PortableRuntimeV2StageDR1SourceVisualUnit[0];
        public PortableRuntimeV2StageDR1CombinedMaterialBucket[] CombinedMaterialBuckets = new PortableRuntimeV2StageDR1CombinedMaterialBucket[0];
        public bool SourceLoadSucceeded;
        public string SourceLoadError;
    }

    [Serializable]
    public sealed class PortableRuntimeV2StageDR1PolicyProjection
    {
        public PortableRuntimeV2StageDR1Policy Policy;
        public int CombinerInputSourceObjectCount;
        public int CombinerInputSourceUnitCount;
        public long CombinerInputTriangles;
        public int PotentialSourceObjectCount;
        public int PotentialSourceUnitCount;
        public long PotentialTriangles;
        public int LegacySourceObjectCount;
        public int LegacySourceUnitCount;
        public long LegacyTriangles;
        public int UnknownSourceObjectCount;
        public int UnknownSourceUnitCount;
        public long UnknownTriangles;
        public int FullyCoverableBucketCount;
        public int MixedBucketCount;
        public int LegacyOnlyBucketCount;
        public int UnknownBucketCount;
        public int TotalBucketCount;
        public int FullyCoverableRendererCount;
        public int PartiallyCoverableRendererCount;
        public int NotCoverableRendererCount;
        public int UnknownRendererCount;
        public long FutureSplitOnlyBucketOpportunity;
        public long FundamentallyLegacyBucketCount;

        public double PotentialTrianglePercent
        {
            get { return CombinerInputTriangles == 0 ? 0d : (double)PotentialTriangles / CombinerInputTriangles; }
        }

        public double FullyCoverableBucketPercent
        {
            get { return TotalBucketCount == 0 ? 0d : (double)FullyCoverableBucketCount / TotalBucketCount; }
        }
    }

    [Serializable]
    public sealed class PortableRuntimeV2StageDR1Totals
    {
        public int ModelObjectCount;
        public int ModelCombinerEligibleObjectCount;
        public int ModelStandaloneObjectCount;
        public int ModelSourceSubmeshCount;
        public long ModelTriangles;
        public int ModelCombinerMaterialContributions;
        public int PropObjectCount;
        public int PropCombinerEligibleObjectCount;
        public int PropStandaloneObjectCount;
        public int PropSourceSubmeshCount;
        public long PropTriangles;
        public int PropCombinerMaterialContributions;
        public int TotalCombinerInputObjectCount;
        public int TotalCombinerInputSourceSubmeshCount;
        public long TotalCombinerInputTriangles;
        public int TotalCombinerMaterialContributions;
        public int UniquePerRmbCombinedMaterialBucketCount;
        public int StandaloneObjectCount;
        public int StandaloneSourceSubmeshCount;
        public long StandaloneTriangles;
        public int StandaloneMaterialCount;
        public int InvalidOrUnknownObjectCount;
    }

    [Serializable]
    public sealed class PortableRuntimeV2StageDR1CensusResult
    {
        public string CensusLabel;
        public string RegionName;
        public string LocationName;
        public int MapId;
        public int RegionIndex;
        public int LocationIndex;
        public int LocationWidth;
        public int LocationHeight;
        public int ExpectedRmbLayoutCount;
        public bool Historical64CountMatches;
        public bool Historical64SourceSetIdentityProven;
        public string BlockLoadError;
        public List<PortableRuntimeV2StageDR1RmbAnalysis> Rmbs = new List<PortableRuntimeV2StageDR1RmbAnalysis>();
        public List<PortableRuntimeV2StageDR1PolicyProjection> Policies = new List<PortableRuntimeV2StageDR1PolicyProjection>();
        public PortableRuntimeV2StageDR1Totals Totals = new PortableRuntimeV2StageDR1Totals();
        public const int HistoricalModelOnlyRecordCount = 794;
        public const long HistoricalModelOnlyTriangleCount = 57748;
        public const int HistoricalLiveCombinedModelsRendererCount = 67;
        public const int HistoricalLiveCombinedModelsMaterialSlotCount = 1278;

        public int ActualRmbCount
        {
            get { return Rmbs.Count; }
        }

        public int HistoricalModelOnlyRecordDelta
        {
            get { return Totals.ModelObjectCount - HistoricalModelOnlyRecordCount; }
        }

        public long HistoricalModelOnlyTriangleDelta
        {
            get { return Totals.ModelTriangles - HistoricalModelOnlyTriangleCount; }
        }

        public bool HistoricalModelOnlyCensusMatches
        {
            get
            {
                return Totals.ModelObjectCount == HistoricalModelOnlyRecordCount &&
                    Totals.ModelTriangles == HistoricalModelOnlyTriangleCount;
            }
        }

        public PortableRuntimeV2StageDR1PolicyProjection GetPolicy(PortableRuntimeV2StageDR1Policy policy)
        {
            for (int i = 0; i < Policies.Count; i++)
            {
                if (Policies[i].Policy == policy)
                    return Policies[i];
            }
            return null;
        }

        public string FormatBlockIdentities()
        {
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < Rmbs.Count; i++)
            {
                PortableRuntimeV2StageDR1RmbAnalysis rmb = Rmbs[i];
                sb.AppendFormat(
                    CultureInfo.InvariantCulture,
                    "{0},{1},{2},{3},{4},{5}",
                    rmb.LayoutX,
                    rmb.LayoutY,
                    rmb.BlockName,
                    rmb.BlockIndex,
                    rmb.SourceLoadSucceeded ? "loaded" : "failed",
                    rmb.RmbIdentity);
                if (!string.IsNullOrEmpty(rmb.SourceLoadError))
                    sb.Append(" | ").Append(rmb.SourceLoadError);
                if (i + 1 < Rmbs.Count)
                    sb.AppendLine();
            }
            return sb.ToString();
        }

        public string FormatSummary()
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendFormat(
                CultureInfo.InvariantCulture,
                "Stage D-R1 canonical source-location census: {0}/{1} map={2} width={3} height={4} expectedRmbs={5} actualRmbs={6} historical64CountMatches={7} historical64IdentityProven={8}",
                RegionName,
                LocationName,
                MapId,
                LocationWidth,
                LocationHeight,
                ExpectedRmbLayoutCount,
                ActualRmbCount,
                Historical64CountMatches,
                Historical64SourceSetIdentityProven);
            sb.AppendLine();
            sb.AppendFormat(
                CultureInfo.InvariantCulture,
                "modelPath objects={0} eligibleObjects={1} standalone={2} sourceSubmeshes={3} triangles={4} materialContributions={5}",
                Totals.ModelObjectCount,
                Totals.ModelCombinerEligibleObjectCount,
                Totals.ModelStandaloneObjectCount,
                Totals.ModelSourceSubmeshCount,
                Totals.ModelTriangles,
                Totals.ModelCombinerMaterialContributions);
            sb.AppendLine();
            sb.AppendFormat(
                CultureInfo.InvariantCulture,
                "propPath objects={0} eligibleObjects={1} standalone={2} sourceSubmeshes={3} triangles={4} materialContributions={5}",
                Totals.PropObjectCount,
                Totals.PropCombinerEligibleObjectCount,
                Totals.PropStandaloneObjectCount,
                Totals.PropSourceSubmeshCount,
                Totals.PropTriangles,
                Totals.PropCombinerMaterialContributions);
            sb.AppendLine();
            sb.AppendFormat(
                CultureInfo.InvariantCulture,
                "combinerInput objects={0} sourceSubmeshes={1} triangles={2} materialContributions={3} uniquePerRmbBuckets={4}",
                Totals.TotalCombinerInputObjectCount,
                Totals.TotalCombinerInputSourceSubmeshCount,
                Totals.TotalCombinerInputTriangles,
                Totals.TotalCombinerMaterialContributions,
                Totals.UniquePerRmbCombinedMaterialBucketCount);
            sb.AppendLine();
            sb.AppendFormat(
                CultureInfo.InvariantCulture,
                "standalone objects={0} sourceSubmeshes={1} triangles={2} materials={3} invalidOrUnknownObjects={4}",
                Totals.StandaloneObjectCount,
                Totals.StandaloneSourceSubmeshCount,
                Totals.StandaloneTriangles,
                Totals.StandaloneMaterialCount,
                Totals.InvalidOrUnknownObjectCount);
            for (int i = 0; i < Policies.Count; i++)
            {
                PortableRuntimeV2StageDR1PolicyProjection policy = Policies[i];
                sb.AppendLine();
                sb.AppendFormat(
                    CultureInfo.InvariantCulture,
                    "{0}: potentialUnits={1} potentialTriangles={2} ({3:P2}) fallbackUnits={4} fallbackTriangles={5} unknownUnits={6} unknownTriangles={7} buckets={8} fully={9} mixed={10} legacy={11} unknown={12} fullyPct={13:P2} renderers=fully:{14},partial:{15},legacy:{16},unknown:{17} futureSplitOnly={18} fundamentallyLegacy={19}",
                    policy.Policy,
                    policy.PotentialSourceUnitCount,
                    policy.PotentialTriangles,
                    policy.PotentialTrianglePercent,
                    policy.LegacySourceUnitCount,
                    policy.LegacyTriangles,
                    policy.UnknownSourceUnitCount,
                    policy.UnknownTriangles,
                    policy.TotalBucketCount,
                    policy.FullyCoverableBucketCount,
                    policy.MixedBucketCount,
                    policy.LegacyOnlyBucketCount,
                    policy.UnknownBucketCount,
                    policy.FullyCoverableBucketPercent,
                    policy.FullyCoverableRendererCount,
                    policy.PartiallyCoverableRendererCount,
                    policy.NotCoverableRendererCount,
                    policy.UnknownRendererCount,
                    policy.FutureSplitOnlyBucketOpportunity,
                    policy.FundamentallyLegacyBucketCount);
            }
            return sb.ToString();
        }
    }

    /// <summary>
    /// Exact read-only Editor/source census for the stock RMB CombinedModels
    /// ownership boundary. It never constructs an RMB layout, calls
    /// MeshReplacement, changes a renderer/collider/GameObject, or publishes a
    /// V2 page. All source objects are read from the canonical ContentReader
    /// and MeshReader paths while Play Mode is stopped.
    /// </summary>
    public static class PortableRuntimeV2StageDR1Census
    {
        private const float MiscPropsOffsetY = -4f;
        private const uint CityGateOpenModelId = 446;
        private const uint CityGateClosedModelId = 447;
        private const uint BulletinBoardModelId = 41739;

        private static PortableRuntimeV2StageDR1CensusResult lastResult;

        public static PortableRuntimeV2StageDR1CensusResult LastResult
        {
            get { return lastResult; }
        }

        [MenuItem("Portable Runtime V2/Stage D-R1/Run Canonical Daggerfall CombinedModels Census")]
        public static void RunCanonicalDaggerfallCensusMenu()
        {
            if (EditorApplication.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("Portable Runtime V2 Stage D-R1 refused to run in or during Play Mode.");
                return;
            }

            try
            {
                lastResult = RunCanonicalDaggerfallCensus();
                Debug.Log(lastResult.FormatSummary());
                Debug.Log("Stage D-R1 block identities (x,y,name,blockIndex,status,rmbIdentity):\n" + lastResult.FormatBlockIdentities());
            }
            catch (Exception exception)
            {
                Debug.LogError("Portable Runtime V2 Stage D-R1 census failed closed: " + exception);
            }
        }

        public static PortableRuntimeV2StageDR1CensusResult RunCanonicalDaggerfallCensus()
        {
            return RunCanonicalDaggerfallCensus(false);
        }

        /// <summary>
        /// Read-only source-record path for the Editor live qualification
        /// bridge. It is intentionally limited to the canonical Daggerfall
        /// source location; it never lays out a scene or enumerates the global
        /// world. The ordinary D-R1 entry point retains its stopped-Play-Mode
        /// guard.
        /// </summary>
        public static PortableRuntimeV2StageDR1CensusResult RunCanonicalDaggerfallCensusForLive()
        {
            if (!EditorApplication.isPlaying)
                throw new InvalidOperationException("The D-R3C source census requires Play Mode.");
            return RunCanonicalDaggerfallCensus(true);
        }

        private static PortableRuntimeV2StageDR1CensusResult RunCanonicalDaggerfallCensus(
            bool liveQualification)
        {
            if (!liveQualification &&
                (EditorApplication.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode))
                throw new InvalidOperationException("Stage D-R1 requires Play Mode to remain stopped.");

            DaggerfallUnity dfUnity = DaggerfallUnity.Instance;
            if (dfUnity == null || !dfUnity.IsReady || dfUnity.ContentReader == null ||
                !dfUnity.ContentReader.IsReady || dfUnity.MeshReader == null || !dfUnity.MeshReader.IsReady)
                throw new InvalidOperationException("DaggerfallUnity, ContentReader, and MeshReader must be ready before the read-only census.");

            DFLocation location;
            if (!dfUnity.ContentReader.GetLocation("Daggerfall", "Daggerfall", out location))
                throw new InvalidOperationException("Canonical Daggerfall/Daggerfall source location could not be loaded.");

            PortableRuntimeV2StageDR1CensusResult result = new PortableRuntimeV2StageDR1CensusResult
            {
                CensusLabel = "canonical Daggerfall source-location census",
                RegionName = location.RegionName,
                LocationName = location.Name,
                MapId = location.MapTableData.MapId,
                RegionIndex = location.RegionIndex,
                LocationIndex = location.LocationIndex,
                LocationWidth = location.Exterior.ExteriorData.Width,
                LocationHeight = location.Exterior.ExteriorData.Height,
                ExpectedRmbLayoutCount = location.Exterior.ExteriorData.Width * location.Exterior.ExteriorData.Height,
                Historical64SourceSetIdentityProven = false,
            };

            string[] blockNames = location.Exterior.ExteriorData.BlockNames;
            if (blockNames == null)
                throw new InvalidOperationException("Canonical Daggerfall source location has no exterior block-name array.");

            result.Historical64CountMatches = blockNames.Length == 64 && result.ExpectedRmbLayoutCount == 64;
            Analyzer analyzer = new Analyzer(dfUnity, location, result);
            for (int index = 0; index < blockNames.Length; index++)
            {
                int layoutX = result.LocationWidth == 0 ? 0 : index % result.LocationWidth;
                int layoutY = result.LocationWidth == 0 ? 0 : index / result.LocationWidth;
                analyzer.AnalyzeBlock(blockNames[index], layoutX, layoutY);
            }

            analyzer.Finish();
            return result;
        }

        public sealed class Analyzer
        {
            private readonly DaggerfallUnity dfUnity;
            private readonly DFLocation location;
            private readonly PortableRuntimeV2StageDR1CensusResult result;
            private readonly Dictionary<uint, ModelData> modelCache = new Dictionary<uint, ModelData>();
            private readonly Dictionary<uint, bool> modelValidityCache = new Dictionary<uint, bool>();
            private readonly Dictionary<int, PortableRuntimeV2StageDR1MaterialAudit> materialCache = new Dictionary<int, PortableRuntimeV2StageDR1MaterialAudit>();

            public Analyzer(
                DaggerfallUnity dfUnity,
                DFLocation location,
                PortableRuntimeV2StageDR1CensusResult result)
            {
                this.dfUnity = dfUnity;
                this.location = location;
                this.result = result;
            }

            public void AnalyzeBlock(string blockName, int layoutX, int layoutY)
            {
                DFBlock block;
                string rmbIdentity = string.Format(
                    CultureInfo.InvariantCulture,
                    "{0}/{1}/map{2}/block({3},{4})/{5}",
                    location.RegionName,
                    location.Name,
                    location.MapTableData.MapId,
                    layoutX,
                    layoutY,
                    blockName);

                PortableRuntimeV2StageDR1RmbAnalysis rmb = new PortableRuntimeV2StageDR1RmbAnalysis
                {
                    RmbIdentity = rmbIdentity,
                    BlockName = blockName,
                    LayoutX = layoutX,
                    LayoutY = layoutY,
                    SourceLoadSucceeded = false,
                };

                if (!dfUnity.ContentReader.GetBlock(blockName, out block) || block.Type != DFBlock.BlockTypes.Rmb)
                {
                    rmb.SourceLoadError = "Canonical ContentReader.GetBlock failed or did not return RMB data.";
                    result.Rmbs.Add(rmb);
                    return;
                }

                rmb.SourceLoadSucceeded = true;
                rmb.BlockIndex = block.Index;
                List<PortableRuntimeV2StageDR1SourceObject> objects = new List<PortableRuntimeV2StageDR1SourceObject>();
                List<PortableRuntimeV2StageDR1SourceVisualUnit> allUnits = new List<PortableRuntimeV2StageDR1SourceVisualUnit>();
                List<PortableRuntimeV2StageDR1SourceVisualUnit> combinerUnits = new List<PortableRuntimeV2StageDR1SourceVisualUnit>();

                DFBlock.RmbSubRecord[] subRecords = block.RmbBlock.SubRecords ?? new DFBlock.RmbSubRecord[0];
                for (int subrecordIndex = 0; subrecordIndex < subRecords.Length; subrecordIndex++)
                {
                    DFBlock.RmbBlock3dObjectRecord[] sourceObjects = subRecords[subrecordIndex].Exterior.Block3dObjectRecords;
                    if (sourceObjects == null)
                        continue;

                    for (int objectIndex = 0; objectIndex < sourceObjects.Length; objectIndex++)
                    {
                        DFBlock.RmbBlock3dObjectRecord source = sourceObjects[objectIndex];
                        PortableRuntimeV2SourceObjectBuild build = AnalyzeSourceObject(
                            rmbIdentity,
                            block.Index,
                            PortableRuntimeV2StageDR1SourceClass.RmbSubrecordExteriorModel,
                            subrecordIndex,
                            objectIndex,
                            source,
                            RMBLayout.GetExteriorModelMatrix(subRecords[subrecordIndex], source));
                        AddBuild(build, objects, allUnits, combinerUnits);
                    }
                }

                DFBlock.RmbBlock3dObjectRecord[] props = block.RmbBlock.Misc3dObjectRecords ?? new DFBlock.RmbBlock3dObjectRecord[0];
                for (int objectIndex = 0; objectIndex < props.Length; objectIndex++)
                {
                    DFBlock.RmbBlock3dObjectRecord source = props[objectIndex];
                    PortableRuntimeV2SourceObjectBuild build = AnalyzeSourceObject(
                        rmbIdentity,
                        block.Index,
                        PortableRuntimeV2StageDR1SourceClass.RmbMisc3dProp,
                        -1,
                        objectIndex,
                        source,
                        GetMiscPropMatrix(source));
                    AddBuild(build, objects, allUnits, combinerUnits);
                }

                objects.Sort(CompareSourceObjects);
                allUnits.Sort(CompareVisualUnits);
                combinerUnits.Sort(CompareVisualUnits);
                rmb.SourceObjects = objects.ToArray();
                rmb.AllVisualUnits = allUnits.ToArray();
                rmb.CombinerVisualUnits = combinerUnits.ToArray();
                rmb.CombinedMaterialBuckets = BuildBuckets(rmbIdentity, combinerUnits);
                result.Rmbs.Add(rmb);
            }

            public void Finish()
            {
                result.Rmbs.Sort(delegate (PortableRuntimeV2StageDR1RmbAnalysis left, PortableRuntimeV2StageDR1RmbAnalysis right)
                {
                    int compare = left.LayoutY.CompareTo(right.LayoutY);
                    if (compare != 0) return compare;
                    compare = left.LayoutX.CompareTo(right.LayoutX);
                    if (compare != 0) return compare;
                    return string.CompareOrdinal(left.RmbIdentity, right.RmbIdentity);
                });
                result.Totals = ComputeTotals(result.Rmbs);
                result.Policies.Clear();
                result.Policies.Add(BuildPolicy(result, PortableRuntimeV2StageDR1Policy.Policy0_CurrentProvenLive));
                result.Policies.Add(BuildPolicy(result, PortableRuntimeV2StageDR1Policy.Policy1_InRangeVisuals));
                result.Policies.Add(BuildPolicy(result, PortableRuntimeV2StageDR1Policy.Policy2_RepeatConditionallyProven));
            }

            private PortableRuntimeV2SourceObjectBuild AnalyzeSourceObject(
                string rmbIdentity,
                int blockIndex,
                PortableRuntimeV2StageDR1SourceClass originalSourceClass,
                int subrecordIndex,
                int objectIndex,
                DFBlock.RmbBlock3dObjectRecord source,
                Matrix4x4 transform)
            {
                PortableRuntimeV2SourceObjectBuild build = new PortableRuntimeV2SourceObjectBuild
                {
                    SourceObject = new PortableRuntimeV2StageDR1SourceObject
                    {
                        RmbIdentity = rmbIdentity,
                        OriginalSourceClass = originalSourceClass,
                        SourceClass = originalSourceClass,
                        SubrecordIndex = subrecordIndex,
                        ObjectIndex = objectIndex,
                        ModelId = source.ModelIdNum,
                        AuthoritativeTransform = transform,
                        ReplacementEligibilityProven = !DaggerfallUnity.Settings.AssetInjection,
                    }
                };

                string standaloneReason = GetStandaloneReason(originalSourceClass, source.ModelIdNum);
                bool combinerEligible = string.IsNullOrEmpty(standaloneReason);
                if (!build.SourceObject.ReplacementEligibilityProven)
                {
                    combinerEligible = false;
                    standaloneReason = "Asset injection is enabled; stock MeshReplacement eligibility is unresolved, so D-R1 fails closed.";
                }

                build.SourceObject.CombinerEligible = combinerEligible;
                build.SourceObject.StandaloneReason = standaloneReason;
                if (!combinerEligible)
                    build.SourceObject.SourceClass = PortableRuntimeV2StageDR1SourceClass.StandaloneSpecialOrReplacement;
                build.SourceObject.SourceObjectId = PortableRuntimeV2StageDR1Rules.BuildSourceObjectId(
                    rmbIdentity,
                    originalSourceClass,
                    build.SourceObject.SourceClass,
                    subrecordIndex,
                    objectIndex,
                    source.ModelIdNum);

                ModelData modelData;
                bool hasModelData = TryGetModelData(source.ModelIdNum, out modelData);
                if (!hasModelData)
                {
                    build.SourceObject.InvalidSource = true;
                    build.SourceObject.StandaloneReason = "MeshReader.GetModelData did not provide canonical ModelData.";
                    build.SourceObject.CombinerEligible = false;
                    build.SourceObject.SourceClass = PortableRuntimeV2StageDR1SourceClass.StandaloneSpecialOrReplacement;
                    return build;
                }

                build.SourceObject.ModelDataIdentity = BuildModelDataIdentity(source.ModelIdNum, modelData);
                build.SourceObject.ModelDoorCount = modelData.Doors == null ? 0 : modelData.Doors.Length;
                build.SourceObject.HasDoorSemantics = build.SourceObject.ModelDoorCount > 0;

                string modelError;
                if (!ValidateModelStructure(modelData, out modelError))
                {
                    build.SourceObject.InvalidSource = true;
                    build.SourceObject.DoorProvenanceExact = false;
                    build.SourceObject.StandaloneReason = modelError;
                    build.SourceObject.CombinerEligible = false;
                    build.SourceObject.SourceClass = PortableRuntimeV2StageDR1SourceClass.StandaloneSpecialOrReplacement;
                    return build;
                }

                bool exactDoorProvenance = true;
                int countedDoorPlanes = 0;
                for (int i = 0; i < modelData.DFMesh.SubMeshes.Length; i++)
                {
                    if (PortableRuntimeV2StageDR1Rules.IsDoorDesignatedSubmesh(
                        modelData.DFMesh.SubMeshes[i].TextureArchive,
                        modelData.DFMesh.SubMeshes[i].TextureRecord))
                        countedDoorPlanes += modelData.DFMesh.SubMeshes[i].Planes.Length;
                }
                exactDoorProvenance = countedDoorPlanes == build.SourceObject.ModelDoorCount;
                build.SourceObject.DoorProvenanceExact = exactDoorProvenance;
                if (!exactDoorProvenance)
                {
                    build.SourceObject.InvalidSource = true;
                    build.SourceObject.CombinerEligible = false;
                    build.SourceObject.SourceClass = PortableRuntimeV2StageDR1SourceClass.StandaloneSpecialOrReplacement;
                    build.SourceObject.StandaloneReason = string.Format(
                        CultureInfo.InvariantCulture,
                        "Exact door provenance mismatch: designated DFMesh planes={0}, ModelDoor count={1}.",
                        countedDoorPlanes,
                        build.SourceObject.ModelDoorCount);
                }

                for (int submeshIndex = 0; submeshIndex < modelData.SubMeshes.Length; submeshIndex++)
                {
                    ModelData.SubMeshData modelSubmesh = modelData.SubMeshes[submeshIndex];
                    DFMesh.DFSubMesh sourceSubmesh = modelData.DFMesh.SubMeshes[submeshIndex];
                    int doorPlaneCount = PortableRuntimeV2StageDR1Rules.IsDoorDesignatedSubmesh(
                        sourceSubmesh.TextureArchive,
                        sourceSubmesh.TextureRecord) ? sourceSubmesh.Planes.Length : 0;
                    int doorTriangleCount = 0;
                    int allPlaneTriangleCount = 0;
                    for (int planeIndex = 0; planeIndex < sourceSubmesh.Planes.Length; planeIndex++)
                    {
                        int planeTriangles = PortableRuntimeV2StageDR1Rules.CountPlaneTriangles(sourceSubmesh.Planes[planeIndex].Points.Length);
                        allPlaneTriangleCount += planeTriangles;
                        if (doorPlaneCount > 0)
                            doorTriangleCount += planeTriangles;
                    }

                    PortableRuntimeV2StageDR1MaterialAudit material = AuditMaterial(
                        sourceSubmesh.TextureArchive,
                        sourceSubmesh.TextureRecord);
                    bool unitInvalid = allPlaneTriangleCount != modelSubmesh.PrimitiveCount ||
                        modelSubmesh.StartIndex < 0 ||
                        modelSubmesh.PrimitiveCount < 0 ||
                        modelSubmesh.StartIndex + modelSubmesh.PrimitiveCount * 3 > modelData.Indices.Length;
                    PortableRuntimeV2StageDR1SourceVisualUnit unit = BuildVisualUnit(
                        build.SourceObject,
                        modelData,
                        modelSubmesh,
                        submeshIndex,
                        sourceSubmesh,
                        transform,
                        material,
                        doorPlaneCount,
                        doorTriangleCount,
                        unitInvalid,
                        allPlaneTriangleCount);
                    build.SourceObject.VisualUnits.Add(unit);
                }

                PopulateObjectTotals(build.SourceObject);
                if (build.SourceObject.InvalidSource)
                    build.SourceObject.CombinerEligible = false;
                if (!build.SourceObject.CombinerEligible && string.IsNullOrEmpty(build.SourceObject.StandaloneReason))
                    build.SourceObject.StandaloneReason = "Stock standalone/fallback path.";
                if (!build.SourceObject.CombinerEligible)
                {
                    for (int i = 0; i < build.SourceObject.VisualUnits.Count; i++)
                    {
                        PortableRuntimeV2StageDR1SourceVisualUnit unit = build.SourceObject.VisualUnits[i];
                        unit.SourceClass = PortableRuntimeV2StageDR1SourceClass.StandaloneSpecialOrReplacement;
                        unit.CombinerEligibleContribution = false;
                        unit.VisualUnitId = PortableRuntimeV2StageDR1Rules.BuildVisualUnitId(
                            build.SourceObject.SourceObjectId,
                            build.SourceObject.OriginalSourceClass,
                            unit.SourceClass,
                            unit.SourceSubmeshIndex,
                            unit.TextureArchive,
                            unit.TextureRecord,
                            unit.Frame);
                        unit.PotentialVisualClass =
                            build.SourceObject.InvalidSource || unit.InvalidSource
                                ? PortableRuntimeV2StageDR1PotentialVisualClass.RejectedInvalidSource
                                : PortableRuntimeV2StageDR1PotentialVisualClass.LegacyVisual_CustomOrReplacementRisk;
                        unit.ExplicitReason = build.SourceObject.StandaloneReason;
                    }
                }
                return build;
            }

            private string GetStandaloneReason(
                PortableRuntimeV2StageDR1SourceClass originalSourceClass,
                uint modelId)
            {
                if (!dfUnity.Option_CombineRMB)
                    return "Stock RMB combiner disabled (Option_CombineRMB=false).";
                if (originalSourceClass == PortableRuntimeV2StageDR1SourceClass.RmbSubrecordExteriorModel &&
                    (modelId == CityGateOpenModelId || modelId == CityGateClosedModelId))
                    return "Stock subrecord model is a city gate and is created standalone.";
                if (modelId == BulletinBoardModelId)
                    return "Stock model is a bulletin board and is created standalone.";

                try
                {
                    if (PlayerActivate.HasCustomActivation(modelId))
                        return "Stock model has custom activation and is created standalone.";
                }
                catch (Exception exception)
                {
                    return "Custom activation eligibility could not be proven read-only: " + exception.Message;
                }
                return null;
            }

            private void AddBuild(
                PortableRuntimeV2SourceObjectBuild build,
                List<PortableRuntimeV2StageDR1SourceObject> objects,
                List<PortableRuntimeV2StageDR1SourceVisualUnit> allUnits,
                List<PortableRuntimeV2StageDR1SourceVisualUnit> combinerUnits)
            {
                PortableRuntimeV2StageDR1SourceObject sourceObject = build.SourceObject;
                PopulateObjectTotals(sourceObject);
                objects.Add(sourceObject);
                for (int i = 0; i < sourceObject.VisualUnits.Count; i++)
                {
                    PortableRuntimeV2StageDR1SourceVisualUnit unit = sourceObject.VisualUnits[i];
                    allUnits.Add(unit);
                    if (sourceObject.CombinerEligible && !sourceObject.InvalidSource && !unit.InvalidSource)
                    {
                        unit.CombinerEligibleContribution = true;
                        combinerUnits.Add(unit);
                    }
                }
            }

            private bool TryGetModelData(uint modelId, out ModelData modelData)
            {
                if (modelValidityCache.ContainsKey(modelId))
                {
                    modelData = modelCache[modelId];
                    return modelValidityCache[modelId];
                }

                bool success = dfUnity.MeshReader.GetModelData(modelId, out modelData);
                modelValidityCache.Add(modelId, success);
                if (success)
                    modelCache.Add(modelId, modelData);
                else
                    modelCache.Add(modelId, new ModelData());
                return success;
            }

            private PortableRuntimeV2StageDR1MaterialAudit AuditMaterial(int archive, int record)
            {
                int key = PortableRuntimeV2StageDR1Rules.MakeStockMaterialKey(archive, record);
                PortableRuntimeV2StageDR1MaterialAudit cached;
                if (materialCache.TryGetValue(key, out cached))
                    return cached;

                PortableRuntimeV2StageDR1MaterialAudit audit = new PortableRuntimeV2StageDR1MaterialAudit
                {
                    TextureArchive = archive,
                    TextureRecord = record,
                    Frame = 0,
                    StockMaterialKey = key,
                    WrapMode = TextureWrapMode.Clamp,
                    FilterMode = FilterMode.Point,
                    SourceMipCount = 0,
                    FrameCount = 0,
                    ExplicitReason = string.Empty,
                };

                try
                {
                    CachedMaterial material;
                    if (!dfUnity.MaterialReader.GetCachedMaterial(archive, record, 0, out material))
                    {
                        audit.SourceUnknown = true;
                        audit.ExplicitReason = "MaterialReader.GetCachedMaterial did not resolve the source material.";
                        materialCache.Add(key, audit);
                        return audit;
                    }

                    audit.HasMaterial = material.material != null || material.albedoMap != null;
                    audit.Window = material.isWindow || ClimateSwaps.IsExteriorWindow(archive, record);
                    audit.Spectral = TextureFile.IsSpectralArchive(archive);
                    audit.Animated = material.singleFrameCount > 1 || material.framesPerSecond > 0;
                    audit.FrameCount = material.singleFrameCount;
                    audit.NormalMapped = material.normalMap != null;
                    audit.Emissive = material.emissionMap != null;
                    if (dfUnity.MaterialReader.TextureReader != null)
                        audit.Emissive |= dfUnity.MaterialReader.TextureReader.IsEmissive(archive, record);

                    if (material.material != null)
                    {
                        audit.ShaderName = material.material.shader == null ? string.Empty : material.material.shader.name;
                        audit.CutoutOrTransparent = material.material.IsKeywordEnabled(KeyWords.CutOut) ||
                            material.material.IsKeywordEnabled(KeyWords.Fade) ||
                            material.material.IsKeywordEnabled(KeyWords.Transparent);
                        audit.Emissive |= material.material.IsKeywordEnabled(KeyWords.Emission);
                    }

                    Texture2D albedo = material.albedoMap;
                    if (albedo != null)
                    {
                        audit.WrapModeKnown = albedo.wrapMode == TextureWrapMode.Clamp ||
                            albedo.wrapMode == TextureWrapMode.Repeat ||
                            albedo.wrapMode == TextureWrapMode.Mirror ||
                            albedo.wrapMode == TextureWrapMode.MirrorOnce;
                        audit.WrapMode = albedo.wrapMode;
                        audit.FilterMode = albedo.filterMode;
                        audit.SourceMipCount = albedo.mipmapCount;
                    }

                    audit.SpecialMaterial = audit.Window || audit.Emissive || audit.Spectral || audit.NormalMapped ||
                        audit.CutoutOrTransparent || audit.Animated;

                    if (!audit.SpecialMaterial && audit.HasMaterial)
                    {
                        PortableRuntimeV2StageDSourcePixels opaqueSource;
                        string reason;
                        if (PortableRuntimeV2StageDSourceAudit.TryLoadOpaqueSource(
                            dfUnity,
                            archive,
                            record,
                            0,
                            out opaqueSource,
                            out reason))
                        {
                            audit.SourceOpaqueProven = true;
                            audit.WrapModeKnown = opaqueSource.SourceWrapMode == TextureWrapMode.Clamp ||
                                opaqueSource.SourceWrapMode == TextureWrapMode.Repeat;
                            audit.WrapMode = opaqueSource.SourceWrapMode;
                            audit.FilterMode = opaqueSource.SourceFilterMode;
                            audit.SourceMipCount = opaqueSource.SourceMipCount;
                            audit.FrameCount = 1;
                        }
                        else
                        {
                            audit.ExplicitReason = reason;
                            string lower = reason == null ? string.Empty : reason.ToLowerInvariant();
                            if (lower.Contains("alpha/cutout") || lower.Contains("transparent"))
                                audit.CutoutOrTransparent = true;
                            else if (lower.Contains("mirror"))
                                audit.SpecialMaterial = true;
                            else
                                audit.SourceUnknown = true;
                        }
                    }

                    if (string.IsNullOrEmpty(audit.ExplicitReason))
                        audit.ExplicitReason = audit.Flags;
                }
                catch (Exception exception)
                {
                    audit.SourceUnknown = true;
                    audit.ExplicitReason = "Read-only material audit failed: " + exception.Message;
                }

                materialCache.Add(key, audit);
                return audit;
            }

            private static PortableRuntimeV2StageDR1SourceVisualUnit BuildVisualUnit(
                PortableRuntimeV2StageDR1SourceObject sourceObject,
                ModelData modelData,
                ModelData.SubMeshData modelSubmesh,
                int submeshIndex,
                DFMesh.DFSubMesh sourceSubmesh,
                Matrix4x4 transform,
                PortableRuntimeV2StageDR1MaterialAudit material,
                int doorPlaneCount,
                int doorTriangleCount,
                bool unitInvalid,
                int planeTriangleCount)
            {
                PortableRuntimeV2StageDR1SourceVisualUnit unit = new PortableRuntimeV2StageDR1SourceVisualUnit
                {
                    SourceObjectId = sourceObject.SourceObjectId,
                    SourceClass = sourceObject.SourceClass,
                    OriginalSourceClass = sourceObject.OriginalSourceClass,
                    RmbIdentity = sourceObject.RmbIdentity,
                    SubrecordIndex = sourceObject.SubrecordIndex,
                    ObjectIndex = sourceObject.ObjectIndex,
                    ModelId = sourceObject.ModelId,
                    SourceSubmeshIndex = submeshIndex,
                    ModelDataIdentity = sourceObject.ModelDataIdentity,
                    AuthoritativeTransform = transform,
                    SourceTriangleCount = modelSubmesh.PrimitiveCount,
                    SourceIndexStart = modelSubmesh.StartIndex,
                    SourceIndexCount = modelSubmesh.PrimitiveCount * 3,
                    SourcePlaneCount = sourceSubmesh.Planes.Length,
                    ModelDoorCount = sourceObject.ModelDoorCount,
                    DoorPlaneCount = doorPlaneCount,
                    DoorTriangleCount = doorTriangleCount,
                    ShellPlaneCount = sourceSubmesh.Planes.Length - doorPlaneCount,
                    ShellTriangleCount = planeTriangleCount - doorTriangleCount,
                    ParentRecordHasDoorSemantics = sourceObject.HasDoorSemantics,
                    TextureArchive = sourceSubmesh.TextureArchive,
                    TextureRecord = sourceSubmesh.TextureRecord,
                    Frame = 0,
                    StockMaterialKey = PortableRuntimeV2StageDR1Rules.MakeStockMaterialKey(
                        sourceSubmesh.TextureArchive,
                        sourceSubmesh.TextureRecord),
                    MaterialAudit = material,
                    CustomReplacementRisk = !sourceObject.ReplacementEligibilityProven,
                    InvalidSource = unitInvalid || !sourceObject.DoorProvenanceExact,
                    UVsFinite = true,
                    UVsInRange = true,
                    SemanticAuthority = "Legacy",
                    CollisionAuthority = "Legacy",
                };

                for (int index = modelSubmesh.StartIndex; index < modelSubmesh.StartIndex + modelSubmesh.PrimitiveCount * 3; index++)
                {
                    int vertexIndex = modelData.Indices[index];
                    if (vertexIndex < 0 || vertexIndex >= modelData.UVs.Length)
                    {
                        unit.InvalidSource = true;
                        unit.UVsFinite = false;
                        unit.UVsInRange = false;
                        continue;
                    }
                    Vector2 uv = modelData.UVs[vertexIndex];
                    bool finite = IsFinite(uv.x) && IsFinite(uv.y);
                    unit.UVsFinite &= finite;
                    unit.UVsInRange &= finite && PortableRuntimeV2StageDSourceClassification.IsUnitRange(uv);
                }

                unit.Repeat = material != null && material.WrapModeKnown && material.WrapMode == TextureWrapMode.Repeat;
                unit.Clamp = material != null && material.WrapModeKnown && material.WrapMode == TextureWrapMode.Clamp;
                unit.Animated = material != null && material.Animated;
                unit.CutoutOrTransparent = material != null && material.CutoutOrTransparent;
                unit.Window = material != null && material.Window;
                unit.Emissive = material != null && material.Emissive;
                unit.Spectral = material != null && material.Spectral;
                unit.SpecialMaterial = material != null && material.SpecialMaterial;
                unit.MirroredOrUnsupported = material == null ||
                    !material.WrapModeKnown ||
                    (material.WrapMode != TextureWrapMode.Clamp && material.WrapMode != TextureWrapMode.Repeat) ||
                    transform.determinant < 0f;
                unit.OrdinaryOpaque = material != null && material.SourceOpaqueProven &&
                    !unit.SpecialMaterial && unit.UVsFinite && !unit.MirroredOrUnsupported;

                if (unit.InvalidSource)
                {
                    unit.PotentialVisualClass = PortableRuntimeV2StageDR1PotentialVisualClass.RejectedInvalidSource;
                    unit.ExplicitReason = "Invalid ModelData/index/plane or ambiguous door provenance.";
                }
                else if (unit.CustomReplacementRisk)
                {
                    unit.PotentialVisualClass = PortableRuntimeV2StageDR1PotentialVisualClass.LegacyVisual_CustomOrReplacementRisk;
                    unit.ExplicitReason = "Custom/replacement eligibility is unresolved; fail closed.";
                }
                else if (unit.Animated)
                {
                    unit.PotentialVisualClass = PortableRuntimeV2StageDR1PotentialVisualClass.LegacyVisual_Animated;
                    unit.ExplicitReason = "Source material has multiple frames or runtime animation.";
                }
                else if (unit.Window || unit.Emissive || unit.Spectral)
                {
                    unit.PotentialVisualClass = PortableRuntimeV2StageDR1PotentialVisualClass.LegacyVisual_WindowEmissiveSpectral;
                    unit.ExplicitReason = material == null ? "Window/emissive/spectral material metadata unavailable." : material.Flags;
                }
                else if (unit.CutoutOrTransparent)
                {
                    unit.PotentialVisualClass = PortableRuntimeV2StageDR1PotentialVisualClass.LegacyVisual_CutoutOrTransparent;
                    unit.ExplicitReason = "Source material or pixels contain alpha-tested/transparent semantics.";
                }
                else if (unit.MirroredOrUnsupported || !unit.UVsFinite)
                {
                    unit.PotentialVisualClass = PortableRuntimeV2StageDR1PotentialVisualClass.LegacyVisual_MirroredOrUnsupported;
                    unit.ExplicitReason = "Mirror/unsupported wrap, reflected transform, or non-finite source UV.";
                }
                else if (material == null || material.SourceUnknown || !material.SourceOpaqueProven)
                {
                    unit.PotentialVisualClass = PortableRuntimeV2StageDR1PotentialVisualClass.LegacyVisual_Unknown;
                    unit.ExplicitReason = material == null ? "Material audit is unavailable." : material.ExplicitReason;
                }
                else if (unit.Repeat)
                {
                    unit.PotentialVisualClass = PortableRuntimeV2StageDR1PotentialVisualClass.PotentialV2_RepeatOpaquePendingMipProof;
                    unit.ExplicitReason = "Opaque Repeat source; future mip-safe Repeat backend remains unproven.";
                }
                else if (unit.Clamp && unit.UVsInRange)
                {
                    unit.PotentialVisualClass = PortableRuntimeV2StageDR1PotentialVisualClass.PotentialV2_InRangeOpaque;
                    unit.ExplicitReason = "Opaque Clamp source with finite in-range UVs.";
                }
                else
                {
                    unit.PotentialVisualClass = PortableRuntimeV2StageDR1PotentialVisualClass.LegacyVisual_Unknown;
                    unit.ExplicitReason = "Source UV/wrap combination is not proven for the ordinary opaque class.";
                }

                unit.VisualUnitId = PortableRuntimeV2StageDR1Rules.BuildVisualUnitId(
                    sourceObject.SourceObjectId,
                    sourceObject.OriginalSourceClass,
                    sourceObject.SourceClass,
                    submeshIndex,
                    unit.TextureArchive,
                    unit.TextureRecord,
                    unit.Frame);
                return unit;
            }

            private static bool ValidateModelStructure(ModelData modelData, out string error)
            {
                error = null;
                if (modelData.DFMesh.SubMeshes == null || modelData.SubMeshes == null ||
                    modelData.DFMesh.SubMeshes.Length != modelData.SubMeshes.Length ||
                    modelData.Indices == null || modelData.UVs == null || modelData.Vertices == null ||
                    modelData.Normals == null)
                {
                    error = "Canonical ModelData arrays/submesh counts are incomplete.";
                    return false;
                }
                if (modelData.Vertices.Length != modelData.Normals.Length ||
                    modelData.Vertices.Length != modelData.UVs.Length)
                {
                    error = "Canonical ModelData vertex attributes are not aligned.";
                    return false;
                }
                for (int i = 0; i < modelData.SubMeshes.Length; i++)
                {
                    ModelData.SubMeshData sm = modelData.SubMeshes[i];
                    if (sm.StartIndex < 0 || sm.PrimitiveCount < 0 ||
                        sm.StartIndex + sm.PrimitiveCount * 3 > modelData.Indices.Length)
                    {
                        error = "Canonical ModelData contains an invalid source submesh index range.";
                        return false;
                    }
                    for (int index = sm.StartIndex; index < sm.StartIndex + sm.PrimitiveCount * 3; index++)
                    {
                        if (modelData.Indices[index] < 0 || modelData.Indices[index] >= modelData.Vertices.Length)
                        {
                            error = "Canonical ModelData contains an out-of-range source index.";
                            return false;
                        }
                    }
                }
                return true;
            }

            private static void PopulateObjectTotals(PortableRuntimeV2StageDR1SourceObject sourceObject)
            {
                HashSet<int> materials = new HashSet<int>();
                sourceObject.SourceSubmeshCount = sourceObject.VisualUnits.Count;
                sourceObject.SourceTriangleCount = 0;
                for (int i = 0; i < sourceObject.VisualUnits.Count; i++)
                {
                    PortableRuntimeV2StageDR1SourceVisualUnit unit = sourceObject.VisualUnits[i];
                    sourceObject.SourceTriangleCount += unit.SourceTriangleCount;
                    materials.Add(unit.StockMaterialKey);
                }
                sourceObject.SourceMaterialCount = materials.Count;
            }

            public static PortableRuntimeV2StageDR1CombinedMaterialBucket[] BuildBuckets(
                string rmbIdentity,
                List<PortableRuntimeV2StageDR1SourceVisualUnit> combinerUnits)
            {
                Dictionary<int, PortableRuntimeV2StageDR1CombinedMaterialBucket> buckets =
                    new Dictionary<int, PortableRuntimeV2StageDR1CombinedMaterialBucket>();
                for (int i = 0; i < combinerUnits.Count; i++)
                {
                    PortableRuntimeV2StageDR1SourceVisualUnit unit = combinerUnits[i];
                    PortableRuntimeV2StageDR1CombinedMaterialBucket bucket;
                    if (!buckets.TryGetValue(unit.StockMaterialKey, out bucket))
                    {
                        int archive;
                        int record;
                        int frame;
                        MaterialReader.ReverseTextureKey(unit.StockMaterialKey, out archive, out record, out frame);
                        bucket = new PortableRuntimeV2StageDR1CombinedMaterialBucket
                        {
                            RmbIdentity = rmbIdentity,
                            StockMaterialKey = unit.StockMaterialKey,
                            TextureArchive = archive,
                            TextureRecord = record,
                            Frame = frame,
                        };
                        buckets.Add(unit.StockMaterialKey, bucket);
                    }

                    bucket.Contributions.Add(unit);
                    bucket.SourceVisualUnitIds.Add(unit.VisualUnitId);
                    bucket.SourceSubmeshContributionCount++;
                    bucket.TotalTriangles += unit.SourceTriangleCount;
                    bucket.ShellTriangleCount += unit.ShellTriangleCount;
                    if (unit.OriginalSourceClass == PortableRuntimeV2StageDR1SourceClass.RmbSubrecordExteriorModel)
                        bucket.ModelContributionCount++;
                    else if (unit.OriginalSourceClass == PortableRuntimeV2StageDR1SourceClass.RmbMisc3dProp)
                        bucket.PropContributionCount++;
                    if (unit.PotentialVisualClass == PortableRuntimeV2StageDR1PotentialVisualClass.PotentialV2_InRangeOpaque)
                        bucket.OrdinaryInRangeTriangles += unit.SourceTriangleCount;
                    else if (unit.PotentialVisualClass == PortableRuntimeV2StageDR1PotentialVisualClass.PotentialV2_RepeatOpaquePendingMipProof)
                        bucket.RepeatPendingTriangles += unit.SourceTriangleCount;
                    else
                        bucket.SpecialFallbackTriangles += unit.SourceTriangleCount;
                    if (unit.ParentRecordHasDoorSemantics)
                        bucket.DoorSemanticContributionCount++;
                }

                List<PortableRuntimeV2StageDR1CombinedMaterialBucket> ordered = new List<PortableRuntimeV2StageDR1CombinedMaterialBucket>(buckets.Values);
                ordered.Sort(delegate (PortableRuntimeV2StageDR1CombinedMaterialBucket left, PortableRuntimeV2StageDR1CombinedMaterialBucket right)
                {
                    return left.StockMaterialKey.CompareTo(right.StockMaterialKey);
                });
                for (int i = 0; i < ordered.Count; i++)
                {
                    ordered[i].Contributions.Sort(CompareVisualUnits);
                    ordered[i].SourceVisualUnitIds.Sort(StringComparer.Ordinal);
                    PortableRuntimeV2StageDR1CoverageState state = ordered[i].GetCoverage(PortableRuntimeV2StageDR1Policy.Policy2_RepeatConditionallyProven);
                    ordered[i].HasPotentialContribution = state == PortableRuntimeV2StageDR1CoverageState.FullyPotentialV2_InRange ||
                        state == PortableRuntimeV2StageDR1CoverageState.FullyPotentialV2_IfRepeatProven ||
                        state == PortableRuntimeV2StageDR1CoverageState.MixedPotentialAndLegacy;
                    ordered[i].HasLegacyContribution = state == PortableRuntimeV2StageDR1CoverageState.MixedPotentialAndLegacy ||
                        state == PortableRuntimeV2StageDR1CoverageState.FullyLegacy;
                    ordered[i].HasUnknownContribution = state == PortableRuntimeV2StageDR1CoverageState.InvalidUnknown;
                }
                return ordered.ToArray();
            }

            private static PortableRuntimeV2StageDR1Totals ComputeTotals(
                List<PortableRuntimeV2StageDR1RmbAnalysis> rmbs)
            {
                PortableRuntimeV2StageDR1Totals totals = new PortableRuntimeV2StageDR1Totals();
                HashSet<int> standaloneMaterials = new HashSet<int>();
                for (int r = 0; r < rmbs.Count; r++)
                {
                    PortableRuntimeV2StageDR1RmbAnalysis rmb = rmbs[r];
                    totals.UniquePerRmbCombinedMaterialBucketCount += rmb.CombinedMaterialBuckets.Length;
                    for (int o = 0; o < rmb.SourceObjects.Length; o++)
                    {
                        PortableRuntimeV2StageDR1SourceObject sourceObject = rmb.SourceObjects[o];
                        bool model = sourceObject.OriginalSourceClass == PortableRuntimeV2StageDR1SourceClass.RmbSubrecordExteriorModel;
                        bool prop = sourceObject.OriginalSourceClass == PortableRuntimeV2StageDR1SourceClass.RmbMisc3dProp;
                        if (model) totals.ModelObjectCount++;
                        if (prop) totals.PropObjectCount++;
                        if (sourceObject.CombinerEligible && !sourceObject.InvalidSource)
                        {
                            totals.TotalCombinerInputObjectCount++;
                            if (model) totals.ModelCombinerEligibleObjectCount++;
                            if (prop) totals.PropCombinerEligibleObjectCount++;
                        }
                        else
                        {
                            totals.StandaloneObjectCount++;
                            if (model) totals.ModelStandaloneObjectCount++;
                            if (prop) totals.PropStandaloneObjectCount++;
                        }
                        if (sourceObject.InvalidSource)
                            totals.InvalidOrUnknownObjectCount++;

                        if (model) totals.ModelSourceSubmeshCount += sourceObject.SourceSubmeshCount;
                        if (prop) totals.PropSourceSubmeshCount += sourceObject.SourceSubmeshCount;
                        if (model) totals.ModelTriangles += sourceObject.SourceTriangleCount;
                        if (prop) totals.PropTriangles += sourceObject.SourceTriangleCount;
                        if (sourceObject.CombinerEligible && !sourceObject.InvalidSource)
                        {
                            totals.TotalCombinerInputSourceSubmeshCount += sourceObject.SourceSubmeshCount;
                            totals.TotalCombinerInputTriangles += sourceObject.SourceTriangleCount;
                            totals.TotalCombinerMaterialContributions += sourceObject.SourceSubmeshCount;
                            if (model) totals.ModelCombinerMaterialContributions += sourceObject.SourceSubmeshCount;
                            if (prop) totals.PropCombinerMaterialContributions += sourceObject.SourceSubmeshCount;
                        }
                        else
                        {
                            totals.StandaloneSourceSubmeshCount += sourceObject.SourceSubmeshCount;
                            totals.StandaloneTriangles += sourceObject.SourceTriangleCount;
                            for (int u = 0; u < sourceObject.VisualUnits.Count; u++)
                                standaloneMaterials.Add(sourceObject.VisualUnits[u].StockMaterialKey);
                        }
                    }
                }
                totals.StandaloneMaterialCount = standaloneMaterials.Count;
                return totals;
            }

            private static PortableRuntimeV2StageDR1PolicyProjection BuildPolicy(
                PortableRuntimeV2StageDR1CensusResult result,
                PortableRuntimeV2StageDR1Policy policy)
            {
                PortableRuntimeV2StageDR1PolicyProjection projection = new PortableRuntimeV2StageDR1PolicyProjection
                {
                    Policy = policy,
                };
                HashSet<string> allSourceObjects = new HashSet<string>(StringComparer.Ordinal);
                HashSet<string> potentialObjects = new HashSet<string>(StringComparer.Ordinal);
                HashSet<string> legacyObjects = new HashSet<string>(StringComparer.Ordinal);
                HashSet<string> unknownObjects = new HashSet<string>(StringComparer.Ordinal);

                for (int r = 0; r < result.Rmbs.Count; r++)
                {
                    PortableRuntimeV2StageDR1RmbAnalysis rmb = result.Rmbs[r];
                    for (int u = 0; u < rmb.CombinerVisualUnits.Length; u++)
                    {
                        PortableRuntimeV2StageDR1SourceVisualUnit unit = rmb.CombinerVisualUnits[u];
                        allSourceObjects.Add(unit.SourceObjectId);
                        projection.CombinerInputSourceUnitCount++;
                        projection.CombinerInputTriangles += unit.SourceTriangleCount;
                        bool unknown = unit.InvalidSource ||
                            unit.PotentialVisualClass == PortableRuntimeV2StageDR1PotentialVisualClass.LegacyVisual_Unknown ||
                            unit.PotentialVisualClass == PortableRuntimeV2StageDR1PotentialVisualClass.RejectedInvalidSource;
                        bool potential = PortableRuntimeV2StageDR1Rules.IsPolicyPotential(policy, unit);
                        if (unknown)
                        {
                            projection.UnknownSourceUnitCount++;
                            projection.UnknownTriangles += unit.SourceTriangleCount;
                            unknownObjects.Add(unit.SourceObjectId);
                        }
                        else if (potential)
                        {
                            projection.PotentialSourceUnitCount++;
                            projection.PotentialTriangles += unit.SourceTriangleCount;
                            potentialObjects.Add(unit.SourceObjectId);
                        }
                        else
                        {
                            projection.LegacySourceUnitCount++;
                            projection.LegacyTriangles += unit.SourceTriangleCount;
                            legacyObjects.Add(unit.SourceObjectId);
                        }
                    }

                    for (int b = 0; b < rmb.CombinedMaterialBuckets.Length; b++)
                    {
                        PortableRuntimeV2StageDR1CombinedMaterialBucket bucket = rmb.CombinedMaterialBuckets[b];
                        PortableRuntimeV2StageDR1CoverageState state = bucket.GetCoverage(policy);
                        projection.TotalBucketCount++;
                        if (PortableRuntimeV2StageDR1Rules.IsRemovableWithoutSourceSplit(state))
                            projection.FullyCoverableBucketCount++;
                        else if (state == PortableRuntimeV2StageDR1CoverageState.MixedPotentialAndLegacy)
                            projection.MixedBucketCount++;
                        else if (state == PortableRuntimeV2StageDR1CoverageState.FullyLegacy)
                            projection.LegacyOnlyBucketCount++;
                        else
                            projection.UnknownBucketCount++;

                        if (state == PortableRuntimeV2StageDR1CoverageState.MixedPotentialAndLegacy)
                            projection.FutureSplitOnlyBucketOpportunity++;
                        if (state == PortableRuntimeV2StageDR1CoverageState.FullyLegacy)
                            projection.FundamentallyLegacyBucketCount++;
                    }
                }

                projection.CombinerInputSourceObjectCount = allSourceObjects.Count;
                projection.PotentialSourceObjectCount = potentialObjects.Count;
                projection.LegacySourceObjectCount = legacyObjects.Count;
                projection.UnknownSourceObjectCount = unknownObjects.Count;

                for (int r = 0; r < result.Rmbs.Count; r++)
                {
                    PortableRuntimeV2StageDR1RendererCoverage coverage = ClassifyRendererCoverage(
                        result.Rmbs[r],
                        policy);
                    switch (coverage)
                    {
                        case PortableRuntimeV2StageDR1RendererCoverage.FullyCoverable:
                            projection.FullyCoverableRendererCount++;
                            break;
                        case PortableRuntimeV2StageDR1RendererCoverage.PartiallyCoverable:
                            projection.PartiallyCoverableRendererCount++;
                            break;
                        case PortableRuntimeV2StageDR1RendererCoverage.NotCoverable:
                            projection.NotCoverableRendererCount++;
                            break;
                        default:
                            projection.UnknownRendererCount++;
                            break;
                    }
                }
                return projection;
            }

            private static PortableRuntimeV2StageDR1RendererCoverage ClassifyRendererCoverage(
                PortableRuntimeV2StageDR1RmbAnalysis rmb,
                PortableRuntimeV2StageDR1Policy policy)
            {
                if (rmb == null || !rmb.SourceLoadSucceeded || rmb.CombinedMaterialBuckets.Length == 0)
                    return PortableRuntimeV2StageDR1RendererCoverage.Unknown;
                bool anyPotential = false;
                bool anyUnknown = false;
                bool allFull = true;
                for (int i = 0; i < rmb.CombinedMaterialBuckets.Length; i++)
                {
                    PortableRuntimeV2StageDR1CoverageState state = rmb.CombinedMaterialBuckets[i].GetCoverage(policy);
                    if (state == PortableRuntimeV2StageDR1CoverageState.InvalidUnknown)
                        anyUnknown = true;
                    if (state == PortableRuntimeV2StageDR1CoverageState.MixedPotentialAndLegacy ||
                        PortableRuntimeV2StageDR1Rules.IsRemovableWithoutSourceSplit(state))
                        anyPotential = true;
                    if (!PortableRuntimeV2StageDR1Rules.IsRemovableWithoutSourceSplit(state))
                        allFull = false;
                }
                if (anyUnknown)
                    return PortableRuntimeV2StageDR1RendererCoverage.Unknown;
                if (allFull)
                    return PortableRuntimeV2StageDR1RendererCoverage.FullyCoverable;
                if (anyPotential)
                    return PortableRuntimeV2StageDR1RendererCoverage.PartiallyCoverable;
                return PortableRuntimeV2StageDR1RendererCoverage.NotCoverable;
            }
        }

        private sealed class PortableRuntimeV2SourceObjectBuild
        {
            public PortableRuntimeV2StageDR1SourceObject SourceObject;
        }

        private static Matrix4x4 GetMiscPropMatrix(DFBlock.RmbBlock3dObjectRecord obj)
        {
            Vector3 modelPosition = new Vector3(
                obj.XPos,
                -obj.YPos + MiscPropsOffsetY,
                obj.ZPos + BlocksFile.RMBDimension) * MeshReader.GlobalScale;
            Vector3 modelRotation = new Vector3(
                -obj.XRotation / BlocksFile.RotationDivisor,
                -obj.YRotation / BlocksFile.RotationDivisor,
                -obj.ZRotation / BlocksFile.RotationDivisor);
            return Matrix4x4.TRS(
                modelPosition,
                Quaternion.Euler(modelRotation),
                RMBLayout.GetModelScaleVector(obj));
        }

        private static string BuildModelDataIdentity(uint modelId, ModelData modelData)
        {
            return string.Format(
                CultureInfo.InvariantCulture,
                "ModelData:model={0:X8}:dfmesh={1}:submeshes={2}:vertices={3}:triangles={4}",
                modelId,
                modelData.DFMesh.ObjectId,
                modelData.SubMeshes == null ? 0 : modelData.SubMeshes.Length,
                modelData.Vertices == null ? 0 : modelData.Vertices.Length,
                modelData.Indices == null ? 0 : modelData.Indices.Length / 3);
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }

        private static int CompareSourceObjects(
            PortableRuntimeV2StageDR1SourceObject left,
            PortableRuntimeV2StageDR1SourceObject right)
        {
            return string.CompareOrdinal(left.SourceObjectId, right.SourceObjectId);
        }

        private static int CompareVisualUnits(
            PortableRuntimeV2StageDR1SourceVisualUnit left,
            PortableRuntimeV2StageDR1SourceVisualUnit right)
        {
            return string.CompareOrdinal(left.VisualUnitId, right.VisualUnitId);
        }
    }
}
#endif
