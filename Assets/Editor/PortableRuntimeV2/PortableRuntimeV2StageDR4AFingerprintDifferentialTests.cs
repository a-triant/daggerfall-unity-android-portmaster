#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using DaggerfallWorkshop.PortableRuntimeV2.Editor;
using NUnit.Framework;

namespace DaggerfallWorkshop.PortableRuntimeV2.Tests
{
    public sealed class PortableRuntimeV2StageDR4AFingerprintDifferentialTests
    {
        [Test]
        public void IdenticalCapturesHaveNoDifferences()
        {
            PortableRuntimeV2StageDR4AStockFingerprintCapture before = Snapshot(MakeRecords());
            PortableRuntimeV2StageDR4AStockFingerprintCapture after = Snapshot(MakeRecords());
            PortableRuntimeV2StageDR4AStockFingerprintCaptureDifference difference =
                PortableRuntimeV2StageDR4AStockFingerprint.CompareCaptures(before, after);

            Assert.IsTrue(difference.IsEqual);
            Assert.AreEqual(0, difference.DifferenceCount);
            Assert.AreEqual(0, difference.ChangedFieldCount);
            Assert.AreEqual(0, difference.RecordDifferenceCount);
            CollectionAssert.AreEqual(before.Records, after.Records);
        }

        [Test]
        public void RendererStateOnlyChangeReportsOneRendererDifference()
        {
            AssertSingleFieldDifference(
                record => record.RendererState = record.RendererState + ";changed",
                "RendererState");
        }

        [Test]
        public void MeshIdentityOnlyChangeReportsOneMeshDifference()
        {
            AssertSingleFieldDifference(
                record => record.MeshIdentity = record.MeshIdentity + ";changed",
                "MeshIdentity");
        }

        [Test]
        public void MaterialBindingIdentityOnlyChangeReportsOneMaterialDifference()
        {
            AssertSingleFieldDifference(
                record => record.MaterialBindingIdentity = record.MaterialBindingIdentity + ";changed",
                "MaterialBindingIdentity");
        }

        [Test]
        public void ColliderStateOnlyChangeReportsOneColliderDifference()
        {
            AssertSingleFieldDifference(
                record => record.ColliderState = record.ColliderState + ";changed",
                "ColliderState");
        }

        [Test]
        public void TransformSignatureOnlyChangeReportsOneTransformDifference()
        {
            AssertSingleFieldDifference(
                record => record.TransformSignature = record.TransformSignature + ";changed",
                "TransformSignature");
        }

        [Test]
        public void SemanticMarkersOnlyChangeReportsOneSemanticDifference()
        {
            AssertSingleFieldDifference(
                record => record.SemanticMarkers = record.SemanticMarkers + ";changed",
                "SemanticMarkers");
        }

        [Test]
        public void MultipleFieldsOnOneRecordAreAllReportedInCanonicalOrder()
        {
            List<PortableRuntimeV2StageDR4AStockFingerprintRecord> beforeRecords = MakeRecords();
            List<PortableRuntimeV2StageDR4AStockFingerprintRecord> afterRecords = CloneRecords(beforeRecords);
            PortableRuntimeV2StageDR4AStockFingerprintRecord changed = Record(afterRecords, "rmb/a");
            changed.RendererState = "renderer-mutated";
            changed.MeshIdentity = "mesh-mutated";
            changed.MaterialBindingIdentity = "materials-mutated";
            changed.ColliderState = "collider-mutated";
            changed.TransformSignature = "transform-mutated";
            changed.SemanticMarkers = "semantic-mutated";

            PortableRuntimeV2StageDR4AStockFingerprintCaptureDifference difference =
                PortableRuntimeV2StageDR4AStockFingerprint.CompareCaptures(
                    Snapshot(beforeRecords),
                    Snapshot(afterRecords));

            Assert.AreEqual(1, difference.ChangedRecords.Count);
            Assert.AreEqual("rmb/a", difference.ChangedRecords[0].StableIdentity);
            Assert.AreEqual(6, difference.ChangedRecords[0].FieldDifferenceCount);
            CollectionAssert.AreEqual(
                new[]
                {
                    "RendererState",
                    "MeshIdentity",
                    "MaterialBindingIdentity",
                    "ColliderState",
                    "TransformSignature",
                    "SemanticMarkers",
                },
                difference.ChangedRecords[0].Fields.Select(field => field.FieldName).ToArray());
            Assert.AreEqual(6, difference.ChangedFieldCount);
            Assert.AreEqual(6, difference.DifferenceCount);
        }

