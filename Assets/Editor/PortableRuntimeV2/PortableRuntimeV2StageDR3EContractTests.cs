#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;

using DaggerfallWorkshop;
using DaggerfallWorkshop.PortableRuntimeV2.Editor;
using DaggerfallWorkshop.Utility;

namespace DaggerfallWorkshop.PortableRuntimeV2.Tests
{
    public sealed class PortableRuntimeV2StageDR3EContractTests
    {
        [Test]
        public void StockPlacementUsesOneSharedTestableContract()
        {
            string harness = ReadSource("PortableRuntimeV2StageDR3CLiveShadowHarness.cs");
            StringAssert.Contains("GetExpectedStreamingBlockPosition", harness);
            StringAssert.Contains("BuildExpectedStreamingLocalToLocation", harness);
            StringAssert.Contains("2.0f * MeshReader.GlobalScale", harness);
            StringAssert.DoesNotContain("new Vector3(plan.LayoutX * RMBLayout.RMBSide, 0f", harness);
        }

        [Test]
        public void ExpectedXMatchesStockFormulaForEveryLayoutX()
        {
            for (int x = 0; x < 8; x++)
            {
                Vector3 position = PortableRuntimeV2StageDR3CLiveMapping.GetExpectedStreamingBlockPosition(0, 0, x, 0);
                Assert.AreEqual(x * RMBLayout.RMBSide, position.x, 0.00005f);
            }
        }

        [Test]
        public void ExpectedZMatchesStockFormulaForEveryLayoutY()
        {
            for (int y = 0; y < 8; y++)
            {
                Vector3 position = PortableRuntimeV2StageDR3CLiveMapping.GetExpectedStreamingBlockPosition(0, 0, 0, y);
                Assert.AreEqual(y * RMBLayout.RMBSide, position.z, 0.00005f);
            }
        }

        [Test]
        public void ExpectedYIsTheSourceAuthoritativeStreamingOffset()
        {
            Assert.AreEqual(0.05f, PortableRuntimeV2StageDR3CLiveMapping.StreamingBlockVerticalOffset, 0.000001f);
            Vector3 position = PortableRuntimeV2StageDR3CLiveMapping.GetExpectedStreamingBlockPosition(0, 0, 0, 0);
            Assert.AreEqual(0.05f, position.y, 0.000001f);
        }

        [Test]
        public void WallAa02AtOriginAcceptsCorrectStockPlacement()
        {
            List<PortableRuntimeV2StageDR3CPlacementObservation> observations = MakeFullObservations();
            PortableRuntimeV2StageDR3CPlacementValidation validation;
            string error;
            Assert.IsTrue(Validate(observations, out validation, out error), error);
            Assert.AreEqual("Daggerfall/Daggerfall/block(0,0)/WALLAA02.RMB", observations[0].RmbIdentity);
            Assert.AreEqual(30, validation.MappedCount);
        }

        [Test]
        public void FullEdgeCornerAcceptsCorrectStockPlacement()
        {
            List<PortableRuntimeV2StageDR3CPlacementObservation> observations = MakeFullObservations();
            observations[observations.Count - 1].LayoutX = 7;
            observations[observations.Count - 1].LayoutY = 7;
            observations[observations.Count - 1].RmbIdentity =
                PortableRuntimeV2StageDR3CLiveMapping.BuildRmbIdentity(7, 7, "EDGE.RMB");
            observations[observations.Count - 1].ExpectedLocalToLocation =
                PortableRuntimeV2StageDR3CLiveMapping.BuildExpectedStreamingLocalToLocation(0, 0, 7, 7);
            observations[observations.Count - 1].ActualLocalToLocation =
                observations[observations.Count - 1].ExpectedLocalToLocation;

            PortableRuntimeV2StageDR3CPlacementValidation validation;
            string error;
            Assert.IsTrue(Validate(observations, out validation, out error), error);
            Assert.AreEqual(30, validation.MappedCount);
        }

