using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.Experimental.Rendering;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    /// <summary>
    /// Shared, owner-counted loader for path-only RDB array page resources.
    /// Only a page requested by a validated RDB mesh is loaded. A page pair is
    /// unloaded after its last detached presentation releases its lease.
    /// </summary>
    public static class PortableRuntimeV2RdbArrayPageResourceCache
    {
        private const long MaximumGeneratedDevicePageBytes = 8L * 1024 * 1024;
        private const long MaximumRuntimeGeneratedPageBytes = 24L * 1024 * 1024;

        /// <summary>
        /// Runtime page budget. One value for every device class: the port
        /// targets the 1 GiB R36S, so a dungeon whose natural 256-pixel page
        /// set needs ~38 MB is planned down to a 128-pixel set (~9.5 MB)
        /// instead of being given a larger budget on bigger devices.
        /// </summary>
        internal static long RuntimePageBudgetBytes()
        {
            return MaximumRuntimeGeneratedPageBytes;
        }

        /// <summary>
        /// Bytes of one square RGBA32 array slice including its mip chain.
        /// Shared by the whole-dungeon planner and the page estimator.
        /// </summary>
        internal static long EstimateRuntimeSliceBytes(int dimension, int mipCount)
        {
            if (dimension <= 0 || mipCount <= 0)
                return 0;
            long total = 0;
            int width = dimension;
            int height = dimension;
            for (int mip = 0; mip < mipCount; mip++)
            {
                total += (long)Math.Max(1, width) * Math.Max(1, height) * 4L;
                width = Math.Max(1, width >> 1);
                height = Math.Max(1, height >> 1);
            }
            return total;
        }

        internal sealed class CachedPage
        {
            public string Key;
            public PortableRuntimeV2RdbArrayResourceManifest.Page Descriptor;
            public Texture2DArray TextureArray;
            public Material Material;
            public bool DeviceGenerated;
            public long EstimatedBytes;
            public int OwnerCount;
        }

        public sealed class Lease : IDisposable
        {
            private CachedPage cachedPage;
            private bool disposed;

            internal Lease(CachedPage cachedPage)
            {
                this.cachedPage = cachedPage;
            }

            public Texture2DArray TextureArray
            {
                get { return disposed || cachedPage == null ? null : cachedPage.TextureArray; }
            }

            public Material Material
            {
                get { return disposed || cachedPage == null ? null : cachedPage.Material; }
            }

            public PortableRuntimeV2CombinedModelsAtlasCatalog.Page CatalogPage
            {
                get
                {
                    return disposed || cachedPage == null
                        ? default(PortableRuntimeV2CombinedModelsAtlasCatalog.Page)
                        : cachedPage.Descriptor.WithResources(
                            cachedPage.TextureArray,
                            cachedPage.Material);
                }
            }

            public void Dispose()
            {
                if (disposed)
                    return;
                disposed = true;
                CachedPage page = cachedPage;
                cachedPage = null;
                Release(page);
            }
        }

        private static readonly Dictionary<string, CachedPage> CachedPages =
            new Dictionary<string, CachedPage>(StringComparer.Ordinal);

#if UNITY_EDITOR
        private static Action<UnityEngine.Object> editorUnloaderForTests;
        private static Func<string, Texture2DArray> editorTextureArrayLoaderForTests;
        private static Func<string, Material> editorMaterialLoaderForTests;
#endif

        public static int ActivePageCount { get { return CachedPages.Count; } }

        public static int ActiveOwnerCount
        {
            get
            {
                int total = 0;
                foreach (CachedPage page in CachedPages.Values)
                    total += page.OwnerCount;
                return total;
            }
        }

        /// <summary>
        /// Diagnostic census: summed estimate of the resident array pages.
        /// </summary>
        public static long ActiveEstimatedBytes
        {
            get
            {
                long total = 0;
                foreach (CachedPage page in CachedPages.Values)
                    total += page.EstimatedBytes;
                return total;
            }
        }

        public static bool TryAcquire(
            PortableRuntimeV2RdbArrayResourceManifest manifest,
            int pageIndex,
            out Lease lease,
            out string error)
        {
            lease = null;
            error = null;
            if (manifest == null || manifest.Pages == null || pageIndex < 0 ||
                pageIndex >= manifest.PageCount)
                return Fail("RDB page index is outside the resource manifest.", out error);
            bool requireDeviceCache = Application.isPlaying;
            if (requireDeviceCache &&
                !PortableRuntimeV2DeviceOptimizationSettings.CombinedModelsArrayEnabled)
                return Fail("device-array-setting-off", out error);
            if (!manifest.IsPageDescriptorValid(pageIndex))
                return Fail("RDB page resource descriptor is invalid.", out error);
            PortableRuntimeV2RdbArrayResourceManifest.Page descriptor = manifest.Pages[pageIndex];
            string key = BuildKey(descriptor);
            if (string.IsNullOrEmpty(key))
                return Fail("RDB page resource paths are missing.", out error);

            CachedPage existing;
            if (CachedPages.TryGetValue(key, out existing))
            {
                if (existing.OwnerCount <= 0)
                {
                    // A zero-owner entry is dead: every later acquire for this
                    // key would be rejected forever and the page would never be
                    // released. Drop it and rebuild below.
                    CachedPages.Remove(key);
                }
                else
                {
                    if (!DescriptorMatches(existing.Descriptor, descriptor) ||
                        existing.TextureArray == null || existing.Material == null ||
                        (requireDeviceCache && !existing.DeviceGenerated))
                        return Fail("Cached RDB page ownership or identity is inconsistent.", out error);
                    existing.OwnerCount++;
                    lease = new Lease(existing);
                    return true;
                }
            }

            Texture2DArray textureArray = null;
            Material material = null;
            bool deviceGenerated = false;
            try
            {
                if (requireDeviceCache &&
                    PortableRuntimeV2RdbRuntimeArrayProvider.Owns(manifest))
                {
                    if (!PortableRuntimeV2RdbRuntimeArrayProvider.TryAcquirePage(
                            manifest, pageIndex, out textureArray, out material, out error))
                    {
                        DestroyGeneratedIfPresent(material);
                        DestroyGeneratedIfPresent(textureArray);
                        return false;
                    }
                    deviceGenerated = true;
                }
                else if (requireDeviceCache)
                {
                    if (!PortableRuntimeV2RuntimeCookerPoc.TryCreateDeviceCacheRdbPage(
                            manifest, pageIndex, out textureArray, out material, out error))
                    {
                        DestroyGeneratedIfPresent(material);
                        DestroyGeneratedIfPresent(textureArray);
                        return false;
                    }
                    deviceGenerated = true;
                }
                else
                {
                    textureArray = LoadTextureArray(descriptor.TextureArrayResourcePath);
                    material = LoadMaterial(descriptor.MaterialResourcePath);
                }
                if (textureArray == null || material == null)
                {
                    ReleaseCandidate(material, deviceGenerated);
                    ReleaseCandidate(textureArray, deviceGenerated);
                    return Fail("RDB page array or material could not be loaded.", out error);
                }

                if (!manifest.ValidateLoadedPageResources(
                        pageIndex,
                        textureArray,
                        material,
                        out error))
                {
                    ReleaseCandidate(material, deviceGenerated);
                    ReleaseCandidate(textureArray, deviceGenerated);
                    return false;
                }

                long estimatedBytes = EstimateArrayBytes(descriptor);
                long pageBudget = PortableRuntimeV2RdbRuntimeArrayProvider.Owns(manifest)
                    ? RuntimePageBudgetBytes()
                    : MaximumGeneratedDevicePageBytes;
                if (deviceGenerated &&
                    (estimatedBytes <= 0 || estimatedBytes > pageBudget -
                        GetActiveGeneratedPageBytes()))
                {
                    ReleaseCandidate(material, true);
                    ReleaseCandidate(textureArray, true);
                    return Fail("RDB device Array page cache exceeds the active-page budget.", out error);
                }

                CachedPage created = new CachedPage
                {
                    Key = key,
                    Descriptor = descriptor,
                    TextureArray = textureArray,
                    Material = material,
                    DeviceGenerated = deviceGenerated,
                    EstimatedBytes = estimatedBytes,
                    OwnerCount = 1,
                };
                CachedPages.Add(key, created);
                lease = new Lease(created);
                return true;
            }
            catch (Exception exception)
            {
                ReleaseCandidate(material, deviceGenerated);
                ReleaseCandidate(textureArray, deviceGenerated);
                error = "RDB page acquisition failed: " + exception.GetType().Name;
                return false;
            }
        }

#if UNITY_EDITOR
        public static bool SetEditorUnloaderForTests(Action<UnityEngine.Object> unloader)
        {
            if (Application.isPlaying || CachedPages.Count != 0 || unloader == null)
                return false;
            editorUnloaderForTests = unloader;
            return true;
        }

        public static bool SetEditorLoadersForTests(
            Func<string, Texture2DArray> textureArrayLoader,
            Func<string, Material> materialLoader)
        {
            if (Application.isPlaying || CachedPages.Count != 0 ||
                textureArrayLoader == null || materialLoader == null)
                return false;
            editorTextureArrayLoaderForTests = textureArrayLoader;
            editorMaterialLoaderForTests = materialLoader;
            return true;
        }

        public static bool ResetEditorTestHooks()
        {
            if (Application.isPlaying || CachedPages.Count != 0)
                return false;
            editorUnloaderForTests = null;
            editorTextureArrayLoaderForTests = null;
            editorMaterialLoaderForTests = null;
            return true;
        }
#endif

        private static Texture2DArray LoadTextureArray(string resourcePath)
        {
#if UNITY_EDITOR
            if (editorTextureArrayLoaderForTests != null)
                return editorTextureArrayLoaderForTests(resourcePath);
#endif
            return Resources.Load<Texture2DArray>(resourcePath);
        }

        private static Material LoadMaterial(string resourcePath)
        {
#if UNITY_EDITOR
            if (editorMaterialLoaderForTests != null)
                return editorMaterialLoaderForTests(resourcePath);
#endif
            return Resources.Load<Material>(resourcePath);
        }

        private static void Release(CachedPage page)
        {
            if (page == null)
                return;
            CachedPage current;
            if (!CachedPages.TryGetValue(page.Key, out current) || !ReferenceEquals(current, page))
                return;

            page.OwnerCount--;
            if (page.OwnerCount > 0)
                return;
            if (page.OwnerCount < 0)
            {
                page.OwnerCount = 0;
                Debug.LogWarning("RDB page resource lease count underflow was prevented.");
                // Fall through: a zero-owner entry must leave the cache, or the
                // key stays blocked for the rest of the session.
            }

            CachedPages.Remove(page.Key);
            Material material = page.Material;
            Texture2DArray textureArray = page.TextureArray;
            bool deviceGenerated = page.DeviceGenerated;
            page.Material = null;
            page.TextureArray = null;
            ReleaseCandidate(material, deviceGenerated);
            ReleaseCandidate(textureArray, deviceGenerated);
        }

        /// <summary>
        /// Drops every page with no live lease and releases its resources. The
        /// cache had no release path at all: pages whose owners were destroyed
        /// elsewhere stayed in CachedPages and kept their textures alive.
        /// </summary>
        internal static int ReleaseZeroOwnerPages()
        {
            List<string> stale = null;
            foreach (KeyValuePair<string, CachedPage> pair in CachedPages)
            {
                if (pair.Value != null && pair.Value.OwnerCount <= 0)
                {
                    if (stale == null)
                        stale = new List<string>();
                    stale.Add(pair.Key);
                }
            }
            if (stale == null)
                return 0;
            int released = 0;
            for (int i = 0; i < stale.Count; i++)
            {
                CachedPage page;
                if (!CachedPages.TryGetValue(stale[i], out page) || page == null ||
                    page.OwnerCount > 0)
                    continue;
                CachedPages.Remove(stale[i]);
                Material material = page.Material;
                Texture2DArray textureArray = page.TextureArray;
                bool deviceGenerated = page.DeviceGenerated;
                page.Material = null;
                page.TextureArray = null;
                ReleaseCandidate(material, deviceGenerated);
                ReleaseCandidate(textureArray, deviceGenerated);
                released++;
            }
            return released;
        }

        private static long GetActiveGeneratedPageBytes()
        {
            long total = 0;
            foreach (CachedPage page in CachedPages.Values)
                if (page != null && page.DeviceGenerated && page.OwnerCount > 0)
                    total += page.EstimatedBytes;
            return total;
        }

        internal static long EstimateArrayBytes(PortableRuntimeV2RdbArrayResourceManifest.Page descriptor)
        {
            if (descriptor.ArrayWidth <= 0 || descriptor.ArrayHeight <= 0 ||
                descriptor.SliceCount <= 0 || descriptor.MipCount <= 0 ||
                descriptor.SourceGraphicsFormat <= 0)
                return 0;
            int blockWidth;
            int blockHeight;
            int blockBytes;
            try
            {
                GraphicsFormat format = (GraphicsFormat)descriptor.SourceGraphicsFormat;
                blockWidth = Math.Max(1, (int)GraphicsFormatUtility.GetBlockWidth(format));
                blockHeight = Math.Max(1, (int)GraphicsFormatUtility.GetBlockHeight(format));
                blockBytes = Math.Max(1, (int)GraphicsFormatUtility.GetBlockSize(format));
            }
            catch (Exception)
            {
                return EstimateRawBytes(descriptor);
            }

            long total = 0;
            int width = descriptor.ArrayWidth;
            int height = descriptor.ArrayHeight;
            for (int mip = 0; mip < descriptor.MipCount; mip++)
            {
                long blocksX = Math.Max(1, (width + blockWidth - 1) / blockWidth);
                long blocksY = Math.Max(1, (height + blockHeight - 1) / blockHeight);
                total += blocksX * blocksY * blockBytes;
                width = Math.Max(1, width >> 1);
                height = Math.Max(1, height >> 1);
            }
            return total * descriptor.SliceCount;
        }

        private static long EstimateRawBytes(PortableRuntimeV2RdbArrayResourceManifest.Page descriptor)
        {
            if (descriptor.ArrayWidth <= 0 || descriptor.ArrayHeight <= 0 ||
                descriptor.SliceCount <= 0 || descriptor.MipCount <= 0)
                return 0;
            long pixels = 0;
            int width = descriptor.ArrayWidth;
            int height = descriptor.ArrayHeight;
            for (int mip = 0; mip < descriptor.MipCount; mip++)
            {
                pixels += (long)Math.Max(1, width) * Math.Max(1, height);
                width = Math.Max(1, width >> 1);
                height = Math.Max(1, height >> 1);
            }
            return pixels * 4L * descriptor.SliceCount;
        }

        private static void ReleaseCandidate(UnityEngine.Object asset, bool deviceGenerated)
        {
            if (deviceGenerated)
                DestroyGeneratedIfPresent(asset);
            else
                UnloadIfPresent(asset);
        }

        private static void DestroyGeneratedIfPresent(UnityEngine.Object asset)
        {
            if (asset == null)
                return;
            try
            {
                if (Application.isPlaying)
                    UnityEngine.Object.Destroy(asset);
                else
                    UnityEngine.Object.DestroyImmediate(asset);
            }
            catch (Exception exception)
            {
                Debug.LogWarning("RDB generated page destruction failed: " + exception.GetType().Name);
            }
        }

        private static void UnloadIfPresent(UnityEngine.Object asset)
        {
            if (asset == null)
                return;
            try
            {
#if UNITY_EDITOR
                if (editorUnloaderForTests != null)
                {
                    editorUnloaderForTests(asset);
                    return;
                }
#endif
                Resources.UnloadAsset(asset);
            }
            catch (Exception exception)
            {
                Debug.LogWarning("RDB page resource unload failed: " + exception.GetType().Name);
            }
        }

        private static string BuildKey(
            PortableRuntimeV2RdbArrayResourceManifest.Page descriptor)
        {
            if (string.IsNullOrEmpty(descriptor.TextureArrayResourcePath) ||
                string.IsNullOrEmpty(descriptor.MaterialResourcePath))
                return null;
            /* The resource paths are derived from the page index alone, so two
             * dungeons collide on page 0 with different content. The atlas hash
             * is part of the identity; without it the stale entry keeps an owner
             * and blocks every later acquire on that key. */
            return descriptor.TextureArrayResourcePath + "|" +
                   descriptor.MaterialResourcePath + "|" +
                   descriptor.AtlasHash.ToString("x16", CultureInfo.InvariantCulture);
        }

        private static bool DescriptorMatches(
            PortableRuntimeV2RdbArrayResourceManifest.Page first,
            PortableRuntimeV2RdbArrayResourceManifest.Page second)
        {
            return first.TextureArrayResourcePath == second.TextureArrayResourcePath &&
                first.MaterialResourcePath == second.MaterialResourcePath &&
                first.CompatibilityHash == second.CompatibilityHash &&
                first.AtlasHash == second.AtlasHash && first.ArrayWidth == second.ArrayWidth &&
                first.ArrayHeight == second.ArrayHeight && first.SliceCount == second.SliceCount &&
                first.MipCount == second.MipCount &&
                first.SourceTextureFormat == second.SourceTextureFormat &&
                first.SourceGraphicsFormat == second.SourceGraphicsFormat &&
                first.IsSrgb == second.IsSrgb && first.FilterMode == second.FilterMode &&
                first.AnisoLevel == second.AnisoLevel &&
                Approximately(first.MipMapBias, second.MipMapBias) &&
                first.SourceWrapModeU == second.SourceWrapModeU &&
                first.SourceWrapModeV == second.SourceWrapModeV;
        }

        private static bool Approximately(float first, float second)
        {
            return Mathf.Abs(first - second) <= 0.000001f;
        }

        private static bool Fail(string message, out string error)
        {
            error = message;
            return false;
        }
    }
}
