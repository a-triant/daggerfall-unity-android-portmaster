#if UNITY_EDITOR
using System;
using System.IO;
using NUnit.Framework;
using UnityEngine;

using DaggerfallWorkshop.PortableRuntimeV2.Editor;

namespace DaggerfallWorkshop.PortableRuntimeV2.Tests
{
    public sealed class PortableRuntimeV2StageDR6BContractTests
    {
        [Test]
        public void PartialContractReconcilesAcceptedCensusTotals()
        {
            Assert.AreEqual(34, PortableRuntimeV2ExteriorPartialContract.ExpectedRmbCount);
            Assert.AreEqual(870, PortableRuntimeV2ExteriorPartialContract.ExpectedCandidateBucketCount);
            Assert.AreEqual(3758, PortableRuntimeV2ExteriorPartialContract.ExpectedCandidateUnitCount);
            Assert.AreEqual(48272L, PortableRuntimeV2ExteriorPartialContract.ExpectedCandidateTriangleCount);
            Assert.AreEqual(153, PortableRuntimeV2ExteriorPartialContract.ExpectedLegacySlotCount);
            Assert.AreEqual("Legacy", PortableRuntimeV2ExteriorPartialContract.LegacyCollisionAuthority);
            Assert.AreEqual("Legacy", PortableRuntimeV2ExteriorPartialContract.LegacySemanticAuthority);
        }

        [Test]
        public void StoppedProofIsAnActualGreenPartial34Result()
        {
            PortableRuntimeV2StageDR6BResult result =
                PortableRuntimeV2StageDR6BEditorBridge.LastResult;
            Assert.IsNotNull(result, "Run the stopped D-R6B Partial34 proof before these contract tests.");
            Assert.IsTrue(result.Executed);
            Assert.IsTrue(result.Passed);
            Assert.AreEqual("A", result.Decision);
            Assert.IsTrue(result.PlayModeOff);
            Assert.IsTrue(result.EditorIdle);
            Assert.IsTrue(result.ReadersReady);
            Assert.IsTrue(result.AssetInjectionFalse);
        }

        [Test]
        public void StoppedProofReconcilesOwnershipAndAuthorityTotals()
        {
            PortableRuntimeV2StageDR6BResult result =
                PortableRuntimeV2StageDR6BEditorBridge.LastResult;
            Assert.IsNotNull(result);
            Assert.IsTrue(result.D2GExecuted && result.D2GPassed);
            Assert.IsTrue(result.D3CExecuted && result.D3CPassed);
            Assert.IsTrue(result.D3GExecuted && result.D3GPassed);
            Assert.IsTrue(result.D4AExecuted && result.D4APassed);
            Assert.IsTrue(result.D4BExecuted && result.D4BPassed);
            Assert.IsTrue(result.PartialPayloadsPrepared);
            Assert.IsTrue(result.SlotResolutionPassed);
            Assert.IsTrue(result.PacketSetPrepared);
            Assert.IsTrue(result.CandidatePacketSourceOnly);
            Assert.AreEqual(34, result.PartialRmbCount);
            Assert.AreEqual(1023, result.StockSlotCount);
            Assert.AreEqual(870, result.CandidateSlotCount);
            Assert.AreEqual(153, result.LegacySlotCount);
            Assert.AreEqual(48272L, result.CandidateTriangleCount);
            Assert.AreEqual(5478L, result.LegacyTriangleCount);
            Assert.AreEqual(34, result.CandidatePacketCount);
            Assert.AreEqual(597, result.CandidateBindingCount);
            Assert.AreEqual(597, result.CandidateMaterialLeaseCount);
            Assert.AreEqual(34, result.FallbackMeshCount);
            Assert.IsTrue(result.FallbackMeshBytes > 0);
            Assert.IsTrue(result.PreparedStatePassed);
            Assert.IsTrue(result.PartialV2StatePassed);
            Assert.IsTrue(result.RollbackStatePassed);
            Assert.IsTrue(result.CleanupStatePassed);
            Assert.IsTrue(result.StockAuthorityPreserved);
            Assert.IsTrue(result.CollisionAuthorityLegacy);
            Assert.IsTrue(result.SemanticAuthorityLegacy);
        }