        [Test]
        public void InteriorTargetStillRejectsBeforePlacementMapping()
        {
            PortableRuntimeV2StageDR3CLiveTargetValidation validation;
            string error;
            Assert.IsFalse(PortableRuntimeV2StageDR3CLiveMapping.TryValidateCanonicalTarget(
                PortableRuntimeV2StageDR3CLiveMapping.CanonicalMapId,
                "Daggerfall",
                "Daggerfall",
                false,
                false,
                MakeCanonicalNames(),
                MakeBlocks(),
                MakeFullIdentities(),
                out validation,
                out error));
            StringAssert.Contains("interior", error);
        }

        [Test]
        public void XDisplacementBeyondToleranceRejects()
        {
            List<PortableRuntimeV2StageDR3CPlacementObservation> observations = MakeFullObservations();
            Matrix4x4 actual = observations[0].ActualLocalToLocation;
            actual.m03 += 0.02f;
            observations[0].ActualLocalToLocation = actual;
            AssertPlacementRejects(observations, "m03");
        }

        [Test]
        public void ZDisplacementBeyondToleranceRejects()
        {
            List<PortableRuntimeV2StageDR3CPlacementObservation> observations = MakeFullObservations();
            Matrix4x4 actual = observations[0].ActualLocalToLocation;
            actual.m23 += 0.02f;
            observations[0].ActualLocalToLocation = actual;
            AssertPlacementRejects(observations, "m23");
        }

        [Test]
        public void YSemanticDisplacementFromCorrectStockValueRejects()
        {
            List<PortableRuntimeV2StageDR3CPlacementObservation> observations = MakeFullObservations();
            Matrix4x4 actual = observations[0].ActualLocalToLocation;
            actual.m13 = 0f;
            observations[0].ActualLocalToLocation = actual;
            AssertPlacementRejects(observations, "m13");
            Assert.AreEqual(0.05f, observations[0].ExpectedLocalToLocation.m13, 0.000001f);
        }

        [Test]
        public void RotationMismatchRejects()
        {
            List<PortableRuntimeV2StageDR3CPlacementObservation> observations = MakeFullObservations();
            Vector3 position = observations[0].ExpectedLocalToLocation.GetColumn(3);
            observations[0].ActualLocalToLocation = Matrix4x4.TRS(
                position,
                Quaternion.Euler(0f, 90f, 0f),
                Vector3.one);
            AssertPlacementRejects(observations, "m00");
        }

        [Test]
        public void ScaleMismatchRejects()
        {
            List<PortableRuntimeV2StageDR3CPlacementObservation> observations = MakeFullObservations();
            Vector3 position = observations[0].ExpectedLocalToLocation.GetColumn(3);
            observations[0].ActualLocalToLocation = Matrix4x4.TRS(
                position,
                Quaternion.identity,
                new Vector3(2f, 1f, 1f));
            AssertPlacementRejects(observations, "m00");
        }

        [Test]
        public void NegativeDeterminantRejects()
        {
            List<PortableRuntimeV2StageDR3CPlacementObservation> observations = MakeFullObservations();
            Matrix4x4 actual = observations[0].ActualLocalToLocation;
            actual.m00 = -1f;
            observations[0].ActualLocalToLocation = actual;
            PortableRuntimeV2StageDR3CPlacementValidation validation;
            string error;
            Assert.IsFalse(Validate(observations, out validation, out error));
            Assert.AreEqual(1, validation.MirroredCount);
            Assert.IsTrue(validation.HasFailure);
            Assert.AreEqual("determinant", validation.FailedComponent);
        }

        [Test]
        public void NonFiniteMatrixRejects()
        {
            List<PortableRuntimeV2StageDR3CPlacementObservation> observations = MakeFullObservations();
            Matrix4x4 actual = observations[0].ActualLocalToLocation;
            actual.m03 = float.NaN;
            observations[0].ActualLocalToLocation = actual;
            PortableRuntimeV2StageDR3CPlacementValidation validation;
            string error;
            Assert.IsFalse(Validate(observations, out validation, out error));
            StringAssert.Contains("non-finite", error);
            Assert.AreEqual("non-finite", validation.FailedComponent);
        }

