#if UNITY_EDITOR
using System;
using System.IO;
using NUnit.Framework;
using UnityEditor;

namespace DaggerfallWorkshop.PortableRuntimeV2.Editor
{
    public class PortableRuntimeV2StageDR2EContractTests
    {
        private static PortableRuntimeV2StageDR2EResult measuredResult;

        [OneTimeSetUp]
        public void EstablishMeasuredSelectedTopology()
        {
            measuredResult = PortableRuntimeV2StageDR2ESelectedTopology.LastResult;
            if (measuredResult == null)
                measuredResult = PortableRuntimeV2StageDR2ESelectedTopology.RunCanonicalAudit();
            Assert.IsNotNull(measuredResult);
            Assert.IsTrue(measuredResult.Executed);
            Assert.IsFalse(EditorApplication.isPlayingOrWillChangePlaymode);
        }

        private static string SelectedTopologySource
        {
            get
            {
                return File.ReadAllText(Path.Combine(
                    UnityEngine.Application.dataPath,
                    "Editor/PortableRuntimeV2/PortableRuntimeV2StageDR2ESelectedTopology.cs"));
            }
        }

        private static string ClosureSource
        {
            get
            {
                return File.ReadAllText(Path.Combine(
                    UnityEngine.Application.dataPath,
                    "Editor/PortableRuntimeV2/PortableRuntimeV2StageDR2DGlobalClosure.cs"));
            }
        }

        [Test]
        public void SelectedMenuIsStageScoped()
        {
            StringAssert.Contains(
                "Portable Runtime V2/Stage D-R2E/Run Selected R2 Cap-512 Physical Topology Closure",
                SelectedTopologySource);
        }

        [Test]
        public void SelectedProofUsesTheExistingAuthoritativePlanner()
        {
            StringAssert.Contains("RunSelectedCap512PhysicalProof", SelectedTopologySource);
            StringAssert.Contains("RunCompatibleAtlasProofAtCap", ClosureSource);
            StringAssert.Contains("BuildPagePlans(keys, identities, pageCap)", ClosureSource);
        }

        [Test]
        public void SelectedPageCapIsExactly512()
        {
            Assert.AreEqual(512, measuredResult.PageCap);
            Assert.AreEqual(512, measuredResult.CompatibleProof.PageCap);
        }

        [Test]
        public void SelectedPhysicalPageCountIsDeterministicAndExpected()
        {
            Assert.AreEqual(183, measuredResult.GlobalPageCount);
            Assert.AreEqual(183, measuredResult.CompatibleProof.PageCount);
            Assert.AreEqual(measuredResult.GlobalPageCount, measuredResult.CompatibleProof.PhysicalPages.Count);
            StringAssert.StartsWith("0x", measuredResult.PageTopologyHash);
            StringAssert.StartsWith("0x", measuredResult.PageContentPlanHash);
        }

        [Test]
        public void SelectedPhysicalPagePlanHasNoImpossiblePages()
        {
            Assert.AreEqual(0, measuredResult.GlobalImpossiblePageCount);
            Assert.AreEqual(0, measuredResult.CompatibleProof.ImpossiblePageCount);
            Assert.IsTrue(measuredResult.GatePhysicalPlan);
        }

        [Test]
        public void All438CompatibleIdentitiesAreAssignedExactlyOnce()
        {
            Assert.AreEqual(438, measuredResult.CompatibleIdentityCount);
            Assert.AreEqual(438, measuredResult.AssignedCompatibleIdentityCount);
            Assert.AreEqual(0, measuredResult.MissingCompatibleIdentityCount);
            Assert.AreEqual(0, measuredResult.DuplicateCompatibleIdentityCount);
            Assert.AreEqual(438, measuredResult.CompatibleProof.PageEntryCount);
        }

        [Test]
        public void AllNineNativeIdentitiesRemainSeparateFromAtlas()
        {
            Assert.AreEqual(9, measuredResult.NativeIdentityCount);
            Assert.AreEqual(0, measuredResult.NativeBindingOverlapCount);
            Assert.AreEqual(10, measuredResult.NativeProof.Identities.Count);
            Assert.AreEqual(0L, measuredResult.NativeProof.DifferentPixels);
            Assert.AreEqual(0L, measuredResult.NativeProof.MipDifferentTexels);
            Assert.AreEqual(0L, measuredResult.NativeProof.SeamDifferentPixels);
            Assert.AreEqual(0L, measuredResult.NativeProof.TerminalDifferentPixels);
        }

