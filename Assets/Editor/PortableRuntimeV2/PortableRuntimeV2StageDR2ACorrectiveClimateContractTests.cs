#if UNITY_EDITOR
using System.Collections.Generic;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Utility;
using NUnit.Framework;

namespace DaggerfallWorkshop.PortableRuntimeV2.Editor
{
    public class PortableRuntimeV2StageDR2ACorrectiveClimateContractTests
    {
        [Test]
        public void EffectiveMaterialKeyUsesStockClimateArchiveRemap()
        {
            Assert.AreEqual(
                "374:0:0",
                PortableRuntimeV2StageDR2ACorrectiveClimateRules.BuildEffectiveMaterialKey(
                    74,
                    0,
                    0,
                    ClimateBases.Temperate,
                    ClimateSeason.Summer));
            Assert.AreEqual(
                "370:3:0",
                PortableRuntimeV2StageDR2ACorrectiveClimateRules.BuildEffectiveMaterialKey(
                    69,
                    3,
                    0,
                    ClimateBases.Temperate,
                    ClimateSeason.Winter));
        }

        [Test]
        public void EffectiveMaterialKeyRetainsRecordAndFrame()
        {
            Assert.AreEqual(
                "341:3:2",
                PortableRuntimeV2StageDR2ACorrectiveClimateRules.BuildEffectiveMaterialKey(
                    141,
                    3,
                    2,
                    ClimateBases.Temperate,
                    ClimateSeason.Summer));
        }

        [Test]
        public void CombinedModelsCollapseNonWinterWorldSeasonsToSummerMaterials()
        {
            Assert.AreEqual(
                ClimateSeason.Summer,
                PortableRuntimeV2StageDR2ACorrectiveClimateRules.ToCombinedModelSeason(
                    DaggerfallDateTime.Seasons.Spring));
            Assert.AreEqual(
                ClimateSeason.Summer,
                PortableRuntimeV2StageDR2ACorrectiveClimateRules.ToCombinedModelSeason(
                    DaggerfallDateTime.Seasons.Fall));
            Assert.AreEqual(
                ClimateSeason.Winter,
                PortableRuntimeV2StageDR2ACorrectiveClimateRules.ToCombinedModelSeason(
                    DaggerfallDateTime.Seasons.Winter));
        }

        [Test]
        public void EffectiveIdentityClosureCountsSeasonUnion()
        {
            HashSet<string> summer = new HashSet<string> { "1:0:0", "2:0:0" };
            HashSet<string> winter = new HashSet<string> { "2:0:0", "3:0:0" };
            HashSet<string> union = new HashSet<string>(summer);
            union.UnionWith(winter);
            HashSet<string> intersection = new HashSet<string>(summer);
            intersection.IntersectWith(winter);

            Assert.AreEqual(2, summer.Count);
            Assert.AreEqual(2, winter.Count);
            Assert.AreEqual(3, union.Count);
            Assert.AreEqual(1, intersection.Count);
        }

        [Test]
        public void EffectiveIdentityClosureFailsClosedWhenAnyVariantIsMissing()
        {
            Assert.IsTrue(
                PortableRuntimeV2StageDR2ACorrectiveClimateRules.IsCompleteEffectiveIdentityClosure(
                    138,
                    138,
                    0));
            Assert.IsFalse(
                PortableRuntimeV2StageDR2ACorrectiveClimateRules.IsCompleteEffectiveIdentityClosure(
                    138,
                    137,
                    1));
            Assert.IsFalse(
                PortableRuntimeV2StageDR2ACorrectiveClimateRules.IsCompleteEffectiveIdentityClosure(
                    0,
                    0,
                    0));
        }

        [Test]
        public void SourceMipTexelRuleUsesNonSquareDimensions()
        {
            PortableRuntimeV2StageDSourcePixels source = new PortableRuntimeV2StageDSourcePixels
            {
                Identity = new PortableRuntimeV2StageDSourceIdentity
                {
                    TextureArchive = 1,
                    TextureRecord = 0,
                    Frame = 0,
                    EffectiveVariantHash = 1,
                },
                Width = 92,
                Height = 44,
                Pixels = new UnityEngine.Color32[92 * 44],
                SourceMipCount = 7,
                SourceWrapMode = UnityEngine.TextureWrapMode.Repeat,
                SourceFilterMode = UnityEngine.FilterMode.Point,
                IsSrgb = true,
            };

            Assert.AreEqual(
                5381L,
                PortableRuntimeV2StageDR2ACorrectiveClimateRules.ComputeSourceMipTexels(source));
        }
    }
}
#endif
