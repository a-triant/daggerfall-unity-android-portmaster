#if UNITY_EDITOR
using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityStandardAssets.Water;

namespace DaggerfallWorkshop.PortableRuntimeV2.Tests
{
    public sealed class PortableRuntimeV2InsideeStartupPropertyContractTests
    {
        private const string StockWaterMaterialPath =
            "Assets/Standard Assets/Environment/Water (Basic)/Materials/WaterBasicDaytime.mat";
        private const string AutomapShaderName = "Daggerfall/Automap";
        private const string StaticShaderName = "Portable Runtime V2/RK3326/Default";
        private const string NonTextureBumpMapShaderName = "Hidden/PortableRuntimeV2/NonTextureBumpMapContractTest";
        private const string DungeonWaterReplacementMethodName = "TryApplyDungeonWaterReplacement";
        private const string CopyOptionalBumpMapMethodName = "CopyOptionalBumpMap";

        [Test]
        public void FailedDungeonWaterReplacementKeepsStockMaterialAndWaterBasicEnabled()
        {
            Material stockMaterial = CreateStockWaterMaterial();

            GameObject waterObject = new GameObject("water replacement failure contract");
            try
            {
                MeshRenderer renderer = waterObject.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = stockMaterial;
                WaterBasic waterBasic = waterObject.AddComponent<WaterBasic>();
                Assert.IsTrue(waterBasic.enabled);

                bool applied = InvokeWaterReplacement(renderer, null);

                Assert.IsFalse(applied);
                Assert.AreSame(stockMaterial, renderer.sharedMaterial);
                Assert.IsTrue(waterBasic.enabled);
            }
            finally
            {
                Object.DestroyImmediate(waterObject);
                Object.DestroyImmediate(stockMaterial);
            }
        }

        [Test]
        public void SuccessfulDungeonWaterReplacementDisablesOnlyItsWaterBasicDriver()
        {
            Material stockMaterial = CreateStockWaterMaterial();
            Shader replacementShader = Shader.Find("Portable Runtime V2/RK3326/DungeonWater");
            Assert.IsNotNull(replacementShader, "The RK dungeon-water shader must be available.");
            Material replacementMaterial = new Material(replacementShader);
            GameObject waterObject = new GameObject("water replacement success contract");
            GameObject unrelatedWaterObject = new GameObject("unrelated stock water contract");

            try
            {
                MeshRenderer renderer = waterObject.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = stockMaterial;
                WaterBasic waterBasic = waterObject.AddComponent<WaterBasic>();

                MeshRenderer unrelatedRenderer = unrelatedWaterObject.AddComponent<MeshRenderer>();
                unrelatedRenderer.sharedMaterial = stockMaterial;
                WaterBasic unrelatedWaterBasic = unrelatedWaterObject.AddComponent<WaterBasic>();

                bool applied = InvokeWaterReplacement(renderer, replacementMaterial);

                Assert.IsTrue(applied);
                Assert.AreSame(replacementMaterial, renderer.sharedMaterial);
                Assert.IsFalse(waterBasic.enabled);
                Assert.IsTrue(unrelatedWaterBasic.enabled);
                Assert.AreSame(stockMaterial, unrelatedRenderer.sharedMaterial);
            }
            finally
            {
                Object.DestroyImmediate(waterObject);
                Object.DestroyImmediate(unrelatedWaterObject);
                Object.DestroyImmediate(replacementMaterial);
                Object.DestroyImmediate(stockMaterial);
            }
        }

        [Test]
        public void DungeonWaterReplacementHandoffRemainsBehindExistingFailureGuards()
        {
            string source = ReadSource("Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2RK3326Profile.cs");
            int methodStart = source.IndexOf("public static bool ApplyDungeonWaterMaterial(", System.StringComparison.Ordinal);
            Assert.That(methodStart, Is.GreaterThanOrEqualTo(0));

            int helperStart = source.IndexOf(
                "private static bool TryApplyDungeonWaterReplacement(",
                methodStart,
                System.StringComparison.Ordinal);
            Assert.That(helperStart, Is.GreaterThan(methodStart));

            string applyMethod = source.Substring(methodStart, helperStart - methodStart);
            int inactiveGuard = applyMethod.IndexOf("if (!IsActive || waterObject == null)", System.StringComparison.Ordinal);
            int rendererGuard = applyMethod.IndexOf("if (renderer == null)", System.StringComparison.Ordinal);
            int sourceGuard = applyMethod.IndexOf("if (source == null ||", System.StringComparison.Ordinal);
            int materialGuard = applyMethod.IndexOf("if (dungeonWaterMaterial == null)", System.StringComparison.Ordinal);
            int handoff = applyMethod.IndexOf("return TryApplyDungeonWaterReplacement(renderer, dungeonWaterMaterial);", System.StringComparison.Ordinal);

            Assert.That(inactiveGuard, Is.GreaterThanOrEqualTo(0));
            Assert.That(rendererGuard, Is.GreaterThan(inactiveGuard));
            Assert.That(sourceGuard, Is.GreaterThan(rendererGuard));
            Assert.That(materialGuard, Is.GreaterThan(sourceGuard));
            Assert.That(handoff, Is.GreaterThan(materialGuard));
        }