        [Test]
        public void PhysicalDimensionsNeverExceedSelectedCap()
        {
            Assert.IsTrue(measuredResult.AllPhysicalDimensionsWithinCap);
            for (int i = 0; i < measuredResult.CompatibleProof.PhysicalPages.Count; i++)
                Assert.LessOrEqual(measuredResult.CompatibleProof.PhysicalPages[i].Dimension, 512);
        }

        [Test]
        public void PhysicalMipCountsAreExactAndTerminalLodsAreBounded()
        {
            Assert.IsTrue(measuredResult.AllPhysicalMipCountsExact);
            for (int i = 0; i < measuredResult.CompatibleProof.PhysicalPages.Count; i++)
            {
                PortableRuntimeV2StageDR2DPhysicalPage page =
                    measuredResult.CompatibleProof.PhysicalPages[i];
                for (int e = 0; e < page.Entries.Count; e++)
                {
                    Assert.AreEqual(page.PhysicalMipmapCount, page.Entries[e].SourceMipmapCount);
                    Assert.AreEqual(page.TerminalLod, page.Entries[e].SourceMaximumLod);
                }
            }
        }

        [Test]
        public void NoEntryCanAccessADeeperPhysicalMipThanItsSource()
        {
            StringAssert.Contains("entry.SourceMipmapCount == page.PhysicalMipmapCount", SelectedTopologySource);
            StringAssert.Contains("entry.SourceMaximumLod == page.TerminalLod", SelectedTopologySource);
            Assert.IsTrue(measuredResult.AllPhysicalMipCountsExact);
        }

        [Test]
        public void AllEntriesAndPaddedBoundsRemainInsideTheirPhysicalPages()
        {
            Assert.IsTrue(measuredResult.AllEntriesWithinPage);
            StringAssert.Contains("PaddedX + entry.PaddedWidth <= page.Dimension", SelectedTopologySource);
            StringAssert.Contains("ContentX + entry.SourceWidth <= page.Dimension", SelectedTopologySource);
        }

        [Test]
        public void AllMipPaddedCollisionRelationshipsAreClosed()
        {
            Assert.IsTrue(measuredResult.AllMipCollisionSafe);
            Assert.Greater(measuredResult.PaddedPairChecks, 0);
            Assert.AreEqual(0, measuredResult.PaddedCollisionCount);
            StringAssert.Contains("for (int mip = 0; mip < page.PhysicalMipmapCount; mip++)", SelectedTopologySource);
            StringAssert.Contains("OverlapsAtMip", SelectedTopologySource);
        }

        [Test]
        public void ActualSelectedPagesContainMultipleEntries()
        {
            Assert.Greater(measuredResult.MultiEntryPageCount, 0);
            Assert.Greater(measuredResult.CompatibleProof.PageEntryCount, measuredResult.GlobalPageCount);
        }

        [Test]
        public void PhysicalPageMipDistributionIsRecorded()
        {
            Assert.Greater(measuredResult.PageDistributions.Count, 0);
            int total = 0;
            for (int i = 0; i < measuredResult.PageDistributions.Count; i++)
            {
                Assert.LessOrEqual(measuredResult.PageDistributions[i].Dimension, 512);
                Assert.Greater(measuredResult.PageDistributions[i].MipmapCount, 0);
                total += measuredResult.PageDistributions[i].Count;
            }
            Assert.AreEqual(183, total);
        }

        [Test]
        public void EveryAuthoritativeSourceMipIsInjectedWithoutRegeneration()
        {
            Assert.AreEqual(0L, measuredResult.CompatibleProof.SourceMipDifferentTexels);
            StringAssert.Contains("GetPixels32(mip)", ClosureSource);
            StringAssert.Contains("SetPixels32(pixels, mip)", ClosureSource);
            StringAssert.Contains("pageTexture.Apply(false, false)", ClosureSource);
            StringAssert.DoesNotContain("pageTexture.Apply(true", ClosureSource);
        }

