#if UNITY_EDITOR
using System;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

using DaggerfallWorkshop.PortableRuntimeV2.Editor;

namespace DaggerfallWorkshop.PortableRuntimeV2.Tests
{
    public sealed class PortableRuntimeV2StageDR6CLiveQualificationTests
    {
        [Test]
        public void DedicatedMenuIsValidationOnlyAndEditorScoped()
        {
            string source = ReadSource(
                "Assets/Editor/PortableRuntimeV2/PortableRuntimeV2StageDR6CLiveQualification.cs");
            Assert.AreEqual(
                "Portable Runtime V2/Stage D-R6C/Validate Current Daggerfall Partial34 Target",
                PortableRuntimeV2StageDR6CLiveQualification.MenuPath);
            StringAssert.Contains("[MenuItem(MenuPath)]", source);
            StringAssert.Contains("TryRunCurrent", source);
            StringAssert.Contains("#if UNITY_EDITOR", source.TrimStart());
            StringAssert.Contains("#endif", source);
            StringAssert.DoesNotContain("PortableRuntimeV2StageDR5BB1CompactQualification", source);
            StringAssert.DoesNotContain("PortableRuntimeV2StageDR5AEditorBridge.TryValidateCurrent", source);
            StringAssert.DoesNotContain("TryBuildCurrent", source);
            StringAssert.DoesNotContain("PrepareCurrent", source);
            StringAssert.DoesNotContain("TransferFull30", source);
        }

        [Test]
        public void EstablishedPlayModeIsSettledWhenWillChangeFlagIsTrue()
        {
            Assert.IsTrue(PortableRuntimeV2StageDR6CLiveQualification.IsSettledLivePlayModeForTests(
                true,
                false,
                false,
                false,
                true));
        }

        [Test]
        public void PlayModeOffIsRejectedEvenWhenWillChangeFlagIsTrue()
        {
            Assert.IsFalse(PortableRuntimeV2StageDR6CLiveQualification.IsSettledLivePlayModeForTests(
                false,
                false,
                false,
                false,
                true));
        }

        [Test]
        public void PausedPlayModeIsRejected()
        {
            Assert.IsFalse(PortableRuntimeV2StageDR6CLiveQualification.IsSettledLivePlayModeForTests(
                true,
                true,
                false,
                false,
                true));
        }

        [Test]
        public void CompilingPlayModeIsRejected()
        {
            Assert.IsFalse(PortableRuntimeV2StageDR6CLiveQualification.IsSettledLivePlayModeForTests(
                true,
                false,
                true,
                false,
                true));
        }

        [Test]
        public void UpdatingPlayModeIsRejected()
        {
            Assert.IsFalse(PortableRuntimeV2StageDR6CLiveQualification.IsSettledLivePlayModeForTests(
                true,
                false,
                false,
                true,
                true));
        }

        [Test]
        public void SettledPredicateNoLongerRejectsTheWillChangeFlag()
        {
            string source = ReadSource(
                "Assets/Editor/PortableRuntimeV2/PortableRuntimeV2StageDR6CLiveQualification.cs");
            StringAssert.DoesNotContain("!EditorApplication.isPlayingOrWillChangePlaymode", source);
            StringAssert.Contains("IsSettledLivePlayMode", source);
        }

        [Test]
        public void MissingCurrentSeasonManifestFailsClosed()
        {
            PortableRuntimeV2StageDR6CLivePreflightFacts facts = MakeValidPreflight();
            facts.CurrentSeasonManifestPresent = false;
            string error;
            Assert.IsFalse(PortableRuntimeV2StageDR6CLiveQualification.ValidatePreflightFactsForTests(
                facts,
                out error));
            StringAssert.Contains("current-season D-R3C live manifest", error);
        }

        [Test]
        public void WrongSeasonManifestFailsClosed()
        {
            PortableRuntimeV2StageDR6CLivePreflightFacts facts = MakeValidPreflight();
            facts.CurrentSeasonManifestMatches = false;
            string error;
            Assert.IsFalse(PortableRuntimeV2StageDR6CLiveQualification.ValidatePreflightFactsForTests(
                facts,
                out error));
            StringAssert.Contains("does not match", error);
        }