        [Test]
        public void DifferentChangedRecordsUseDeterministicStableOrdering()
        {
            List<PortableRuntimeV2StageDR4AStockFingerprintRecord> beforeRecords = MakeRecords();
            List<PortableRuntimeV2StageDR4AStockFingerprintRecord> afterRecords = CloneRecords(beforeRecords);
            Record(afterRecords, "rmb/z").MeshIdentity = "mesh-z-mutated";
            Record(afterRecords, "rmb/a").TransformSignature = "transform-a-mutated";

            PortableRuntimeV2StageDR4AStockFingerprintCaptureDifference difference =
                PortableRuntimeV2StageDR4AStockFingerprint.CompareCaptures(
                    Snapshot(beforeRecords),
                    Snapshot(afterRecords));

            Assert.AreEqual(2, difference.ChangedRecords.Count);
            Assert.AreEqual("rmb/a", difference.ChangedRecords[0].StableIdentity);
            Assert.AreEqual("TransformSignature", difference.ChangedRecords[0].Fields[0].FieldName);
            Assert.AreEqual("rmb/z", difference.ChangedRecords[1].StableIdentity);
            Assert.AreEqual("MeshIdentity", difference.ChangedRecords[1].Fields[0].FieldName);
            Assert.AreEqual(2, difference.ChangedFieldCount);
            Assert.AreEqual(0, difference.AddedRecordCount);
            Assert.AreEqual(0, difference.RemovedRecordCount);
        }

        [Test]
        public void AddedRecordsAreReportedInStableOrdering()
        {
            List<PortableRuntimeV2StageDR4AStockFingerprintRecord> beforeRecords = new List<PortableRuntimeV2StageDR4AStockFingerprintRecord>
            {
                MakeRecord("rmb/a"),
                MakeRecord("rmb/c"),
            };
            List<PortableRuntimeV2StageDR4AStockFingerprintRecord> afterRecords = CloneRecords(beforeRecords);
            afterRecords.Add(MakeRecord("rmb/d"));
            afterRecords.Add(MakeRecord("rmb/b"));

            PortableRuntimeV2StageDR4AStockFingerprintCaptureDifference difference =
                PortableRuntimeV2StageDR4AStockFingerprint.CompareCaptures(
                    Snapshot(beforeRecords),
                    Snapshot(afterRecords));

            Assert.AreEqual(0, difference.ChangedRecords.Count);
            Assert.AreEqual(2, difference.AddedRecordCount);
            CollectionAssert.AreEqual(
                new[] { "rmb/b", "rmb/d" },
                difference.AddedRecords.Select(record => record.StableIdentity).ToArray());
            Assert.AreEqual(2, difference.DifferenceCount);
        }

        [Test]
        public void RemovedRecordsAreReportedInStableOrdering()
        {
            List<PortableRuntimeV2StageDR4AStockFingerprintRecord> beforeRecords = new List<PortableRuntimeV2StageDR4AStockFingerprintRecord>
            {
                MakeRecord("rmb/d"),
                MakeRecord("rmb/a"),
                MakeRecord("rmb/c"),
            };
            List<PortableRuntimeV2StageDR4AStockFingerprintRecord> afterRecords = new List<PortableRuntimeV2StageDR4AStockFingerprintRecord>
            {
                MakeRecord("rmb/c"),
            };

            PortableRuntimeV2StageDR4AStockFingerprintCaptureDifference difference =
                PortableRuntimeV2StageDR4AStockFingerprint.CompareCaptures(
                    Snapshot(beforeRecords),
                    Snapshot(afterRecords));

            Assert.AreEqual(0, difference.ChangedRecords.Count);
            Assert.AreEqual(0, difference.AddedRecordCount);
            Assert.AreEqual(2, difference.RemovedRecordCount);
            CollectionAssert.AreEqual(
                new[] { "rmb/a", "rmb/d" },
                difference.RemovedRecords.Select(record => record.StableIdentity).ToArray());
            Assert.AreEqual(2, difference.DifferenceCount);
        }

        [Test]
        public void RepeatedComparisonProducesTheSameStructuredResult()
        {
            List<PortableRuntimeV2StageDR4AStockFingerprintRecord> beforeRecords = MakeRecords();
            List<PortableRuntimeV2StageDR4AStockFingerprintRecord> afterRecords = CloneRecords(beforeRecords);
            Record(afterRecords, "rmb/z").RendererState = "renderer-z-mutated";
            Record(afterRecords, "rmb/a").SemanticMarkers = "semantic-a-mutated";
            afterRecords.Add(MakeRecord("rmb/new"));

            PortableRuntimeV2StageDR4AStockFingerprintCapture before = Snapshot(beforeRecords);
            PortableRuntimeV2StageDR4AStockFingerprintCapture after = Snapshot(afterRecords);
            PortableRuntimeV2StageDR4AStockFingerprintCaptureDifference first =
                PortableRuntimeV2StageDR4AStockFingerprint.CompareCaptures(before, after);
            PortableRuntimeV2StageDR4AStockFingerprintCaptureDifference second =
                PortableRuntimeV2StageDR4AStockFingerprint.CompareCaptures(before, after);

            Assert.AreEqual(Describe(first), Describe(second));
        }