        [Test]
        public void SelectedCap512ContentRasterIsExactForAll438()
        {
            Assert.AreEqual(438, measuredResult.CompatibleProof.CompatibleIdentityCount);
            Assert.AreEqual(0L, measuredResult.CompatibleProof.SourceMipDifferentTexels);
            Assert.AreEqual(0L, measuredResult.CompatibleProof.RasterDifferentPixels);
            Assert.AreEqual(0, measuredResult.CompatibleProof.RasterMaximumChannelDifference);
        }

        [Test]
        public void SelectedCap512SeamsTerminalLodAndGradientsAreExact()
        {
            Assert.AreEqual(0L, measuredResult.CompatibleProof.BoundaryDifferentPixels);
            Assert.AreEqual(0L, measuredResult.CompatibleProof.TerminalDifferentPixels);
            Assert.AreEqual(0L, measuredResult.CompatibleProof.GradientDifferentPixels);
            Assert.AreEqual(0L, measuredResult.CompatibleProof.SyntheticDifferentSamples);
        }

        [Test]
        public void CrossEntryContaminationIsZero()
        {
            Assert.AreEqual(0L, measuredResult.CompatibleProof.SyntheticCrossEntryContamination);
            Assert.IsTrue(measuredResult.CompatibleProof.NoCrossEntryContamination);
            Assert.AreEqual(0, measuredResult.PaddedCollisionCount);
        }

        [Test]
        public void RepeatSeamAndGradientContractRemainsTheAcceptedOne()
        {
            StringAssert.Contains("positiveSeam", ClosureSource);
            StringAssert.Contains("negativeSeam", ClosureSource);
            StringAssert.Contains("nearSeam", ClosureSource);
            StringAssert.Contains("rawDx", File.ReadAllText(Path.Combine(
                UnityEngine.Application.dataPath,
                "Shaders/PortableRuntimeV2StageDR2DCompatibleAtlasProof.shader")));
        }

        [Test]
        public void NativeRegressionRemainsZeroAfterSelectedAtlasProof()
        {
            Assert.IsTrue(measuredResult.NativeProof.Passed);
            Assert.AreEqual(0L, measuredResult.NativeProof.DifferentPixels);
            Assert.AreEqual(0L, measuredResult.NativeProof.MipDifferentTexels);
            Assert.AreEqual(0L, measuredResult.NativeProof.SeamDifferentPixels);
            Assert.AreEqual(0L, measuredResult.NativeProof.TerminalDifferentPixels);
            Assert.AreEqual(0L, measuredResult.NativeProof.GradientDifferentPixels);
        }

        [Test]
        public void SeasonalPairsHaveExplicitSelectedSlotAccounting()
        {
            Assert.AreEqual(741, measuredResult.SeasonalPairCount);
            Assert.AreEqual(559, measuredResult.SeasonalTopologyStablePairCount);
            Assert.AreEqual(182, measuredResult.SeasonalTopologyChangingPairCount);
            Assert.AreEqual(
                measuredResult.SeasonalPairCount,
                measuredResult.SeasonalTopologyStablePairCount +
                measuredResult.SeasonalTopologyChangingPairCount);
            Assert.AreEqual(33, measuredResult.SeasonalRepresentationMismatchCount);
            Assert.AreEqual(129, measuredResult.SeasonalPageMismatchCount);
            Assert.AreEqual(86, measuredResult.SeasonalSlotMismatchCount);
            Assert.AreEqual(86, measuredResult.SeasonalRectMismatchCount);
            StringAssert.Contains("PageMismatch", SelectedTopologySource);
            StringAssert.Contains("SlotMismatch", SelectedTopologySource);
        }

        [Test]
        public void SeasonalContentChangesAreSeparatedFromTopologyChanges()
        {
            Assert.AreEqual(149, measuredResult.SeasonalContentChangeCount);
            Assert.LessOrEqual(
                measuredResult.SeasonalContentOnlyChangeCount,
                measuredResult.SeasonalContentChangeCount);
            StringAssert.Contains("contentChanged", SelectedTopologySource);
            StringAssert.Contains("SeasonalContentOnlyChangeCount", SelectedTopologySource);
        }

        [Test]
        public void SeasonalTopologyGateDoesNotHideSlotFailures()
        {
            Assert.IsFalse(measuredResult.GateSeasonalTopology);
            Assert.IsTrue(measuredResult.GatePhysicalPlan);
            Assert.AreEqual("C", measuredResult.Decision);
        }

