#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using DaggerfallConnect;
using NUnit.Framework;
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2.Editor
{
    public class PortableRuntimeV2StageDR2CContractTests
    {
        [Test]
        public void GlobalCensusMenuPathIsStageScoped()
        {
            Assert.AreEqual(
                "Portable Runtime V2/Stage D-R2C/Run Global Exterior NPOT Census and H1 Model",
                PortableRuntimeV2StageDR2CRules.MenuPath);
        }

        [Test]
        public void GlobalCensusRecognizesEveryStockClimateBase()
        {
            DFLocation.ClimateBaseType[] values =
            {
                DFLocation.ClimateBaseType.Desert,
                DFLocation.ClimateBaseType.Mountain,
                DFLocation.ClimateBaseType.Temperate,
                DFLocation.ClimateBaseType.Swamp,
            };
            for (int i = 0; i < values.Length; i++)
            {
                ClimateBases climate;
                Assert.IsTrue(PortableRuntimeV2StageDR2CRules.TryMapClimate(values[i], out climate));
            }
        }

        [Test]
        public void UnknownClimateFailsClosedInsteadOfDefaultingToTemperate()
        {
            ClimateBases climate;
            Assert.IsFalse(
                PortableRuntimeV2StageDR2CRules.TryMapClimate(
                    (DFLocation.ClimateBaseType)int.MaxValue,
                    out climate));
        }

        [Test]
        public void EffectiveIdentityKeyMatchesTheStockMaterialIdentity()
        {
            Assert.AreEqual(
                PortableRuntimeV2StageDR2ACorrectiveClimateRules.BuildStockMaterialKey(88, 2, 0),
                PortableRuntimeV2StageDR2CRules.BuildEffectiveKey(88, 2, 0));
        }

        [Test]
        public void NativeResourceKeyIncludesTheEffectiveIdentityAndVariant()
        {
            string key = PortableRuntimeV2StageDR2CRules.BuildNativeResourceKey("88:2:0", 0x1234UL);
            StringAssert.Contains("88:2:0", key);
            StringAssert.Contains("variant=0x0000000000001234", key);
        }

        [Test]
        public void NativeResourceKeySeparatesDifferentVariants()
        {
            Assert.AreNotEqual(
                PortableRuntimeV2StageDR2CRules.BuildNativeResourceKey("88:2:0", 1UL),
                PortableRuntimeV2StageDR2CRules.BuildNativeResourceKey("88:2:0", 2UL));
        }

        [Test]
        public void OnlyFullUnityNpotSupportCanPromoteTheNativeException()
        {
            Assert.IsTrue(PortableRuntimeV2StageDR2CRules.IsNpotCapabilitySufficient("Full"));
            Assert.IsFalse(PortableRuntimeV2StageDR2CRules.IsNpotCapabilitySufficient("Restricted"));
            Assert.IsFalse(PortableRuntimeV2StageDR2CRules.IsNpotCapabilitySufficient("None"));
            Assert.IsFalse(PortableRuntimeV2StageDR2CRules.IsNpotCapabilitySufficient(null));
        }

        [Test]
        public void NativeContractAcceptsMeasuredOpaqueRepeatPointSrgbState()
        {
            Assert.IsTrue(
                PortableRuntimeV2StageDR2CRules.IsNativeSubmissionExactContract(
                    92,
                    44,
                    7,
                    TextureWrapMode.Repeat,
                    FilterMode.Point,
                    true,
                    "Opaque"));
        }

        [Test]
        public void NativeContractRejectsSamplingOrColorDrift()
        {
            Assert.IsFalse(PortableRuntimeV2StageDR2CRules.IsNativeSubmissionExactContract(
                92, 44, 7, TextureWrapMode.Clamp, FilterMode.Point, true, "Opaque"));
            Assert.IsFalse(PortableRuntimeV2StageDR2CRules.IsNativeSubmissionExactContract(
                92, 44, 7, TextureWrapMode.Repeat, FilterMode.Bilinear, true, "Opaque"));
            Assert.IsFalse(PortableRuntimeV2StageDR2CRules.IsNativeSubmissionExactContract(
                92, 44, 7, TextureWrapMode.Repeat, FilterMode.Point, false, "Opaque"));
            Assert.IsFalse(PortableRuntimeV2StageDR2CRules.IsNativeSubmissionExactContract(
                92, 44, 7, TextureWrapMode.Repeat, FilterMode.Point, true, "Alpha"));
        }

        [Test]
        public void MipChainKeyUsesFloorDimensionsForNpotSources()
        {
            string key = PortableRuntimeV2StageDR2CRules.BuildMipChainKey(62, 52, 6);
            StringAssert.Contains("2:15x13", key);
            StringAssert.Contains("5:1x1", key);
            Assert.AreEqual(6, key.Split(';').Length);
        }

        [Test]
        public void MipChainKeyUsesTheAuthoritativePhysicalMipCount()
        {
            string key = PortableRuntimeV2StageDR2CRules.BuildMipChainKey(92, 44, 7);
            Assert.AreEqual(7, key.Split(';').Length);
            StringAssert.DoesNotContain("7:", key);
        }

        [Test]
        public void AllMeasuredPowerOfTwoRectClassesPassFixedRectClassification()
        {
            int[,] classes =
            {
                { 16, 16, 5 }, { 16, 64, 7 }, { 32, 16, 6 },
                { 32, 32, 6 }, { 32, 64, 7 }, { 64, 8, 7 },
                { 64, 16, 7 }, { 64, 32, 7 }, { 64, 64, 7 },
                { 64, 128, 8 },
            };
            for (int i = 0; i < classes.GetLength(0); i++)
            {
                string detail;
                Assert.IsTrue(
                    PortableRuntimeV2StageDR2BFixedRectRules.IsFixedNormalizedRectExact(
                        classes[i, 0], classes[i, 1], classes[i, 2], out detail),
                    detail);
            }
        }

        [Test]
        public void ExactlyFiveMeasuredNpotRectClassesFailFixedRectClassification()
        {
            int[,] classes =
            {
                { 62, 52, 6 }, { 64, 96, 7 }, { 92, 43, 7 },
                { 92, 44, 7 }, { 92, 90, 7 },
            };
            int failures = 0;
            for (int i = 0; i < classes.GetLength(0); i++)
            {
                string detail;
                if (!PortableRuntimeV2StageDR2BFixedRectRules.IsFixedNormalizedRectExact(
                    classes[i, 0], classes[i, 1], classes[i, 2], out detail))
                    failures++;
            }
            Assert.AreEqual(5, failures);
        }

        [Test]
        public void NpotMismatchReportsTheHalfExtentBoundary()
        {
            PortableRuntimeV2StageDR2BFixedRectMismatch mismatch;
            Assert.IsTrue(PortableRuntimeV2StageDR2BFixedRectRules.TryFindAxisMismatch(96, 6, out mismatch));
            Assert.AreEqual(1.5, mismatch.FixedExtent, 0.000001);
            Assert.AreEqual(0, mismatch.SourceIndex);
            Assert.AreEqual(1, mismatch.CandidateIndex);
        }

        [Test]
        public void IncompatibleIdentityDistributionHasClosedBuckets()
        {
            Assert.AreEqual("0", PortableRuntimeV2StageDR2CRules.DistributionBucket(0));
            Assert.AreEqual("1", PortableRuntimeV2StageDR2CRules.DistributionBucket(1));
            Assert.AreEqual("2", PortableRuntimeV2StageDR2CRules.DistributionBucket(2));
            Assert.AreEqual("3", PortableRuntimeV2StageDR2CRules.DistributionBucket(3));
            Assert.AreEqual("4", PortableRuntimeV2StageDR2CRules.DistributionBucket(4));
            Assert.AreEqual("5+", PortableRuntimeV2StageDR2CRules.DistributionBucket(5));
            Assert.AreEqual("5+", PortableRuntimeV2StageDR2CRules.DistributionBucket(99));
        }

        [Test]
        public void PercentileUsesDeterministicCeilingSelection()
        {
            List<int> values = new List<int> { 4, 2, 3, 4, 2 };
            Assert.AreEqual(3, PortableRuntimeV2StageDR2CRules.Percentile(values, 0.5));
            Assert.AreEqual(4, PortableRuntimeV2StageDR2CRules.Percentile(values, 0.9));
            Assert.AreEqual(0, PortableRuntimeV2StageDR2CRules.Percentile(new List<int>(), 0.9));
        }

        [Test]
        public void CensusHashIsDeterministicForTheSameOrderedInput()
        {
            List<string> values = new List<string> { "A", "B", "C" };
            Assert.AreEqual(
                PortableRuntimeV2StageDR2CRules.HashStrings(values),
                PortableRuntimeV2StageDR2CRules.HashStrings(values));
        }

        [Test]
        public void CensusHashChangesWhenIdentityOrderChanges()
        {
            Assert.AreNotEqual(
                PortableRuntimeV2StageDR2CRules.HashStrings(new[] { "A", "B" }),
                PortableRuntimeV2StageDR2CRules.HashStrings(new[] { "B", "A" }));
        }

        [Test]
        public void ClimateSeasonKeyKeepsClimateAndSeasonExplicit()
        {
            Assert.AreEqual(
                "Temperate/Summer",
                PortableRuntimeV2StageDR2CRules.BuildClimateSeasonKey(ClimateBases.Temperate, "Summer"));
            Assert.AreNotEqual(
                PortableRuntimeV2StageDR2CRules.BuildClimateSeasonKey(ClimateBases.Temperate, "Summer"),
                PortableRuntimeV2StageDR2CRules.BuildClimateSeasonKey(ClimateBases.Temperate, "Winter"));
        }

        [Test]
        public void SeasonalUnionAndIntersectionEquationIsAuditable()
        {
            HashSet<string> summer = new HashSet<string> { "a", "b", "c" };
            HashSet<string> winter = new HashSet<string> { "b", "c", "d" };
            HashSet<string> union = new HashSet<string>(summer);
            union.UnionWith(winter);
            HashSet<string> intersection = new HashSet<string>(summer);
            intersection.IntersectWith(winter);
            Assert.AreEqual(4, union.Count);
            Assert.AreEqual(2, intersection.Count);
            Assert.AreEqual(summer.Count + winter.Count, union.Count + intersection.Count);
        }

        [Test]
        public void GlobalMipByteAccountingUsesFourRgbaBytesPerTexel()
        {
            long texels = 0;
            for (int mip = 0; mip < 6; mip++)
            {
                int width = PortableRuntimeV2StageDR2ARules.ExpectedMipDimension(62, mip);
                int height = PortableRuntimeV2StageDR2ARules.ExpectedMipDimension(52, mip);
                texels += (long)width * height;
            }
            Assert.AreEqual(4277L, texels);
            Assert.AreEqual(17108L, texels * 4L);
        }

        [Test]
        public void PerRmbNativeAccountingCountsDistinctIdentityKeysSeparatelyFromSubmissions()
        {
            HashSet<string> shared = new HashSet<string> { "88:0:0", "88:1:0" };
            List<string> submissions = new List<string> { "88:0:0", "88:1:0", "88:0:0", "88:1:0" };
            Assert.AreEqual(2, shared.Count);
            Assert.AreEqual(4, submissions.Count);
            Assert.AreNotEqual(shared.Count, submissions.Count);
        }

        [Test]
        public void H1PlanCarriesSubmissionAndTextureMemoryAsSeparateFields()
        {
            PortableRuntimeV2StageDR2CH1RmbPlan plan = new PortableRuntimeV2StageDR2CH1RmbPlan
            {
                AtlasPageSubmissions = 3,
                NativeNpotSubmissions = 1,
                TotalH1Submissions = 4,
                NativeSubmissionRgba32Bytes = 17108,
                CurrentSeasonTextureMemoryBytes = 819164,
            };
            Assert.AreEqual(4, plan.TotalH1Submissions);
            Assert.AreNotEqual(plan.NativeSubmissionRgba32Bytes, plan.CurrentSeasonTextureMemoryBytes);
        }

        [Test]
        public void H1OwnershipFieldsRequireExactlyOneOwnerPerCandidateBucket()
        {
            PortableRuntimeV2StageDR2CH1RmbPlan plan = new PortableRuntimeV2StageDR2CH1RmbPlan
            {
                OriginalStockCandidateBucketCount = 169,
                OwnedCandidateBucketCount = 169,
                UnownedCandidateBucketCount = 0,
                AmbiguousCandidateBucketCount = 0,
                OwnershipExact = true,
            };
            Assert.IsTrue(plan.OwnershipExact);
            Assert.AreEqual(plan.OriginalStockCandidateBucketCount, plan.OwnedCandidateBucketCount);
            Assert.AreEqual(0, plan.UnownedCandidateBucketCount + plan.AmbiguousCandidateBucketCount);
        }

        [Test]
        public void GlobalResultByteBreakdownIsAdditive()
        {
            PortableRuntimeV2StageDR2CResult result = new PortableRuntimeV2StageDR2CResult
            {
                UnionCompatibleSourceMipBytes = 100,
                UnionNativeNpotMipBytes = 20,
                UnionSourceMipBytes = 120,
            };
            Assert.AreEqual(
                result.UnionSourceMipBytes,
                result.UnionCompatibleSourceMipBytes + result.UnionNativeNpotMipBytes);
        }

        [Test]
        public void NativeProofShaderUsesRawUvExplicitLodAndHardwareRepeat()
        {
            string path = Path.Combine(Application.dataPath, "Shaders/PortableRuntimeV2StageDR2CNativeProof.shader");
            string shader = File.ReadAllText(path);
            StringAssert.Contains("float2 rawUV", shader);
            StringAssert.Contains("tex2Dlod", shader);
            StringAssert.Contains("tex2D(_CandidateTex, rawUV)", shader);
            StringAssert.Contains("#pragma only_renderers d3d11 gles3", shader);
            StringAssert.DoesNotContain("floor(rawUV)", shader);
        }

        [Test]
        public void NativeProofShaderIsHiddenAndProofOnly()
        {
            string path = Path.Combine(Application.dataPath, "Shaders/PortableRuntimeV2StageDR2CNativeProof.shader");
            string shader = File.ReadAllText(path);
            StringAssert.StartsWith("Shader \"Hidden/PortableRuntimeV2/StageDR2CNativeProof\"", shader);
            StringAssert.DoesNotContain("PortableRuntimeV2/OpaqueAtlas", shader);
        }

        [Test]
        public void NativeProofCopiesEveryAuthoritativeMipWithoutRegeneration()
        {
            string path = Path.Combine(Application.dataPath, "Editor/PortableRuntimeV2/PortableRuntimeV2StageDR2CNativeProof.cs");
            string source = File.ReadAllText(path);
            StringAssert.Contains("SetPixels32(authoritative.GetPixels32(mip), mip)", source);
            StringAssert.Contains("Apply(false, false)", source);
            StringAssert.Contains("source.SourceMipCount", source);
        }

        [Test]
        public void NativeProofEnumeratesAllFiveRejectedIdentities()
        {
            string path = Path.Combine(Application.dataPath, "Editor/PortableRuntimeV2/PortableRuntimeV2StageDR2CNativeProof.cs");
            string source = File.ReadAllText(path);
            string[] identities = { "88:0:0", "121:1:0", "88:3:0", "88:1:0", "88:2:0" };
            for (int i = 0; i < identities.Length; i++)
                StringAssert.Contains("\"" + identities[i] + "\"", source);
        }

        [Test]
        public void NativeProofRetainsTheFixedRectRegressionGate()
        {
            string path = Path.Combine(Application.dataPath, "Editor/PortableRuntimeV2/PortableRuntimeV2StageDR2CNativeProof.cs");
            string source = File.ReadAllText(path);
            StringAssert.Contains("PortableRuntimeV2StageDR2BRasterProof.RunCanonicalProof()", source);
            StringAssert.Contains("FixedRectRegressionPass", source);
        }

        [Test]
        public void FixedRectRasterRegressionStillFailsForTheFiveControls()
        {
            PortableRuntimeV2StageDR2BRasterProofResult result =
                PortableRuntimeV2StageDR2BRasterProof.RunCanonicalProof();
            Assert.IsTrue(result.Executed);
            Assert.AreEqual(5, result.IdentitiesWithRasterMismatch);
            Assert.Greater(result.DifferentPixels, 0L);
            Assert.AreEqual(0L, result.ControlDifferentPixels);
        }

        [Test]
        public void EditorContractTestsRemainOutsidePlayMode()
        {
            Assert.IsFalse(Application.isPlaying);
        }


[Test]
        public void NativeNpotOutcomePrecedesRepeatMipPendingOnlyWhenItsContractIsProven()
        {
            bool nativeContract = PortableRuntimeV2StageDR2CRules.IsNativeSubmissionExactContract(
                92, 44, 7, TextureWrapMode.Repeat, FilterMode.Point, true, "Opaque");
            bool fullNpotSupport = PortableRuntimeV2StageDR2CRules.IsNpotCapabilitySufficient("Full");
            PortableRuntimeV2StageDR1CoverageState repeatPending =
                PortableRuntimeV2StageDR1CoverageState.FullyPotentialV2_IfRepeatProven;

            Assert.IsTrue(nativeContract);
            Assert.AreEqual(
                "NATIVE_NPOT_CONTRACT_CANDIDATE",
                PortableRuntimeV2StageDR2CRules.ClassifyIdentityOutcome(
                    repeatPending, false, nativeContract, fullNpotSupport));
            Assert.AreEqual(
                "STOCK_RETAINED_REPEAT_MIP_PROOF_PENDING",
                PortableRuntimeV2StageDR2CRules.ClassifyIdentityOutcome(
                    repeatPending, false, false, fullNpotSupport));
            Assert.AreEqual(
                "STOCK_RETAINED_REPEAT_MIP_PROOF_PENDING",
                PortableRuntimeV2StageDR2CRules.ClassifyIdentityOutcome(
                    repeatPending, false, nativeContract, false));
            Assert.AreEqual(
                "STOCK_RETAINED_REPEAT_MIP_PROOF_PENDING",
                PortableRuntimeV2StageDR2CRules.ClassifyIdentityOutcome(
                    repeatPending, true, nativeContract, fullNpotSupport));
        }
}

    public class PortableRuntimeV2StageDR2CPersistenceTests
    {
        [SetUp]
        public void SetUp()
        {
            PortableRuntimeV2StageDR2CGlobalCensus.ClearLastResultForTests();
        }

        [TearDown]
        public void TearDown()
        {
            PortableRuntimeV2StageDR2CGlobalCensus.ClearLastResultForTests();
        }

        [Test]
        public void SuccessfulD2CResultPersistsAndRestoresAfterStaticClear()
        {
            PortableRuntimeV2StageDR2CResult original = BuildFixture();
            string error;
            Assert.IsTrue(
                PortableRuntimeV2StageDR2CGlobalCensus.PersistLastResultForTests(original, out error),
                error);
            PortableRuntimeV2StageDR2CGlobalCensus.ClearStaticLastResultForTests();

            PortableRuntimeV2StageDR2CResult restored =
                PortableRuntimeV2StageDR2CGlobalCensus.LastResult;
            Assert.IsNotNull(restored);
            Assert.AreEqual(JsonUtility.ToJson(original), JsonUtility.ToJson(restored));
            Assert.AreEqual(original.H1Seasons.Count, restored.H1Seasons.Count);
            Assert.AreEqual(original.Identities.Count, restored.Identities.Count);
        }

        [Test]
        public void LocationBlockPlacementCountsRoundTripPerLocation()
        {
            PortableRuntimeV2StageDR2CResult original = BuildFixture();
            original.ExteriorLocationCount = 2;
            original.ExteriorBlockPlacementCount = 7;
            original.Locations.Add(new PortableRuntimeV2StageDR2CLocationUse
            {
                LocationKey = "fixture-region:0:fixture-one",
                BlockNames = new List<string> { "SMALL.RMB" },
                BlockPlacements = new List<PortableRuntimeV2StageDR2CBlockPlacementUse>
                { new PortableRuntimeV2StageDR2CBlockPlacementUse { BlockName = "SMALL.RMB", PlacementCount = 2 } },
            });
            original.Locations.Add(new PortableRuntimeV2StageDR2CLocationUse
            {
                LocationKey = "fixture-region:1:fixture-two",
                BlockNames = new List<string> { "SMALL.RMB" },
                BlockPlacements = new List<PortableRuntimeV2StageDR2CBlockPlacementUse>
                { new PortableRuntimeV2StageDR2CBlockPlacementUse { BlockName = "SMALL.RMB", PlacementCount = 5 } },
            });

            string error;
            Assert.IsTrue(
                PortableRuntimeV2StageDR2CGlobalCensus.PersistLastResultForTests(original, out error),
                error);
            PortableRuntimeV2StageDR2CGlobalCensus.ClearStaticLastResultForTests();
            PortableRuntimeV2StageDR2CResult restored = PortableRuntimeV2StageDR2CGlobalCensus.LastResult;
            Assert.IsNotNull(restored);
            Assert.AreEqual(2L, restored.Locations[0].BlockPlacements[0].PlacementCount);
            Assert.AreEqual(5L, restored.Locations[1].BlockPlacements[0].PlacementCount);
        }

        [Test]
        public void DuplicateLocationBlockPlacementRowsFailPersistence()
        {
            PortableRuntimeV2StageDR2CResult invalid = BuildFixture();
            invalid.ExteriorLocationCount = 1;
            invalid.ExteriorBlockPlacementCount = 3;
            invalid.Locations.Add(new PortableRuntimeV2StageDR2CLocationUse
            {
                LocationKey = "fixture-region:0:fixture-one",
                BlockNames = new List<string> { "SMALL.RMB" },
                BlockPlacements = new List<PortableRuntimeV2StageDR2CBlockPlacementUse>
                {
                    new PortableRuntimeV2StageDR2CBlockPlacementUse { BlockName = "SMALL.RMB", PlacementCount = 2 },
                    new PortableRuntimeV2StageDR2CBlockPlacementUse { BlockName = "SMALL.RMB", PlacementCount = 1 },
                },
            });

            string error;
            Assert.IsFalse(
                PortableRuntimeV2StageDR2CGlobalCensus.PersistLastResultForTests(invalid, out error));
            StringAssert.Contains("duplicated", error);
        }

        [Test]
        public void MissingPersistedResultFailsClosed()
        {
            PortableRuntimeV2StageDR2CGlobalCensus.ClearStaticLastResultForTests();
            Assert.IsNull(PortableRuntimeV2StageDR2CGlobalCensus.LastResult);
        }

        [Test]
        public void CorruptPersistedResultFailsClosed()
        {
            PortableRuntimeV2StageDR2CGlobalCensus.SetPersistedLastResultForTests("not-json");
            PortableRuntimeV2StageDR2CGlobalCensus.ClearStaticLastResultForTests();
            Assert.IsNull(PortableRuntimeV2StageDR2CGlobalCensus.LastResult);
        }

        [Test]
        public void WrongVersionPersistedResultFailsClosed()
        {
            string envelope = PortableRuntimeV2StageDR2CGlobalCensus.SerializePersistedResultForTests(
                BuildFixture(),
                999);
            PortableRuntimeV2StageDR2CGlobalCensus.SetPersistedLastResultForTests(envelope);
            PortableRuntimeV2StageDR2CGlobalCensus.ClearStaticLastResultForTests();
            Assert.IsNull(PortableRuntimeV2StageDR2CGlobalCensus.LastResult);
        }

        [Test]
        public void IncompletePersistedResultFailsClosed()
        {
            string envelope = PortableRuntimeV2StageDR2CGlobalCensus.SerializePersistedResultForTests(
                new PortableRuntimeV2StageDR2CResult(),
                PortableRuntimeV2StageDR2CGlobalCensus.LastResultPersistenceVersionForTests);
            PortableRuntimeV2StageDR2CGlobalCensus.SetPersistedLastResultForTests(envelope);
            PortableRuntimeV2StageDR2CGlobalCensus.ClearStaticLastResultForTests();
            Assert.IsNull(PortableRuntimeV2StageDR2CGlobalCensus.LastResult);
        }

        [Test]
        public void InconsistentPersistedResultFailsClosed()
        {
            PortableRuntimeV2StageDR2CResult inconsistent = BuildFixture();
            inconsistent.UnionEffectiveIdentityCount = 2;
            string envelope = PortableRuntimeV2StageDR2CGlobalCensus.SerializePersistedResultForTests(
                inconsistent,
                PortableRuntimeV2StageDR2CGlobalCensus.LastResultPersistenceVersionForTests);
            PortableRuntimeV2StageDR2CGlobalCensus.SetPersistedLastResultForTests(envelope);
            PortableRuntimeV2StageDR2CGlobalCensus.ClearStaticLastResultForTests();
            Assert.IsNull(PortableRuntimeV2StageDR2CGlobalCensus.LastResult);
        }

        [Test]
        public void ResetClearsStaticAndPersistedResult()
        {
            string error;
            Assert.IsTrue(
                PortableRuntimeV2StageDR2CGlobalCensus.PersistLastResultForTests(BuildFixture(), out error),
                error);
            Assert.IsNotNull(PortableRuntimeV2StageDR2CGlobalCensus.LastResult);
            PortableRuntimeV2StageDR2CGlobalCensus.ClearLastResultForTests();
            Assert.IsNull(PortableRuntimeV2StageDR2CGlobalCensus.LastResult);
            PortableRuntimeV2StageDR2CGlobalCensus.ClearStaticLastResultForTests();
            Assert.IsNull(PortableRuntimeV2StageDR2CGlobalCensus.LastResult);
        }

        [Test]
        public void D6CPrerequisiteLookupCanReadRestoredH1Classification()
        {
            string error;
            Assert.IsTrue(
                PortableRuntimeV2StageDR2CGlobalCensus.PersistLastResultForTests(BuildFixture(), out error),
                error);
            PortableRuntimeV2StageDR2CGlobalCensus.ClearStaticLastResultForTests();

            PortableRuntimeV2StageDR2CResult restored =
                PortableRuntimeV2StageDR2CGlobalCensus.LastResult;
            Assert.IsTrue(restored.EnumerationComplete);
            Assert.IsTrue(restored.EffectiveIdentityClosureComplete);
            Assert.AreEqual(2, restored.H1Seasons.Count);
            for (int i = 0; i < restored.H1Seasons.Count; i++)
            {
                Assert.AreEqual(64, restored.H1Seasons[i].Rmbs.Count);
                Assert.AreEqual(30, restored.H1Seasons[i].FullRmbs.Count);
            }
        }

        [Test]
        public void PersistencePathContainsNoGraphicsOrStockMutationOperations()
        {
            string path = Path.Combine(
                Application.dataPath,
                "Editor/PortableRuntimeV2/PortableRuntimeV2StageDR2CGlobalCensus.cs");
            string source = File.ReadAllText(path);
            int start = source.IndexOf("private static bool TryPersistLastResult", StringComparison.Ordinal);
            int end = source.IndexOf("private static bool TryValidatePersistedResult", start, StringComparison.Ordinal);
            Assert.GreaterOrEqual(start, 0);
            Assert.Greater(end, start);
            string persistenceSource = source.Substring(start, end - start);
            StringAssert.DoesNotContain("GameObject", persistenceSource);
            StringAssert.DoesNotContain("new Mesh", persistenceSource);
            StringAssert.DoesNotContain("new Material", persistenceSource);
            StringAssert.DoesNotContain("Renderer", persistenceSource);
            StringAssert.DoesNotContain("ContentReader", persistenceSource);
        }

        private static PortableRuntimeV2StageDR2CResult BuildFixture()
        {
            PortableRuntimeV2StageDR2CResult result = new PortableRuntimeV2StageDR2CResult
            {
                CensusLabel = "D-R2C persistence fixture",
                EnumerationMethod = "deterministic fixture",
                EnumerationComplete = true,
                ClimateClosureComplete = true,
                EffectiveIdentityClosureComplete = true,
                FixedRectClassificationComplete = true,
                FailureReason = string.Empty,
                SummerEffectiveIdentityCount = 1,
                WinterEffectiveIdentityCount = 1,
                UnionEffectiveIdentityCount = 1,
                IntersectionEffectiveIdentityCount = 1,
                DecodedEffectiveIdentityCount = 1,
                FailedEffectiveIdentityCount = 0,
                CensusIdentityHash = "fixture-hash",
            };
            result.Identities.Add(new PortableRuntimeV2StageDR2CIdentity
            {
                Key = "fixture-identity",
                ResourceKey = "fixture-resource",
                ClimateSeasonUses = new List<string> { "Temperate/Summer", "Temperate/Winter" },
                Mips = new List<PortableRuntimeV2StageDR2CIdentityMip>(),
            });

            string[] seasons = { "Summer", "Winter" };
            for (int s = 0; s < seasons.Length; s++)
            {
                PortableRuntimeV2StageDR2CH1SeasonPlan season =
                    new PortableRuntimeV2StageDR2CH1SeasonPlan
                    {
                        Season = seasons[s],
                        Climate = "Temperate",
                        FullRmbCount = 30,
                        AllRmbCount = 64,
                        OwnershipExact = true,
                    };
                for (int i = 0; i < 64; i++)
                {
                    PortableRuntimeV2StageDR2CH1RmbPlan plan =
                        new PortableRuntimeV2StageDR2CH1RmbPlan
                        {
                            Season = seasons[s],
                            BlockName = "FIXTURE" + i.ToString("00") + ".RMB",
                            LayoutX = i % 8,
                            LayoutY = i / 8,
                            Coverage = i < 30
                                ? PortableRuntimeV2StageDR1RendererCoverage.FullyCoverable
                                : PortableRuntimeV2StageDR1RendererCoverage.PartiallyCoverable,
                        };
                    season.Rmbs.Add(plan);
                    if (i < 30)
                        season.FullRmbs.Add(plan);
                }
                result.H1Seasons.Add(season);
            }
            return result;
        }
    }
}
#endif
