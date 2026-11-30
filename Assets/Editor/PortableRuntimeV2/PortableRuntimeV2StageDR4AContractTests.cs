#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using DaggerfallWorkshop.PortableRuntimeV2.Editor;
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2.Tests
{
    public sealed class PortableRuntimeV2StageDR4AContractTests
    {
        [Test]
        public void StockFingerprintIsIndependentOfEnumerationOrder()
        {
            List<PortableRuntimeV2StageDR4AStockFingerprintRecord> records = MakeRecords();
            string first = PortableRuntimeV2StageDR4AStockFingerprint.BuildDigest(records);
            records.Reverse();
            string reversed = PortableRuntimeV2StageDR4AStockFingerprint.BuildDigest(records);
            Assert.AreEqual(first, reversed);
        }

        [Test]
        public void StockFingerprintRejectsDuplicateStableIdentity()
        {
            List<PortableRuntimeV2StageDR4AStockFingerprintRecord> records = MakeRecords();
            records.Add(records[0].Clone());
            Assert.Throws<ArgumentException>(() =>
                PortableRuntimeV2StageDR4AStockFingerprint.BuildDigest(records));
        }

        [Test]
        public void StockFingerprintIncludesRendererState()
        {
            AssertMutationChangesDigest(record => record.RendererState = "enabled=false");
        }

        [Test]
        public void StockFingerprintIncludesMeshIdentity()
        {
            AssertMutationChangesDigest(record => record.MeshIdentity = "mesh-mutated");
        }

        [Test]
        public void StockFingerprintIncludesMaterialBindings()
        {
            AssertMutationChangesDigest(record => record.MaterialBindingIdentity = "material-mutated");
        }

        [Test]
        public void StockFingerprintIncludesColliderState()
        {
            AssertMutationChangesDigest(record => record.ColliderState = "collider-mutated");
        }

        [Test]
        public void StockFingerprintIncludesTransform()
        {
            AssertMutationChangesDigest(record => record.TransformSignature = "transform-mutated");
        }

        [Test]
        public void StockFingerprintIncludesSemanticMarkers()
        {
            AssertMutationChangesDigest(record => record.SemanticMarkers = "semantic-mutated");
        }

        [Test]
        public void CandidateShaderDeclaresTheExplicitOpaqueRasterState()
        {
            string source = ReadSource("Assets/Shaders/PortableRuntimeV2ExteriorOpaque.shader");
            StringAssert.Contains("Shader \"PortableRuntimeV2/ExteriorOpaque\"", source);
            StringAssert.Contains("RenderType\" = \"Opaque\"", source);
            StringAssert.Contains("Queue\" = \"Geometry\"", source);
            StringAssert.Contains("Cull Back", source);
            StringAssert.Contains("ZWrite On", source);
            StringAssert.Contains("ZTest LEqual", source);
            StringAssert.Contains("Blend Off", source);
            StringAssert.Contains("ColorMask RGBA", source);
            StringAssert.Contains("#pragma surface surf BlinnPhong vertex:vert", source);
            StringAssert.DoesNotContain("frac(", source);
            StringAssert.DoesNotContain("fmod(", source);
        }

        [Test]
        public void ProofReconcilesBothSeasonalManifestPopulations()
        {
            PortableRuntimeV2StageDR4AResult result = RequireMeasuredResult();
            Assert.IsTrue(result.SourceContractPassed);
            Assert.IsTrue(result.T2RepresentationPassed);
            Assert.AreEqual(29, result.SummerIdentityCount);
            Assert.AreEqual(29, result.WinterIdentityCount);
            Assert.AreEqual(28, result.SummerAtlasIdentityCount);
            Assert.AreEqual(28, result.WinterAtlasIdentityCount);
            Assert.AreEqual(1, result.SummerNativeIdentityCount);
            Assert.AreEqual(1, result.WinterNativeIdentityCount);
            Assert.AreEqual(58, result.FullIdentityRasterCases);
            Assert.AreEqual(32, result.FullManifestIdentityCount);
        }

        [Test]
        public void ProofIsPixelExactAndHasVisibleCoverage()
        {
            PortableRuntimeV2StageDR4AResult result = RequireMeasuredResult();
            Assert.IsTrue(result.FixtureRasterExact);
            Assert.IsTrue(result.FullPopulationRasterExact);
            Assert.IsTrue(result.FogRasterExact);
            Assert.IsTrue(result.CullRasterExact);
            Assert.IsTrue(result.DepthRasterExact);
            Assert.AreEqual(0, result.FixtureDifferentPixels);
            Assert.AreEqual(0, result.FullDifferentPixels);
            Assert.AreEqual(0, result.MaximumChannelError);
            Assert.Greater(result.FullPopulationNonClearCases, 0);
        }

        [Test]
        public void ProofCompilesStockAndCandidateForBothRequestedBackends()
        {
            PortableRuntimeV2StageDR4AResult result = RequireMeasuredResult();
            Assert.IsTrue(result.D3D11StockNoErrors);
            Assert.IsTrue(result.D3D11CandidateNoErrors);
            Assert.IsTrue(result.GLES3StockNoErrors);
            Assert.IsTrue(result.GLES3CandidateNoErrors);
            Assert.AreEqual(0, result.D3D11StockErrors + result.D3D11CandidateErrors);
            Assert.AreEqual(0, result.GLES3StockErrors + result.GLES3CandidateErrors);
            Assert.AreEqual(4, result.StockPassCount);
            Assert.AreEqual(4, result.CandidatePassCount);
        }

        [Test]
        public void ProofRemainsStoppedAndFingerprintSelfCheckPassed()
        {
            PortableRuntimeV2StageDR4AResult result = RequireMeasuredResult();
            Assert.IsTrue(result.PlayModeOff);
            Assert.IsTrue(result.StockFingerprintHelperPassed);
            Assert.IsTrue(result.Passed, string.Join(" | ", result.Failures.ToArray()));
        }

        private static PortableRuntimeV2StageDR4AResult RequireMeasuredResult()
        {
            PortableRuntimeV2StageDR4AResult result =
                PortableRuntimeV2StageDR4AEquivalence.LastResult;
            Assert.IsNotNull(result, "Run the stopped-mode D-R4A proof before the contract tests.");
            return result;
        }

        private static void AssertMutationChangesDigest(
            Action<PortableRuntimeV2StageDR4AStockFingerprintRecord> mutation)
        {
            List<PortableRuntimeV2StageDR4AStockFingerprintRecord> records = MakeRecords();
            string baseline = PortableRuntimeV2StageDR4AStockFingerprint.BuildDigest(records);
            mutation(records[0]);
            string changed = PortableRuntimeV2StageDR4AStockFingerprint.BuildDigest(records);
            Assert.AreNotEqual(baseline, changed);
        }

        private static List<PortableRuntimeV2StageDR4AStockFingerprintRecord> MakeRecords()
        {
            return new List<PortableRuntimeV2StageDR4AStockFingerprintRecord>
            {
                MakeRecord("rmb/a", "mesh-a", "materials-a", "collider-a", "transform-a", "semantic-a"),
                MakeRecord("rmb/b", "mesh-b", "materials-b", "collider-b", "transform-b", "semantic-b"),
            };
        }

        private static PortableRuntimeV2StageDR4AStockFingerprintRecord MakeRecord(
            string identity,
            string mesh,
            string materials,
            string collider,
            string transform,
            string semantic)
        {
            return new PortableRuntimeV2StageDR4AStockFingerprintRecord
            {
                StableIdentity = identity,
                RendererState = "enabled=true;shadow=Off;receive=false",
                MeshIdentity = mesh,
                MaterialBindingIdentity = materials,
                ColliderState = collider,
                TransformSignature = transform,
                SemanticMarkers = semantic,
            };
        }

        private static string ReadSource(string relativePath)
        {
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            return File.ReadAllText(Path.Combine(projectRoot, relativePath.Replace('/', Path.DirectorySeparatorChar)));
        }
    }
}
#endif