        [Test]
        public void NumericToleranceDoesNotSwallowTheSemantic005Offset()
        {
            Assert.Less(PortableRuntimeV2StageDR3CLiveMapping.PlacementTolerance, 0.05f);
            List<PortableRuntimeV2StageDR3CPlacementObservation> observations = MakeFullObservations();
            Matrix4x4 actual = observations[0].ActualLocalToLocation;
            actual.m13 += 0.05f;
            observations[0].ActualLocalToLocation = actual;
            AssertPlacementRejects(observations, "m13");
        }

        [Test]
        public void All64ExpectedPlacementsAreDeterministicAndFinite()
        {
            for (int y = 0; y < 8; y++)
                for (int x = 0; x < 8; x++)
                {
                    Matrix4x4 first = PortableRuntimeV2StageDR3CLiveMapping.BuildExpectedStreamingLocalToLocation(0, 0, x, y);
                    Matrix4x4 second = PortableRuntimeV2StageDR3CLiveMapping.BuildExpectedStreamingLocalToLocation(0, 0, x, y);
                    Assert.IsTrue(PortableRuntimeV2StageDR3CLiveMapping.IsFinite(first));
                    Assert.AreEqual(0f, PortableRuntimeV2StageDR3CLiveMapping.MaxComponentDelta(first, second));
                    Assert.AreEqual(1f, PortableRuntimeV2StageDR3CLiveMapping.LinearDeterminant(first), 0.000001f);
                }
        }

        [Test]
        public void All30FullExpectedPlacementsAreDeterministic()
        {
            List<PortableRuntimeV2StageDR3CPlacementObservation> observations = MakeFullObservations();
            for (int i = 0; i < observations.Count; i++)
            {
                Matrix4x4 expected = PortableRuntimeV2StageDR3CLiveMapping.BuildExpectedStreamingLocalToLocation(
                    0,
                    0,
                    observations[i].LayoutX,
                    observations[i].LayoutY);
                Assert.AreEqual(0f, PortableRuntimeV2StageDR3CLiveMapping.MaxComponentDelta(
                    expected,
                    observations[i].ExpectedLocalToLocation));
            }
        }

        [Test]
        public void FullMappingRemainsExactly30()
        {
            PortableRuntimeV2StageDR3CLiveTargetValidation validation;
            string error;
            Assert.IsTrue(PortableRuntimeV2StageDR3CLiveMapping.TryValidateCanonicalTarget(
                PortableRuntimeV2StageDR3CLiveMapping.CanonicalMapId,
                "Daggerfall",
                "Daggerfall",
                true,
                false,
                MakeCanonicalNames(),
                MakeBlocks(),
                MakeFullIdentities(),
                out validation,
                out error), error);
            Assert.AreEqual(30, validation.FullMappedCount);
        }

        [Test]
        public void PlacementValidationDoesNotAcquireMeshOrTextureResources()
        {
            int meshCount = Resources.FindObjectsOfTypeAll<Mesh>().Length;
            int textureCount = Resources.FindObjectsOfTypeAll<Texture2D>().Length;
            PortableRuntimeV2StageDR3CPlacementValidation validation;
            string error;
            Assert.IsTrue(Validate(MakeFullObservations(), out validation, out error), error);
            Assert.AreEqual(meshCount, Resources.FindObjectsOfTypeAll<Mesh>().Length);
            Assert.AreEqual(textureCount, Resources.FindObjectsOfTypeAll<Texture2D>().Length);
        }