        [Test]
        public void ZeroContentRevisionFailsClosed()
        {
            PortableRuntimeV2StageDR6CLivePreflightFacts facts = MakeValidPreflight();
            facts.CurrentContentRevisionValid = false;
            string error;
            Assert.IsFalse(PortableRuntimeV2StageDR6CLiveQualification.ValidatePreflightFactsForTests(
                facts,
                out error));
            StringAssert.Contains("ExteriorVisualContentRevision", error);
        }

        [Test]
        public void InvalidTargetFailsClosed()
        {
            PortableRuntimeV2StageDR6CLivePreflightFacts facts = MakeValidPreflight();
            facts.NaturalDaggerfallTarget = false;
            string error;
            Assert.IsFalse(PortableRuntimeV2StageDR6CLiveQualification.ValidatePreflightFactsForTests(
                facts,
                out error));
            StringAssert.Contains("natural Daggerfall/Daggerfall", error);
        }

        [Test]
        public void WrongPartialCountFailsClosed()
        {
            PortableRuntimeV2StageDR6CLiveAggregate aggregate = MakeAcceptedAggregate();
            aggregate.PartialRmbCount = 33;
            string error;
            Assert.IsFalse(PortableRuntimeV2StageDR6CLiveQualification.ValidateAggregateForTests(
                aggregate,
                out error));
            StringAssert.Contains("34 RMBs", error);
        }

        [Test]
        public void MixedUnknownDuplicateAndMissingSlotsFailClosed()
        {
            PortableRuntimeV2StageDR6CLiveAggregate aggregate = MakeAcceptedAggregate();
            string error;

            aggregate.MixedSlotCount = 1;
            Assert.IsFalse(PortableRuntimeV2StageDR6CLiveQualification.ValidateAggregateForTests(
                aggregate,
                out error));

            aggregate = MakeAcceptedAggregate();
            aggregate.UnknownSlotCount = 1;
            Assert.IsFalse(PortableRuntimeV2StageDR6CLiveQualification.ValidateAggregateForTests(
                aggregate,
                out error));

            aggregate = MakeAcceptedAggregate();
            aggregate.DuplicateOwnershipSlotCount = 1;
            Assert.IsFalse(PortableRuntimeV2StageDR6CLiveQualification.ValidateAggregateForTests(
                aggregate,
                out error));

            aggregate = MakeAcceptedAggregate();
            aggregate.MissingSlotCount = 1;
            Assert.IsFalse(PortableRuntimeV2StageDR6CLiveQualification.ValidateAggregateForTests(
                aggregate,
                out error));
        }

        [Test]
        public void AcceptedPartialAggregateAndRepresentativeRowsPass()
        {
            PortableRuntimeV2StageDR6CLiveAggregate aggregate = MakeAcceptedAggregate();
            string error;
            Assert.IsTrue(PortableRuntimeV2StageDR6CLiveQualification.ValidateAggregateForTests(
                aggregate,
                out error),
                error);
            Assert.AreEqual(34, aggregate.PartialRmbCount);
            Assert.AreEqual(870, aggregate.CandidateSlotCount);
            Assert.AreEqual(153, aggregate.LegacySlotCount);
            Assert.AreEqual(1023, aggregate.TotalSlotCount);
            Assert.AreEqual(3758, aggregate.CandidateUnitCount);
            Assert.AreEqual(48272L, aggregate.CandidateTriangleCount);
            Assert.AreEqual(5478L, aggregate.LegacyTriangleCount);
        }

