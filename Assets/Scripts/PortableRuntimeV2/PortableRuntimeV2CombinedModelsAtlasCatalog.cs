using System;
using System.Collections.Generic;
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    /// <summary>
    /// Persisted, deterministic lookup for editor-cooked exterior CombinedModels
    /// Texture2DArray families. Runtime only verifies and applies the mapping.
    /// </summary>
    [CreateAssetMenu(menuName = "Daggerfall Tools/Portable Runtime V2/CombinedModels Atlas Catalog")]
    public sealed class PortableRuntimeV2CombinedModelsAtlasCatalog : ScriptableObject
    {
        public const int CurrentSchemaVersion = 2;
        public const string ArrayShaderName = "Portable Runtime V2/RK3326/CombinedModels Array";
        public const string RdbDatasetId = "global-rdb-array-dataset-v2+wayrest-mixed-extension";

        [Serializable]
        public struct Page
        {
            // Retained only so the old, now-unselected 2D cooker source continues
            // to compile while schema v2 is the only runtime-accepted format.
            public Texture2D Texture;
            public Texture2DArray TextureArray;
            public Material Material;
            public ulong CompatibilityHash;
            public ulong AtlasHash;
            public int ArrayWidth;
            public int ArrayHeight;
            public int SliceCount;
            public int MipCount;
            // Device-cache runtime metadata. These scalar values allow runtime
            // page assembly without loading PC-cooked arrays or materials.
            public TextureFormat RuntimeArrayFormat;
            public Shader RuntimeArrayShader;
            // Populated by the independently validated ordinary-RDB dataset.
            // Zero means this page belongs to the legacy exterior catalog.
            public int SourceTextureFormat;
            public int SourceGraphicsFormat;
            public bool IsSrgb;
            public FilterMode FilterMode;
            public int AnisoLevel;
            public float MipMapBias;
            public TextureWrapMode SourceWrapModeU;
            public TextureWrapMode SourceWrapModeV;
        }

        [Serializable]
        public struct Entry
        {
            public int TextureArchive;
            public int TextureRecord;
            public int Frame;
            public ulong EffectiveVariantHash;
            public ulong SourceContentHash;
            public ulong SourceMipChainHash;
            public int SourceWidth;
            public int SourceHeight;
            public int SourceMipCount;
            public int PageIndex;
            public int SliceIndex;
            public Vector2 SamplingScale;
            public TextureWrapMode SourceWrapModeU;
            public TextureWrapMode SourceWrapModeV;
            public bool IsSrgb;
            public FilterMode FilterMode;
            public int AnisoLevel;
            public float MipMapBias;
            public ulong CompatibilityHash;

            // Legacy diagnostic field. Schema v2 uses SamplingScale with zero offset.
            public Rect SamplingRect;

            public bool IsValid(int pageCount)
            {
                return TextureArchive >= 0 && TextureRecord >= 0 && Frame >= 0 &&
                    EffectiveVariantHash != 0 && SourceContentHash != 0 &&
                    SourceMipChainHash != 0 && SourceWidth > 0 && SourceHeight > 0 &&
                    SourceMipCount > 0 && PageIndex >= 0 && PageIndex < pageCount &&
                    SliceIndex >= 0 && SamplingScale.x > 0f && SamplingScale.x <= 1f &&
                    SamplingScale.y > 0f && SamplingScale.y <= 1f &&
                    SourceWrapModeU == TextureWrapMode.Repeat &&
                    SourceWrapModeV == TextureWrapMode.Repeat && IsSrgb &&
                    FilterMode == UnityEngine.FilterMode.Point && AnisoLevel <= 1 &&
                    Mathf.Abs(MipMapBias) <= 0.000001f && CompatibilityHash != 0;
            }
        }

        [SerializeField] private int schemaVersion = CurrentSchemaVersion;
        [SerializeField] private int maxArrayDimension = 128;
        [SerializeField] private Page[] pages = Array.Empty<Page>();
        [SerializeField] private Entry[] entries = Array.Empty<Entry>();
        [SerializeField] private string datasetId;

        [NonSerialized] private Dictionary<LookupKey, int> entryIndex;

        public int SchemaVersion { get { return schemaVersion; } }
        public int MaxArrayDimension { get { return maxArrayDimension; } }
        public int PageCount { get { return pages == null ? 0 : pages.Length; } }
        public int EntryCount { get { return entries == null ? 0 : entries.Length; } }
        public string DatasetId { get { return datasetId; } }
        public IReadOnlyList<Page> Pages { get { return pages; } }
        public IReadOnlyList<Entry> Entries { get { return entries; } }

        public bool TryFind(
            int archive,
            int record,
            int frame,
            ulong effectiveVariantHash,
            ulong compatibilityHash,
            out Entry entry,
            out Page page)
        {
            entry = default(Entry);
            page = default(Page);
            if (schemaVersion != CurrentSchemaVersion || archive < 0 || record < 0 || frame < 0 ||
                effectiveVariantHash == 0 || compatibilityHash == 0 || pages == null || entries == null ||
                pages.Length == 0 || entries.Length == 0)
                return false;

            EnsureIndex();
            int index;
            if (!entryIndex.TryGetValue(new LookupKey(
                    archive, record, frame, effectiveVariantHash, compatibilityHash), out index) ||
                index < 0 || index >= entries.Length)
                return false;

            Entry candidate = entries[index];
            if (!candidate.IsValid(pages.Length))
                return false;

            Page candidatePage = pages[candidate.PageIndex];
            if (!IsPageUsable(candidatePage) ||
                candidatePage.CompatibilityHash != compatibilityHash ||
                candidatePage.AtlasHash == 0 || candidate.SliceIndex >= candidatePage.SliceCount ||
                candidate.SourceMipCount != candidatePage.MipCount ||
                candidate.IsSrgb != candidatePage.IsSrgb ||
                candidate.FilterMode != candidatePage.FilterMode ||
                candidate.SourceWrapModeU != candidatePage.SourceWrapModeU ||
                candidate.SourceWrapModeV != candidatePage.SourceWrapModeV ||
                !Approximately(candidate.MipMapBias, candidatePage.MipMapBias))
                return false;

            entry = candidate;
            page = candidatePage;
            return true;
        }

        public bool ValidateCatalog(out string error)
        {
            return ValidateCatalogInternal(out error, false, true);
        }

        /// <summary>
        /// Validates the complete identity and sampling contract using scalar
        /// page metadata. PC-cooked page payload references are optional; the
        /// device cache supplies the runtime array and material.
        /// </summary>
        public bool ValidateMetadataCatalog(out string error)
        {
            return ValidateCatalogInternal(out error, false, false);
        }

        /// <summary>
        /// Validates the runtime exterior catalog and rejects references to any
        /// PC-cooked texture, array, or material payload. The shader reference is
        /// retained so the player build can keep the production Array shader.
        /// </summary>
        public bool ValidateDeviceRuntimeMetadataCatalog(out string error)
        {
            if (!ValidateMetadataCatalog(out error))
                return false;

            if (!string.IsNullOrEmpty(datasetId))
            {
                error = "Device exterior Array metadata has an unexpected dataset identity.";
                return false;
            }

            for (int i = 0; i < pages.Length; i++)
            {
                Page item = pages[i];
                if (item.Texture != null || item.TextureArray != null || item.Material != null ||
                    item.RuntimeArrayFormat != TextureFormat.RGBA32 || item.RuntimeArrayShader == null)
                {
                    error = "Device exterior Array metadata contains a cooked payload reference or missing runtime contract.";
                    return false;
                }
            }

            error = null;
            return true;
        }

        /// <summary>
        /// Validates the retained global RDB corpus catalog. Unlike the exterior
        /// atlas, the RDB corpus deliberately aliases byte-identical identities
        /// to one family slice; aliases are accepted only when their complete
        /// source pixel hashes and sampling metadata agree.
        /// </summary>
        public bool ValidateRdbCatalog(out string error)
        {
            if (datasetId != RdbDatasetId)
            {
                error = "RDB array catalog dataset identity is missing or unsupported.";
                return false;
            }

            return ValidateCatalogInternal(out error, true, true);
        }

        private bool ValidateCatalogInternal(
            out string error,
            bool allowPayloadAliases,
            bool requirePagePayloads)
        {
            error = null;
            if (schemaVersion != CurrentSchemaVersion)
            {
                error = "Unsupported CombinedModels array catalog schema.";
                return false;
            }
            if (maxArrayDimension <= 0 || maxArrayDimension > 2048 ||
                (maxArrayDimension & (maxArrayDimension - 1)) != 0)
            {
                error = "CombinedModels array dimension bound is invalid.";
                return false;
            }
            if (pages == null || entries == null || pages.Length == 0 || entries.Length == 0)
            {
                error = "CombinedModels array catalog data is missing.";
                return false;
            }

            HashSet<ulong> familyHashes = new HashSet<ulong>();
            for (int i = 0; i < pages.Length; i++)
            {
                Page item = pages[i];
                bool pageUsable = requirePagePayloads
                    ? IsPageUsable(item)
                    : IsPageMetadataUsable(item, maxArrayDimension);
                if (!pageUsable || item.ArrayWidth > maxArrayDimension ||
                    item.ArrayHeight > maxArrayDimension || item.AtlasHash == 0 ||
                    item.CompatibilityHash == 0 || !familyHashes.Add(item.AtlasHash) ||
                    (allowPayloadAliases &&
                     (item.SourceTextureFormat == 0 || item.SourceGraphicsFormat == 0 ||
                      (int)item.TextureArray.format != item.SourceTextureFormat ||
                      (int)item.TextureArray.graphicsFormat != item.SourceGraphicsFormat)))
                {
                    error = "CombinedModels array catalog contains an invalid or duplicate family.";
                    return false;
                }
            }

            HashSet<LookupKey> seen = new HashSet<LookupKey>();
            bool[][] usedSlices = new bool[pages.Length][];
            for (int i = 0; i < pages.Length; i++)
                usedSlices[i] = new bool[pages[i].SliceCount];

            for (int i = 0; i < entries.Length; i++)
            {
                Entry item = entries[i];
                if (!item.IsValid(pages.Length) ||
                    item.CompatibilityHash != pages[item.PageIndex].CompatibilityHash ||
                    item.SourceMipCount != pages[item.PageIndex].MipCount ||
                    item.SliceIndex >= pages[item.PageIndex].SliceCount ||
                    item.IsSrgb != pages[item.PageIndex].IsSrgb ||
                    item.FilterMode != pages[item.PageIndex].FilterMode ||
                    item.SourceWrapModeU != pages[item.PageIndex].SourceWrapModeU ||
                    item.SourceWrapModeV != pages[item.PageIndex].SourceWrapModeV ||
                    !Approximately(item.MipMapBias, pages[item.PageIndex].MipMapBias))
                {
                    error = "CombinedModels array catalog contains an invalid entry.";
                    return false;
                }

                Page page = pages[item.PageIndex];
                Vector2 expectedScale = new Vector2(
                    item.SourceWidth / (float)page.ArrayWidth,
                    item.SourceHeight / (float)page.ArrayHeight);
                bool duplicateSlice = usedSlices[item.PageIndex][item.SliceIndex];
                if (!Approximately(item.SamplingScale.x, expectedScale.x) ||
                    !Approximately(item.SamplingScale.y, expectedScale.y) ||
                    (allowPayloadAliases &&
                     (item.SourceWidth != page.ArrayWidth || item.SourceHeight != page.ArrayHeight ||
                      !Approximately(item.SamplingScale.x, 1f) ||
                      !Approximately(item.SamplingScale.y, 1f))) ||
                    (duplicateSlice && !allowPayloadAliases))
                {
                    error = "CombinedModels array entry has an invalid scale or duplicate slice owner.";
                    return false;
                }

                if (duplicateSlice)
                {
                    bool matchingPayloadOwner = false;
                    for (int previousIndex = 0; previousIndex < i; previousIndex++)
                    {
                        Entry previous = entries[previousIndex];
                        if (previous.PageIndex != item.PageIndex || previous.SliceIndex != item.SliceIndex)
                            continue;

                        matchingPayloadOwner = previous.SourceContentHash == item.SourceContentHash &&
                            previous.SourceMipChainHash == item.SourceMipChainHash &&
                            previous.SourceWidth == item.SourceWidth &&
                            previous.SourceHeight == item.SourceHeight &&
                            previous.SourceMipCount == item.SourceMipCount &&
                            previous.IsSrgb == item.IsSrgb &&
                            previous.FilterMode == item.FilterMode &&
                            previous.AnisoLevel == item.AnisoLevel &&
                            Approximately(previous.MipMapBias, item.MipMapBias) &&
                            previous.SourceWrapModeU == item.SourceWrapModeU &&
                            previous.SourceWrapModeV == item.SourceWrapModeV &&
                            previous.CompatibilityHash == item.CompatibilityHash &&
                            Approximately(previous.SamplingScale.x, item.SamplingScale.x) &&
                            Approximately(previous.SamplingScale.y, item.SamplingScale.y);
                        break;
                    }

                    if (!matchingPayloadOwner)
                    {
                        error = "RDB array slice aliases do not share one validated source payload.";
                        return false;
                    }
                }

                usedSlices[item.PageIndex][item.SliceIndex] = true;

                if (!seen.Add(new LookupKey(
                    item.TextureArchive,
                    item.TextureRecord,
                    item.Frame,
                    item.EffectiveVariantHash,
                    item.CompatibilityHash)))
                {
                    error = "CombinedModels array catalog contains duplicate source entries.";
                    return false;
                }
            }

            for (int pageIndex = 0; pageIndex < usedSlices.Length; pageIndex++)
                for (int slice = 0; slice < usedSlices[pageIndex].Length; slice++)
                    if (!usedSlices[pageIndex][slice])
                    {
                        error = "CombinedModels array family contains an unowned slice.";
                        return false;
                    }
            return true;
        }

        public void SetArrayCookedData(int arrayDimension, Page[] cookedPages, Entry[] cookedEntries)
        {
            schemaVersion = CurrentSchemaVersion;
            maxArrayDimension = arrayDimension;
            pages = cookedPages ?? Array.Empty<Page>();
            entries = cookedEntries ?? Array.Empty<Entry>();
            datasetId = null;
            entryIndex = null;
        }

        public void SetRdbCookedData(int arrayDimension, Page[] cookedPages, Entry[] cookedEntries)
        {
            SetArrayCookedData(arrayDimension, cookedPages, cookedEntries);
            datasetId = RdbDatasetId;
        }

        // Kept for the unselected legacy 2D cooker source; v1 catalogs fail closed.
        public void SetCookedData(int pageDimension, Page[] cookedPages, Entry[] cookedEntries)
        {
            schemaVersion = 1;
            maxArrayDimension = pageDimension;
            pages = cookedPages ?? Array.Empty<Page>();
            entries = cookedEntries ?? Array.Empty<Entry>();
            entryIndex = null;
        }

        public static bool SupportsArrayCapabilities(
            bool supports2DArrayTextures,
            int maxTextureArraySlices,
            int maxTextureSize,
            int width,
            int height,
            int depth)
        {
            return supports2DArrayTextures && maxTextureArraySlices >= depth &&
                maxTextureSize >= width && maxTextureSize >= height &&
                width > 0 && height > 0 && depth > 0;
        }

        private static bool IsPageUsable(Page page)
        {
            Texture2DArray texture = page.TextureArray;
            if (texture == null || page.Material == null ||
                page.ArrayWidth <= 0 || page.ArrayHeight <= 0 || page.SliceCount <= 0 ||
                page.MipCount <= 0 || page.ArrayWidth != texture.width ||
                page.ArrayHeight != texture.height || page.SliceCount != texture.depth ||
                page.MipCount != texture.mipmapCount || page.IsSrgb != texture.isDataSRGB ||
                page.FilterMode != texture.filterMode || page.AnisoLevel != texture.anisoLevel ||
                !Approximately(page.MipMapBias, texture.mipMapBias) ||
                texture.wrapModeU != TextureWrapMode.Clamp ||
                texture.wrapModeV != TextureWrapMode.Clamp ||
                page.SourceWrapModeU != TextureWrapMode.Repeat ||
                page.SourceWrapModeV != TextureWrapMode.Repeat || !page.IsSrgb ||
                page.FilterMode != UnityEngine.FilterMode.Point || page.AnisoLevel > 1 ||
                !Approximately(page.MipMapBias, 0f) || page.Material.shader == null ||
                !page.Material.shader.isSupported || page.Material.shader.name != ArrayShaderName ||
                !page.Material.HasProperty("_AtlasArray") ||
                !page.Material.HasProperty("_ArraySize") ||
                !page.Material.HasProperty("_AtlasMipCount") ||
                page.Material.GetTexture("_AtlasArray") != texture ||
                page.Material.renderQueue != 2000 ||
                !SupportsArrayCapabilities(
                    SystemInfo.supports2DArrayTextures,
                    SystemInfo.maxTextureArraySlices,
                    SystemInfo.maxTextureSize,
                    page.ArrayWidth,
                    page.ArrayHeight,
                    page.SliceCount))
                return false;

            Vector4 size = page.Material.GetVector("_ArraySize");
            return Approximately(size.x, page.ArrayWidth) &&
                Approximately(size.y, page.ArrayHeight) &&
                Approximately(page.Material.GetFloat("_AtlasMipCount"), page.MipCount);
        }

        private static bool IsPageMetadataUsable(Page page, int maximumArrayDimension)
        {
            TextureFormat arrayFormat = page.TextureArray != null
                ? page.TextureArray.format
                : page.RuntimeArrayFormat;
            Shader arrayShader = page.RuntimeArrayShader != null
                ? page.RuntimeArrayShader
                : page.Material != null ? page.Material.shader : null;

            return page.ArrayWidth > 0 && page.ArrayWidth <= maximumArrayDimension &&
                page.ArrayHeight > 0 && page.ArrayHeight <= maximumArrayDimension &&
                page.SliceCount > 0 && page.MipCount > 0 && page.AtlasHash != 0 &&
                page.CompatibilityHash != 0 && arrayFormat == TextureFormat.RGBA32 &&
                page.IsSrgb && page.FilterMode == UnityEngine.FilterMode.Point &&
                page.AnisoLevel <= 1 && Approximately(page.MipMapBias, 0f) &&
                page.SourceWrapModeU == TextureWrapMode.Repeat &&
                page.SourceWrapModeV == TextureWrapMode.Repeat && arrayShader != null &&
                arrayShader.isSupported && arrayShader.name == ArrayShaderName &&
                SupportsArrayCapabilities(
                    SystemInfo.supports2DArrayTextures,
                    SystemInfo.maxTextureArraySlices,
                    SystemInfo.maxTextureSize,
                    page.ArrayWidth,
                    page.ArrayHeight,
                    page.SliceCount) &&
                page.MipCount == FloorLog2(Math.Max(page.ArrayWidth, page.ArrayHeight)) + 1;
        }

        private void EnsureIndex()
        {
            if (entryIndex != null)
                return;

            Dictionary<LookupKey, int> index = new Dictionary<LookupKey, int>(entries.Length);
            for (int i = 0; i < entries.Length; i++)
            {
                Entry item = entries[i];
                LookupKey key = new LookupKey(
                    item.TextureArchive,
                    item.TextureRecord,
                    item.Frame,
                    item.EffectiveVariantHash,
                    item.CompatibilityHash);
                if (!index.ContainsKey(key))
                    index.Add(key, i);
            }
            entryIndex = index;
        }

        private static bool Approximately(float first, float second)
        {
            return Mathf.Abs(first - second) <= 0.000001f;
        }

        private static int FloorLog2(int value)
        {
            int result = -1;
            while (value > 0)
            {
                result++;
                value >>= 1;
            }
            return result;
        }

        private struct LookupKey : IEquatable<LookupKey>
        {
            private readonly int archive;
            private readonly int record;
            private readonly int frame;
            private readonly ulong effectiveVariantHash;
            private readonly ulong compatibilityHash;

            public LookupKey(
                int archive,
                int record,
                int frame,
                ulong effectiveVariantHash,
                ulong compatibilityHash)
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
                    effectiveVariantHash == other.effectiveVariantHash &&
                    compatibilityHash == other.compatibilityHash;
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

    /// <summary>
    /// Deterministic, no-downsample helper for the audited padded array layout.
    /// </summary>
    public static class PortableRuntimeV2CombinedModelsAtlasArrayData
    {
        public const string LayoutSemanticVersion = "PaddedRepeatSourceMipArray.v1";

        public static ulong ComputeMipChainHash(int width, int height, Color32[][] mips)
        {
            if (width <= 0 || height <= 0 || mips == null || mips.Length == 0)
                return 0;
            int expectedMipCount = FloorLog2(Math.Max(width, height)) + 1;
            if (mips.Length != expectedMipCount)
                return 0;

            ulong hash = 14695981039346656037UL;
            Add(ref hash, width);
            Add(ref hash, height);
            Add(ref hash, mips.Length);
            for (int mip = 0; mip < mips.Length; mip++)
            {
                int mipWidth = Math.Max(1, width >> mip);
                int mipHeight = Math.Max(1, height >> mip);
                Color32[] pixels = mips[mip];
                if (pixels == null || pixels.Length != mipWidth * mipHeight)
                    return 0;
                Add(ref hash, mipWidth);
                Add(ref hash, mipHeight);
                ulong levelHash = PortableRuntimeV2StageDHash.HashPixels(
                    mipWidth,
                    mipHeight,
                    pixels);
                if (levelHash == 0)
                    return 0;
                Add(ref hash, levelHash);
            }
            return hash == 0 ? 1UL : hash;
        }

        public static ulong ComputeSourceMipChainHash(PortableRuntimeV2StageDSourcePixels source)
        {
            if (source == null || source.SourceMipPixels == null ||
                source.SourceMipPixels.Length != source.SourceMipCount)
                return 0;
            return ComputeMipChainHash(source.Width, source.Height, source.SourceMipPixels);
        }

        public static bool TryBuildPaddedRepeatSlice(
            PortableRuntimeV2StageDSourcePixels source,
            int arrayWidth,
            int arrayHeight,
            out Color32[][] paddedMips,
            out ulong sourceMipChainHash,
            out ulong paddedMipChainHash,
            out string error)
        {
            paddedMips = null;
            sourceMipChainHash = 0;
            paddedMipChainHash = 0;
            error = null;
            if (source == null || !source.IsValid || source.SourceMipPixels == null ||
                source.SourceMipPixels.Length != source.SourceMipCount)
                return Fail("A complete retained authoritative source mip chain is required.", out error);
            if (!IsPowerOfTwo(source.Width) || !IsPowerOfTwo(source.Height) ||
                !IsPowerOfTwo(arrayWidth) || !IsPowerOfTwo(arrayHeight) ||
                source.Width > arrayWidth || source.Height > arrayHeight ||
                arrayWidth % source.Width != 0 || arrayHeight % source.Height != 0)
                return Fail("Source dimensions must divide the padded array family dimensions.", out error);
            if (source.SourceFilterMode != UnityEngine.FilterMode.Point ||
                source.SourceWrapModeU != TextureWrapMode.Repeat ||
                source.SourceWrapModeV != TextureWrapMode.Repeat || !source.IsSrgb)
                return Fail("Only the audited Point/Repeat/Repeat/sRGB source contract is proven.", out error);

            sourceMipChainHash = ComputeSourceMipChainHash(source);
            if (sourceMipChainHash == 0)
                return Fail("The authoritative source mip chain failed structural hashing.", out error);

            Color32[][] result = new Color32[source.SourceMipCount][];
            for (int mip = 0; mip < source.SourceMipCount; mip++)
            {
                int sourceWidth = Math.Max(1, source.Width >> mip);
                int sourceHeight = Math.Max(1, source.Height >> mip);
                int destWidth = Math.Max(1, arrayWidth >> mip);
                int destHeight = Math.Max(1, arrayHeight >> mip);
                Color32[] sourcePixels = source.SourceMipPixels[mip];
                if (sourcePixels == null || sourcePixels.Length != sourceWidth * sourceHeight ||
                    destWidth % sourceWidth != 0 || destHeight % sourceHeight != 0)
                    return Fail("A source mip does not divide the matching padded array mip.", out error);

                Color32[] destPixels = new Color32[destWidth * destHeight];
                for (int y = 0; y < destHeight; y++)
                {
                    int sourceY = y % sourceHeight;
                    for (int x = 0; x < destWidth; x++)
                        destPixels[y * destWidth + x] =
                            sourcePixels[sourceY * sourceWidth + x % sourceWidth];
                }
                result[mip] = destPixels;
            }

            paddedMipChainHash = ComputeMipChainHash(arrayWidth, arrayHeight, result);
            if (paddedMipChainHash == 0)
                return Fail("The padded array mip chain failed structural hashing.", out error);
            paddedMips = result;
            return true;
        }

        public static bool IsPowerOfTwo(int value)
        {
            return value > 0 && (value & (value - 1)) == 0;
        }

        public static Vector2 ComputeUvScale(int sourceWidth, int sourceHeight, int arrayWidth, int arrayHeight)
        {
            if (sourceWidth <= 0 || sourceHeight <= 0 || arrayWidth <= 0 || arrayHeight <= 0)
                return Vector2.zero;
            return new Vector2(sourceWidth / (float)arrayWidth, sourceHeight / (float)arrayHeight);
        }

        public static Vector2 ScaleGradient(Vector2 gradient, Vector2 uvScale)
        {
            return Vector2.Scale(gradient, uvScale);
        }

        public static float ComputeSourceSpaceLod(
            Vector2 gradientX,
            Vector2 gradientY,
            int textureWidth,
            int textureHeight,
            int mipCount)
        {
            if (textureWidth <= 0 || textureHeight <= 0 || mipCount <= 0)
                return 0f;
            Vector2 dimensions = new Vector2(textureWidth, textureHeight);
            float rhoX = Vector2.Scale(gradientX, dimensions).magnitude;
            float rhoY = Vector2.Scale(gradientY, dimensions).magnitude;
            float rho = Mathf.Max(Mathf.Max(rhoX, rhoY), 0.0000001f);
            return Mathf.Clamp(Mathf.Log(rho, 2f), 0f, mipCount - 1f);
        }

        private static int FloorLog2(int value)
        {
            int result = 0;
            while (value > 1)
            {
                value >>= 1;
                result++;
            }
            return result;
        }

        private static void Add(ref ulong hash, int value)
        {
            unchecked
            {
                uint bits = (uint)value;
                for (int shift = 0; shift < 32; shift += 8)
                    hash = (hash ^ (byte)(bits >> shift)) * 1099511628211UL;
            }
        }

        private static void Add(ref ulong hash, ulong value)
        {
            unchecked
            {
                for (int shift = 0; shift < 64; shift += 8)
                    hash = (hash ^ (byte)(value >> shift)) * 1099511628211UL;
            }
        }

        private static bool Fail(string message, out string error)
        {
            error = message;
            return false;
        }
    }
}