        [Test]
        public void PlacementFailureRetainsBlockComponentDeltaAndMatrixEvidence()
        {
            List<PortableRuntimeV2StageDR3CPlacementObservation> observations = MakeFullObservations();
            Matrix4x4 actual = observations[0].ActualLocalToLocation;
            actual.m13 = 0f;
            observations[0].ActualLocalToLocation = actual;
            PortableRuntimeV2StageDR3CPlacementValidation validation;
            string error;
            Assert.IsFalse(Validate(observations, out validation, out error));
            Assert.IsTrue(validation.HasFailure);
            Assert.AreEqual(observations[0].RmbIdentity, validation.FailedRmbIdentity);
            Assert.AreEqual(0, validation.FailedLayoutX);
            Assert.AreEqual(0, validation.FailedLayoutY);
            Assert.AreEqual("m13", validation.FailedComponent);
            Assert.AreEqual(0.05f, validation.FailedDelta, 0.000001f);
            Assert.AreEqual(1f, validation.FailedDeterminant, 0.000001f);
            Assert.AreEqual(0.05f, validation.FailedExpectedPosition.y, 0.000001f);
            Assert.AreEqual(0f, validation.FailedActualPosition.y, 0.000001f);
            Assert.AreEqual(0.05f, validation.FailedExpectedMatrix.m13, 0.000001f);
            Assert.AreEqual(0f, validation.FailedActualMatrix.m13, 0.000001f);

            Assert.IsNotNull(typeof(PortableRuntimeV2StageDR3CLiveShadowSnapshot).GetField("PlacementFailureExpectedMatrix"));
            Assert.IsNotNull(typeof(PortableRuntimeV2StageDR3CLiveShadowSnapshot).GetField("PlacementFailureObservedMatrix"));
            Assert.IsNotNull(typeof(PortableRuntimeV2StageDR3CLiveShadowSnapshot).GetField("PlacementFailureComponent"));
            StringAssert.Contains("lastFailedTarget = captured", ReadSource("PortableRuntimeV2StageDR3CLiveShadowHarness.cs"));
        }

        [Test]
        public void SuccessfulValidationReportsCorrectedMaximumDelta()
        {
            List<PortableRuntimeV2StageDR3CPlacementObservation> observations = MakeFullObservations();
            Matrix4x4 actual = observations[0].ActualLocalToLocation;
            actual.m13 += 0.005f;
            observations[0].ActualLocalToLocation = actual;
            PortableRuntimeV2StageDR3CPlacementValidation validation;
            string error;
            Assert.IsTrue(Validate(observations, out validation, out error), error);
            Assert.AreEqual(0.005f, validation.MaximumComponentDelta, 0.000001f);
            Assert.IsFalse(validation.HasFailure);
        }

        [Test]
        public void FloatingOriginParentTranslationCancelsFromLocalContract()
        {
            Matrix4x4 local = PortableRuntimeV2StageDR3CLiveMapping.BuildExpectedStreamingLocalToLocation(0, 0, 7, 7);
            Matrix4x4 parent = Matrix4x4.TRS(new Vector3(130f, -12f, 42f), Quaternion.identity, Vector3.one);
            Matrix4x4 actualLocal = parent.inverse * (parent * local);
            Assert.AreEqual(0f, PortableRuntimeV2StageDR3CLiveMapping.MaxComponentDelta(local, actualLocal), 0.00001f);
        }

        [Test]
        public void VisibilityRevisionIsNotPartOfTheImmutablePlacementFormula()
        {
            string harness = ReadSource("PortableRuntimeV2StageDR3CLiveShadowHarness.cs");
            int start = harness.IndexOf("public static class PortableRuntimeV2StageDR3CLiveMapping", StringComparison.Ordinal);
            int end = harness.IndexOf("[Serializable]\n    public sealed class PortableRuntimeV2StageDR3CLiveShadowSnapshot", start, StringComparison.Ordinal);
            Assert.Greater(start, -1);
            Assert.Greater(end, start);
            StringAssert.DoesNotContain("VisibilityRevision", harness.Substring(start, end - start));
        }