        [Test]
        public void RepresentativeRowsUseTheAcceptedKDRAAL00AndMARKAA00Values()
        {
            PortableRuntimeV2StageDR6CLiveAggregate aggregate = MakeAcceptedAggregate();
            PortableRuntimeV2StageDR6CLiveRmbResult kdra = aggregate.Rmbs[0];
            PortableRuntimeV2StageDR6CLiveRmbResult mark = aggregate.Rmbs[1];
            Assert.AreEqual(34, kdra.StockSlotCount);
            Assert.AreEqual(28, kdra.CandidateSlotCount);
            Assert.AreEqual(6, kdra.LegacySlotCount);
            Assert.AreEqual(1892L, kdra.ResolvedCandidateTriangleCount);
            Assert.AreEqual(144L, kdra.LegacyTriangleCount);
            Assert.AreEqual(41, mark.StockSlotCount);
            Assert.AreEqual(36, mark.CandidateSlotCount);
            Assert.AreEqual(5, mark.LegacySlotCount);
            Assert.AreEqual(1496L, mark.ResolvedCandidateTriangleCount);
            Assert.AreEqual(158L, mark.LegacyTriangleCount);
        }

        [Test]
        public void RepresentativeRowsUseExactCanonicalBlockAndLayoutIdentity()
        {
            PortableRuntimeV2StageDR6CLiveAggregate aggregate = MakeAcceptedAggregate();
            PortableRuntimeV2StageDR6CLiveRmbResult kdra;
            PortableRuntimeV2StageDR6CLiveRmbResult mark;
            string error;
            Assert.IsTrue(PortableRuntimeV2StageDR6CLiveQualification.TryFindRepresentativeRowsForTests(
                aggregate,
                out kdra,
                out mark,
                out error), error);
            Assert.AreSame(aggregate.Rmbs[0], kdra);
            Assert.AreSame(aggregate.Rmbs[1], mark);
            Assert.AreEqual("KDRAAL00.RMB", kdra.BlockName);
            Assert.AreEqual(6, kdra.LayoutX);
            Assert.AreEqual(5, kdra.LayoutY);
            Assert.AreEqual("MARKAA00.RMB", mark.BlockName);
            Assert.AreEqual(4, mark.LayoutX);
            Assert.AreEqual(4, mark.LayoutY);
        }

        [Test]
        public void RepresentativeRmbExtensionMatchesCanonicalProductionIdentity()
        {
            PortableRuntimeV2StageDR6CLiveAggregate aggregate = MakeAcceptedAggregate();
            Assert.AreEqual(
                PortableRuntimeV2StageDR3CLiveMapping.BuildRmbIdentity(6, 5, "KDRAAL00.RMB"),
                aggregate.Rmbs[0].RmbIdentity);
            Assert.AreEqual(
                PortableRuntimeV2StageDR3CLiveMapping.BuildRmbIdentity(4, 4, "MARKAA00.RMB"),
                aggregate.Rmbs[1].RmbIdentity);
        }

        [Test]
        public void ZeroRepresentativeMatchFailsClosed()
        {
            PortableRuntimeV2StageDR6CLiveAggregate aggregate = MakeAcceptedAggregate();
            aggregate.Rmbs[0].BlockName = "KDRAAL00";
            PortableRuntimeV2StageDR6CLiveRmbResult kdra;
            PortableRuntimeV2StageDR6CLiveRmbResult mark;
            string error;
            Assert.IsFalse(PortableRuntimeV2StageDR6CLiveQualification.TryFindRepresentativeRowsForTests(
                aggregate,
                out kdra,
                out mark,
                out error));
            StringAssert.Contains("zero rows", error);
        }

        [Test]
        public void MultipleRepresentativeMatchesFailClosed()
        {
            PortableRuntimeV2StageDR6CLiveAggregate aggregate = MakeAcceptedAggregate();
            aggregate.Rmbs.Add(new PortableRuntimeV2StageDR6CLiveRmbResult
            {
                RmbIdentity = aggregate.Rmbs[0].RmbIdentity,
                BlockName = aggregate.Rmbs[0].BlockName,
                LayoutX = aggregate.Rmbs[0].LayoutX,
                LayoutY = aggregate.Rmbs[0].LayoutY,
                Passed = true,
            });
            PortableRuntimeV2StageDR6CLiveRmbResult kdra;
            PortableRuntimeV2StageDR6CLiveRmbResult mark;
            string error;
            Assert.IsFalse(PortableRuntimeV2StageDR6CLiveQualification.TryFindRepresentativeRowsForTests(
                aggregate,
                out kdra,
                out mark,
                out error));
            StringAssert.Contains("multiple rows", error);
        }