        [Test]
        public void AggregateDigestChangesForEverySerializedFieldChange()
        {
            Action<PortableRuntimeV2StageDR4AStockFingerprintRecord>[] mutations =
            {
                record => record.RendererState = record.RendererState + ";changed",
                record => record.MeshIdentity = record.MeshIdentity + ";changed",
                record => record.MaterialBindingIdentity = record.MaterialBindingIdentity + ";changed",
                record => record.ColliderState = record.ColliderState + ";changed",
                record => record.TransformSignature = record.TransformSignature + ";changed",
                record => record.SemanticMarkers = record.SemanticMarkers + ";changed",
            };

            for (int i = 0; i < mutations.Length; i++)
            {
                List<PortableRuntimeV2StageDR4AStockFingerprintRecord> beforeRecords = MakeRecords();
                List<PortableRuntimeV2StageDR4AStockFingerprintRecord> afterRecords = CloneRecords(beforeRecords);
                mutations[i](Record(afterRecords, "rmb/a"));
                PortableRuntimeV2StageDR4AStockFingerprintCapture before = Snapshot(beforeRecords);
                PortableRuntimeV2StageDR4AStockFingerprintCapture after = Snapshot(afterRecords);
                PortableRuntimeV2StageDR4AStockFingerprintCaptureDifference difference =
                    PortableRuntimeV2StageDR4AStockFingerprint.CompareCaptures(before, after);

                Assert.AreNotEqual(before.Digest, after.Digest, "Serialized field mutation did not change aggregate digest.");
                Assert.AreEqual(1, difference.ChangedFieldCount);
                Assert.AreEqual(1, difference.DifferenceCount);
            }
        }

        private static void AssertSingleFieldDifference(
            Action<PortableRuntimeV2StageDR4AStockFingerprintRecord> mutation,
            string fieldName)
        {
            List<PortableRuntimeV2StageDR4AStockFingerprintRecord> beforeRecords = MakeRecords();
            List<PortableRuntimeV2StageDR4AStockFingerprintRecord> afterRecords = CloneRecords(beforeRecords);
            mutation(Record(afterRecords, "rmb/a"));
            PortableRuntimeV2StageDR4AStockFingerprintCaptureDifference difference =
                PortableRuntimeV2StageDR4AStockFingerprint.CompareCaptures(
                    Snapshot(beforeRecords),
                    Snapshot(afterRecords));

            Assert.AreEqual(1, difference.ChangedRecords.Count);
            Assert.AreEqual(1, difference.ChangedRecords[0].FieldDifferenceCount);
            Assert.AreEqual(fieldName, difference.ChangedRecords[0].Fields[0].FieldName);
            Assert.AreNotEqual(
                difference.ChangedRecords[0].Fields[0].Before,
                difference.ChangedRecords[0].Fields[0].After);
            Assert.AreEqual(1, difference.ChangedFieldCount);
            Assert.AreEqual(1, difference.DifferenceCount);
            Assert.AreEqual(0, difference.AddedRecordCount);
            Assert.AreEqual(0, difference.RemovedRecordCount);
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
            PortableRuntimeV2StageDR4AStockFingerprintCaptureDifference difference)
        {
            StringBuilder description = new StringBuilder();
            description.Append(difference.BeforeDigest).Append('|').Append(difference.AfterDigest).Append('|');
            description.Append(difference.DifferenceCount).Append('|');
            for (int i = 0; i < difference.ChangedRecords.Count; i++)
            {
                PortableRuntimeV2StageDR4AStockFingerprintRecordDifference record = difference.ChangedRecords[i];
                description.Append(record.StableIdentity).Append(':');
                for (int j = 0; j < record.Fields.Count; j++)
                {
                    PortableRuntimeV2StageDR4AStockFingerprintFieldDifference field = record.Fields[j];
                    description.Append(field.FieldName).Append('=').Append(field.Before).Append("->").Append(field.After).Append(';');
                }
                description.Append('|');
            }
            description.Append("added:");
            for (int i = 0; i < difference.AddedRecords.Count; i++)
                description.Append(difference.AddedRecords[i].StableIdentity).Append(',');
            description.Append("removed:");
            for (int i = 0; i < difference.RemovedRecords.Count; i++)
                description.Append(difference.RemovedRecords[i].StableIdentity).Append(',');
            return description.ToString();
        }
    }
}
#endif
