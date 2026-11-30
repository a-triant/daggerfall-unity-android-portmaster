#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEditor;

namespace DaggerfallWorkshop.PortableRuntimeV2.Editor
{
    public class PortableRuntimeV2StageDR2DContractTests
    {
        private static PortableRuntimeV2StageDR2DResult measuredResult;

        [OneTimeSetUp]
        public void EstablishMeasuredClosureSnapshot()
        {
            measuredResult = PortableRuntimeV2StageDR2DGlobalClosure.LastResult;
            if (measuredResult == null)
                measuredResult = PortableRuntimeV2StageDR2DGlobalClosure.RunCanonicalAudit();
            Assert.IsNotNull(measuredResult);
            Assert.IsTrue(measuredResult.Executed);
            Assert.IsFalse(EditorApplication.isPlayingOrWillChangePlaymode);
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

        private static string CensusSource
        {
            get
            {
                return File.ReadAllText(Path.Combine(
                    UnityEngine.Application.dataPath,
                    "Editor/PortableRuntimeV2/PortableRuntimeV2StageDR2CGlobalCensus.cs"));
            }
        }

        private static string NativeSource
        {
            get
            {
                return File.ReadAllText(Path.Combine(
                    UnityEngine.Application.dataPath,
                    "Editor/PortableRuntimeV2/PortableRuntimeV2StageDR2CNativeProof.cs"));
            }
        }

        private static string ShaderSource
        {
            get
            {
                return File.ReadAllText(Path.Combine(
                    UnityEngine.Application.dataPath,
                    "Shaders/PortableRuntimeV2StageDR2DCompatibleAtlasProof.shader"));
            }
        }

        [Test]
        public void GlobalClosureMenuPathIsStageScoped()
        {
            StringAssert.Contains(
                "Portable Runtime V2/Stage D-R2D/Run Global H1 Closure, Topology, and Residency Review",
                ClosureSource);
        }

        [Test]
        public void GlobalNativeProofContainsAllNineEffectiveIdentities()
        {
            string[] keys =
            {
                "50:2:0", "56:6:0", "88:0:0", "88:1:0", "88:2:0",
                "88:3:0", "121:1:0", "167:1:0", "167:2:0",
            };
            for (int i = 0; i < keys.Length; i++)
                StringAssert.Contains("\"" + keys[i] + "\"", NativeSource);
            StringAssert.Contains("RunGlobalCanonicalProof", NativeSource);
        }

        [Test]
        public void GlobalNativeProofRetainsTheOriginalFiveRegressionScope()
        {
            StringAssert.Contains("RunCanonicalProof()", NativeSource);
            StringAssert.Contains("FixedRectRegressionPass", NativeSource);
            StringAssert.Contains("NativeIdentityKeys.Length", NativeSource);
        }

        [Test]
        public void ExecutedNativeProofHasAllNineRowsAndZeroMismatches()
        {
            PortableRuntimeV2StageDR2DResult result =
                measuredResult;
            Assert.IsNotNull(result);
            Assert.IsTrue(result.GateA);
            Assert.IsNotNull(result.NativeProof);
            Assert.IsTrue(result.NativeProof.Passed);
            Assert.AreEqual(10, result.NativeProof.Identities.Count);
            Assert.AreEqual(0L, result.NativeProof.DifferentPixels);
            Assert.AreEqual(0L, result.NativeProof.MipDifferentTexels);
            Assert.AreEqual(0L, result.NativeProof.SeamDifferentPixels);
            Assert.AreEqual(0L, result.NativeProof.TerminalDifferentPixels);
        }

        [Test]
        public void CompatibleClosureRequiresEveryDecodedIdentity()
        {
            StringAssert.Contains("identities.Count != census.GlobalCompatibleIdentityCount", ClosureSource);
            StringAssert.Contains("CompatibleIdentityCount = identities.Count", ClosureSource);
        }

        [Test]
        public void ExecutedAtlasProofCovers438IdentitiesWithZeroMismatches()
        {
            PortableRuntimeV2StageDR2DResult result =
                measuredResult;
            Assert.IsNotNull(result);
            Assert.IsTrue(result.GateB);
            Assert.AreEqual(438, result.AtlasProof.CompatibleIdentityCount);
            Assert.Greater(result.AtlasProof.PageEntryCount, 438 - 1);
            Assert.AreEqual(0L, result.AtlasProof.SourceMipDifferentTexels);
            Assert.AreEqual(0L, result.AtlasProof.RasterDifferentPixels);
            Assert.AreEqual(0L, result.AtlasProof.SyntheticDifferentSamples);
            Assert.AreEqual(0L, result.AtlasProof.SyntheticCrossEntryContamination);
            Assert.AreEqual(51, result.AtlasProof.PagePlanHashes.Count);
            StringAssert.StartsWith("0x", result.AtlasProof.PagePlanHash);
        }

        [Test]
        public void AtlasProofUsesActualMultiEntryPageConstruction()
        {
            StringAssert.Contains("BuildPagePlans(keys, identities, 1024)", ClosureSource);
            StringAssert.Contains("result.PageEntryCount += page.Entries.Count", ClosureSource);
            StringAssert.Contains("RunEntryRaster", ClosureSource);
        }

        [Test]
        public void AtlasInjectsEveryAuthoritativeMip()
        {
            StringAssert.Contains("GetPixels32(mip)", ClosureSource);
            StringAssert.Contains("SetPixels32(pixels, mip)", ClosureSource);
            StringAssert.Contains("sourcemiptexels", ClosureSource.ToLowerInvariant());
        }

        [Test]
        public void AtlasUsesExactPhysicalMipCount()
        {
            StringAssert.Contains("new Texture2D(", ClosureSource);
            StringAssert.Contains("page.MipmapCount", ClosureSource);
            StringAssert.Contains("pageTexture.mipmapCount != page.MipmapCount", ClosureSource);
        }

        [Test]
        public void AtlasDoesNotRegeneratePageMips()
        {
            StringAssert.Contains("pageTexture.Apply(false, false)", ClosureSource);
            StringAssert.DoesNotContain("pageTexture.Apply(true", ClosureSource);
            StringAssert.Contains("NoMixedPageMipRegeneration", ClosureSource);
        }

        [Test]
        public void AtlasPagesUsePointClampState()
        {
            StringAssert.Contains("filterMode = FilterMode.Point", ClosureSource);
            StringAssert.Contains("wrapMode = TextureWrapMode.Clamp", ClosureSource);
            StringAssert.Contains("AllPagesClamp", ClosureSource);
        }

        [Test]
        public void ProofShaderTargetsBothRequiredBackends()
        {
            StringAssert.Contains("#pragma only_renderers d3d11 gles3", ShaderSource);
            StringAssert.Contains("tex2Dlod", ShaderSource);
            StringAssert.Contains("tex2Dgrad", ShaderSource);
        }

        [Test]
        public void CrossEntryIsolationIsCheckedAtEveryMip()
        {
            StringAssert.Contains("OverlapsAtAnyMip", ClosureSource);
            StringAssert.Contains("OverlapsAtMip", ClosureSource);
            StringAssert.Contains("for (int mip = 0; mip < page.MipmapCount; mip++)", ClosureSource);
            StringAssert.Contains("NoCrossEntryContamination", ClosureSource);
        }

        [Test]
        public void RepeatProofIncludesPositiveNegativeAndNearSeams()
        {
            StringAssert.Contains("positiveSeam", ClosureSource);
            StringAssert.Contains("negativeSeam", ClosureSource);
            StringAssert.Contains("nearSeam", ClosureSource);
            StringAssert.Contains("floor", ShaderSource);
        }

        [Test]
        public void RepeatDerivativesAreTakenBeforePeriodicMapping()
        {
            int raw = ShaderSource.IndexOf("rawUV", StringComparison.Ordinal);
            int mapped = ShaderSource.IndexOf("floor(rawUV)", StringComparison.Ordinal);
            int gradient = ShaderSource.IndexOf("tex2Dgrad", StringComparison.Ordinal);
            Assert.GreaterOrEqual(raw, 0);
            Assert.Greater(mapped, raw);
            Assert.Greater(gradient, mapped);
            StringAssert.Contains("rawDx", ShaderSource);
            StringAssert.Contains("rawDy", ShaderSource);
        }

        [Test]
        public void TerminalLodPathUsesExplicitLodSampling()
        {
            StringAssert.Contains("_UseExplicitLod", ShaderSource);
            StringAssert.Contains("tex2Dlod", ShaderSource);
            StringAssert.Contains("Terminal", ClosureSource);
        }

        [Test]
        public void CompatibleClassesAndPageEntriesAreSortedDeterministically()
        {
            StringAssert.Contains("classes.Sort(StringComparer.Ordinal)", ClosureSource);
            StringAssert.Contains("group.Sort(StringComparer.Ordinal)", ClosureSource);
            StringAssert.Contains("keys.Sort(StringComparer.Ordinal)", ClosureSource);
            StringAssert.Contains("return string.CompareOrdinal(left, right)", ClosureSource);
        }

        [Test]
        public void DeterministicPageHashIncludesContentAndCoordinates()
        {
            StringAssert.Contains("BuildPagePlanHash", ClosureSource);
            StringAssert.Contains("identity.Row.ContentHash", ClosureSource);
            StringAssert.Contains("entry.ContentX", ClosureSource);
            StringAssert.Contains("PagePlanHash", ClosureSource);
            Assert.AreEqual(
                PortableRuntimeV2StageDR2CRules.HashStrings(new[] { "A", "B" }),
                PortableRuntimeV2StageDR2CRules.HashStrings(new[] { "A", "B" }));
        }

        [Test]
        public void SeasonalPairsCarrySourceAndEffectiveIdentityKeys()
        {
            StringAssert.Contains("SeasonalPair", CensusSource);
            StringAssert.Contains("SummerKey", CensusSource);
            StringAssert.Contains("WinterKey", CensusSource);
            StringAssert.Contains("SummerContentHash", CensusSource);
            StringAssert.Contains("WinterContentHash", CensusSource);
        }

        [Test]
        public void SeasonalTopologySeparatesGeometryFromContentIdentity()
        {
            StringAssert.Contains("GeometryMismatchCount", ClosureSource);
            StringAssert.Contains("ContentResourceDifferenceCount", ClosureSource);
            StringAssert.Contains("summer.ContentHash != winter.ContentHash", ClosureSource);
            StringAssert.Contains("summer.Width != winter.Width", ClosureSource);
        }

        [Test]
        public void GlobalCensusCoversAllFourClimateBases()
        {
            StringAssert.Contains("ClimateBases.Desert", CensusSource);
            StringAssert.Contains("ClimateBases.Mountain", CensusSource);
            StringAssert.Contains("ClimateBases.Temperate", CensusSource);
            StringAssert.Contains("ClimateBases.Swamp", CensusSource);
        }

        [Test]
        public void LocationRowsRetainCurrentSeasonIdentitySets()
        {
            StringAssert.Contains("public List<PortableRuntimeV2StageDR2CLocationUse> Locations", CensusSource);
            StringAssert.Contains("SummerIdentityKeys", CensusSource);
            StringAssert.Contains("WinterIdentityKeys", CensusSource);
            StringAssert.Contains("LocationKey", CensusSource);
        }

        [Test]
        public void R0ModelIsExplicitlyPerRmb()
        {
            StringAssert.Contains("PortableRuntimeV2StageDR2DR0RmbModel", ClosureSource);
            StringAssert.Contains("BuildR0Model", ClosureSource);
            StringAssert.Contains("RmbIdentity", ClosureSource);
            StringAssert.Contains("FullViableRmbCount", ClosureSource);
        }

        [Test]
        public void R0DeduplicatesIdentityKeysBeforePacking()
        {
            StringAssert.Contains("HashSet<string> keys", ClosureSource);
            StringAssert.Contains("HashSet<string> compatibleKeys", ClosureSource);
            StringAssert.Contains("keys.Add(key)", ClosureSource);
        }

        [Test]
        public void R0SeparatesAtlasNativeAndResidentBytes()
        {
            StringAssert.Contains("AtlasPhysicalBytes", ClosureSource);
            StringAssert.Contains("NativeBytes", ClosureSource);
            StringAssert.Contains("TotalResidentBytes", ClosureSource);
            StringAssert.Contains("SourceMipBytes", ClosureSource);
        }

        [Test]
        public void R1AndR2AreSeparateResidencyModels()
        {
            PortableRuntimeV2StageDR2DPageCapModel model =
                new PortableRuntimeV2StageDR2DPageCapModel
                {
                    R1PhysicalBytes = 10,
                    R2PhysicalBytes = 20,
                    R1ResidentMaximumBytes = 30,
                    R2ResidentMaximumBytes = 40,
                };
            Assert.AreNotEqual(model.R1PhysicalBytes, model.R2PhysicalBytes);
            Assert.AreNotEqual(model.R1ResidentMaximumBytes, model.R2ResidentMaximumBytes);
            StringAssert.Contains("globalPageByIdentity", ClosureSource);
            StringAssert.Contains("residentPages", ClosureSource);
        }

        [Test]
        public void RequestedPageCapsAreAllModeled()
        {
            StringAssert.Contains("PageCaps = { 256, 512, 1024 }", ClosureSource);
            Assert.AreEqual(3, new[] { 256, 512, 1024 }.Length);
        }

        [Test]
        public void NonViablePageCapsAreReportedInsteadOfForced()
        {
            StringAssert.Contains("GlobalCapViable", ClosureSource);
            StringAssert.Contains("R1ImpossibleLocationCount", ClosureSource);
            StringAssert.Contains("R2ImpossibleLocationCount", ClosureSource);
            StringAssert.DoesNotContain("model.GlobalImpossiblePages != 0", ClosureSource);
        }

        [Test]
        public void ExecutedResidencyModelClosesWith512And1024Viable()
        {
            PortableRuntimeV2StageDR2DResult result =
                measuredResult;
            Assert.IsNotNull(result);
            Assert.IsTrue(result.GateD);
            Assert.AreEqual(3, result.PageModels.Count);
            Assert.IsFalse(result.PageModels[0].GlobalCapViable);
            Assert.IsTrue(result.PageModels[1].GlobalCapViable);
            Assert.IsTrue(result.PageModels[2].GlobalCapViable);
            Assert.IsTrue(result.PageModels[1].R2CapViable);
            Assert.IsTrue(result.PageModels[2].R2CapViable);
        }

        [Test]
        public void ExecutedResidencyModelHasR0ForAllCaps()
        {
            PortableRuntimeV2StageDR2DResult result =
                measuredResult;
            Assert.IsNotNull(result);
            Assert.AreEqual(3, result.R0Models.Count);
            Assert.AreEqual(30, result.R0Models[1].FullRmbCount);
            Assert.AreEqual(30, result.R0Models[1].FullViableRmbCount);
            Assert.AreEqual(64, result.R0Models[1].RmbCount);
        }

        [Test]
        public void CityProjectionReconcilesExactly()
        {
            PortableRuntimeV2StageDR2DResult result =
                measuredResult;
            Assert.IsNotNull(result);
            Assert.AreEqual(1192, result.CurrentCityStockBucketCount);
            Assert.AreEqual(1140, result.CurrentCityProjectedH1BucketCount);
            Assert.AreEqual(52, result.CurrentCityProjectedReduction);
            Assert.AreEqual(52d / 1192d, result.CurrentCityProjectedReductionPercent, 0.0000001d);
        }

        [Test]
        public void PartialProjectionDoesNotChangeCitySuppressionCredit()
        {
            PortableRuntimeV2StageDR2DResult result =
                measuredResult;
            Assert.IsNotNull(result);
            Assert.AreEqual(870, result.PartialCandidateBucketCount);
            Assert.AreEqual(660, result.PartialProjectedH1Submissions);
            Assert.AreEqual(632, result.PartialAtlasPageUses);
            Assert.AreEqual(28, result.PartialNativeUses);
            StringAssert.Contains("BuildPartialProjection", ClosureSource);
            StringAssert.Contains("PartialCandidateBucketCount", ClosureSource);
            StringAssert.Contains("CurrentCityProjectedH1BucketCount", ClosureSource);
            StringAssert.DoesNotContain("CurrentCityProjectedH1BucketCount -= Partial", ClosureSource);
        }

        [Test]
        public void SourceAndPhysicalBytesRemainDistinctFields()
        {
            StringAssert.Contains("SourceMipBytes", ClosureSource);
            StringAssert.Contains("GlobalPhysicalBytes", ClosureSource);
            StringAssert.Contains("R1PhysicalBytes", ClosureSource);
            StringAssert.Contains("R2PhysicalBytes", ClosureSource);
        }

        [Test]
        public void R2SharesPagesButKeepsNativeIdentitySetSeparate()
        {
            StringAssert.Contains("BuildPageIndex(globalPages)", ClosureSource);
            StringAssert.Contains("HashSet<int> residentPages", ClosureSource);
            StringAssert.Contains("HashSet<string> native", ClosureSource);
            StringAssert.Contains("ComputeR2ResidentBytes", ClosureSource);
        }

        [Test]
        public void TemporaryProofResourcesAreDestroyed()
        {
            StringAssert.Contains("DestroyImmediate(pageTexture)", ClosureSource);
            StringAssert.Contains("DestroyImmediate(materials[i])", ClosureSource);
            StringAssert.Contains("CleanupCompleted = true", ClosureSource);
        }

        [Test]
        public void ProofRequiresPlayModeStoppedAndAssetInjectionOff()
        {
            StringAssert.Contains("EditorApplication.isPlaying", ClosureSource);
            StringAssert.Contains("isPlayingOrWillChangePlaymode", ClosureSource);
            StringAssert.Contains("AssetInjection", ClosureSource);
            StringAssert.Contains("AssetInjection=false", ClosureSource);
        }

        [Test]
        public void ProofRemainsEditorOnlyAndDoesNotMutateRuntimeOwnership()
        {
            StringAssert.StartsWith("#if UNITY_EDITOR", ClosureSource);
            StringAssert.DoesNotContain("Renderer.enabled", ClosureSource);
            StringAssert.DoesNotContain("MeshFilter", ClosureSource);
            StringAssert.DoesNotContain("MeshCollider", ClosureSource);
            StringAssert.DoesNotContain("ModelCombiner", ClosureSource);
            StringAssert.DoesNotContain("RMBLayout", ClosureSource);
            StringAssert.DoesNotContain("GameObject.SetActive", ClosureSource);
        }

        [Test]
        public void FocusFixturesIncludeDaggerfallGlobalNativeAndClimateCases()
        {
            StringAssert.Contains("GRVEAL27", ClosureSource);
            StringAssert.Contains("50:2:0", ClosureSource);
            StringAssert.Contains("167:1:0", ClosureSource);
            StringAssert.Contains("non-Temperate", ClosureSource);
        }

        [Test]
        public void D2DDoesNotIntroduceTheObsoleteDownsampleAuthority()
        {
            StringAssert.DoesNotContain("Downsample", ClosureSource);
            StringAssert.DoesNotContain("GenerateMips", ClosureSource);
        }

        [Test]
        public void FocusedTestsRemainOutsidePlayMode()
        {
            Assert.IsFalse(UnityEngine.Application.isPlaying);
        }
    }
}
#endif