        [Test]
        public void WrongRepresentativeLayoutDoesNotFalselyMatch()
        {
            PortableRuntimeV2StageDR6CLiveAggregate aggregate = MakeAcceptedAggregate();
            aggregate.Rmbs[0].LayoutY = 6;
            PortableRuntimeV2StageDR6CLiveRmbResult kdra;
            PortableRuntimeV2StageDR6CLiveRmbResult mark;
            string error;
            Assert.IsFalse(PortableRuntimeV2StageDR6CLiveQualification.TryFindRepresentativeRowsForTests(
                aggregate,
                out kdra,
                out mark,
                out error));
            StringAssert.Contains("zero rows", error);
        }

        [Test]
        public void RepresentativeCountersComeFromTheActualResolvedRows()
        {
            PortableRuntimeV2StageDR6CLiveAggregate aggregate = MakeAcceptedAggregate();
            PortableRuntimeV2StageDR6CLiveResult result = new PortableRuntimeV2StageDR6CLiveResult();
            string error;
            Assert.IsTrue(PortableRuntimeV2StageDR6CLiveQualification.ApplyRepresentativeRowsForTests(
                result,
                aggregate,
                out error), error);
            Assert.AreEqual(34, result.KDRAAL00StockSlotCount);
            Assert.AreEqual(28, result.KDRAAL00CandidateSlotCount);
            Assert.AreEqual(6, result.KDRAAL00LegacySlotCount);
            Assert.AreEqual(1892L, result.KDRAAL00CandidateTriangleCount);
            Assert.AreEqual(144L, result.KDRAAL00LegacyTriangleCount);
            Assert.AreEqual(41, result.MARKAA00StockSlotCount);
            Assert.AreEqual(36, result.MARKAA00CandidateSlotCount);
            Assert.AreEqual(5, result.MARKAA00LegacySlotCount);
            Assert.AreEqual(1496L, result.MARKAA00CandidateTriangleCount);
            Assert.AreEqual(158L, result.MARKAA00LegacyTriangleCount);

            aggregate.Rmbs[0].CandidateSlotCount = 7;
            result = new PortableRuntimeV2StageDR6CLiveResult();
            Assert.IsTrue(PortableRuntimeV2StageDR6CLiveQualification.ApplyRepresentativeRowsForTests(
                result,
                aggregate,
                out error), error);
            Assert.AreEqual(7, result.KDRAAL00CandidateSlotCount);
        }

        [Test]
        public void RepresentativeLegacySlotCountComesFromCanonicalResolvedRow()
        {
            PortableRuntimeV2StageDR6CLiveAggregate aggregate = MakeAcceptedAggregate();
            PortableRuntimeV2StageDR6CLiveResult result = new PortableRuntimeV2StageDR6CLiveResult();
            string error;
            Assert.IsTrue(PortableRuntimeV2StageDR6CLiveQualification.ApplyRepresentativeRowsForTests(
                result,
                aggregate,
                out error), error);
            Assert.AreEqual(6, result.KDRAAL00LegacySlotCount);
            Assert.AreEqual(5, result.MARKAA00LegacySlotCount);

            aggregate.Rmbs[1].SourceCandidateUnitCount += 100;
            aggregate.Rmbs[1].SourceCandidateTriangleCount += 1000L;
            result = new PortableRuntimeV2StageDR6CLiveResult();
            Assert.IsTrue(PortableRuntimeV2StageDR6CLiveQualification.ApplyRepresentativeRowsForTests(
                result,
                aggregate,
                out error), error);
            Assert.AreEqual(5, result.MARKAA00LegacySlotCount);
        }

        [Test]
        public void ActualRepresentativeCountChangeFailsReconciliation()
        {
            PortableRuntimeV2StageDR6CLiveAggregate aggregate = MakeAcceptedAggregate();
            aggregate.Rmbs[0].CandidateSlotCount = 7;
            string error;
            Assert.IsFalse(PortableRuntimeV2StageDR6CLiveQualification.ValidateAggregateForTests(
                aggregate,
                out error));
            StringAssert.Contains("accepted KDRAAL00/MARKAA00 values", error);
        }

