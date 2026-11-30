#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using DaggerfallWorkshop.Utility;
using UnityEditor;
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2.Editor
{
    [Serializable]
    public sealed class PortableRuntimeV2StageDR3GIdentityUse
    {
        public string EffectiveIdentity;
        public string SourceIdentity;
        public string RmbName;
        public string RmbIdentity;
        public int LayoutX;
        public int LayoutY;
        public string Coverage;
        public int SourceRecordIndex;
        public int ObjectIndex;
        public uint ModelId;
        public int SourceSubmeshIndex;
        public int SourceArchive;
        public int SourceTextureRecord;
        public int SourceFrame;
        public string Climate;
        public string Season;
        public int EffectiveArchive;
        public string PolicyClassification;
        public string StockBucketIdentity;
        public int TriangleCount;
        public string VisualUnitId;

        public string FormatCompact()
        {
            return string.Format(
                CultureInfo.InvariantCulture,
                "{0}|({1},{2})|{3}|source={4}:{5}:{6}|swap={7}:{8}:{9}|record={10}|object={11}|model={12}|submesh={13}|policy={14}|bucket={15}|triangles={16}|unit={17}",
                RmbName,
                LayoutX,
                LayoutY,
                Coverage,
                SourceArchive,
                SourceTextureRecord,
                SourceFrame,
                EffectiveArchive,
                SourceTextureRecord,
                SourceFrame,
                SourceRecordIndex,
                ObjectIndex,
                ModelId,
                SourceSubmeshIndex,
                PolicyClassification,
                StockBucketIdentity,
                TriangleCount,
                VisualUnitId);
        }
    }

    [Serializable]
    public sealed class PortableRuntimeV2StageDR3GSetDifference
    {
        public string Name;
        public List<string> Keys = new List<string>();
        public List<string> UsageLines = new List<string>();
    }

    [Serializable]
    public sealed class PortableRuntimeV2StageDR3GSeasonClosure
    {
        public string Season;
        public string Climate;
        public int FullRmbCount;
        public int CandidateBucketCount;
        public int CandidateUnitCount;
        public long CandidateTriangleCount;
        public string CandidateIdentityHash;
        public string FocusIdentity;
        public List<PortableRuntimeV2StageDR3GIdentityUse> CandidateUses =
            new List<PortableRuntimeV2StageDR3GIdentityUse>();
        public List<PortableRuntimeV2StageDR3GIdentityUse> LivePathUses =
            new List<PortableRuntimeV2StageDR3GIdentityUse>();
        public List<PortableRuntimeV2StageDR3GIdentityUse> FocusUses =
            new List<PortableRuntimeV2StageDR3GIdentityUse>();
        public List<string> S1 = new List<string>();
        public List<string> S2 = new List<string>();
        public List<string> S3 = new List<string>();
        public List<string> S4 = new List<string>();
        public List<string> S5 = new List<string>();
        public string S1Hash;
        public string S2Hash;
        public string S3Hash;
        public string S4Hash;
        public string S5Hash;
        public List<PortableRuntimeV2StageDR3GSetDifference> Differences =
            new List<PortableRuntimeV2StageDR3GSetDifference>();

        public bool RequiredDifferencesEmpty
        {
            get
            {
                return Difference("S1-S2").Keys.Count == 0 &&
                    Difference("S1-S3").Keys.Count == 0 &&
                    Difference("S1-S4").Keys.Count == 0 &&
                    Difference("S1-S5").Keys.Count == 0 &&
                    Difference("S5-S1").Keys.Count == 0;
            }
        }

        public PortableRuntimeV2StageDR3GSetDifference Difference(string name)
        {
            for (int i = 0; i < Differences.Count; i++)
                if (string.Equals(Differences[i].Name, name, StringComparison.Ordinal))
                    return Differences[i];
            return new PortableRuntimeV2StageDR3GSetDifference { Name = name };
        }
    }

    [Serializable]
    public sealed class PortableRuntimeV2StageDR3GResult
    {
        public bool Executed;
        public bool Passed;
        public string Failure;
        public int CanonicalRmbCount;
        public int FullRmbCount;
        public int PartialRmbCount;
        public int FullStockCandidateBuckets;
        public int FullCandidateUnits;
        public long FullCandidateTriangles;
        public int D2CGlobalLocationCount;
        public int D2CGlobalPlacementCount;
        public int D2CGlobalTemplateCount;
        public int D2CGlobalUnionIdentityCount;
        public int D2CGlobalSummerIdentityCount;
        public int D2CGlobalWinterIdentityCount;
        public int D2CGlobalCompatibleIdentityCount;
        public int D2CGlobalNativeIdentityCount;
        public int D2CGlobalTextureClassCount;
        public string D2CensusIdentityHash;
        public int T2Cap512SummerPageCount;
        public int T2Cap512WinterPageCount;
        public string SummerTopologyHash;
        public string WinterTopologyHash;
        public List<PortableRuntimeV2StageDR3GSeasonClosure> Seasons =
            new List<PortableRuntimeV2StageDR3GSeasonClosure>();

        public string FormatSummary()
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendFormat(
                CultureInfo.InvariantCulture,
                "Stage D-R3G: executed={0} passed={1} canonicalRmbs={2} Full={3} Partial={4} buckets={5} units={6} triangles={7} d2c={8}/{9}/{10}/{11} compatible/native/classes={12}/{13}/{14}",
                Executed,
                Passed,
                CanonicalRmbCount,
                FullRmbCount,
                PartialRmbCount,
                FullStockCandidateBuckets,
                FullCandidateUnits,
                FullCandidateTriangles,
                D2CGlobalSummerIdentityCount,
                D2CGlobalWinterIdentityCount,
                D2CGlobalUnionIdentityCount,
                D2CGlobalLocationCount,
                D2CGlobalCompatibleIdentityCount,
                D2CGlobalNativeIdentityCount,
                D2CGlobalTextureClassCount);
            sb.AppendLine();
            sb.AppendLine("D2C global hash=" + (D2CensusIdentityHash ?? string.Empty));
            sb.AppendLine("T2 cap512 pages=" + T2Cap512SummerPageCount + "/" + T2Cap512WinterPageCount +
                " hashes=" + (SummerTopologyHash ?? string.Empty) + "/" + (WinterTopologyHash ?? string.Empty));
            for (int i = 0; i < Seasons.Count; i++)
            {
                PortableRuntimeV2StageDR3GSeasonClosure season = Seasons[i];
                sb.AppendLine(string.Format(
                    CultureInfo.InvariantCulture,
                    "{0}: S1/S2/S3/S4/S5={1}/{2}/{3}/{4}/{5} hashes={6}/{7}/{8}/{9}/{10} uses={11} buckets={12} triangles={13}",
                    season.Season,
                    season.S1.Count,
                    season.S2.Count,
                    season.S3.Count,
                    season.S4.Count,
                    season.S5.Count,
                    season.S1Hash,
                    season.S2Hash,
                    season.S3Hash,
                    season.S4Hash,
                    season.S5Hash,
                    season.CandidateUnitCount,
                    season.CandidateBucketCount,
                    season.CandidateTriangleCount));
            }
            return sb.ToString();
        }

        public string FormatDetailed()
        {
            StringBuilder sb = new StringBuilder(32768);
            sb.Append(FormatSummary());
            for (int i = 0; i < Seasons.Count; i++)
            {
                PortableRuntimeV2StageDR3GSeasonClosure season = Seasons[i];
                sb.AppendLine();
                sb.AppendLine("SEASON " + season.Season + " climate=" + season.Climate);
                AppendList(sb, "S1", season.S1);
                AppendList(sb, "S2", season.S2);
                AppendList(sb, "S3", season.S3);
                AppendList(sb, "S4", season.S4);
                AppendList(sb, "S5", season.S5);
                for (int d = 0; d < season.Differences.Count; d++)
                {
                    PortableRuntimeV2StageDR3GSetDifference difference = season.Differences[d];
                    if (difference.Keys.Count == 0)
                        continue;
                    sb.AppendLine(difference.Name + "=" + string.Join(",", difference.Keys.ToArray()));
                    for (int u = 0; u < difference.UsageLines.Count; u++)
                        sb.AppendLine("  " + difference.UsageLines[u]);
                }
                sb.AppendLine("FOCUS " + season.FocusIdentity + " uses=" + season.FocusUses.Count);
                for (int u = 0; u < season.FocusUses.Count; u++)
                    sb.AppendLine("  " + season.FocusUses[u].FormatCompact());
            }
            return sb.ToString();
        }

        private static void AppendList(StringBuilder sb, string name, IList<string> values)
        {
            sb.AppendLine(name + "=" + string.Join(",", values == null ? new string[0] : new List<string>(values).ToArray()));
        }
    }

    public static class PortableRuntimeV2StageDR3GIdentityClosure
    {
        public const string MenuPath =
            "Portable Runtime V2/Stage D-R3G/Run Effective-Identity Closure Reconciliation";

        private static PortableRuntimeV2StageDR3GResult lastResult;
        private const string LastResultSessionStateKey =
            "PortableRuntimeV2.StageDR3G.LastResult";

        public static PortableRuntimeV2StageDR3GResult LastResult
        {
            get
            {
                if (lastResult == null)
                {
                    string json = SessionState.GetString(LastResultSessionStateKey, string.Empty);
                    if (!string.IsNullOrEmpty(json))
                    {
                        try
                        {
                            lastResult = JsonUtility.FromJson<PortableRuntimeV2StageDR3GResult>(json);
                        }
                        catch
                        {
                            lastResult = null;
                        }
                    }
                }
                return lastResult;
            }
        }

        public static string BuildSourceIdentityKey(int archive, int record, int frame)
        {
            return PortableRuntimeV2StageDR2ACorrectiveClimateRules.BuildStockMaterialKey(
                archive,
                record,
                frame);
        }

        public static string BuildEffectiveIdentityKey(
            int archive,
            int record,
            int frame,
            ClimateBases climate,
            ClimateSeason season)
        {
            return PortableRuntimeV2StageDR2ACorrectiveClimateRules.BuildEffectiveMaterialKey(
                archive,
                record,
                frame,
                climate,
                season);
        }

        public static string BuildMissingIdentityMessage(
            string effectiveKey,
            PortableRuntimeV2StageDR2CH1RmbPlan plan,
            PortableRuntimeV2StageDR1SourceVisualUnit unit,
            ClimateBases climate,
            ClimateSeason season)
        {
            return string.Format(
                CultureInfo.InvariantCulture,
                "D-R2C omitted candidate effective identity {0}. source={1}:{2}:{3}; climate={4}; season={5}; rmb={6}({7},{8}); model={9}; subrecord={10}; submesh={11}; policy={12}; unit={13}.",
                effectiveKey,
                unit.TextureArchive,
                unit.TextureRecord,
                unit.Frame,
                climate,
                season,
                plan.BlockName,
                plan.LayoutX,
                plan.LayoutY,
                unit.ModelId,
                unit.SubrecordIndex,
                unit.SourceSubmeshIndex,
                unit.PotentialVisualClass,
                unit.VisualUnitId);
        }

        public static List<PortableRuntimeV2StageDR3GIdentityUse> BuildCandidateUses(
            IList<PortableRuntimeV2StageDR1RmbAnalysis> census,
            IList<PortableRuntimeV2StageDR2CH1RmbPlan> plans,
            ClimateBases climate,
            ClimateSeason season,
            bool fullOnly)
        {
            Dictionary<string, PortableRuntimeV2StageDR2CH1RmbPlan> planByKey =
                new Dictionary<string, PortableRuntimeV2StageDR2CH1RmbPlan>(StringComparer.Ordinal);
            for (int i = 0; i < plans.Count; i++)
            {
                PortableRuntimeV2StageDR2CH1RmbPlan plan = plans[i];
                planByKey[BuildRmbPlanKey(plan.BlockName, plan.LayoutX, plan.LayoutY)] = plan;
            }
            List<PortableRuntimeV2StageDR3GIdentityUse> result =
                new List<PortableRuntimeV2StageDR3GIdentityUse>();
            for (int r = 0; r < census.Count; r++)
            {
                PortableRuntimeV2StageDR1RmbAnalysis rmb = census[r];
                PortableRuntimeV2StageDR2CH1RmbPlan plan;
                if (!planByKey.TryGetValue(BuildRmbPlanKey(rmb.BlockName, rmb.LayoutX, rmb.LayoutY), out plan))
                    continue;
                if (fullOnly && plan.Coverage != PortableRuntimeV2StageDR1RendererCoverage.FullyCoverable)
                    continue;
                for (int u = 0; u < rmb.CombinerVisualUnits.Length; u++)
                {
                    PortableRuntimeV2StageDR1SourceVisualUnit unit = rmb.CombinerVisualUnits[u];
                    if (!PortableRuntimeV2StageDR2CRules.IsPolicyCandidate(unit))
                        continue;
                    int effectiveArchive = ClimateSwaps.ApplyClimate(
                        unit.TextureArchive,
                        unit.TextureRecord,
                        climate,
                        season);
                    string sourceKey = BuildSourceIdentityKey(
                        unit.TextureArchive,
                        unit.TextureRecord,
                        unit.Frame);
                    string effectiveKey = BuildSourceIdentityKey(
                        effectiveArchive,
                        unit.TextureRecord,
                        unit.Frame);
                    result.Add(new PortableRuntimeV2StageDR3GIdentityUse
                    {
                        EffectiveIdentity = effectiveKey,
                        SourceIdentity = sourceKey,
                        RmbName = rmb.BlockName,
                        RmbIdentity = rmb.RmbIdentity,
                        LayoutX = rmb.LayoutX,
                        LayoutY = rmb.LayoutY,
                        Coverage = plan.Coverage.ToString(),
                        SourceRecordIndex = unit.SubrecordIndex,
                        ObjectIndex = unit.ObjectIndex,
                        ModelId = unit.ModelId,
                        SourceSubmeshIndex = unit.SourceSubmeshIndex,
                        SourceArchive = unit.TextureArchive,
                        SourceTextureRecord = unit.TextureRecord,
                        SourceFrame = unit.Frame,
                        Climate = climate.ToString(),
                        Season = season.ToString(),
                        EffectiveArchive = effectiveArchive,
                        PolicyClassification = unit.PotentialVisualClass.ToString(),
                        StockBucketIdentity = rmb.RmbIdentity + "|stockMaterial=" +
                            unit.StockMaterialKey.ToString(CultureInfo.InvariantCulture),
                        TriangleCount = unit.SourceTriangleCount,
                        VisualUnitId = unit.VisualUnitId,
                    });
                }
            }
            return result;
        }

        public static List<string> BuildIdentitySet(
            IList<PortableRuntimeV2StageDR3GIdentityUse> uses)
        {
            HashSet<string> values = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < uses.Count; i++)
                values.Add(uses[i].EffectiveIdentity);
            return Sorted(values);
        }

        public static List<string> Difference(IList<string> left, IList<string> right)
        {
            HashSet<string> other = new HashSet<string>(right, StringComparer.Ordinal);
            List<string> result = new List<string>();
            for (int i = 0; i < left.Count; i++)
                if (!other.Contains(left[i]))
                    result.Add(left[i]);
            result.Sort(StringComparer.Ordinal);
            return result;
        }

        [MenuItem(MenuPath)]
        public static void RunCanonicalAuditMenu()
        {
            lastResult = RunCanonicalAudit();
            SessionState.SetString(
                LastResultSessionStateKey,
                JsonUtility.ToJson(lastResult));
            if (lastResult.Passed)
                Debug.Log(lastResult.FormatDetailed());
            else
                Debug.LogError(lastResult.FormatDetailed());
        }

        public static PortableRuntimeV2StageDR3GResult RunCanonicalAudit()
        {
            PortableRuntimeV2StageDR3GResult result = new PortableRuntimeV2StageDR3GResult();
            try
            {
                RequireBoundary();
                PortableRuntimeV2StageDR2CResult d2c =
                    PortableRuntimeV2StageDR2CGlobalCensus.LastResult;
                if (d2c == null || !d2c.EnumerationComplete || !d2c.EffectiveIdentityClosureComplete)
                    d2c = PortableRuntimeV2StageDR2CGlobalCensus.RunCanonicalAudit();
                PortableRuntimeV2StageDR2GResult d2g =
                    PortableRuntimeV2StageDR2GDemandResidentArchitecture.LastResult;
                if (d2g == null || !d2g.Executed || !d2g.Passed || d2g.Cap512 == null)
                    d2g = PortableRuntimeV2StageDR2GDemandResidentArchitecture.RunCanonicalAudit();
                if (d2g.Cap512.SummerPhysicalIdentityKeys == null ||
                    d2g.Cap512.SummerPhysicalIdentityKeys.Count == 0 ||
                    d2g.Cap512.WinterPhysicalIdentityKeys == null ||
                    d2g.Cap512.WinterPhysicalIdentityKeys.Count == 0)
                    d2g = PortableRuntimeV2StageDR2GDemandResidentArchitecture.RunCanonicalAudit();
                PortableRuntimeV2StageDR1CensusResult d1 =
                    PortableRuntimeV2StageDR1Census.RunCanonicalDaggerfallCensus();
                result.CanonicalRmbCount = d1.Rmbs.Count;
                result.D2CGlobalLocationCount = d2c.ExteriorLocationCount;
                result.D2CGlobalPlacementCount = (int)d2c.ExteriorBlockPlacementCount;
                result.D2CGlobalTemplateCount = d2c.UniqueExteriorRmbTemplateCount;
                result.D2CGlobalUnionIdentityCount = d2c.UnionEffectiveIdentityCount;
                result.D2CGlobalSummerIdentityCount = d2c.SummerEffectiveIdentityCount;
                result.D2CGlobalWinterIdentityCount = d2c.WinterEffectiveIdentityCount;
                result.D2CGlobalCompatibleIdentityCount = d2c.GlobalCompatibleIdentityCount;
                result.D2CGlobalNativeIdentityCount = d2c.GlobalIncompatibleIdentityCount;
                result.D2CGlobalTextureClassCount = d2c.GlobalTextureClassCount;
                result.D2CensusIdentityHash = d2c.CensusIdentityHash;
                result.T2Cap512SummerPageCount = d2g.Cap512.SummerGlobalPageCount;
                result.T2Cap512WinterPageCount = d2g.Cap512.WinterGlobalPageCount;
                result.SummerTopologyHash = d2g.Cap512.SummerTopologyHash;
                result.WinterTopologyHash = d2g.Cap512.WinterTopologyHash;

                PortableRuntimeV2StageDR3CAuthoritativeSeasonManifest summerManifest;
                PortableRuntimeV2StageDR3CAuthoritativeSeasonManifest winterManifest;
                string error;
                if (!PortableRuntimeV2StageDR3CLiveManifestStore.TryLoad(
                    PortableRuntimeV2ExteriorSeason.SummerEffective,
                    out summerManifest,
                    out error))
                    throw new InvalidOperationException(error);
                if (!PortableRuntimeV2StageDR3CLiveManifestStore.TryLoad(
                    PortableRuntimeV2ExteriorSeason.Winter,
                    out winterManifest,
                    out error))
                    throw new InvalidOperationException(error);

                for (int i = 0; i < d2c.H1Seasons.Count; i++)
                {
                    PortableRuntimeV2StageDR2CH1SeasonPlan seasonPlan = d2c.H1Seasons[i];
                    PortableRuntimeV2StageDR3CAuthoritativeSeasonManifest manifest =
                        seasonPlan.Season == "Winter" ? winterManifest : summerManifest;
                    result.Seasons.Add(BuildSeason(
                        d1,
                        d2c,
                        d2g,
                        seasonPlan,
                        manifest));
                }
                result.FullRmbCount = result.Seasons.Count == 0 ? 0 : result.Seasons[0].FullRmbCount;
                result.PartialRmbCount = CountCoverage(
                    d2c.H1Seasons,
                    PortableRuntimeV2StageDR1RendererCoverage.PartiallyCoverable);
                result.FullStockCandidateBuckets = result.Seasons.Count == 0 ? 0 :
                    result.Seasons[0].CandidateBucketCount;
                result.FullCandidateUnits = result.Seasons.Count == 0 ? 0 :
                    result.Seasons[0].CandidateUnitCount;
                result.FullCandidateTriangles = result.Seasons.Count == 0 ? 0 :
                    result.Seasons[0].CandidateTriangleCount;
                result.Executed = true;
                result.Passed = result.CanonicalRmbCount == 64 &&
                    result.FullRmbCount == PortableRuntimeV2ExteriorH1Contract.FullRmbCount &&
                    result.PartialRmbCount == PortableRuntimeV2ExteriorH1Contract.PartialRmbCount &&
                    result.FullStockCandidateBuckets == PortableRuntimeV2ExteriorH1Contract.FullStockCandidateBucketCount &&
                    result.FullCandidateUnits == 574 &&
                    result.FullCandidateTriangles == 10499 &&
                    result.D2CGlobalUnionIdentityCount == 447 &&
                    result.D2CGlobalCompatibleIdentityCount == 438 &&
                    result.D2CGlobalNativeIdentityCount == 9 &&
                    result.T2Cap512SummerPageCount == 118 &&
                    result.T2Cap512WinterPageCount == 118;
                for (int i = 0; i < result.Seasons.Count; i++)
                    result.Passed &= result.Seasons[i].RequiredDifferencesEmpty &&
                        result.Seasons[i].S1.Count == 29 &&
                        result.Seasons[i].CandidateUses.Count == 574 &&
                        result.Seasons[i].CandidateBucketCount == 169 &&
                        result.Seasons[i].CandidateTriangleCount == 10499;
            }
            catch (Exception exception)
            {
                result.Executed = true;
                result.Passed = false;
                result.Failure = exception.ToString();
            }
            return result;
        }

        private static PortableRuntimeV2StageDR3GSeasonClosure BuildSeason(
            PortableRuntimeV2StageDR1CensusResult d1,
            PortableRuntimeV2StageDR2CResult d2c,
            PortableRuntimeV2StageDR2GResult d2g,
            PortableRuntimeV2StageDR2CH1SeasonPlan seasonPlan,
            PortableRuntimeV2StageDR3CAuthoritativeSeasonManifest manifest)
        {
            ClimateBases climate;
            if (!Enum.TryParse<ClimateBases>(seasonPlan.Climate, out climate))
                throw new InvalidOperationException("D-R3G climate is not a known ClimateBases value.");
            ClimateSeason season = seasonPlan.Season == "Winter" ? ClimateSeason.Winter : ClimateSeason.Summer;
            PortableRuntimeV2StageDR3GSeasonClosure result =
                new PortableRuntimeV2StageDR3GSeasonClosure
                {
                    Season = seasonPlan.Season,
                    Climate = seasonPlan.Climate,
                    FullRmbCount = seasonPlan.FullRmbs.Count,
                };
            result.CandidateUses = BuildCandidateUses(
                d1.Rmbs,
                seasonPlan.Rmbs,
                climate,
                season,
                true);
            result.LivePathUses = BuildCandidateUses(
                d1.Rmbs,
                manifest.FullRmbs,
                climate,
                season,
                true);
            List<PortableRuntimeV2StageDR3GIdentityUse> allUses = BuildCandidateUses(
                d1.Rmbs,
                seasonPlan.Rmbs,
                climate,
                season,
                false);
            result.S1 = BuildIdentitySet(result.CandidateUses);
            result.S5 = BuildIdentitySet(result.LivePathUses);
            for (int i = 0; i < d2c.Identities.Count; i++)
            {
                PortableRuntimeV2StageDR2CIdentity row = d2c.Identities[i];
                if ((season == ClimateSeason.Summer && row.UsedBySummer) ||
                    (season == ClimateSeason.Winter && row.UsedByWinter))
                    result.S2.Add(row.Key);
            }
            result.S2.Sort(StringComparer.Ordinal);
            result.S3 = season == ClimateSeason.Summer
                ? new List<string>(d2g.Cap512.SummerPhysicalIdentityKeys)
                : new List<string>(d2g.Cap512.WinterPhysicalIdentityKeys);
            result.S3.Sort(StringComparer.Ordinal);
            for (int i = 0; i < manifest.Identities.Count; i++)
                result.S4.Add(manifest.Identities[i].Key);
            result.S4.Sort(StringComparer.Ordinal);
            result.CandidateIdentityHash = FormatHash(result.S1);
            result.S1Hash = FormatHash(result.S1);
            result.S2Hash = FormatHash(result.S2);
            result.S3Hash = FormatHash(result.S3);
            result.S4Hash = FormatHash(result.S4);
            result.S5Hash = FormatHash(result.S5);
            result.CandidateUnitCount = result.CandidateUses.Count;
            for (int i = 0; i < result.CandidateUses.Count; i++)
                result.CandidateTriangleCount += result.CandidateUses[i].TriangleCount;
            HashSet<string> buckets = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < result.CandidateUses.Count; i++)
                buckets.Add(result.CandidateUses[i].StockBucketIdentity);
            result.CandidateBucketCount = buckets.Count;
            result.FocusIdentity = BuildSourceIdentityKey(318, 0, 0);
            for (int i = 0; i < allUses.Count; i++)
                if (allUses[i].EffectiveIdentity == result.FocusIdentity)
                    result.FocusUses.Add(allUses[i]);

            AddDifference(result, "S1-S2", result.S1, result.S2, allUses);
            AddDifference(result, "S1-S3", result.S1, result.S3, allUses);
            AddDifference(result, "S1-S4", result.S1, result.S4, allUses);
            AddDifference(result, "S1-S5", result.S1, result.S5, allUses);
            AddDifference(result, "S5-S1", result.S5, result.S1, allUses);
            AddDifference(result, "S2-S1", result.S2, result.S1, allUses);
            AddDifference(result, "S3-S1", result.S3, result.S1, allUses);
            AddDifference(result, "S4-S1", result.S4, result.S1, allUses);
            return result;
        }

        private static void AddDifference(
            PortableRuntimeV2StageDR3GSeasonClosure result,
            string name,
            IList<string> left,
            IList<string> right,
            IList<PortableRuntimeV2StageDR3GIdentityUse> allUses)
        {
            List<string> keys = Difference(left, right);
            PortableRuntimeV2StageDR3GSetDifference difference =
                new PortableRuntimeV2StageDR3GSetDifference { Name = name, Keys = keys };
            for (int k = 0; k < keys.Count; k++)
            {
                List<PortableRuntimeV2StageDR3GIdentityUse> uses =
                    new List<PortableRuntimeV2StageDR3GIdentityUse>();
                for (int u = 0; u < allUses.Count; u++)
                    if (allUses[u].EffectiveIdentity == keys[k])
                        uses.Add(allUses[u]);
                StringBuilder line = new StringBuilder();
                line.Append(keys[k]);
                line.Append(" uses=");
                line.Append(uses.Count.ToString(CultureInfo.InvariantCulture));
                if (uses.Count > 0)
                {
                    line.Append(" [");
                    for (int u = 0; u < uses.Count; u++)
                    {
                        if (u > 0)
                            line.Append(" || ");
                        line.Append(uses[u].FormatCompact());
                    }
                    line.Append("]");
                }
                else
                    line.Append(" [no canonical Daggerfall Policy-2 use]");
                difference.UsageLines.Add(line.ToString());
            }
            result.Differences.Add(difference);
        }

        private static string BuildRmbPlanKey(string blockName, int layoutX, int layoutY)
        {
            return blockName + "|" + layoutX.ToString(CultureInfo.InvariantCulture) + "|" +
                layoutY.ToString(CultureInfo.InvariantCulture);
        }

        private static List<string> Sorted(HashSet<string> values)
        {
            List<string> result = new List<string>(values);
            result.Sort(StringComparer.Ordinal);
            return result;
        }

        private static string FormatHash(IList<string> values)
        {
            return "0x" + PortableRuntimeV2StageDR2CRules.HashStrings(values).ToString("X16", CultureInfo.InvariantCulture);
        }

        private static int CountCoverage(
            IList<PortableRuntimeV2StageDR2CH1SeasonPlan> seasons,
            PortableRuntimeV2StageDR1RendererCoverage coverage)
        {
            if (seasons == null || seasons.Count == 0)
                return 0;
            int count = 0;
            for (int s = 0; s < seasons.Count; s++)
                for (int r = 0; r < seasons[s].Rmbs.Count; r++)
                    if (seasons[s].Rmbs[r].Coverage == coverage)
                        count++;
            return count / seasons.Count;
        }

        private static void RequireBoundary()
        {
            if (EditorApplication.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("D-R3G requires Play Mode to remain stopped.");
            if (DaggerfallUnity.Instance == null || !DaggerfallUnity.Instance.IsReady ||
                DaggerfallUnity.Instance.ContentReader == null ||
                !DaggerfallUnity.Instance.ContentReader.IsReady ||
                DaggerfallUnity.Instance.MeshReader == null ||
                !DaggerfallUnity.Instance.MeshReader.IsReady)
                throw new InvalidOperationException("D-R3G requires ready Daggerfall readers.");
            if (DaggerfallUnity.Settings.AssetInjection)
                throw new InvalidOperationException("D-R3G requires AssetInjection=false.");
        }
    }
}
#endif
