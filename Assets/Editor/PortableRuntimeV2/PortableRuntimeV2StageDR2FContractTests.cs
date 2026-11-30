#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2.Editor
{
    public class PortableRuntimeV2StageDR2FContractTests
    {
        private static PortableRuntimeV2StageDR2FResult measuredResult;

        [OneTimeSetUp]
        public void EstablishMeasuredResult()
        {
            measuredResult = PortableRuntimeV2StageDR2FSeasonStableTopology.LastResult;
            if (measuredResult == null)
                measuredResult = PortableRuntimeV2StageDR2FSeasonStableTopology.RunCanonicalAudit();
            Assert.IsNotNull(measuredResult);
            Assert.IsTrue(measuredResult.Executed);
            Assert.IsFalse(EditorApplication.isPlayingOrWillChangePlaymode);
        }

        private static string D2FSource
        {
            get { return ReadSource("Editor/PortableRuntimeV2/PortableRuntimeV2StageDR2FSeasonStableTopology.cs"); }
        }

        private static string StockLocationSource
        {
            get { return ReadSource("Scripts/Internal/DaggerfallLocation.cs"); }
        }

        private static string StockMeshSource
        {
            get { return ReadSource("Scripts/Internal/DaggerfallMesh.cs"); }
        }

        private static string StockWorldTimeSource
        {
            get { return ReadSource("Scripts/Internal/WorldTime.cs"); }
        }

        private static string ReadSource(string relativePath)
        {
            return File.ReadAllText(Path.Combine(
                Application.dataPath,
                relativePath.Replace('/', Path.DirectorySeparatorChar)));
        }

        [Test]
        public void MenuIsStageScoped()
        {
            StringAssert.Contains(
                "Portable Runtime V2/Stage D-R2F/Run Season-Stable Logical-Slot Topology Redesign and Isolated Proof",
                D2FSource);
        }

        [Test]
        public void PlayModeRemainsOff()
        {
            Assert.IsFalse(EditorApplication.isPlaying);
            Assert.IsFalse(EditorApplication.isPlayingOrWillChangePlaymode);
        }

        [Test]
        public void Exact741LogicalSeasonalRows()
        {
            Assert.AreEqual(741, measuredResult.LogicalPairCount);
            Assert.AreEqual(741, measuredResult.Pairs.Count);
        }

        [Test]
        public void PairKeysAreUniqueAndStable()
        {
            HashSet<string> keys = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < measuredResult.Pairs.Count; i++)
                Assert.IsTrue(keys.Add(measuredResult.Pairs[i].PairKey));
        }

        [Test]
        public void OrderedEffectivePairPopulationIsMeasured()
        {
            Assert.AreEqual(344, measuredResult.DistinctOrderedEffectivePairCount);
            Assert.Greater(measuredResult.DistinctOrderedEffectivePairCount, 0);
        }

        [Test]
        public void OrderedContentPairPopulationIsMeasured()
        {
            Assert.AreEqual(326, measuredResult.DistinctOrderedContentPairCount);
            Assert.AreEqual(94, measuredResult.DistinctChangedSignatureCount);
        }

        [Test]
        public void UnchangedAndChangedLogicalRowsReconcile()
        {
            Assert.AreEqual(592, measuredResult.UnchangedLogicalPairCount);
            Assert.AreEqual(149, measuredResult.ChangedLogicalPairCount);
            Assert.AreEqual(741, measuredResult.UnchangedLogicalPairCount + measuredResult.ChangedLogicalPairCount);
        }

        [Test]
        public void PreviousThirtyThreeCounterIsExactlyReproduced()
        {
            Assert.AreEqual(33, measuredResult.PreviousD2EReportedRepresentationMismatchCount);
            Assert.AreEqual(33, measuredResult.PreviousD2EMissingNativeIndexBindingCount);
        }

        [Test]
        public void PreviousThirtyThreeAreNotMeasuredNativeAtlasTransitions()
        {
            Assert.AreEqual(0, measuredResult.CurrentNativeAtlasMismatchCount);
            Assert.AreEqual(0, measuredResult.CurrentMissingBindingCount);
            Assert.AreEqual(0, measuredResult.CurrentRepresentationMismatchCount);
        }

        [Test]
        public void CurrentPageSlotRectCountsMatchTheSelectedBaseline()
        {
            Assert.AreEqual(129, measuredResult.CurrentPageMismatchCount);
            Assert.AreEqual(86, measuredResult.CurrentSlotMismatchCount);
            Assert.AreEqual(86, measuredResult.CurrentRectMismatchCount);
            Assert.AreEqual(149, measuredResult.CurrentTopologyChangingPairCount);
            Assert.AreEqual(182, measuredResult.CurrentTopologyChangingPairCount +
                measuredResult.PreviousD2EMissingNativeIndexBindingCount);
        }

        [Test]
        public void MismatchCategoriesAreExplicitAndReconcile()
        {
            Assert.AreEqual(63, measuredResult.PageOnlyMismatchCount);
            Assert.AreEqual(66, measuredResult.PageAndSlotOrRectMismatchCount);
            Assert.AreEqual(129, measuredResult.PageOnlyMismatchCount + measuredResult.PageAndSlotOrRectMismatchCount);
            Assert.AreEqual(149, measuredResult.CurrentChangedContentTopologyChangingPairCount);
            Assert.AreEqual(0, measuredResult.CurrentUnchangedContentTopologyChangingPairCount);
        }

        [Test]
        public void SharedTopologyContractIsReDerivedAndEqual()
        {
            Assert.AreEqual(0, measuredResult.SharedTopologyMismatchCount);
            Assert.AreEqual(0, measuredResult.DimensionMismatchCount);
            Assert.AreEqual(0, measuredResult.MipMismatchCount);
            Assert.AreEqual(0, measuredResult.SamplingMismatchCount);
            Assert.AreEqual(0, measuredResult.AlphaMismatchCount);
            Assert.AreEqual(0, measuredResult.AnimationMismatchCount);
        }

        [Test]
        public void StableSlotPopulationUsesCompleteOrderedSignatures()
        {
            Assert.AreEqual(326, measuredResult.T1StableSlotCount);
            Assert.AreEqual(317, measuredResult.T1AtlasSlotCount);
            Assert.AreEqual(9, measuredResult.T1NativeSlotCount);
            Assert.AreEqual(measuredResult.DistinctOrderedContentPairCount, measuredResult.T1StableSlotCount);
        }

        [Test]
        public void StableSlotDedupDoesNotMergeDifferentWinterContent()
        {
            Dictionary<string, string> signatures = new Dictionary<string, string>(StringComparer.Ordinal);
            for (int i = 0; i < measuredResult.Pairs.Count; i++)
            {
                PortableRuntimeV2StageDR2FPair pair = measuredResult.Pairs[i];
                PortableRuntimeV2StageDR2FStableSlot slot = measuredResult.StableSlots.Find(
                    x => x.StableSlotKey == pair.StableSlotKey);
                Assert.IsNotNull(slot);
                string signature = pair.OrderedContentSignature;
                string existing;
                if (signatures.TryGetValue(pair.StableSlotKey, out existing))
                    Assert.AreEqual(existing, signature);
                else
                    signatures.Add(pair.StableSlotKey, signature);
            }
        }

        [Test]
        public void All741PairsHaveStableSlotIds()
        {
            for (int i = 0; i < measuredResult.Pairs.Count; i++)
                Assert.IsFalse(string.IsNullOrEmpty(measuredResult.Pairs[i].StableSlotKey));
        }

        [Test]
        public void T1StabilityIs741Of741()
        {
            Assert.AreEqual(741, measuredResult.T1StablePairCount);
            Assert.AreEqual(0, measuredResult.T1TopologyMismatchPairCount);
        }

        [Test]
        public void T1Cap512PlanPasses()
        {
            Assert.IsTrue(measuredResult.T1Cap512.Passed);
            Assert.IsTrue(measuredResult.T1Cap512.TopologyStable);
            Assert.AreEqual(114, measuredResult.T1Cap512.SummerPageCount);
            Assert.AreEqual(114, measuredResult.T1Cap512.WinterPageCount);
        }

        [Test]
        public void T1Cap1024PlanPasses()
        {
            Assert.IsTrue(measuredResult.T1Cap1024.Passed);
            Assert.IsTrue(measuredResult.T1Cap1024.TopologyStable);
            Assert.AreEqual(31, measuredResult.T1Cap1024.SummerPageCount);
            Assert.AreEqual(31, measuredResult.T1Cap1024.WinterPageCount);
        }

        [Test]
        public void T1Cap512TopologyHashesMatchAcrossSeasons()
        {
            Assert.AreEqual(measuredResult.T1Cap512.SummerTopologyHash, measuredResult.T1Cap512.WinterTopologyHash);
            Assert.AreEqual(0, measuredResult.T1Cap512.PageTopologyMismatchCount);
            Assert.AreEqual(0, measuredResult.T1Cap512.SlotTopologyMismatchCount);
            Assert.AreEqual(0, measuredResult.T1Cap512.RectTopologyMismatchCount);
        }

        [Test]
        public void T1Cap1024TopologyHashesMatchAcrossSeasons()
        {
            Assert.AreEqual(measuredResult.T1Cap1024.SummerTopologyHash, measuredResult.T1Cap1024.WinterTopologyHash);
            Assert.AreEqual(0, measuredResult.T1Cap1024.PageTopologyMismatchCount);
            Assert.AreEqual(0, measuredResult.T1Cap1024.SlotTopologyMismatchCount);
            Assert.AreEqual(0, measuredResult.T1Cap1024.RectTopologyMismatchCount);
        }

        [Test]
        public void SummerPhysicalProofIsExact()
        {
            Assert.IsTrue(measuredResult.T1SummerCap512Proof.Passed);
            Assert.AreEqual(0L, measuredResult.T1SummerCap512Proof.SourceMipDifferentTexels);
            Assert.AreEqual(0L, measuredResult.T1SummerCap512Proof.RasterDifferentPixels);
            Assert.AreEqual(0L, measuredResult.T1SummerCap512Proof.BoundaryDifferentPixels);
        }

        [Test]
        public void WinterPhysicalProofIsExact()
        {
            Assert.IsTrue(measuredResult.T1WinterCap512Proof.Passed);
            Assert.AreEqual(0L, measuredResult.T1WinterCap512Proof.SourceMipDifferentTexels);
            Assert.AreEqual(0L, measuredResult.T1WinterCap512Proof.RasterDifferentPixels);
            Assert.AreEqual(0L, measuredResult.T1WinterCap512Proof.BoundaryDifferentPixels);
        }

        [Test]
        public void T1TerminalGradientAndCrossEntryChecksAreZero()
        {
            Assert.AreEqual(0L, measuredResult.T1SummerCap512Proof.TerminalDifferentPixels);
            Assert.AreEqual(0L, measuredResult.T1WinterCap512Proof.TerminalDifferentPixels);
            Assert.AreEqual(0L, measuredResult.T1SummerCap512Proof.GradientDifferentPixels);
            Assert.AreEqual(0L, measuredResult.T1WinterCap512Proof.GradientDifferentPixels);
            Assert.AreEqual(0L, measuredResult.T1SummerCap512Proof.SyntheticCrossEntryContamination);
            Assert.AreEqual(0L, measuredResult.T1WinterCap512Proof.SyntheticCrossEntryContamination);
        }

        [Test]
        public void T1ProofUsesExactMipsAndNoRegeneration()
        {
            Assert.IsTrue(measuredResult.T1SummerCap512Proof.AllPhysicalMipCountsExact);
            Assert.IsTrue(measuredResult.T1WinterCap512Proof.AllPhysicalMipCountsExact);
            Assert.IsTrue(measuredResult.T1SummerCap512Proof.NoMixedPageMipRegeneration);
            Assert.IsTrue(measuredResult.T1WinterCap512Proof.NoMixedPageMipRegeneration);
        }

        [Test]
        public void T1AllMipPaddedCollisionsAreZero()
        {
            Assert.AreEqual(0, measuredResult.T1SummerCap512Proof.ImpossiblePageCount);
            Assert.AreEqual(0, measuredResult.T1WinterCap512Proof.ImpossiblePageCount);
            Assert.IsTrue(measuredResult.T1SummerCap512Proof.AllPagesClamp);
            Assert.IsTrue(measuredResult.T1WinterCap512Proof.AllPagesClamp);
        }

        [Test]
        public void T1NativeProofIncludesNineNativeIdentitiesAndControl()
        {
            Assert.AreEqual(10, measuredResult.T1NativeProofIdentityCount);
            Assert.AreEqual(10, measuredResult.T1NativeProofExpectedIdentityCount);
            Assert.IsTrue(measuredResult.T1NativeProof.Passed);
            Assert.AreEqual(0L, measuredResult.T1NativeProof.DifferentPixels);
            Assert.AreEqual(0L, measuredResult.T1NativeProof.MipDifferentTexels);
        }

        [Test]
        public void T1Cap512PagesStayWithin512()
        {
            for (int i = 0; i < measuredResult.T1SummerCap512Proof.PhysicalPages.Count; i++)
                Assert.LessOrEqual(measuredResult.T1SummerCap512Proof.PhysicalPages[i].Dimension, 512);
            for (int i = 0; i < measuredResult.T1WinterCap512Proof.PhysicalPages.Count; i++)
                Assert.LessOrEqual(measuredResult.T1WinterCap512Proof.PhysicalPages[i].Dimension, 512);
        }

        [Test]
        public void T1Cap1024PagesStayWithin1024()
        {
            for (int i = 0; i < measuredResult.T1SummerCap1024Proof.PhysicalPages.Count; i++)
                Assert.LessOrEqual(measuredResult.T1SummerCap1024Proof.PhysicalPages[i].Dimension, 1024);
            for (int i = 0; i < measuredResult.T1WinterCap1024Proof.PhysicalPages.Count; i++)
                Assert.LessOrEqual(measuredResult.T1WinterCap1024Proof.PhysicalPages[i].Dimension, 1024);
        }

        [Test]
        public void T1ContentHashesMayDifferWithoutTopologyFailure()
        {
            Assert.AreNotEqual(measuredResult.T1Cap512.SummerContentPlanHash, measuredResult.T1Cap512.WinterContentPlanHash);
            Assert.IsTrue(measuredResult.T1Cap512.TopologyStable);
        }

        [Test]
        public void T2Cap512ModelIsCompleteAndSeparate()
        {
            Assert.IsTrue(measuredResult.T2Cap512.Passed);
            Assert.IsFalse(measuredResult.T2Cap512.TopologyStable);
            Assert.AreEqual(118, measuredResult.T2Cap512.SummerPageCount);
            Assert.AreEqual(118, measuredResult.T2Cap512.WinterPageCount);
        }

        [Test]
        public void T2Cap1024ModelIsCompleteAndSeparate()
        {
            Assert.IsTrue(measuredResult.T2Cap1024.Passed);
            Assert.IsFalse(measuredResult.T2Cap1024.TopologyStable);
            Assert.AreEqual(39, measuredResult.T2Cap1024.SummerPageCount);
            Assert.AreEqual(39, measuredResult.T2Cap1024.WinterPageCount);
        }

        [Test]
        public void T1ResidentAndOfflineAccountingAreDistinct()
        {
            Assert.Greater(measuredResult.T1Cap512.SummerResidentBytes, 0L);
            Assert.Greater(measuredResult.T1Cap512.OfflinePayloadBytes, measuredResult.T1Cap512.SummerResidentBytes);
            Assert.Greater(measuredResult.T1Cap512.SummerToWinterTransitionPeakBytes, measuredResult.T1Cap512.SummerResidentBytes);
        }

        [Test]
        public void DaggerfallCap512AccountingIsPresent()
        {
            Assert.Greater(measuredResult.T1Cap512.DaggerfallSummerPageCount, 0);
            Assert.Greater(measuredResult.T1Cap512.DaggerfallSummerResidentBytes, 0L);
            Assert.Greater(measuredResult.T1Cap512.DaggerfallSummerSourceMipBytes, 0L);
            Assert.Greater(measuredResult.T1Cap512.DaggerfallSummerAmplification, 1d);
        }

        [Test]
        public void FullProjectionAndWholeCityProjectionAreRecorded()
        {
            Assert.AreEqual(169, measuredResult.T1Cap512.FullStockCandidateBuckets);
            Assert.AreEqual(163, measuredResult.T1Cap512.FullH1Submissions);
            Assert.AreEqual(1186, measuredResult.T1Cap512.WholeCityProjectedSubmissions);
            Assert.AreEqual(6, measuredResult.T1Cap512.WholeCityReduction);
        }

        [Test]
        public void PartialProjectionHasNoSuppressionCredit()
        {
            Assert.AreEqual(870, measuredResult.T1Cap512.PartialStockCandidateBuckets);
            Assert.AreEqual(717, measuredResult.T1Cap512.PartialH1Submissions);
            Assert.AreEqual(0, measuredResult.T1Cap512.PartialSuppressionCredit);
        }

        [Test]
        public void ResidencyCoversAllEnumeratedLocations()
        {
            Assert.AreEqual(15251, measuredResult.T1Cap512.ResidencyLocationCount);
            Assert.GreaterOrEqual(measuredResult.T1Cap512.ResidencyP99Bytes, measuredResult.T1Cap512.ResidencyP95Bytes);
            Assert.GreaterOrEqual(measuredResult.T1Cap512.ResidencyMaximumBytes, measuredResult.T1Cap512.ResidencyP99Bytes);
        }

        [Test]
        public void StockSeasonLifecycleUsesMaterialRefreshNotGeometryRebuild()
        {
            Assert.IsTrue(measuredResult.Gate1StockLifecycle);
            StringAssert.Contains("lastSeason", StockLocationSource);
            StringAssert.Contains("ApplyClimateSettings", StockLocationSource);
            StringAssert.Contains("sharedMaterials", StockMeshSource);
            StringAssert.Contains("OnNewMonth", StockWorldTimeSource);
            Assert.IsFalse(measuredResult.StockHasDedicatedSeasonEvent);
        }

        [Test]
        public void StockLifecycleHasNoDedicatedSeasonEvent()
        {
            StringAssert.DoesNotContain("OnSeason", StockWorldTimeSource);
            StringAssert.DoesNotContain("SeasonChanged", StockWorldTimeSource);
        }

        [Test]
        public void D2FDoesNotMutateProductionRendererOrRuntime()
        {
            StringAssert.DoesNotContain("Renderer.enabled", D2FSource);
            StringAssert.DoesNotContain("SetSeason", D2FSource);
            StringAssert.DoesNotContain("AssetInjection =", D2FSource);
            StringAssert.Contains("EditorApplication.isPlayingOrWillChangePlaymode", D2FSource);
        }

        [Test]
        public void D2FDoesNotImplementOptionBStageELoaderOrApk()
        {
            StringAssert.DoesNotContain("Option B", D2FSource);
            StringAssert.DoesNotContain("Stage E", D2FSource);
            StringAssert.DoesNotContain("DaggerfallUnity_R36S", D2FSource);
            StringAssert.DoesNotContain("BuildPipeline.BuildPlayer", D2FSource);
        }

        [Test]
        public void T1PhysicalGateAndDecisionAreClosed()
        {
            Assert.IsTrue(measuredResult.Gate0RootCause);
            Assert.IsTrue(measuredResult.Gate1StockLifecycle);
            Assert.IsTrue(measuredResult.Gate2PairDataset);
            Assert.IsTrue(measuredResult.GateT1Physical);
            Assert.IsTrue(measuredResult.GateT1Bounded);
            Assert.AreEqual("A", measuredResult.Decision);
        }

        [Test]
        public void D3D11AndGLESClaimsRemainSeparateFromPhysicalQualification()
        {
            Assert.IsNotNull(measuredResult.D3D11Boundary);
            Assert.IsNotNull(measuredResult.GLES3Boundary);
            StringAssert.Contains("Windows Editor", measuredResult.D3D11Boundary);
            StringAssert.Contains("compile", measuredResult.GLES3Boundary);
            StringAssert.Contains("Mali", D2FSource);
        }

        [Test]
        public void TemporaryProofResourcesUseCleanupPaths()
        {
            Assert.IsTrue(measuredResult.T1SummerCap512Proof.CleanupCompleted);
            Assert.IsTrue(measuredResult.T1WinterCap512Proof.CleanupCompleted);
            Assert.IsTrue(measuredResult.T1SummerCap1024Proof.CleanupCompleted);
            Assert.IsTrue(measuredResult.T1WinterCap1024Proof.CleanupCompleted);
        }
    }
}
#endif
