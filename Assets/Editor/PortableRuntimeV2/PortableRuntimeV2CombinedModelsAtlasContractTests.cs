#if UNITY_EDITOR
using System.IO;
using NUnit.Framework;
using DaggerfallWorkshop.PortableRuntimeV2;
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2.Tests
{
    public sealed class PortableRuntimeV2CombinedModelsAtlasContractTests
    {
        [Test]
        public void AtlasEligibilityOnlyAcceptsTheOpaqueGeometryQueue()
        {
            Assert.IsTrue(PortableRuntimeV2CombinedModelsAtlasRules.IsAtlasRenderQueueSupported(2000));
            Assert.IsFalse(PortableRuntimeV2CombinedModelsAtlasRules.IsAtlasRenderQueueSupported(2450));
            Assert.IsFalse(PortableRuntimeV2CombinedModelsAtlasRules.IsAtlasRenderQueueSupported(3000));
        }

        [Test]
        public void ExteriorArrayOptInUsesTheDeviceCacheAndKeepsStockOnRejection()
        {
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            string source = File.ReadAllText(Path.Combine(
                projectRoot, "Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2CombinedModelsAtlasTarget.cs"));
            StringAssert.Contains("PortableRuntimeV2/CombinedModels/CombinedModelsAtlasMetadataCatalog", source);
            StringAssert.Contains("sharedCatalog.ValidateDeviceRuntimeMetadataCatalog(out error)", source);
            StringAssert.DoesNotContain(
                "PortableRuntimeV2/CombinedModels/CombinedModelsAtlasCatalog\"",
                source,
                "No runtime exterior target path may load the PC-cooked source catalog.");
            int start = source.IndexOf("public bool TryApply()", System.StringComparison.Ordinal);
            int end = source.IndexOf("\n        private ", start, System.StringComparison.Ordinal);
            Assert.That(start, Is.GreaterThanOrEqualTo(0));
            Assert.That(end, Is.GreaterThan(start));
            string applyMethod = source.Substring(start, end - start);

            StringAssert.Contains("TryGetDeviceCacheArrayCatalog", applyMethod);
            StringAssert.Contains("return EnsureStockPresentation();", applyMethod);
            StringAssert.DoesNotContain(
                "Resources.Load<PortableRuntimeV2CombinedModelsAtlasCatalog>", applyMethod,
                "The Array target must never select a PC-cooked Resources page as a fallback.");

            string cookerSource = File.ReadAllText(Path.Combine(
                projectRoot, "Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2RuntimeCookerPoc.cs"));
            StringAssert.Contains("CombinedModelsAtlasMetadataCatalog", cookerSource);
            StringAssert.Contains("ValidateDeviceRuntimeMetadataCatalog", cookerSource);
        }

        [Test]
        public void DeviceRuntimeArrayMetadataResourceContainsNoCookedPagePayloads()
        {
            PortableRuntimeV2CombinedModelsAtlasCatalog source =
                Resources.Load<PortableRuntimeV2CombinedModelsAtlasCatalog>(
                    "PortableRuntimeV2/CombinedModels/CombinedModelsAtlasCatalog");
            PortableRuntimeV2CombinedModelsAtlasCatalog metadata =
                Resources.Load<PortableRuntimeV2CombinedModelsAtlasCatalog>(
                    "PortableRuntimeV2/CombinedModels/CombinedModelsAtlasMetadataCatalog");
            Assert.IsNotNull(source, "The retained full source catalog must remain available to Prepare/Verify.");
            Assert.IsNotNull(metadata, "The cache-only runtime metadata resource must be packaged.");

            string error;
            Assert.IsTrue(source.ValidateCatalog(out error), error);
            Assert.IsTrue(metadata.ValidateDeviceRuntimeMetadataCatalog(out error), error);
            Assert.AreEqual(source.PageCount, metadata.PageCount);
            Assert.AreEqual(source.EntryCount, metadata.EntryCount);

            for (int i = 0; i < source.PageCount; i++)
            {
                PortableRuntimeV2CombinedModelsAtlasCatalog.Page cooked = source.Pages[i];
                PortableRuntimeV2CombinedModelsAtlasCatalog.Page runtime = metadata.Pages[i];
                Assert.IsNull(runtime.Texture, "Runtime page " + i + " retains a source texture reference.");
                Assert.IsNull(runtime.TextureArray, "Runtime page " + i + " retains a PC-cooked array reference.");
                Assert.IsNull(runtime.Material, "Runtime page " + i + " retains a PC-cooked material reference.");
                Assert.AreEqual(cooked.ArrayWidth, runtime.ArrayWidth);
                Assert.AreEqual(cooked.ArrayHeight, runtime.ArrayHeight);
                Assert.AreEqual(cooked.SliceCount, runtime.SliceCount);
                Assert.AreEqual(cooked.MipCount, runtime.MipCount);
                Assert.AreEqual(cooked.AtlasHash, runtime.AtlasHash);
                Assert.AreEqual(cooked.CompatibilityHash, runtime.CompatibilityHash);
                Assert.AreEqual(TextureFormat.RGBA32, runtime.RuntimeArrayFormat);
                Assert.AreSame(cooked.Material.shader, runtime.RuntimeArrayShader);
            }

            for (int i = 0; i < source.EntryCount; i++)
            {
                PortableRuntimeV2CombinedModelsAtlasCatalog.Entry cooked = source.Entries[i];
                PortableRuntimeV2CombinedModelsAtlasCatalog.Entry runtime = metadata.Entries[i];
                Assert.AreEqual(cooked.TextureArchive, runtime.TextureArchive);
                Assert.AreEqual(cooked.TextureRecord, runtime.TextureRecord);
                Assert.AreEqual(cooked.Frame, runtime.Frame);
                Assert.AreEqual(cooked.EffectiveVariantHash, runtime.EffectiveVariantHash);
                Assert.AreEqual(cooked.SourceContentHash, runtime.SourceContentHash);
                Assert.AreEqual(cooked.SourceMipChainHash, runtime.SourceMipChainHash);
                Assert.AreEqual(cooked.PageIndex, runtime.PageIndex);
                Assert.AreEqual(cooked.SliceIndex, runtime.SliceIndex);
            }
        }

        [Test]
        public void DeviceRuntimeArrayMetadataRejectsCookedTextureReferences()
        {
            PortableRuntimeV2CombinedModelsAtlasCatalog metadata =
                Resources.Load<PortableRuntimeV2CombinedModelsAtlasCatalog>(
                    "PortableRuntimeV2/CombinedModels/CombinedModelsAtlasMetadataCatalog");
            Assert.IsNotNull(metadata, "The cache-only runtime metadata resource must be packaged.");

            PortableRuntimeV2CombinedModelsAtlasCatalog clone =
                ScriptableObject.CreateInstance<PortableRuntimeV2CombinedModelsAtlasCatalog>();
            Texture2D texture = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            try
            {
                PortableRuntimeV2CombinedModelsAtlasCatalog.Page[] pages =
                    new PortableRuntimeV2CombinedModelsAtlasCatalog.Page[metadata.PageCount];
                for (int i = 0; i < pages.Length; i++)
                    pages[i] = metadata.Pages[i];
                pages[0].Texture = texture;

                PortableRuntimeV2CombinedModelsAtlasCatalog.Entry[] entries =
                    new PortableRuntimeV2CombinedModelsAtlasCatalog.Entry[metadata.EntryCount];
                for (int i = 0; i < entries.Length; i++)
                    entries[i] = metadata.Entries[i];
                clone.SetArrayCookedData(metadata.MaxArrayDimension, pages, entries);

                string error;
                Assert.IsFalse(clone.ValidateDeviceRuntimeMetadataCatalog(out error));
                StringAssert.Contains("cooked payload reference", error);
            }
            finally
            {
                Object.DestroyImmediate(texture);
                Object.DestroyImmediate(clone);
            }
        }

        [Test]
        public void StreamingGrowthClimateRefreshIsScopedToTheNewBlock()
        {
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            string streamingSource = File.ReadAllText(Path.Combine(
                projectRoot, "Assets/Scripts/Terrain/StreamingWorld.cs"));
            string locationSource = File.ReadAllText(Path.Combine(
                projectRoot, "Assets/Scripts/Internal/DaggerfallLocation.cs"));
            string meshSource = File.ReadAllText(Path.Combine(
                projectRoot, "Assets/Scripts/Internal/DaggerfallMesh.cs"));

            StringAssert.Contains(
                "dfLocation.ApplyClimateSettingsForNewContent(go.transform);",
                streamingSource);
            StringAssert.Contains(
                "ApplyClimateSettingsInternal(contentRoot, false);",
                locationSource);
            StringAssert.Contains(
                "contentRoot.GetComponentsInChildren<DaggerfallMesh>()",
                locationSource);
            StringAssert.Contains(
                "contentRoot.GetComponentsInChildren<DaggerfallGroundPlane>()",
                locationSource);
            StringAssert.Contains(
                "contentRoot.GetComponentsInChildren<Billboard>()",
                locationSource);

            int parentBlock = streamingSource.IndexOf("go.transform.parent = locationObject.transform;");
            int applyNewBlock = streamingSource.IndexOf(
                "dfLocation.ApplyClimateSettingsForNewContent(go.transform);", parentBlock);
            int yieldBlock = streamingSource.IndexOf("yield return new WaitForEndOfFrame();", applyNewBlock);
            Assert.That(parentBlock, Is.GreaterThanOrEqualTo(0));
            Assert.That(applyNewBlock, Is.GreaterThan(parentBlock));
            Assert.That(yieldBlock, Is.GreaterThan(applyNewBlock));

            int scopedMethod = locationSource.IndexOf("public void ApplyClimateSettingsForNewContent(Transform contentRoot)");
            int internalMethod = locationSource.IndexOf(
                "private bool ApplyClimateSettingsInternal(Transform contentRoot, bool updateSharedNatureBatch)", scopedMethod);
            Assert.That(scopedMethod, Is.GreaterThanOrEqualTo(0));
            Assert.That(internalMethod, Is.GreaterThan(scopedMethod));
            string scopeGuard = locationSource.Substring(scopedMethod, internalMethod - scopedMethod);
            StringAssert.Contains("contentRoot == null || contentRoot == transform || !contentRoot.IsChildOf(transform)", scopeGuard);
            StringAssert.Contains("ApplyClimateSettings();", scopeGuard);
            StringAssert.Contains("ApplyClimateSettingsInternal(contentRoot, false);", scopeGuard);
            StringAssert.Contains("ApplyClimateSettingsInternal(transform, true);", locationSource);
            Assert.IsTrue(
                System.Text.RegularExpressions.Regex.IsMatch(
                    locationSource,
                    @"if\s*\(updateSharedNatureBatch\)\s*\{\s*if\s*\(summary\.NatureBillboardBatch\s*!=\s*null\)"),
                "Shared nature batch publication must remain nested under the update gate.");

            StringAssert.Contains(
                "materials[i] = dfUnity.MaterialReader.ChangeClimate(defaultTextures[i], climate, season, windowStyle);",
                meshSource);
            StringAssert.Contains(
                "if (!NotifyBeforeSourceMaterialsChange(out tierTarget, out visibilityTarget, out atlasTarget))",
                meshSource);
            StringAssert.Contains("NotifyAfterSourceMaterialsChange(tierTarget, visibilityTarget, atlasTarget, true);", meshSource);

            int nonYieldBranch = streamingSource.IndexOf("if (!allowYield)");
            Assert.That(nonYieldBranch, Is.GreaterThanOrEqualTo(0));
            string nonYieldBlock = streamingSource.Substring(nonYieldBranch, 240);
            StringAssert.Contains(
                "if (!dfLocation.TryApplyClimateSettings())",
                nonYieldBlock);
            StringAssert.Contains("natureBillboardBatch.Apply();", nonYieldBlock);

            int timeAndSpaceMethod = locationSource.IndexOf("private void ApplyTimeAndSpace()");
            int setLocationMethod = locationSource.IndexOf("public void SetLocation(", timeAndSpaceMethod);
            Assert.That(timeAndSpaceMethod, Is.GreaterThanOrEqualTo(0));
            Assert.That(setLocationMethod, Is.GreaterThan(timeAndSpaceMethod));
            StringAssert.Contains(
                "ApplyClimateSettings();",
                locationSource.Substring(timeAndSpaceMethod, setLocationMethod - timeAndSpaceMethod));
        }

        [Test]
        public void CombinedModelsCompatibilityRequiresExpectedStaticShaderAndStockMaterialContract()
        {
            bool previousAssetInjection = DaggerfallUnity.Settings.AssetInjection;
            Texture2D source = null;
            Texture2D differentTexture = null;
            Material expectedMaterial = null;
            Material stockMaterial = null;
            Material arbitraryMaterial = null;
            try
            {
                DaggerfallUnity.Settings.AssetInjection = false;

                Shader expectedShader = Shader.Find(PortableRuntimeV2RK3326Profile.StaticShaderName);
                Assert.IsNotNull(expectedShader, "The expected RK3326 static shader must resolve in the Editor.");
                Assert.IsTrue(expectedShader.isSupported);
                source = CreateCompatibilityTexture();
                expectedMaterial = CreateCompatibilityMaterial(expectedShader, source);
                Assert.IsTrue(expectedMaterial.HasProperty("_MainTex"));
                Assert.IsTrue(expectedMaterial.HasProperty("_Color"));

                ulong compatibilityHash;
                PortableRuntimeV2CombinedModelsAtlasRules.CompatibilityRejectReason rejectReason;
                Assert.IsTrue(
                    PortableRuntimeV2CombinedModelsAtlasRules.TryComputeCompatibilityHash(
                        expectedMaterial, source, out compatibilityHash, out rejectReason),
                    rejectReason.ToString());
                Assert.AreNotEqual(0UL, compatibilityHash);

                Shader stockShader = Shader.Find("Daggerfall/Default");
                Assert.IsNotNull(stockShader, "The stock fallback shader must resolve in the Editor.");
                stockMaterial = CreateCompatibilityMaterial(stockShader, source);
                Assert.IsFalse(
                    PortableRuntimeV2CombinedModelsAtlasRules.TryComputeCompatibilityHash(
                        stockMaterial, source, out compatibilityHash, out rejectReason));
                Assert.AreEqual(
                    PortableRuntimeV2CombinedModelsAtlasRules.CompatibilityRejectReason.ShaderNameMismatch,
                    rejectReason);

                Shader arbitraryShader = Shader.Find("Sprites/Default");
                Assert.IsNotNull(arbitraryShader, "The arbitrary-shader rejection probe must resolve in the Editor.");
                arbitraryMaterial = CreateCompatibilityMaterial(arbitraryShader, source);
                Assert.IsFalse(
                    PortableRuntimeV2CombinedModelsAtlasRules.TryComputeCompatibilityHash(
                        arbitraryMaterial, source, out compatibilityHash, out rejectReason));
                Assert.AreEqual(
                    PortableRuntimeV2CombinedModelsAtlasRules.CompatibilityRejectReason.ShaderNameMismatch,
                    rejectReason);

                expectedMaterial.EnableKeyword("_EMISSION");
                Assert.IsFalse(
                    PortableRuntimeV2CombinedModelsAtlasRules.TryComputeCompatibilityHash(
                        expectedMaterial, source, out compatibilityHash, out rejectReason));
                Assert.AreEqual(
                    PortableRuntimeV2CombinedModelsAtlasRules.CompatibilityRejectReason.EmissionKeywordEnabled,
                    rejectReason);
                expectedMaterial.DisableKeyword("_EMISSION");

                source.wrapModeU = TextureWrapMode.Clamp;
                Assert.IsFalse(
                    PortableRuntimeV2CombinedModelsAtlasRules.TryComputeCompatibilityHash(
                        expectedMaterial, source, out compatibilityHash, out rejectReason));
                Assert.AreEqual(
                    PortableRuntimeV2CombinedModelsAtlasRules.CompatibilityRejectReason.WrapModeUNotRepeat,
                    rejectReason);
                source.wrapModeU = TextureWrapMode.Repeat;

                differentTexture = CreateCompatibilityTexture();
                expectedMaterial.mainTexture = differentTexture;
                Assert.IsFalse(
                    PortableRuntimeV2CombinedModelsAtlasRules.TryComputeCompatibilityHash(
                        expectedMaterial, source, out compatibilityHash, out rejectReason));
                Assert.AreEqual(
                    PortableRuntimeV2CombinedModelsAtlasRules.CompatibilityRejectReason.MainTextureMismatch,
                    rejectReason);
                expectedMaterial.mainTexture = source;

                DaggerfallUnity.Settings.AssetInjection = true;
                Assert.IsFalse(
                    PortableRuntimeV2CombinedModelsAtlasRules.TryComputeCompatibilityHash(
                        expectedMaterial, source, out compatibilityHash, out rejectReason));
                Assert.AreEqual(
                    PortableRuntimeV2CombinedModelsAtlasRules.CompatibilityRejectReason.AssetInjectionEnabled,
                    rejectReason);
            }
            finally
            {
                DaggerfallUnity.Settings.AssetInjection = previousAssetInjection;
                if (expectedMaterial != null)
                    Object.DestroyImmediate(expectedMaterial);
                if (stockMaterial != null)
                    Object.DestroyImmediate(stockMaterial);
                if (arbitraryMaterial != null)
                    Object.DestroyImmediate(arbitraryMaterial);
                if (source != null)
                    Object.DestroyImmediate(source);
                if (differentTexture != null)
                    Object.DestroyImmediate(differentTexture);
            }
        }

        private static Texture2D CreateCompatibilityTexture()
        {
            Texture2D texture = new Texture2D(4, 4, TextureFormat.RGBA32, true, false);
            texture.filterMode = FilterMode.Point;
            texture.anisoLevel = 1;
            texture.mipMapBias = 0f;
            texture.wrapModeU = TextureWrapMode.Repeat;
            texture.wrapModeV = TextureWrapMode.Repeat;
            texture.Apply(false, false);
            return texture;
        }

        private static Material CreateCompatibilityMaterial(Shader shader, Texture2D texture)
        {
            Material material = new Material(shader);
            material.renderQueue = PortableRuntimeV2CombinedModelsAtlasRules.AtlasOpaqueRenderQueue;
            material.mainTexture = texture;
            material.color = Color.white;
            return material;
        }

        [Test]
        public void RepresentativeMapPixelMustMatchMapIdAndStayWithinWorldBounds()
        {
            const int sederaniaMapId = 539388960;

            Assert.IsTrue(PortableRuntimeV2AtlasRepresentativeSiteHelper.IsMapPixelConsistentWithMapId(
                896, 420, sederaniaMapId));
            Assert.IsFalse(PortableRuntimeV2AtlasRepresentativeSiteHelper.IsMapPixelConsistentWithMapId(
                514, 539, sederaniaMapId));
            Assert.IsFalse(PortableRuntimeV2AtlasRepresentativeSiteHelper.IsMapPixelConsistentWithMapId(
                514, 420, sederaniaMapId));
            Assert.IsFalse(PortableRuntimeV2AtlasRepresentativeSiteHelper.IsMapPixelConsistentWithMapId(
                896, 539, sederaniaMapId));
            Assert.IsFalse(PortableRuntimeV2AtlasRepresentativeSiteHelper.IsMapPixelConsistentWithMapId(
                1000, 420, sederaniaMapId));
            Assert.IsFalse(PortableRuntimeV2AtlasRepresentativeSiteHelper.IsMapPixelConsistentWithMapId(
                896, 500, sederaniaMapId));
            Assert.IsFalse(PortableRuntimeV2AtlasRepresentativeSiteHelper.IsMapPixelConsistentWithMapId(
                -1, 420, sederaniaMapId));
        }

                [Test]
        public void LegacyCatalogSchemaFailsClosedForArrayRuntime()
        {
            PortableRuntimeV2CombinedModelsAtlasCatalog catalog =
                ScriptableObject.CreateInstance<PortableRuntimeV2CombinedModelsAtlasCatalog>();
            try
            {
                catalog.SetCookedData(128,
                    new PortableRuntimeV2CombinedModelsAtlasCatalog.Page[0],
                    new PortableRuntimeV2CombinedModelsAtlasCatalog.Entry[0]);
                string error;
                Assert.IsFalse(catalog.ValidateCatalog(out error));
                StringAssert.Contains("schema", error.ToLowerInvariant());
            }
            finally
            {
                Object.DestroyImmediate(catalog);
            }
        }

        [Test]
        public void ArrayCatalogValidatesPaddedFamilyAndStableSourceLookup()
        {
            Shader shader = Shader.Find(PortableRuntimeV2CombinedModelsAtlasCatalog.ArrayShaderName);
            Assert.IsNotNull(shader);
            Assert.IsTrue(shader.isSupported);
            PortableRuntimeV2StageDSourcePixels source = CreateArraySource();
            Color32[][] padded;
            ulong sourceMipHash;
            ulong paddedHash;
            string error;
            Assert.IsTrue(PortableRuntimeV2CombinedModelsAtlasArrayData.TryBuildPaddedRepeatSlice(
                source, 4, 4, out padded, out sourceMipHash, out paddedHash, out error), error);

            Texture2DArray array = new Texture2DArray(4, 4, 1, TextureFormat.RGBA32, true, false);
            Material material = new Material(shader);
            PortableRuntimeV2CombinedModelsAtlasCatalog catalog =
                ScriptableObject.CreateInstance<PortableRuntimeV2CombinedModelsAtlasCatalog>();
            try
            {
                array.wrapModeU = TextureWrapMode.Clamp;
                array.wrapModeV = TextureWrapMode.Clamp;
                array.wrapModeW = TextureWrapMode.Clamp;
                array.filterMode = FilterMode.Point;
                array.anisoLevel = 1;
                array.mipMapBias = 0f;
                for (int mip = 0; mip < padded.Length; mip++)
                    array.SetPixels32(padded[mip], 0, mip);
                array.Apply(false, false);
                Assert.IsTrue(array.isDataSRGB);
                material.SetTexture("_AtlasArray", array);
                material.SetVector("_ArraySize", new Vector4(4f, 4f, 0.25f, 0.25f));
                material.SetFloat("_AtlasMipCount", 3f);
                material.renderQueue = PortableRuntimeV2CombinedModelsAtlasRules.AtlasOpaqueRenderQueue;

                ulong variant = PortableRuntimeV2CombinedModelsAtlasRules.ComputeEffectiveVariantHash(4, 7, 2);
                ulong compatibility = 19;
                PortableRuntimeV2CombinedModelsAtlasCatalog.Page page =
                    new PortableRuntimeV2CombinedModelsAtlasCatalog.Page
                    {
                        TextureArray = array,
                        Material = material,
                        CompatibilityHash = compatibility,
                        AtlasHash = 23,
                        ArrayWidth = 4,
                        ArrayHeight = 4,
                        SliceCount = 1,
                        MipCount = 3,
                        IsSrgb = true,
                        FilterMode = FilterMode.Point,
                        AnisoLevel = 1,
                        MipMapBias = 0f,
                        SourceWrapModeU = TextureWrapMode.Repeat,
                        SourceWrapModeV = TextureWrapMode.Repeat,
                    };
                PortableRuntimeV2CombinedModelsAtlasCatalog.Entry entry =
                    new PortableRuntimeV2CombinedModelsAtlasCatalog.Entry
                    {
                        TextureArchive = 4,
                        TextureRecord = 7,
                        Frame = 2,
                        EffectiveVariantHash = variant,
                        SourceContentHash = source.ContentHash,
                        SourceMipChainHash = sourceMipHash,
                        SourceWidth = 4,
                        SourceHeight = 2,
                        SourceMipCount = 3,
                        PageIndex = 0,
                        SliceIndex = 0,
                        SamplingScale = new Vector2(1f, 0.5f),
                        SourceWrapModeU = TextureWrapMode.Repeat,
                        SourceWrapModeV = TextureWrapMode.Repeat,
                        IsSrgb = true,
                        FilterMode = FilterMode.Point,
                        AnisoLevel = 1,
                        MipMapBias = 0f,
                        CompatibilityHash = compatibility,
                    };
                catalog.SetArrayCookedData(4, new[] { page }, new[] { entry });
                Assert.IsTrue(catalog.ValidateCatalog(out error), error);
                PortableRuntimeV2CombinedModelsAtlasCatalog.Entry found;
                PortableRuntimeV2CombinedModelsAtlasCatalog.Page foundPage;
                Assert.IsTrue(catalog.TryFind(4, 7, 2, variant, compatibility, out found, out foundPage));
                Assert.AreEqual(sourceMipHash, found.SourceMipChainHash);
                Assert.AreSame(array, foundPage.TextureArray);
                Assert.IsFalse(catalog.TryFind(4, 7, 2, variant, compatibility + 1, out found, out foundPage));
            }
            finally
            {
                Object.DestroyImmediate(catalog);
                Object.DestroyImmediate(material);
                Object.DestroyImmediate(array);
            }
        }
[Test]
        public void ExistingBoundedPackerEmitsAValidSingleSourcePage()
        {
            Color32[] pixels = new Color32[16];
            for (int i = 0; i < pixels.Length; i++)
                pixels[i] = new Color32(40, 80, 120, 255);

            PortableRuntimeV2StageDSourcePixels source =
                new PortableRuntimeV2StageDSourcePixels
                {
                    Identity = new PortableRuntimeV2StageDSourceIdentity
                    {
                        TextureArchive = 2,
                        TextureRecord = 3,
                        Frame = 0,
                        EffectiveVariantHash = 11,
                    },
                    Width = 4,
                    Height = 4,
                    Pixels = pixels,
                    SourceFilterMode = FilterMode.Point,
                    SourceWrapMode = TextureWrapMode.Repeat,
                    SourceMipCount = 1,
                    IsSrgb = true,
                };
            PortableRuntimeV2StageDAtlasSettings settings =
                new PortableRuntimeV2StageDAtlasSettings
                {
                    MaxAtlasDimension = 64,
                    Gutter = 2,
                    FilterMode = FilterMode.Point,
                    IsSrgb = true,
                };

            PortableRuntimeV2StageDAtlasBuildData build;
            string error;
            Assert.IsTrue(
                PortableRuntimeV2StageDAtlasPacker.TryBuild(
                    new[] { source },
                    settings,
                    out build,
                    out error),
                error);
            Assert.IsNotNull(build);
            Assert.AreEqual(1, build.Manifest.Entries.Length);
            Assert.AreEqual(source.ContentHash, build.Manifest.Entries[0].SourceContentHash);
            Assert.AreEqual(0, build.Manifest.Entries[0].PageIndex);
            Assert.Greater(build.Manifest.Entries[0].NormalizedSamplingRect.width, 0f);
            Assert.LessOrEqual(build.Manifest.Entries[0].NormalizedSamplingRect.xMax, 1f);
            Assert.AreEqual(1, build.Manifest.MipCount);
            Assert.LessOrEqual(build.Manifest.MipCount, build.Manifest.GutterSafeMipCount);

            Texture2D texture = null;
            try
            {
                texture = build.CreateTexture("single-source-single-mip");
                Assert.AreEqual(build.Manifest.MipCount, texture.mipmapCount);
            }
            finally
            {
                if (texture != null)
                    Object.DestroyImmediate(texture);
            }
        }

[Test]
        public void PackerStopsMipChainAtTheFirstGutterUnsafeLevel()
        {
            PortableRuntimeV2StageDSourcePixels first = CreateTestSource(
                1, new Color32(220, 20, 30, 255), 7);
            PortableRuntimeV2StageDSourcePixels second = CreateTestSource(
                2, new Color32(10, 40, 230, 255), 7);
            PortableRuntimeV2StageDAtlasSettings settings =
                new PortableRuntimeV2StageDAtlasSettings
                {
                    MaxAtlasDimension = 256,
                    Gutter = 2,
                    FilterMode = FilterMode.Bilinear,
                    IsSrgb = true,
                };

            PortableRuntimeV2StageDAtlasBuildData build;
            string error;
            Assert.IsTrue(
                PortableRuntimeV2StageDAtlasPacker.TryBuild(
                    new[] { first, second }, settings, out build, out error),
                error);
            Assert.AreEqual(256, build.Manifest.Width);
            Assert.AreEqual(2, build.Manifest.GutterSafeMipCount);
            Assert.AreEqual(2, build.Manifest.MipCount);

            Texture2D texture = null;
            try
            {
                texture = build.CreateTexture("gutter-bounded-page");
                Assert.AreEqual(2, texture.mipmapCount);
            }
            finally
            {
                if (texture != null)
                    Object.DestroyImmediate(texture);
            }
        }

        [Test]
        public void PaddedSlicePreservesEverySourceMipAndRepeatPeriod()
        {
            PortableRuntimeV2StageDSourcePixels source = CreateArraySource();
            Color32[][] padded;
            ulong sourceHash;
            ulong paddedHash;
            string error;
            Assert.IsTrue(PortableRuntimeV2CombinedModelsAtlasArrayData.TryBuildPaddedRepeatSlice(
                source, 4, 4, out padded, out sourceHash, out paddedHash, out error), error);
            Assert.AreEqual(3, padded.Length);
            Assert.AreEqual(PortableRuntimeV2CombinedModelsAtlasArrayData.ComputeMipChainHash(
                source.Width, source.Height, source.SourceMipPixels), sourceHash);
            Assert.AreNotEqual(0UL, paddedHash);
            for (int mip = 0; mip < padded.Length; mip++)
            {
                int sw = Mathf.Max(1, source.Width >> mip);
                int sh = Mathf.Max(1, source.Height >> mip);
                int aw = Mathf.Max(1, 4 >> mip);
                int ah = Mathf.Max(1, 4 >> mip);
                for (int y = 0; y < ah; y++)
                    for (int x = 0; x < aw; x++)
                        Assert.AreEqual(source.SourceMipPixels[mip][(y % sh) * sw + (x % sw)],
                            padded[mip][y * aw + x]);
            }
            Assert.AreEqual(source.SourceMipPixels[2][0], padded[2][0]);
        }

        [Test]
        public void SourceMipDigestIncludesLowerLevelsAndIncompatibleSamplersFailClosed()
        {
            PortableRuntimeV2StageDSourcePixels source = CreateArraySource();
            ulong first = PortableRuntimeV2CombinedModelsAtlasArrayData.ComputeSourceMipChainHash(source);
            source.SourceMipPixels = (Color32[][])source.SourceMipPixels.Clone();
            source.SourceMipPixels[1] = (Color32[])source.SourceMipPixels[1].Clone();
            Color32 changed = source.SourceMipPixels[1][0];
            changed.r = (byte)(changed.r ^ 0x5a);
            source.SourceMipPixels[1][0] = changed;
            ulong second = PortableRuntimeV2CombinedModelsAtlasArrayData.ComputeSourceMipChainHash(source);
            Assert.AreNotEqual(first, second);

            Color32[][] padded;
            ulong sourceHash;
            ulong paddedHash;
            string error;
            source = CreateArraySource();
            source.IsSrgb = false;
            Assert.IsFalse(PortableRuntimeV2CombinedModelsAtlasArrayData.TryBuildPaddedRepeatSlice(
                source, 4, 4, out padded, out sourceHash, out paddedHash, out error));
            source = CreateArraySource();
            source.SourceWrapModeU = TextureWrapMode.Clamp;
            Assert.IsFalse(PortableRuntimeV2CombinedModelsAtlasArrayData.TryBuildPaddedRepeatSlice(
                source, 4, 4, out padded, out sourceHash, out paddedHash, out error));
            source = CreateArraySource();
            source.SourceWrapModeV = TextureWrapMode.Clamp;
            Assert.IsFalse(PortableRuntimeV2CombinedModelsAtlasArrayData.TryBuildPaddedRepeatSlice(
                source, 4, 4, out padded, out sourceHash, out paddedHash, out error));
        }

        [Test]
        public void PaddedUvGradientsKeepSourceSpaceLodAndArrayLimitsFailClosed()
        {
            Vector2 uvScale = PortableRuntimeV2CombinedModelsAtlasArrayData.ComputeUvScale(64, 16, 64, 64);
            Vector2[] gradients =
            {
                new Vector2(0.125f, 0.03125f),
                new Vector2(-0.25f, 0.0625f),
                new Vector2(0f, 0.5f),
            };
            for (int i = 0; i < gradients.Length; i++)
            {
                Vector2 dx = gradients[i];
                Vector2 dy = new Vector2(gradients[i].y, gradients[i].x);
                float sourceLod = PortableRuntimeV2CombinedModelsAtlasArrayData.ComputeSourceSpaceLod(
                    dx, dy, 64, 16, 7);
                float arrayLod = PortableRuntimeV2CombinedModelsAtlasArrayData.ComputeSourceSpaceLod(
                    PortableRuntimeV2CombinedModelsAtlasArrayData.ScaleGradient(dx, uvScale),
                    PortableRuntimeV2CombinedModelsAtlasArrayData.ScaleGradient(dy, uvScale),
                    64, 64, 7);
                Assert.AreEqual(sourceLod, arrayLod, 0.00001f);
            }
            Assert.IsFalse(PortableRuntimeV2CombinedModelsAtlasCatalog.SupportsArrayCapabilities(
                true, 214, 2048, 64, 128, 215));
            Assert.IsFalse(PortableRuntimeV2CombinedModelsAtlasCatalog.SupportsArrayCapabilities(
                false, 215, 2048, 64, 128, 215));
            Assert.IsTrue(PortableRuntimeV2CombinedModelsAtlasCatalog.SupportsArrayCapabilities(
                true, 215, 2048, 64, 128, 215));
        }

        private static PortableRuntimeV2StageDSourcePixels CreateArraySource()
        {
            Color32[] mip0 =
            {
                new Color32(1, 11, 21, 255), new Color32(2, 12, 22, 255),
                new Color32(3, 13, 23, 255), new Color32(4, 14, 24, 255),
                new Color32(5, 15, 25, 255), new Color32(6, 16, 26, 255),
                new Color32(7, 17, 27, 255), new Color32(8, 18, 28, 255),
            };
            Color32[] mip1 =
            {
                new Color32(31, 41, 51, 255), new Color32(32, 42, 52, 255),
            };
            Color32[] mip2 = { new Color32(61, 71, 81, 255) };
            Color32[][] mips = { mip0, mip1, mip2 };
            return new PortableRuntimeV2StageDSourcePixels
            {
                Identity = new PortableRuntimeV2StageDSourceIdentity
                {
                    TextureArchive = 1,
                    TextureRecord = 2,
                    Frame = 0,
                    EffectiveVariantHash = 11,
                },
                Width = 4,
                Height = 2,
                Pixels = mip0,
                SourceMipPixels = mips,
                SourceFilterMode = FilterMode.Point,
                SourceWrapMode = TextureWrapMode.Repeat,
                SourceWrapModeU = TextureWrapMode.Repeat,
                SourceWrapModeV = TextureWrapMode.Repeat,
                SourceMipCount = 3,
                IsSrgb = true,
            };
        }
        private static PortableRuntimeV2StageDSourcePixels CreateTestSource(
            int record, Color32 color, int mipCount)
        {
            Color32[] pixels = new Color32[64 * 64];
            for (int i = 0; i < pixels.Length; i++)
                pixels[i] = color;
            return new PortableRuntimeV2StageDSourcePixels
            {
                Identity = new PortableRuntimeV2StageDSourceIdentity
                {
                    TextureArchive = 1,
                    TextureRecord = record,
                    Frame = 0,
                    EffectiveVariantHash = (ulong)(100 + record),
                },
                Width = 64,
                Height = 64,
                Pixels = pixels,
                SourceFilterMode = FilterMode.Bilinear,
                SourceWrapMode = TextureWrapMode.Clamp,
                SourceMipCount = mipCount,
                IsSrgb = true,
            };
        }

    

[Test]
        public void ArrayShaderUsesSourceScaledGradientsBeforeRepeatWrapping()
        {
            string shaderPath = System.IO.Path.Combine(
                Application.dataPath, "Shaders/PortableRuntimeV2CombinedModelsAtlas.shader");
            string shaderSource = System.IO.File.ReadAllText(shaderPath);
            string gradient = "float2 arrayDx = ddx(i.rawUV) * i.arrayData.xy;";
            string wrap = "localUV.x = i.wrapMode.x > 0.5 ? frac(i.rawUV.x)";
            int gradientIndex = shaderSource.IndexOf(gradient, System.StringComparison.Ordinal);
            int wrapIndex = shaderSource.IndexOf(wrap, System.StringComparison.Ordinal);
            int sampleIndex = shaderSource.IndexOf(
                "_AtlasArray.SampleGrad(", System.StringComparison.Ordinal);

            Assert.GreaterOrEqual(gradientIndex, 0);
            Assert.Greater(wrapIndex, gradientIndex);
            Assert.Greater(sampleIndex, wrapIndex);
            StringAssert.Contains("float2 arrayDy = ddy(i.rawUV) * i.arrayData.xy;", shaderSource);
            StringAssert.DoesNotContain("UNITY_SAMPLE_TEX2DARRAY_LOD(", shaderSource);
        }
}
}
#endif
