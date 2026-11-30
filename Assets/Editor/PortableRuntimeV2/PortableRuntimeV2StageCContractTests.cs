using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2.Tests
{
    public class PortableRuntimeV2StageCContractTests
    {
        [Test]
        public void RejectsMissingSourceRecord()
        {
            PortableRuntimeV2PageValidationInput input = MakeValidationInput();
            input.Records = new PortableRuntimeV2SourceRecordManifest[0];
            input.TriangleCoverage = new PortableRuntimeV2TriangleCoverage[0];
            input.Manifest.Records = input.Records;
            input.Manifest.TriangleCoverage = input.TriangleCoverage;

            AssertRejects(input, "Manifest or triangle coverage is missing");
        }

        [Test]
        public void RejectsDuplicatedSourceIdentity()
        {
            PortableRuntimeV2PageValidationInput input = MakeValidationInput();
            input.Records = new[] { input.Records[0], CloneRecord(input.Records[0]) };
            input.Manifest.Records = input.Records;
            input.Manifest.CandidateRecordCount = 2;
            input.Manifest.SourceTriangleCount = 2;
            input.Manifest.OutputTriangleCount = 2;
            input.Manifest.LegacyExpandedVertexCount = 6;
            input.Manifest.OutputUniqueVertexCount = 6;
            input.Manifest.IndexCount = 6;
            input.Geometry = MakeTwoTriangleGeometry();
            input.Manifest.CanonicalPageHash = PortableRuntimeV2CanonicalHash.ComputePageHash(input.Manifest);
            input.ExpectedCanonicalPageHash = input.Manifest.CanonicalPageHash;

            AssertRejects(input, "duplicated");
        }

        [Test]
        public void RejectsMissingCandidateTriangleCoverage()
        {
            PortableRuntimeV2PageValidationInput input = MakeValidationInput();
            input.TriangleCoverage = new PortableRuntimeV2TriangleCoverage[0];
            input.Manifest.TriangleCoverage = input.TriangleCoverage;

            AssertRejects(input, "Triangle coverage count");
        }

        [Test]
        public void RejectsOverlappingOutputCoverageRanges()
        {
            PortableRuntimeV2PageValidationInput input = MakeValidationInput();
            PortableRuntimeV2SourceRecordManifest second = CloneRecord(input.Records[0]);
            second.RecordId = new PortableRuntimeV2RecordId(
                PortableRuntimeV2RecordDomain.ExteriorRmb,
                1,
                2,
                3,
                4,
                5,
                7,
                7,
                0);
            second.CanonicalSourceHash = 2;
            input.Records = new[] { input.Records[0], second };
            input.Manifest.Records = input.Records;
            input.Manifest.CandidateRecordCount = 2;
            input.Manifest.SourceTriangleCount = 2;
            input.Manifest.OutputTriangleCount = 2;
            input.Manifest.LegacyExpandedVertexCount = 6;
            input.Manifest.OutputUniqueVertexCount = 6;
            input.Manifest.IndexCount = 6;
            input.Geometry = MakeTwoTriangleGeometry();
            input.TriangleCoverage = new[]
            {
                input.TriangleCoverage[0],
                new PortableRuntimeV2TriangleCoverage
                {
                    RecordId = second.RecordId,
                    SourceTriangleOrdinal = 0,
                    SourceSubmeshIndex = 0,
                    OutputIndexStart = 0,
                    OutputIndexCount = 3,
                    Material = second.SourceMaterials[0],
                },
            };
            input.Manifest.TriangleCoverage = input.TriangleCoverage;
            input.Manifest.CanonicalPageHash = PortableRuntimeV2CanonicalHash.ComputePageHash(input.Manifest);
            input.ExpectedCanonicalPageHash = input.Manifest.CanonicalPageHash;

            AssertRejects(input, "coverage ranges overlap");
        }

        [Test]
        public void RejectsGeometryAssignedToFallbackRecord()
        {
            PortableRuntimeV2PageValidationInput input = MakeValidationInput();
            input.Records[0].Classification = PortableRuntimeV2RecordClassification.LegacyFallback;
            input.Records[0].ClassificationReason = "test fallback";
            input.Manifest.CandidateRecordCount = 0;
            input.Manifest.FallbackRecordCount = 1;
            input.Manifest.CanonicalPageHash = PortableRuntimeV2CanonicalHash.ComputePageHash(input.Manifest);
            input.ExpectedCanonicalPageHash = input.Manifest.CanonicalPageHash;

            AssertRejects(input, "Fallback/rejected record unexpectedly owns page geometry");
        }

        [Test]
        public void RejectsNonFiniteNormal()
        {
            PortableRuntimeV2PageValidationInput input = MakeValidationInput();
            input.Geometry.Normals[0] = new Vector3(float.PositiveInfinity, 0, 0);

            AssertRejects(input, "non-finite");
        }

        [Test]
        public void RejectsNonFiniteUv()
        {
            PortableRuntimeV2PageValidationInput input = MakeValidationInput();
            input.Geometry.UVs[0] = new Vector2(float.NaN, 0);

            AssertRejects(input, "non-finite");
        }

        [Test]
        public void RejectsMalformedIndexCount()
        {
            PortableRuntimeV2PageValidationInput input = MakeValidationInput();
            input.Geometry.Indices = new[] { 0, 1 };
            input.Manifest.IndexCount = 2;

            AssertRejects(input, "triangle alignment");
        }

        [Test]
        public void RejectsEmptyGeometry()
        {
            PortableRuntimeV2PageValidationInput input = MakeValidationInput();
            input.Geometry = new PortableRuntimeV2IndexedGeometry
            {
                Vertices = new Vector3[0],
                Normals = new Vector3[0],
                UVs = new Vector2[0],
                Indices = new int[0],
            };

            AssertRejects(input, "empty");
        }

        [Test]
        public void RejectsInvertedBounds()
        {
            PortableRuntimeV2PageValidationInput input = MakeValidationInput();
            PortableRuntimeV2Bounds invalid = new PortableRuntimeV2Bounds
            {
                Min = Vector3.one,
                Max = Vector3.zero,
            };
            input.PageLocalBounds = invalid;
            input.PageWorldBounds = invalid;
            input.Manifest.PageLocalBounds = invalid;
            input.Manifest.PageWorldBounds = invalid;

            AssertRejects(input, "bounds");
        }

        [Test]
        public void RejectsMissingMaterialIdentity()
        {
            PortableRuntimeV2PageValidationInput input = MakeValidationInput();
            input.Records[0].SourceMaterials[0] = new PortableRuntimeV2MaterialIdentity();

            AssertRejects(input, "material identity");
        }

        [Test]
        public void RejectsCanonicalPageHashMismatch()
        {
            PortableRuntimeV2PageValidationInput input = MakeValidationInput();
            input.ExpectedCanonicalPageHash++;

            AssertRejects(input, "Canonical page identity/hash");
        }

        [Test]
        public void RejectsMirroredCandidatePromotion()
        {
            PortableRuntimeV2PageValidationInput input = MakeValidationInput();
            input.Records[0].HasNegativeDeterminant = true;
            input.Records[0].Winding = PortableRuntimeV2WindingResult.Mismatch;

            AssertRejects(input, "winding/parity");
        }

        [Test]
        public void RejectsInitialCapacityOverflow()
        {
            PortableRuntimeV2PageValidationInput input = MakeValidationInput();
            input.InitialVertexTarget = 2;

            AssertRejects(input, "Initial page capacity");
        }

        [Test]
        public void RejectsZeroCandidatePage()
        {
            PortableRuntimeV2PageValidationInput input = MakeValidationInput();
            input.Records[0].Classification = PortableRuntimeV2RecordClassification.LegacyFallback;
            input.Records[0].ClassificationReason = "unsupported test record";
            input.Records[0].OutputTriangleCount = 0;
            input.Records[0].OutputIndexStart = 0;
            input.Records[0].OutputIndexCount = 0;
            input.Records[0].OutputUniqueVertexCount = 0;
            input.Records[0].OutputLocalBounds = PortableRuntimeV2Bounds.Invalid;
            input.Records[0].OutputWorldBounds = PortableRuntimeV2Bounds.Invalid;
            input.Manifest.CandidateRecordCount = 0;
            input.Manifest.FallbackRecordCount = 1;
            input.Manifest.OutputTriangleCount = 0;
            input.Manifest.OutputUniqueVertexCount = 0;
            input.Manifest.IndexCount = 0;
            input.Manifest.TriangleCoverage = new PortableRuntimeV2TriangleCoverage[0];
            input.TriangleCoverage = input.Manifest.TriangleCoverage;
            input.Manifest.CanonicalPageHash = PortableRuntimeV2CanonicalHash.ComputePageHash(input.Manifest);
            input.ExpectedCanonicalPageHash = input.Manifest.CanonicalPageHash;

            AssertRejects(input, "no PageCandidate");
        }

        [Test]
        public void RejectsStaleExactGenerationRevision()
        {
            PortableRuntimeV2PageValidationInput input = MakeValidationInput();
            input.ExpectedGenerationToken = new PortableRuntimeV2GenerationToken(
                new WorldGenerationId(1),
                new VisibilityRevision(2));

            AssertRejects(input, "generation token");
        }

        [Test]
        public void FailedAtomicPublishRetainsCurrentPage()
        {
            PortableRuntimeV2AtomicPageSlot<string> slot = new PortableRuntimeV2AtomicPageSlot<string>();
            string error;
            Assert.IsTrue(slot.TryPublish("current", delegate (string value) { return true; }, out error));
            Assert.IsFalse(slot.TryPublish("invalid replacement", delegate (string value) { return false; }, out error));
            Assert.AreEqual("current", slot.Current);
            StringAssert.Contains("current page was retained", error);
        }

        [Test]
        public void SuppressionBarrierClosesForMixedCandidateAndFallbackRenderer()
        {
            PortableRuntimeV2PageValidationInput input = MakeValidationInputWithFallback();
            PortableRuntimeV2LegacyRendererBinding binding = new PortableRuntimeV2LegacyRendererBinding
            {
                RendererIdentity = "CombinedModels",
                HasExactSourceOwnership = true,
                SourceRecordIds = new[] { input.Records[0].RecordId, input.Records[1].RecordId },
            };

            PortableRuntimeV2SuppressionDecision decision = PortableRuntimeV2LegacySuppressionBarrier.Evaluate(
                input,
                input.ExpectedGenerationToken,
                true,
                binding);

            Assert.AreEqual(PortableRuntimeV2SuppressionBarrierState.MixedLegacyFallbackOwnership, decision.State);
            Assert.IsFalse(decision.CanSuppress);
        }

        [Test]
        public void SuppressionBarrierClosesWhenRendererGranularityIsUnknown()
        {
            PortableRuntimeV2PageValidationInput input = MakeValidationInput();
            PortableRuntimeV2SuppressionDecision decision = PortableRuntimeV2LegacySuppressionBarrier.Evaluate(
                input,
                input.ExpectedGenerationToken,
                true,
                new PortableRuntimeV2LegacyRendererBinding
                {
                    RendererIdentity = "CombinedModels",
                    HasExactSourceOwnership = false,
                    SourceRecordIds = null,
                });

            Assert.AreEqual(PortableRuntimeV2SuppressionBarrierState.UnsafeRendererGranularity, decision.State);
            Assert.IsFalse(decision.CanSuppress);
        }

        [Test]
        public void RendererOnlySuppressionAndRollbackDoNotTouchOtherAuthority()
        {
            FakeVisualOwner owner = new FakeVisualOwner();
            PortableRuntimeV2LegacyRendererBinding binding = new PortableRuntimeV2LegacyRendererBinding
            {
                RendererIdentity = owner.RendererIdentity,
                HasExactSourceOwnership = true,
                SourceRecordIds = new[] { MakeValidationInput().Records[0].RecordId },
                VisualOwner = owner,
            };
            PortableRuntimeV2SuppressionDecision decision = new PortableRuntimeV2SuppressionDecision
            {
                State = PortableRuntimeV2SuppressionBarrierState.Ready,
                Reason = "test ready",
            };

            bool previousGameObjectActive = owner.GameObjectActive;
            bool previousColliderEnabled = owner.ColliderEnabled;
            bool previousScriptsEnabled = owner.GameplayScriptsEnabled;
            string error;
            Assert.IsTrue(PortableRuntimeV2LegacySuppressionBarrier.TrySuppressRendererOnly(decision, binding, out error));
            Assert.IsFalse(owner.RendererEnabled);
            Assert.AreEqual(previousGameObjectActive, owner.GameObjectActive);
            Assert.AreEqual(previousColliderEnabled, owner.ColliderEnabled);
            Assert.AreEqual(previousScriptsEnabled, owner.GameplayScriptsEnabled);
            Assert.IsTrue(PortableRuntimeV2LegacySuppressionBarrier.RestoreRendererOnly(binding, true, out error));
            Assert.IsTrue(owner.RendererEnabled);
        }

        private static PortableRuntimeV2PageValidationInput MakeValidationInput()
        {
            PortableRuntimeV2GenerationToken token = new PortableRuntimeV2GenerationToken(
                new WorldGenerationId(1),
                new VisibilityRevision(1));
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
                ClassificationReason = "test candidate",
                SourceModelId = 6,
                SourcePlacementIndex = 0,
                AuthoritativeTransform = Matrix4x4.identity,
                HasNegativeDeterminant = false,
                Winding = PortableRuntimeV2WindingResult.Valid,
                SourceTriangleCount = 1,
                OutputTriangleCount = 1,
                LegacyExpandedVertexCount = 3,
                OutputUniqueVertexCount = 3,
                SourceLocalBounds = new PortableRuntimeV2Bounds { Min = Vector3.zero, Max = Vector3.one },
                SourceWorldBounds = new PortableRuntimeV2Bounds { Min = Vector3.zero, Max = Vector3.one },
                OutputLocalBounds = new PortableRuntimeV2Bounds { Min = Vector3.zero, Max = Vector3.one },
                OutputWorldBounds = new PortableRuntimeV2Bounds { Min = Vector3.zero, Max = Vector3.one },
                SourceMaterials = new[] { material },
                OutputIndexStart = 0,
                OutputIndexCount = 3,
            };
            PortableRuntimeV2SourceRecordManifest[] records = new[] { record };
            PortableRuntimeV2TriangleCoverage[] coverage = new[]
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
            };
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
                TriangleCoverage = coverage,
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
                PageLocalBounds = manifest.PageLocalBounds,
                PageWorldBounds = manifest.PageWorldBounds,
                Records = records,
                TriangleCoverage = coverage,
                ExpectedCanonicalPageHash = manifest.CanonicalPageHash,
                ExpectedGenerationToken = token,
            };
        }

        private static PortableRuntimeV2PageValidationInput MakeValidationInputWithFallback()
        {
            PortableRuntimeV2PageValidationInput input = MakeValidationInput();
            PortableRuntimeV2SourceRecordManifest fallback = CloneRecord(input.Records[0]);
            fallback.RecordId = new PortableRuntimeV2RecordId(
                PortableRuntimeV2RecordDomain.ExteriorRmb,
                1,
                2,
                3,
                4,
                6,
                8,
                8,
                0);
            fallback.CanonicalSourceHash = 2;
            fallback.Classification = PortableRuntimeV2RecordClassification.LegacyFallback;
            fallback.ClassificationReason = "door semantics";
            fallback.OutputTriangleCount = 0;
            fallback.OutputIndexStart = 0;
            fallback.OutputIndexCount = 0;
            fallback.OutputUniqueVertexCount = 0;
            fallback.OutputLocalBounds = PortableRuntimeV2Bounds.Invalid;
            fallback.OutputWorldBounds = PortableRuntimeV2Bounds.Invalid;
            input.Records = new[] { input.Records[0], fallback };
            input.Manifest.Records = input.Records;
            input.Manifest.FallbackRecordCount = 1;
            input.Manifest.CanonicalPageHash = PortableRuntimeV2CanonicalHash.ComputePageHash(input.Manifest);
            input.ExpectedCanonicalPageHash = input.Manifest.CanonicalPageHash;
            return input;
        }

        private static PortableRuntimeV2SourceRecordManifest CloneRecord(PortableRuntimeV2SourceRecordManifest source)
        {
            return new PortableRuntimeV2SourceRecordManifest
            {
                RecordId = source.RecordId,
                CanonicalSourceHash = source.CanonicalSourceHash,
                Classification = source.Classification,
                ClassificationReason = source.ClassificationReason,
                SourceModelId = source.SourceModelId,
                SourcePlacementIndex = source.SourcePlacementIndex,
                AuthoritativeTransform = source.AuthoritativeTransform,
                HasNegativeDeterminant = source.HasNegativeDeterminant,
                Winding = source.Winding,
                SourceTriangleCount = source.SourceTriangleCount,
                OutputTriangleCount = source.OutputTriangleCount,
                LegacyExpandedVertexCount = source.LegacyExpandedVertexCount,
                OutputUniqueVertexCount = source.OutputUniqueVertexCount,
                SourceLocalBounds = source.SourceLocalBounds,
                SourceWorldBounds = source.SourceWorldBounds,
                OutputLocalBounds = source.OutputLocalBounds,
                OutputWorldBounds = source.OutputWorldBounds,
                SourceMaterials = source.SourceMaterials,
                OutputIndexStart = source.OutputIndexStart,
                OutputIndexCount = source.OutputIndexCount,
            };
        }

        private static PortableRuntimeV2IndexedGeometry MakeTwoTriangleGeometry()
        {
            return new PortableRuntimeV2IndexedGeometry
            {
                Vertices = new[]
                {
                    new Vector3(0, 0, 0), new Vector3(1, 0, 0), new Vector3(0, 1, 0),
                    new Vector3(0, 0, 0), new Vector3(1, 0, 0), new Vector3(0, 1, 0),
                },
                Normals = new[]
                {
                    Vector3.forward, Vector3.forward, Vector3.forward,
                    Vector3.forward, Vector3.forward, Vector3.forward,
                },
                UVs = new[]
                {
                    Vector2.zero, Vector2.right, Vector2.up,
                    Vector2.zero, Vector2.right, Vector2.up,
                },
                Indices = new[] { 0, 1, 2, 3, 4, 5 },
            };
        }

        private static void AssertRejects(PortableRuntimeV2PageValidationInput input, string expectedText)
        {
            string error;
            Assert.IsFalse(PortableRuntimeV2PageValidator.Validate(input, out error));
            StringAssert.Contains(expectedText, error);
        }

        private sealed class FakeVisualOwner : IPortableRuntimeV2LegacyVisualOwner
        {
            public string RendererIdentity { get { return "fake-renderer"; } }
            public bool RendererEnabled { get; set; } = true;
            public bool GameObjectActive { get; private set; } = true;
            public bool ColliderEnabled { get; private set; } = true;
            public bool GameplayScriptsEnabled { get; private set; } = true;
        }
    }
}
