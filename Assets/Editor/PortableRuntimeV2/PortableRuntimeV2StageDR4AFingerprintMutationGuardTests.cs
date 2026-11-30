#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using DaggerfallWorkshop;
using DaggerfallWorkshop.PortableRuntimeV2.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DaggerfallWorkshop.PortableRuntimeV2.Tests
{
    public sealed class PortableRuntimeV2StageDR4AFingerprintMutationGuardTests
    {
        private Scene fixtureScene;
        private string prefix;

        [SetUp]
        public void SetUp()
        {
            Assert.IsFalse(EditorApplication.isPlaying);
            prefix = "DR4C-MutationGuard-" + Guid.NewGuid().ToString("N") + "-";
            fixtureScene = EditorSceneManager.NewPreviewScene();
        }

        [TearDown]
        public void TearDown()
        {
            if (fixtureScene.IsValid())
                EditorSceneManager.ClosePreviewScene(fixtureScene);
        }

        [Test]
        public void IdenticalCapturesPassMutationGuard()
        {
            PortableRuntimeV2StageDR4AStockFingerprintMutationGuardResult result =
                Guard(MakeRecords(), MakeRecords());

            Assert.IsTrue(result.IsPass);
            Assert.AreEqual(0, result.ForbiddenDifferenceCount);
            Assert.AreEqual(0, result.IgnoredLegitimateDynamicDifferenceCount);
            Assert.AreEqual(0, result.RawDifference.DifferenceCount);
        }

        [Test]
        public void ClassifiedBillboardTransformOnlyChangeIsRawButIgnoredByGuard()
        {
            PortableRuntimeV2StageDR4AStockFingerprintRecord before = CapturedBillboard("billboard");
            PortableRuntimeV2StageDR4AStockFingerprintRecord after = before.Clone();
            after.TransformSignature += ";rotated";

            PortableRuntimeV2StageDR4AStockFingerprintCaptureDifference raw =
                PortableRuntimeV2StageDR4AStockFingerprint.CompareCaptures(
                    Snapshot(new[] { before }), Snapshot(new[] { after }));
            PortableRuntimeV2StageDR4AStockFingerprintMutationGuardResult result =
                PortableRuntimeV2StageDR4AStockFingerprint.CompareMutationGuard(
                    Snapshot(new[] { before }), Snapshot(new[] { after }));

            Assert.AreEqual(PortableRuntimeV2StageDR4AStockFingerprintRecordKind.DaggerfallBillboard,
                before.RecordKind);
            Assert.AreEqual(1, raw.ChangedFieldCount);
            Assert.AreEqual("TransformSignature", raw.ChangedRecords[0].Fields[0].FieldName);
            Assert.IsTrue(result.IsPass);
            Assert.AreEqual(0, result.ForbiddenDifferenceCount);
            Assert.AreEqual(1, result.IgnoredLegitimateDynamicDifferenceCount);
            Assert.AreEqual(1, result.IgnoredLegitimateDynamicChangedRecords.Count);
            Assert.AreEqual(1, result.RawDifference.DifferenceCount);
        }

        [Test]
        public void BillboardRendererStateChangeFailsGuard()
        {
            AssertForbiddenBillboardField(record => record.RendererState += ";changed", "RendererState");
        }

        [Test]
        public void BillboardMeshIdentityChangeFailsGuard()
        {
            AssertForbiddenBillboardField(record => record.MeshIdentity += ";changed", "MeshIdentity");
        }

        [Test]
        public void BillboardMaterialBindingIdentityChangeFailsGuard()
        {
            AssertForbiddenBillboardField(record => record.MaterialBindingIdentity += ";changed", "MaterialBindingIdentity");
        }

        [Test]
        public void BillboardColliderStateChangeFailsGuard()
        {
            AssertForbiddenBillboardField(record => record.ColliderState += ";changed", "ColliderState");
        }

        [Test]
        public void BillboardSemanticMarkersChangeFailsGuard()
        {
            AssertForbiddenBillboardField(record => record.SemanticMarkers += ";changed", "SemanticMarkers");
        }

        [Test]
        public void BillboardTransformAndMaterialChangeKeepsBothCategories()
        {
            PortableRuntimeV2StageDR4AStockFingerprintRecord before = CapturedBillboard("billboard");
            PortableRuntimeV2StageDR4AStockFingerprintRecord after = before.Clone();
            after.TransformSignature += ";rotated";
            after.MaterialBindingIdentity += ";changed";

            PortableRuntimeV2StageDR4AStockFingerprintMutationGuardResult result =
                Guard(new[] { before }, new[] { after });

            Assert.IsFalse(result.IsPass);
            Assert.AreEqual(1, result.ForbiddenDifferenceCount);
            Assert.AreEqual(1, result.ForbiddenChangedFieldCount);
            Assert.AreEqual("MaterialBindingIdentity", result.ForbiddenChangedRecords[0].Fields[0].FieldName);
            Assert.AreEqual(1, result.IgnoredLegitimateDynamicDifferenceCount);
            Assert.AreEqual("TransformSignature", result.IgnoredLegitimateDynamicChangedRecords[0].Fields[0].FieldName);
            Assert.AreEqual(2, result.RawDifference.ChangedFieldCount);
        }

        [Test]
        public void CombinedModelsTransformChangeFailsGuard()
        {
            AssertForbiddenUnknownTransform("CombinedModels/rmb/a");
        }

        [Test]
        public void OrdinaryRmbModelTransformChangeFailsGuard()
        {
            AssertForbiddenUnknownTransform("RMB/rmb/a/ordinary-model");
        }

        [Test]
        public void CityGateTransformChangeFailsGuard()
        {
            AssertForbiddenUnknownTransform("city-gate/a");
        }

        [Test]
        public void BulletinBoard41739TransformChangeFailsGuard()
        {
            AssertForbiddenUnknownTransform("DaggerfallMesh [ID=41739]");
        }

        [Test]
        public void AddedRecordFailsGuard()
        {
            List<PortableRuntimeV2StageDR4AStockFingerprintRecord> before = new List<PortableRuntimeV2StageDR4AStockFingerprintRecord>
            {
                MakeRecord("rmb/a"),
            };
            List<PortableRuntimeV2StageDR4AStockFingerprintRecord> after = CloneRecords(before);
            after.Add(MakeRecord("rmb/b"));

            PortableRuntimeV2StageDR4AStockFingerprintMutationGuardResult result = Guard(before, after);

            Assert.IsFalse(result.IsPass);
            Assert.AreEqual(1, result.ForbiddenDifferenceCount);
            Assert.AreEqual(1, result.ForbiddenAddedRecordCount);
            Assert.AreEqual(1, result.RawDifference.AddedRecordCount);
            Assert.AreEqual(0, result.IgnoredLegitimateDynamicDifferenceCount);
        }

        [Test]
        public void RemovedRecordFailsGuard()
        {
            List<PortableRuntimeV2StageDR4AStockFingerprintRecord> before = new List<PortableRuntimeV2StageDR4AStockFingerprintRecord>
            {
                MakeRecord("rmb/a"),
                MakeRecord("rmb/b"),
            };
            List<PortableRuntimeV2StageDR4AStockFingerprintRecord> after = new List<PortableRuntimeV2StageDR4AStockFingerprintRecord>
            {
                MakeRecord("rmb/a"),
            };

            PortableRuntimeV2StageDR4AStockFingerprintMutationGuardResult result = Guard(before, after);

            Assert.IsFalse(result.IsPass);
            Assert.AreEqual(1, result.ForbiddenDifferenceCount);
            Assert.AreEqual(1, result.ForbiddenRemovedRecordCount);
            Assert.AreEqual(1, result.RawDifference.RemovedRecordCount);
        }

        [Test]
        public void UnknownRecordTransformChangeFailsGuard()
        {
            AssertForbiddenUnknownTransform("arbitrary/Flats/transform");
        }

        [Test]
        public void MultipleLegitimateBillboardTransformsRemainIgnoredAndCounted()
        {
            PortableRuntimeV2StageDR4AStockFingerprintRecord firstBefore = CapturedBillboard("billboard-a");
            PortableRuntimeV2StageDR4AStockFingerprintRecord secondBefore = CapturedBillboard("billboard-b");
            PortableRuntimeV2StageDR4AStockFingerprintRecord firstAfter = firstBefore.Clone();
            PortableRuntimeV2StageDR4AStockFingerprintRecord secondAfter = secondBefore.Clone();
            firstAfter.TransformSignature += ";rotated-a";
            secondAfter.TransformSignature += ";rotated-b";

            PortableRuntimeV2StageDR4AStockFingerprintMutationGuardResult result = Guard(
                new[] { firstBefore, secondBefore },
                new[] { firstAfter, secondAfter });

            Assert.IsTrue(result.IsPass);
            Assert.AreEqual(0, result.ForbiddenDifferenceCount);
            Assert.AreEqual(2, result.IgnoredLegitimateDynamicDifferenceCount);
            Assert.AreEqual(2, result.IgnoredLegitimateDynamicRecordCount);
            Assert.AreEqual(2, result.RawDifference.ChangedFieldCount);
        }

        [Test]
        public void LegitimateBillboardDynamicsAndForbiddenChangeRetainBothCategories()
        {
            PortableRuntimeV2StageDR4AStockFingerprintRecord billboardBefore = CapturedBillboard("billboard");
            PortableRuntimeV2StageDR4AStockFingerprintRecord ordinaryBefore = MakeRecord("ordinary");
            PortableRuntimeV2StageDR4AStockFingerprintRecord billboardAfter = billboardBefore.Clone();
            PortableRuntimeV2StageDR4AStockFingerprintRecord ordinaryAfter = ordinaryBefore.Clone();
            billboardAfter.TransformSignature += ";rotated";
            ordinaryAfter.RendererState += ";changed";

            PortableRuntimeV2StageDR4AStockFingerprintMutationGuardResult result = Guard(
                new[] { billboardBefore, ordinaryBefore },
                new[] { billboardAfter, ordinaryAfter });

            Assert.IsFalse(result.IsPass);
            Assert.AreEqual(1, result.ForbiddenDifferenceCount);
            Assert.AreEqual(1, result.IgnoredLegitimateDynamicDifferenceCount);
            Assert.AreEqual("RendererState", result.ForbiddenChangedRecords[0].Fields[0].FieldName);
            Assert.AreEqual("TransformSignature", result.IgnoredLegitimateDynamicChangedRecords[0].Fields[0].FieldName);
            Assert.AreEqual(2, result.RawDifference.ChangedFieldCount);
        }

        [Test]
        public void RepeatedMutationGuardComparisonIsDeterministic()
        {
            List<PortableRuntimeV2StageDR4AStockFingerprintRecord> before = new List<PortableRuntimeV2StageDR4AStockFingerprintRecord>
            {
                MakeRecord("rmb/z"),
                CapturedBillboard("billboard"),
                MakeRecord("rmb/a"),
            };
            List<PortableRuntimeV2StageDR4AStockFingerprintRecord> after = CloneRecords(before);
            Record(after, "billboard").TransformSignature += ";rotated";
            Record(after, "rmb/a").SemanticMarkers += ";changed";
            after.Add(MakeRecord("rmb/new"));

            PortableRuntimeV2StageDR4AStockFingerprintMutationGuardResult first = Guard(before, after);
            PortableRuntimeV2StageDR4AStockFingerprintMutationGuardResult second = Guard(before, after);

            Assert.AreEqual(Describe(first), Describe(second));
            Assert.IsFalse(first.IsPass);
            Assert.AreEqual(1, first.IgnoredLegitimateDynamicDifferenceCount);
            Assert.AreEqual(2, first.ForbiddenDifferenceCount);
        }

        [Test]
        public void ClassificationMismatchFailsClosedEvenWithoutRawFieldChange()
        {
            PortableRuntimeV2StageDR4AStockFingerprintRecord before = MakeRecord("same");
            PortableRuntimeV2StageDR4AStockFingerprintRecord after = before.Clone();
            after.RecordKind = PortableRuntimeV2StageDR4AStockFingerprintRecordKind.DaggerfallBillboard;

            PortableRuntimeV2StageDR4AStockFingerprintMutationGuardResult result = Guard(
                new[] { before }, new[] { after });

            Assert.IsFalse(result.IsPass);
            Assert.AreEqual(1, result.ForbiddenDifferenceCount);
            Assert.AreEqual(1, result.ForbiddenChangedFieldCount);
            Assert.AreEqual("RecordKind", result.ForbiddenChangedRecords[0].Fields[0].FieldName);
            Assert.AreEqual(0, result.RawDifference.DifferenceCount);
        }

        [Test]
        public void InvalidRecordKindIsRejectedFailClosed()
        {
            PortableRuntimeV2StageDR4AStockFingerprintRecord malformed = MakeRecord("malformed");
            malformed.RecordKind = (PortableRuntimeV2StageDR4AStockFingerprintRecordKind)99;

            Assert.Throws<ArgumentException>(() =>
                PortableRuntimeV2StageDR4AStockFingerprint.CaptureSnapshot(new[] { malformed }));
        }

        [Test]
        public void RecordKindPolicyMetadataDoesNotEnterRawDigest()
        {
            PortableRuntimeV2StageDR4AStockFingerprintRecord before = MakeRecord("same");
            PortableRuntimeV2StageDR4AStockFingerprintRecord after = before.Clone();
            after.RecordKind = PortableRuntimeV2StageDR4AStockFingerprintRecordKind.DaggerfallBillboard;

            PortableRuntimeV2StageDR4AStockFingerprintCaptureDifference raw =
                PortableRuntimeV2StageDR4AStockFingerprint.CompareCaptures(
                    Snapshot(new[] { before }), Snapshot(new[] { after }));

            Assert.AreEqual(raw.BeforeDigest, raw.AfterDigest);
            Assert.IsTrue(raw.IsEqual);
            Assert.AreEqual(0, raw.DifferenceCount);
        }

        private void AssertForbiddenBillboardField(
            Action<PortableRuntimeV2StageDR4AStockFingerprintRecord> mutation,
            string fieldName)
        {
            PortableRuntimeV2StageDR4AStockFingerprintRecord before = CapturedBillboard("billboard");
            PortableRuntimeV2StageDR4AStockFingerprintRecord after = before.Clone();
            mutation(after);

            PortableRuntimeV2StageDR4AStockFingerprintMutationGuardResult result = Guard(
                new[] { before }, new[] { after });

            Assert.IsFalse(result.IsPass);
            Assert.AreEqual(1, result.ForbiddenDifferenceCount);
            Assert.AreEqual(1, result.ForbiddenChangedFieldCount);
            Assert.AreEqual(fieldName, result.ForbiddenChangedRecords[0].Fields[0].FieldName);
            Assert.AreEqual(0, result.IgnoredLegitimateDynamicDifferenceCount);
        }

        private void AssertForbiddenUnknownTransform(string identity)
        {
            PortableRuntimeV2StageDR4AStockFingerprintRecord before = MakeRecord(identity);
            PortableRuntimeV2StageDR4AStockFingerprintRecord after = before.Clone();
            after.TransformSignature += ";changed";

            PortableRuntimeV2StageDR4AStockFingerprintMutationGuardResult result = Guard(
                new[] { before }, new[] { after });

            Assert.AreEqual(PortableRuntimeV2StageDR4AStockFingerprintRecordKind.Unknown, before.RecordKind);
            Assert.IsFalse(result.IsPass);
            Assert.AreEqual(1, result.ForbiddenDifferenceCount);
            Assert.AreEqual("TransformSignature", result.ForbiddenChangedRecords[0].Fields[0].FieldName);
            Assert.AreEqual(0, result.IgnoredLegitimateDynamicDifferenceCount);
        }

        private PortableRuntimeV2StageDR4AStockFingerprintRecord CapturedBillboard(string identity)
        {
            GameObject gameObject = new GameObject(prefix + identity);
            SceneManager.MoveGameObjectToScene(gameObject, fixtureScene);
            gameObject.AddComponent<DaggerfallBillboard>();
            return PortableRuntimeV2StageDR4AStockFingerprint.Capture(identity, gameObject, "fixture");
        }

        private static PortableRuntimeV2StageDR4AStockFingerprintMutationGuardResult Guard(
            IEnumerable<PortableRuntimeV2StageDR4AStockFingerprintRecord> before,
            IEnumerable<PortableRuntimeV2StageDR4AStockFingerprintRecord> after)
        {
            return PortableRuntimeV2StageDR4AStockFingerprint.CompareMutationGuard(
                Snapshot(before), Snapshot(after));
        }

        private static PortableRuntimeV2StageDR4AStockFingerprintCapture Snapshot(
            IEnumerable<PortableRuntimeV2StageDR4AStockFingerprintRecord> records)
        {
            return PortableRuntimeV2StageDR4AStockFingerprint.CaptureSnapshot(records);
        }

        private static List<PortableRuntimeV2StageDR4AStockFingerprintRecord> MakeRecords()
        {
            return new List<PortableRuntimeV2StageDR4AStockFingerprintRecord>
            {
                MakeRecord("rmb/z"),
                MakeRecord("rmb/a"),
                MakeRecord("rmb/m"),
            };
        }

        private static PortableRuntimeV2StageDR4AStockFingerprintRecord MakeRecord(string identity)
        {
            return new PortableRuntimeV2StageDR4AStockFingerprintRecord
            {
                StableIdentity = identity,
                RendererState = "renderer-" + identity,
                MeshIdentity = "mesh-" + identity,
                MaterialBindingIdentity = "materials-" + identity,
                ColliderState = "collider-" + identity,
                TransformSignature = "transform-" + identity,
                SemanticMarkers = "semantic-" + identity,
                RecordKind = PortableRuntimeV2StageDR4AStockFingerprintRecordKind.Unknown,
            };
        }

        private static List<PortableRuntimeV2StageDR4AStockFingerprintRecord> CloneRecords(
            IEnumerable<PortableRuntimeV2StageDR4AStockFingerprintRecord> records)
        {
            return records.Select(record => record.Clone()).ToList();
        }

        private static PortableRuntimeV2StageDR4AStockFingerprintRecord Record(
            IEnumerable<PortableRuntimeV2StageDR4AStockFingerprintRecord> records,
            string identity)
        {
            return records.Single(record => record.StableIdentity == identity);
        }

        private static string Describe(
            PortableRuntimeV2StageDR4AStockFingerprintMutationGuardResult result)
        {
            StringBuilder description = new StringBuilder();
            description.Append(result.RawDifference.BeforeDigest).Append('|')
                .Append(result.RawDifference.AfterDigest).Append('|')
                .Append(result.ForbiddenDifferenceCount).Append('|')
                .Append(result.IgnoredLegitimateDynamicDifferenceCount).Append('|');
            AppendRecords(description, result.ForbiddenChangedRecords);
            description.Append("ignored:");
            AppendRecords(description, result.IgnoredLegitimateDynamicChangedRecords);
            description.Append("added:");
            for (int i = 0; i < result.ForbiddenAddedRecords.Count; i++)
                description.Append(result.ForbiddenAddedRecords[i].StableIdentity).Append(',');
            description.Append("removed:");
            for (int i = 0; i < result.ForbiddenRemovedRecords.Count; i++)
                description.Append(result.ForbiddenRemovedRecords[i].StableIdentity).Append(',');
            return description.ToString();
        }

        private static void AppendRecords(
            StringBuilder description,
            IReadOnlyList<PortableRuntimeV2StageDR4AStockFingerprintRecordDifference> records)
        {
            for (int i = 0; i < records.Count; i++)
            {
                description.Append(records[i].StableIdentity).Append(':');
                for (int j = 0; j < records[i].Fields.Count; j++)
                {
                    PortableRuntimeV2StageDR4AStockFingerprintFieldDifference field = records[i].Fields[j];
                    description.Append(field.FieldName).Append('=').Append(field.Before)
                        .Append("->").Append(field.After).Append(';');
                }
                description.Append('|');
            }
        }
    }
}
#endif
