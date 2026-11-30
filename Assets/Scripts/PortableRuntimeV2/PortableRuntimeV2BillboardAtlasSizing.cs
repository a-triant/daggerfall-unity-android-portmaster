using System;
using System.Globalization;
using UnityEngine;

// Root namespace on purpose: DaggerfallBillboardBatch.cs only imports
// DaggerfallWorkshop.PortableRuntimeV2 under editor/development defines, so a
// class in the nested namespace would not compile in the release player.
// PortableRuntimeV2RK3326Profile already lives in the root namespace for the
// same reason.
namespace DaggerfallWorkshop
{
    /// <summary>
    /// Billboard atlas sizing, enabled by default, plus a dormant diagnostic
    /// probe (DFU_BILLBOARD_ATLAS_PROBE=1).
    ///
    /// TextureReader.GetTextureAtlas allocates Texture2D(atlasMaxSize,
    /// atlasMaxSize) BEFORE calling PackTextures, and PackTextures packs into the
    /// texture it is given. It never shrinks that texture. With atlasMaxSize =
    /// 2048 every atlas material therefore holds a full 2048x2048 surface even
    /// when the sprites would fit in 256x256.
    ///
    /// ResolveAtlasSize picks the smallest power-of-two side whose area covers
    /// the padded sprite area with slack, capped at the requested maximum.
    /// TextureReader then packs; if any sprite came back scaled, HasDownscale
    /// detects it, the small atlas is destroyed and the archive is repacked at
    /// the requested maximum. The fallback keeps visual quality identical for
    /// archives that do not fit, while small archives keep the memory win.
    ///
    /// DFU_BILLBOARD_ATLAS_DYNAMIC=0 restores the stock full-size atlas path.
    /// </summary>
    public static class PortableRuntimeV2BillboardAtlasSizing
    {
        public const string EnableVariable = "DFU_BILLBOARD_ATLAS_DYNAMIC";
        public const string ProbeVariable = "DFU_BILLBOARD_ATLAS_PROBE";
        public const bool DefaultEnabled = true;
        private const string LogPrefix = "[PRV2 BATLAS] ";
        private const int MinimumSide = 128;

        private static readonly bool enabled = !IsVariable(EnableVariable, "0");
        private static readonly bool probeEnabled = IsVariable(ProbeVariable, "1");

        public static bool Enabled { get { return enabled; } }
        public static bool ProbeEnabled { get { return probeEnabled; } }

        /// <summary>
        /// Atlas side to allocate for these sprites. Returns maxSize unchanged
        /// when the sizer is disabled or the archive is too small to matter.
        /// </summary>
        public static int ResolveAtlasSize(Texture2D[] sprites, int padding, int maxSize)
        {
            if (!enabled || sprites == null || sprites.Length == 0 || maxSize < MinimumSide)
                return maxSize;

            long area = 0;
            int counted = 0;
            for (int i = 0; i < sprites.Length; i++)
            {
                Texture2D sprite = sprites[i];
                if (sprite == null)
                    continue;
                long w = (long)sprite.width + 2L * padding;
                long h = (long)sprite.height + 2L * padding;
                if (w < 1L)
                    w = 1L;
                if (h < 1L)
                    h = 1L;
                area += w * h;
                counted++;
            }
            if (counted == 0)
                return maxSize;

            // 1.5x slack absorbs bin-packing losses; the padded area alone is
            // far too optimistic for a shelf or maxrects packer.
            area = area + area / 2L;

            int side = MinimumSide;
            while ((long)side * side < area && side < maxSize)
                side <<= 1;
            if (side > maxSize)
                side = maxSize;
            return side;
        }

        /// <summary>
        /// True when PackTextures scaled at least one sprite below its source
        /// dimensions. The caller must repack at the requested maximum.
        /// </summary>
        public static bool HasDownscale(int atlasSize, Texture2D[] sprites, Rect[] rects)
        {
            if (atlasSize <= 0 || sprites == null || rects == null)
                return false;
            try
            {
                int count = Math.Min(sprites.Length, rects.Length);
                for (int i = 0; i < count; i++)
                {
                    Texture2D sprite = sprites[i];
                    if (sprite == null)
                        continue;
                    long packedW = (long)(rects[i].width * atlasSize + 0.5f);
                    long packedH = (long)(rects[i].height * atlasSize + 0.5f);
                    if (packedW + 1L < sprite.width || packedH + 1L < sprite.height)
                        return true;
                }
            }
            catch
            {
                return true;
            }
            return false;
        }

