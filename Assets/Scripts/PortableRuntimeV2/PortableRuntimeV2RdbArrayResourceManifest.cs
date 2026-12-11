using System;
using System.Collections.Generic;
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    /// <summary>
    /// Path-only copy of the accepted ordinary-RDB array catalog. Keeping Unity
    /// asset object references out of this manifest lets runtime owners acquire
    /// only the page families they actually use.
    /// </summary>
    [CreateAssetMenu(menuName = "Daggerfall Tools/Portable Runtime V2/RDB Array Resource Manifest")]
    public sealed class PortableRuntimeV2RdbArrayResourceManifest : ScriptableObject
    {
        public const int CurrentSchemaVersion = 1;
        public const string ResourceRoot =
            "PortableRuntimeV2/RdbCombinedModels/GlobalRdbArrayDataset_v2/";

        [Serializable]
        public struct Page
        {
            [SerializeField] private string textureArrayResourcePath;
            [SerializeField] private string materialResourcePath;
            [SerializeField] private ulong compatibilityHash;
            [SerializeField] private ulong atlasHash;
            [SerializeField] private int arrayWidth;
            [SerializeField] private int arrayHeight;
            [SerializeField] private int sliceCount;
            [SerializeField] private int mipCount;
            [SerializeField] private int sourceTextureFormat;
            [SerializeField] private int sourceGraphicsFormat;
            [SerializeField] private bool isSrgb;
            [SerializeField] private FilterMode filterMode;
            [SerializeField] private int anisoLevel;
            [SerializeField] private float mipMapBias;
            [SerializeField] private TextureWrapMode sourceWrapModeU;
            [SerializeField] private TextureWrapMode sourceWrapModeV;

            public string TextureArrayResourcePath { get { return textureArrayResourcePath; } }
            public string MaterialResourcePath { get { return materialResourcePath; } }
            public ulong CompatibilityHash { get { return compatibilityHash; } }
            public ulong AtlasHash { get { return atlasHash; } }
            public int ArrayWidth { get { return arrayWidth; } }
            public int ArrayHeight { get { return arrayHeight; } }
            public int SliceCount { get { return sliceCount; } }
            public int MipCount { get { return mipCount; } }
            public int SourceTextureFormat { get { return sourceTextureFormat; } }
            public int SourceGraphicsFormat { get { return sourceGraphicsFormat; } }
            public bool IsSrgb { get { return isSrgb; } }
            public FilterMode FilterMode { get { return filterMode; } }
            public int AnisoLevel { get { return anisoLevel; } }
            public float MipMapBias { get { return mipMapBias; } }
            public TextureWrapMode SourceWrapModeU { get { return sourceWrapModeU; } }
            public TextureWrapMode SourceWrapModeV { get { return sourceWrapModeV; } }

            internal Page(
                string textureArrayPath,
                string materialPath,
                PortableRuntimeV2CombinedModelsAtlasCatalog.Page source)
            {
                textureArrayResourcePath = textureArrayPath;
                materialResourcePath = materialPath;
                compatibilityHash = source.CompatibilityHash;
                atlasHash = source.AtlasHash;
                arrayWidth = source.ArrayWidth;
                arrayHeight = source.ArrayHeight;
                sliceCount = source.SliceCount;
                mipCount = source.MipCount;
                sourceTextureFormat = source.SourceTextureFormat;
                sourceGraphicsFormat = source.SourceGraphicsFormat;
                isSrgb = source.IsSrgb;
                filterMode = source.FilterMode;
                anisoLevel = source.AnisoLevel;
                mipMapBias = source.MipMapBias;
                sourceWrapModeU = source.SourceWrapModeU;
                sourceWrapModeV = source.SourceWrapModeV;
            }

            public PortableRuntimeV2CombinedModelsAtlasCatalog.Page WithResources(
                Texture2DArray textureArray,
                Material material)
            {
                return new PortableRuntimeV2CombinedModelsAtlasCatalog.Page
                {
                    Texture = null,
                    TextureArray = textureArray,
                    Material = material,
                    CompatibilityHash = compatibilityHash,
                    AtlasHash = atlasHash,
                    ArrayWidth = arrayWidth,
                    ArrayHeight = arrayHeight,
                    SliceCount = sliceCount,
                    MipCount = mipCount,
                    SourceTextureFormat = sourceTextureFormat,
                    SourceGraphicsFormat = sourceGraphicsFormat,
                    IsSrgb = isSrgb,
                    FilterMode = filterMode,
                    AnisoLevel = anisoLevel,
                    MipMapBias = mipMapBias,
                    SourceWrapModeU = sourceWrapModeU,
                    SourceWrapModeV = sourceWrapModeV,
                };
            }
        }

        [SerializeField] private int schemaVersion = CurrentSchemaVersion;
        [SerializeField] private int maxArrayDimension = 128;
        [SerializeField] private string datasetId;
        [SerializeField] private Page[] pages = Array.Empty<Page>();
        [SerializeField] private PortableRuntimeV2CombinedModelsAtlasCatalog.Entry[] entries =
            Array.Empty<PortableRuntimeV2CombinedModelsAtlasCatalog.Entry>();

        [NonSerialized] private Dictionary<LookupKey, int> entryIndex;

        public int SchemaVersion { get { return schemaVersion; } }
        public int MaxArrayDimension { get { return maxArrayDimension; } }
        public string DatasetId { get { return datasetId; } }
        public int PageCount { get { return pages == null ? 0 : pages.Length; } }
        public int EntryCount { get { return entries == null ? 0 : entries.Length; } }
        public IReadOnlyList<Page> Pages { get { return pages; } }
        public IReadOnlyList<PortableRuntimeV2CombinedModelsAtlasCatalog.Entry> Entries
        {
            get { return entries; }
        }

        /// <summary>
        /// Editor-only migration seam. It copies the accepted catalog's full
        /// identity/metadata records and converts asset paths to Resources paths;
        /// it never changes the source catalog or its page assets.
        /// </summary>
#if UNITY_EDITOR
        public bool CopyFromAcceptedCatalog(
            PortableRuntimeV2CombinedModelsAtlasCatalog source,
            Func<UnityEngine.Object, string> getAssetPath,
            out string error)
        {
            error = null;
            if (source == null || getAssetPath == null || !source.ValidateRdbCatalog(out error))
            {
                if (error == null)
                    error = "The accepted RDB catalog or asset-path resolver is missing.";
                return false;
            }

            Page[] copiedPages = new Page[source.PageCount];
            for (int i = 0; i < copiedPages.Length; i++)
            {
                PortableRuntimeV2CombinedModelsAtlasCatalog.Page sourcePage = source.Pages[i];
                string texturePath = ToResourcesPath(getAssetPath(sourcePage.TextureArray), ".asset");
                string materialPath = ToResourcesPath(getAssetPath(sourcePage.Material), ".mat");
                if (texturePath == null || materialPath == null)
                {
                    error = "An accepted RDB page does not resolve to a Resources asset path.";
                    return false;
                }
                copiedPages[i] = new Page(texturePath, materialPath, sourcePage);
            }

            PortableRuntimeV2CombinedModelsAtlasCatalog.Entry[] copiedEntries =
                new PortableRuntimeV2CombinedModelsAtlasCatalog.Entry[source.EntryCount];
            for (int i = 0; i < copiedEntries.Length; i++)
                copiedEntries[i] = source.Entries[i];

            schemaVersion = CurrentSchemaVersion;
            maxArrayDimension = source.MaxArrayDimension;
            datasetId = source.DatasetId;
            pages = copiedPages;
            entries = copiedEntries;
            entryIndex = null;
            if (Validate(out error))
                return true;

            pages = Array.Empty<Page>();
            entries = Array.Empty<PortableRuntimeV2CombinedModelsAtlasCatalog.Entry>();
            datasetId = null;
            entryIndex = null;
            return false;
        }
#endif

        [NonSerialized] private bool runtimePages;

        internal bool ConfigureRuntime(
            Page[] runtimePages,
            PortableRuntimeV2CombinedModelsAtlasCatalog.Entry[] runtimeEntries,
            int runtimeMaxArrayDimension,
            out string error)
        {
            error = null;
            this.runtimePages = true;
            schemaVersion = CurrentSchemaVersion;
            maxArrayDimension = runtimeMaxArrayDimension;
            datasetId = PortableRuntimeV2CombinedModelsAtlasCatalog.RdbDatasetId;
            pages = runtimePages ?? Array.Empty<Page>();
            entries = runtimeEntries ??
                Array.Empty<PortableRuntimeV2CombinedModelsAtlasCatalog.Entry>();
            entryIndex = null;
            if (Validate(out error))
                return true;

            pages = Array.Empty<Page>();
            entries = Array.Empty<PortableRuntimeV2CombinedModelsAtlasCatalog.Entry>();
            datasetId = null;
            entryIndex = null;
            return false;
        }

        public bool Validate(out string error)
        {
            error = null;
            if (schemaVersion != CurrentSchemaVersion)
                return Fail("Unsupported RDB resource manifest schema.", out error);
            if (datasetId != PortableRuntimeV2CombinedModelsAtlasCatalog.RdbDatasetId)
                return Fail("RDB resource manifest dataset identity is missing or unsupported.", out error);
            if (maxArrayDimension <= 0 || maxArrayDimension > 2048 ||
                (maxArrayDimension & (maxArrayDimension - 1)) != 0)
                return Fail("RDB resource manifest array dimension bound is invalid.", out error);
            if (pages == null || entries == null || pages.Length == 0 || entries.Length == 0)
                return Fail("RDB resource manifest data is missing.", out error);

            HashSet<ulong> familyHashes = new HashSet<ulong>();
            HashSet<string> texturePaths = new HashSet<string>(StringComparer.Ordinal);
            HashSet<string> materialPaths = new HashSet<string>(StringComparer.Ordinal);
            bool[][] usedSlices = new bool[pages.Length][];
            for (int i = 0; i < pages.Length; i++)
            {
                Page page = pages[i];
                if (!IsPagePathValid(page) || page.ArrayWidth > maxArrayDimension ||
                    page.ArrayHeight > maxArrayDimension || page.AtlasHash == 0 ||
                    page.CompatibilityHash == 0 || !familyHashes.Add(page.AtlasHash) ||
                    !texturePaths.Add(page.TextureArrayResourcePath) ||
                    !materialPaths.Add(page.MaterialResourcePath))
                    return Fail("RDB resource manifest contains an invalid or duplicate page family.", out error);
                usedSlices[i] = new bool[page.SliceCount];
            }

            HashSet<LookupKey> seen = new HashSet<LookupKey>();
            for (int i = 0; i < entries.Length; i++)
            {
                PortableRuntimeV2CombinedModelsAtlasCatalog.Entry item = entries[i];
                if (!item.IsValid(pages.Length))
                    return Fail("RDB resource manifest contains an invalid source entry.", out error);

                Page page = pages[item.PageIndex];
                Vector2 expectedScale = new Vector2(
                    Math.Min(1f, item.SourceWidth / (float)page.ArrayWidth),
                    Math.Min(1f, item.SourceHeight / (float)page.ArrayHeight));
                bool duplicateSlice = usedSlices[item.PageIndex][item.SliceIndex];
                bool decimatedRuntimeEntry =
                    item.SourceWidth > page.ArrayWidth || item.SourceHeight > page.ArrayHeight;
                bool pageContractValid = runtimePages
                    ? item.CompatibilityHash == page.CompatibilityHash &&
                        item.SourceMipCount > 0 &&
                        (decimatedRuntimeEntry || item.SourceMipCount <= page.MipCount) &&
                        item.SourceWidth > 0 && item.SourceHeight > 0 &&
                        item.IsSrgb == page.IsSrgb && item.FilterMode == page.FilterMode &&
                        item.AnisoLevel == page.AnisoLevel &&
                        Approximately(item.MipMapBias, page.MipMapBias) &&
                        item.SourceWrapModeU == page.SourceWrapModeU &&
                        item.SourceWrapModeV == page.SourceWrapModeV &&
                        Approximately(item.SamplingScale.x, expectedScale.x) &&
                        Approximately(item.SamplingScale.y, expectedScale.y)
                    : item.CompatibilityHash == page.CompatibilityHash &&
                        item.SourceMipCount == page.MipCount &&
                        item.SourceWidth == page.ArrayWidth && item.SourceHeight == page.ArrayHeight &&
                        item.IsSrgb == page.IsSrgb && item.FilterMode == page.FilterMode &&
                        item.AnisoLevel == page.AnisoLevel &&
                        Approximately(item.MipMapBias, page.MipMapBias) &&
                        item.SourceWrapModeU == page.SourceWrapModeU &&
                        item.SourceWrapModeV == page.SourceWrapModeV &&
                        Approximately(item.SamplingScale.x, expectedScale.x) &&
                        Approximately(item.SamplingScale.y, expectedScale.y) &&
                        Approximately(item.SamplingScale.x, 1f) &&
                        Approximately(item.SamplingScale.y, 1f);
                if (!pageContractValid)
                    return Fail("RDB resource manifest entry disagrees with its page metadata.", out error);

                if (duplicateSlice && !HasMatchingPayloadOwner(item, i))
                    return Fail("RDB resource manifest aliases do not share one source payload.", out error);

                if (!seen.Add(new LookupKey(
                    item.TextureArchive,
                    item.TextureRecord,
                    item.Frame,
                    item.EffectiveVariantHash,
                    item.CompatibilityHash)))
                    return Fail("RDB resource manifest contains duplicate source entries.", out error);

                usedSlices[item.PageIndex][item.SliceIndex] = true;
            }

            for (int page = 0; page < usedSlices.Length; page++)
                for (int slice = 0; slice < usedSlices[page].Length; slice++)
                    if (!usedSlices[page][slice])
                        return Fail("RDB resource manifest contains an unowned array slice.", out error);
            return true;
        }

        public bool TryFind(
            int archive,
            int record,
            int frame,
            ulong effectiveVariantHash,
            ulong compatibilityHash,
            out PortableRuntimeV2CombinedModelsAtlasCatalog.Entry entry,
            out Page page)
        {
            entry = default(PortableRuntimeV2CombinedModelsAtlasCatalog.Entry);
            page = default(Page);
            if (archive < 0 || record < 0 || frame < 0 || effectiveVariantHash == 0 ||
                compatibilityHash == 0 || entries == null || pages == null ||
                entries.Length == 0 || pages.Length == 0)
                return false;

            EnsureIndex();
            int index;
            if (!entryIndex.TryGetValue(
                    new LookupKey(archive, record, frame, effectiveVariantHash, compatibilityHash),
                    out index))
                return false;
            entry = entries[index];
            page = pages[entry.PageIndex];
            return true;
        }

        public bool IsPageDescriptorValid(int pageIndex)
        {
            return pages != null && pageIndex >= 0 && pageIndex < pages.Length &&
                IsPagePathValid(pages[pageIndex]);
        }

        public bool ValidateLoadedPageResources(
            int pageIndex,
            Texture2DArray textureArray,
            Material material,
            out string error)
        {
            error = null;
            if (pages == null || pageIndex < 0 || pageIndex >= pages.Length)
                return Fail("RDB page index is outside the manifest.", out error);
            Page page = pages[pageIndex];
            if (textureArray == null || material == null)
                return Fail("RDB page array or material resource is missing.", out error);
            if (textureArray.width != page.ArrayWidth || textureArray.height != page.ArrayHeight ||
                textureArray.depth != page.SliceCount || textureArray.mipmapCount != page.MipCount ||
                (int)textureArray.format != page.SourceTextureFormat ||
                (int)textureArray.graphicsFormat != page.SourceGraphicsFormat ||
                textureArray.isDataSRGB != page.IsSrgb || textureArray.filterMode != page.FilterMode ||
                textureArray.anisoLevel != page.AnisoLevel ||
                !Approximately(textureArray.mipMapBias, page.MipMapBias) ||
                textureArray.wrapModeU != TextureWrapMode.Clamp ||
                textureArray.wrapModeV != TextureWrapMode.Clamp)
                return Fail("Loaded RDB array does not match its manifest metadata.", out error);
            if (material.shader == null || !material.shader.isSupported ||
                material.shader.name != PortableRuntimeV2CombinedModelsAtlasCatalog.ArrayShaderName ||
                !material.HasProperty("_AtlasArray") || !material.HasProperty("_ArraySize") ||
                !material.HasProperty("_AtlasMipCount") ||
                material.GetTexture("_AtlasArray") != textureArray || material.renderQueue != 2000)
                return Fail("Loaded RDB material does not satisfy the array shader contract.", out error);

            Vector4 size = material.GetVector("_ArraySize");
            if (!Approximately(size.x, page.ArrayWidth) || !Approximately(size.y, page.ArrayHeight) ||
                !Approximately(material.GetFloat("_AtlasMipCount"), page.MipCount))
                return Fail("Loaded RDB material constants disagree with its page dimensions.", out error);
            if (!PortableRuntimeV2CombinedModelsAtlasCatalog.SupportsArrayCapabilities(
                    SystemInfo.supports2DArrayTextures,
                    SystemInfo.maxTextureArraySlices,
                    SystemInfo.maxTextureSize,
                    page.ArrayWidth,
                    page.ArrayHeight,
                    page.SliceCount))
                return Fail("Current graphics capabilities cannot use this RDB page.", out error);
            return true;
        }

        private bool HasMatchingPayloadOwner(
            PortableRuntimeV2CombinedModelsAtlasCatalog.Entry item,
            int beforeIndex)
        {
            for (int i = 0; i < beforeIndex; i++)
            {
                PortableRuntimeV2CombinedModelsAtlasCatalog.Entry previous = entries[i];
                if (previous.PageIndex != item.PageIndex || previous.SliceIndex != item.SliceIndex)
                    continue;
                return previous.SourceContentHash == item.SourceContentHash &&
                    previous.SourceMipChainHash == item.SourceMipChainHash &&
                    previous.SourceWidth == item.SourceWidth &&
                    previous.SourceHeight == item.SourceHeight &&
                    previous.SourceMipCount == item.SourceMipCount &&
                    previous.IsSrgb == item.IsSrgb && previous.FilterMode == item.FilterMode &&
                    previous.AnisoLevel == item.AnisoLevel &&
                    Approximately(previous.MipMapBias, item.MipMapBias) &&
                    previous.SourceWrapModeU == item.SourceWrapModeU &&
                    previous.SourceWrapModeV == item.SourceWrapModeV &&
                    previous.CompatibilityHash == item.CompatibilityHash &&
                    Approximately(previous.SamplingScale.x, item.SamplingScale.x) &&
                    Approximately(previous.SamplingScale.y, item.SamplingScale.y);
            }
            return false;
        }

        private void EnsureIndex()
        {
            if (entryIndex != null)
                return;
            Dictionary<LookupKey, int> index = new Dictionary<LookupKey, int>(entries.Length);
            for (int i = 0; i < entries.Length; i++)
            {
                PortableRuntimeV2CombinedModelsAtlasCatalog.Entry item = entries[i];
                index.Add(new LookupKey(
                    item.TextureArchive,
                    item.TextureRecord,
                    item.Frame,
                    item.EffectiveVariantHash,
                    item.CompatibilityHash), i);
            }
            entryIndex = index;
        }

#if UNITY_EDITOR
        private static string ToResourcesPath(string assetPath, string expectedExtension)
        {
            const string assetPrefix = "Assets/Resources/";
            if (string.IsNullOrEmpty(assetPath) ||
                !assetPath.StartsWith(assetPrefix, StringComparison.Ordinal) ||
                !assetPath.EndsWith(expectedExtension, StringComparison.Ordinal))
                return null;
            string resourcePath = assetPath.Substring(assetPrefix.Length,
                assetPath.Length - assetPrefix.Length - expectedExtension.Length);
            return resourcePath.StartsWith(ResourceRoot, StringComparison.Ordinal)
                ? resourcePath
                : null;
        }
#endif

        private static bool IsPagePathValid(Page page)
        {
            if (page.TextureArrayResourcePath == null || page.MaterialResourcePath == null ||
                !page.TextureArrayResourcePath.StartsWith(ResourceRoot + "Arrays/RdbArray_F", StringComparison.Ordinal) ||
                !page.MaterialResourcePath.StartsWith(ResourceRoot + "Materials/RdbArrayMaterial_F", StringComparison.Ordinal) ||
                page.TextureArrayResourcePath.IndexOfAny(new[] { '\\', '.', ':', '|' }) >= 0 ||
                page.MaterialResourcePath.IndexOfAny(new[] { '\\', '.', ':', '|' }) >= 0 ||
                page.ArrayWidth <= 0 || page.ArrayHeight <= 0 || page.SliceCount <= 0 ||
                page.MipCount <= 0 || page.SourceTextureFormat == 0 || page.SourceGraphicsFormat == 0 ||
                page.SourceWrapModeU != TextureWrapMode.Repeat ||
                page.SourceWrapModeV != TextureWrapMode.Repeat || !page.IsSrgb ||
                page.FilterMode != FilterMode.Point || page.AnisoLevel > 1 ||
                !Approximately(page.MipMapBias, 0f))
                return false;

            string arraySuffix = page.TextureArrayResourcePath.Substring(
                (ResourceRoot + "Arrays/RdbArray_F").Length);
            string materialSuffix = page.MaterialResourcePath.Substring(
                (ResourceRoot + "Materials/RdbArrayMaterial_F").Length);
            return arraySuffix.Length == 3 && materialSuffix == arraySuffix;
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

        private struct LookupKey : IEquatable<LookupKey>
        {
            private readonly int archive;
            private readonly int record;
            private readonly int frame;
            private readonly ulong effectiveVariantHash;
            private readonly ulong compatibilityHash;

            public LookupKey(int archive, int record, int frame, ulong effectiveVariantHash, ulong compatibilityHash)
            {
                this.archive = archive;
                this.record = record;
                this.frame = frame;
                this.effectiveVariantHash = effectiveVariantHash;
                this.compatibilityHash = compatibilityHash;
            }

            public bool Equals(LookupKey other)
            {
                return archive == other.archive && record == other.record && frame == other.frame &&
                    effectiveVariantHash == other.effectiveVariantHash && compatibilityHash == other.compatibilityHash;
            }

            public override bool Equals(object obj)
            {
                return obj is LookupKey && Equals((LookupKey)obj);
            }

            public override int GetHashCode()
            {
                unchecked
                {
                    int hash = archive;
                    hash = (hash * 397) ^ record;
                    hash = (hash * 397) ^ frame;
                    hash = (hash * 397) ^ effectiveVariantHash.GetHashCode();
                    hash = (hash * 397) ^ compatibilityHash.GetHashCode();
                    return hash;
                }
            }
        }
    }
}