        [Test]
        public void StoppedProofKeepsSelfCheckAndShaderDiagnosticsGreen()
        {
            PortableRuntimeV2StageDR6BResult result =
                PortableRuntimeV2StageDR6BEditorBridge.LastResult;
            Assert.IsNotNull(result);
            Assert.AreEqual(
                "b5dc0d24047d38f767442ddc2a46f0268d6482ea235c4a7c7e2f625300fc218e",
                result.D4ASelfCheckDigest);
            Assert.IsTrue(result.D4ASelfCheckUnchanged);
            Assert.AreEqual(0, result.D3D11Errors);
            Assert.AreEqual(0, result.D3D11Warnings);
            Assert.AreEqual(0, result.GLES3Errors);
            Assert.AreEqual(0, result.GLES3Warnings);
        }

        [Test]
        public void PartialRuntimeIsRenderOnlyAndDoesNotRebuildStockConstruction()
        {
            string source = ReadSource(
                "Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2ExteriorPartialAuthority.cs");
            StringAssert.DoesNotContain("RMBLayout", source);
            StringAssert.DoesNotContain("ModelCombiner", source);
            StringAssert.DoesNotContain("GetCombinedMesh", source);
            StringAssert.DoesNotContain("CreateCombinedMeshGameObject", source);
            StringAssert.DoesNotContain("DaggerfallMesh", source);
            StringAssert.DoesNotContain("SetActive(", source);
            StringAssert.DoesNotContain(".material", source);
            StringAssert.DoesNotContain(".materials", source);
            StringAssert.DoesNotContain(".mesh", source);
            StringAssert.DoesNotContain("GetInstanceID", source);
            StringAssert.Contains("StockFilter.sharedMesh", source);
            StringAssert.Contains("StockRenderer.sharedMaterials", source);
            StringAssert.Contains("TryCommitToPartialV2", source);
            StringAssert.Contains("TryRestoreLegacy", source);
            StringAssert.Contains("TryClear", source);
        }

        [Test]
        public void ResolverUsesDirectCombinedModelsAndNormalizedPayloadKey()
        {
            string resolver = ReadSource(
                "Assets/Editor/PortableRuntimeV2/PortableRuntimeV2StageDR6BStockResolver.cs");
            string bridge = ReadSource(
                "Assets/Editor/PortableRuntimeV2/PortableRuntimeV2StageDR6BEditorBridge.cs");
            StringAssert.Contains("TryFindAuthoritativeCombinedModels", resolver);
            StringAssert.Contains("GetDefaultTextures", resolver);
            StringAssert.Contains("sharedMesh", resolver);
            StringAssert.Contains("sharedMaterials", resolver);
            StringAssert.Contains("analysis.LayoutX != layoutX", resolver);
            StringAssert.Contains("analysis.LayoutY != layoutY", resolver);
            StringAssert.Contains("Daggerfall/Daggerfall/block({0},{1})/{2}", resolver);
            StringAssert.Contains("Daggerfall/Daggerfall/block({0},{1})/{2}", bridge);
            StringAssert.Contains("D-R6B census contains a duplicate RMB identity", bridge);
            StringAssert.DoesNotContain("Distinct(", bridge);
            StringAssert.DoesNotContain("GroupBy(", bridge);
        }

        [Test]
        public void CandidatePacketsDeclareLegacyGameplayAuthorityAndNoLegacyGeometry()
        {
            string source = ReadSource(
                "Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2ExteriorPartialAuthority.cs");
            StringAssert.Contains("get { return false; }", source);
            StringAssert.Contains("LegacyCollisionAuthority", source);
            StringAssert.Contains("LegacySemanticAuthority", source);
            StringAssert.Contains("CollisionAuthority", source);
            StringAssert.Contains("SemanticAuthority", source);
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