        [Test]
        public void CanonicalDaggerfallDemandUsesActualPageIds()
        {
            Assert.AreEqual(57, measuredResult.CanonicalDaggerfallAtlasPageCount);
            Assert.AreEqual(57, measuredResult.CanonicalDaggerfallPageIds.Count);
            Assert.AreEqual(75_953_088L, measuredResult.CanonicalDaggerfallAtlasBytes);
            Assert.AreEqual(136_304L, measuredResult.CanonicalDaggerfallNativeBytes);
            Assert.AreEqual(76_089_392L, measuredResult.CanonicalDaggerfallResidentBytes);
        }

        [Test]
        public void CanonicalDaggerfallResidentBytesReconcileToSource()
        {
            Assert.AreEqual(2_439_768L, measuredResult.CanonicalDaggerfallSourceMipBytes);
            Assert.AreEqual(31.187, measuredResult.CanonicalDaggerfallAmplification, 0.001);
            StringAssert.Contains("SumPageBytes", SelectedTopologySource);
            StringAssert.Contains("SumNativeBytes", SelectedTopologySource);
        }

        [Test]
        public void Full30UsesActualPageAndNativeBindings()
        {
            Assert.AreEqual(30, measuredResult.FullRmbs.Count);
            Assert.AreEqual(169, measuredResult.FullStockCandidateBuckets);
            Assert.AreEqual(108, measuredResult.FullAtlasSubmissions);
            Assert.AreEqual(24, measuredResult.FullNativeSubmissions);
            Assert.AreEqual(132, measuredResult.FullH1Submissions);
            Assert.AreEqual(37, measuredResult.FullReduction);
            Assert.AreEqual(37d / 169d, measuredResult.FullReductionPercent, 0.0000001d);
        }

        [Test]
        public void Full30SubmissionDistributionIsReported()
        {
            Assert.LessOrEqual(measuredResult.FullMinimumSubmissions, measuredResult.FullMedianSubmissions);
            Assert.LessOrEqual(measuredResult.FullMedianSubmissions, measuredResult.FullP90Submissions);
            Assert.LessOrEqual(measuredResult.FullP90Submissions, measuredResult.FullMaximumSubmissions);
            Assert.Greater(measuredResult.FullMeanSubmissions, 0d);
            Assert.IsFalse(string.IsNullOrEmpty(measuredResult.FullWorstRmb));
        }

        [Test]
        public void WholeCityProjectionUsesActualFullResultAndNoPartialCredit()
        {
            Assert.AreEqual(1192, measuredResult.WholeCityStockBuckets);
            Assert.AreEqual(1155, measuredResult.WholeCityProjectedSubmissions);
            Assert.AreEqual(37, measuredResult.WholeCityReduction);
            Assert.AreEqual(37d / 1192d, measuredResult.WholeCityReductionPercent, 0.0000001d);
            Assert.AreEqual(0, measuredResult.PartialSuppressionCredit);
        }

        [Test]
        public void PartialCandidateAccountingUsesActualPageBindings()
        {
            Assert.AreEqual(34, measuredResult.PartialRmbs.Count);
            Assert.AreEqual(870, measuredResult.PartialStockCandidateBuckets);
            Assert.AreEqual(632, measuredResult.PartialAtlasSubmissions);
            Assert.AreEqual(28, measuredResult.PartialNativeSubmissions);
            Assert.AreEqual(660, measuredResult.PartialH1Submissions);
        }

        [Test]
        public void PartialSubmissionDistributionIsReportedWithoutSuppression()
        {
            Assert.LessOrEqual(measuredResult.PartialMinimumSubmissions, measuredResult.PartialMedianSubmissions);
            Assert.LessOrEqual(measuredResult.PartialMedianSubmissions, measuredResult.PartialP90Submissions);
            Assert.LessOrEqual(measuredResult.PartialP90Submissions, measuredResult.PartialMaximumSubmissions);
            Assert.Greater(measuredResult.PartialMeanSubmissions, 0d);
            Assert.IsFalse(string.IsNullOrEmpty(measuredResult.PartialWorstRmb));
            StringAssert.Contains("PartialSuppressionCredit = 0", SelectedTopologySource);
        }

