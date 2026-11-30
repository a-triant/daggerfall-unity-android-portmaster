#if UNITY_EDITOR
using System;
using System.IO;
using NUnit.Framework;
using UnityEngine;

using DaggerfallWorkshop.PortableRuntimeV2;
using DaggerfallWorkshop.PortableRuntimeV2.Editor;

namespace DaggerfallWorkshop.PortableRuntimeV2.Tests
{
    public sealed class PortableRuntimeV2StageDR4BContractTests
    {
        [Test]
        public void StoppedQualificationReconcilesBothSeasonalPacketSets()
        {
            PortableRuntimeV2StageDR4BResult result =
                PortableRuntimeV2StageDR4BEditorHarness.LastResult;
            Assert.IsNotNull(result, "Run the stopped D-R4B qualification before these contract tests.");
            Assert.IsTrue(result.PlayModeOff);
            Assert.IsTrue(result.D3HPayloadRelationshipPassed);
            Assert.AreEqual(30, result.SummerPacketCount);
            Assert.AreEqual(30, result.WinterPacketCount);
            Assert.AreEqual(123, result.SummerBindingCount);
            Assert.AreEqual(123, result.WinterBindingCount);
            Assert.AreEqual(99, result.SummerAtlasBindingCount);
            Assert.AreEqual(99, result.WinterAtlasBindingCount);
            Assert.AreEqual(24, result.SummerNativeBindingCount);
            Assert.AreEqual(24, result.WinterNativeBindingCount);
        }

        [Test]
        public void StoppedQualificationReconcilesM1MaterialOccurrencesAndResources()
        {
            PortableRuntimeV2StageDR4BResult result =
                PortableRuntimeV2StageDR4BEditorHarness.LastResult;
            Assert.IsNotNull(result);
            Assert.IsTrue(result.M1MaterialContractPassed);
            Assert.AreEqual(15, result.SummerMaterialIdentityCount);
            Assert.AreEqual(15, result.WinterMaterialIdentityCount);
            Assert.AreEqual(14, result.SummerAtlasPageCount);
            Assert.AreEqual(14, result.WinterAtlasPageCount);
            Assert.AreEqual(1, result.SummerNativeTextureCount);
            Assert.AreEqual(1, result.WinterNativeTextureCount);
            Assert.AreEqual(123, result.SummerMaterialLeaseCount);
            Assert.AreEqual(123, result.WinterMaterialLeaseCount);
        }

        [Test]
        public void StoppedQualificationHasDeterministicPacketFingerprintsAndD4ARegression()
        {
            PortableRuntimeV2StageDR4BResult result =
                PortableRuntimeV2StageDR4BEditorHarness.LastResult;
            Assert.IsNotNull(result);
            Assert.IsTrue(result.PacketContractPassed);
            Assert.IsTrue(result.D4ARegressionPassed);
            Assert.AreEqual(64, result.SummerPacketFingerprint.Length);
            Assert.AreEqual(64, result.WinterPacketFingerprint.Length);
            Assert.AreNotEqual(result.SummerPacketFingerprint, result.WinterPacketFingerprint);
            Assert.IsTrue(result.CleanupContractPassed);
            Assert.IsFalse(result.StockBoundaryComplete);
            Assert.IsFalse(result.RasterComparisonReady);
        }

        [Test]
        public void MaterialIdentityIncludesCompleteTextureAndStockState()
        {
            PortableRuntimeV2ExteriorVisualContentTracker tracker =
                new PortableRuntimeV2ExteriorVisualContentTracker();
            tracker.ObserveEffectiveSeason(PortableRuntimeV2ExteriorSeason.SummerEffective);
            PortableRuntimeV2ExteriorVisualContentToken token = tracker.Capture(
                new PortableRuntimeV2GenerationToken(new WorldGenerationId(1), new VisibilityRevision(1)));
            PortableRuntimeV2H1TextureIdentity texture = new PortableRuntimeV2H1TextureIdentity
            {
                StableIdentity = "texture/atlas/0",
                Representation = PortableRuntimeV2H1BindingRepresentation.AtlasPage,
                Width = 512,
                Height = 512,
                MipmapCount = 10,
                WrapMode = TextureWrapMode.Clamp,
                FilterMode = FilterMode.Point,
                IsSrgb = true,
                ContentHash = 17,
            };
            PortableRuntimeV2ExteriorOpaqueMaterialIdentity first =
                PortableRuntimeV2ExteriorOpaqueMaterialContract.CreateIdentity(token, texture);
            texture.ContentHash = 18;
            PortableRuntimeV2ExteriorOpaqueMaterialIdentity changedHash =
                PortableRuntimeV2ExteriorOpaqueMaterialContract.CreateIdentity(token, texture);
            Assert.IsTrue(first.IsValid);
            Assert.AreNotEqual(first.StableIdentity, changedHash.StableIdentity);
            StringAssert.Contains(PortableRuntimeV2ExteriorOpaqueMaterialContract.ShaderName, first.StableIdentity);
            StringAssert.Contains("512", first.StableIdentity);
            StringAssert.Contains("10", first.StableIdentity);
            StringAssert.Contains(PortableRuntimeV2ExteriorOpaqueMaterialContract.RenderTypeTag, first.StableIdentity);
        }

