#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallConnect.Utility;
using DaggerfallWorkshop.Utility;
using UnityEditor;
using UnityEngine;
using AtomicBuild = DaggerfallWorkshop.PortableRuntimeV2.Editor.PortableRuntimeV2AtomicAndroidBuild;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    /// <summary>
    /// Lab-only editor helper for the ASTC texture-compression PoC.
    ///
    /// Exports the exact stock pixel data for one texture archive using the
    /// same TextureFile/GetColor32 path as TextureReader, including every mip
    /// level of the stock ARGB32 texture. Output is written outside the
    /// project (never into Assets/) so proprietary payloads cannot be tracked.
    /// </summary>
    public static class PortableRuntimeV2AstcProbeTextureExport
    {
        public const string InventoryMenuPath =
            "Daggerfall Tools/Portable Runtime V2/ASTC Probe/Inventory City Archives";
        public const string ExportMenuPath =
            "Daggerfall Tools/Portable Runtime V2/ASTC Probe/Export Archive";
        public const string ContactSheetMenuPath =
            "Daggerfall Tools/Portable Runtime V2/ASTC Probe/Export Inspection Contact Sheets";
        public const string ValidateBlobsMenuPath =
            "Daggerfall Tools/Portable Runtime V2/ASTC Probe/Validate Cooked Blobs";
        public const string CompactLabBuildMenuPath =
            "Daggerfall Tools/Portable Runtime V2/ASTC Probe/Build Compact Lab APK";
        public const string SelfTestMenuPath =
            "Daggerfall Tools/Portable Runtime V2/ASTC Probe/Self-Test Probe (Editor)";
        public const string ClearConsoleMenuPath =
            "Daggerfall Tools/Portable Runtime V2/ASTC Probe/Clear Console";

        public const string ExportDirectoryVariable = "DFU_ASTC_EXPORT_DIR";
        public const string ArchiveVariable = "DFU_ASTC_ARCHIVE";

        public const string DefaultExportDirectory =
            @"C:\Users\a_tri\AppData\Local\Temp\opencode\dfu-astc\export";

        // The runtime applies ClimateSwaps.ApplyClimate() before the stock
        // MaterialReader texture request: temperate city geometry resolves to
        // 300+set (summer) and 301+set (winter), not the raw 1xx names.
        // Keep the raw archives for the short-lived default material and add
        // both temperate climate variants so the probe can cover the actual
        // rendered wall in either season.
        static readonly int[] DefaultExportArchives = { 112, 114, 116, 117, 312, 314, 316, 317, 313, 315, 318 };

        static readonly int[] CityCandidateArchives = { 112, 114, 117, 142, 158, 161, 169, 171, 179, 182 };

        [MenuItem(InventoryMenuPath)]
        public static void InventoryCityArchives()
        {
            string root = ResolveExportDirectory();
            Directory.CreateDirectory(root);

            List<string> lines = new List<string>();
            lines.Add("archive\trecords\tframes\tsizes");

            List<int> candidates = new List<int>(CityCandidateArchives);
            for (int archive = 0; archive < 600; archive++)
            {
                if (!candidates.Contains(archive))
                    candidates.Add(archive);
            }

            foreach (int archive in candidates)
            {
                string path = ArchivePath(archive);
                if (!File.Exists(path))
                {
                    lines.Add(archive.ToString(CultureInfo.InvariantCulture) + "\tMISSING\t0\t");
                    continue;
                }

                TextureFile textureFile = new TextureFile(path, FileUsage.UseMemory, true);
                int frames = 0;
                StringBuilder sizes = new StringBuilder();
                for (int record = 0; record < textureFile.RecordCount; record++)
                {
                    int frameCount = textureFile.GetFrameCount(record);
                    frames += frameCount;
                    DFSize sz = textureFile.GetSize(record);
                    if (record > 0)
                        sizes.Append(';');
                    sizes.Append(record.ToString(CultureInfo.InvariantCulture)).Append(':')
                        .Append(sz.Width.ToString(CultureInfo.InvariantCulture)).Append('x')
                        .Append(sz.Height.ToString(CultureInfo.InvariantCulture)).Append('x')
                        .Append(frameCount.ToString(CultureInfo.InvariantCulture));
                }

                lines.Add(archive.ToString(CultureInfo.InvariantCulture) + "\t" +
                    textureFile.RecordCount.ToString(CultureInfo.InvariantCulture) + "\t" +
                    frames.ToString(CultureInfo.InvariantCulture) + "\t" + sizes);
            }

            string output = Path.Combine(root, "city-archive-inventory.tsv");
            File.WriteAllLines(output, lines.ToArray());
            Debug.Log("[DFU_ASTC_EXPORT] inventory=" + output);
        }

        [MenuItem(CompactLabBuildMenuPath)]
        public static void BuildCompactLabApk()
        {
            if (compactBuildPending)
            {
                Debug.Log("[DFU_ASTC_BUILD] compact build already pending");
                return;
            }

            compactBuildPending = true;
            EditorApplication.update += TickCompactBuild;
            Debug.Log("[DFU_ASTC_BUILD] compact build waiting for editor update");
        }

        static bool compactBuildPending;

        static void TickCompactBuild()
        {
            EditorApplication.update -= TickCompactBuild;
            if (!compactBuildPending)
                return;
            compactBuildPending = false;

            Type buildType = typeof(AtomicBuild);
            const BindingFlags flags = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
            FieldInfo consumed = buildType.GetField("invocationConsumed", flags);
            FieldInfo queued = buildType.GetField("compactReleaseBuildQueued", flags);
            MethodInfo build = buildType.GetMethod("InvokeFarOnlyDiagnosticBuild", flags);

            Debug.Log("[DFU_ASTC_BUILD] helper state consumed=" + (consumed != null && (bool)consumed.GetValue(null)) +
                " queued=" + (queued != null && (bool)queued.GetValue(null)) +
                " method=" + (build != null));

            if (consumed != null)
                consumed.SetValue(null, false);
            if (queued != null)
                queued.SetValue(null, false);
            if (build == null)
            {
                Debug.LogError("[DFU_ASTC_BUILD] compact build entry point not found");
                return;
            }

            try
            {
                build.Invoke(null, new object[] { false, true, false, true, false });
                Debug.Log("[DFU_ASTC_BUILD] compact build returned");
            }
            catch (Exception ex)
            {
                Debug.LogError("[DFU_ASTC_BUILD] compact build failed " + ex.GetType().Name + ":" + ex.Message);
            }
        }

        [MenuItem(ClearConsoleMenuPath)]
        public static void ClearConsole()
        {
            Type logEntries = typeof(EditorApplication).Assembly.GetType("UnityEditor.LogEntries");
            MethodInfo clear = logEntries == null ? null : logEntries.GetMethod("Clear", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            if (clear == null)
            {
                Debug.LogWarning("[DFU_ASTC_LAB] console clear unavailable");
                return;
            }

            clear.Invoke(null, null);
            Debug.Log("[DFU_ASTC_LAB] console cleared");
        }

        [MenuItem(SelfTestMenuPath)]
        public static void SelfTestProbe()
        {
            string cache = ResolveCacheDirectory();
            Environment.SetEnvironmentVariable(PortableRuntimeV2AstcProbe.EnvironmentVariable, "6x6");
            Environment.SetEnvironmentVariable(PortableRuntimeV2AstcProbe.CacheDirectoryVariable, cache);

            int created = 0;
            int failed = 0;
            try
            {
                foreach (int archive in DefaultExportArchives)
                {
                    string archivePath = ArchivePath(archive);
                    TextureFile textureFile = new TextureFile(archivePath, FileUsage.UseMemory, true);
                    for (int record = 0; record < textureFile.RecordCount; record++)
                    {
                        for (int frame = 0; frame < textureFile.GetFrameCount(record); frame++)
                        {
                            GetTextureSettings settings = TextureReader.CreateTextureSettings(archive, record, frame);
                            Texture2D texture = PortableRuntimeV2AstcProbe.TryCreateOverride(settings, false);
                            if (texture == null)
                            {
                                Debug.LogError("[DFU_ASTC_SELFTEST] miss key=" + archive + "_" + record + "_" + frame);
                                failed++;
                                continue;
                            }

                            created++;
                            Debug.Log("[DFU_ASTC_SELFTEST] ok key=" + archive + "_" + record + "_" + frame +
                                " format=" + texture.format + " mips=" + texture.mipmapCount);
                            UnityEngine.Object.DestroyImmediate(texture);
                        }
                    }
                }
            }
            finally
            {
                Environment.SetEnvironmentVariable(PortableRuntimeV2AstcProbe.EnvironmentVariable, null);
                Environment.SetEnvironmentVariable(PortableRuntimeV2AstcProbe.CacheDirectoryVariable, null);
                ResetProbeState();
            }

            Debug.Log("[DFU_ASTC_SELFTEST] complete created=" + created + " failed=" + failed + " cache=" + cache);
        }

        static void ResetProbeState()
        {
            const BindingFlags flags = BindingFlags.Static | BindingFlags.NonPublic;
            Type probe = typeof(PortableRuntimeV2AstcProbe);
            string[] fields = { "initialized", "enabled", "receiptLogged" };
            foreach (string name in fields)
            {
                FieldInfo field = probe.GetField(name, flags);
                if (field != null)
                    field.SetValue(null, false);
            }
            ClearProbeField(probe, "entries", flags);
            ClearProbeField(probe, "blobs", flags);
            FieldInfo count = probe.GetField("overrideCount", flags);
            if (count != null)
                count.SetValue(null, 0);
            FieldInfo bytes = probe.GetField("overrideBytes", flags);
            if (bytes != null)
                bytes.SetValue(null, 0L);
            FieldInfo root = probe.GetField("root", flags);
            if (root != null)
                root.SetValue(null, string.Empty);
            Debug.Log("[DFU_ASTC_SELFTEST] probe state reset");
        }

        static void ClearProbeField(Type type, string name, BindingFlags flags)
        {
            FieldInfo field = type.GetField(name, flags);
            if (field != null)
                field.SetValue(null, null);
        }

        [MenuItem(ValidateBlobsMenuPath)]
        public static void ValidateCookedBlobs()
        {
            string root = ResolveCacheDirectory();
            string[] manifests = { "manifest.json", "manifest.8x8.json" };

            int validated = 0;
            int failed = 0;
            foreach (string manifestName in manifests)
            {
                string manifestPath = Path.Combine(root, manifestName);
                if (!File.Exists(manifestPath))
                {
                    Debug.LogWarning("[DFU_ASTC_VALIDATE] missing=" + manifestPath);
                    continue;
                }

                PortableRuntimeV2AstcProbe.Manifest manifest =
                    JsonUtility.FromJson<PortableRuntimeV2AstcProbe.Manifest>(File.ReadAllText(manifestPath));
                if (manifest == null || manifest.entries == null)
                {
                    Debug.LogError("[DFU_ASTC_VALIDATE] parse-failed=" + manifestPath);
                    failed++;
                    continue;
                }

                foreach (PortableRuntimeV2AstcProbe.Entry entry in manifest.entries)
                {
                    string blobPath = Path.Combine(root, entry.file);
                    TextureFormat format = (TextureFormat)Enum.Parse(typeof(TextureFormat), entry.format);
                    int block = BlockSize(format);
                    int expected = 0;
                    int w = entry.width, h = entry.height;
                    for (int mip = 0; mip < entry.mips; mip++)
                    {
                        expected += ((Math.Max(1, w) + block - 1) / block) * ((Math.Max(1, h) + block - 1) / block) * 16;
                        w >>= 1;
                        h >>= 1;
                    }

                    byte[] blob = File.ReadAllBytes(blobPath);
                    if (blob.Length != expected)
                    {
                        Debug.LogError("[DFU_ASTC_VALIDATE] size-failed key=" + entry.archive + "_" + entry.record + "_" + entry.frame +
                            " format=" + entry.format + " expected=" + expected + " actual=" + blob.Length);
                        failed++;
                        continue;
                    }

                    Texture2D texture = null;
                    try
                    {
                        texture = new Texture2D(entry.width, entry.height, format, entry.mips > 1);
                        texture.LoadRawTextureData(blob);
                        texture.Apply(false, true);
                        if (texture.format != format || texture.mipmapCount != entry.mips)
                        {
                            Debug.LogError("[DFU_ASTC_VALIDATE] texture-failed key=" + entry.archive + "_" + entry.record + "_" + entry.frame +
                                " format=" + texture.format + " mips=" + texture.mipmapCount);
                            failed++;
                        }
                        else
                        {
                            validated++;
                        }
                    }
                    catch (Exception ex)
                    {
                        Debug.LogError("[DFU_ASTC_VALIDATE] exception key=" + entry.archive + "_" + entry.record + "_" + entry.frame +
                            " " + ex.GetType().Name + ":" + ex.Message);
                        failed++;
                    }
                    finally
                    {
                        if (texture != null)
                            UnityEngine.Object.DestroyImmediate(texture);
                    }
                }
            }

            Debug.Log("[DFU_ASTC_VALIDATE] complete validated=" + validated + " failed=" + failed + " root=" + root);
        }

        [MenuItem(ContactSheetMenuPath)]
        public static void ExportContactSheets()
        {
            string root = ResolveExportDirectory();
            Directory.CreateDirectory(root);

            int[] archives = { 179, 182 };
            foreach (int archive in archives)
            {
                string archivePath = ArchivePath(archive);
                if (!File.Exists(archivePath))
                    continue;

                TextureFile textureFile = new TextureFile(archivePath, FileUsage.UseMemory, true);
                int cells = textureFile.RecordCount;
                for (int record = 0; record < textureFile.RecordCount; record++)
                    cells += Math.Max(0, textureFile.GetFrameCount(record) - 1);

                const int cellSize = 128;
                const int columns = 16;
                int rows = Mathf.Max(1, (cells + columns - 1) / columns);
                Color32[] sheet = new Color32[columns * cellSize * rows * cellSize];
                for (int i = 0; i < sheet.Length; i++)
                    sheet[i] = new Color32(24, 24, 24, 255);

                int cell = 0;
                for (int record = 0; record < textureFile.RecordCount; record++)
                {
                    for (int frame = 0; frame < textureFile.GetFrameCount(record); frame++)
                    {
                        DFSize sz;
                        Color32[] colors = textureFile.GetColor32(record, frame, 0, 0, out sz);
                        int ox = (cell % columns) * cellSize;
                        int oy = (cell / columns) * cellSize;
                        for (int y = 0; y < sz.Height; y++)
                        {
                            int dy = y;
                            if (dy < 0 || dy >= cellSize)
                                continue;
                            for (int x = 0; x < sz.Width; x++)
                            {
                                if (x >= cellSize)
                                    break;
                                sheet[(oy + dy) * columns * cellSize + ox + x] = colors[y * sz.Width + x];
                            }
                        }
                        cell++;
                    }
                }

                Texture2D sheetTexture = new Texture2D(columns * cellSize, rows * cellSize, TextureFormat.RGBA32, false);
                sheetTexture.SetPixels32(sheet);
                sheetTexture.Apply(false, false);
                string output = Path.Combine(root, "contact-" + archive.ToString("000", CultureInfo.InvariantCulture) + ".png");
                File.WriteAllBytes(output, ImageConversion.EncodeToPNG(sheetTexture));
                UnityEngine.Object.DestroyImmediate(sheetTexture);
                Debug.Log("[DFU_ASTC_EXPORT] contact=" + output + " cells=" + cells);
            }
        }

        [MenuItem(ExportMenuPath)]
        public static void ExportArchive()
        {
            string root = ResolveExportDirectory();
            Directory.CreateDirectory(root);

            string configuredArchive = Environment.GetEnvironmentVariable(ArchiveVariable);
            int[] archives = DefaultExportArchives;
            int parsed;
            if (!string.IsNullOrEmpty(configuredArchive) &&
                int.TryParse(configuredArchive, NumberStyles.Integer, CultureInfo.InvariantCulture, out parsed))
                archives = new int[] { parsed };

            string pngRoot = Path.Combine(root, "png");
            Directory.CreateDirectory(pngRoot);

            List<string> keys = new List<string>();
            keys.Add("archive\trecord\tframe\twidth\theight\tmips\tpng\tsha256");

            int exported = 0;
            for (int archiveIndex = 0; archiveIndex < archives.Length; archiveIndex++)
            {
                int archive = archives[archiveIndex];
                string archivePath = ArchivePath(archive);
                if (!File.Exists(archivePath))
                    throw new FileNotFoundException("Texture archive not found.", archivePath);

                TextureFile textureFile = new TextureFile(archivePath, FileUsage.UseMemory, true);

                for (int record = 0; record < textureFile.RecordCount; record++)
                {
                    int frameCount = textureFile.GetFrameCount(record);
                    for (int frame = 0; frame < frameCount; frame++)
                    {
                        DFSize sz;
                        Color32[] colors = textureFile.GetColor32(record, frame, -1, 0, out sz);

                        // Mirror the stock TextureReader albedo creation exactly.
                        Texture2D stock = new Texture2D(sz.Width, sz.Height, TextureFormat.ARGB32, true);
                        stock.SetPixels32(colors);
                        stock.Apply(true, false);

                        string key = archive.ToString("000", CultureInfo.InvariantCulture) + "_" +
                            record.ToString(CultureInfo.InvariantCulture) + "_" +
                            frame.ToString(CultureInfo.InvariantCulture);

                        for (int mip = 0; mip < stock.mipmapCount; mip++)
                        {
                            int mipWidth = Math.Max(1, sz.Width >> mip);
                            int mipHeight = Math.Max(1, sz.Height >> mip);
                            Color32[] mipColors = stock.GetPixels32(mip);

                            Texture2D level = new Texture2D(mipWidth, mipHeight, TextureFormat.ARGB32, false);
                            level.SetPixels32(mipColors);
                            level.Apply(false, false);

                            string levelRelative = "png/" + key + "_mip" + mip.ToString(CultureInfo.InvariantCulture) + ".png";
                            File.WriteAllBytes(Path.Combine(root, levelRelative), ImageConversion.EncodeToPNG(level));
                            UnityEngine.Object.DestroyImmediate(level);

                            if (mip == 0)
                            {
                                byte[] basePng = File.ReadAllBytes(Path.Combine(root, levelRelative));
                                keys.Add(archive.ToString(CultureInfo.InvariantCulture) + "\t" +
                                    record.ToString(CultureInfo.InvariantCulture) + "\t" +
                                    frame.ToString(CultureInfo.InvariantCulture) + "\t" +
                                    sz.Width.ToString(CultureInfo.InvariantCulture) + "\t" +
                                    sz.Height.ToString(CultureInfo.InvariantCulture) + "\t" +
                                    stock.mipmapCount.ToString(CultureInfo.InvariantCulture) + "\t" +
                                    levelRelative + "\t" + Sha256(basePng));
                            }
                        }

                        UnityEngine.Object.DestroyImmediate(stock);
                        exported++;
                        if (exported % 8 == 0)
                            EditorUtility.DisplayProgressBar("ASTC PoC export", key, exported / 20f);
                    }
                }
            }

            EditorUtility.ClearProgressBar();

            string manifest = Path.Combine(root, "export-keys.tsv");
            File.WriteAllLines(manifest, keys.ToArray());
            Debug.Log("[DFU_ASTC_EXPORT] archives=" + string.Join(",", Array.ConvertAll(archives, a => a.ToString(CultureInfo.InvariantCulture))) +
                " textures=" + exported +
                " keys=" + manifest +
                " png=" + pngRoot);
        }

        static string ResolveCacheDirectory()
        {
            string configured = Environment.GetEnvironmentVariable(PortableRuntimeV2AstcProbe.CacheDirectoryVariable);
            if (!string.IsNullOrEmpty(configured))
                return Path.GetFullPath(configured);

            return @"C:\Users\a_tri\AppData\Local\Temp\opencode\dfu-snap\astc-poc-cache";
        }

        static string ResolveExportDirectory()
        {
            string configured = Environment.GetEnvironmentVariable(ExportDirectoryVariable);
            if (!string.IsNullOrEmpty(configured))
                return Path.GetFullPath(configured);

            return Path.GetFullPath(DefaultExportDirectory);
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

        static string ArchivePath(int archive)        {
            string myPath = DaggerfallUnity.Settings.MyDaggerfallPath;
            if (string.IsNullOrEmpty(myPath))
                throw new InvalidOperationException("DaggerfallUnity.Settings.MyDaggerfallPath is empty.");

            string arena2 = Path.Combine(myPath, "ARENA2");
            return Path.Combine(arena2, TextureFile.IndexToFileName(archive));
        }

        static string Sha256(byte[] data)
        {
            using (SHA256 sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(data);
                StringBuilder sb = new StringBuilder(hash.Length * 2);
                for (int i = 0; i < hash.Length; i++)
                    sb.Append(hash[i].ToString("x2", CultureInfo.InvariantCulture));
                return sb.ToString();
            }
        }
    }
}
#endif
