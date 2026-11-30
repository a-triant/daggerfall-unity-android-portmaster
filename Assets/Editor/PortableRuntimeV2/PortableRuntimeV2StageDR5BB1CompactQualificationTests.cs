#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

using DaggerfallWorkshop.PortableRuntimeV2.Editor;

namespace DaggerfallWorkshop.PortableRuntimeV2.Tests
{
    public sealed class PortableRuntimeV2StageDR5BB1CompactQualificationTests
    {
        [Test]
        public void NaturalEquivalentDuplicateNamesUseDifferentCanonicalSiblingPaths()
        {
            GameObject root = new GameObject("DaggerfallBlock [WALLAA10.RMB]");
            try
            {
                GameObject models = new GameObject("Models");
                models.transform.SetParent(root.transform);
                GameObject first = new GameObject("DaggerfallMesh [ID=41739]");
                first.transform.SetParent(models.transform);
                GameObject second = new GameObject("DaggerfallMesh [ID=41739]");
                second.transform.SetParent(models.transform);

                string firstPath = PortableRuntimeV2StageDR5BB1CompactQualification
                    .BuildCanonicalRelativePathForTests(root.transform, first.transform);
                string secondPath = PortableRuntimeV2StageDR5BB1CompactQualification
                    .BuildCanonicalRelativePathForTests(root.transform, second.transform);

                Assert.AreEqual("Models[0]/DaggerfallMesh [ID=41739][0]", firstPath);
                Assert.AreEqual("Models[0]/DaggerfallMesh [ID=41739][1]", secondPath);
                Assert.AreNotEqual(firstPath, secondPath);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void HistoricalCanonicalBillboardPathIncludesStableSiblingIndices()
        {
            GameObject root = new GameObject("DaggerfallBlock [RESIAL00.RMB]");
            try
            {
                GameObject models = new GameObject("Models");
                models.transform.SetParent(root.transform);
                GameObject flats = new GameObject("Flats");
                flats.transform.SetParent(root.transform);
                GameObject firstFlat = new GameObject("DaggerfallBillboard [TEXTURE.201, Index=6]");
                firstFlat.transform.SetParent(flats.transform);
                GameObject billboard = new GameObject("DaggerfallBillboard [TEXTURE.201, Index=6]");
                billboard.transform.SetParent(flats.transform);

                string path = PortableRuntimeV2StageDR5BB1CompactQualification
                    .BuildCanonicalRelativePathForTests(root.transform, billboard.transform);
                Assert.AreEqual(
                    "Flats[1]/DaggerfallBillboard [TEXTURE.201, Index=6][1]",
                    path);
                Assert.AreEqual(
                    "Daggerfall/Daggerfall/block(1,5)/RESIAL00.RMB/" + path,
                    PortableRuntimeV2StageDR5BB1CompactQualification
                        .BuildCanonicalVisualIdentityForTests(
                            "Daggerfall/Daggerfall/block(1,5)/RESIAL00.RMB",
                            path));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void Representative115CanonicalVisualIdentitiesAreAllUnique()
        {
            HashSet<string> identities = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < 115; i++)
            {
                string rmbIdentity = "Daggerfall/Daggerfall/block(" + (i % 8) + "," + (i / 8) + ")/TEST" + i + ".RMB";
                string relativePath = "Models[0]/DaggerfallMesh [ID=" + i + "][0]";
                identities.Add(PortableRuntimeV2StageDR5BB1CompactQualification
                    .BuildCanonicalVisualIdentityForTests(rmbIdentity, relativePath));
            }
            Assert.AreEqual(115, identities.Count);
        }

        [Test]
        public void LowLevelCaptureRejectsSameObjectDuplicateIdentity()
        {
            PortableRuntimeV2StageDR4AStockFingerprintRecord record = MakeRecord("duplicate");
            Assert.Throws<ArgumentException>(delegate
            {
                PortableRuntimeV2StageDR4AStockFingerprint.CaptureSnapshot(
                    new[] { record, record });
            });
        }

        [Test]
        public void LowLevelCaptureRejectsDistinctObjectDuplicateIdentity()
        {
            Assert.Throws<ArgumentException>(delegate
            {
                PortableRuntimeV2StageDR4AStockFingerprint.CaptureSnapshot(
                    new[] { MakeRecord("duplicate"), MakeRecord("duplicate") });
            });
        }

        [Test]
        public void CompactScopeDoesNotSilentlyDiscardLegacyCollisions()
        {
            string source = ReadSource(
                "Assets/Editor/PortableRuntimeV2/PortableRuntimeV2StageDR5BB1CompactQualification.cs");
            StringAssert.Contains("legacyRecordProvenance.TryGetValue", source);
            StringAssert.Contains("firstDuplicate == null", source);
            StringAssert.Contains("recordProvenance.Add(stableIdentity, provenance)", source);
            StringAssert.DoesNotContain("Distinct(", source);
            StringAssert.DoesNotContain("GroupBy(", source);
        }

        [Test]
        public void CompactScopeUsesCanonicalRmbAndSiblingPathSemantics()
        {
            string source = ReadSource(
                "Assets/Editor/PortableRuntimeV2/PortableRuntimeV2StageDR5BB1CompactQualification.cs");
            StringAssert.Contains("PortableRuntimeV2StageDR3CLiveMapping.BuildRmbIdentity(", source);
            StringAssert.Contains("current.GetSiblingIndex()", source);
            StringAssert.Contains(
                "string stableIdentity = blockIdentity + \"/\" + canonicalRelativePath;",
                source);
            StringAssert.Contains(
                "PortableRuntimeV2StageDR3CLiveMapping.BuildRmbIdentity(",
                source);
        }

        [Test]
        public void StableIdentityBuilderDoesNotDependOnUnityInstanceIds()
        {
            string source = ReadSource(
                "Assets/Editor/PortableRuntimeV2/PortableRuntimeV2StageDR5BB1CompactQualification.cs");
            int start = source.IndexOf(
                "string stableIdentity = blockIdentity + \"/\" + canonicalRelativePath;",
                StringComparison.Ordinal);
            int end = source.IndexOf(
                "recordProvenance.Add(stableIdentity, provenance);",
                start,
                StringComparison.Ordinal);
            Assert.GreaterOrEqual(start, 0);
            Assert.Greater(end, start);
            string identityConstruction = source.Substring(start, end - start);
            StringAssert.DoesNotContain("GetInstanceID", identityConstruction);
            Assert.AreEqual(
                "rmb/path",
                PortableRuntimeV2StageDR5BB1CompactQualification
                    .BuildCanonicalVisualIdentityForTests("rmb", "path"));
        }

        [Test]
        public void FirstDuplicateDiagnosticIsBounded()
        {
            PortableRuntimeV2StageDR5BB1CompactDuplicateDiagnostic diagnostic =
                new PortableRuntimeV2StageDR5BB1CompactDuplicateDiagnostic
                {
                    StableIdentity = new string('s', 2000),
                    FirstCanonicalPath = new string('a', 2000),
                    SecondCanonicalPath = new string('b', 2000),
                    FirstRendererKind = new string('c', 2000),
                    SecondRendererKind = new string('d', 2000),
                    FirstComponentKind = new string('e', 2000),
                    SecondComponentKind = new string('f', 2000),
                    FirstEnumerationPath = new string('g', 2000),
                    SecondEnumerationPath = new string('h', 2000),
                    FirstRmbLayoutIdentity = new string('i', 2000),
                    SecondRmbLayoutIdentity = new string('j', 2000),
                    FirstSourceCollectionPath = new string('k', 2000),
                    SecondSourceCollectionPath = new string('l', 2000),
                };
            string summary = diagnostic.FormatSummary();
            Assert.Less(summary.Length, 5000);
            StringAssert.Contains("referenceEquals=", summary);
            StringAssert.Contains("sameEnumeration=", summary);
        }

        [Test]
        public void FirstDuplicateDiagnosticCarriesObjectAndEnumerationProvenance()
        {
            PortableRuntimeV2StageDR5BB1CompactDuplicateDiagnostic diagnostic =
                new PortableRuntimeV2StageDR5BB1CompactDuplicateDiagnostic
                {
                    StableIdentity = "legacy",
                    FirstCanonicalPath = "first/path",
                    SecondCanonicalPath = "second/path",
                    FirstRendererKind = "UnityEngine.MeshRenderer",
                    SecondRendererKind = "UnityEngine.MeshRenderer",
                    FirstComponentKind = "Renderer=UnityEngine.MeshRenderer;MeshFilter=UnityEngine.MeshFilter",
                    SecondComponentKind = "Renderer=UnityEngine.MeshRenderer;MeshFilter=UnityEngine.MeshFilter",
                    ReferenceEqualsObjects = false,
                    UnityObjectEquals = false,
                    FirstObjectInstanceId = 101,
                    SecondObjectInstanceId = 202,
                    FirstEnumerationPath = "Transform[4]",
                    SecondEnumerationPath = "Transform[5]",
                    SameEnumerationPath = false,
                    FirstRmbLayoutIdentity = "block(2,0)/WALLAA10.RMB",
                    SecondRmbLayoutIdentity = "block(2,0)/WALLAA10.RMB",
                    FirstSourceCollectionPath = "Misc3dObjectRecords[0]",
                    SecondSourceCollectionPath = "Misc3dObjectRecords[1]",
                };
            string summary = diagnostic.FormatSummary();
            StringAssert.Contains("firstPath=first/path", summary);
            StringAssert.Contains("secondPath=second/path", summary);
            StringAssert.Contains("objectIds=101/202", summary);
            StringAssert.Contains("firstSource=Misc3dObjectRecords[0]", summary);
            StringAssert.Contains("secondSource=Misc3dObjectRecords[1]", summary);
        }

        [Test]
        public void CompactBridgeHasBoundedDuplicateResultWithoutUnityObjectRetention()
        {
            FieldInfo duplicate = typeof(PortableRuntimeV2StageDR5BB1CompactResult)
                .GetField("FirstDuplicate");
            Assert.NotNull(duplicate);
            Assert.AreEqual(
                typeof(PortableRuntimeV2StageDR5BB1CompactDuplicateDiagnostic),
                duplicate.FieldType);
            FieldInfo[] fields = typeof(PortableRuntimeV2StageDR5BB1CompactDuplicateDiagnostic)
                .GetFields(BindingFlags.Public | BindingFlags.Instance);
            for (int i = 0; i < fields.Length; i++)
                Assert.AreNotEqual(typeof(GameObject), fields[i].FieldType, fields[i].Name);
        }

        [Test]
        public void CompactBridgeCanonicalCaptureAddsEveryRecordToTheGuardedList()
        {
            string source = ReadSource(
                "Assets/Editor/PortableRuntimeV2/PortableRuntimeV2StageDR5BB1CompactQualification.cs");
            StringAssert.Contains("records.Add(PortableRuntimeV2StageDR4AStockFingerprint.Capture(", source);
            StringAssert.Contains(
                "PortableRuntimeV2StageDR4AStockFingerprint.CaptureSnapshot(records)",
                source);
            StringAssert.DoesNotContain("records.Remove", source);
        }

        [Test]
        public void CompactBridgeHasNoProductionResourceAllocationPath()
        {
            string source = ReadSource(
                "Assets/Editor/PortableRuntimeV2/PortableRuntimeV2StageDR5BB1CompactQualification.cs");
            StringAssert.DoesNotContain("new GameObject", source);
            StringAssert.DoesNotContain("new Material", source);
            StringAssert.DoesNotContain("new Mesh", source);
            StringAssert.DoesNotContain("CreateTransientObject", source);
        }

        [Test]
        public void CompactBridgeDuplicateGuardRemainsFailClosed()
        {
            string source = ReadSource(
                "Assets/Editor/PortableRuntimeV2/PortableRuntimeV2StageDR5BB1CompactQualification.cs");
            StringAssert.Contains("if (recordProvenance.TryGetValue(stableIdentity, out canonicalFirst))", source);
            StringAssert.Contains("D-R5B/B1 fingerprint scope contains a duplicate visual stable identity:", source);
            StringAssert.Contains("return Fail(", source);
        }

        [Test]
        public void CompactBridgeUsesExistingCaptureSnapshotAndMutationGuardApis()
        {
            string source = ReadSource(
                "Assets/Editor/PortableRuntimeV2/PortableRuntimeV2StageDR5BB1CompactQualification.cs");
            StringAssert.Contains("PortableRuntimeV2StageDR4AStockFingerprint.CaptureSnapshot(records)", source);
            StringAssert.Contains("PortableRuntimeV2StageDR4AStockFingerprint.CompareMutationGuard(before, after)", source);
        }

        [Test]
        public void CompactBridgeHasOneSharedD5AValidationCall()
        {
            string compact = ReadSource(
                "Assets/Editor/PortableRuntimeV2/PortableRuntimeV2StageDR5BB1CompactQualification.cs");
            string d5a = ReadSource(
                "Assets/Editor/PortableRuntimeV2/PortableRuntimeV2StageDR5AEditorBridge.cs");
            Assert.AreEqual(1, Count(compact, "PortableRuntimeV2StageDR5AEditorBridge.TryValidateCurrent("));
            StringAssert.Contains("public static bool TryValidateCurrent(", d5a);
            StringAssert.Contains("if (!TryValidateCurrent(out token, out error))", d5a);
        }

        [Test]
        public void CompactBridgeDoesNotImplementASecondMutationPolicy()
        {
            string source = ReadSource(
                "Assets/Editor/PortableRuntimeV2/PortableRuntimeV2StageDR5BB1CompactQualification.cs");
            StringAssert.DoesNotContain("CompareCaptures", source);
            StringAssert.DoesNotContain("CompareFields", source);
            StringAssert.DoesNotContain("TransformSignature", source);
        }

        [Test]
        public void LastResultContainsNoFullFingerprintCapture()
        {
            FieldInfo[] fields = typeof(PortableRuntimeV2StageDR5BB1CompactResult).GetFields(
                BindingFlags.Public | BindingFlags.Instance);
            for (int i = 0; i < fields.Length; i++)
            {
                Assert.AreNotEqual(
                    typeof(PortableRuntimeV2StageDR4AStockFingerprintCapture),
                    fields[i].FieldType,
                    fields[i].Name);
                Assert.AreNotEqual(
                    typeof(PortableRuntimeV2StageDR4AStockFingerprintDiagnosticRecord),
                    fields[i].FieldType,
                    fields[i].Name);
            }
            StringAssert.Contains(
                "PortableRuntimeV2StageDR5BB1CompactResult LastResult",
                ReadSource("Assets/Editor/PortableRuntimeV2/PortableRuntimeV2StageDR5BB1CompactQualification.cs"));
        }

        [Test]
        public void CompactSummaryIsBoundedForSynthetic115RecordCapture()
        {
            List<PortableRuntimeV2StageDR4AStockFingerprintRecord> before = MakeRecords(115);
            List<PortableRuntimeV2StageDR4AStockFingerprintRecord> after = CloneRecords(before);
            for (int i = 0; i < after.Count; i++)
                after[i].RendererState = "mutated-" + i;

            PortableRuntimeV2StageDR5BB1CompactComparison summary = Compare(before, after);
            Assert.AreEqual(115, summary.RawDifferenceCount);
            Assert.AreEqual(115, summary.ForbiddenDifferenceCount);
            Assert.AreEqual(3, summary.FirstForbiddenDiagnostics.Count);
            for (int i = 0; i < summary.FirstForbiddenDiagnostics.Count; i++)
            {
                Assert.LessOrEqual(summary.FirstForbiddenDiagnostics[i].Before.Length, 259);
                Assert.LessOrEqual(summary.FirstForbiddenDiagnostics[i].After.Length, 259);
            }
        }

        [Test]
        public void BillboardTransformChangeIsIgnoredOnlyByExistingPolicy()
        {
            List<PortableRuntimeV2StageDR4AStockFingerprintRecord> before = MakeRecords(1);
            before[0].RecordKind = PortableRuntimeV2StageDR4AStockFingerprintRecordKind.DaggerfallBillboard;
            List<PortableRuntimeV2StageDR4AStockFingerprintRecord> after = CloneRecords(before);
            after[0].TransformSignature = "billboard-moved";

            PortableRuntimeV2StageDR5BB1CompactComparison summary = Compare(before, after);
            Assert.Greater(summary.RawDifferenceCount, 0);
            Assert.AreEqual(0, summary.ForbiddenDifferenceCount);
            Assert.AreEqual(1, summary.IgnoredLegitimateDynamicDifferenceCount);
            Assert.AreEqual(1, summary.IgnoredBillboardRecordCount);
            Assert.IsTrue(summary.IsPass);
        }

        [Test]
        public void NonBillboardTransformChangeRemainsForbidden()
        {
            List<PortableRuntimeV2StageDR4AStockFingerprintRecord> before = MakeRecords(1);
            List<PortableRuntimeV2StageDR4AStockFingerprintRecord> after = CloneRecords(before);
            after[0].TransformSignature = "ordinary-moved";

            PortableRuntimeV2StageDR5BB1CompactComparison summary = Compare(before, after);
            Assert.Greater(summary.ForbiddenDifferenceCount, 0);
            Assert.IsFalse(summary.IsPass);
        }

        [Test]
        public void RendererMaterialMeshColliderAndSemanticMutationsRemainForbidden()
        {
            AssertForbiddenMutation(record => record.RendererState = "changed");
            AssertForbiddenMutation(record => record.MaterialBindingIdentity = "changed");
            AssertForbiddenMutation(record => record.MeshIdentity = "changed");
            AssertForbiddenMutation(record => record.ColliderState = "changed");
            AssertForbiddenMutation(record => record.SemanticMarkers = "changed");
        }

        [Test]
        public void AddedAndRemovedRecordsRemainForbidden()
        {
            List<PortableRuntimeV2StageDR4AStockFingerprintRecord> before = MakeRecords(2);
            List<PortableRuntimeV2StageDR4AStockFingerprintRecord> added = CloneRecords(before);
            added.Add(MakeRecord("fixture/added"));
            PortableRuntimeV2StageDR5BB1CompactComparison addedSummary = Compare(before, added);
            Assert.AreEqual(1, addedSummary.ForbiddenAddedRecordCount);
            Assert.Greater(addedSummary.ForbiddenDifferenceCount, 0);

            List<PortableRuntimeV2StageDR4AStockFingerprintRecord> removed =
                new List<PortableRuntimeV2StageDR4AStockFingerprintRecord> { before[0].Clone() };
            PortableRuntimeV2StageDR5BB1CompactComparison removedSummary = Compare(before, removed);
            Assert.AreEqual(1, removedSummary.ForbiddenRemovedRecordCount);
            Assert.Greater(removedSummary.ForbiddenDifferenceCount, 0);
        }

        [Test]
        public void BoundedDiagnosticsDoNotTruncateTheInternalComparison()
        {
            List<PortableRuntimeV2StageDR4AStockFingerprintRecord> before = MakeRecords(10);
            List<PortableRuntimeV2StageDR4AStockFingerprintRecord> after = CloneRecords(before);
            for (int i = 0; i < after.Count; i++)
                after[i].ColliderState = new string('x', 800) + i;

            PortableRuntimeV2StageDR5BB1CompactComparison summary = Compare(before, after);
            Assert.AreEqual(10, summary.RawDifferenceCount);
            Assert.AreEqual(10, summary.ForbiddenChangedRecordCount);
            Assert.AreEqual(10, summary.ForbiddenDifferenceCount);
            Assert.AreEqual(3, summary.FirstForbiddenDiagnostics.Count);
        }

        [Test]
        public void FailedPreflightPreventsValidatorInvocation()
        {
            int delegateInvocations = 0;
            int invocationCount;
            string error;
            bool passed = PortableRuntimeV2StageDR5BB1CompactQualification.TryInvokeValidatorOnce(
                false,
                delegate(out string ignoredError)
                {
                    delegateInvocations++;
                    ignoredError = null;
                    return true;
                },
                out invocationCount,
                out error);
            Assert.IsFalse(passed);
            Assert.AreEqual(0, invocationCount);
            Assert.AreEqual(0, delegateInvocations);
            StringAssert.Contains("not invoked", error);
        }

        [Test]
        public void SuccessfulFlowInvokesValidatorExactlyOnce()
        {
            int delegateInvocations = 0;
            int invocationCount;
            string error;
            bool passed = PortableRuntimeV2StageDR5BB1CompactQualification.TryInvokeValidatorOnce(
                true,
                delegate(out string ignoredError)
                {
                    delegateInvocations++;
                    ignoredError = null;
                    return true;
                },
                out invocationCount,
                out error);
            Assert.IsTrue(passed, error);
            Assert.AreEqual(1, invocationCount);
            Assert.AreEqual(1, delegateInvocations);
        }

        [Test]
        public void CompactBridgeContainsNoProductAllocationOrAuthorityCommands()
        {
            string source = ReadSource(
                "Assets/Editor/PortableRuntimeV2/PortableRuntimeV2StageDR5BB1CompactQualification.cs");
            string[] forbidden =
            {
                "TryPrepareCurrent",
                "BuildCurrentDaggerfallVisualPreview",
                "RunFull30StockVsV2RasterComparison",
                "OpenFullRmbABPreview",
                "TransferFull30VisualAuthorityToV2",
                "RestoreFull30VisualAuthorityToLegacy",
                "ClearCurrentVisualPreview",
            };
            for (int i = 0; i < forbidden.Length; i++)
                StringAssert.DoesNotContain(forbidden[i], source);
        }

        [Test]
        public void ZeroOwnershipInvariantIsExplicitlyRequired()
        {
            string source = ReadSource(
                "Assets/Editor/PortableRuntimeV2/PortableRuntimeV2StageDR5BB1CompactQualification.cs");
            StringAssert.Contains("IsZeroOwnership", source);
            StringAssert.Contains("SharedResourceCount == 0", source);
            StringAssert.Contains("SharedLeaseCount == 0", source);
            StringAssert.Contains("TotalV2AccountedBytes == 0", source);
            StringAssert.Contains("StagingBytes == 0", source);
            StringAssert.Contains("PreValidateV2OwnershipZero", source);
            StringAssert.Contains("PostValidateV2OwnershipZero", source);
        }

        [Test]
        public void ProductionRuntimeSourcesHaveNoUnityEditorDependency()
        {
            string root = Path.Combine(
                Directory.GetParent(Application.dataPath).FullName,
                "Assets",
                "Scripts",
                "PortableRuntimeV2");
            string[] files = Directory.GetFiles(root, "*.cs", SearchOption.TopDirectoryOnly);
            for (int i = 0; i < files.Length; i++)
                StringAssert.DoesNotContain("UnityEditor", File.ReadAllText(files[i]), files[i]);
        }

        [Test]
        public void CompactBridgeIsEditorOnlyAndHasNoPersistencePath()
        {
            string source = ReadSource(
                "Assets/Editor/PortableRuntimeV2/PortableRuntimeV2StageDR5BB1CompactQualification.cs");
            StringAssert.StartsWith("#if UNITY_EDITOR", source);
            StringAssert.DoesNotContain("SessionState", source);
            StringAssert.DoesNotContain("PlayerPrefs", source);
            StringAssert.DoesNotContain("JsonUtility", source);
            StringAssert.DoesNotContain("File.", source);
        }

        [Test]
        public void CompactResultExposesAllFourBoundedCaptureSummaries()
        {
            FieldInfo f0 = typeof(PortableRuntimeV2StageDR5BB1CompactResult).GetField("F0");
            FieldInfo f1 = typeof(PortableRuntimeV2StageDR5BB1CompactResult).GetField("F1");
            FieldInfo f2 = typeof(PortableRuntimeV2StageDR5BB1CompactResult).GetField("F2");
            FieldInfo g0 = typeof(PortableRuntimeV2StageDR5BB1CompactResult).GetField("G0");
            Assert.NotNull(f0);
            Assert.NotNull(f1);
            Assert.NotNull(f2);
            Assert.NotNull(g0);
            Assert.AreEqual(typeof(PortableRuntimeV2StageDR5BB1CompactFingerprintSummary), f0.FieldType);
            Assert.AreEqual(typeof(PortableRuntimeV2StageDR5BB1CompactFingerprintSummary), g0.FieldType);
        }

        [Test]
        public void FingerprintBridgeNeverUsesMutationCapableColliderMaterialGetter()
        {
            string fingerprint = ReadSource(
                "Assets/Editor/PortableRuntimeV2/PortableRuntimeV2StageDR4AStockFingerprint.cs");
            string compact = ReadSource(
                "Assets/Editor/PortableRuntimeV2/PortableRuntimeV2StageDR5BB1CompactQualification.cs");
            StringAssert.DoesNotContain("collider.material", fingerprint);
            StringAssert.DoesNotContain("collider.material", compact);
            StringAssert.Contains("collider.sharedMaterial", fingerprint);
            StringAssert.Contains("collider.sharedMaterial", compact);
        }

        [Test]
        public void SharedD5AMenuAndCompactBridgeUseTheSameValidationBody()
        {
            string d5a = ReadSource(
                "Assets/Editor/PortableRuntimeV2/PortableRuntimeV2StageDR5AEditorBridge.cs");
            string compact = ReadSource(
                "Assets/Editor/PortableRuntimeV2/PortableRuntimeV2StageDR5BB1CompactQualification.cs");
            StringAssert.Contains("TryValidateCurrent(out token, out error)", d5a);
            StringAssert.Contains("PortableRuntimeV2StageDR5AEditorBridge.TryValidateCurrent(", compact);
            StringAssert.Contains("PortableRuntimeV2StageDR4BEditorHarness.TryValidateCurrentTarget(out error)", d5a);
        }

        private static void AssertForbiddenMutation(Action<PortableRuntimeV2StageDR4AStockFingerprintRecord> mutate)
        {
            List<PortableRuntimeV2StageDR4AStockFingerprintRecord> before = MakeRecords(1);
            List<PortableRuntimeV2StageDR4AStockFingerprintRecord> after = CloneRecords(before);
            mutate(after[0]);
            PortableRuntimeV2StageDR5BB1CompactComparison summary = Compare(before, after);
            Assert.Greater(summary.ForbiddenDifferenceCount, 0);
        }

        private static PortableRuntimeV2StageDR5BB1CompactComparison Compare(
            IList<PortableRuntimeV2StageDR4AStockFingerprintRecord> before,
            IList<PortableRuntimeV2StageDR4AStockFingerprintRecord> after)
        {
            return PortableRuntimeV2StageDR5BB1CompactQualification.SummarizeForTests(
                PortableRuntimeV2StageDR4AStockFingerprint.CaptureSnapshot(before),
                PortableRuntimeV2StageDR4AStockFingerprint.CaptureSnapshot(after));
        }

        private static List<PortableRuntimeV2StageDR4AStockFingerprintRecord> MakeRecords(int count)
        {
            List<PortableRuntimeV2StageDR4AStockFingerprintRecord> result =
                new List<PortableRuntimeV2StageDR4AStockFingerprintRecord>(count);
            for (int i = 0; i < count; i++)
                result.Add(MakeRecord("fixture/" + i));
            return result;
        }

        private static PortableRuntimeV2StageDR4AStockFingerprintRecord MakeRecord(string identity)
        {
            return new PortableRuntimeV2StageDR4AStockFingerprintRecord
            {
                StableIdentity = identity,
                RendererState = "enabled=True",
                MeshIdentity = "mesh",
                MaterialBindingIdentity = "material",
                ColliderState = "collider",
                TransformSignature = "transform",
                SemanticMarkers = string.Empty,
                RecordKind = PortableRuntimeV2StageDR4AStockFingerprintRecordKind.Unknown,
            };
        }

        private static List<PortableRuntimeV2StageDR4AStockFingerprintRecord> CloneRecords(
            IList<PortableRuntimeV2StageDR4AStockFingerprintRecord> source)
        {
            List<PortableRuntimeV2StageDR4AStockFingerprintRecord> result =
                new List<PortableRuntimeV2StageDR4AStockFingerprintRecord>(source.Count);
            for (int i = 0; i < source.Count; i++)
                result.Add(source[i].Clone());
            return result;
        }

        private static string ReadSource(string relativePath)
        {
            return File.ReadAllText(Path.Combine(
                Directory.GetParent(Application.dataPath).FullName,
                relativePath.Replace('/', Path.DirectorySeparatorChar)));
        }

        private static int Count(string source, string value)
        {
            int count = 0;
            int offset = 0;
            while (true)
            {
                int index = source.IndexOf(value, offset, StringComparison.Ordinal);
                if (index < 0)
                    return count;
                count++;
                offset = index + value.Length;
            }
        }
    }
}
#endif
