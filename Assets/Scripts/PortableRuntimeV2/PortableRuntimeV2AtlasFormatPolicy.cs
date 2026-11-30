using System;
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    /// <summary>
    /// Dormant, environment-gated format policy for runtime-built texture
    /// atlases (billboards, flats, mobile units).
    ///
    /// TextureReader.GetTexture2DAtlas always creates its atlas surface as
    /// ARGB32 (32 bits per pixel, plus mips), even though the cooked ASTC pack
    /// already serves level textures. Every archived sprite set therefore costs
    /// four to sixteen times what the same pixels cost in the RMB pack.
    ///
    /// DFU_ATLAS_FORMAT=stock      stock ARGB32 (default, no behaviour change)
    /// DFU_ATLAS_FORMAT=rgba4444   half the bytes, 4-bit alpha and channels
    /// DFU_ATLAS_FORMAT=compress   ask Unity to compress each packed atlas and
    ///                             log the resulting format; stock on failure
    /// DFU_ATLAS_FORMAT_PROBE=1    log what Texture2D.Compress yields on this
    ///                             GLES3 stack without touching any atlas
    ///
    /// Compress mode is self-protecting: the startup probe records the format
    /// Unity produces, and DXT/BC output disables compression for the process
    /// because Mali cannot sample those formats. The probe allocates one
    /// 256x256 texture for a few milliseconds and is otherwise inert.
    /// </summary>
    public static class PortableRuntimeV2AtlasFormatPolicy
    {
        public const string EnvironmentVariable = "DFU_ATLAS_FORMAT";
        public const string ProbeVariable = "DFU_ATLAS_FORMAT_PROBE";

        private const string LogPrefix = "[PRV2 ATLASFMT] ";

        public enum Mode
        {
            Stock,
            Rgba4444,
            Compress,
        }

        static bool initialized;
        static Mode mode = Mode.Compress;
        static string configured = string.Empty;
        static bool probeInstalled;
        static bool probeRan;
        static bool compressSupported = true;
        static bool failureLogged;

        public static Mode CurrentMode
        {
            get { EnsureInitialized(); return mode; }
        }

        public static bool CompressAtlases
        {
            get { EnsureInitialized(); return mode == Mode.Compress && compressSupported; }
        }

        /// <summary>
        /// Packing must leave the atlas readable while Compress() reads its
        /// pixels. Every other mode keeps the stock non-readable pack.
        /// </summary>
        public static bool RequiresReadablePack
        {
            get { EnsureInitialized(); return mode == Mode.Compress && compressSupported; }
        }

        public static SupportedAlphaTextureFormats EffectiveAlphaFormat(
            SupportedAlphaTextureFormats stock)
        {
            EnsureInitialized();
            if (mode == Mode.Rgba4444)
                return SupportedAlphaTextureFormats.RGBA444;
            return PortableRuntimeV2TextureMemoryPolicy.EffectiveAlphaFormat(stock);
        }

        /// <summary>
        /// Applies the configured format to one packed atlas. Stock leaves the
        /// surface untouched. Returns true only when the surface was compressed
        /// and the system copy released.
        /// </summary>
        public static bool Apply(Texture2D texture, int archive, string role)
        {
            EnsureInitialized();
            if (mode != Mode.Compress || texture == null)
                return false;

            if (!compressSupported)
                return false;

            string before = Describe(texture);
            TextureFormat beforeFormat = texture.format;
            if (IsCompressedFormat(beforeFormat))
                return false;

            float started = Time.realtimeSinceStartup;
            try
            {
                texture.Compress(false);
            }
            catch (Exception)
            {
            }
            float elapsedMs = (Time.realtimeSinceStartup - started) * 1000f;

            TextureFormat afterFormat = texture.format;
            bool compressed = afterFormat != beforeFormat && IsCompressedFormat(afterFormat);

            if (!compressed)
            {
                // Keep the surface usable, but never leave the readable system
                // copy behind just because compression was refused.
                try { texture.Apply(false, true); }
                catch (Exception) { }

                if (!failureLogged)
                {
                    failureLogged = true;
                    Debug.LogWarning(LogPrefix + "compress refused archive=" +
                        archive.ToString() + " role=" + role + " kept=" + before);
                }
                return false;
            }

            try { texture.Apply(false, true); }
            catch (Exception) { }

            Debug.Log(LogPrefix + "compressed archive=" + archive.ToString() +
                " role=" + role + " before=" + before + " after=" + Describe(texture) +
                " ms=" + elapsedMs.ToString("F0") +
                " t=" + started.ToString("F1"));
            return true;
        }

        static string Describe(Texture2D texture)
        {
            if (texture == null)
                return "null";
            long bytes = PortableRuntimeV2TextureByteEstimator.Estimate(texture);
            return texture.width.ToString() + "x" + texture.height.ToString() +
                " format=" + texture.format.ToString() +
                " kb=" + (bytes / 1024L).ToString();
        }

        static void EnsureInitialized()
        {
            if (initialized)
                return;
            initialized = true;

            string value;
            try
            {
                value = Environment.GetEnvironmentVariable(EnvironmentVariable);
            }
            catch (Exception)
            {
                return;
            }

            if (!string.IsNullOrEmpty(value))
            {
                configured = value.Trim().ToLowerInvariant();
                if (configured == "rgba4444" || configured == "4444" || configured == "bit16")
                    mode = Mode.Rgba4444;
                else if (configured == "compress" || configured == "compressed")
                    mode = Mode.Compress;
                else if (configured == "stock" || configured == "0" || configured == "off")
                    mode = Mode.Stock;
            }

            Debug.Log(LogPrefix + "requested=" +
                (configured.Length == 0 ? "stock" : configured) +
                " active=" + mode.ToString());
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void InstallProbe()
        {
            if (probeInstalled)
                return;
            probeInstalled = true;

            EnsureInitialized();
            if (mode != Mode.Compress && !IsVariable(ProbeVariable, "1"))
                return;

            RunProbe();
        }

        static void RunProbe()
        {
            if (probeRan)
                return;
            probeRan = true;

            Texture2D probe = null;
            try
            {
                probe = new Texture2D(256, 256, TextureFormat.ARGB32, true);
                Color32[] pixels = new Color32[256 * 256];
                for (int y = 0; y < 256; y++)
                {
                    for (int x = 0; x < 256; x++)
                    {
                        pixels[y * 256 + x] = new Color32(
                            (byte)x, (byte)y, (byte)(x ^ y), (byte)(255 - (y >> 1)));
                    }
                }
                probe.SetPixels32(pixels);
                probe.Apply(true, false);

                string before = Describe(probe);
                TextureFormat beforeFormat = probe.format;
                try { probe.Compress(false); }
                catch (Exception) { }
                TextureFormat afterFormat = probe.format;
                bool result = afterFormat != beforeFormat && IsCompressedFormat(afterFormat);
                string after = Describe(probe);
                Debug.Log(LogPrefix + "probe result=" + result + " before=" + before + " after=" + after);

                if (result && IsDesktopOnlyFormat(probe.format))
                {
                    compressSupported = false;
                    Debug.LogWarning(LogPrefix + "compress disabled: " + probe.format.ToString() +
                        " cannot be sampled by a Mali GLES3 device");
                }
                else if (!result)
                {
                    compressSupported = false;
                    Debug.LogWarning(LogPrefix + "compress unavailable: Unity left the surface at " +
                        probe.format.ToString());
                }
            }
            catch (Exception exception)
            {
                compressSupported = false;
                Debug.LogWarning(LogPrefix + "probe failed: " + exception.Message);
            }
            finally
            {
                if (probe != null)
                    UnityEngine.Object.Destroy(probe);
            }
        }

        static bool IsDesktopOnlyFormat(TextureFormat format)
        {
            switch (format)
            {
                case TextureFormat.DXT1:
                case TextureFormat.DXT1Crunched:
                case TextureFormat.DXT5:
                case TextureFormat.DXT5Crunched:
                case TextureFormat.BC4:
                case TextureFormat.BC5:
                case TextureFormat.BC6H:
                case TextureFormat.BC7:
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>
        /// Formats Unity's runtime compressor can produce. Anything else means
        /// the surface stayed uncompressed and no win was obtained.
        /// </summary>
        static bool IsCompressedFormat(TextureFormat format)
        {
            switch (format)
            {
                case TextureFormat.DXT1:
                case TextureFormat.DXT1Crunched:
                case TextureFormat.DXT5:
                case TextureFormat.DXT5Crunched:
                case TextureFormat.BC4:
                case TextureFormat.BC5:
                case TextureFormat.BC6H:
                case TextureFormat.BC7:
                case TextureFormat.ETC_RGB4:
                case TextureFormat.ETC2_RGB:
                case TextureFormat.ETC2_RGBA1:
                case TextureFormat.ETC2_RGBA8:
                case TextureFormat.EAC_R:
                case TextureFormat.EAC_R_SIGNED:
                case TextureFormat.EAC_RG:
                case TextureFormat.EAC_RG_SIGNED:
                case TextureFormat.ASTC_4x4:
                case TextureFormat.ASTC_5x5:
                case TextureFormat.ASTC_6x6:
                case TextureFormat.ASTC_8x8:
                case TextureFormat.ASTC_10x10:
                case TextureFormat.ASTC_12x12:
                    return true;
                default:
                    return false;
            }
        }

        static bool IsVariable(string name, string expected)
        {
            try
            {
                return string.Equals(
                    Environment.GetEnvironmentVariable(name),
                    expected,
                    StringComparison.Ordinal);
            }
            catch (Exception)
            {
                return false;
            }
        }
    }
}