        [Test]
        public void PayloadMetadataUsesTheCorrectedSharedPlacementContract()
        {
            string adapter = ReadSource("PortableRuntimeV2StageDR3AEditorAdapter.cs");
            StringAssert.Contains("BuildCanonicalRmbLocalToLocation", adapter);
            StringAssert.DoesNotContain("new Vector3(plan.LayoutX * RMBLayout.RMBSide, 0f", adapter);
        }

        [Test]
        public void GeometryRemainsRmbLocalAndBlockOffsetIsNotBakedIntoVertices()
        {
            string adapter = ReadSource("PortableRuntimeV2StageDR3AEditorAdapter.cs");
            StringAssert.Contains("unit.AuthoritativeTransform.MultiplyPoint3x4(modelData.Vertices[sourceIndex])", adapter);
            StringAssert.DoesNotContain("StreamingBlockVerticalOffset", adapter.Substring(
                adapter.IndexOf("List<Vector3> vertices", StringComparison.Ordinal),
                adapter.IndexOf("return new PortableRuntimeV2ExteriorH1PreparedPayload", StringComparison.Ordinal) -
                adapter.IndexOf("List<Vector3> vertices", StringComparison.Ordinal)));
        }

        [Test]
        public void T2ContractCountsRemainUnchanged()
        {
            Assert.AreEqual(512, PortableRuntimeV2ExteriorH1Contract.PageCap);
            Assert.AreEqual(30, PortableRuntimeV2ExteriorH1Contract.FullRmbCount);
            Assert.AreEqual(34, PortableRuntimeV2ExteriorH1Contract.PartialRmbCount);
            Assert.AreEqual(169, PortableRuntimeV2ExteriorH1Contract.FullStockCandidateBucketCount);
            Assert.AreEqual(123, PortableRuntimeV2ExteriorH1Contract.FullBindingCount);
        }

        [Test]
        public void SummerManifestRetainsExactD3AQualificationValues()
        {
            AssertManifest(PortableRuntimeV2ExteriorSeason.SummerEffective, "0x636B519553505850");
        }

        [Test]
        public void WinterManifestRetainsExactD3AQualificationValues()
        {
            AssertManifest(PortableRuntimeV2ExteriorSeason.Winter, "0xA8B55AFBDE20C9DB");
        }

        [Test]
        public void StockPlacementCorrectionStaysEditorOnlyAndDoesNotAddVisibleSubmission()
        {
            string harness = ReadSource("PortableRuntimeV2StageDR3CLiveShadowHarness.cs");
            StringAssert.Contains("#if UNITY_EDITOR", harness);
            StringAssert.DoesNotContain("new MeshRenderer", harness);
            StringAssert.DoesNotContain("Graphics.DrawMesh", harness);
            StringAssert.DoesNotContain("Renderer.enabled", harness);
        }

        private static void AssertManifest(PortableRuntimeV2ExteriorSeason season, string topologyHash)
        {
            PortableRuntimeV2StageDR3CAuthoritativeSeasonManifest manifest;
            string error;
            Assert.IsTrue(PortableRuntimeV2StageDR3CLiveManifestStore.TryLoad(season, out manifest, out error), error);
            Assert.AreEqual(30, manifest.FullRmbCount);
            Assert.AreEqual(34, manifest.PartialRmbCount);
            Assert.AreEqual(169, manifest.FullStockCandidateBuckets);
            Assert.AreEqual(574, manifest.FullCandidateUnits);
            Assert.AreEqual(10499, manifest.FullCandidateTriangles);
            Assert.AreEqual(123, manifest.FullBindingCount);
            Assert.AreEqual(99, manifest.FullAtlasBindingCount);
            Assert.AreEqual(24, manifest.FullNativeBindingCount);
            Assert.AreEqual(118, manifest.T2GlobalPageCount);
            Assert.AreEqual(14, manifest.ReferencedPageCount);
            Assert.AreEqual(topologyHash, manifest.T2TopologyHash);
            Assert.AreEqual(20708278L, manifest.FullOnlyTotalBytes);
        }

