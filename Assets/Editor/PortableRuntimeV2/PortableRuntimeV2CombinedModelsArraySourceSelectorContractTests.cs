#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using DaggerfallWorkshop.PortableRuntimeV2;
using NUnit.Framework;
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2.Editor
{
    public sealed class PortableRuntimeV2CombinedModelsArraySourceSelectorContractTests
    {
        private static readonly BindingFlags PrivateStatic = BindingFlags.Static | BindingFlags.NonPublic;
        private static readonly BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;

        [TestCase(PortableRuntimeV2CombinedModelsArraySource.Stock, "STOCK")]
        [TestCase(PortableRuntimeV2CombinedModelsArraySource.PcCooked, "PC_COOKED")]
        [TestCase(PortableRuntimeV2CombinedModelsArraySource.DeviceCache, "DEVICE_CACHE")]
        public void ExplicitExteriorSelectionOverridesThePersistentDefaultWithoutWritingIt(
            PortableRuntimeV2CombinedModelsArraySource mode,
            string expectedLabel)
        {
            bool previousOverride = PortableRuntimeV2CombinedModelsArraySourceSelector.IsDiagnosticOverrideActive;
            PortableRuntimeV2CombinedModelsArraySource previousMode =
                PortableRuntimeV2CombinedModelsArraySourceSelector.EffectiveExteriorSource;
            bool persistentBefore = PortableRuntimeV2DeviceOptimizationSettings.CombinedModelsArrayEnabled;
            string settingsPath = PortableRuntimeV2DeviceOptimizationSettings.SettingsPath;
            bool settingsFileExisted = File.Exists(settingsPath);
            byte[] settingsBytes = settingsFileExisted ? File.ReadAllBytes(settingsPath) : null;

            try
            {
                Assert.IsTrue(
                    PortableRuntimeV2CombinedModelsArraySourceSelector.TrySetDiagnosticSource(mode, out string error),
                    error);
                Assert.AreEqual(expectedLabel,
                    PortableRuntimeV2CombinedModelsArraySourceSelector.GetSourceLabel(
                        PortableRuntimeV2CombinedModelsArraySourceSelector.GetEffectiveSource(true)));
                Assert.IsTrue(PortableRuntimeV2CombinedModelsArraySourceSelector.IsDiagnosticOverrideActive);
                Assert.AreEqual(persistentBefore,
                    PortableRuntimeV2DeviceOptimizationSettings.CombinedModelsArrayEnabled,
                    "The diagnostic selector must not change the persistent optimization preference.");
                Assert.AreEqual(persistentBefore
                        ? PortableRuntimeV2CombinedModelsArraySource.DeviceCache
                        : PortableRuntimeV2CombinedModelsArraySource.Stock,
                    PortableRuntimeV2CombinedModelsArraySourceSelector.GetEffectiveSource(false),
                    "The exterior-only selector must not change interior selection.");
                Assert.AreEqual(settingsFileExisted, File.Exists(settingsPath));
                if (settingsFileExisted)
                    CollectionAssert.AreEqual(settingsBytes, File.ReadAllBytes(settingsPath));
            }
            finally
            {
                if (previousOverride)
                    PortableRuntimeV2CombinedModelsArraySourceSelector.TrySetDiagnosticSource(previousMode, out _);
                else
                    PortableRuntimeV2CombinedModelsArraySourceSelector.ClearDiagnosticSource();
            }
        }

        [TestCase(false, PortableRuntimeV2CombinedModelsArraySource.Stock)]
        [TestCase(true, PortableRuntimeV2CombinedModelsArraySource.DeviceCache)]
        public void PersistentPreferenceStillResolvesToStockOrDeviceCacheWithoutAnOverride(
            bool persistentArrayEnabled,
            PortableRuntimeV2CombinedModelsArraySource expected)
        {
            Assert.AreEqual(
                expected,
                PortableRuntimeV2CombinedModelsArraySourceSelector.ResolveEffectiveSource(
                    true,
                    persistentArrayEnabled,
                    false,
                    PortableRuntimeV2CombinedModelsArraySource.PcCooked));
            Assert.AreEqual(
                expected,
                PortableRuntimeV2CombinedModelsArraySourceSelector.ResolveEffectiveSource(
                    false,
                    persistentArrayEnabled,
                    true,
                    PortableRuntimeV2CombinedModelsArraySource.PcCooked));
        }

        [Test]
        public void SelectorCyclesExactlyThreeModesInBothDirections()
        {
            PortableRuntimeV2CombinedModelsArraySource[] modes =
            {
                PortableRuntimeV2CombinedModelsArraySource.Stock,
                PortableRuntimeV2CombinedModelsArraySource.PcCooked,
                PortableRuntimeV2CombinedModelsArraySource.DeviceCache,
            };
            Assert.AreEqual(PortableRuntimeV2CombinedModelsArraySource.PcCooked,
                PortableRuntimeV2CombinedModelsArraySourceSelector.Next(modes[0], 1));
            Assert.AreEqual(PortableRuntimeV2CombinedModelsArraySource.DeviceCache,
                PortableRuntimeV2CombinedModelsArraySourceSelector.Next(modes[1], 1));
            Assert.AreEqual(PortableRuntimeV2CombinedModelsArraySource.Stock,
                PortableRuntimeV2CombinedModelsArraySourceSelector.Next(modes[2], 1));
            Assert.AreEqual(PortableRuntimeV2CombinedModelsArraySource.DeviceCache,
                PortableRuntimeV2CombinedModelsArraySourceSelector.Next(modes[0], -1));
            Assert.AreEqual(PortableRuntimeV2CombinedModelsArraySource.Stock,
                PortableRuntimeV2CombinedModelsArraySourceSelector.Next(modes[1], -1));
            Assert.AreEqual(PortableRuntimeV2CombinedModelsArraySource.PcCooked,
                PortableRuntimeV2CombinedModelsArraySourceSelector.Next(modes[2], -1));
            Assert.AreEqual(3, Enum.GetValues(typeof(PortableRuntimeV2CombinedModelsArraySource)).Length);
        }

        [Test]
        public void ExistingPcCookedCatalogContainsValidatedArrayPagesAndSharedShaderMaterials()
        {
            PortableRuntimeV2CombinedModelsAtlasCatalog catalog = Resources.Load<PortableRuntimeV2CombinedModelsAtlasCatalog>(
                PortableRuntimeV2CombinedModelsAtlasTarget.PcCookedCatalogResourcePath);
            Assert.IsNotNull(catalog, "The existing PC-cooked catalog must remain packaged in Resources.");
            Assert.IsTrue(catalog.ValidateCatalog(out string error), error);
            Assert.AreEqual(4, catalog.PageCount);

            for (int i = 0; i < catalog.Pages.Count; i++)
            {
                PortableRuntimeV2CombinedModelsAtlasCatalog.Page page = catalog.Pages[i];
                Assert.IsNotNull(page.TextureArray, "PC-cooked Array page " + i + " is missing.");
                Assert.IsNotNull(page.Material, "PC-cooked page material " + i + " is missing.");
                Assert.AreEqual(PortableRuntimeV2CombinedModelsAtlasCatalog.ArrayShaderName, page.Material.shader.name);
                Assert.AreSame(page.TextureArray, page.Material.GetTexture("_AtlasArray"));
            }

            PortableRuntimeV2CombinedModelsAtlasCatalog metadata = Resources.Load<PortableRuntimeV2CombinedModelsAtlasCatalog>(
                PortableRuntimeV2CombinedModelsAtlasTarget.CatalogResourcePath);
            Assert.IsNotNull(metadata, "The device-cache path must retain its metadata-only catalog.");
            Assert.IsTrue(metadata.ValidateDeviceRuntimeMetadataCatalog(out error), error);
            for (int i = 0; i < metadata.Pages.Count; i++)
            {
                Assert.IsNull(metadata.Pages[i].TextureArray);
                Assert.IsNull(metadata.Pages[i].Material);
            }
        }

        [Test]
        public void OwnerCensusCountsOnlyRendererOwnedArrayMeshAndMaterialsBySource()
        {
            List<GameObject> owners = new List<GameObject>();
            List<Material> stockMaterials = new List<Material>();
            List<Mesh> stockMeshes = new List<Mesh>();
            Shader shader = Shader.Find("Standard") ?? Shader.Find("Unlit/Color");
            Assert.IsNotNull(shader);

            try
            {
                PortableRuntimeV2CombinedModelsAtlasTarget stock = CreateOwner(
                    "stock", true, false, PortableRuntimeV2CombinedModelsArraySource.Stock, false,
                    shader, owners, stockMaterials, stockMeshes);
                PortableRuntimeV2CombinedModelsAtlasTarget pcCooked = CreateOwner(
                    "pc-cooked", true, true, PortableRuntimeV2CombinedModelsArraySource.PcCooked, false,
                    shader, owners, stockMaterials, stockMeshes);
                PortableRuntimeV2CombinedModelsAtlasTarget deviceCache = CreateOwner(
                    "device-cache", true, true, PortableRuntimeV2CombinedModelsArraySource.DeviceCache, false,
                    shader, owners, stockMaterials, stockMeshes);
                CreateOwner(
                    "lost-ownership", true, true, PortableRuntimeV2CombinedModelsArraySource.PcCooked, true,
                    shader, owners, stockMaterials, stockMeshes);
                CreateOwner(
                    "interior", false, true, PortableRuntimeV2CombinedModelsArraySource.DeviceCache, false,
                    shader, owners, stockMaterials, stockMeshes);

                Assert.AreEqual(PortableRuntimeV2CombinedModelsArraySource.Stock, stock.AppliedArraySource);
                Assert.AreEqual(PortableRuntimeV2CombinedModelsArraySource.PcCooked, pcCooked.AppliedArraySource);
                Assert.AreEqual(PortableRuntimeV2CombinedModelsArraySource.DeviceCache, deviceCache.AppliedArraySource);

                MethodInfo census = typeof(PortableRuntimeV2CombinedModelsAtlasTarget).GetMethod(
                    "CountCurrentPresentationTargets", PrivateStatic);
                Assert.IsNotNull(census);
                object[] args = { GetTargets(owners), null, 0, 0, 0, 0, 0, 0 };
                census.Invoke(null, args);

                Assert.AreEqual(4, args[2], "Only exterior renderers belong to this census.");
                Assert.AreEqual(2, args[3], "Two renderer-owned Array presentations should be counted.");
                Assert.AreEqual(2, args[4], "Stock and ownership-rejected targets remain stock/fallback.");
                Assert.AreEqual(4, args[5], "All exterior fixtures have a captured stock presentation.");
                Assert.AreEqual(1, args[6], "Only the PC-cooked renderer should count under PC_COOKED.");
                Assert.AreEqual(1, args[7], "Only the device-cache renderer should count under DEVICE_CACHE.");
            }
            finally
            {
                for (int i = 0; i < owners.Count; i++)
                    if (owners[i] != null)
                        UnityEngine.Object.DestroyImmediate(owners[i]);
                for (int i = 0; i < stockMaterials.Count; i++)
                    if (stockMaterials[i] != null)
                        UnityEngine.Object.DestroyImmediate(stockMaterials[i]);
                for (int i = 0; i < stockMeshes.Count; i++)
                    if (stockMeshes[i] != null)
                        UnityEngine.Object.DestroyImmediate(stockMeshes[i]);
            }
        }

        private static PortableRuntimeV2CombinedModelsAtlasTarget CreateOwner(
            string name,
            bool exterior,
            bool arrayApplied,
            PortableRuntimeV2CombinedModelsArraySource source,
            bool breakOwnership,
            Shader shader,
            IList<GameObject> owners,
            IList<Material> materials,
            IList<Mesh> meshes)
        {
            GameObject gameObject = new GameObject("ArraySourceSelectorContract_" + name);
            owners.Add(gameObject);
            MeshFilter meshFilter = gameObject.AddComponent<MeshFilter>();
            MeshRenderer meshRenderer = gameObject.AddComponent<MeshRenderer>();
            PortableRuntimeV2CombinedModelsAtlasTarget target =
                gameObject.AddComponent<PortableRuntimeV2CombinedModelsAtlasTarget>();
            Mesh stockMesh = new Mesh { name = name + ".Stock" };
            Mesh atlasMesh = new Mesh { name = name + ".Array" };
            Mesh foreignMesh = new Mesh { name = name + ".Foreign" };
            Material stockMaterial = new Material(shader) { name = name + ".StockMaterial" };
            Material arrayMaterial = new Material(shader) { name = name + ".ArrayMaterial" };
            Material foreignMaterial = new Material(shader) { name = name + ".ForeignMaterial" };
            meshes.Add(stockMesh);
            meshes.Add(foreignMesh);
            materials.Add(stockMaterial);
            materials.Add(arrayMaterial);
            materials.Add(foreignMaterial);

            SetField(target, "meshFilter", meshFilter);
            SetField(target, "meshRenderer", meshRenderer);
            SetField(target, "exteriorSource", exterior);
            SetField(target, "interiorSource", !exterior);
            SetField(target, "stockMesh", stockMesh);
            SetField(target, "stockMaterials", new[] { stockMaterial });
            SetField(target, "atlasMesh", atlasMesh);
            SetField(target, "atlasMaterials", new[] { arrayMaterial });
            SetField(target, "atlasApplied", arrayApplied);
            SetField(target, "preparedAtlasSource", source);
            SetField(target, "appliedAtlasSource", source);

            meshFilter.sharedMesh = arrayApplied ? atlasMesh : stockMesh;
            meshRenderer.sharedMaterials = arrayApplied ? new[] { arrayMaterial } : new[] { stockMaterial };
            if (breakOwnership)
            {
                meshFilter.sharedMesh = foreignMesh;
                meshRenderer.sharedMaterials = new[] { foreignMaterial };
            }

            return target;
        }

        private static PortableRuntimeV2CombinedModelsAtlasTarget[] GetTargets(IList<GameObject> owners)
        {
            PortableRuntimeV2CombinedModelsAtlasTarget[] targets =
                new PortableRuntimeV2CombinedModelsAtlasTarget[owners.Count];
            for (int i = 0; i < owners.Count; i++)
                targets[i] = owners[i].GetComponent<PortableRuntimeV2CombinedModelsAtlasTarget>();
            return targets;
        }

        private static void SetField(object target, string fieldName, object value)
        {
            FieldInfo field = target.GetType().GetField(fieldName, PrivateInstance);
            Assert.IsNotNull(field, "Missing target field " + fieldName);
            field.SetValue(target, value);
        }
    }
}
#endif