        [Test]
        public void AutomapBumpCopyRejectsUnsupportedSourceAndDestinationMaterials()
        {
            Shader staticShader = Shader.Find(StaticShaderName);
            Shader automapShader = Shader.Find(AutomapShaderName);
            Assert.IsNotNull(staticShader, "The RK static shader must be available.");
            Assert.IsNotNull(automapShader, "The automap shader must be available.");

            Material unsupportedSource = new Material(staticShader);
            Material supportedDestination = new Material(automapShader);
            Material supportedSource = new Material(automapShader);
            Material unsupportedDestination = new Material(staticShader);
            Texture2D sentinel = new Texture2D(2, 2);

            try
            {
                int bumpMap = Shader.PropertyToID("_BumpMap");
                Assert.IsFalse(unsupportedSource.HasProperty(bumpMap));
                Assert.IsTrue(supportedDestination.HasProperty(bumpMap));
                Assert.IsTrue(supportedSource.HasProperty(bumpMap));
                Assert.IsFalse(unsupportedDestination.HasProperty(bumpMap));

                supportedDestination.SetTexture(bumpMap, sentinel);
                Assert.IsFalse(InvokeBumpMapCopy(unsupportedSource, supportedDestination));
                Assert.AreSame(sentinel, supportedDestination.GetTexture(bumpMap));
                Assert.IsFalse(InvokeBumpMapCopy(supportedSource, unsupportedDestination));
            }
            finally
            {
                Object.DestroyImmediate(unsupportedSource);
                Object.DestroyImmediate(supportedDestination);
                Object.DestroyImmediate(supportedSource);
                Object.DestroyImmediate(unsupportedDestination);
                Object.DestroyImmediate(sentinel);
            }
        }

        [Test]
        public void AutomapBumpCopyRejectsHasPropertyWhenBumpMapIsNotATexture()
        {
            Shader nonTextureShader = Shader.Find(NonTextureBumpMapShaderName);
            Shader automapShader = Shader.Find(AutomapShaderName);
            Assert.IsNotNull(nonTextureShader, "The non-texture bump contract test shader must be available.");
            Assert.IsNotNull(automapShader, "The automap shader must be available.");

            Material nonTextureSource = new Material(nonTextureShader);
            Material textureDestination = new Material(automapShader);
            Material textureSource = new Material(automapShader);
            Material nonTextureDestination = new Material(nonTextureShader);
            Texture2D sentinel = new Texture2D(2, 2);

            try
            {
                int bumpMap = Shader.PropertyToID("_BumpMap");
                Assert.IsTrue(nonTextureSource.HasProperty(bumpMap));
                CollectionAssert.DoesNotContain(nonTextureSource.GetTexturePropertyNames(), "_BumpMap");
                Assert.IsTrue(textureDestination.HasProperty(bumpMap));
                textureDestination.SetTexture(bumpMap, sentinel);

                Assert.IsFalse(InvokeBumpMapCopy(nonTextureSource, textureDestination));
                Assert.AreSame(sentinel, textureDestination.GetTexture(bumpMap));

                Assert.IsTrue(textureSource.HasProperty(bumpMap));
                Assert.IsTrue(nonTextureDestination.HasProperty(bumpMap));
                CollectionAssert.DoesNotContain(nonTextureDestination.GetTexturePropertyNames(), "_BumpMap");
                Assert.IsFalse(InvokeBumpMapCopy(textureSource, nonTextureDestination));
            }
            finally
            {
                Object.DestroyImmediate(nonTextureSource);
                Object.DestroyImmediate(textureDestination);
                Object.DestroyImmediate(textureSource);
                Object.DestroyImmediate(nonTextureDestination);
                Object.DestroyImmediate(sentinel);
            }
        }

        [Test]
        public void AutomapBumpCopyTransfersTextureWhenBothMaterialsExposeTextureProperty()
        {
            Shader automapShader = Shader.Find(AutomapShaderName);
            Assert.IsNotNull(automapShader, "The automap shader must be available.");

            Material source = new Material(automapShader);
            Material destination = new Material(automapShader);
            Texture2D bumpMap = new Texture2D(2, 2);

            try
            {
                int bumpMapProperty = Shader.PropertyToID("_BumpMap");
                source.SetTexture(bumpMapProperty, bumpMap);

                Assert.IsTrue(InvokeBumpMapCopy(source, destination));
                Assert.AreSame(bumpMap, destination.GetTexture(bumpMapProperty));
            }
            finally
            {
                Object.DestroyImmediate(source);
                Object.DestroyImmediate(destination);
                Object.DestroyImmediate(bumpMap);
            }
        }

        private static bool InvokeWaterReplacement(Renderer renderer, Material replacementMaterial)
        {
            MethodInfo method = typeof(PortableRuntimeV2RK3326Profile).GetMethod(
                DungeonWaterReplacementMethodName,
                BindingFlags.NonPublic | BindingFlags.Static);
            Assert.IsNotNull(method, "The water replacement contract helper must remain available.");
            return (bool)method.Invoke(null, new object[] { renderer, replacementMaterial });
        }

        private static Material CreateStockWaterMaterial()
        {
            Material stockAsset = AssetDatabase.LoadAssetAtPath<Material>(StockWaterMaterialPath);
            Assert.IsNotNull(stockAsset, "The stock WaterBasic material asset must be available.");
            Assert.IsTrue(stockAsset.HasProperty("WaveSpeed"), "The stock material must retain WaterBasic's wave property.");
            Assert.IsTrue(stockAsset.HasProperty("_WaveScale"), "The stock material must retain WaterBasic's scale property.");
            return new Material(stockAsset);
        }

        private static bool InvokeBumpMapCopy(Material source, Material destination)
        {
            MethodInfo method = typeof(AutomapModel).GetMethod(
                CopyOptionalBumpMapMethodName,
                BindingFlags.NonPublic | BindingFlags.Static);
            Assert.IsNotNull(method, "The guarded bump-copy contract helper must remain available.");
            return (bool)method.Invoke(null, new object[] { source, destination });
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
