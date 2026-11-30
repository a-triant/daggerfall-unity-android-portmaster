using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop.Utility;

namespace DaggerfallWorkshop.PortableRuntimeV2.Tests
{
    public class PortableRuntimeV2StageBContractTests
    {
        [Test]
        public void RejectsOutOfRangeIndex()
        {
            PortableRuntimeV2PageValidationInput input = MakeValidationInput();
            input.Geometry.Indices[0] = input.Geometry.Vertices.Length;

            string error;
            Assert.IsFalse(PortableRuntimeV2PageValidator.Validate(input, out error));
            StringAssert.Contains("out-of-range index", error);
        }

        [Test]
        public void RejectsNonFiniteVertex()
        {
            PortableRuntimeV2PageValidationInput input = MakeValidationInput();
            input.Geometry.Vertices[0] = new Vector3(float.NaN, 0, 0);

            string error;
            Assert.IsFalse(PortableRuntimeV2PageValidator.Validate(input, out error));
            StringAssert.Contains("non-finite", error);
        }

        [Test]
        public void RejectsHardCapOverflow()
        {
            PortableRuntimeV2PageValidationInput input = MakeValidationInput();
            input.HardVertexCeiling = 2;

            string error;
            Assert.IsFalse(PortableRuntimeV2PageValidator.Validate(input, out error));
            StringAssert.Contains("Initial or hard page capacity", error);
        }

        [Test]
        public void RejectsUnclassifiedSourceRecord()
        {
            PortableRuntimeV2PageValidationInput input = MakeValidationInput();
            input.Records[0].Classification = PortableRuntimeV2RecordClassification.Unclassified;

            string error;
            Assert.IsFalse(PortableRuntimeV2PageValidator.Validate(input, out error));
            StringAssert.Contains("unclassified", error);
        }

        [Test]
        public void RejectsDuplicateSourceTriangleCoverage()
        {
            PortableRuntimeV2PageValidationInput input = MakeValidationInput();
            input.Records[0].SourceTriangleCount = 2;
            input.Records[0].OutputTriangleCount = 2;
            input.Records[0].LegacyExpandedVertexCount = 6;
            input.Records[0].OutputIndexCount = 6;
            input.Geometry.Indices = new[] { 0, 1, 2, 0, 1, 2 };
            input.TriangleCoverage = new[]
            {
                input.TriangleCoverage[0],
                input.TriangleCoverage[0],
            };
            input.Manifest.TriangleCoverage = input.TriangleCoverage;
            input.Manifest.SourceTriangleCount = 2;
            input.Manifest.OutputTriangleCount = 2;
            input.Manifest.LegacyExpandedVertexCount = 6;
            input.Manifest.IndexCount = 6;
            input.Manifest.CanonicalPageHash = PortableRuntimeV2CanonicalHash.ComputePageHash(input.Manifest);
            input.ExpectedCanonicalPageHash = input.Manifest.CanonicalPageHash;

            string error;
            Assert.IsFalse(PortableRuntimeV2PageValidator.Validate(input, out error));
            StringAssert.Contains("duplicates", error);
        }

        [Test]
        public void RejectsCoverageForFallbackRecord()
        {
            PortableRuntimeV2PageValidationInput input = MakeValidationInput();
            PortableRuntimeV2RecordId fallbackId = new PortableRuntimeV2RecordId(
                PortableRuntimeV2RecordDomain.ExteriorRmb,
                1,
                2,
                3,
                4,
                5,
                7,
                7,
                0);
            input.Records = new[]
            {
                input.Records[0],
                new PortableRuntimeV2SourceRecordManifest
                {
                    RecordId = fallbackId,
                    Classification = PortableRuntimeV2RecordClassification.LegacyFallback,
                    ClassificationReason = "test fallback",
                    CanonicalSourceHash = 2,
                },
            };
            input.Manifest.Records = input.Records;
            input.Manifest.FallbackRecordCount = 1;
            input.Manifest.CanonicalPageHash = PortableRuntimeV2CanonicalHash.ComputePageHash(input.Manifest);
            input.ExpectedCanonicalPageHash = input.Manifest.CanonicalPageHash;
            input.TriangleCoverage[0] = new PortableRuntimeV2TriangleCoverage
            {
                RecordId = fallbackId,
                SourceTriangleOrdinal = 0,
                SourceSubmeshIndex = 0,
                OutputIndexStart = 0,
                OutputIndexCount = 3,
                Material = input.TriangleCoverage[0].Material,
            };

            string error;
            Assert.IsFalse(PortableRuntimeV2PageValidator.Validate(input, out error));
            StringAssert.Contains("source identity", error);
        }