        [Test]
        public void ResidencyUsesPhysicalPageBytesForAllLocations()
        {
            Assert.AreEqual(15251, measuredResult.ResidencyLocationCount);
            Assert.Greater(measuredResult.ResidencyMaximumBytes, measuredResult.ResidencyMedianBytes);
            Assert.Greater(measuredResult.ResidencyMeanBytes, 0L);
            Assert.Greater(measuredResult.ResidencyP99Bytes, 0L);
            StringAssert.Contains("BuildLocationAccounting", SelectedTopologySource);
            StringAssert.Contains("accounting.PageIds", SelectedTopologySource);
        }

        [Test]
        public void ResidencyTailAndAmplificationTailAreExplicit()
        {
            Assert.GreaterOrEqual(measuredResult.ResidencyP99Bytes, measuredResult.ResidencyP95Bytes);
            Assert.GreaterOrEqual(measuredResult.ResidencyP95Bytes, measuredResult.ResidencyMedianBytes);
            Assert.GreaterOrEqual(measuredResult.AmplificationMaximum, measuredResult.AmplificationP99);
            Assert.GreaterOrEqual(measuredResult.AmplificationP99, measuredResult.AmplificationP95);
            Assert.GreaterOrEqual(measuredResult.AmplificationP95, measuredResult.AmplificationMedian);
            Assert.IsFalse(string.IsNullOrEmpty(measuredResult.WorstResidentLocation));
            Assert.IsFalse(string.IsNullOrEmpty(measuredResult.WorstAmplificationLocation));
        }

        [Test]
        public void ResourceIdsSeparateTopologyFromContent()
        {
            Assert.AreEqual(measuredResult.GlobalPageCount, measuredResult.PageTopologyIds.Count);
            Assert.AreEqual(measuredResult.GlobalPageCount, measuredResult.PageContentResourceIds.Count);
            for (int i = 0; i < measuredResult.PageTopologyIds.Count; i++)
            {
                StringAssert.Contains("r2e-v1-cap512", measuredResult.PageTopologyIds[i]);
                StringAssert.Contains("-content-Summer[", measuredResult.PageContentResourceIds[i]);
                StringAssert.Contains(measuredResult.PageTopologyIds[i], measuredResult.PageContentResourceIds[i]);
            }
            StringAssert.Contains("BuildPageContentResourceId", SelectedTopologySource);
            StringAssert.Contains("BuildNativeContentResourceId", SelectedTopologySource);
        }

        [Test]
        public void TemporaryProofResourcesRemainOwnedByTheExistingCleanupPath()
        {
            Assert.IsTrue(measuredResult.CompatibleProof.CleanupCompleted);
            StringAssert.Contains("DestroyImmediate(pageTexture)", ClosureSource);
            StringAssert.Contains("DestroyImmediate(materials[i])", ClosureSource);
        }

        [Test]
        public void D2EDoesNotModifyProductionRendererOrShader()
        {
            StringAssert.DoesNotContain("Renderer.enabled", SelectedTopologySource);
            StringAssert.DoesNotContain("MeshFilter", SelectedTopologySource);
            StringAssert.DoesNotContain("MeshCollider", SelectedTopologySource);
            StringAssert.DoesNotContain("ModelCombiner", SelectedTopologySource);
            StringAssert.DoesNotContain("StreamingWorld", SelectedTopologySource);
            StringAssert.DoesNotContain("PortableRuntimeV2OpaqueAtlas.shader", SelectedTopologySource);
        }

        [Test]
        public void D2EStaysOutsidePlayModeAndAssetInjection()
        {
            Assert.IsFalse(UnityEngine.Application.isPlaying);
            StringAssert.Contains("AssetInjection=false", ClosureSource);
            StringAssert.Contains("isPlayingOrWillChangePlaymode", SelectedTopologySource);
        }

        [Test]
        public void D2EHasNoOptionBStageELoaderApkOrCommitPath()
        {
            StringAssert.DoesNotContain("Option B", SelectedTopologySource);
            StringAssert.DoesNotContain("Stage E", SelectedTopologySource);
            StringAssert.DoesNotContain("APK", SelectedTopologySource);
            StringAssert.DoesNotContain("git commit", SelectedTopologySource);
        }
    }
}
#endif
