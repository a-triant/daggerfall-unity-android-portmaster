#if UNITY_EDITOR
using System.Reflection;
using System.Collections.Generic;
using DaggerfallWorkshop.PortableRuntimeV2;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2.Tests
{
    public sealed class PortableRuntimeV2RdbArrayResourceManifestContractTests
    {
        private const string CatalogPath =
            "PortableRuntimeV2/RdbCombinedModels/GlobalRdbArrayDataset_v2/RdbCombinedModelsArrayCatalog";

        [Test]
        public void ManifestCopiesAllAcceptedRdbEntriesAndPageMetadataWithoutAssetReferences()
        {
            PortableRuntimeV2CombinedModelsAtlasCatalog source =
                Resources.Load<PortableRuntimeV2CombinedModelsAtlasCatalog>(CatalogPath);
            Assert.IsNotNull(source, "The accepted RDB catalog must be present.");
            string sourceError;
            Assert.IsTrue(source.ValidateRdbCatalog(out sourceError), sourceError);

            PortableRuntimeV2RdbArrayResourceManifest manifest =
                ScriptableObject.CreateInstance<PortableRuntimeV2RdbArrayResourceManifest>();
            try
            {
                string error;
                Assert.IsTrue(manifest.CopyFromAcceptedCatalog(
                    source,
                    AssetDatabase.GetAssetPath,
                    out error), error);
                Assert.IsTrue(manifest.Validate(out error), error);
                Assert.AreEqual(source.DatasetId, manifest.DatasetId);
                Assert.AreEqual(source.MaxArrayDimension, manifest.MaxArrayDimension);
                Assert.AreEqual(44, manifest.PageCount);
                Assert.AreEqual(297, manifest.EntryCount);

                for (int i = 0; i < source.PageCount; i++)
                {
                    PortableRuntimeV2CombinedModelsAtlasCatalog.Page original = source.Pages[i];
                    PortableRuntimeV2RdbArrayResourceManifest.Page copied = manifest.Pages[i];
                    Assert.AreEqual(ToResourcesPath(AssetDatabase.GetAssetPath(original.TextureArray), ".asset"),
                        copied.TextureArrayResourcePath, "array page " + i);
                    Assert.AreEqual(ToResourcesPath(AssetDatabase.GetAssetPath(original.Material), ".mat"),
                        copied.MaterialResourcePath, "material page " + i);
                    Assert.AreEqual(original.CompatibilityHash, copied.CompatibilityHash);
                    Assert.AreEqual(original.AtlasHash, copied.AtlasHash);
                    Assert.AreEqual(original.ArrayWidth, copied.ArrayWidth);
                    Assert.AreEqual(original.ArrayHeight, copied.ArrayHeight);
                    Assert.AreEqual(original.SliceCount, copied.SliceCount);
                    Assert.AreEqual(original.MipCount, copied.MipCount);
                    Assert.AreEqual(original.SourceTextureFormat, copied.SourceTextureFormat);
                    Assert.AreEqual(original.SourceGraphicsFormat, copied.SourceGraphicsFormat);
                    Assert.AreEqual(original.IsSrgb, copied.IsSrgb);
                    Assert.AreEqual(original.FilterMode, copied.FilterMode);
                    Assert.AreEqual(original.AnisoLevel, copied.AnisoLevel);
                    Assert.AreEqual(original.MipMapBias, copied.MipMapBias);
                    Assert.AreEqual(original.SourceWrapModeU, copied.SourceWrapModeU);
                    Assert.AreEqual(original.SourceWrapModeV, copied.SourceWrapModeV);
                }

                for (int i = 0; i < source.EntryCount; i++)
                {
                    PortableRuntimeV2CombinedModelsAtlasCatalog.Entry expected = source.Entries[i];
                    PortableRuntimeV2CombinedModelsAtlasCatalog.Entry actual;
                    PortableRuntimeV2RdbArrayResourceManifest.Page foundPage;
                    Assert.IsTrue(manifest.TryFind(
                        expected.TextureArchive,
                        expected.TextureRecord,
                        expected.Frame,
                        expected.EffectiveVariantHash,
                        expected.CompatibilityHash,
                        out actual,
                        out foundPage), "entry " + i);
                    AssertEntriesEqual(expected, actual, i);
                    Assert.AreEqual(source.Pages[expected.PageIndex].AtlasHash, foundPage.AtlasHash,
                        "page mapping for entry " + i);
                }

                foreach (FieldInfo field in typeof(PortableRuntimeV2RdbArrayResourceManifest.Page)
                    .GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
                {
                    Assert.IsFalse(typeof(Object).IsAssignableFrom(field.FieldType),
                        "Path-only page manifest must not retain Unity object references: " + field.Name);
                }
            }
            finally
            {
                Object.DestroyImmediate(manifest);
            }
        }

        [Test]
        public void ManifestRejectsPageAssetOutsideResourcesWithoutPartialCopy()
        {
            PortableRuntimeV2CombinedModelsAtlasCatalog source =
                Resources.Load<PortableRuntimeV2CombinedModelsAtlasCatalog>(CatalogPath);
            Assert.IsNotNull(source);
            Object rejectedTexture = source.Pages[0].TextureArray;

            PortableRuntimeV2RdbArrayResourceManifest manifest =
                ScriptableObject.CreateInstance<PortableRuntimeV2RdbArrayResourceManifest>();
            try
            {
                string error;
                Assert.IsFalse(manifest.CopyFromAcceptedCatalog(
                    source,
                    asset => ReferenceEquals(asset, rejectedTexture)
                        ? "Assets/NotAResource/RdbArray_F000.asset"
                        : AssetDatabase.GetAssetPath(asset),
                    out error));
                StringAssert.Contains("Resources asset path", error);
                Assert.AreEqual(0, manifest.PageCount);
                Assert.AreEqual(0, manifest.EntryCount);
            }
            finally
            {
                Object.DestroyImmediate(manifest);
            }
        }

        [Test]
        public void PersistedPathManifestHasNoPageAssetDependencyClosure()
        {
            const string assetPath =
                "Assets/Resources/PortableRuntimeV2/RdbCombinedModels/GlobalRdbArrayDataset_v2/RdbCombinedModelsArrayManifest.asset";
            PortableRuntimeV2RdbArrayResourceManifest manifest =
                AssetDatabase.LoadAssetAtPath<PortableRuntimeV2RdbArrayResourceManifest>(assetPath);
            Assert.IsNotNull(manifest);
            string[] dependencies = AssetDatabase.GetDependencies(assetPath, true);
            for (int i = 0; i < dependencies.Length; i++)
            {
                StringAssert.DoesNotContain("/Arrays/", dependencies[i]);
                StringAssert.DoesNotContain("/Materials/", dependencies[i]);
                StringAssert.DoesNotContain("RdbCombinedModelsArrayCatalog.asset", dependencies[i]);
            }
        }

        [Test]
        public void SharedPageLeaseUnloadsOnlyAfterLastOwnerAndCanBeReacquired()
        {
            PortableRuntimeV2RdbArrayResourceManifest manifest =
                Resources.Load<PortableRuntimeV2RdbArrayResourceManifest>(
                    "PortableRuntimeV2/RdbCombinedModels/GlobalRdbArrayDataset_v2/RdbCombinedModelsArrayManifest");
            Assert.IsNotNull(manifest);
            Assert.AreEqual(0, PortableRuntimeV2RdbArrayPageResourceCache.ActivePageCount);
            Assert.AreEqual(0, PortableRuntimeV2RdbArrayPageResourceCache.ActiveOwnerCount);

            List<Object> unloaded = new List<Object>();
            Assert.IsTrue(PortableRuntimeV2RdbArrayPageResourceCache.SetEditorUnloaderForTests(
                unloaded.Add));
            PortableRuntimeV2RdbArrayPageResourceCache.Lease first = null;
            PortableRuntimeV2RdbArrayPageResourceCache.Lease second = null;
            try
            {
                string error;
                Assert.IsTrue(PortableRuntimeV2RdbArrayPageResourceCache.TryAcquire(
                    manifest, 0, out first, out error), error);
                Assert.IsTrue(PortableRuntimeV2RdbArrayPageResourceCache.TryAcquire(
                    manifest, 0, out second, out error), error);
                Assert.IsNotNull(first.TextureArray);
                Assert.IsNotNull(first.Material);
                Assert.AreSame(first.TextureArray, second.TextureArray);
                Assert.AreSame(first.Material, second.Material);
                Assert.AreEqual(1, PortableRuntimeV2RdbArrayPageResourceCache.ActivePageCount);
                Assert.AreEqual(2, PortableRuntimeV2RdbArrayPageResourceCache.ActiveOwnerCount);

                Object expectedMaterial = first.Material;
                Object expectedArray = first.TextureArray;
                first.Dispose();
                first = null;
                Assert.AreEqual(1, PortableRuntimeV2RdbArrayPageResourceCache.ActivePageCount);
                Assert.AreEqual(1, PortableRuntimeV2RdbArrayPageResourceCache.ActiveOwnerCount);
                Assert.AreEqual(0, unloaded.Count);

                second.Dispose();
                second = null;
                Assert.AreEqual(0, PortableRuntimeV2RdbArrayPageResourceCache.ActivePageCount);
                Assert.AreEqual(0, PortableRuntimeV2RdbArrayPageResourceCache.ActiveOwnerCount);
                CollectionAssert.AreEqual(new[] { expectedMaterial, expectedArray }, unloaded);

                Assert.IsTrue(PortableRuntimeV2RdbArrayPageResourceCache.TryAcquire(
                    manifest, 0, out first, out error), error);
                Assert.AreSame(expectedArray, first.TextureArray);
                Assert.AreSame(expectedMaterial, first.Material);
                first.Dispose();
                first = null;
                Assert.AreEqual(0, PortableRuntimeV2RdbArrayPageResourceCache.ActivePageCount);
                Assert.AreEqual(0, PortableRuntimeV2RdbArrayPageResourceCache.ActiveOwnerCount);
                Assert.AreEqual(4, unloaded.Count);
            }
            finally
            {
                if (first != null)
                    first.Dispose();
                if (second != null)
                    second.Dispose();
                Assert.IsTrue(PortableRuntimeV2RdbArrayPageResourceCache.ResetEditorTestHooks());
            }
        }

        [Test]
        public void AssetBackedPageLeaseSurvivesRendererHandoffAndStockRestoration()
        {
            PortableRuntimeV2RdbArrayResourceManifest manifest =
                Resources.Load<PortableRuntimeV2RdbArrayResourceManifest>(
                    "PortableRuntimeV2/RdbCombinedModels/GlobalRdbArrayDataset_v2/RdbCombinedModelsArrayManifest");
            Assert.IsNotNull(manifest);
            Assert.AreEqual(0, PortableRuntimeV2RdbArrayPageResourceCache.ActivePageCount);
            Assert.AreEqual(0, PortableRuntimeV2RdbArrayPageResourceCache.ActiveOwnerCount);

            List<Object> unloaded = new List<Object>();
            Assert.IsTrue(PortableRuntimeV2RdbArrayPageResourceCache.SetEditorUnloaderForTests(
                unloaded.Add));

            PortableRuntimeV2RdbArrayPageResourceCache.Lease lease = null;
            GameObject source = null;
            GameObject target = null;
            Mesh stockMesh = null;
            Mesh targetMesh = null;
            Material stockMaterial = null;
            MeshRenderer sourceRenderer = null;
            MeshRenderer targetRenderer = null;
            MeshFilter targetFilter = null;
            try
            {
                string error;
                Assert.IsTrue(PortableRuntimeV2RdbArrayPageResourceCache.TryAcquire(
                    manifest, 0, out lease, out error), error);
                Object expectedPageMaterial = lease.Material;
                Object expectedPageArray = lease.TextureArray;

                source = new GameObject("RdbArrayLeaseHandoff.Source");
                MeshFilter sourceFilter = source.AddComponent<MeshFilter>();
                sourceRenderer = source.AddComponent<MeshRenderer>();
                stockMesh = new Mesh { name = "RdbArrayLeaseHandoff.Stock" };
                stockMesh.vertices = new[] { Vector3.zero, Vector3.right, Vector3.up };
                stockMesh.triangles = new[] { 0, 1, 2 };
                stockMesh.RecalculateNormals();
                sourceFilter.sharedMesh = stockMesh;
                stockMaterial = new Material(lease.Material);
                sourceRenderer.sharedMaterial = stockMaterial;

                target = new GameObject("RdbArrayLeaseHandoff.Target");
                targetFilter = target.AddComponent<MeshFilter>();
                targetRenderer = target.AddComponent<MeshRenderer>();
                targetMesh = new Mesh { name = "RdbArrayLeaseHandoff.Array" };
                targetMesh.vertices = new[] { Vector3.zero, Vector3.right, Vector3.up };
                targetMesh.triangles = new[] { 0, 1, 2 };
                targetMesh.RecalculateNormals();
                targetFilter.sharedMesh = targetMesh;
                targetRenderer.sharedMaterial = lease.Material;
                targetRenderer.enabled = false;

                Mesh exactStockMesh = sourceFilter.sharedMesh;
                Material exactStockMaterial = sourceRenderer.sharedMaterial;
                Assert.IsTrue(PortableRuntimeV2RdbCombinedModelsArrayOwner.TryCommitRendererHandoff(
                    sourceRenderer, true, targetRenderer));
                Assert.IsFalse(sourceRenderer.enabled);
                Assert.IsTrue(targetRenderer.enabled);
                Assert.AreSame(exactStockMesh, sourceFilter.sharedMesh);
                Assert.AreSame(exactStockMaterial, sourceRenderer.sharedMaterial);
                Assert.AreEqual(1, PortableRuntimeV2RdbArrayPageResourceCache.ActiveOwnerCount);

                PortableRuntimeV2RdbCombinedModelsArrayOwner.RestoreRendererHandoff(
                    sourceRenderer, true, targetRenderer);
                Assert.IsTrue(sourceRenderer.enabled);
                Assert.IsFalse(targetRenderer.enabled);
                Assert.AreSame(exactStockMesh, sourceFilter.sharedMesh);
                Assert.AreSame(exactStockMaterial, sourceRenderer.sharedMaterial);

                targetRenderer.sharedMaterials = System.Array.Empty<Material>();
                targetFilter.sharedMesh = null;
                Object.DestroyImmediate(target);
                target = null;
                Object.DestroyImmediate(targetMesh);
                targetMesh = null;
                Object.DestroyImmediate(stockMaterial);
                stockMaterial = null;

                lease.Dispose();
                lease = null;
                CollectionAssert.AreEqual(new[] { expectedPageMaterial, expectedPageArray }, unloaded);
                Assert.AreEqual(0, PortableRuntimeV2RdbArrayPageResourceCache.ActivePageCount);
                Assert.AreEqual(0, PortableRuntimeV2RdbArrayPageResourceCache.ActiveOwnerCount);
            }
            finally
            {
                if (sourceRenderer != null && targetRenderer != null)
                    PortableRuntimeV2RdbCombinedModelsArrayOwner.RestoreRendererHandoff(
                        sourceRenderer, true, targetRenderer);
                if (targetRenderer != null)
                {
                    targetRenderer.enabled = false;
                    targetRenderer.sharedMaterials = System.Array.Empty<Material>();
                }
                if (targetFilter != null)
                    targetFilter.sharedMesh = null;
                if (target != null)
                    Object.DestroyImmediate(target);
                if (targetMesh != null)
                    Object.DestroyImmediate(targetMesh);
                if (stockMaterial != null)
                    Object.DestroyImmediate(stockMaterial);
                if (source != null)
                    Object.DestroyImmediate(source);
                if (stockMesh != null)
                    Object.DestroyImmediate(stockMesh);
                if (lease != null)
                    lease.Dispose();
                Assert.IsTrue(PortableRuntimeV2RdbArrayPageResourceCache.ResetEditorTestHooks());
            }
        }

        [Test]
        public void OwnerRetirementRestoresStockBeforeReleasingRealPageLease()
        {
            PortableRuntimeV2RdbArrayResourceManifest manifest =
                Resources.Load<PortableRuntimeV2RdbArrayResourceManifest>(
                    "PortableRuntimeV2/RdbCombinedModels/GlobalRdbArrayDataset_v2/RdbCombinedModelsArrayManifest");
            Assert.IsNotNull(manifest);
            Assert.AreEqual(0, PortableRuntimeV2RdbArrayPageResourceCache.ActivePageCount);
            Assert.AreEqual(0, PortableRuntimeV2RdbArrayPageResourceCache.ActiveOwnerCount);

            List<Object> unloaded = new List<Object>();
            PortableRuntimeV2RdbArrayPageResourceCache.Lease lease = null;
            GameObject ownerObject = null;
            GameObject source = null;
            GameObject target = null;
            Mesh stockMesh = null;
            Mesh targetMesh = null;
            Material stockMaterial = null;
            MeshFilter sourceFilter = null;
            MeshFilter targetFilter = null;
            MeshRenderer sourceRenderer = null;
            MeshRenderer targetRenderer = null;
            bool releaseAfterRestoration = false;

            Assert.IsTrue(PortableRuntimeV2RdbArrayPageResourceCache.SetEditorUnloaderForTests(
                asset =>
                {
                    releaseAfterRestoration = sourceRenderer != null && sourceRenderer.enabled &&
                        sourceFilter != null && sourceFilter.sharedMesh == stockMesh &&
                        sourceRenderer.sharedMaterial == stockMaterial && target == null &&
                        targetFilter == null && targetRenderer == null && targetMesh == null;
                    unloaded.Add(asset);
                }));

            try
            {
                string error;
                Assert.IsTrue(PortableRuntimeV2RdbArrayPageResourceCache.TryAcquire(
                    manifest, 0, out lease, out error), error);
                Object expectedPageMaterial = lease.Material;
                Object expectedPageArray = lease.TextureArray;

                ownerObject = new GameObject("RdbArrayOwnerRetirement.Owner");
                PortableRuntimeV2RdbCombinedModelsArrayOwner owner =
                    ownerObject.AddComponent<PortableRuntimeV2RdbCombinedModelsArrayOwner>();
                source = new GameObject("RdbArrayOwnerRetirement.Source");
                sourceFilter = source.AddComponent<MeshFilter>();
                sourceRenderer = source.AddComponent<MeshRenderer>();
                stockMesh = new Mesh { name = "RdbArrayOwnerRetirement.Stock" };
                stockMesh.vertices = new[] { Vector3.zero, Vector3.right, Vector3.up };
                stockMesh.triangles = new[] { 0, 1, 2 };
                stockMesh.RecalculateNormals();
                sourceFilter.sharedMesh = stockMesh;
                stockMaterial = new Material(lease.Material.shader);
                if (stockMaterial.HasProperty("_AtlasArray"))
                    stockMaterial.SetTexture("_AtlasArray", null);
                sourceRenderer.sharedMaterial = stockMaterial;
                sourceRenderer.enabled = false;

                target = new GameObject("RdbArrayOwnerRetirement.Target");
                target.transform.SetParent(ownerObject.transform, false);
                targetFilter = target.AddComponent<MeshFilter>();
                targetRenderer = target.AddComponent<MeshRenderer>();
                targetMesh = new Mesh { name = "RdbArrayOwnerRetirement.Array" };
                targetMesh.vertices = new[] { Vector3.zero, Vector3.right, Vector3.up };
                targetMesh.triangles = new[] { 0, 1, 2 };
                targetMesh.RecalculateNormals();
                targetFilter.sharedMesh = targetMesh;
                targetRenderer.sharedMaterial = lease.Material;
                targetRenderer.enabled = true;

                System.Reflection.BindingFlags flags =
                    System.Reflection.BindingFlags.Instance |
                    System.Reflection.BindingFlags.NonPublic;
                System.Type ownerType = typeof(PortableRuntimeV2RdbCombinedModelsArrayOwner);
                ownerType.GetField("sourceGameObject", flags).SetValue(owner, source);
                ownerType.GetField("sourceMeshFilter", flags).SetValue(owner, sourceFilter);
                ownerType.GetField("sourceMeshRenderer", flags).SetValue(owner, sourceRenderer);
                ownerType.GetField("sourceMesh", flags).SetValue(owner, stockMesh);
                ownerType.GetField("sourceMaterials", flags).SetValue(owner,
                    new[] { stockMaterial });
                ownerType.GetField("sourceRendererWasEnabled", flags).SetValue(owner, true);
                ownerType.GetField("targetGameObject", flags).SetValue(owner, target);
                ownerType.GetField("targetMeshFilter", flags).SetValue(owner, targetFilter);
                ownerType.GetField("targetMeshRenderer", flags).SetValue(owner, targetRenderer);
                ownerType.GetField("targetMesh", flags).SetValue(owner, targetMesh);
                ownerType.GetField("targetMaterials", flags).SetValue(owner,
                    new[] { lease.Material });
                ownerType.GetField("targetPageResourceLeases", flags).SetValue(owner,
                    new[] { lease });
                ownerType.GetField("ownsSourceSuppression", flags).SetValue(owner, true);
                ownerType.GetField("applied", flags).SetValue(owner, true);

                MethodInfo retire = ownerType.GetMethod("RetireCandidate", flags);
                Assert.IsNotNull(retire);
                retire.Invoke(owner, new object[] { true, true, false });

                Assert.IsTrue(sourceRenderer.enabled);
                Assert.AreSame(stockMesh, sourceFilter.sharedMesh);
                Assert.AreSame(stockMaterial, sourceRenderer.sharedMaterial);
                Assert.IsTrue(target == null, "Owned target must be retired.");
                Assert.IsTrue(targetMesh == null, "Owned candidate mesh must be retired.");
                Assert.IsTrue(releaseAfterRestoration,
                    "Page resources must release after Stock restoration and target retirement.");
                CollectionAssert.AreEqual(new[] { expectedPageMaterial, expectedPageArray }, unloaded);
                Assert.AreEqual(0, PortableRuntimeV2RdbArrayPageResourceCache.ActivePageCount);
                Assert.AreEqual(0, PortableRuntimeV2RdbArrayPageResourceCache.ActiveOwnerCount);
            }
            finally
            {
                if (sourceRenderer != null && !sourceRenderer.enabled)
                    PortableRuntimeV2RdbCombinedModelsArrayOwner.RestoreRendererHandoff(
                        sourceRenderer, true, targetRenderer);
                if (targetRenderer != null)
                {
                    targetRenderer.enabled = false;
                    targetRenderer.sharedMaterials = System.Array.Empty<Material>();
                }
                if (targetFilter != null)
                    targetFilter.sharedMesh = null;
                if (target != null)
                    Object.DestroyImmediate(target);
                if (targetMesh != null)
                    Object.DestroyImmediate(targetMesh);
                if (stockMaterial != null)
                    Object.DestroyImmediate(stockMaterial);
                if (source != null)
                    Object.DestroyImmediate(source);
                if (stockMesh != null)
                    Object.DestroyImmediate(stockMesh);
                if (ownerObject != null)
                    Object.DestroyImmediate(ownerObject);
                if (lease != null)
                    lease.Dispose();
                Assert.IsTrue(PortableRuntimeV2RdbArrayPageResourceCache.ResetEditorTestHooks());
            }
        }

        [Test]
        public void SharedPageLeaseRejectsOutOfRangeManifestIndexWithoutAcquiring()
        {
            PortableRuntimeV2RdbArrayResourceManifest manifest =
                Resources.Load<PortableRuntimeV2RdbArrayResourceManifest>(
                    "PortableRuntimeV2/RdbCombinedModels/GlobalRdbArrayDataset_v2/RdbCombinedModelsArrayManifest");
            Assert.IsNotNull(manifest);
            PortableRuntimeV2RdbArrayPageResourceCache.Lease lease;
            string error;
            Assert.IsFalse(PortableRuntimeV2RdbArrayPageResourceCache.TryAcquire(
                manifest, manifest.PageCount, out lease, out error));
            Assert.IsNull(lease);
            StringAssert.Contains("outside the resource manifest", error);
            Assert.AreEqual(0, PortableRuntimeV2RdbArrayPageResourceCache.ActivePageCount);
            Assert.AreEqual(0, PortableRuntimeV2RdbArrayPageResourceCache.ActiveOwnerCount);
        }

        [Test]
        public void MissingPageMaterialReleasesPartialArrayAndLeavesNoLease()
        {
            PortableRuntimeV2RdbArrayResourceManifest manifest =
                Resources.Load<PortableRuntimeV2RdbArrayResourceManifest>(
                    "PortableRuntimeV2/RdbCombinedModels/GlobalRdbArrayDataset_v2/RdbCombinedModelsArrayManifest");
            Assert.IsNotNull(manifest);
            List<Object> unloaded = new List<Object>();
            Assert.IsTrue(PortableRuntimeV2RdbArrayPageResourceCache.SetEditorUnloaderForTests(
                unloaded.Add));
            Assert.IsTrue(PortableRuntimeV2RdbArrayPageResourceCache.SetEditorLoadersForTests(
                Resources.Load<Texture2DArray>,
                path => null));
            try
            {
                PortableRuntimeV2RdbArrayPageResourceCache.Lease lease;
                string error;
                Assert.IsFalse(PortableRuntimeV2RdbArrayPageResourceCache.TryAcquire(
                    manifest, 0, out lease, out error));
                Assert.IsNull(lease);
                StringAssert.Contains("could not be loaded", error);
                Assert.AreEqual(0, PortableRuntimeV2RdbArrayPageResourceCache.ActivePageCount);
                Assert.AreEqual(0, PortableRuntimeV2RdbArrayPageResourceCache.ActiveOwnerCount);
                Assert.AreEqual(1, unloaded.Count);
                Assert.IsInstanceOf<Texture2DArray>(unloaded[0]);
            }
            finally
            {
                Assert.IsTrue(PortableRuntimeV2RdbArrayPageResourceCache.ResetEditorTestHooks());
            }
        }

        private static string ToResourcesPath(string assetPath, string extension)
        {
            const string prefix = "Assets/Resources/";
            Assert.IsTrue(assetPath.StartsWith(prefix));
            Assert.IsTrue(assetPath.EndsWith(extension));
            return assetPath.Substring(prefix.Length, assetPath.Length - prefix.Length - extension.Length);
        }

        private static void AssertEntriesEqual(
            PortableRuntimeV2CombinedModelsAtlasCatalog.Entry expected,
            PortableRuntimeV2CombinedModelsAtlasCatalog.Entry actual,
            int entryIndex)
        {
            Assert.AreEqual(expected.TextureArchive, actual.TextureArchive, "archive " + entryIndex);
            Assert.AreEqual(expected.TextureRecord, actual.TextureRecord, "record " + entryIndex);
            Assert.AreEqual(expected.Frame, actual.Frame, "frame " + entryIndex);
            Assert.AreEqual(expected.EffectiveVariantHash, actual.EffectiveVariantHash, "variant " + entryIndex);
            Assert.AreEqual(expected.SourceContentHash, actual.SourceContentHash, "content " + entryIndex);
            Assert.AreEqual(expected.SourceMipChainHash, actual.SourceMipChainHash, "mips " + entryIndex);
            Assert.AreEqual(expected.SourceWidth, actual.SourceWidth, "width " + entryIndex);
            Assert.AreEqual(expected.SourceHeight, actual.SourceHeight, "height " + entryIndex);
            Assert.AreEqual(expected.SourceMipCount, actual.SourceMipCount, "mip count " + entryIndex);
            Assert.AreEqual(expected.PageIndex, actual.PageIndex, "page " + entryIndex);
            Assert.AreEqual(expected.SliceIndex, actual.SliceIndex, "slice " + entryIndex);
            Assert.AreEqual(expected.SamplingScale, actual.SamplingScale, "scale " + entryIndex);
            Assert.AreEqual(expected.SourceWrapModeU, actual.SourceWrapModeU, "wrap U " + entryIndex);
            Assert.AreEqual(expected.SourceWrapModeV, actual.SourceWrapModeV, "wrap V " + entryIndex);
            Assert.AreEqual(expected.IsSrgb, actual.IsSrgb, "sRGB " + entryIndex);
            Assert.AreEqual(expected.FilterMode, actual.FilterMode, "filter " + entryIndex);
            Assert.AreEqual(expected.AnisoLevel, actual.AnisoLevel, "anisotropy " + entryIndex);
            Assert.AreEqual(expected.MipMapBias, actual.MipMapBias, "mip bias " + entryIndex);
            Assert.AreEqual(expected.CompatibilityHash, actual.CompatibilityHash, "compatibility " + entryIndex);
        }
    }
}
#endif
