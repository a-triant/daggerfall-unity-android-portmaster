#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using DaggerfallWorkshop.PortableRuntimeV2.Editor;
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2.Tests
{
    public sealed class PortableRuntimeV2StageDR3GContractTests
    {
        private static PortableRuntimeV2StageDR3GResult measuredResult;

        [Test]
        public void ExactIdentityKeyIsArchiveRecordFrame()
        {
            Assert.AreEqual("318:0:0", PortableRuntimeV2StageDR3GIdentityClosure.BuildSourceIdentityKey(318, 0, 0));
            Assert.AreEqual("317:0:0", PortableRuntimeV2StageDR3GIdentityClosure.BuildEffectiveIdentityKey(
                317, 0, 0, DaggerfallWorkshop.ClimateBases.Temperate, DaggerfallWorkshop.ClimateSeason.Summer));
            Assert.AreEqual("318:0:0", PortableRuntimeV2StageDR3GIdentityClosure.BuildEffectiveIdentityKey(
                317, 0, 0, DaggerfallWorkshop.ClimateBases.Temperate, DaggerfallWorkshop.ClimateSeason.Winter));
            Assert.AreEqual("318:2:0", PortableRuntimeV2StageDR3GIdentityClosure.BuildEffectiveIdentityKey(
                317, 2, 0, DaggerfallWorkshop.ClimateBases.Temperate, DaggerfallWorkshop.ClimateSeason.Winter));
            Assert.AreEqual("317:0:0", PortableRuntimeV2StageDR3GIdentityClosure.BuildSourceIdentityKey(317, 0, 0));
        }

        [Test]
        public void StockClimateTracePreservesRecordAndFrame()
        {
            Assert.AreEqual(317, DaggerfallWorkshop.Utility.ClimateSwaps.ApplyClimate(
                317, 0, DaggerfallWorkshop.ClimateBases.Temperate, DaggerfallWorkshop.ClimateSeason.Summer));
            Assert.AreEqual(318, DaggerfallWorkshop.Utility.ClimateSwaps.ApplyClimate(
                317, 0, DaggerfallWorkshop.ClimateBases.Temperate, DaggerfallWorkshop.ClimateSeason.Winter));
            Assert.AreEqual(317, DaggerfallWorkshop.Utility.ClimateSwaps.ApplyClimate(
                317, 2, DaggerfallWorkshop.ClimateBases.Temperate, DaggerfallWorkshop.ClimateSeason.Summer));
            Assert.AreEqual(318, DaggerfallWorkshop.Utility.ClimateSwaps.ApplyClimate(
                317, 2, DaggerfallWorkshop.ClimateBases.Temperate, DaggerfallWorkshop.ClimateSeason.Winter));
            Assert.AreEqual("Temperate", DaggerfallWorkshop.ClimateBases.Temperate.ToString());
            Assert.AreEqual("Winter", DaggerfallWorkshop.ClimateSeason.Winter.ToString());
        }

        [Test]
        public void PreCorrectionMissingBoundaryCarriesSourceEvidence()
        {
            PortableRuntimeV2StageDR2CH1RmbPlan plan = MakePlan(
                PortableRuntimeV2StageDR1RendererCoverage.FullyCoverable);
            PortableRuntimeV2StageDR1SourceVisualUnit unit = MakeUnit();
            string message = PortableRuntimeV2StageDR3GIdentityClosure.BuildMissingIdentityMessage(
                PortableRuntimeV2StageDR3GIdentityClosure.BuildSourceIdentityKey(318, 0, 0),
                plan,
                unit,
                DaggerfallWorkshop.ClimateBases.Temperate,
                DaggerfallWorkshop.ClimateSeason.Winter);
            StringAssert.StartsWith("D-R2C omitted candidate effective identity 318:0:0.", message);
            StringAssert.Contains("source=317:0:0", message);
            StringAssert.Contains("climate=Temperate", message);
            StringAssert.Contains("season=Winter", message);
            StringAssert.Contains("rmb=TEST.RMB(0,0)", message);
            StringAssert.Contains("model=444", message);
            StringAssert.Contains("subrecord=2", message);
            StringAssert.Contains("submesh=1", message);
            StringAssert.Contains("PotentialV2_RepeatOpaquePendingMipProof", message);
        }

        [Test]
        public void CandidateUseEnumerationUsesThePolicy2SourceBoundary()
        {
            PortableRuntimeV2StageDR1RmbAnalysis rmb = MakeRmb(MakeUnit());
            List<PortableRuntimeV2StageDR3GIdentityUse> uses =
                PortableRuntimeV2StageDR3GIdentityClosure.BuildCandidateUses(
                    new[] { rmb },
                    new[] { MakePlan(PortableRuntimeV2StageDR1RendererCoverage.FullyCoverable) },
                    DaggerfallWorkshop.ClimateBases.Temperate,
                    DaggerfallWorkshop.ClimateSeason.Winter,
                    true);
            Assert.AreEqual(1, uses.Count);
            Assert.AreEqual("317:0:0", uses[0].SourceIdentity);
            Assert.AreEqual("318:0:0", uses[0].EffectiveIdentity);
            Assert.AreEqual("Full", uses[0].Coverage == "FullyCoverable" ? "Full" : uses[0].Coverage);
            Assert.AreEqual(444u, uses[0].ModelId);
            Assert.AreEqual(3, uses[0].TriangleCount);
            Assert.AreEqual(317, uses[0].SourceArchive);
            Assert.AreEqual(318, uses[0].EffectiveArchive);
            Assert.AreEqual("Winter", uses[0].Season);
        }

        [Test]
        public void LegacyVisualUnitDoesNotEnterCandidateSet()
        {
            PortableRuntimeV2StageDR1SourceVisualUnit candidate = MakeUnit();
            PortableRuntimeV2StageDR1SourceVisualUnit legacy = MakeUnit();
            legacy.PotentialVisualClass = PortableRuntimeV2StageDR1PotentialVisualClass.LegacyVisual_Unknown;
            PortableRuntimeV2StageDR1RmbAnalysis rmb = MakeRmb(candidate, legacy);
            List<PortableRuntimeV2StageDR3GIdentityUse> uses =
                PortableRuntimeV2StageDR3GIdentityClosure.BuildCandidateUses(
                    new[] { rmb },
                    new[] { MakePlan(PortableRuntimeV2StageDR1RendererCoverage.FullyCoverable) },
                    DaggerfallWorkshop.ClimateBases.Temperate,
                    DaggerfallWorkshop.ClimateSeason.Winter,
                    true);
            Assert.AreEqual(1, uses.Count);
            Assert.AreEqual("PotentialV2_RepeatOpaquePendingMipProof", uses[0].PolicyClassification);
            Assert.IsFalse(uses[0].PolicyClassification.StartsWith("Legacy", StringComparison.Ordinal));
        }

        [Test]
        public void SetDifferenceIsExactAndSorted()
        {
            List<string> missing = PortableRuntimeV2StageDR3GIdentityClosure.Difference(
                new[] { "318:0:0", "317:0:0", "33:0:0" },
                new[] { "33:0:0" });
            Assert.AreEqual(2, missing.Count);
            Assert.AreEqual("317:0:0", missing[0]);
            Assert.AreEqual("318:0:0", missing[1]);
            Assert.AreEqual(0, PortableRuntimeV2StageDR3GIdentityClosure.Difference(
                new[] { "317:0:0" }, new[] { "317:0:0" }).Count);
        }

        [Test]
        public void AdapterSerializesCandidateEffectiveRowsWithoutMagicIdentity()
        {
            string adapter = ReadSource("PortableRuntimeV2StageDR3AEditorAdapter.cs");
            StringAssert.Contains("candidateEffectiveIdentityKeys", adapter);
            StringAssert.Contains("BuildEffectiveMaterialKey", adapter);
            StringAssert.Contains("manifest.Identities.Add(identities[orderedKeys[i]])", adapter);
            StringAssert.DoesNotContain("if (effectiveKey == \"318:0:0\")", adapter);
            StringAssert.DoesNotContain("if (key == \"318:0:0\")", adapter);
            StringAssert.DoesNotContain("if (id == \"318:0:0\")", adapter);
        }

        [Test]
        public void OfflineAndLivePathsUseTheSameEffectiveIdentityHelper()
        {
            string adapter = ReadSource("PortableRuntimeV2StageDR3AEditorAdapter.cs");
            string closure = ReadSource("PortableRuntimeV2StageDR3GIdentityClosure.cs");
            Assert.GreaterOrEqual(CountOccurrences(adapter, "BuildEffectiveMaterialKey"), 2);
            StringAssert.Contains("RunCanonicalDaggerfallCensus()", adapter);
            StringAssert.Contains("RunCanonicalDaggerfallCensusForLive()", adapter);
            StringAssert.Contains("BuildLiveT2ResourcePlan", adapter);
            StringAssert.Contains("BuildEffectiveMaterialKey", closure);
            StringAssert.DoesNotContain("ClimateSwaps.ApplyClimate", adapter);
        }

        [Test]
        public void CorrectedCanonicalClosureReconcilesBothSeasons()
        {
            PortableRuntimeV2StageDR3GResult result = Result();
            Assert.IsTrue(result.Executed);
            Assert.IsTrue(result.Passed, result.Failure);
            Assert.AreEqual(64, result.CanonicalRmbCount);
            Assert.AreEqual(30, result.FullRmbCount);
            Assert.AreEqual(34, result.PartialRmbCount);
            Assert.AreEqual(169, result.FullStockCandidateBuckets);
            Assert.AreEqual(574, result.FullCandidateUnits);
            Assert.AreEqual(10499L, result.FullCandidateTriangles);
            Assert.AreEqual(2, result.Seasons.Count);
        }

        [Test]
        public void CorrectedFullSetsHaveExactCandidateCoverage()
        {
            PortableRuntimeV2StageDR3GResult result = Result();
            for (int i = 0; i < result.Seasons.Count; i++)
            {
                PortableRuntimeV2StageDR3GSeasonClosure season = result.Seasons[i];
                Assert.AreEqual(29, season.S1.Count);
                Assert.AreEqual(574, season.CandidateUses.Count);
                Assert.AreEqual(574, season.CandidateUnitCount);
                Assert.AreEqual(169, season.CandidateBucketCount);
                Assert.AreEqual(10499L, season.CandidateTriangleCount);
                Assert.AreEqual(29, season.S5.Count);
                Assert.AreEqual(0, season.Difference("S1-S2").Keys.Count);
                Assert.AreEqual(0, season.Difference("S1-S3").Keys.Count);
                Assert.AreEqual(0, season.Difference("S1-S4").Keys.Count);
                Assert.AreEqual(0, season.Difference("S1-S5").Keys.Count);
                Assert.AreEqual(0, season.Difference("S5-S1").Keys.Count);
            }
        }

        [Test]
        public void GlobalClosureAndT2TopologyRemainUnchanged()
        {
            PortableRuntimeV2StageDR3GResult result = Result();
            Assert.AreEqual(15251, result.D2CGlobalLocationCount);
            Assert.AreEqual(45427, result.D2CGlobalPlacementCount);
            Assert.AreEqual(657, result.D2CGlobalTemplateCount);
            Assert.AreEqual(447, result.D2CGlobalUnionIdentityCount);
            Assert.AreEqual(344, result.D2CGlobalSummerIdentityCount);
            Assert.AreEqual(344, result.D2CGlobalWinterIdentityCount);
            Assert.AreEqual(438, result.D2CGlobalCompatibleIdentityCount);
            Assert.AreEqual(9, result.D2CGlobalNativeIdentityCount);
            Assert.AreEqual(21, result.D2CGlobalTextureClassCount);
            Assert.AreEqual(118, result.T2Cap512SummerPageCount);
            Assert.AreEqual(118, result.T2Cap512WinterPageCount);
            Assert.AreEqual("0x636B519553505850", result.SummerTopologyHash);
            Assert.AreEqual("0xA8B55AFBDE20C9DB", result.WinterTopologyHash);
        }

        [Test]
        public void NoVisibleRendererOrProductionEditorDependencyWasAdded()
        {
            string closure = ReadSource("PortableRuntimeV2StageDR3GIdentityClosure.cs");
            Assert.IsFalse(closure.Contains("new MeshRenderer", StringComparison.Ordinal));
            Assert.IsFalse(closure.Contains("Graphics.DrawMesh", StringComparison.Ordinal));
            Assert.IsFalse(closure.Contains("new GameObject", StringComparison.Ordinal));
            Assert.IsFalse(closure.Contains("Renderer.enabled", StringComparison.Ordinal));
            string[] productionFiles =
            {
                "Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2ExteriorContent.cs",
                "Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2ExteriorH1Payload.cs",
                "Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2ExteriorShadowManager.cs",
            };
            for (int i = 0; i < productionFiles.Length; i++)
                StringAssert.DoesNotContain("UnityEditor", File.ReadAllText(Path.Combine(ApplicationRoot(), productionFiles[i])));
        }

        private static PortableRuntimeV2StageDR3GResult Result()
        {
            PortableRuntimeV2StageDR3GResult result = measuredResult;
            if (result == null)
            {
                result = PortableRuntimeV2StageDR3GIdentityClosure.LastResult;
                measuredResult = result;
            }
            Assert.IsNotNull(result, "Run the D-R3G stopped-mode reconciliation before these contract tests.");
            return result;
        }

        private static PortableRuntimeV2StageDR1SourceVisualUnit MakeUnit()
        {
            return new PortableRuntimeV2StageDR1SourceVisualUnit
            {
                VisualUnitId = "test-unit",
                RmbIdentity = "test-rmb",
                SubrecordIndex = 2,
                ObjectIndex = 0,
                ModelId = 444,
                SourceSubmeshIndex = 1,
                TextureArchive = 317,
                TextureRecord = 0,
                Frame = 0,
                StockMaterialKey = 20774912,
                SourceTriangleCount = 3,
                PotentialVisualClass = PortableRuntimeV2StageDR1PotentialVisualClass.PotentialV2_RepeatOpaquePendingMipProof,
                InvalidSource = false,
                CustomReplacementRisk = false,
            };
        }

        private static PortableRuntimeV2StageDR1RmbAnalysis MakeRmb(
            params PortableRuntimeV2StageDR1SourceVisualUnit[] units)
        {
            return new PortableRuntimeV2StageDR1RmbAnalysis
            {
                RmbIdentity = "test-rmb",
                BlockName = "TEST.RMB",
                LayoutX = 0,
                LayoutY = 0,
                CombinerVisualUnits = units,
            };
        }

        private static PortableRuntimeV2StageDR2CH1RmbPlan MakePlan(
            PortableRuntimeV2StageDR1RendererCoverage coverage)
        {
            return new PortableRuntimeV2StageDR2CH1RmbPlan
            {
                BlockName = "TEST.RMB",
                LayoutX = 0,
                LayoutY = 0,
                Coverage = coverage,
            };
        }

        private static string ApplicationRoot()
        {
            return Directory.GetParent(Application.dataPath).FullName;
        }

        private static string ReadSource(string fileName)
        {
            return File.ReadAllText(Path.Combine(
                ApplicationRoot(),
                "Assets/Editor/PortableRuntimeV2/" + fileName));
        }

        private static int CountOccurrences(string text, string value)
        {
            int count = 0;
            int index = 0;
            while ((index = text.IndexOf(value, index, StringComparison.Ordinal)) >= 0)
            {
                count++;
                index += value.Length;
            }
            return count;
        }
    }
}
#endif
