#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using DaggerfallConnect;
using DaggerfallWorkshop.PortableRuntimeV2;
using DaggerfallWorkshop.Utility;
using UnityEditor;
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2.Editor
{
    [Serializable]
    public sealed class PortableRuntimeV2StageDR2AClimateSeasonSummary
    {
        public string Season;
        public int EffectiveMaterialIdentityCount;
        public int TextureClassCount;
        public long SourceMipTexels;
        public List<string> TextureClassKeys = new List<string>();
    }

    [Serializable]
    public sealed class PortableRuntimeV2StageDR2ACorrectiveClimateResult
    {
        public string RegionName;
        public string LocationName;
        public int MapId;
        public int ExpectedRmbCount;
        public int ActualRmbCount;
        public bool AssetInjectionDisabled;
        public int CandidateVisualUnitCount;
        public long CandidateTriangleCount;
        public int SourceMaterialIdentityCount;
        public int SummerEffectiveMaterialIdentityCount;
        public int WinterEffectiveMaterialIdentityCount;
        public int UnionEffectiveMaterialIdentityCount;
        public int IntersectionEffectiveMaterialIdentityCount;
        public int SummerChangedSourceIdentityCount;
        public int WinterChangedSourceIdentityCount;
        public int SummerChangedSourceReferenceCount;
        public int WinterChangedSourceReferenceCount;
        public int DecodedEffectiveIdentityCount;
        public int FailedEffectiveIdentityCount;
        public List<PortableRuntimeV2StageDR2AClimateSeasonSummary> Seasons =
            new List<PortableRuntimeV2StageDR2AClimateSeasonSummary>();

        public bool EffectiveIdentityClosureComplete
        {
            get
            {
                return UnionEffectiveMaterialIdentityCount > 0 &&
                    DecodedEffectiveIdentityCount == UnionEffectiveMaterialIdentityCount &&
                    FailedEffectiveIdentityCount == 0;
            }
        }

        public string FormatSummary()
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendFormat(
                CultureInfo.InvariantCulture,
                "Stage D-R2A corrective climate closure: {0}/{1} map={2} expectedRmbs={3} actualRmbs={4} assetInjectionDisabled={5}",
                RegionName,
                LocationName,
                MapId,
                ExpectedRmbCount,
                ActualRmbCount,
                AssetInjectionDisabled);
            sb.AppendLine();
            sb.AppendFormat(
                CultureInfo.InvariantCulture,
                "candidateUnits={0} candidateTriangles={1} sourceMaterialIds={2} summerEffectiveIds={3} winterEffectiveIds={4} union={5} intersection={6}",
                CandidateVisualUnitCount,
                CandidateTriangleCount,
                SourceMaterialIdentityCount,
                SummerEffectiveMaterialIdentityCount,
                WinterEffectiveMaterialIdentityCount,
                UnionEffectiveMaterialIdentityCount,
                IntersectionEffectiveMaterialIdentityCount);
            sb.AppendLine();
            sb.AppendFormat(
                CultureInfo.InvariantCulture,
                "changedSourceIds summer={0} winter={1}; changedSourceReferences summer={2} winter={3}; decoded={4} failed={5} closureComplete={6}",
                SummerChangedSourceIdentityCount,
                WinterChangedSourceIdentityCount,
                SummerChangedSourceReferenceCount,
                WinterChangedSourceReferenceCount,
                DecodedEffectiveIdentityCount,
                FailedEffectiveIdentityCount,
                EffectiveIdentityClosureComplete);
            for (int i = 0; i < Seasons.Count; i++)
            {
                PortableRuntimeV2StageDR2AClimateSeasonSummary season = Seasons[i];
                sb.AppendLine();
                sb.AppendFormat(
                    CultureInfo.InvariantCulture,
                    "{0}: effectiveIds={1} classes={2} sourceMipTexels={3} classKeys={4}",
                    season.Season,
                    season.EffectiveMaterialIdentityCount,
                    season.TextureClassCount,
                    season.SourceMipTexels,
                    string.Join(",", season.TextureClassKeys.ToArray()));
            }
            return sb.ToString();
        }
    }

    /// <summary>
    /// Stock CombinedModels first batch by archive/record/frame and then
    /// applies ClimateSwaps when DaggerfallMesh.SetClimate refreshes materials.
    /// These helpers make that effective identity boundary explicit for the
    /// corrective D-R2A audit without changing the runtime path.
    /// </summary>
    public static class PortableRuntimeV2StageDR2ACorrectiveClimateRules
    {
        public static string BuildStockMaterialKey(int archive, int record, int frame)
        {
            return string.Format(
                CultureInfo.InvariantCulture,
                "{0}:{1}:{2}",
                archive,
                record,
                frame);
        }

        public static string BuildEffectiveMaterialKey(
            int archive,
            int record,
            int frame,
            ClimateBases climate,
            ClimateSeason season)
        {
            int effectiveArchive = ClimateSwaps.ApplyClimate(archive, record, climate, season);
            return BuildStockMaterialKey(effectiveArchive, record, frame);
        }

        public static string BuildSourceClassKey(PortableRuntimeV2StageDSourcePixels source)
        {
            if (source == null || !source.IsValid)
                return "invalid";
            return string.Format(
                CultureInfo.InvariantCulture,
                "{0}x{1}/mip{2}/wrap={3}/filter={4}/color={5}",
                source.Width,
                source.Height,
                source.SourceMipCount,
                source.SourceWrapMode,
                source.SourceFilterMode,
                source.IsSrgb ? "sRGB" : "Linear");
        }

        public static long ComputeSourceMipTexels(PortableRuntimeV2StageDSourcePixels source)
        {
            if (source == null || !source.IsValid)
                return 0;
            long texels = 0;
            for (int mip = 0; mip < source.SourceMipCount; mip++)
            {
                int width = PortableRuntimeV2StageDR2ARules.ExpectedMipDimension(source.Width, mip);
                int height = PortableRuntimeV2StageDR2ARules.ExpectedMipDimension(source.Height, mip);
                texels += (long)width * height;
            }
            return texels;
        }

        public static bool IsCompleteEffectiveIdentityClosure(
            int expectedIdentityCount,
            int decodedIdentityCount,
            int failedIdentityCount)
        {
            return expectedIdentityCount > 0 &&
                expectedIdentityCount == decodedIdentityCount &&
                failedIdentityCount == 0;
        }

        public static ClimateSeason ToCombinedModelSeason(DaggerfallDateTime.Seasons worldSeason)
        {
            return worldSeason == DaggerfallDateTime.Seasons.Winter
                ? ClimateSeason.Winter
                : ClimateSeason.Summer;
        }
    }

    public static class PortableRuntimeV2StageDR2ACorrectiveClimateAudit
    {
        private const string MenuPath =
            "Portable Runtime V2/Stage D-R2A/Run Corrective Climate Identity Closure";
        private static PortableRuntimeV2StageDR2ACorrectiveClimateResult lastResult;

        public static PortableRuntimeV2StageDR2ACorrectiveClimateResult LastResult
        {
            get { return lastResult; }
        }

        [MenuItem(MenuPath)]
        public static void RunCanonicalCorrectiveClimateAuditMenu()
        {
            if (EditorApplication.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("Portable Runtime V2 corrective climate audit refused to run in or during Play Mode.");
                return;
            }

            try
            {
                lastResult = RunCanonicalCorrectiveClimateAudit();
                Debug.Log(lastResult.FormatSummary());
            }
            catch (Exception exception)
            {
                Debug.LogError("Portable Runtime V2 corrective climate audit failed closed: " + exception);
            }
        }

        public static PortableRuntimeV2StageDR2ACorrectiveClimateResult RunCanonicalCorrectiveClimateAudit()
        {
            if (EditorApplication.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("The corrective climate audit requires Play Mode to remain stopped.");

            DaggerfallUnity dfUnity = DaggerfallUnity.Instance;
            if (dfUnity == null || !dfUnity.IsReady || dfUnity.ContentReader == null ||
                !dfUnity.ContentReader.IsReady || dfUnity.MaterialReader == null ||
                !dfUnity.MaterialReader.IsReady || dfUnity.MaterialReader.TextureReader == null)
                throw new InvalidOperationException("DaggerfallUnity readers must be ready before the corrective climate audit.");

            DFLocation location;
            if (!dfUnity.ContentReader.GetLocation("Daggerfall", "Daggerfall", out location))
                throw new InvalidOperationException("Canonical Daggerfall/Daggerfall source location could not be loaded.");

            PortableRuntimeV2StageDR1CensusResult d1 =
                PortableRuntimeV2StageDR1Census.RunCanonicalDaggerfallCensus();
            PortableRuntimeV2StageDR1PolicyProjection policy =
                d1.GetPolicy(PortableRuntimeV2StageDR1Policy.Policy2_RepeatConditionallyProven);
            if (policy == null)
                throw new InvalidOperationException("The accepted D-R1 Policy-2 projection was not available.");
            if (DaggerfallUnity.Settings.AssetInjection)
                throw new InvalidOperationException("Corrective climate closure requires AssetInjection=false.");

            PortableRuntimeV2StageDR2ACorrectiveClimateResult result =
                new PortableRuntimeV2StageDR2ACorrectiveClimateResult
                {
                    RegionName = d1.RegionName,
                    LocationName = d1.LocationName,
                    MapId = d1.MapId,
                    ExpectedRmbCount = d1.ExpectedRmbLayoutCount,
                    ActualRmbCount = d1.ActualRmbCount,
                    AssetInjectionDisabled = !DaggerfallUnity.Settings.AssetInjection,
                    CandidateVisualUnitCount = policy.PotentialSourceUnitCount,
                    CandidateTriangleCount = policy.PotentialTriangles,
                };

            ClimateBases climate = ClimateSwaps.FromAPIClimateBase(location.Climate.ClimateType);
            HashSet<string> sourceKeys = new HashSet<string>(StringComparer.Ordinal);
            HashSet<string> summerKeys = new HashSet<string>(StringComparer.Ordinal);
            HashSet<string> winterKeys = new HashSet<string>(StringComparer.Ordinal);
            HashSet<string> summerChangedSources = new HashSet<string>(StringComparer.Ordinal);
            HashSet<string> winterChangedSources = new HashSet<string>(StringComparer.Ordinal);
            Dictionary<string, string> summerBySource = new Dictionary<string, string>(StringComparer.Ordinal);
            Dictionary<string, string> winterBySource = new Dictionary<string, string>(StringComparer.Ordinal);

            for (int r = 0; r < d1.Rmbs.Count; r++)
            {
                PortableRuntimeV2StageDR1SourceVisualUnit[] units = d1.Rmbs[r].CombinerVisualUnits;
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

                    sourceKeys.Add(sourceKey);
                    summerKeys.Add(summerKey);
                    winterKeys.Add(winterKey);
                    summerBySource[sourceKey] = summerKey;
                    winterBySource[sourceKey] = winterKey;
                    if (!string.Equals(sourceKey, summerKey, StringComparison.Ordinal))
                    {
                        result.SummerChangedSourceReferenceCount++;
                        summerChangedSources.Add(sourceKey);
                    }
                    if (!string.Equals(sourceKey, winterKey, StringComparison.Ordinal))
                    {
                        result.WinterChangedSourceReferenceCount++;
                        winterChangedSources.Add(sourceKey);
                    }
                }
            }

            result.SourceMaterialIdentityCount = sourceKeys.Count;
            result.SummerEffectiveMaterialIdentityCount = summerKeys.Count;
            result.WinterEffectiveMaterialIdentityCount = winterKeys.Count;
            result.SummerChangedSourceIdentityCount = summerChangedSources.Count;
            result.WinterChangedSourceIdentityCount = winterChangedSources.Count;

            HashSet<string> unionKeys = new HashSet<string>(summerKeys, StringComparer.Ordinal);
            unionKeys.UnionWith(winterKeys);
            HashSet<string> intersectionKeys = new HashSet<string>(summerKeys, StringComparer.Ordinal);
            intersectionKeys.IntersectWith(winterKeys);
            result.UnionEffectiveMaterialIdentityCount = unionKeys.Count;
            result.IntersectionEffectiveMaterialIdentityCount = intersectionKeys.Count;

            Dictionary<string, PortableRuntimeV2StageDSourcePixels> sources =
                new Dictionary<string, PortableRuntimeV2StageDSourcePixels>(StringComparer.Ordinal);
            foreach (string key in unionKeys)
            {
                string[] parts = key.Split(':');
                int archive = int.Parse(parts[0], CultureInfo.InvariantCulture);
                int record = int.Parse(parts[1], CultureInfo.InvariantCulture);
                int frame = int.Parse(parts[2], CultureInfo.InvariantCulture);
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
                    sources.Add(key, source);
                }
                else
                {
                    result.FailedEffectiveIdentityCount++;
                }
            }
            result.DecodedEffectiveIdentityCount = sources.Count;

            AddSeasonSummary(
                result,
                "Summer",
                summerKeys,
                sources);
            AddSeasonSummary(
                result,
                "Winter",
                winterKeys,
                sources);
            return result;
        }

        private static void AddSeasonSummary(
            PortableRuntimeV2StageDR2ACorrectiveClimateResult result,
            string seasonName,
            HashSet<string> keys,
            Dictionary<string, PortableRuntimeV2StageDSourcePixels> sources)
        {
            PortableRuntimeV2StageDR2AClimateSeasonSummary summary =
                new PortableRuntimeV2StageDR2AClimateSeasonSummary
                {
                    Season = seasonName,
                    EffectiveMaterialIdentityCount = keys.Count,
                };
            HashSet<string> classes = new HashSet<string>(StringComparer.Ordinal);
            foreach (string key in keys)
            {
                PortableRuntimeV2StageDSourcePixels source;
                if (!sources.TryGetValue(key, out source))
                    continue;
                classes.Add(PortableRuntimeV2StageDR2ACorrectiveClimateRules.BuildSourceClassKey(source));
                summary.SourceMipTexels +=
                    PortableRuntimeV2StageDR2ACorrectiveClimateRules.ComputeSourceMipTexels(source);
            }
            summary.TextureClassKeys = new List<string>(classes);
            summary.TextureClassKeys.Sort(StringComparer.Ordinal);
            summary.TextureClassCount = summary.TextureClassKeys.Count;
            result.Seasons.Add(summary);
        }
    }
}
#endif