        [Test]
        public void MaterialCacheReusesOneObjectAndCountsEveryBindingLease()
        {
            Texture2D texture = CreateTexture();
            PortableRuntimeV2ExteriorOpaqueMaterialCache cache =
                new PortableRuntimeV2ExteriorOpaqueMaterialCache();
            PortableRuntimeV2ExteriorOpaqueMaterialLease first = null;
            PortableRuntimeV2ExteriorOpaqueMaterialLease second = null;
            try
            {
                PortableRuntimeV2ExteriorVisualContentTracker tracker =
                    new PortableRuntimeV2ExteriorVisualContentTracker();
                tracker.ObserveEffectiveSeason(PortableRuntimeV2ExteriorSeason.SummerEffective);
                PortableRuntimeV2ExteriorVisualContentToken token = tracker.Capture(
                    new PortableRuntimeV2GenerationToken(new WorldGenerationId(1), new VisibilityRevision(1)));
                PortableRuntimeV2H1TextureIdentity textureIdentity = MakeTextureIdentity(texture);
                PortableRuntimeV2ExteriorOpaqueMaterialIdentity identity =
                    PortableRuntimeV2ExteriorOpaqueMaterialContract.CreateIdentity(token, textureIdentity);
                first = cache.Acquire(identity, texture);
                second = cache.Acquire(identity, texture);
                Assert.AreSame(first.Material, second.Material);
                Assert.AreEqual(1, cache.MaterialCount);
                Assert.AreEqual(2, cache.ActiveLeaseCount);
                PortableRuntimeV2OwnershipSnapshot snapshot = cache.CaptureOwnershipSnapshot();
                Assert.AreEqual(1, snapshot.GetResourceCount(PortableRuntimeV2ResourceCategory.Material));
                Assert.AreEqual(2, snapshot.LeaseCount);
                Assert.AreEqual(0L, snapshot.GetBytes(PortableRuntimeV2ResourceCategory.Material));
            }
            finally
            {
                if (second != null) second.Dispose();
                if (first != null) first.Dispose();
                cache.Dispose();
                UnityEngine.Object.DestroyImmediate(texture);
            }
        }

        [Test]
        public void MaterialCacheRejectsACompleteKeyReusedWithAnotherTextureObject()
        {
            Texture2D firstTexture = CreateTexture();
            Texture2D secondTexture = CreateTexture();
            PortableRuntimeV2ExteriorOpaqueMaterialCache cache =
                new PortableRuntimeV2ExteriorOpaqueMaterialCache();
            PortableRuntimeV2ExteriorOpaqueMaterialLease lease = null;
            try
            {
                PortableRuntimeV2ExteriorVisualContentTracker tracker =
                    new PortableRuntimeV2ExteriorVisualContentTracker();
                tracker.ObserveEffectiveSeason(PortableRuntimeV2ExteriorSeason.Winter);
                PortableRuntimeV2ExteriorVisualContentToken token = tracker.Capture(
                    new PortableRuntimeV2GenerationToken(new WorldGenerationId(1), new VisibilityRevision(1)));
                PortableRuntimeV2ExteriorOpaqueMaterialIdentity identity =
                    PortableRuntimeV2ExteriorOpaqueMaterialContract.CreateIdentity(token, MakeTextureIdentity(firstTexture));
                lease = cache.Acquire(identity, firstTexture);
                Assert.Throws<InvalidOperationException>(() => cache.Acquire(identity, secondTexture));
            }
            finally
            {
                if (lease != null) lease.Dispose();
                cache.Dispose();
                UnityEngine.Object.DestroyImmediate(firstTexture);
                UnityEngine.Object.DestroyImmediate(secondTexture);
            }
        }