        /// <summary>
        /// Logs a packed atlas only when the diagnostic probe is enabled or a
        /// downscale survived the fallback. A downscale is always visible.
        /// </summary>
        public static void VerifyNoDownscale(int archive, int atlasSize, Texture2D[] sprites, Rect[] rects)
        {
            if (sprites == null || rects == null)
                return;
            try
            {
                int scaled = 0;
                long worstPacked = 0;
                long worstSource = 0;
                int count = Math.Min(sprites.Length, rects.Length);
                for (int i = 0; i < count; i++)
                {
                    Texture2D sprite = sprites[i];
                    if (sprite == null)
                        continue;
                    long packedW = (long)(rects[i].width * atlasSize + 0.5f);
                    long packedH = (long)(rects[i].height * atlasSize + 0.5f);
                    if (packedW + 1L < sprite.width || packedH + 1L < sprite.height)
                    {
                        if (packedW > worstPacked)
                        {
                            worstPacked = packedW;
                            worstSource = sprite.width;
                        }
                        scaled++;
                    }
                }

                if (!probeEnabled && scaled == 0)
                    return;

                Debug.Log(LogPrefix + "archive=" + archive.ToString(CultureInfo.InvariantCulture) +
                    " atlas=" + atlasSize.ToString(CultureInfo.InvariantCulture) +
                    " sprites=" + count.ToString(CultureInfo.InvariantCulture) +
                    " downscaled=" + scaled.ToString(CultureInfo.InvariantCulture) +
                    (scaled > 0
                        ? " worstPacked=" + worstPacked.ToString(CultureInfo.InvariantCulture) +
                          " worstSource=" + worstSource.ToString(CultureInfo.InvariantCulture)
                        : string.Empty));
            }
            catch
            {
            }
        }

        /// <summary>
        /// One bounded line per billboard archive when the diagnostic probe is
        /// enabled. Never changes the atlas.
        /// </summary>
        public static void LogArchive(int archive, int requestedMax, CachedMaterial cached)
        {
            if (!probeEnabled)
                return;
            try
            {
                long area = 0;
                int sprites = 0;
                if (cached.recordSizes != null && cached.atlasFrameCounts != null)
                {
                    int count = Math.Min(cached.recordSizes.Length, cached.atlasFrameCounts.Length);
                    for (int i = 0; i < count; i++)
                    {
                        int frames = cached.atlasFrameCounts[i];
                        if (frames < 1)
                            frames = 1;
                        long w = (long)cached.recordSizes[i].x + 8L;
                        long h = (long)cached.recordSizes[i].y + 8L;
                        area += w * h * frames;
                        sprites += frames;
                    }
                }

                Texture atlas = cached.material != null ? cached.material.mainTexture : null;
                Debug.Log(LogPrefix + "archive=" + archive.ToString(CultureInfo.InvariantCulture) +
                    " requestedMax=" + requestedMax.ToString(CultureInfo.InvariantCulture) +
                    " actual=" + (atlas != null
                        ? atlas.width.ToString(CultureInfo.InvariantCulture) + "x" +
                          atlas.height.ToString(CultureInfo.InvariantCulture)
                        : "?") +
                    " sprites=" + sprites.ToString(CultureInfo.InvariantCulture) +
                    " paddedAreaKpx=" + (area / 1024L).ToString(CultureInfo.InvariantCulture) +
                    " areaSide=" + SmallestPowerOfTwo(area).ToString(CultureInfo.InvariantCulture));
            }
            catch
            {
            }
        }

        /// <summary>
        /// Smallest power-of-two square side whose area covers area. A lower
        /// bound for a real 2D packer, never an upper bound.
        /// </summary>
        public static int SmallestPowerOfTwo(long area)
        {
            int side = 16;
            while ((long)side * side < area && side < 4096)
                side <<= 1;
            return side;
        }

        private static bool IsVariable(string name, string expected)
        {
            try
            {
                return string.Equals(
                    Environment.GetEnvironmentVariable(name),
                    expected,
                    StringComparison.Ordinal);
            }
            catch
            {
                return false;
            }
        }
    }
}