        [Test]
        public void RejectsOutOfRangeSourceTriangleOrdinal()
        {
            PortableRuntimeV2PageValidationInput input = MakeValidationInput();
            input.TriangleCoverage[0] = new PortableRuntimeV2TriangleCoverage
            {
                RecordId = input.TriangleCoverage[0].RecordId,
                SourceTriangleOrdinal = 1,
                SourceSubmeshIndex = 0,
                OutputIndexStart = 0,
                OutputIndexCount = 3,
                Material = input.TriangleCoverage[0].Material,
            };

            string error;
            Assert.IsFalse(PortableRuntimeV2PageValidator.Validate(input, out error));
            StringAssert.Contains("source record triangle range", error);
        }

        [Test]
        public void RejectsInvalidBounds()
        {
            PortableRuntimeV2PageValidationInput input = MakeValidationInput();
            input.PageLocalBounds = PortableRuntimeV2Bounds.Invalid;

            string error;
            Assert.IsFalse(PortableRuntimeV2PageValidator.Validate(input, out error));
            StringAssert.Contains("bounds", error);
        }

        [Test]
        public void PlacementHelperMatchesStockExteriorFormula()
        {
            DFBlock.RmbSubRecord subRecord = new DFBlock.RmbSubRecord
            {
                XPos = 128,
                ZPos = 256,
                YRotation = 64,
            };
            DFBlock.RmbBlock3dObjectRecord obj = new DFBlock.RmbBlock3dObjectRecord
            {
                XPos = 16,
                YPos = 24,
                ZPos = 32,
                XRotation = 8,
                YRotation = 16,
                ZRotation = 32,
                XScale = 1.25f,
                YScale = 0.75f,
                ZScale = 2.0f,
            };

            Matrix4x4 expectedSubRecord = Matrix4x4.TRS(
                new Vector3(subRecord.XPos, 0, BlocksFile.RMBDimension - subRecord.ZPos) * MeshReader.GlobalScale,
                Quaternion.Euler(new Vector3(0, -subRecord.YRotation / BlocksFile.RotationDivisor, 0)),
                Vector3.one);
            Matrix4x4 expected = expectedSubRecord * Matrix4x4.TRS(
                new Vector3(obj.XPos, -obj.YPos, obj.ZPos) * MeshReader.GlobalScale,
                Quaternion.Euler(new Vector3(
                    -obj.XRotation / BlocksFile.RotationDivisor,
                    -obj.YRotation / BlocksFile.RotationDivisor,
                    -obj.ZRotation / BlocksFile.RotationDivisor)),
                RMBLayout.GetModelScaleVector(obj));

            Matrix4x4 actual = RMBLayout.GetExteriorModelMatrix(subRecord, obj);
            AssertMatrixApproximatelyEqual(expected, actual, 0.000001f);
        }