        [Test]
        public void ActualCanonicalLegacySlotCountChangeFailsReconciliation()
        {
            PortableRuntimeV2StageDR6CLiveAggregate aggregate = MakeAcceptedAggregate();
            aggregate.Rmbs[1].LegacySlotCount = 6;
            string error;
            Assert.IsFalse(PortableRuntimeV2StageDR6CLiveQualification.ValidateAggregateForTests(
                aggregate,
                out error));
            StringAssert.Contains("accepted KDRAAL00/MARKAA00 values", error);
        }

        [Test]
        public void AggregateSuccessCannotMaskRepresentativeMismatch()
        {
            PortableRuntimeV2StageDR6CLiveAggregate aggregate = MakeAcceptedAggregate();
            aggregate.Rmbs[0].BlockName = "OTHER.RMB";
            string error;
            Assert.IsFalse(PortableRuntimeV2StageDR6CLiveQualification.ValidateAggregateForTests(
                aggregate,
                out error));
            StringAssert.Contains("zero rows", error);
        }

        [Test]
        public void BridgeUsesRealSharedStockBoundariesWithoutGraphicsCreation()
        {
            string source = ReadSource(
                "Assets/Editor/PortableRuntimeV2/PortableRuntimeV2StageDR6CLiveQualification.cs");
            StringAssert.Contains("PortableRuntimeV2StageDR6BStockResolver.TryResolve", source);
            StringAssert.Contains("PortableRuntimeV2StageDR3CLiveManifestStore.TryLoad", source);
            StringAssert.Contains("RunCanonicalDaggerfallCensusForLive", source);
            StringAssert.Contains("sharedMesh", source);
            StringAssert.Contains("sharedMaterials", source);
            StringAssert.DoesNotContain("new GameObject", source);
            StringAssert.DoesNotContain("new Mesh", source);
            StringAssert.DoesNotContain("new Material", source);
            StringAssert.DoesNotContain("new MeshRenderer", source);
            StringAssert.DoesNotContain("new MeshFilter", source);
            StringAssert.DoesNotContain("new MeshCollider", source);
            StringAssert.DoesNotContain("Graphics.", source);
            StringAssert.DoesNotContain("CommandBuffer", source);
            StringAssert.DoesNotContain("QueueDemand", source);
            StringAssert.DoesNotContain("Acquire", source);
            StringAssert.DoesNotContain("GetInstanceID", source);
            StringAssert.DoesNotContain(".mesh", source);
            StringAssert.DoesNotContain(".material", source);
            StringAssert.DoesNotContain(".materials", source);
        }

        [Test]
        public void BridgeHasExplicitNoAllocationAndNoMutationFlags()
        {
            string source = ReadSource(
                "Assets/Editor/PortableRuntimeV2/PortableRuntimeV2StageDR6CLiveQualification.cs");
            PortableRuntimeV2StageDR6CLiveResult result = new PortableRuntimeV2StageDR6CLiveResult();
            Assert.IsNotNull(typeof(PortableRuntimeV2StageDR6CLiveResult).GetField(
                "NoV2GraphicsAllocation", BindingFlags.Public | BindingFlags.Instance));
            Assert.IsNotNull(typeof(PortableRuntimeV2StageDR6CLiveResult).GetField(
                "NoStockMutation", BindingFlags.Public | BindingFlags.Instance));
            Assert.IsNotNull(typeof(PortableRuntimeV2StageDR6CLiveResult).GetField(
                "NoGameplayMutation", BindingFlags.Public | BindingFlags.Instance));
            Assert.IsNotNull(result.Rmbs);
            StringAssert.DoesNotContain("Renderer.enabled =", source);
            StringAssert.DoesNotContain("sharedMesh =", source);
            StringAssert.DoesNotContain("sharedMaterials =", source);
            StringAssert.DoesNotContain("Collider.enabled =", source);
            StringAssert.DoesNotContain("transform.position =", source);
            StringAssert.DoesNotContain("SetActive(", source);
            StringAssert.DoesNotContain("WorldTime =", source);
        }