        [Test]
        public void ProductionM1AndSubmissionSourcesHaveNoEditorDependency()
        {
            StringAssert.DoesNotContain("UnityEditor", ReadSource("Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2ExteriorOpaqueMaterialCache.cs"));
            StringAssert.DoesNotContain("UnityEditor", ReadSource("Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2ExteriorSubmissionPacket.cs"));
            StringAssert.Contains("CaptureActiveShadowLeases", ReadSource("Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2ExteriorShadowManager.cs"));
        }

        [Test]
        public void PacketBuilderCarriesExactD3HCountsAndNoPartialFallback()
        {
            string source = ReadSource("Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2ExteriorSubmissionPacket.cs");
            StringAssert.Contains("FullRmbCount", source);
            StringAssert.Contains("FullBindingCount", source);
            StringAssert.Contains("atlasBindings != 99", source);
            StringAssert.Contains("nativeBindings != 24", source);
            StringAssert.Contains("materialIdentities.Count != 15", source);
            StringAssert.Contains("!payload.IsValid", source);
            StringAssert.Contains("Coverage.IsValidFullManifest", source);
        }

        [Test]
        public void LiveBoundaryUsesDaggerfallLocationRmbBlockAndDaggerfallMesh()
        {
            string source = ReadSource("Assets/Editor/PortableRuntimeV2/PortableRuntimeV2StageDR4BEditorHarness.cs");
            StringAssert.Contains("DaggerfallLocation", source);
            StringAssert.Contains("DaggerfallRMBBlock", source);
            StringAssert.Contains("DaggerfallMesh", source);
            StringAssert.Contains("GetDefaultTextures", source);
            StringAssert.Contains("CombinedModels", source);
            StringAssert.Contains("TryFindAuthoritativeCombinedModels", source);
            StringAssert.DoesNotContain("block.GetComponentsInChildren<DaggerfallMesh>(true)", source);
            StringAssert.Contains("D-R4B live target validation is callable only while Play Mode is running.", source);
        }

        [Test]
        public void PreviewIsIsolatedAndFutureCommandsAreCompiledOnly()
        {
            string harness = ReadSource("Assets/Editor/PortableRuntimeV2/PortableRuntimeV2StageDR4BEditorHarness.cs");
            string preview = ReadSource("Assets/Editor/PortableRuntimeV2/PortableRuntimeV2StageDR4BPreviewWindow.cs");
            StringAssert.Contains("PreviewRenderUtility", harness);
            StringAssert.Contains("PreviewRenderUtility", preview);
            StringAssert.DoesNotContain("Graphics.DrawMesh", harness);
            StringAssert.DoesNotContain("Graphics.DrawMesh", preview);
            StringAssert.Contains("Stage D-R4B/Open Full-RMB A-B Preview", harness);
            StringAssert.Contains("Stage D-R4B/Run Full30 Stock-vs-V2 Raster Comparison", harness);
            StringAssert.Contains("AssemblyReloadEvents.beforeAssemblyReload", harness);
            StringAssert.Contains("EditorApplication.quitting", harness);
        }

        [Test]
        public void CleanupOrderReleasesPacketsMaterialsD3AThenProvider()
        {
            string source = ReadSource("Assets/Editor/PortableRuntimeV2/PortableRuntimeV2StageDR4BEditorHarness.cs");
            int packet = source.IndexOf("packetSet.Dispose()", StringComparison.Ordinal);
            int material = source.IndexOf("materialCache.Dispose()", packet, StringComparison.Ordinal);
            int manager = source.IndexOf("manager.Dispose()", material, StringComparison.Ordinal);
            int provider = source.IndexOf("provider.Dispose()", manager, StringComparison.Ordinal);
            Assert.GreaterOrEqual(packet, 0);
            Assert.Greater(material, packet);
            Assert.Greater(manager, material);
            Assert.Greater(provider, manager);
        }

        private static Texture2D CreateTexture()
        {
            Texture2D texture = new Texture2D(4, 4, TextureFormat.RGBA32, true, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Point,
                anisoLevel = 1,
            };
            texture.SetPixels32(new Color32[16]);
            texture.Apply(true, false);
            return texture;
        }

        private static PortableRuntimeV2H1TextureIdentity MakeTextureIdentity(Texture2D texture)
        {
            return new PortableRuntimeV2H1TextureIdentity
            {
                StableIdentity = "test/texture/4x4",
                Representation = PortableRuntimeV2H1BindingRepresentation.NativeNpot,
                Width = texture.width,
                Height = texture.height,
                MipmapCount = texture.mipmapCount,
                WrapMode = texture.wrapMode,
                FilterMode = texture.filterMode,
                IsSrgb = false,
                ContentHash = 99,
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