        private static void AssertPlacementRejects(
            IList<PortableRuntimeV2StageDR3CPlacementObservation> observations,
            string component)
        {
            PortableRuntimeV2StageDR3CPlacementValidation validation;
            string error;
            Assert.IsFalse(Validate(observations, out validation, out error));
            Assert.IsTrue(validation.HasFailure, error);
            Assert.AreEqual(component, validation.FailedComponent);
            Assert.Greater(validation.FailedDelta, PortableRuntimeV2StageDR3CLiveMapping.PlacementTolerance);
        }

        private static bool Validate(
            IList<PortableRuntimeV2StageDR3CPlacementObservation> observations,
            out PortableRuntimeV2StageDR3CPlacementValidation validation,
            out string error)
        {
            return PortableRuntimeV2StageDR3CLiveMapping.TryValidatePlacements(
                observations,
                PortableRuntimeV2StageDR3CLiveMapping.PlacementTolerance,
                out validation,
                out error);
        }

        private static List<PortableRuntimeV2StageDR3CPlacementObservation> MakeFullObservations()
        {
            List<PortableRuntimeV2StageDR3CPlacementObservation> observations =
                new List<PortableRuntimeV2StageDR3CPlacementObservation>();
            for (int i = 0; i < PortableRuntimeV2ExteriorH1Contract.FullRmbCount; i++)
            {
                int x = i % 8;
                int y = i / 8;
                string blockName = i == 0 ? "WALLAA02.RMB" : "FULL" + i.ToString("00") + ".RMB";
                Matrix4x4 matrix = PortableRuntimeV2StageDR3CLiveMapping.BuildExpectedStreamingLocalToLocation(0, 0, x, y);
                observations.Add(new PortableRuntimeV2StageDR3CPlacementObservation
                {
                    RmbIdentity = PortableRuntimeV2StageDR3CLiveMapping.BuildRmbIdentity(x, y, blockName),
                    LayoutX = x,
                    LayoutY = y,
                    ExpectedLocalToLocation = matrix,
                    ActualLocalToLocation = matrix,
                });
            }
            return observations;
        }

        private static List<PortableRuntimeV2StageDR3CLiveRmbRecord> MakeBlocks()
        {
            List<PortableRuntimeV2StageDR3CLiveRmbRecord> blocks =
                new List<PortableRuntimeV2StageDR3CLiveRmbRecord>();
            string[] names = MakeCanonicalNames();
            for (int y = 0; y < 8; y++)
                for (int x = 0; x < 8; x++)
                    blocks.Add(new PortableRuntimeV2StageDR3CLiveRmbRecord
                    {
                        BlockName = names[y * 8 + x],
                        LayoutX = x,
                        LayoutY = y,
                        LocalToLocation = PortableRuntimeV2StageDR3CLiveMapping.BuildExpectedStreamingLocalToLocation(0, 0, x, y),
                    });
            return blocks;
        }

        private static string[] MakeCanonicalNames()
        {
            string[] names = new string[64];
            for (int y = 0; y < 8; y++)
                for (int x = 0; x < 8; x++)
                    names[y * 8 + x] = string.Format("BLOCK{0:00}{1:00}.RMB", x, y);
            return names;
        }

        private static List<string> MakeFullIdentities()
        {
            List<string> identities = new List<string>();
            List<PortableRuntimeV2StageDR3CLiveRmbRecord> blocks = MakeBlocks();
            for (int i = 0; i < PortableRuntimeV2ExteriorH1Contract.FullRmbCount; i++)
                identities.Add(blocks[i].RmbIdentity);
            return identities;
        }

        private static string ReadSource(string fileName)
        {
            string root = Directory.GetParent(Application.dataPath).FullName;
            return File.ReadAllText(Path.Combine(root, "Assets/Editor/PortableRuntimeV2/" + fileName));
        }
    }
}
#endif
