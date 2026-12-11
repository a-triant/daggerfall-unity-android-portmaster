using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    /// <summary>
    /// Packed, generation-based ASTC texture cache.
    ///
    /// Layout under &lt;root&gt;/textures-v1:
    ///   current.txt                         atomic pointer to the active generation
    ///   g_&lt;sha256&gt;/texture-pack-0000.pak    concatenated raw ASTC blobs
    ///   g_&lt;sha256&gt;/texture-index-00.idx     sorted 96-byte entries
    ///   s_&lt;guid&gt;/...                        resumable staging pair
    ///
    /// The index is the authoritative inventory. A pack is never modified after
    /// its generation is promoted. The runtime reader validates the generation
    /// digest, entry CRC, payload SHA and metadata before returning a blob.
    /// This is intentionally the same proven shape as the Array/FAR stores.
    /// </summary>
    public static class PortableRuntimeV2TexturePackStore
    {
        public const string PackName = "texture-pack-0000.pak";
        public const string IndexName = "texture-index-00.idx";
        public const int MaximumRecords = 65536;
        public const int HeaderBytes = 80;
        public const int IndexBytes = 96;
        public const long MaximumPackBytes = 512L * 1024 * 1024;
        public const int MaximumBlobBytes = 8 * 1024 * 1024;
        public const int MaximumMips = 16;

        static readonly byte[] PackMagic = Encoding.ASCII.GetBytes("PRV2TPAK");
        static readonly byte[] IndexMagic = Encoding.ASCII.GetBytes("PRV2TIDX");
        static readonly object Gate = new object();
        static string cachedRoot;
        static readonly Dictionary<string, Generation> cached = new Dictionary<string, Generation>(StringComparer.Ordinal);
        static readonly Dictionary<string, Snapshot> pointers = new Dictionary<string, Snapshot>(StringComparer.Ordinal);

        public static void InvalidateReadCache()
        {
            lock (Gate)
            {
                cached.Clear();
                pointers.Clear();
                cachedRoot = null;
            }
        }

        public enum Format : byte
        {
            Astc6x6 = 1,
            Astc8x8 = 2,
            Astc12x12 = 3,
        }

        public sealed class TextureBlob
        {
            public uint Key;
            public ulong SourceHash;
            public ushort Width;
            public ushort Height;
            public byte Mips;
            public Format Format;
            public byte[] Data;
        }

        public sealed class Statistics
        {
            public int LogicalRecords;
            public long Bytes;
            public string Generation;
            public string Error;
        }

        internal sealed class Entry
        {
            public uint Key;
            public ulong SourceHash;
            public long Offset;
            public int Length;
            public ushort Width;
            public ushort Height;
            public byte Mips;
            public Format Format;
            public byte[] Sha;
        }

        sealed class Generation
        {
            public string Directory;
            public string Stamp;
            public Dictionary<uint, Entry> Entries;
        }

        sealed class Snapshot
        {
            public long Length;
            public long Ticks;
            public string Id;
        }

        public static uint MakeKey(int archive, int record, int frame)
        {
            if (archive < 0 || archive > 0xffff)
                throw new ArgumentOutOfRangeException("archive");
            if (record < 0 || record > 0xff)
                throw new ArgumentOutOfRangeException("record");
            if (frame < 0 || frame > 0xff)
                throw new ArgumentOutOfRangeException("frame");
            return ((uint)archive << 16) | ((uint)record << 8) | (uint)frame;
        }

        public static string KeyText(uint key)
        {
            return ((key >> 16) & 0xffff).ToString(CultureInfo.InvariantCulture) + "_" +
                ((key >> 8) & 0xff).ToString(CultureInfo.InvariantCulture) + "_" +
                (key & 0xff).ToString(CultureInfo.InvariantCulture);
        }

        static string Base(string root)
        {
            return Path.Combine(Path.GetFullPath(root), "textures-v1");
        }

        static byte[] Sha(byte[] bytes)
        {
            using (SHA256 sha = SHA256.Create())
                return sha.ComputeHash(bytes);
        }

        static string Hex(byte[] bytes)
        {
            return BitConverter.ToString(bytes).Replace("-", "").ToLowerInvariant();
        }

        static bool Equal(byte[] a, byte[] b)
        {
            if (a == null || b == null || a.Length != b.Length)
                return false;
            int diff = 0;
            for (int i = 0; i < a.Length; i++)
                diff |= a[i] ^ b[i];
            return diff == 0;
        }

        static uint Crc(byte[] data, int length)
        {
            uint crc = 0xffffffff;
            for (int i = 0; i < length; i++)
            {
                crc ^= data[i];
                for (int bit = 0; bit < 8; bit++)
                    crc = (crc >> 1) ^ ((crc & 1) != 0 ? 0xedb88320u : 0u);
            }
            return ~crc;
        }

        static byte[] ReadExact(BinaryReader reader, int count)
        {
            byte[] bytes = reader.ReadBytes(count);
            if (bytes.Length != count)
                throw new EndOfStreamException("Truncated texture cache data");
            return bytes;
        }

        static void Boundary(string name)
        {
#if UNITY_EDITOR
            TestBoundary?.Invoke(name);
#endif
        }

#if UNITY_EDITOR
        public static Action<string> TestBoundary;
#endif

        static void WriteHeader(BinaryWriter writer, byte[] magic, byte[] generation, int count, long bytes)
        {
            byte[] header = new byte[HeaderBytes];
            using (MemoryStream stream = new MemoryStream(header, true))
            using (BinaryWriter headerWriter = new BinaryWriter(stream))
            {
                headerWriter.Write(magic);
                headerWriter.Write(1);
                headerWriter.Write(HeaderBytes);
                headerWriter.Write(generation);
                headerWriter.Write(count);
                headerWriter.Write(bytes);
                headerWriter.Write(0u);
                headerWriter.Write(new byte[12]);
                headerWriter.Flush();
            }
            uint crc = Crc(header, 76);
            header[76] = (byte)crc;
            header[77] = (byte)(crc >> 8);
            header[78] = (byte)(crc >> 16);
            header[79] = (byte)(crc >> 24);
            writer.Write(header);
        }

        static void CheckHeader(BinaryReader reader, byte[] magic, byte[] generation, int count, long bytes)
        {
            byte[] header = ReadExact(reader, HeaderBytes);
            if (!Equal(Slice(header, 0, 8), magic) ||
                BitConverter.ToInt32(header, 8) != 1 ||
                BitConverter.ToInt32(header, 12) != HeaderBytes ||
                !Equal(Slice(header, 16, 32), generation) ||
                BitConverter.ToInt32(header, 48) != count ||
                BitConverter.ToInt64(header, 52) != bytes ||
                BitConverter.ToUInt32(header, 76) != Crc(header, 76))
                throw new InvalidDataException("Texture generation/header mismatch");
        }

        static byte[] Slice(byte[] source, int offset, int length)
        {
            byte[] result = new byte[length];
            Buffer.BlockCopy(source, offset, result, 0, length);
            return result;
        }

        static byte[] EncodeEntry(Entry entry)
        {
            byte[] bytes = new byte[IndexBytes];
            using (MemoryStream stream = new MemoryStream(bytes, true))
            using (BinaryWriter writer = new BinaryWriter(stream))
            {
                writer.Write(entry.Key);
                writer.Write((byte)entry.Format);
                writer.Write(entry.Mips);
                writer.Write((ushort)0);
                writer.Write(entry.Width);
                writer.Write(entry.Height);
                writer.Write(entry.SourceHash);
                writer.Write(entry.Offset);
                writer.Write(entry.Length);
                writer.Write(entry.Sha);
                stream.Position = 92;
                writer.Write(Crc(bytes, 92));
            }
            return bytes;
        }

        static Entry DecodeEntry(byte[] bytes)
        {
            if (bytes.Length != IndexBytes || BitConverter.ToUInt32(bytes, 92) != Crc(bytes, 92))
                throw new InvalidDataException("Texture index CRC mismatch");
            Entry entry = new Entry();
            using (MemoryStream stream = new MemoryStream(bytes, false))
            using (BinaryReader reader = new BinaryReader(stream))
            {
                entry.Key = reader.ReadUInt32();
                entry.Format = (Format)reader.ReadByte();
                entry.Mips = reader.ReadByte();
                reader.ReadUInt16();
                entry.Width = reader.ReadUInt16();
                entry.Height = reader.ReadUInt16();
                entry.SourceHash = reader.ReadUInt64();
                entry.Offset = reader.ReadInt64();
                entry.Length = reader.ReadInt32();
                entry.Sha = ReadExact(reader, 32);
                for (int i = 64; i < 92; i++)
                    if (bytes[i] != 0)
                        throw new InvalidDataException("Texture index padding");
            }
            ValidateMetadata(entry);
            return entry;
        }

        static void ValidateMetadata(Entry entry)
        {
            if (entry.Width < 1 || entry.Height < 1 || entry.Width > 8192 || entry.Height > 8192)
                throw new InvalidDataException("Texture dimensions");
            if (entry.Mips < 1 || entry.Mips > MaximumMips)
                throw new InvalidDataException("Texture mip count");
            if (entry.Format != Format.Astc6x6 && entry.Format != Format.Astc8x8 && entry.Format != Format.Astc12x12)
                throw new InvalidDataException("Texture format");
            if (entry.Length < 1 || entry.Length > MaximumBlobBytes)
                throw new InvalidDataException("Texture payload length");
            if (entry.Offset < HeaderBytes || entry.Offset > MaximumPackBytes - entry.Length)
                throw new InvalidDataException("Texture payload bounds");
        }

        static string ReadSmall(string path, int maximum)
        {
            FileInfo info = new FileInfo(path);
            if (!info.Exists)
                return null;
            if (info.Length < 1 || info.Length > maximum)
                throw new InvalidDataException("Texture state length");
            string text = File.ReadAllText(path, Encoding.UTF8);
            int last = text.LastIndexOf("sha=", StringComparison.Ordinal);
            if (last < 0 || text.Substring(last + 4).Trim() != Hex(Sha(Encoding.UTF8.GetBytes(text.Substring(0, last)))))
                throw new InvalidDataException("Texture state checksum");
            return text.Substring(0, last);
        }

        static void AtomicText(string path, string body)
        {
            string directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory))
                Directory.CreateDirectory(directory);
            byte[] bytes = Encoding.UTF8.GetBytes(body + "sha=" + Hex(Sha(Encoding.UTF8.GetBytes(body))) + "\n");
            string temporary = path + ".tmp";
            string backup = path + ".bak";
            using (FileStream file = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                file.Write(bytes, 0, bytes.Length);
                file.Flush(true);
            }
            Boundary("state-temp-durable");
            if (!File.Exists(path))
            {
                File.Move(temporary, path);
                return;
            }
            try
            {
                File.Replace(temporary, path, backup);
            }
            catch (PlatformNotSupportedException)
            {
                if (File.Exists(backup))
                    File.Delete(backup);
                File.Move(path, backup);
                Boundary("state-backup");
                File.Move(temporary, path);
            }
        }

        static string Pointer(string basis, string suffix)
        {
            string path = Path.Combine(basis, "current.txt" + suffix);
            FileInfo info = new FileInfo(path);
            if (!info.Exists)
                return null;
            Snapshot hit;
            if (pointers.TryGetValue(path, out hit) &&
                hit.Length == info.Length && hit.Ticks == info.LastWriteTimeUtc.Ticks)
                return hit.Id;
            string text = ReadSmall(path, 256);
            if (text == null)
                return null;
            string[] lines = text.Split('\n');
            if (lines.Length != 3 || lines[0] != "texture-v1" || lines[1].Length != 64)
                throw new InvalidDataException("Texture generation pointer");
            foreach (char c in lines[1])
                if (!((c >= '0' && c <= '9') || (c >= 'a' && c <= 'f')))
                    throw new InvalidDataException("Texture generation path");
            pointers[path] = new Snapshot { Length = info.Length, Ticks = info.LastWriteTimeUtc.Ticks, Id = lines[1] };
            return lines[1];
        }

        static Generation LoadGeneration(string basis, string id)
        {
            string directory = Path.Combine(basis, "g_" + id);
            string indexPath = Path.Combine(directory, IndexName);
            string packPath = Path.Combine(directory, PackName);
            FileInfo index = new FileInfo(indexPath);
            FileInfo pack = new FileInfo(packPath);
            if (!index.Exists || !pack.Exists ||
                index.Length < HeaderBytes || index.Length > HeaderBytes + (long)MaximumRecords * IndexBytes ||
                pack.Length < HeaderBytes || pack.Length > MaximumPackBytes)
                throw new InvalidDataException("Missing or oversized texture pair");
            string stamp = index.Length + "/" + index.LastWriteTimeUtc.Ticks + "/" +
                pack.Length + "/" + pack.LastWriteTimeUtc.Ticks;
            Generation hit;
            if (cached.TryGetValue(id, out hit) && hit.Stamp == stamp)
                return hit;

            byte[] indexBytes = File.ReadAllBytes(indexPath);
            int count = (indexBytes.Length - HeaderBytes) / IndexBytes;
            if (count < 1 || indexBytes.Length != HeaderBytes + count * IndexBytes)
                throw new InvalidDataException("Truncated texture index");
            byte[] body = new byte[indexBytes.Length - HeaderBytes];
            Buffer.BlockCopy(indexBytes, HeaderBytes, body, 0, body.Length);
            byte[] digest = Sha(body);
            if (Hex(digest) != id)
                throw new InvalidDataException("Texture index generation digest");
            using (MemoryStream stream = new MemoryStream(indexBytes, false))
            using (BinaryReader reader = new BinaryReader(stream))
                CheckHeader(reader, IndexMagic, digest, count, body.Length);
            using (FileStream file = File.OpenRead(packPath))
            using (BinaryReader reader = new BinaryReader(file))
                CheckHeader(reader, PackMagic, digest, count, pack.Length - HeaderBytes);

            Dictionary<uint, Entry> entries = new Dictionary<uint, Entry>(count);
            for (int i = 0; i < count; i++)
            {
                byte[] row = new byte[IndexBytes];
                Buffer.BlockCopy(body, i * IndexBytes, row, 0, IndexBytes);
                Entry entry = DecodeEntry(row);
                if (entry.Offset + entry.Length > pack.Length)
                    throw new InvalidDataException("Texture index payload bounds");
                if (entries.ContainsKey(entry.Key))
                    throw new InvalidDataException("Duplicate texture key");
                entries.Add(entry.Key, entry);
            }
            Generation generation = new Generation { Directory = directory, Stamp = stamp, Entries = entries };
            if (cached.Count >= 2)
                cached.Clear();
            cached[id] = generation;
            return generation;
        }

        static byte[] ReadEntry(string packPath, Entry entry)
        {
            using (FileStream file = new FileStream(packPath, FileMode.Open, FileAccess.Read, FileShare.Read))
            using (BinaryReader reader = new BinaryReader(file))
            {
                if (entry.Offset > file.Length - entry.Length)
                    throw new InvalidDataException("Truncated texture payload");
                file.Position = entry.Offset;
                byte[] bytes = ReadExact(reader, entry.Length);
                if (!Equal(Sha(bytes), entry.Sha))
                    throw new InvalidDataException("Texture payload SHA mismatch");
                return bytes;
            }
        }

        public static bool TryRead(string root, uint key, out TextureBlob blob, out string error)
        {
            blob = null;
            error = null;
            lock (Gate)
            {
                try
                {
                    string basis = Base(root);
                    if (cachedRoot != basis)
                    {
                        cached.Clear();
                        pointers.Clear();
                        cachedRoot = basis;
                    }
                    foreach (string suffix in new[] { "", ".bak" })
                    {
                        try
                        {
                            string id = Pointer(basis, suffix);
                            if (id == null)
                                continue;
                            Generation generation = LoadGeneration(basis, id);
                            Entry entry;
                            if (!generation.Entries.TryGetValue(key, out entry))
                                continue;
                            blob = new TextureBlob
                            {
                                Key = entry.Key,
                                SourceHash = entry.SourceHash,
                                Width = entry.Width,
                                Height = entry.Height,
                                Mips = entry.Mips,
                                Format = entry.Format,
                                Data = ReadEntry(Path.Combine(generation.Directory, PackName), entry),
                            };
                            return true;
                        }
                        catch (Exception ex)
                        {
                            error = ex.Message;
                        }
                    }
                }
                catch (Exception ex)
                {
                    error = ex.Message;
                }
                return false;
            }
        }

        public static Statistics GetStatistics(string root)
        {
            lock (Gate)
            {
                Statistics result = new Statistics();
                try
                {
                    string basis = Base(root);
                    if (cachedRoot != basis)
                    {
                        cached.Clear();
                        pointers.Clear();
                        cachedRoot = basis;
                    }
                    foreach (string suffix in new[] { "", ".bak" })
                    {
                        try
                        {
                            string id = Pointer(basis, suffix);
                            if (id == null)
                                continue;
                            Generation generation = LoadGeneration(basis, id);
                            result.Generation = id;
                            result.LogicalRecords = generation.Entries.Count;
                            result.Bytes = new FileInfo(Path.Combine(generation.Directory, PackName)).Length +
                                new FileInfo(Path.Combine(generation.Directory, IndexName)).Length;
                            return result;
                        }
                        catch (Exception ex)
                        {
                            result.Error = ex.Message;
                        }
                    }
                    if (result.Generation == null && result.Error == null)
                        result.Error = "No committed texture generation";
                }
                catch (Exception ex)
                {
                    result.Error = ex.Message;
                }
                return result;
            }
        }

        /// <summary>
        /// Bounded, resumable verification of the committed pack. The single
        /// call form reads and hashes every payload before returning, which on
        /// the R36S freezes the frame for seconds with no visible progress. The
        /// Optimization Manager drives this session in chunks instead, so the
        /// job page can show "checked N of M" while it runs.
        /// </summary>
        public sealed class VerifySession : IDisposable
        {
            readonly string packPath;
            readonly List<Entry> records;
            int next;

            internal VerifySession(string packPath, List<Entry> records, string generation)
            {
                this.packPath = packPath;
                this.records = records;
                Generation = generation;
            }

            public string Generation { get; private set; }
            public int Total { get { return records.Count; } }
            public int Checked { get { return next; } }
            public long Bytes { get; internal set; }
            public bool Complete { get { return next >= records.Count; } }

            /// <summary>
            /// Verifies the next bounded chunk of records. Returns false with a
            /// per-record error as soon as one payload fails.
            /// </summary>
            public bool Step(int maximumRecords, out string error)
            {
                error = null;
                if (maximumRecords < 1)
                    maximumRecords = 1;
                int limit = Math.Min(records.Count, next + maximumRecords);
                for (; next < limit; next++)
                {
                    try
                    {
                        ReadEntry(packPath, records[next]);
                    }
                    catch (Exception ex)
                    {
                        error = "record " + next.ToString(CultureInfo.InvariantCulture) +
                            " (" + KeyText(records[next].Key) + "): " + ex.Message;
                        return false;
                    }
                }
                return true;
            }

            public void Dispose()
            {
            }
        }

        public static bool TryBeginVerify(string root, out VerifySession session, out string error)
        {
            session = null;
            error = null;
            lock (Gate)
            {
                try
                {
                    string basis = Base(root);
                    if (cachedRoot != basis)
                    {
                        cached.Clear();
                        pointers.Clear();
                        cachedRoot = basis;
                    }
                    string id = Pointer(basis, "");
                    if (id == null)
                    {
                        error = "Texture pack missing";
                        return false;
                    }
                    Generation generation = LoadGeneration(basis, id);
                    string packPath = Path.Combine(generation.Directory, PackName);
                    long bytes = new FileInfo(packPath).Length +
                        new FileInfo(Path.Combine(generation.Directory, IndexName)).Length;
                    session = new VerifySession(packPath,
                        new List<Entry>(generation.Entries.Values), id) { Bytes = bytes };
                    return true;
                }
                catch (Exception ex)
                {
                    error = ex.Message;
                    session = null;
                    return false;
                }
            }
        }

        public static bool TryVerify(string root, out int records, out long bytes, out string error)
        {
            records = 0;
            bytes = 0;
            error = null;
            lock (Gate)
            {
                VerifySession session;
                string beginError;
                if (!TryBeginVerify(root, out session, out beginError))
                {
                    error = beginError;
                    return false;
                }
                try
                {
                    string stepError;
                    if (!session.Step(int.MaxValue, out stepError))
                    {
                        error = stepError;
                        return false;
                    }
                    records = session.Checked;
                    bytes = session.Bytes;
                    return true;
                }
                finally
                {
                    session.Dispose();
                }
            }
        }

        public sealed class Builder : IDisposable
        {
            readonly string basis;
            readonly string statePath;
            readonly string stage;
            readonly bool fresh;
            readonly string planPreset, planBlock, planScope, planVariant;
            readonly Dictionary<uint, Entry> entries = new Dictionary<uint, Entry>();
            readonly HashSet<uint> touched = new HashSet<uint>();
            FileStream pack;
            FileStream index;
            string packPath;
            string indexPath;

            public double PriorActiveSeconds { get; private set; }
            public int CurrentRecords { get { return entries.Count; } }
            public long StoredBytes { get { return (pack == null ? 0 : pack.Length) + (index == null ? 0 : index.Length); } }

            public Builder(string root, bool fresh, bool resume)
                : this(root, fresh, resume, null, null, null, null)
            {
            }

            public Builder(string root, bool fresh, bool resume,
                string preset, string block, string scope, string variant)
            {
                basis = Base(root);
                this.fresh = fresh;
                planPreset = PlanValue(preset);
                planBlock = PlanValue(block);
                planScope = PlanValue(scope);
                planVariant = PlanValue(variant);
                Directory.CreateDirectory(basis);
                statePath = Path.Combine(basis, fresh ? "fresh-state.txt" : "prepare-state.txt");
                string pending = null;
                if (resume)
                {
                    foreach (string suffix in new[] { "", ".bak" })
                    {
                        try
                        {
                            string text = ReadSmall(statePath + suffix, 2048);
                            if (text == null)
                                continue;
                            Dictionary<string, string> values = new Dictionary<string, string>();
                            foreach (string line in text.Split('\n'))
                            {
                                int equals = line.IndexOf('=');
                                if (equals > 0)
                                    values.Add(line.Substring(0, equals), line.Substring(equals + 1));
                            }
                            string schema = Value(values, "schema");
                            if ((schema != "1" && schema != "2") ||
                                Value(values, "fresh") != (fresh ? "1" : "0"))
                                throw new InvalidDataException("Texture checkpoint mode");
                            if (Value(values, "state") == "complete")
                                break;
                            // A schema-1 checkpoint predates the plan fields.
                            // Resuming it could mix block sizes or variants, so
                            // only schema 2 with the exact plan is resumable.
                            if (schema != "2" || !PlanMatches(values))
                            {
                                pending = null;
                                PriorActiveSeconds = 0;
                                break;
                            }
                            pending = Value(values, "stage");
                            PriorActiveSeconds = double.Parse(Value(values, "activeSeconds"),
                                CultureInfo.InvariantCulture);
                            if (double.IsNaN(PriorActiveSeconds) || double.IsInfinity(PriorActiveSeconds) ||
                                PriorActiveSeconds < 0)
                                throw new InvalidDataException("Texture elapsed time");
                            break;
                        }
                        catch
                        {
                            pending = null;
                            PriorActiveSeconds = 0;
                        }
                    }
                }
                if (fresh && resume && pending == null)
                    throw new InvalidDataException("No resumable Fresh texture generation");
                if (pending != null && (pending.Length != 34 || !pending.StartsWith("s_", StringComparison.Ordinal)))
                    throw new InvalidDataException("Unsafe texture staging identity");
                if (pending != null)
                    foreach (char c in pending.Substring(2))
                        if (!((c >= '0' && c <= '9') || (c >= 'a' && c <= 'f')))
                            throw new InvalidDataException("Unsafe texture staging identity");
                stage = pending ?? "s_" + Guid.NewGuid().ToString("N");
                string directory = Path.Combine(basis, stage);
                Directory.CreateDirectory(directory);
                packPath = Path.Combine(directory, PackName);
                indexPath = Path.Combine(directory, IndexName);
                pack = new FileStream(packPath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.Read);
                index = new FileStream(indexPath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.Read);
                try
                {
                    if (pack.Length == 0 && index.Length == 0)
                    {
                        using (BinaryWriter writer = new BinaryWriter(pack, Encoding.UTF8, true))
                            WriteHeader(writer, PackMagic, new byte[32], 0, 0);
                        using (BinaryWriter writer = new BinaryWriter(index, Encoding.UTF8, true))
                            WriteHeader(writer, IndexMagic, new byte[32], 0, 0);
                        pack.Flush(true);
                        index.Flush(true);
                    }
                    Recover();
                    SaveState("running", PriorActiveSeconds);
                }
                catch
                {
                    Dispose();
                    throw;
                }
            }

            void Recover()
            {
                if (pack.Length < HeaderBytes || index.Length < HeaderBytes ||
                    pack.Length > MaximumPackBytes ||
                    index.Length > HeaderBytes + (long)MaximumRecords * IndexBytes)
                    throw new InvalidDataException("Invalid texture staging lengths");
                pack.Position = 0;
                index.Position = 0;
                using (BinaryReader reader = new BinaryReader(pack, Encoding.UTF8, true))
                    CheckHeader(reader, PackMagic, new byte[32], 0, 0);
                using (BinaryReader reader = new BinaryReader(index, Encoding.UTF8, true))
                    CheckHeader(reader, IndexMagic, new byte[32], 0, 0);

                long validIndex = HeaderBytes;
                long end = HeaderBytes;
                using (BinaryReader reader = new BinaryReader(index, Encoding.UTF8, true))
                {
                    while (index.Length - index.Position >= IndexBytes)
                    {
                        Entry entry;
                        try
                        {
                            entry = DecodeEntry(ReadExact(reader, IndexBytes));
                            if (entry.Offset != end || entry.Offset + entry.Length > pack.Length)
                                break;
                            ReadStagedEntry(entry);
                        }
                        catch
                        {
                            break;
                        }
                        entries[entry.Key] = entry;
                        end = entry.Offset + entry.Length;
                        validIndex = index.Position;
                        if (entries.Count > MaximumRecords)
                            throw new InvalidDataException("Texture staging count bound");
                    }
                }
                index.SetLength(validIndex);
                pack.SetLength(end);
                index.Position = validIndex;
                pack.Position = end;
            }

            byte[] ReadStagedEntry(Entry entry)
            {
                if (entry.Offset > pack.Length - entry.Length)
                    throw new InvalidDataException("Truncated staged texture payload");
                long previous = pack.Position;
                try
                {
                    pack.Position = entry.Offset;
                    using (BinaryReader reader = new BinaryReader(pack, Encoding.UTF8, true))
                    {
                        byte[] bytes = ReadExact(reader, entry.Length);
                        if (!Equal(Sha(bytes), entry.Sha))
                            throw new InvalidDataException("Staged texture payload SHA mismatch");
                        return bytes;
                    }
                }
                finally
                {
                    pack.Position = previous;
                }
            }

            public bool TryRead(uint key, out TextureBlob blob)
            {
                blob = null;
                Entry entry;
                if (!entries.TryGetValue(key, out entry))
                    return false;
                try
                {
                    blob = new TextureBlob
                    {
                        Key = entry.Key,
                        SourceHash = entry.SourceHash,
                        Width = entry.Width,
                        Height = entry.Height,
                        Mips = entry.Mips,
                        Format = entry.Format,
                        Data = ReadStagedEntry(entry),
                    };
                    return true;
                }
                catch
                {
                    return false;
                }
            }

            public bool Contains(uint key)
            {
                return entries.ContainsKey(key);
            }

            public bool MarkTouched(uint key)
            {
                Entry entry;
                if (!entries.TryGetValue(key, out entry))
                    return false;
                ReadStagedEntry(entry);
                touched.Add(key);
                return true;
            }

            public void Append(uint key, ulong sourceHash, ushort width, ushort height,
                byte mips, Format format, byte[] payload)
            {
                if (payload == null || payload.Length < 1 || payload.Length > MaximumBlobBytes)
                    throw new InvalidDataException("Texture payload bounds");
                Entry old;
                byte[] sha = Sha(payload);
                if (entries.TryGetValue(key, out old) && Equal(old.Sha, sha))
                {
                    ReadStagedEntry(old);
                    touched.Add(key);
                    return;
                }
                if (entries.Count >= MaximumRecords && !entries.ContainsKey(key) ||
                    pack.Length > MaximumPackBytes - payload.Length ||
                    index.Length > HeaderBytes + (long)MaximumRecords * IndexBytes - IndexBytes)
                    throw new InvalidDataException("Texture staging bound exceeded");
                Entry entry = new Entry
                {
                    Key = key,
                    SourceHash = sourceHash,
                    Offset = pack.Length,
                    Length = payload.Length,
                    Width = width,
                    Height = height,
                    Mips = mips,
                    Format = format,
                    Sha = sha,
                };
                ValidateMetadata(entry);
                pack.Position = entry.Offset;
                pack.Write(payload, 0, payload.Length);
                pack.Flush(true);
                Boundary("pack-record-durable");
                byte[] row = EncodeEntry(entry);
                index.Position = index.Length;
                index.Write(row, 0, row.Length);
                index.Flush(true);
                Boundary("index-record-durable");
                entries[key] = entry;
                touched.Add(key);
            }

            static string Value(Dictionary<string, string> values, string key)
            {
                string value;
                return values.TryGetValue(key, out value) ? value : string.Empty;
            }

            static string PlanValue(string value)
            {
                return string.IsNullOrEmpty(value) ? "-" : value;
            }

            bool PlanMatches(Dictionary<string, string> values)
            {
                return Value(values, "preset") == planPreset &&
                       Value(values, "block") == planBlock &&
                       Value(values, "scope") == planScope &&
                       Value(values, "variant") == planVariant;
            }

            public void SaveState(string state, double activeSeconds)
            {
                AtomicText(statePath, "schema=2\nstage=" + stage + "\nfresh=" + (fresh ? "1" : "0") +
                    "\nstate=" + state + "\nactiveSeconds=" +
                    activeSeconds.ToString("R", CultureInfo.InvariantCulture) +
                    "\nretained=" + entries.Count +
                    "\npreset=" + planPreset +
                    "\nblock=" + planBlock +
                    "\nscope=" + planScope +
                    "\nvariant=" + planVariant + "\n");
            }

            public Statistics Completion { get; private set; }

            public Statistics Commit(int expectedRecords, Func<TextureBlob, bool> validator,
                double activeSeconds, Func<bool> cancelled = null)
            {
                using (IEnumerator<int> steps = Seal(expectedRecords, validator, activeSeconds, cancelled))
                    while (steps.MoveNext()) { }
                return Completion;
            }

            public IEnumerator<int> Seal(int expectedRecords, Func<TextureBlob, bool> validator,
                double activeSeconds, Func<bool> cancelled = null)
            {
                if (expectedRecords < 1 || expectedRecords > MaximumRecords || entries.Count != expectedRecords)
                    throw new InvalidDataException("Incomplete texture inventory cannot commit");
                List<Entry> selected = new List<Entry>(entries.Values);
                selected.Sort((a, b) => a.Key.CompareTo(b.Key));

                byte[] body = new byte[selected.Count * IndexBytes];
                long packEnd = HeaderBytes;
                Dictionary<string, long> seen = new Dictionary<string, long>(StringComparer.Ordinal);
                List<Entry> sealedEntries = new List<Entry>(selected.Count);
                for (int i = 0; i < selected.Count; i++)
                {
                    Entry source = selected[i];
                    string shaKey = Hex(source.Sha);
                    long existing;
                    long offset;
                    if (seen.TryGetValue(shaKey, out existing))
                        offset = existing;
                    else
                    {
                        offset = packEnd;
                        seen.Add(shaKey, offset);
                        packEnd += source.Length;
                    }
                    Entry entry = new Entry
                    {
                        Key = source.Key,
                        SourceHash = source.SourceHash,
                        Offset = offset,
                        Length = source.Length,
                        Width = source.Width,
                        Height = source.Height,
                        Mips = source.Mips,
                        Format = source.Format,
                        Sha = source.Sha,
                    };
                    sealedEntries.Add(entry);
                    Buffer.BlockCopy(EncodeEntry(entry), 0, body, i * IndexBytes, IndexBytes);
                }
                byte[] id = Sha(body);
                string identity = Hex(id);
                string destination = Path.Combine(basis, "g_" + identity);
                string temporary = Path.Combine(basis, "seal_" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(temporary);
                using (FileStream packOut = new FileStream(Path.Combine(temporary, PackName), FileMode.CreateNew, FileAccess.Write, FileShare.None))
                using (FileStream indexOut = new FileStream(Path.Combine(temporary, IndexName), FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    using (BinaryWriter writer = new BinaryWriter(packOut, Encoding.UTF8, true))
                        WriteHeader(writer, PackMagic, id, selected.Count, packEnd - HeaderBytes);
                    int sealedRecords = 0;
                    HashSet<long> writtenOffsets = new HashSet<long>();
                    for (int i = 0; i < selected.Count; i++)
                    {
                        Entry source = selected[i];
                        Entry entry = sealedEntries[i];
                        if (cancelled != null && cancelled())
                            throw new OperationCanceledException("Texture promotion cancelled");
                        byte[] bytes = ReadStagedEntry(source);
                        TextureBlob blob = new TextureBlob
                        {
                            Key = entry.Key,
                            SourceHash = entry.SourceHash,
                            Width = entry.Width,
                            Height = entry.Height,
                            Mips = entry.Mips,
                            Format = entry.Format,
                            Data = bytes,
                        };
                        if (validator != null && !validator(blob))
                            throw new InvalidDataException("Texture full validation failed");
                        if (writtenOffsets.Add(entry.Offset))
                            packOut.Write(bytes, 0, bytes.Length);
                        yield return ++sealedRecords;
                    }
                    packOut.Flush(true);
                    Boundary("sealed-pack-durable");
                    using (BinaryWriter writer = new BinaryWriter(indexOut, Encoding.UTF8, true))
                        WriteHeader(writer, IndexMagic, id, selected.Count, body.Length);
                    indexOut.Write(body, 0, body.Length);
                    indexOut.Flush(true);
                    Boundary("sealed-index-durable");
                }
                if (cancelled != null && cancelled())
                    throw new OperationCanceledException("Texture promotion cancelled");
                lock (Gate)
                {
                    if (!Directory.Exists(destination))
                        Directory.Move(temporary, destination);
                    else
                    {
                        bool existingValid = true;
                        try { LoadGeneration(basis, identity); }
                        catch { existingValid = false; }
                        if (existingValid)
                        {
                            Directory.Delete(temporary, true);
                        }
                        else
                        {
                            Directory.Delete(destination, true);
                            Directory.Move(temporary, destination);
                        }
                    }
                    cachedRoot = basis;
                    cached.Clear();
                    pointers.Clear();
                    Generation generation = LoadGeneration(basis, identity);
                    foreach (Entry entry in generation.Entries.Values)
                        ReadEntry(Path.Combine(generation.Directory, PackName), entry);
                    Boundary("before-promotion");
                    AtomicText(Path.Combine(basis, "current.txt"), "texture-v1\n" + identity + "\n");
                    pointers.Clear();
                    // Only one compressed pack generation is kept. The runtime
                    // reads current.txt, so every other generation is dead
                    // weight on a 640x480 handheld.
                    try
                    {
                        // The promoted directory is named "g_<generation>".
                        // Compare the full directory name, not the bare
                        // generation hash, or the cleanup deletes the pack it
                        // has just sealed.
                        string keepDirectory = Path.GetFileName(destination);
                        foreach (string stale in Directory.GetDirectories(basis))
                            if (!string.Equals(Path.GetFileName(stale), keepDirectory, StringComparison.Ordinal))
                                Directory.Delete(stale, true);
                    }
                    catch (Exception)
                    {
                        // A stale directory never invalidates the committed pack.
                    }
                }
                Completion = GetStatistics(Path.GetDirectoryName(basis));
                try
                {
                    Boundary("after-promotion");
                    SaveState("complete", activeSeconds);
                }
                catch (Exception ex)
                {
                    Completion.Error = "Committed texture pair; metadata update failed: " + ex.Message;
                }
                yield break;
            }

            public void Dispose()
            {
                if (index != null)
                    index.Dispose();
                index = null;
                if (pack != null)
                    pack.Dispose();
                pack = null;
            }
        }
    }
}
