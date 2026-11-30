using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    /// <summary>
    /// Dormant, environment-gated ASTC probe and texture override.
    ///
    /// DFU_TEXTURE_ASTC_PROBE=1      loads &lt;cache&gt;/manifest.json (6x6)
    /// DFU_TEXTURE_ASTC_PROBE=6x6    same as 1
    /// DFU_TEXTURE_ASTC_PROBE=8x8    loads &lt;cache&gt;/manifest.8x8.json
    /// DFU_TEXTURE_CACHE_DIR=&lt;dir&gt;  external texture cache directory
    ///
    /// The cache directory is authoritative and must contain the manifest plus
    /// its blob files. Nothing is embedded in the APK. Without the variable the
    /// probe looks under the future production default
    /// &lt;persistentDataPath&gt;/PortableRuntimeV2/DeviceCache/Textures.
    ///
    /// Only keys present in the manifest are overridden; every missing key,
    /// validation failure, or load error falls back to the stock CIF path.
    /// </summary>
    public static class PortableRuntimeV2AstcProbe
    {
        public const string EnvironmentVariable = "DFU_TEXTURE_ASTC_PROBE";
        public const string CacheDirectoryVariable = "DFU_TEXTURE_CACHE_DIR";
        public const string MissLogVariable = "DFU_TEXTURE_ASTC_LOG_MISSES";

        public const string DefaultRelativeCache = "PortableRuntimeV2/DeviceCache/Textures";
        const string DefaultManifestName = "manifest.json";

        [Serializable]
        public class Manifest
        {
            public int version;
            public string tool;
            public string toolVersion;
            public string blockSize;
            public string quality;
            public Entry[] entries;
        }

        [Serializable]
        public class Entry
        {
            public int archive;
            public int record;
            public int frame;
            public int width;
            public int height;
            public int mips;
            public string format;
            public string file;
            public int bytes;
        }

        static bool initialized;
        static bool enabled;
        static string blockSize = "6x6";
        static string root = string.Empty;
        static Dictionary<int, Entry> entries;
        static Dictionary<int, byte[]> blobs;

        /// <summary>
        /// Drops the cached decode blobs of the current location. Registered in
        /// the world scope so a covered transition releases them with everything
        /// else, instead of leaving them for the process lifetime.
        /// </summary>
        internal static int DropCachedBlobs()
        {
            int count = blobs == null ? 0 : blobs.Count;
            if (blobs != null)
                blobs.Clear();
            return count;
        }
        internal static int CachedBlobCount { get { return blobs == null ? 0 : blobs.Count; } }
        internal static long CachedBlobBytes
        {
            get
            {
                long total = 0;
                if (blobs != null)
                    foreach (byte[] blob in blobs.Values)
                        if (blob != null)
                            total += blob.Length;
                return total;
            }
        }
        static int overrideCount;
        static long overrideBytes;
        static long manifestBytes;
        static bool receiptLogged;
        static bool logMisses;
        static HashSet<long> loggedMissKeys;
        static int missLogCount;
        const int MaxMissLogs = 32;
        static bool packMode;
        static bool packEnvironmentOverride;
        static string packRoot;

        /// <summary>
        /// True only when DFU_TEXTURE_ASTC_PROBE enabled a valid manifest.
        /// </summary>
        public static bool IsEnabled
        {
            get { EnsureInitialized(); return enabled; }
        }

        /// <summary>
        /// Attempts to build the albedo texture for a key from the cooked ASTC
        /// blob. Returns null when the key is not covered or the probe is off.
        /// </summary>
        public static Texture2D TryCreateOverride(GetTextureSettings settings, bool isSpectral)
        {
            EnsureInitialized();
            if (!enabled)
                return null;
            if (isSpectral)
            {
                LogMiss(settings, "spectral");
                return null;
            }
            if (settings.stayReadable)
            {
                LogMiss(settings, "stayReadable");
                return null;
            }
            // World geometry requests opaque textures with alphaIndex == -1.
            // Transparent cutouts (alphaIndex >= 0) stay on the stock path.
            if (settings.alphaIndex != -1)
            {
                LogMiss(settings, "alphaIndex" + settings.alphaIndex.ToString(CultureInfo.InvariantCulture));
                return null;
            }

            if (packMode)
            {
                // The persistent device setting governs the packed overrides.
                // An explicit environment mode still wins for lab runs.
                if (!IsPackRuntimeEnabled())
                    return null;
                return TryCreatePackOverride(settings);
            }

            int key = MakeKey(settings.archive, settings.record, settings.frame);
            Entry entry;
            if (!entries.TryGetValue(key, out entry))
            {
                LogMiss(settings, "not-cooked");
                return null;
            }

            TextureFormat format;
            if (!TryParseFormat(entry.format, out format))
            {
                DisableOnce("bad-format key=" + KeyText(settings.archive, settings.record, settings.frame));
                return null;
            }

            int expectedBytes;
            if (!TryComputeExpectedBytes(entry, out expectedBytes))
            {
                DisableOnce("bad-size key=" + KeyText(settings.archive, settings.record, settings.frame));
                return null;
            }

            byte[] blob = LoadBlob(key, entry);
            if (blob == null)
                return null;
            if (blob.Length != expectedBytes)
            {
                DisableOnce("size-mismatch key=" + KeyText(settings.archive, settings.record, settings.frame) +
                    " expected=" + expectedBytes + " actual=" + blob.Length);
                return null;
            }

            Texture2D texture = null;
            try
            {
                texture = new Texture2D(entry.width, entry.height, format, entry.mips > 1);
                texture.LoadRawTextureData(blob);
                texture.Apply(false, true);
            }
            catch (Exception ex)
            {
                if (texture != null)
                    DestroyObject(texture);
                DisableOnce("create-failed key=" + KeyText(settings.archive, settings.record, settings.frame) + " " + ex.GetType().Name + ":" + ex.Message);
                return null;
            }

            if (texture == null)
            {
                DisableOnce("not-created key=" + KeyText(settings.archive, settings.record, settings.frame));
                return null;
            }

            overrideCount++;
            overrideBytes += blob.Length;
            Debug.Log("[DFU_TEXTURE_ASTC] override key=" + KeyText(settings.archive, settings.record, settings.frame) +
                " created=true" +
                " format=" + texture.format +
                " graphicsFormat=" + texture.graphicsFormat +
                " size=" + entry.width + "x" + entry.height +
                " mips=" + texture.mipmapCount +
                " bytes=" + blob.Length +
                " total=" + overrideCount + "/" + entries.Count);

            if (!receiptLogged && overrideCount >= entries.Count)
            {
                receiptLogged = true;
                long stockBytes = ComputeStockBytes(entries.Values);
                Debug.Log("[DFU_TEXTURE_ASTC] receipt overridden=" + overrideCount + "/" + entries.Count +
                    " compressedBytes=" + overrideBytes +
                    " manifestBytes=" + manifestBytes +
                    " stockBytes=" + stockBytes +
                    " savedBytes=" + (stockBytes - overrideBytes) +
                    " block=" + blockSize +
                    " root=" + root);
            }

            return texture;
        }

        static Texture2D TryCreatePackOverride(GetTextureSettings settings)
        {
            uint key = (uint)MakeKey(settings.archive, settings.record, settings.frame);
            PortableRuntimeV2TexturePackStore.TextureBlob blob;
            string error;
            if (!PortableRuntimeV2TexturePackStore.TryRead(packRoot, key, out blob, out error))
            {
                LogMiss(settings, "pack-miss");
                return null;
            }

            TextureFormat format;
            if (blob.Format == PortableRuntimeV2TexturePackStore.Format.Astc6x6)
                format = TextureFormat.ASTC_6x6;
            else if (blob.Format == PortableRuntimeV2TexturePackStore.Format.Astc8x8)
                format = TextureFormat.ASTC_8x8;
            else if (blob.Format == PortableRuntimeV2TexturePackStore.Format.Astc12x12)
                format = TextureFormat.ASTC_12x12;
            else
            {
                LogMiss(settings, "pack-format");
                return null;
            }

            Texture2D texture = null;
            try
            {
                texture = new Texture2D(blob.Width, blob.Height, format, blob.Mips > 1);
                texture.LoadRawTextureData(blob.Data);
                texture.Apply(false, true);
            }
            catch (Exception ex)
            {
                if (texture != null)
                    DestroyObject(texture);
                Debug.LogWarning("[DFU_TEXTURE_ASTC] pack create-failed key=" +
                    KeyText(settings.archive, settings.record, settings.frame) + " " +
                    ex.GetType().Name + ":" + ex.Message);
                return null;
            }

            overrideCount++;
            overrideBytes += blob.Data.Length;
            Debug.Log("[DFU_TEXTURE_ASTC] override key=" + KeyText(settings.archive, settings.record, settings.frame) +
                " created=true pack=true" +
                " format=" + texture.format +
                " graphicsFormat=" + texture.graphicsFormat +
                " size=" + blob.Width + "x" + blob.Height +
                " mips=" + texture.mipmapCount +
                " bytes=" + blob.Data.Length +
                " total=" + overrideCount);
            return texture;
        }

        static void EnsureInitialized()
        {
            if (initialized)
                return;
            initialized = true;

            string configured;
            try
            {
                configured = Environment.GetEnvironmentVariable(EnvironmentVariable);
            }
            catch (Exception)
            {
                return;
            }

            if (string.IsNullOrEmpty(configured))
            {
                // No environment override: the packed cache stays available and
                // the persistent "ASTC textures" setting decides per texture.
                EnablePackFromSettings();
                return;
            }

            configured = configured.Trim().ToLowerInvariant();
            if (configured == "0" || configured == "false" || configured == "off")
                return;

            if (configured == "pack" || configured == "pack6x6" || configured == "pack8x8")
            {
                packEnvironmentOverride = true;
                packMode = true;
                blockSize = configured == "pack8x8" ? "8x8" : "6x6";
                try
                {
                    packRoot = Path.Combine(
                        PortableRuntimeV2DeviceOptimizationSettings.CacheRoot,
                        "RuntimeCookerPoc", "v2");
                }
                catch (Exception ex)
                {
                    DisableOnce("pack-root " + ex.GetType().Name + ":" + ex.Message);
                    return;
                }
                enabled = true;
                loggedMissKeys = new HashSet<long>();
                logMisses = ReadSwitch(MissLogVariable);
                Debug.Log("[DFU_TEXTURE_ASTC] enabled pack=true block=" + blockSize +
                    " root=" + packRoot + " logMisses=" + logMisses);
                LogSupport();
                return;
            }

            if (configured == "1" || configured == "true" || configured == "on")
                blockSize = "6x6";
            else if (configured == "6x6" || configured == "8x8")
                blockSize = configured;
            else
            {
                DisableOnce("unknown-mode " + configured);
                return;
            }

            try
            {
                root = ResolveRoot();
                string manifestPath = ResolveManifestPath(root, blockSize);
                string json = File.ReadAllText(manifestPath);
                Manifest manifest = JsonUtility.FromJson<Manifest>(json);
                if (manifest == null || manifest.entries == null || manifest.entries.Length == 0)
                {
                    DisableOnce("empty-manifest " + manifestPath);
                    return;
                }
                if (manifest.version != 1)
                {
                    DisableOnce("manifest-version " + manifest.version + " " + manifestPath);
                    return;
                }

                entries = new Dictionary<int, Entry>(manifest.entries.Length);
                blobs = new Dictionary<int, byte[]>(manifest.entries.Length);
                manifestBytes = 0;
                for (int i = 0; i < manifest.entries.Length; i++)
                {
                    Entry entry = manifest.entries[i];
                    entries[MakeKey(entry.archive, entry.record, entry.frame)] = entry;
                    manifestBytes += entry.bytes;
                }

                enabled = true;
                loggedMissKeys = new HashSet<long>();
                logMisses = ReadSwitch(MissLogVariable);
                Debug.Log("[DFU_TEXTURE_ASTC] enabled block=" + blockSize +
                    " quality=" + manifest.quality +
                    " tool=" + manifest.tool + "-" + manifest.toolVersion +
                    " entries=" + entries.Count +
                    " compressedBytes=" + manifestBytes +
                    " logMisses=" + logMisses +
                    " manifest=" + manifestPath);

                LogSupport();
            }
            catch (Exception ex)
            {
                DisableOnce("load-failed " + ex.GetType().Name + ":" + ex.Message);
            }
        }

        /// <summary>
        /// Makes the packed cache available without forcing it on. The
        /// persistent device setting is then evaluated per texture, so turning
        /// it off returns every newly created texture to the stock path.
        /// </summary>
        static void EnablePackFromSettings()
        {
            packMode = true;
            blockSize = "6x6";
            try
            {
                packRoot = Path.Combine(
                    PortableRuntimeV2DeviceOptimizationSettings.CacheRoot,
                    "RuntimeCookerPoc", "v2");
            }
            catch (Exception ex)
            {
                DisableOnce("pack-root " + ex.GetType().Name + ":" + ex.Message);
                return;
            }
            enabled = true;
            loggedMissKeys = new HashSet<long>();
            logMisses = ReadSwitch(MissLogVariable);
            Debug.Log("[DFU_TEXTURE_ASTC] pack ready setting=" +
                PortableRuntimeV2DeviceOptimizationSettings.AstcTexturesEnabled +
                " root=" + packRoot + " logMisses=" + logMisses);
            LogSupport();
        }

        static bool IsPackRuntimeEnabled()
        {
            if (packEnvironmentOverride)
                return true;
            return PortableRuntimeV2DeviceOptimizationSettings.AstcTexturesEnabled;
        }

        static void LogSupport()
        {
            bool astc6 = SystemInfo.SupportsTextureFormat(TextureFormat.ASTC_6x6);
            bool astc8 = SystemInfo.SupportsTextureFormat(TextureFormat.ASTC_8x8);
            bool astc12 = SystemInfo.SupportsTextureFormat(TextureFormat.ASTC_12x12);
            Debug.Log("[DFU_TEXTURE_ASTC] support ASTC_6x6=" + astc6 +
                " ASTC_8x8=" + astc8 +
                " ASTC_12x12=" + astc12 +
                " maxTextureSize=" + SystemInfo.maxTextureSize +
                " graphics=" + SystemInfo.graphicsDeviceName +
                " api=" + SystemInfo.graphicsDeviceType +
                " version=" + SystemInfo.graphicsDeviceVersion);

            Texture2DArray array = null;
            try
            {
                int block = BlockSize(blockSize);
                array = new Texture2DArray(block, block, 2, TextureFormat.ASTC_6x6, false, false);
                Debug.Log("[DFU_TEXTURE_ASTC] texture2darray created=true format=" + array.format +
                    " graphicsFormat=" + array.graphicsFormat +
                    " isReadable=" + array.isReadable +
                    " size=" + array.width + "x" + array.height + "x" + array.depth +
                    " requested=ASTC_6x6");
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[DFU_TEXTURE_ASTC] texture2darray-failed " + ex.GetType().Name + ":" + ex.Message);
            }
            finally
            {
                if (array != null)
                    DestroyObject(array);
            }

            Texture2D texture = null;
            try
            {
                int block = BlockSize(blockSize);
                byte[] blockData = new byte[16];
                texture = new Texture2D(block, block, TextureFormat.ASTC_6x6, false);
                texture.LoadRawTextureData(blockData);
                texture.Apply(false, false);
                Debug.Log("[DFU_TEXTURE_ASTC] texture2d created=true format=" + texture.format +
                    " graphicsFormat=" + texture.graphicsFormat +
                    " isReadable=" + texture.isReadable +
                    " size=" + texture.width + "x" + texture.height +
                    " requested=ASTC_6x6 bytes=16");
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[DFU_TEXTURE_ASTC] texture2d-failed " + ex.GetType().Name + ":" + ex.Message);
            }
            finally
            {
                if (texture != null)
                    DestroyObject(texture);
            }
        }

        static bool ReadSwitch(string name)
        {
            try
            {
                string value = Environment.GetEnvironmentVariable(name);
                if (string.IsNullOrEmpty(value))
                    return false;
                value = value.Trim().ToLowerInvariant();
                return value == "1" || value == "true" || value == "on";
            }
            catch (Exception)
            {
                return false;
            }
        }

        static void LogMiss(GetTextureSettings settings, string reason)
        {
            if (!logMisses || loggedMissKeys == null || missLogCount >= MaxMissLogs)
                return;

            long key = ((long)(uint)settings.archive << 40) |
                       ((long)(uint)settings.record << 24) |
                       ((long)(uint)settings.frame << 8) |
                       (uint)(settings.alphaIndex + 128);
            if (!loggedMissKeys.Add(key))
                return;

            missLogCount++;
            Debug.Log("[DFU_TEXTURE_ASTC] miss reason=" + reason +
                " key=" + KeyText(settings.archive, settings.record, settings.frame) +
                " alphaIndex=" + settings.alphaIndex +
                " stayReadable=" + settings.stayReadable +
                " total=" + missLogCount + "/" + MaxMissLogs);
        }

        static byte[] LoadBlob(int key, Entry entry)
        {
            byte[] cached;
            if (blobs.TryGetValue(key, out cached))
                return cached;

            try
            {
                string path = Path.Combine(root, entry.file);
                byte[] data = File.ReadAllBytes(path);
                blobs[key] = data;
                return data;
            }
            catch (Exception ex)
            {
                DisableOnce("blob-failed key=" + KeyText(entry.archive, entry.record, entry.frame) + " " + ex.GetType().Name + ":" + ex.Message);
                return null;
            }
        }

        static string ResolveRoot()
        {
            string configured;
            try
            {
                configured = Environment.GetEnvironmentVariable(CacheDirectoryVariable);
            }
            catch (Exception)
            {
                configured = null;
            }

            if (!string.IsNullOrEmpty(configured))
                return Path.GetFullPath(configured);

            return Path.Combine(Application.persistentDataPath, DefaultRelativeCache);
        }

        static string ResolveManifestPath(string directory, string block)
        {
            if (block == "6x6")
                return Path.Combine(directory, DefaultManifestName);

            return Path.Combine(directory, "manifest." + block + ".json");
        }

        static int MakeKey(int archive, int record, int frame)
        {
            return (archive << 16) | ((record & 0xff) << 8) | (frame & 0xff);
        }

        static string KeyText(int archive, int record, int frame)
        {
            return archive.ToString(CultureInfo.InvariantCulture) + "_" +
                record.ToString(CultureInfo.InvariantCulture) + "_" +
                frame.ToString(CultureInfo.InvariantCulture);
        }

        static bool TryParseFormat(string value, out TextureFormat format)
        {
            format = TextureFormat.ASTC_6x6;
            if (string.IsNullOrEmpty(value))
                return false;

            if (string.Equals(value, "ASTC_6x6", StringComparison.OrdinalIgnoreCase))
                format = TextureFormat.ASTC_6x6;
            else if (string.Equals(value, "ASTC_8x8", StringComparison.OrdinalIgnoreCase))
                format = TextureFormat.ASTC_8x8;
            else if (string.Equals(value, "ASTC_12x12", StringComparison.OrdinalIgnoreCase))
                format = TextureFormat.ASTC_12x12;
            else
                return false;

            return true;
        }

        static int BlockSize(string block)
        {
            if (block == "8x8")
                return 8;
            if (block == "12x12")
                return 12;
            return 6;
        }

        static int BlockSize(TextureFormat format)
        {
            switch (format)
            {
                case TextureFormat.ASTC_8x8:
                    return 8;
                case TextureFormat.ASTC_12x12:
                    return 12;
                default:
                    return 6;
            }
        }

        static bool TryComputeExpectedBytes(Entry entry, out int bytes)
        {
            bytes = 0;
            TextureFormat format;
            if (!TryParseFormat(entry.format, out format))
                return false;
            if (entry.width <= 0 || entry.height <= 0 || entry.mips <= 0)
                return false;

            int block = BlockSize(format);
            int width = entry.width;
            int height = entry.height;
            for (int mip = 0; mip < entry.mips; mip++)
            {
                int blocksX = (Math.Max(1, width) + block - 1) / block;
                int blocksY = (Math.Max(1, height) + block - 1) / block;
                bytes += blocksX * blocksY * 16;
                width >>= 1;
                height >>= 1;
            }

            return true;
        }

        static void DisableOnce(string reason)
        {
            enabled = false;
            Debug.LogWarning("[DFU_TEXTURE_ASTC] disabled reason=" + reason);
        }

        static void DestroyObject(UnityEngine.Object obj)
        {
            if (Application.isPlaying)
                UnityEngine.Object.Destroy(obj);
            else
                UnityEngine.Object.DestroyImmediate(obj);
        }

        static long ComputeStockBytes(IEnumerable<Entry> values)
        {
            long total = 0;
            foreach (Entry entry in values)
            {
                int width = entry.width;
                int height = entry.height;
                for (int mip = 0; mip < entry.mips; mip++)
                {
                    total += (long)Math.Max(1, width) * Math.Max(1, height) * 4;
                    width >>= 1;
                    height >>= 1;
                }
            }
            return total;
        }
    }
}
