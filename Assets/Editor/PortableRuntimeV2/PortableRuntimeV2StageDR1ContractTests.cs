#if UNITY_EDITOR
using System.Collections.Generic;
using DaggerfallWorkshop;
using NUnit.Framework;
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2.Editor
{
    public class PortableRuntimeV2StageDR1ContractTests
    {
        [Test]
        public void StableModelAndPropVisualUnitIdentitiesAreDistinct()
        {
            string modelObject = PortableRuntimeV2StageDR1Rules.BuildSourceObjectId(
                "Daggerfall/Daggerfall/map1291010263/block(1,2)/TEST.RMB",
                PortableRuntimeV2StageDR1SourceClass.RmbSubrecordExteriorModel,
                PortableRuntimeV2StageDR1SourceClass.RmbSubrecordExteriorModel,
                3,
                4,
                123);
            string propObject = PortableRuntimeV2StageDR1Rules.BuildSourceObjectId(
                "Daggerfall/Daggerfall/map1291010263/block(1,2)/TEST.RMB",
                PortableRuntimeV2StageDR1SourceClass.RmbMisc3dProp,
                PortableRuntimeV2StageDR1SourceClass.RmbMisc3dProp,
                -1,
                4,
                123);

            string modelUnit = PortableRuntimeV2StageDR1Rules.BuildVisualUnitId(
                modelObject,
                PortableRuntimeV2StageDR1SourceClass.RmbSubrecordExteriorModel,
                PortableRuntimeV2StageDR1SourceClass.RmbSubrecordExteriorModel,
                0,
                85,
                6,
                0);
            string sameModelUnit = PortableRuntimeV2StageDR1Rules.BuildVisualUnitId(
                modelObject,
                PortableRuntimeV2StageDR1SourceClass.RmbSubrecordExteriorModel,
                PortableRuntimeV2StageDR1SourceClass.RmbSubrecordExteriorModel,
                0,
                85,
                6,
                0);
            string propUnit = PortableRuntimeV2StageDR1Rules.BuildVisualUnitId(
                propObject,
                PortableRuntimeV2StageDR1SourceClass.RmbMisc3dProp,
                PortableRuntimeV2StageDR1SourceClass.RmbMisc3dProp,
                0,
                85,
                6,
                0);

            Assert.AreEqual(modelUnit, sameModelUnit);
            Assert.AreNotEqual(modelObject, propObject);
            Assert.AreNotEqual(modelUnit, propUnit);
            Assert.IsTrue(modelUnit.Contains("original=RmbSubrecordExteriorModel"));
            Assert.IsTrue(propUnit.Contains("original=RmbMisc3dProp"));
        }

        [Test]
        public void VisualUnitIdentityDoesNotUseRuntimeObjectIdentityOrEnumerationOrder()
        {
            string first = PortableRuntimeV2StageDR1Rules.BuildVisualUnitId(
                "rmb|original=RmbSubrecordExteriorModel|class=RmbSubrecordExteriorModel|subrecord=0|object=0|model=00000001",
                PortableRuntimeV2StageDR1SourceClass.RmbSubrecordExteriorModel,
                PortableRuntimeV2StageDR1SourceClass.RmbSubrecordExteriorModel,
                2,
                1,
                2,
                0);
            string second = PortableRuntimeV2StageDR1Rules.BuildVisualUnitId(
                "rmb|original=RmbSubrecordExteriorModel|class=RmbSubrecordExteriorModel|subrecord=0|object=0|model=00000001",
                PortableRuntimeV2StageDR1SourceClass.RmbSubrecordExteriorModel,
                PortableRuntimeV2StageDR1SourceClass.RmbSubrecordExteriorModel,
                2,
                1,
                2,
                0);
            List<string> ordered = new List<string> { second, first };
            ordered.Sort(System.StringComparer.Ordinal);
            Assert.AreEqual(first, second);
            Assert.AreEqual(first, ordered[0]);
            Assert.AreEqual(second, ordered[1]);
        }

        [Test]
        public void VisualUnitIdentityIncludesCanonicalMaterialAndFrame()
        {
            string archiveRecord = PortableRuntimeV2StageDR1Rules.BuildVisualUnitId(
                "object",
                PortableRuntimeV2StageDR1SourceClass.RmbSubrecordExteriorModel,
                PortableRuntimeV2StageDR1SourceClass.RmbSubrecordExteriorModel,
                0,
                85,
                6,
                0);
            string differentRecord = PortableRuntimeV2StageDR1Rules.BuildVisualUnitId(
                "object",
                PortableRuntimeV2StageDR1SourceClass.RmbSubrecordExteriorModel,
                PortableRuntimeV2StageDR1SourceClass.RmbSubrecordExteriorModel,
                0,
                85,
                7,
                0);
            string differentFrame = PortableRuntimeV2StageDR1Rules.BuildVisualUnitId(
                "object",
                PortableRuntimeV2StageDR1SourceClass.RmbSubrecordExteriorModel,
                PortableRuntimeV2StageDR1SourceClass.RmbSubrecordExteriorModel,
                0,
                85,
                6,
                1);

            Assert.AreNotEqual(archiveRecord, differentRecord);
            Assert.AreNotEqual(archiveRecord, differentFrame);
        }

        [Test]
        public void PlaneFanTriangleAccountingIsExact()
        {
            Assert.AreEqual(0, PortableRuntimeV2StageDR1Rules.CountPlaneTriangles(0));
            Assert.AreEqual(0, PortableRuntimeV2StageDR1Rules.CountPlaneTriangles(2));
            Assert.AreEqual(1, PortableRuntimeV2StageDR1Rules.CountPlaneTriangles(3));
            Assert.AreEqual(2, PortableRuntimeV2StageDR1Rules.CountPlaneTriangles(4));
            Assert.AreEqual(5, PortableRuntimeV2StageDR1Rules.CountPlaneTriangles(7));
        }

        [Test]
        public void DoorDesignationMatchesMeshReaderArchiveRules()
        {
            Assert.IsTrue(PortableRuntimeV2StageDR1Rules.IsDoorDesignatedSubmesh(74, 0));
            Assert.IsTrue(PortableRuntimeV2StageDR1Rules.IsDoorDesignatedSubmesh(174, 0));
            Assert.IsTrue(PortableRuntimeV2StageDR1Rules.IsDoorDesignatedSubmesh(56, 0));
            Assert.IsTrue(PortableRuntimeV2StageDR1Rules.IsDoorDesignatedSubmesh(95, 0));
            Assert.IsFalse(PortableRuntimeV2StageDR1Rules.IsDoorDesignatedSubmesh(331, 0));
            Assert.IsTrue(PortableRuntimeV2StageDR1Rules.IsDoorDesignatedSubmesh(331, 1));
            Assert.IsFalse(PortableRuntimeV2StageDR1Rules.IsDoorDesignatedSubmesh(156, 0));
            Assert.IsFalse(PortableRuntimeV2StageDR1Rules.IsDoorDesignatedSubmesh(85, 6));
        }

        [Test]
        public void StockMaterialKeyRoundTripsArchiveRecordFrameZero()
        {
            int key = PortableRuntimeV2StageDR1Rules.MakeStockMaterialKey(85, 6);
            int archive;
            int record;
            int frame;
            MaterialReader.ReverseTextureKey(key, out archive, out record, out frame);
            Assert.AreEqual(85, archive);
            Assert.AreEqual(6, record);
            Assert.AreEqual(0, frame);
        }

        [Test]
        public void MultipleSourceSubmeshesWithSameKeyMergeIntoOneStockBucket()
        {
            PortableRuntimeV2StageDR1SourceVisualUnit model = MakeUnit(
                "model", PortableRuntimeV2StageDR1SourceClass.RmbSubrecordExteriorModel, 85, 6,
                PortableRuntimeV2StageDR1PotentialVisualClass.PotentialV2_InRangeOpaque, 10);
            PortableRuntimeV2StageDR1SourceVisualUnit prop = MakeUnit(
                "prop", PortableRuntimeV2StageDR1SourceClass.RmbMisc3dProp, 85, 6,
                PortableRuntimeV2StageDR1PotentialVisualClass.PotentialV2_InRangeOpaque, 7);

            PortableRuntimeV2StageDR1CombinedMaterialBucket[] buckets = PortableRuntimeV2StageDR1Census.Analyzer.BuildBuckets(
                "rmb",
                new List<PortableRuntimeV2StageDR1SourceVisualUnit> { prop, model });

            Assert.AreEqual(1, buckets.Length);
            Assert.AreEqual(2, buckets[0].SourceSubmeshContributionCount);
            Assert.AreEqual(1, buckets[0].ModelContributionCount);
            Assert.AreEqual(1, buckets[0].PropContributionCount);
            Assert.AreEqual(17, buckets[0].TotalTriangles);
            Assert.AreEqual(85, buckets[0].TextureArchive);
            Assert.AreEqual(6, buckets[0].TextureRecord);
        }

        [Test]
        public void StockBucketsAreSortedAndFullCoverageRequiresEveryContribution()
        {
            PortableRuntimeV2StageDR1SourceVisualUnit lower = MakeUnit(
                "a-lower", PortableRuntimeV2StageDR1SourceClass.RmbSubrecordExteriorModel, 70, 1,
                PortableRuntimeV2StageDR1PotentialVisualClass.PotentialV2_InRangeOpaque, 2);
            PortableRuntimeV2StageDR1SourceVisualUnit upper = MakeUnit(
                "b-upper", PortableRuntimeV2StageDR1SourceClass.RmbMisc3dProp, 85, 1,
                PortableRuntimeV2StageDR1PotentialVisualClass.PotentialV2_InRangeOpaque, 3);

            PortableRuntimeV2StageDR1CombinedMaterialBucket[] buckets = PortableRuntimeV2StageDR1Census.Analyzer.BuildBuckets(
                "rmb",
                new List<PortableRuntimeV2StageDR1SourceVisualUnit> { upper, lower });

            Assert.AreEqual(2, buckets.Length);
            Assert.Less(buckets[0].StockMaterialKey, buckets[1].StockMaterialKey);
            Assert.AreEqual(
                PortableRuntimeV2StageDR1CoverageState.FullyPotentialV2_InRange,
                buckets[0].GetCoverage(PortableRuntimeV2StageDR1Policy.Policy1_InRangeVisuals));
            Assert.IsTrue(PortableRuntimeV2StageDR1Rules.IsRemovableWithoutSourceSplit(
                buckets[0].GetCoverage(PortableRuntimeV2StageDR1Policy.Policy1_InRangeVisuals)));

            PortableRuntimeV2StageDR1SourceVisualUnit legacy = MakeUnit(
                "c-legacy", PortableRuntimeV2StageDR1SourceClass.RmbMisc3dProp, 70, 1,
                PortableRuntimeV2StageDR1PotentialVisualClass.LegacyVisual_SpecialMaterial, 4);
            PortableRuntimeV2StageDR1CombinedMaterialBucket[] mixed = PortableRuntimeV2StageDR1Census.Analyzer.BuildBuckets(
                "rmb",
                new List<PortableRuntimeV2StageDR1SourceVisualUnit> { lower, legacy });

            Assert.AreEqual(PortableRuntimeV2StageDR1CoverageState.MixedPotentialAndLegacy,
                mixed[0].GetCoverage(PortableRuntimeV2StageDR1Policy.Policy1_InRangeVisuals));
            Assert.IsFalse(PortableRuntimeV2StageDR1Rules.IsRemovableWithoutSourceSplit(
                mixed[0].GetCoverage(PortableRuntimeV2StageDR1Policy.Policy1_InRangeVisuals)));
        }

        [Test]
        public void MixedPotentialAndLegacyBucketIsNotRemovable()
        {
            PortableRuntimeV2StageDR1SourceVisualUnit potential = MakeUnit(
                "potential", PortableRuntimeV2StageDR1SourceClass.RmbSubrecordExteriorModel, 85, 6,
                PortableRuntimeV2StageDR1PotentialVisualClass.PotentialV2_InRangeOpaque, 10);
            PortableRuntimeV2StageDR1SourceVisualUnit legacy = MakeUnit(
                "legacy", PortableRuntimeV2StageDR1SourceClass.RmbMisc3dProp, 85, 6,
                PortableRuntimeV2StageDR1PotentialVisualClass.LegacyVisual_SpecialMaterial, 3);
            List<PortableRuntimeV2StageDR1SourceVisualUnit> contributions =
                new List<PortableRuntimeV2StageDR1SourceVisualUnit> { potential, legacy };

            PortableRuntimeV2StageDR1CoverageState state = PortableRuntimeV2StageDR1Rules.ClassifyBucket(
                contributions,
                PortableRuntimeV2StageDR1Policy.Policy1_InRangeVisuals);

            Assert.AreEqual(PortableRuntimeV2StageDR1CoverageState.MixedPotentialAndLegacy, state);
            Assert.IsFalse(PortableRuntimeV2StageDR1Rules.IsRemovableWithoutSourceSplit(state));
        }

        [Test]
        public void RepeatBucketIsConditionalOnlyUnderPolicyTwo()
        {
            PortableRuntimeV2StageDR1SourceVisualUnit repeat = MakeUnit(
                "repeat", PortableRuntimeV2StageDR1SourceClass.RmbSubrecordExteriorModel, 85, 6,
                PortableRuntimeV2StageDR1PotentialVisualClass.PotentialV2_RepeatOpaquePendingMipProof, 12);
            List<PortableRuntimeV2StageDR1SourceVisualUnit> contributions =
                new List<PortableRuntimeV2StageDR1SourceVisualUnit> { repeat };

            Assert.AreEqual(
                PortableRuntimeV2StageDR1CoverageState.FullyLegacy,
                PortableRuntimeV2StageDR1Rules.ClassifyBucket(contributions, PortableRuntimeV2StageDR1Policy.Policy1_InRangeVisuals));
            Assert.AreEqual(
                PortableRuntimeV2StageDR1CoverageState.FullyPotentialV2_IfRepeatProven,
                PortableRuntimeV2StageDR1Rules.ClassifyBucket(contributions, PortableRuntimeV2StageDR1Policy.Policy2_RepeatConditionallyProven));
        }

        [Test]
        public void DoorSemanticParentDoesNotAutomaticallyRejectVisualUnitUnderPolicyOne()
        {
            PortableRuntimeV2StageDR1SourceVisualUnit unit = MakeUnit(
                "door-parent", PortableRuntimeV2StageDR1SourceClass.RmbSubrecordExteriorModel, 85, 6,
                PortableRuntimeV2StageDR1PotentialVisualClass.PotentialV2_InRangeOpaque, 4);
            unit.ParentRecordHasDoorSemantics = true;
            unit.ModelDoorCount = 2;
            unit.DoorPlaneCount = 2;
            unit.ShellPlaneCount = 1;

            Assert.IsTrue(PortableRuntimeV2StageDR1Rules.IsPolicyPotential(
                PortableRuntimeV2StageDR1Policy.Policy1_InRangeVisuals,
                unit));
            Assert.IsFalse(PortableRuntimeV2StageDR1Rules.IsPolicyPotential(
                PortableRuntimeV2StageDR1Policy.Policy0_CurrentProvenLive,
                unit));
        }

        [Test]
        public void DoorAndShellPlaneAccountingRemainSeparate()
        {
            PortableRuntimeV2StageDR1SourceVisualUnit unit = MakeUnit(
                "door-shell", PortableRuntimeV2StageDR1SourceClass.RmbSubrecordExteriorModel, 74, 0,
                PortableRuntimeV2StageDR1PotentialVisualClass.PotentialV2_InRangeOpaque, 7);
            unit.SourcePlaneCount = 3;
            unit.DoorPlaneCount = 1;
            unit.ShellPlaneCount = 2;
            unit.DoorTriangleCount = 2;
            unit.ShellTriangleCount = 5;
            unit.ModelDoorCount = 1;
            unit.ParentRecordHasDoorSemantics = true;

            Assert.AreEqual(unit.SourceTriangleCount, unit.DoorTriangleCount + unit.ShellTriangleCount);
            Assert.AreEqual(unit.SourcePlaneCount, unit.DoorPlaneCount + unit.ShellPlaneCount);
            Assert.AreEqual(1, unit.ModelDoorCount);
            Assert.IsTrue(unit.ParentRecordHasDoorSemantics);
        }

        [Test]
        public void SpecialVisualSemanticsForceLegacyPotentialClass()
        {
            PortableRuntimeV2StageDR1SourceVisualUnit unit = MakeUnit(
                "special", PortableRuntimeV2StageDR1SourceClass.RmbSubrecordExteriorModel, 85, 6,
                PortableRuntimeV2StageDR1PotentialVisualClass.LegacyVisual_WindowEmissiveSpectral, 2);
            unit.Emissive = true;
            unit.SpecialMaterial = true;

            Assert.IsFalse(PortableRuntimeV2StageDR1Rules.IsPolicyPotential(
                PortableRuntimeV2StageDR1Policy.Policy1_InRangeVisuals,
                unit));
            Assert.AreEqual("Legacy", unit.SemanticAuthority);
            Assert.AreEqual("Legacy", unit.CollisionAuthority);
        }

        [Test]
        public void UnknownAndStandaloneVisualUnitsCannotBecomePolicyCandidates()
        {
            PortableRuntimeV2StageDR1SourceVisualUnit unknown = MakeUnit(
                "unknown", PortableRuntimeV2StageDR1SourceClass.RmbSubrecordExteriorModel, 85, 6,
                PortableRuntimeV2StageDR1PotentialVisualClass.LegacyVisual_Unknown, 1);
            PortableRuntimeV2StageDR1SourceVisualUnit standalone = MakeUnit(
                "standalone", PortableRuntimeV2StageDR1SourceClass.StandaloneSpecialOrReplacement, 85, 6,
                PortableRuntimeV2StageDR1PotentialVisualClass.LegacyVisual_CustomOrReplacementRisk, 1);
            standalone.CombinerEligibleContribution = false;

            Assert.IsFalse(PortableRuntimeV2StageDR1Rules.IsPolicyPotential(
                PortableRuntimeV2StageDR1Policy.Policy1_InRangeVisuals, unknown));
            Assert.IsFalse(PortableRuntimeV2StageDR1Rules.IsPolicyPotential(
                PortableRuntimeV2StageDR1Policy.Policy2_RepeatConditionallyProven, standalone));
            Assert.AreEqual(PortableRuntimeV2StageDR1SourceClass.StandaloneSpecialOrReplacement,
                standalone.SourceClass);
            Assert.IsFalse(standalone.CombinerEligibleContribution);
        }

        [Test]
        public void StandaloneClassIsExplicitAndCannotBeMistakenForCombinerInput()
        {
            string standalone = PortableRuntimeV2StageDR1Rules.BuildSourceObjectId(
                "rmb",
                PortableRuntimeV2StageDR1SourceClass.RmbSubrecordExteriorModel,
                PortableRuntimeV2StageDR1SourceClass.StandaloneSpecialOrReplacement,
                0,
                0,
                446);

            Assert.IsTrue(standalone.Contains("class=StandaloneSpecialOrReplacement"));
            Assert.IsTrue(standalone.Contains("original=RmbSubrecordExteriorModel"));
        }

        private static PortableRuntimeV2StageDR1SourceVisualUnit MakeUnit(
            string id,
            PortableRuntimeV2StageDR1SourceClass sourceClass,
            int archive,
            int record,
            PortableRuntimeV2StageDR1PotentialVisualClass visualClass,
            int triangles)
        {
            return new PortableRuntimeV2StageDR1SourceVisualUnit
            {
                VisualUnitId = id,
                SourceObjectId = id + "-object",
                SourceClass = sourceClass,
                OriginalSourceClass = sourceClass,
                TextureArchive = archive,
                TextureRecord = record,
                Frame = 0,
                StockMaterialKey = PortableRuntimeV2StageDR1Rules.MakeStockMaterialKey(archive, record),
                PotentialVisualClass = visualClass,
                SourceTriangleCount = triangles,
                ShellTriangleCount = triangles,
                SemanticAuthority = "Legacy",
                CollisionAuthority = "Legacy",
                UVsFinite = true,
                UVsInRange = true,
                OrdinaryOpaque = visualClass == PortableRuntimeV2StageDR1PotentialVisualClass.PotentialV2_InRangeOpaque ||
                    visualClass == PortableRuntimeV2StageDR1PotentialVisualClass.PotentialV2_RepeatOpaquePendingMipProof,
            };
        }
    }
}
#endif