        private static PortableRuntimeV2PageValidationInput MakeValidationInput()
        {
            PortableRuntimeV2RecordId recordId = new PortableRuntimeV2RecordId(
                PortableRuntimeV2RecordDomain.ExteriorRmb,
                1,
                2,
                3,
                4,
                5,
                6,
                6,
                0);
            PortableRuntimeV2MaterialIdentity material = new PortableRuntimeV2MaterialIdentity
            {
                SubmeshIndex = 0,
                TextureArchive = 12,
                TextureRecord = 4,
                Frame = 0,
            };
            PortableRuntimeV2SourceRecordManifest record = new PortableRuntimeV2SourceRecordManifest
            {
                RecordId = recordId,
                CanonicalSourceHash = 1,
                Classification = PortableRuntimeV2RecordClassification.PageCandidate,
                ClassificationReason = "test",
                SourceModelId = 6,
                AuthoritativeTransform = Matrix4x4.identity,
                Winding = PortableRuntimeV2WindingResult.Valid,
                HasNegativeDeterminant = false,
                SourceTriangleCount = 1,
                OutputTriangleCount = 1,
                LegacyExpandedVertexCount = 3,
                OutputUniqueVertexCount = 3,
                OutputIndexStart = 0,
                OutputIndexCount = 3,
                SourceMaterials = new[] { material },
                SourceLocalBounds = new PortableRuntimeV2Bounds { Min = Vector3.zero, Max = Vector3.one },
                SourceWorldBounds = new PortableRuntimeV2Bounds { Min = Vector3.zero, Max = Vector3.one },
                OutputLocalBounds = new PortableRuntimeV2Bounds { Min = Vector3.zero, Max = Vector3.one },
                OutputWorldBounds = new PortableRuntimeV2Bounds { Min = Vector3.zero, Max = Vector3.one },
            };
            PortableRuntimeV2GenerationToken token = new PortableRuntimeV2GenerationToken(
                new WorldGenerationId(1),
                new VisibilityRevision(1));
            PortableRuntimeV2SourceRecordManifest[] records = new[] { record };
            PortableRuntimeV2PageManifest manifest = new PortableRuntimeV2PageManifest
            {
                TargetIdentity = "test/target",
                RmbBlockName = "TEST.RMB",
                BlockIndex = 4,
                PageIndex = 0,
                GenerationToken = token,
                PageLocalBounds = new PortableRuntimeV2Bounds { Min = Vector3.zero, Max = Vector3.one },
                PageWorldBounds = new PortableRuntimeV2Bounds { Min = Vector3.zero, Max = Vector3.one },
                Records = records,
                TriangleCoverage = new[]
                {
                    new PortableRuntimeV2TriangleCoverage
                    {
                        RecordId = recordId,
                        SourceTriangleOrdinal = 0,
                        SourceSubmeshIndex = 0,
                        OutputIndexStart = 0,
                        OutputIndexCount = 3,
                        Material = material,
                    },
                },
                CandidateRecordCount = 1,
                FallbackRecordCount = 0,
                RejectedRecordCount = 0,
                SourceTriangleCount = 1,
                OutputTriangleCount = 1,
                LegacyExpandedVertexCount = 3,
                OutputUniqueVertexCount = 3,
                IndexCount = 3,
                VertexLimit = PortableRuntimeV2StageBLimits.HardVertexCeiling,
                IndexLimit = PortableRuntimeV2StageBLimits.HardIndexCeiling,
                InitialVertexLimit = PortableRuntimeV2StageBLimits.InitialVertexTarget,
                InitialIndexLimit = PortableRuntimeV2StageBLimits.InitialIndexTarget,
                UsesUInt16Indices = true,
                CollisionAuthority = "Legacy",
            };
            manifest.CanonicalPageHash = PortableRuntimeV2CanonicalHash.ComputePageHash(manifest);
            return new PortableRuntimeV2PageValidationInput
            {
                Manifest = manifest,
                Geometry = new PortableRuntimeV2IndexedGeometry
                {
                    Vertices = new[]
                    {
                        new Vector3(0, 0, 0),
                        new Vector3(1, 0, 0),
                        new Vector3(0, 1, 0),
                    },
                    Normals = new[] { Vector3.forward, Vector3.forward, Vector3.forward },
                    UVs = new[] { Vector2.zero, Vector2.right, Vector2.up },
                    Indices = new[] { 0, 1, 2 },
                },
                PageLocalBounds = new PortableRuntimeV2Bounds { Min = Vector3.zero, Max = Vector3.one },
                PageWorldBounds = new PortableRuntimeV2Bounds { Min = Vector3.zero, Max = Vector3.one },
                Records = records,
                TriangleCoverage = manifest.TriangleCoverage,
                ExpectedCanonicalPageHash = manifest.CanonicalPageHash,
                ExpectedGenerationToken = token,
            };
        }

        private static void AssertMatrixApproximatelyEqual(Matrix4x4 expected, Matrix4x4 actual, float tolerance)
        {
            for (int row = 0; row < 4; row++)
            {
                for (int column = 0; column < 4; column++)
                    Assert.That(actual[row, column], Is.EqualTo(expected[row, column]).Within(tolerance));
            }
        }
    }
}