        [Test]
        public void CompactResultIsBoundedAndDoesNotCarryTheFullFingerprint()
        {
            PortableRuntimeV2StageDR6CLiveResult result = new PortableRuntimeV2StageDR6CLiveResult();
            Assert.LessOrEqual(result.Rmbs.Count, 34);
            FieldInfo rows = typeof(PortableRuntimeV2StageDR6CLiveResult).GetField(
                "Rmbs",
                BindingFlags.Public | BindingFlags.Instance);
            Assert.IsNotNull(rows);
            StringAssert.DoesNotContain("PortableRuntimeV2StageDR4AStockFingerprint", ReadSource(
                "Assets/Editor/PortableRuntimeV2/PortableRuntimeV2StageDR6CLiveQualification.cs"));
        }

        private static PortableRuntimeV2StageDR6CLivePreflightFacts MakeValidPreflight()
        {
            return new PortableRuntimeV2StageDR6CLivePreflightFacts
            {
                PlayModeSettled = true,
                DaggerfallReady = true,
                NaturalDaggerfallTarget = true,
                Outside = true,
                OnePlayerAdvanced = true,
                AssetInjectionFalse = true,
                CurrentGenerationValid = true,
                CurrentVisibilityValid = true,
                CurrentContentRevisionValid = true,
                EffectiveSeasonValid = true,
                CurrentSeasonManifestPresent = true,
                CurrentSeasonManifestMatches = true,
                CanonicalRmbSetValid = true,
                FullPartialCountsValid = true,
                ZeroV2Ownership = true,
            };
        }

        private static PortableRuntimeV2StageDR6CLiveAggregate MakeAcceptedAggregate()
        {
            PortableRuntimeV2StageDR6CLiveAggregate aggregate =
                new PortableRuntimeV2StageDR6CLiveAggregate
                {
                    PartialRmbCount = 34,
                    CandidateSlotCount = 870,
                    LegacySlotCount = 153,
                    TotalSlotCount = 1023,
                    MixedSlotCount = 0,
                    UnknownSlotCount = 0,
                    DuplicateOwnershipSlotCount = 0,
                    MissingSlotCount = 0,
                    CandidateUnitCount = 3758,
                    CandidateTriangleCount = 48272L,
                    ResolvedCandidateTriangleCount = 48272L,
                    LegacyTriangleCount = 5478L,
                };
            aggregate.Rmbs.Add(new PortableRuntimeV2StageDR6CLiveRmbResult
            {
                RmbIdentity = PortableRuntimeV2StageDR3CLiveMapping.BuildRmbIdentity(6, 5, "KDRAAL00.RMB"),
                BlockName = "KDRAAL00.RMB",
                LayoutX = 6,
                LayoutY = 5,
                Passed = true,
                StockSlotCount = 34,
                CandidateSlotCount = 28,
                LegacySlotCount = 6,
                ResolvedCandidateTriangleCount = 1892L,
                SourceCandidateTriangleCount = 1892L,
                LegacyTriangleCount = 144L,
            });
            aggregate.Rmbs.Add(new PortableRuntimeV2StageDR6CLiveRmbResult
            {
                RmbIdentity = PortableRuntimeV2StageDR3CLiveMapping.BuildRmbIdentity(4, 4, "MARKAA00.RMB"),
                BlockName = "MARKAA00.RMB",
                LayoutX = 4,
                LayoutY = 4,
                Passed = true,
                StockSlotCount = 41,
                CandidateSlotCount = 36,
                LegacySlotCount = 5,
                ResolvedCandidateTriangleCount = 1496L,
                SourceCandidateTriangleCount = 1496L,
                LegacyTriangleCount = 158L,
            });
            for (int i = 2; i < 34; i++)
                aggregate.Rmbs.Add(new PortableRuntimeV2StageDR6CLiveRmbResult
                {
                    RmbIdentity = "synthetic/partial/" + i,
                    Passed = true,
                });
            return aggregate;
        }

        private static string ReadSource(string relativePath)
        {
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            return File.ReadAllText(Path.Combine(
                projectRoot,
                relativePath.Replace('/', Path.DirectorySeparatorChar)));
        }
    }
}
#endif
