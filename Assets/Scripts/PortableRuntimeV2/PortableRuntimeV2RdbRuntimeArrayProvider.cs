using System;
using System.Collections.Generic;
using System.Globalization;
using DaggerfallConnect;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Utility;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    /// <summary>
    /// Builds RDB Array pages for the dungeon that is currently loaded.
    ///
    /// Dungeon textures are ordinary Texture2D assets with different record
    /// sizes. The provider decodes each unique texture once through a
    /// temporary sRGB RenderTexture, tiles its pixels across a common square
    /// tile, and stores it as one slice of a single Texture2DArray page per
    /// compatibility group. UV sampling is confined to the real source region
    /// with SamplingScale, so tiling only supplies correct mip content and
    /// never changes what is displayed. The packaged RDB manifest keeps its
    /// strict one-texture-size-per-page contract; these runtime pages use the
    /// padding path that the array shader already supports.
    /// </summary>
    public static class PortableRuntimeV2RdbRuntimeArrayProvider
    {
        private const string LogPrefix = "[PRV2 RDBRT] ";
        private const int MaximumSlicesPerPage = 256;
        private const int MaximumArrayDimension = 2048;
        private const int MinimumArrayDimension = 64;

        private sealed class PageState
        {
            public Texture2D[] Slices;
            public string Failure;
        }

        private struct SlotCandidate
        {
            public int Archive;
            public int Record;
            public int Frame;
            public ulong EffectiveVariantHash;
            public ulong CompatibilityHash;
            public ulong SourceContentHash;
            public ulong SourceMipChainHash;
            public Texture2D Texture;
        }

        private struct PageKey : IEquatable<PageKey>
        {
            public int MipCount;
            public bool IsSrgb;
            public FilterMode FilterMode;
            public int AnisoLevel;
            public int MipBiasBits;
            public TextureWrapMode WrapU;
            public TextureWrapMode WrapV;
            public ulong CompatibilityHash;

            public bool Equals(PageKey other)
            {
                return MipCount == other.MipCount && IsSrgb == other.IsSrgb &&
                    FilterMode == other.FilterMode && AnisoLevel == other.AnisoLevel &&
                    MipBiasBits == other.MipBiasBits && WrapU == other.WrapU &&
                    WrapV == other.WrapV && CompatibilityHash == other.CompatibilityHash;
            }

            public override bool Equals(object obj)
            {
                return obj is PageKey && Equals((PageKey)obj);
            }

            public override int GetHashCode()
            {
                unchecked
                {
                    int hash = MipCount;
                    hash = (hash * 397) ^ (IsSrgb ? 1 : 0);
                    hash = (hash * 397) ^ (int)FilterMode;
                    hash = (hash * 397) ^ AnisoLevel;
                    hash = (hash * 397) ^ MipBiasBits;
                    hash = (hash * 397) ^ (int)WrapU;
                    hash = (hash * 397) ^ (int)WrapV;
                    hash = (hash * 397) ^ CompatibilityHash.GetHashCode();
                    return hash;
                }
            }
        }

        private static PortableRuntimeV2RdbArrayResourceManifest manifest;
        private static PageState[] pages;
        private static int pageArrayDimension;
        private static int activeDungeonInstanceId;
        private static bool prepared;
        private static bool pageBudgetUnavailable;
        private static long lastRequiredPageBytes;
        private static long lastPageBudgetBytes;
        private static string lastError;
        private static int lastBlockCount;
        private static int lastSlotCount;
        private static int lastSkippedBlockCount;
        private static float lastPrepareMilliseconds;
        private static int lastPreparePageCount;
        private static int lastPrepareEntryCount;

        /// <summary>
        /// Diagnostic census: prepared runtime pages and the number of source
        /// texture slices they still pin.
        /// </summary>
        internal static int ActivePageCount
        {
            get { return prepared && pages != null ? pages.Length : 0; }
        }

        internal static int ActiveSliceCount
        {
            get
            {
                if (!prepared || pages == null)
                    return 0;
                int total = 0;
                for (int i = 0; i < pages.Length; i++)
                    if (pages[i] != null && pages[i].Slices != null)
                        total += pages[i].Slices.Length;
                return total;
            }
        }

        public static float LastPrepareMilliseconds { get { return lastPrepareMilliseconds; } }
        public static int LastPreparePageCount { get { return lastPreparePageCount; } }
        public static int LastPrepareEntryCount { get { return lastPrepareEntryCount; } }

        public static PortableRuntimeV2RdbArrayResourceManifest ActiveManifest
        {
            get
            {
                if (!prepared || manifest == null || manifest.PageCount == 0 || manifest.EntryCount == 0)
                    return null;
                return manifest;
            }
        }

        public static string LastError { get { return lastError; } }
        public static int LastBlockCount { get { return lastBlockCount; } }
        public static int LastSlotCount { get { return lastSlotCount; } }

        /// <summary>
        /// True when the current dungeon instance was refused by the whole-
        /// dungeon page budget. The owner latches this state and never builds
        /// a candidate, so an oversize dungeon cannot churn page arrays.
        /// </summary>
        internal static bool IsArrayUnavailableFor(DaggerfallDungeon dungeon)
        {
            return dungeon != null &&
                pageBudgetUnavailable &&
                prepared &&
                activeDungeonInstanceId == dungeon.GetInstanceID();
        }

        public static bool Owns(PortableRuntimeV2RdbArrayResourceManifest candidate)
        {
            return candidate != null && ReferenceEquals(candidate, manifest);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetRuntimeState()
        {
            Clear();
        }

        /// <summary>
        /// Prepares the runtime Array manifest once per dungeon instance.
        /// The scan is read-only: it never touches renderers, materials or
        /// game data. Blocks whose slots cannot meet the production Array
        /// contract are left to the stock renderer.
        /// </summary>
        public static void EnsurePrepared(DaggerfallDungeon dungeon)
        {
            if (dungeon == null)
                return;
            int instanceId = dungeon.GetInstanceID();
            if (prepared && activeDungeonInstanceId == instanceId)
                return;
            Clear();
            if (!Application.isPlaying || !PortableRuntimeV2DeviceOptimizationSettings.CombinedModelsArrayEnabled)
                return;
            if (!SystemInfo.supports2DArrayTextures || SystemInfo.maxTextureArraySlices <= 0)
            {
                lastError = "device-array-capability";
                return;
            }

            float started = Time.realtimeSinceStartup;
            try
            {
                Build(dungeon);
            }
            catch (Exception exception)
            {
                lastError = "prepare-exception:" + exception.GetType().Name + ":" + exception.Message;
                Clear();
                return;
            }

            prepared = true;
            activeDungeonInstanceId = instanceId;
            lastPrepareMilliseconds = (Time.realtimeSinceStartup - started) * 1000f;
            lastPreparePageCount = manifest == null ? 0 : manifest.PageCount;
            lastPrepareEntryCount = manifest == null ? 0 : manifest.EntryCount;
            if (manifest == null)
            {
                lastError = lastError ?? "no-compatible-blocks";
                if (lastError == "player-gps-unavailable")
                    prepared = false;
            }
            Debug.Log(LogPrefix + "prepare dungeon=" + dungeon.name +
                " blocks=" + lastBlockCount +
                " skippedBlocks=" + lastSkippedBlockCount +
                " slots=" + lastSlotCount +
                " pages=" + (manifest == null ? 0 : manifest.PageCount) +
                " entries=" + (manifest == null ? 0 : manifest.EntryCount) +
                " tile=" + pageArrayDimension +
                " requiredMiB=" + (lastRequiredPageBytes / 1048576.0).ToString("F1", CultureInfo.InvariantCulture) +
                " budgetMiB=" + (lastPageBudgetBytes / 1048576.0).ToString("F1", CultureInfo.InvariantCulture) +
                " ms=" + ((Time.realtimeSinceStartup - started) * 1000f).ToString("F1", CultureInfo.InvariantCulture) +
                " result=" + (manifest == null ? (lastError ?? "empty") : "ready"));

        }

        private static long EstimatePlanBytes(int dimension, List<List<Texture2D>> pageSlices)
        {
            if (dimension <= 0 || pageSlices == null)
                return 0;
            int mipCount = Mathf.FloorToInt(Mathf.Log(dimension, 2f)) + 1;
            long sliceBytes = PortableRuntimeV2RdbArrayPageResourceCache.EstimateRuntimeSliceBytes(
                dimension, mipCount);
            long total = 0;
            for (int i = 0; i < pageSlices.Count; i++)
                if (pageSlices[i] != null)
                    total += pageSlices[i].Count * sliceBytes;
            return total;
        }

        private static void Build(DaggerfallDungeon dungeon)
        {
            lastError = null;
            lastBlockCount = 0;
            lastSlotCount = 0;
            lastSkippedBlockCount = 0;
            pageArrayDimension = 0;
            pageBudgetUnavailable = false;
            lastRequiredPageBytes = 0;
            lastPageBudgetBytes = 0;

            int[] table = dungeon.DungeonTextureTable;
            if (table == null || table.Length != DungeonTextureTables.TableLength)
            {
                lastError = "dungeon-texture-table-invalid";
                return;
            }

            DaggerfallUnity dfUnity = DaggerfallUnity.Instance;
            if (dfUnity == null || dfUnity.MaterialReader == null ||
                DaggerfallUnity.Settings.AssetInjection)
            {
                lastError = "material-reader-or-asset-injection";
                return;
            }

            GameManager gameManager = GameManager.Instance;
            if (gameManager == null || gameManager.PlayerGPS == null)
            {
                lastError = "player-gps-unavailable";
                return;
            }
            DFLocation.ClimateBaseType climate =
                gameManager.PlayerGPS.ClimateSettings.ClimateType;

            int sliceLimit = Mathf.Min(MaximumSlicesPerPage, SystemInfo.maxTextureArraySlices);
            int maxDimension = Mathf.Min(MaximumArrayDimension, SystemInfo.maxTextureSize);

            var pageKeys = new List<PageKey>();
            var pageSlices = new List<List<Texture2D>>();
            var pageSliceIndexByTexture = new List<Dictionary<int, int>>();
            var pageIndexByKey = new Dictionary<PageKey, int>();
            var entries = new List<PortableRuntimeV2CombinedModelsAtlasCatalog.Entry>();
            var entryKeys = new HashSet<string>(StringComparer.Ordinal);
            int largestDimension = 0;

            DaggerfallRDBBlock[] blocks = dungeon.GetComponentsInChildren<DaggerfallRDBBlock>(true);
            for (int blockIndex = 0; blockIndex < blocks.Length; blockIndex++)
            {
                DaggerfallRDBBlock block = blocks[blockIndex];
                if (block == null)
                    continue;
                lastBlockCount++;
                List<SlotCandidate> slots = CollectBlockSlots(
                    block, table, climate, dfUnity, gameManager);
                if (slots == null)
                {
                    lastSkippedBlockCount++;
                    continue;
                }

                bool blockAdded = true;
                for (int slotIndex = 0; slotIndex < slots.Count; slotIndex++)
                {
                    SlotCandidate slot = slots[slotIndex];
                    if (slot.Texture == null)
                        continue;

                    string entryKey = slot.Archive + "|" + slot.Record + "|" + slot.Frame + "|" +
                        slot.CompatibilityHash.ToString("X16", CultureInfo.InvariantCulture);
                    if (!entryKeys.Add(entryKey))
                        continue;

                    PageKey key = new PageKey
                    {
                        MipCount = slot.Texture.mipmapCount,
                        IsSrgb = slot.Texture.isDataSRGB,
                        FilterMode = slot.Texture.filterMode,
                        AnisoLevel = slot.Texture.anisoLevel,
                        MipBiasBits = FloatBits(slot.Texture.mipMapBias),
                        WrapU = slot.Texture.wrapModeU,
                        WrapV = slot.Texture.wrapModeV,
                        CompatibilityHash = slot.CompatibilityHash,
                    };

                    int pageIndex;
                    if (!pageIndexByKey.TryGetValue(key, out pageIndex))
                    {
                        pageIndex = pageKeys.Count;
                        pageKeys.Add(key);
                        pageSlices.Add(new List<Texture2D>(16));
                        pageSliceIndexByTexture.Add(new Dictionary<int, int>());
                        pageIndexByKey.Add(key, pageIndex);
                    }

                    List<Texture2D> slices = pageSlices[pageIndex];
                    Dictionary<int, int> sliceByTexture = pageSliceIndexByTexture[pageIndex];
                    int textureId = slot.Texture.GetInstanceID();
                    int sliceIndex;
                    if (!sliceByTexture.TryGetValue(textureId, out sliceIndex))
                    {
                        if (slices.Count >= sliceLimit)
                        {
                            blockAdded = false;
                            entryKeys.Remove(entryKey);
                            break;
                        }
                        sliceIndex = slices.Count;
                        slices.Add(slot.Texture);
                        sliceByTexture.Add(textureId, sliceIndex);
                        largestDimension = Mathf.Max(largestDimension,
                            Mathf.Max(slot.Texture.width, slot.Texture.height));
                    }

                    entries.Add(new PortableRuntimeV2CombinedModelsAtlasCatalog.Entry
                    {
                        TextureArchive = slot.Archive,
                        TextureRecord = slot.Record,
                        Frame = slot.Frame,
                        EffectiveVariantHash = slot.EffectiveVariantHash,
                        SourceContentHash = slot.SourceContentHash,
                        SourceMipChainHash = slot.SourceMipChainHash,
                        SourceWidth = slot.Texture.width,
                        SourceHeight = slot.Texture.height,
                        SourceMipCount = slot.Texture.mipmapCount,
                        PageIndex = pageIndex,
                        SliceIndex = sliceIndex,
                        SamplingScale = Vector2.one,
                        SourceWrapModeU = slot.Texture.wrapModeU,
                        SourceWrapModeV = slot.Texture.wrapModeV,
                        IsSrgb = slot.Texture.isDataSRGB,
                        FilterMode = slot.Texture.filterMode,
                        AnisoLevel = slot.Texture.anisoLevel,
                        MipMapBias = slot.Texture.mipMapBias,
                        CompatibilityHash = slot.CompatibilityHash,
                    });
                    lastSlotCount++;
                }

                if (!blockAdded)
                    lastSkippedBlockCount++;
            }

            if (entries.Count == 0 || pageKeys.Count == 0 || largestDimension <= 0)
            {
                lastError = "no-compatible-blocks";
                return;
            }

            long budgetBytes = PortableRuntimeV2RdbArrayPageResourceCache.RuntimePageBudgetBytes();
            int arrayDimension = Mathf.NextPowerOfTwo(largestDimension);
            arrayDimension = Mathf.Clamp(arrayDimension, MinimumArrayDimension, maxDimension);
            long requiredBytes = EstimatePlanBytes(arrayDimension, pageSlices);
            while (requiredBytes > budgetBytes && arrayDimension > MinimumArrayDimension)
            {
                arrayDimension >>= 1;
                requiredBytes = EstimatePlanBytes(arrayDimension, pageSlices);
            }
            if (requiredBytes <= 0 || requiredBytes > budgetBytes)
            {
                // The whole dungeon cannot fit the uniform 24 MiB budget even
                // at the minimum tile. Refuse before any page array or
                // candidate mesh exists; the owner latches this state.
                lastRequiredPageBytes = requiredBytes;
                lastPageBudgetBytes = budgetBytes;
                lastError = "page-budget:" + requiredBytes + ">" + budgetBytes +
                    ":tile=" + arrayDimension + ":slots=" + lastSlotCount;
                pageBudgetUnavailable = true;
                pageArrayDimension = arrayDimension;
                manifest = null;
                pages = null;
                return;
            }
            int arrayMipCount = Mathf.FloorToInt(Mathf.Log(arrayDimension, 2f)) + 1;
            pageArrayDimension = arrayDimension;
            lastRequiredPageBytes = requiredBytes;
            lastPageBudgetBytes = budgetBytes;

            PortableRuntimeV2CombinedModelsAtlasCatalog.Entry[] entryArray = entries.ToArray();
            for (int i = 0; i < entryArray.Length; i++)
            {
                // Sources larger than the chosen tile are decimated into the
                // whole slice (scale 1); smaller sources keep their sub-tile
                // scale and repeat padding.
                entryArray[i].SamplingScale = new Vector2(
                    Mathf.Min(1f, entryArray[i].SourceWidth / (float)arrayDimension),
                    Mathf.Min(1f, entryArray[i].SourceHeight / (float)arrayDimension));
            }

            var pageDescriptors = new PortableRuntimeV2RdbArrayResourceManifest.Page[pageKeys.Count];
            pages = new PageState[pageKeys.Count];
            for (int i = 0; i < pageKeys.Count; i++)
            {
                PageKey key = pageKeys[i];
                List<Texture2D> slices = pageSlices[i];
                var catalogPage = new PortableRuntimeV2CombinedModelsAtlasCatalog.Page
                {
                    CompatibilityHash = key.CompatibilityHash,
                    AtlasHash = ComputePageHash(i, key, slices),
                    ArrayWidth = arrayDimension,
                    ArrayHeight = arrayDimension,
                    SliceCount = slices.Count,
                    MipCount = arrayMipCount,
                    SourceTextureFormat = (int)TextureFormat.RGBA32,
                    SourceGraphicsFormat = (int)GraphicsFormat.R8G8B8A8_SRGB,
                    IsSrgb = true,
                    FilterMode = key.FilterMode,
                    AnisoLevel = key.AnisoLevel,
                    MipMapBias = BitConverter.ToSingle(BitConverter.GetBytes(key.MipBiasBits), 0),
                    SourceWrapModeU = key.WrapU,
                    SourceWrapModeV = key.WrapV,
                };
                pageDescriptors[i] = new PortableRuntimeV2RdbArrayResourceManifest.Page(
                    PortableRuntimeV2RdbArrayResourceManifest.ResourceRoot +
                        "Arrays/RdbArray_F" + PageSuffix(i),
                    PortableRuntimeV2RdbArrayResourceManifest.ResourceRoot +
                        "Materials/RdbArrayMaterial_F" + PageSuffix(i),
                    catalogPage);
                pages[i] = new PageState { Slices = slices.ToArray() };
            }

            int maxArrayDimension = Mathf.NextPowerOfTwo(arrayDimension);
            PortableRuntimeV2RdbArrayResourceManifest candidate =
                ScriptableObject.CreateInstance<PortableRuntimeV2RdbArrayResourceManifest>();
            candidate.hideFlags = HideFlags.HideAndDontSave;
            if (!candidate.ConfigureRuntime(pageDescriptors, entryArray, maxArrayDimension, out string error))
            {
                lastError = "manifest:" + error;
                UnityEngine.Object.Destroy(candidate);
                pages = null;
                return;
            }
            manifest = candidate;
        }

        /// <summary>
        /// Returns the slot list for one block when every slot satisfies the
        /// production Array contract. Returns null when the block must keep the
        /// stock renderer (fail closed, never partially mapped).
        /// </summary>
        private static List<SlotCandidate> CollectBlockSlots(
            DaggerfallRDBBlock block,
            int[] table,
            DFLocation.ClimateBaseType climate,
            DaggerfallUnity dfUnity,
            GameManager gameManager)
        {
            Transform models = block.transform.Find("Models/CombinedModels");
            if (models == null)
                return null;
            DaggerfallMesh daggerfallMesh = models.GetComponent<DaggerfallMesh>();
            MeshRenderer renderer = models.GetComponent<MeshRenderer>();
            MeshFilter filter = models.GetComponent<MeshFilter>();
            if (daggerfallMesh == null || renderer == null || filter == null ||
                renderer.HasPropertyBlock())
                return null;
            Mesh mesh = filter.sharedMesh;
            if (mesh == null || !mesh.isReadable || mesh.subMeshCount <= 1)
                return null;
            Material[] materials = renderer.sharedMaterials;
            if (materials == null || materials.Length != mesh.subMeshCount)
                return null;
            int[] textureKeys = daggerfallMesh.GetDefaultTextures();
            if (textureKeys == null || textureKeys.Length != materials.Length)
                return null;

            var slots = new List<SlotCandidate>(materials.Length);
            for (int slot = 0; slot < materials.Length; slot++)
            {
                Material material = materials[slot];
                Texture2D texture = material == null ? null : material.mainTexture as Texture2D;
                if (material == null || texture == null || !texture.isDataSRGB ||
                    texture.filterMode != FilterMode.Point || texture.anisoLevel > 1 ||
                    Mathf.Abs(texture.mipMapBias) > 0.000001f ||
                    texture.wrapModeU != TextureWrapMode.Repeat ||
                    texture.wrapModeV != TextureWrapMode.Repeat ||
                    texture.mipmapCount != Mathf.FloorToInt(Mathf.Log(
                        Mathf.Max(texture.width, texture.height), 2f)) + 1)
                    return null;

                int archive, record, frame;
                MaterialReader.ReverseTextureKey(textureKeys[slot], out archive, out record, out frame);
                int effectiveArchive = DungeonTextureTables.ApplyTextureTable(
                    archive, table, climate);
                if (PortableRuntimeV2RdbCombinedModelsArrayOwner.IsExplicitLegacyFallbackIdentity(
                        effectiveArchive, record, frame))
                    continue;

                Material effective = dfUnity.MaterialReader.GetMaterial(effectiveArchive, record);
                if (effective == null || !ReferenceEquals(material, effective))
                    return null;

                ulong compatibilityHash;
                PortableRuntimeV2CombinedModelsAtlasRules.CompatibilityRejectReason reason;
                if (!PortableRuntimeV2CombinedModelsAtlasRules.TryComputeCompatibilityHash(
                        material, texture, out compatibilityHash, out reason, true))
                    return null;

                ulong contentHash;
                ulong mipChainHash;
                ComputeTextureIdentityHashes(texture, out contentHash, out mipChainHash);

                slots.Add(new SlotCandidate
                {
                    Archive = effectiveArchive,
                    Record = record,
                    Frame = frame,
                    EffectiveVariantHash =
                        PortableRuntimeV2CombinedModelsAtlasRules.ComputeEffectiveVariantHash(
                            effectiveArchive, record, frame),
                    CompatibilityHash = compatibilityHash,
                    SourceContentHash = contentHash,
                    SourceMipChainHash = mipChainHash,
                    Texture = texture,
                });
            }
            return slots;
        }

        internal static bool TryAcquirePage(
            PortableRuntimeV2RdbArrayResourceManifest owner,
            int pageIndex,
            out Texture2DArray textureArray,
            out Material material,
            out string error)
        {
            textureArray = null;
            material = null;
            error = null;
            if (!Owns(owner) || pages == null || pageIndex < 0 || pageIndex >= pages.Length)
                return Fail("runtime page is outside the prepared dungeon manifest", out error);
            PageState state = pages[pageIndex];
            if (state == null || state.Slices == null || state.Slices.Length == 0)
                return Fail("runtime page has no slice inventory", out error);
            if (state.Failure != null)
                return Fail(state.Failure, out error);

            PortableRuntimeV2RdbArrayResourceManifest.Page descriptor = owner.Pages[pageIndex];
            bool retained = false;
            try
            {
                int dimension = descriptor.ArrayWidth;
                int mipCount = descriptor.MipCount;
                Color32[] tiled = new Color32[dimension * dimension];
                Color32[] source = null;
                textureArray = new Texture2DArray(
                    dimension,
                    dimension,
                    descriptor.SliceCount,
                    TextureFormat.RGBA32,
                    true,
                    !descriptor.IsSrgb);
                textureArray.name = "RuntimeRdbCombinedModelsArray_" + pageIndex;
                textureArray.filterMode = descriptor.FilterMode;
                textureArray.anisoLevel = descriptor.AnisoLevel;
                textureArray.mipMapBias = descriptor.MipMapBias;
                textureArray.wrapModeU = TextureWrapMode.Clamp;
                textureArray.wrapModeV = TextureWrapMode.Clamp;
                textureArray.wrapModeW = TextureWrapMode.Clamp;
                if (textureArray.mipmapCount != mipCount ||
                    (int)textureArray.format != descriptor.SourceTextureFormat ||
                    (int)textureArray.graphicsFormat != descriptor.SourceGraphicsFormat ||
                    textureArray.depth != descriptor.SliceCount)
                    return Fail("created runtime array differs from its descriptor", out error);

                for (int slice = 0; slice < state.Slices.Length; slice++)
                {
                    Texture2D texture = state.Slices[slice];
                    if (texture == null)
                        return Fail("runtime page source texture was released", out error);
                    if (!TryReadSourcePixels(texture, out source))
                        return Fail("runtime source pixels are unavailable", out error);
                    int width = texture.width;
                    int height = texture.height;
                    // Sources larger than the chosen tile are decimated into
                    // the whole slice; smaller sources keep the repeat-padding
                    // layout and use a sub-tile SamplingScale.
                    bool decimateX = width > dimension;
                    bool decimateY = height > dimension;
                    int stepX = decimateX ? Math.Max(1, (width + dimension - 1) / dimension) : 1;
                    int stepY = decimateY ? Math.Max(1, (height + dimension - 1) / dimension) : 1;
                    for (int y = 0; y < dimension; y++)
                    {
                        int sourceY = decimateY
                            ? Math.Min(height - 1, y * stepY)
                            : y % height;
                        int row = y * dimension;
                        for (int x = 0; x < dimension; x++)
                        {
                            int sourceX = decimateX
                                ? Math.Min(width - 1, x * stepX)
                                : x % width;
                            tiled[row + x] = source[sourceY * width + sourceX];
                        }
                    }
                    textureArray.SetPixels32(tiled, slice, 0);
                }
                textureArray.Apply(true, false);

                Shader shader = Shader.Find(PortableRuntimeV2CombinedModelsAtlasCatalog.ArrayShaderName);
                if (shader == null || !shader.isSupported)
                    return Fail("the production RDB Array shader is unavailable", out error);
                material = new Material(shader);
                material.name = "RuntimeRdbCombinedModelsArrayMaterial_" + pageIndex;
                material.SetTexture("_AtlasArray", textureArray);
                material.SetVector("_ArraySize", new Vector4(
                    descriptor.ArrayWidth,
                    descriptor.ArrayHeight,
                    1f / descriptor.ArrayWidth,
                    1f / descriptor.ArrayHeight));
                material.SetFloat("_AtlasMipCount", descriptor.MipCount);
                material.renderQueue = 2000;
                if (!owner.ValidateLoadedPageResources(pageIndex, textureArray, material, out error))
                    return false;

                textureArray.hideFlags = HideFlags.HideAndDontSave;
                material.hideFlags = HideFlags.HideAndDontSave;
                retained = true;
                return true;
            }
            catch (Exception exception)
            {
                error = "runtime RDB Array page failed: " + exception.GetType().Name + ": " + exception.Message;
                state.Failure = error;
                return false;
            }
            finally
            {
                if (!retained)
                {
                    DestroyAsset(material);
                    DestroyAsset(textureArray);
                    material = null;
                    textureArray = null;
                }
            }
        }

        /// <summary>
        /// Decodes a compressed, CPU-unreadable source texture through a
        /// temporary sRGB RenderTexture. The returned pixels keep the source
        /// origin (bottom-left) so the array slice matches stock sampling.
        /// </summary>
        private static bool TryReadSourcePixels(Texture2D texture, out Color32[] pixels)
        {
            pixels = null;
            RenderTexture temporary = null;
            Texture2D reader = null;
            RenderTexture previous = RenderTexture.active;
            try
            {
                temporary = RenderTexture.GetTemporary(
                    texture.width,
                    texture.height,
                    0,
                    RenderTextureFormat.ARGB32,
                    RenderTextureReadWrite.sRGB);
                Graphics.Blit(texture, temporary);
                RenderTexture.active = temporary;
                reader = new Texture2D(
                    texture.width, texture.height, TextureFormat.RGBA32, false, false);
                reader.ReadPixels(new Rect(0, 0, texture.width, texture.height), 0, 0, false);
                reader.Apply(false, false);
                pixels = reader.GetPixels32();
                return pixels != null && pixels.Length == texture.width * texture.height;
            }
            catch (Exception)
            {
                pixels = null;
                return false;
            }
            finally
            {
                RenderTexture.active = previous;
                if (reader != null)
                    UnityEngine.Object.Destroy(reader);
                if (temporary != null)
                    RenderTexture.ReleaseTemporary(temporary);
            }
        }

        /// <summary>
        /// Releases the runtime manifest and the source-texture slices it
        /// pins once no page lease is active. Called after a dungeon has been
        /// torn down so the exterior does not retain the dungeon manifest.
        /// Returns false when there is nothing to release or a lease is live.
        /// </summary>
        internal static bool TryClearWhenUnused(out int pageCount, out int sliceCount)
        {
            pageCount = ActivePageCount;
            sliceCount = ActiveSliceCount;
            if (!prepared)
                return false;
            if (PortableRuntimeV2RdbArrayPageResourceCache.ActiveOwnerCount > 0)
                return false;
            Clear();
            return true;
        }

        private static void Clear()
        {
            if (manifest != null)
            {
                if (Application.isPlaying)
                    UnityEngine.Object.Destroy(manifest);
                else
                    UnityEngine.Object.DestroyImmediate(manifest);
            }
            manifest = null;
            pages = null;
            pageArrayDimension = 0;
            prepared = false;
            pageBudgetUnavailable = false;
            lastRequiredPageBytes = 0;
            lastPageBudgetBytes = 0;
            activeDungeonInstanceId = 0;
            lastBlockCount = 0;
            lastSlotCount = 0;
            lastSkippedBlockCount = 0;
        }

        private static void DestroyAsset(UnityEngine.Object asset)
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
            catch (Exception)
            {
            }
        }

        private static void ComputeTextureIdentityHashes(
            Texture2D texture,
            out ulong contentHash,
            out ulong mipChainHash)
        {
            unchecked
            {
                ulong hash = 14695981039346656037UL;
                hash = (hash ^ (uint)texture.GetInstanceID()) * 1099511628211UL;
                hash = (hash ^ (uint)texture.width) * 1099511628211UL;
                hash = (hash ^ (uint)texture.height) * 1099511628211UL;
                hash = (hash ^ (uint)texture.mipmapCount) * 1099511628211UL;
                hash = (hash ^ (uint)texture.format) * 1099511628211UL;
                hash = (hash ^ (uint)texture.graphicsFormat) * 1099511628211UL;
                hash = (hash ^ (texture.isDataSRGB ? 1u : 0u)) * 1099511628211UL;
                contentHash = hash == 0 ? 1UL : hash;
                mipChainHash = (hash ^ 0x9E3779B97F4A7C15UL) * 1099511628211UL;
                if (mipChainHash == 0)
                    mipChainHash = 1UL;
            }
        }

        private static ulong ComputePageHash(int pageIndex, PageKey key, List<Texture2D> slices)
        {
            unchecked
            {
                ulong hash = 14695981039346656037UL;
                hash = (hash ^ (uint)pageIndex) * 1099511628211UL;
                hash = (hash ^ (uint)key.MipCount) * 1099511628211UL;
                hash = (hash ^ key.CompatibilityHash) * 1099511628211UL;
                for (int i = 0; i < slices.Count; i++)
                    hash = (hash ^ (uint)(slices[i] == null ? 0 : slices[i].GetInstanceID())) * 1099511628211UL;
                return hash == 0 ? 1UL : hash;
            }
        }

        private static string PageSuffix(int pageIndex)
        {
            return pageIndex.ToString("D3", CultureInfo.InvariantCulture);
        }

        private static int FloatBits(float value)
        {
            return BitConverter.ToInt32(BitConverter.GetBytes(value), 0);
        }

        private static bool Fail(string message, out string error)
        {
            error = message;
            return false;
        }
    }
}
