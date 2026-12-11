using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    /// <summary>
    /// Append-only, indexed storage for device-generated FAR resources.
    /// Payload segments and fixed-size index journals are independently bounded.
    /// Existing cooker-cache records are deliberately outside this store.
    /// </summary>
    public static class PortableRuntimeV2FarPackStore
    {
        public delegate bool WriteBudget(string root, long bytes, out string error);

        public const int FormatVersion = 1;
        public const int MaximumPayloadBytes = 4 * 1024 * 1024;
        public const int MaximumPackBytes = 16 * 1024 * 1024;
        public const int MaximumIndexBytes = 4 * 1024 * 1024;
        public const int MaximumPackSegments = 256;
        public const int MaximumIndexSegments = 16;
        private const int MaximumMappingCache = 4096;
        public const int MaximumIndexRecords = 200000;
        public const int MaximumPayloadRecords = 120000;
        public const int MaximumGeometryReferences = 16000;
        public const int MaximumConditionMappings = 60000;

        private const int PackHeaderBytes = 52;
        private const int IndexRecordBytes = 256;
        private const int IndexRecordBodyBytes = IndexRecordBytes - sizeof(uint);
        private const int IndexTypeOffset = 6;
        private const int MappingIndexEntryBytes = 44;
        private const int MappingIndexHeaderBytes = 16;
        private const int MappingIndexSegmentBytes = 12;
        private const int MappingIndexVersion = 1;
        private const string MappingIndexFileName = "map-index-v1.bin";
        private const int SourceMapHeaderBytes = 16;
        private const int SourceMapRecordBytes = 48;
        private const int SourceMapVersion = 1;

        // Bounded per-entry managed-size estimates for the diagnostic census.
        // Deliberately generous: the census only has to separate a 10 MB FAR
        // catalog from a 100 MB one, not to be byte exact.
        private const int PayloadEntryBytes = 120;
        private const int ValidatedEntryBytes = 56;
        private const int GeometryEntryBytes = 140;
        private const int MappingEntryBytes = 88;
        private const int SourceMapEntryBytes = 88;
        private const int DecodedEntryBytes = 96;
        private const int ConditionMappingEntryBytes = 200;
        private const int HashPoolEntryBytes = 72;
        private const int StringPoolEntryBytes = 64;
        private const string SourceMapFileName = "source-map-v1.bin";
        private static readonly byte[] SourceMapMagic = Encoding.ASCII.GetBytes("PRV2SRC1");
        private const string DecodedFileName = "decoded-v1.bin";
        private const string DecodedIndexFileName = "decoded-v1.idx";
        private const int DecodedIndexHeaderBytes = 16;
        private const int DecodedIndexRecordBytes = 84;
        private const int DecodedIndexVersion = 1;
        private static readonly byte[] DecodedIndexMagic = Encoding.ASCII.GetBytes("PRV2DEC1");
        private const byte IndexPayload = 1;
        private const byte IndexGeometryReference = 2;
        private const byte IndexConditionMapping = 3;
        private const byte EncodingRaw = 0;
        private const byte EncodingGzip = 1;
        public const byte GeometryPayloadKind = 1;
        public const byte ColorsPayloadKind = 2;
        private const byte PayloadGeometry = GeometryPayloadKind;
        private const byte PayloadColors = ColorsPayloadKind;
        private static readonly byte[] PackMagic = Encoding.ASCII.GetBytes("FARP");
        private static readonly byte[] IndexMagic = Encoding.ASCII.GetBytes("FIDX");
        private static readonly uint[] CrcTable = CreateCrcTable();
        private static readonly object StatesGate = new object();
        private static readonly Dictionary<string, StoreState> States =
            new Dictionary<string, StoreState>(StringComparer.OrdinalIgnoreCase);
        private static readonly Queue<string> StateOrder = new Queue<string>();
#if UNITY_EDITOR
        // Opt-in Editor fixture counters. No fields, branches or methods from
        // this instrumentation exist in an Android player assembly.
        private static bool editorMeasureIo;
        private static readonly long[] editorIo = new long[9];
        public static void ResetEditorIoCounters(bool enabled)
        {
            editorMeasureIo = false;
            for (int i = 0; i < editorIo.Length; i++) System.Threading.Interlocked.Exchange(ref editorIo[i], 0);
            editorMeasureIo = enabled;
        }
        public static long[] ReadEditorIoCounters()
        {
            var snapshot = new long[editorIo.Length];
            for (int i = 0; i < snapshot.Length; i++) snapshot[i] = System.Threading.Interlocked.Read(ref editorIo[i]);
            return snapshot;
        }
        private static void CountEditorIo(int counter, long value = 1)
        {
            if (editorMeasureIo) System.Threading.Interlocked.Add(ref editorIo[counter], value);
        }
#endif

        public sealed class ConditionMapping
        {
            public string GeometryPayloadId;
            public string ColorPayloadId;
            public string SourceFingerprint;
            public string PolicyFingerprint;
            public string InputColorFingerprint;
            public int Climate;
            public int Season;
            public int WindowStyle;
            public ulong InputMeshHash;
            public ulong CandidateMeshHash;
        }

        public struct Statistics
        {
            public int GeometryPayloadCount;
            public int ColorPayloadCount;
            public int GeometryReferenceCount;
            public int ConditionMappingCount;
            public int PackSegmentCount;
            public int IndexSegmentCount;
            public int PhysicalFileCount;
            public long PackedPayloadBytes;
            public long PhysicalBytes;
            public string LoadError;
        }

        private sealed class StoreState
        {
            public readonly object Gate = new object();
            public string Root;
            public string LoadError;
            public int IndexRecords;
            public int IndexSegments;
            public int PackSegments;
            public long IndexedPayloadBytes;
            public bool ForceNewPackSegment;
            public bool ForceNewIndexSegment;
            public readonly Dictionary<string, PayloadLocation> Payloads =
                new Dictionary<string, PayloadLocation>(StringComparer.Ordinal);
            public readonly HashSet<string> ValidatedPayloads =
                new HashSet<string>(StringComparer.Ordinal);
            public readonly Dictionary<string, GeometryReference> GeometryReferences =
                new Dictionary<string, GeometryReference>(StringComparer.Ordinal);
            // Keep only the compact index in memory; full condition mappings
            // are read from the existing index journal on first use.
            public readonly Dictionary<HashKey, MappingLocation> MappingIndex =
                new Dictionary<HashKey, MappingLocation>();
            public bool MappingIndexSidecar;
            // Source-derived shortcut: a hash of the exact live source mesh
            // plus its climate/season/window identity maps straight to the
            // condition-mapping id, so repeat visits never rebuild the proxy
            // just to rediscover the same mapping.
            public readonly Dictionary<SourceKey, string> SourceMap =
                new Dictionary<SourceKey, string>();
            public int SourceMapCount;
            // Decompressed payload cache: repeat visits skip inflate entirely.
            public readonly Dictionary<DecodedKey, DecodedLocation> Decoded =
                new Dictionary<DecodedKey, DecodedLocation>();
            public readonly Dictionary<string, ConditionMapping> MappingCache =
                new Dictionary<string, ConditionMapping>(StringComparer.Ordinal);
            public readonly Dictionary<string, ConditionMapping> Mappings =
                new Dictionary<string, ConditionMapping>(StringComparer.Ordinal);
            public readonly Dictionary<int, string> IndexPaths =
                new Dictionary<int, string>();
            public readonly Dictionary<int, FileStream> IndexStreams =
                new Dictionary<int, FileStream>();
            public readonly Dictionary<int, long> IndexedPackEnds =
                new Dictionary<int, long>();
            // Hash values repeat far more often than the mappings that carry
            // them: a policy fingerprint or a shared payload id can appear in
            // tens of thousands of records. Interning on the raw 32 bytes
            // avoids allocating and hashing a hex string per occurrence.
            public readonly Dictionary<HashKey, string> HashPool =
                new Dictionary<HashKey, string>();
            // Internal to the store state so the diagnostic census can size it.
            public readonly Dictionary<string, string> StringPool =
                new Dictionary<string, string>(StringComparer.Ordinal);

            // Payload ids and fingerprints repeat across tens of thousands of
            // condition mappings. Keeping one instance per distinct value cuts
            // the managed FAR catalog without changing the pack format or any
            // equality check.
            public string Intern(string value)
            {
                if (value == null)
                    return null;
                if (StringPool.TryGetValue(value, out string existing))
                    return existing;
                StringPool[value] = value;
                return value;
            }

            public void CloseIndexStreams()
            {
                foreach (FileStream stream in IndexStreams.Values)
                {
                    try { stream.Dispose(); } catch { }
                }
                IndexStreams.Clear();
            }
        }

        private sealed class MappingLocation
        {
            public int Segment;
            public long Offset;
        }

        private readonly struct DecodedKey : IEquatable<DecodedKey>
        {
            private readonly HashKey geometry;
            private readonly HashKey color;

            public DecodedKey(HashKey geometry, HashKey color)
            {
                this.geometry = geometry;
                this.color = color;
            }

            public bool Equals(DecodedKey other)
            {
                return geometry.Equals(other.geometry) && color.Equals(other.color);
            }

            public override bool Equals(object obj)
            {
                return obj is DecodedKey other && Equals(other);
            }

            public override int GetHashCode()
            {
                unchecked { return geometry.GetHashCode() * 397 ^ color.GetHashCode(); }
            }
        }

        private sealed class DecodedLocation
        {
            public long Offset;
            public int GeometryLength;
            public int ColorLength;
            public uint Crc;
        }

        private readonly struct SourceKey : IEquatable<SourceKey>
        {
            public readonly ulong A;
            public readonly ulong B;

            public SourceKey(ulong a, ulong b)
            {
                A = a;
                B = b;
            }

            public bool Equals(SourceKey other)
            {
                return A == other.A && B == other.B;
            }

            public override bool Equals(object obj)
            {
                return obj is SourceKey other && Equals(other);
            }

            public override int GetHashCode()
            {
                unchecked
                {
                    return (int)A ^ (int)B ^ ((int)(A >> 32) * 397) ^ ((int)(B >> 32) * 331);
                }
            }
        }

        private readonly struct HashKey : IEquatable<HashKey>
        {
            private readonly ulong a;
            private readonly ulong b;
            private readonly ulong c;
            private readonly ulong d;

            public HashKey(ulong a, ulong b, ulong c, ulong d)
            {
                this.a = a;
                this.b = b;
                this.c = c;
                this.d = d;
            }

            public bool Equals(HashKey other)
            {
                return a == other.a && b == other.b && c == other.c && d == other.d;
            }

            public override bool Equals(object obj)
            {
                return obj is HashKey other && Equals(other);
            }

            public override int GetHashCode()
            {
                unchecked
                {
                    int hash = (int)a ^ (int)(a >> 32);
                    hash = (hash * 397) ^ ((int)b ^ (int)(b >> 32));
                    hash = (hash * 397) ^ ((int)c ^ (int)(c >> 32));
                    hash = (hash * 397) ^ ((int)d ^ (int)(d >> 32));
                    return hash;
                }
            }

            public void WriteTo(byte[] bytes, int offset)
            {
                WriteInt64LittleEndian(bytes, offset, (long)a);
                WriteInt64LittleEndian(bytes, offset + 8, (long)b);
                WriteInt64LittleEndian(bytes, offset + 16, (long)c);
                WriteInt64LittleEndian(bytes, offset + 24, (long)d);
            }
        }

        private sealed class PayloadLocation
        {
            public byte Kind;
            public int Segment;
            public long Offset;
            public int StoredLength;
            public int RawLength;
            public uint StoredCrc;
        }

        private sealed class GeometryReference
        {
            public string PayloadId;
            public string SourceFingerprint;
            public string PolicyFingerprint;
        }

        private sealed class IndexEntry
        {
            public byte Type;
            public byte Kind;
            public HashKey Key;
            public string KeyHash;
            public string RefA;
            public string RefB;
            public string SourceFingerprint;
            public string PolicyFingerprint;
            public string InputColorFingerprint;
            public int Climate;
            public int Season;
            public int WindowStyle;
            public ulong InputMeshHash;
            public ulong CandidateMeshHash;
            public int Segment;
            public long Offset;
            public int StoredLength;
            public int RawLength;
            public uint PayloadCrc;
        }

        public static bool TryReadMapping(
            string root,
            string mappingId,
            string sourceFingerprint,
            string policyFingerprint,
            string inputColorFingerprint,
            int climate,
            int season,
            int windowStyle,
            ulong inputMeshHash,
            out ConditionMapping mapping,
            out string error)
        {
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_FPS_BOTTLENECK_DIAGNOSTICS
            using (PortableRuntimeV2FpsBottleneckDiagnostics.Enter(PortableRuntimeV2FpsStage.Mapping))
            {
#endif

            mapping = null;
            error = null;
            if (!TryGetState(root, out StoreState state, out error))
                return false;

            lock (state.Gate)
            {
                ConditionMapping found;
                if (!TryResolveMappingLocked(state, mappingId, out found, out error))
                {
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_FPS_BOTTLENECK_DIAGNOSTICS
                    if (string.IsNullOrEmpty(error))
                        PortableRuntimeV2FpsBottleneckDiagnostics.Count(PortableRuntimeV2FpsEvent.MappingAbsent);
#endif
                    return false;
                }
                if (!Same(found.SourceFingerprint, sourceFingerprint) ||
                    !Same(found.PolicyFingerprint, policyFingerprint) ||
                    !Same(found.InputColorFingerprint, inputColorFingerprint) ||
                    found.Climate != climate || found.Season != season ||
                    found.WindowStyle != windowStyle || found.InputMeshHash != inputMeshHash)
                {
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_FPS_BOTTLENECK_DIAGNOSTICS
                    PortableRuntimeV2FpsBottleneckDiagnostics.Count(PortableRuntimeV2FpsEvent.MappingMismatch);
#endif
                    error = "condition index metadata does not match the exact source, policy, or condition";
                    return false;
                }
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_FPS_BOTTLENECK_DIAGNOSTICS
                PortableRuntimeV2FpsBottleneckDiagnostics.Count(PortableRuntimeV2FpsEvent.MappingFound);
#endif
                mapping = Clone(found);
                return true;
            }
        
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_FPS_BOTTLENECK_DIAGNOSTICS
            }
#endif
}

        public static bool TryReadGeometryReference(
            string root,
            string geometryIdentity,
            string sourceFingerprint,
            string policyFingerprint,
            out string geometryPayloadId,
            out string error)
        {
            geometryPayloadId = null;
            error = null;
            if (!TryGetState(root, out StoreState state, out error))
                return false;

            lock (state.Gate)
            {
                GeometryReference found;
                if (!state.GeometryReferences.TryGetValue(geometryIdentity ?? string.Empty, out found))
                    return false;
                if (!Same(found.SourceFingerprint, sourceFingerprint) ||
                    !Same(found.PolicyFingerprint, policyFingerprint))
                {
                    error = "geometry index fingerprint does not match the source or simplification policy";
                    return false;
                }
                geometryPayloadId = found.PayloadId;
                return true;
            }
        }

        public static bool TryReadPayload(
            string root,
            string payloadId,
            byte payloadKind,
            out byte[] payload,
            out bool cacheHit,
            out string error)
        {
#if UNITY_EDITOR
            using (PortableRuntimeV2FarCostProbe.Enter(16,"TryReadPayload"))
            {
#endif

            payload = null;
            cacheHit = false;
            error = null;
            if (!TryGetState(root, out StoreState state, out error))
                return false;

            lock (state.Gate)
            {
                PayloadLocation location;
                if (!state.Payloads.TryGetValue(payloadId ?? string.Empty, out location))
                    return false;
                if (location.Kind != payloadKind)
                {
                    error = "payload index kind mismatch";
                    return false;
                }
                long payloadStarted = System.Diagnostics.Stopwatch.GetTimestamp();
                bool payloadRead = TryReadPayloadAtLocation(root, payloadId, location, out payload, out error);
                double payloadMs = (System.Diagnostics.Stopwatch.GetTimestamp() - payloadStarted) *
                    1000.0 / System.Diagnostics.Stopwatch.Frequency;
                if (payloadMs >= 20.0)
                {
                    UnityEngine.Debug.Log("[PRV2 LOAD] far-payload kind=" + payloadKind +
                        " rawBytes=" + location.RawLength.ToString(System.Globalization.CultureInfo.InvariantCulture) +
                        " ms=" + payloadMs.ToString("F1", System.Globalization.CultureInfo.InvariantCulture));
                }
                if (!payloadRead)
                {
                    state.ValidatedPayloads.Remove(payloadId);
                    return false;
                }
                state.ValidatedPayloads.Add(payloadId);
                cacheHit = true;
                return true;
            }
        
#if UNITY_EDITOR
            }
#endif
}

        public static bool TryGetStatistics(string root, out Statistics statistics, out string error)
        {
            statistics = new Statistics();
            error = null;
            if (!TryGetState(root, out StoreState state, out error))
                return false;

            lock (state.Gate)
            {
                statistics.GeometryReferenceCount = state.GeometryReferences.Count;
                statistics.ConditionMappingCount = state.MappingIndex.Count;
                statistics.PackSegmentCount = state.PackSegments;
                statistics.IndexSegmentCount = state.IndexSegments;
                statistics.PackedPayloadBytes = state.IndexedPayloadBytes;
                statistics.LoadError = state.LoadError;
                foreach (KeyValuePair<string, PayloadLocation> item in state.Payloads)
                {
                    if (item.Value.Kind == PayloadGeometry)
                        statistics.GeometryPayloadCount++;
                    else if (item.Value.Kind == PayloadColors)
                        statistics.ColorPayloadCount++;
                }

                try
                {
                    if (Directory.Exists(state.Root))
                    {
                        string[] paths = Directory.GetFiles(state.Root, "*.pak", SearchOption.TopDirectoryOnly);
                        string[] indexes = Directory.GetFiles(state.Root, "*.idx", SearchOption.TopDirectoryOnly);
                        statistics.PhysicalFileCount = paths.Length + indexes.Length;
                        for (int i = 0; i < paths.Length; i++)
                            statistics.PhysicalBytes += new FileInfo(paths[i]).Length;
                        for (int i = 0; i < indexes.Length; i++)
                            statistics.PhysicalBytes += new FileInfo(indexes[i]).Length;
                    }
                }
                catch (Exception exception)
                {
                    error = "FAR pack statistics could not inspect bounded segment files: " +
                        exception.GetType().Name + ": " + exception.Message;
                    return false;
                }
                return true;
            }
        }

        // The payload gate charges pack+index, then AppendIndex charges that
        // index once more; one mapping adds the third index budget request.
        public static long MaximumColorPublicationBudget(int rawBytes)
        {
            if(rawBytes<=0||rawBytes>MaximumPayloadBytes)throw new ArgumentOutOfRangeException("rawBytes");
            return checked((long)PackHeaderBytes+rawBytes+3L*IndexRecordBytes);
        }

        public static bool TryWritePayload(
            string root,
            byte payloadKind,
            byte[] payload,
            WriteBudget budget,
            out string payloadId,
            out bool reused,
            out long bytesWritten,
            out string error)
        {
#if UNITY_EDITOR
            using (PortableRuntimeV2FarCostProbe.Enter(17,"TryWritePayload"))
            {
#endif

            payloadId = null;
            reused = false;
            bytesWritten = 0;
            error = null;
            if (payloadKind != PayloadGeometry && payloadKind != PayloadColors)
                return Fail("unsupported FAR payload kind", out error);
            if (payload == null || payload.Length == 0 || payload.Length > MaximumPayloadBytes)
                return Fail("FAR payload is empty or exceeds the bounded payload size", out error);
            if (!TryGetState(root, out StoreState state, out error))
                return false;

            lock (state.Gate)
            {
                if (state.LoadError != null)
                    return Fail("FAR pack index is unavailable: " + state.LoadError, out error);

                payloadId = ComputePayloadId(payloadKind, payload);
                PayloadLocation existing;
                byte[] verifiedExisting;
                string readError;
                if (state.Payloads.TryGetValue(payloadId, out existing) &&
                    existing.Kind == payloadKind &&
                    TryReadPayloadAtLocation(root, payloadId, existing, out verifiedExisting, out readError) &&
                    BytesEqual(payload, verifiedExisting))
                {
                    reused = true;
                    return true;
                }

                if (state.IndexRecords >= MaximumIndexRecords)
                    return Fail("FAR index record count reached its hard bound", out error);
                if (!TryChooseIndexAppend(root, state, out _, out error))
                    return false;

                byte encoding;
                byte[] stored = Compress(payload, out encoding);
                uint storedCrc = ComputeCrc32(stored, 0, stored.Length);
                int recordBytes = checked(PackHeaderBytes + stored.Length);
                if (recordBytes > MaximumPackBytes)
                    return Fail("FAR payload record exceeds one bounded pack segment", out error);

                long requiredGrowth = (long)recordBytes + IndexRecordBytes;
                if (budget != null && !budget(root, requiredGrowth, out error))
                    return false;

                int segment;
                long offset;
                if (!TryChoosePackAppend(root, state, recordBytes, out segment, out offset, out error))
                    return false;
                string packPath = GetPackPath(root, segment);
                try
                {
                    using (FileStream file = new FileStream(
                        packPath, FileMode.OpenOrCreate, FileAccess.Write, FileShare.Read))
                    using (BinaryWriter writer = new BinaryWriter(file))
                    {
                        if (file.Length != offset)
                            return Fail("pack append position changed; the segment was retained and not rewritten", out error);
                        file.Position = offset;
                        writer.Write(PackMagic);
                        writer.Write((ushort)FormatVersion);
                        writer.Write(payloadKind);
                        writer.Write(encoding);
                        writer.Write(payload.Length);
                        writer.Write(stored.Length);
                        writer.Write(HexToBytes(payloadId));
                        writer.Write(storedCrc);
                        writer.Write(stored);
                        writer.Flush();
                        file.Flush(true);
#if UNITY_EDITOR
                        CountEditorIo(4);
                        CountEditorIo(5, recordBytes);
#endif
                    }

                    IndexEntry entry = new IndexEntry
                    {
                        Type = IndexPayload,
                        Kind = payloadKind,
                        KeyHash = payloadId,
                        Segment = segment,
                        Offset = offset,
                        StoredLength = stored.Length,
                        RawLength = payload.Length,
                        PayloadCrc = storedCrc,
                    };
                    if (!AppendIndex(root, state, entry, budget, out error))
                    {
                        state.ForceNewPackSegment = true;
                        return false;
                    }

                    state.Payloads[payloadId] = new PayloadLocation
                    {
                        Kind = payloadKind,
                        Segment = segment,
                        Offset = offset,
                        StoredLength = stored.Length,
                        RawLength = payload.Length,
                        StoredCrc = storedCrc,
                    };
                    state.IndexedPackEnds[segment] = offset + recordBytes;
                    state.IndexedPayloadBytes += recordBytes;
                    bytesWritten = recordBytes + IndexRecordBytes;

                    byte[] roundTrip;
                    if (!TryReadPayloadAtLocation(
                            root, payloadId, state.Payloads[payloadId], out roundTrip, out error) ||
                        !BytesEqual(payload, roundTrip))
                        return Fail("FAR pack payload failed immediate checksum/readback validation", out error);
                    state.ValidatedPayloads.Add(payloadId);
                    return true;
                }
                catch (Exception exception)
                {
                    state.ForceNewPackSegment = true;
                    return Fail("FAR pack payload append failed without rewriting existing records: " +
                        exception.GetType().Name + ": " + exception.Message, out error);
                }
            }
        
#if UNITY_EDITOR
            }
#endif
}

        public static bool TryWriteGeometryReference(
            string root,
            string geometryIdentity,
            string geometryPayloadId,
            string sourceFingerprint,
            string policyFingerprint,
            WriteBudget budget,
            out long bytesWritten,
            out string error)
        {
#if UNITY_EDITOR
            using (PortableRuntimeV2FarCostProbe.Enter(19,"TryWriteGeometryReference"))
            {
#endif

            bytesWritten = 0;
            error = null;
            if (!IsHash(geometryIdentity) || !IsHash(geometryPayloadId) ||
                !IsHash(sourceFingerprint) || !IsHash(policyFingerprint))
                return Fail("geometry index identity or fingerprint is malformed", out error);
            if (!TryGetState(root, out StoreState state, out error))
                return false;

            lock (state.Gate)
            {
                if (state.LoadError != null)
                    return Fail("FAR pack index is unavailable: " + state.LoadError, out error);

                PayloadLocation payload;
                if (!state.Payloads.TryGetValue(geometryPayloadId, out payload) ||
                    payload.Kind != PayloadGeometry)
                    return Fail("geometry reference points to a missing or non-geometry payload", out error);
                if (!EnsureValidatedPayload(root, state, geometryPayloadId, payload, out error))
                    return false;

                GeometryReference previous;
                if (state.GeometryReferences.TryGetValue(geometryIdentity, out previous) &&
                    Same(previous.PayloadId, geometryPayloadId) &&
                    Same(previous.SourceFingerprint, sourceFingerprint) &&
                    Same(previous.PolicyFingerprint, policyFingerprint))
                    return true;

                IndexEntry entry = new IndexEntry
                {
                    Type = IndexGeometryReference,
                    Kind = PayloadGeometry,
                    KeyHash = geometryIdentity,
                    RefA = geometryPayloadId,
                    SourceFingerprint = sourceFingerprint,
                    PolicyFingerprint = policyFingerprint,
                };
                if (!AppendIndex(root, state, entry, budget, out error))
                    return false;
                state.GeometryReferences[geometryIdentity] = new GeometryReference
                {
                    PayloadId = geometryPayloadId,
                    SourceFingerprint = sourceFingerprint,
                    PolicyFingerprint = policyFingerprint,
                };
                bytesWritten = IndexRecordBytes;
                return true;
            }
        
#if UNITY_EDITOR
            }
#endif
}

        public static bool TryWriteMapping(
            string root,
            string mappingId,
            string geometryPayloadId,
            string colorPayloadId,
            string sourceFingerprint,
            string policyFingerprint,
            string inputColorFingerprint,
            int climate,
            int season,
            int windowStyle,
            ulong inputMeshHash,
            ulong candidateMeshHash,
            WriteBudget budget,
            out long bytesWritten,
            out string error)
        {
#if UNITY_EDITOR
            using (PortableRuntimeV2FarCostProbe.Enter(18,"TryWriteMapping"))
            {
#endif

            bytesWritten = 0;
            error = null;
            if (!IsHash(mappingId) || !IsHash(geometryPayloadId) || !IsHash(colorPayloadId) ||
                !IsHash(sourceFingerprint) || !IsHash(policyFingerprint) ||
                !IsHash(inputColorFingerprint) || inputMeshHash == 0 || candidateMeshHash == 0 ||
                climate < 0 || climate >= 4 || season < 0 || season >= 3 ||
                windowStyle < 0 || windowStyle >= 5)
                return Fail("condition mapping identity, fingerprints, or mesh hashes are invalid", out error);
            if (!TryGetState(root, out StoreState state, out error))
                return false;

            lock (state.Gate)
            {
                if (state.LoadError != null)
                    return Fail("FAR pack index is unavailable: " + state.LoadError, out error);

                PayloadLocation geometry;
                PayloadLocation colors;
                if (!state.Payloads.TryGetValue(geometryPayloadId, out geometry) ||
                    geometry.Kind != PayloadGeometry ||
                    !state.Payloads.TryGetValue(colorPayloadId, out colors) ||
                    colors.Kind != PayloadColors)
                    return Fail("condition mapping points to a missing or mismatched payload", out error);
                if (!EnsureValidatedPayload(root, state, geometryPayloadId, geometry, out error) ||
                    !EnsureValidatedPayload(root, state, colorPayloadId, colors, out error))
                    return false;

                ConditionMapping previous;
                string mappingReadError;
                bool hadPrevious = TryResolveMappingLocked(state, mappingId, out previous, out mappingReadError);
                if (!string.IsNullOrEmpty(mappingReadError))
                    return Fail(mappingReadError, out error);
                if (hadPrevious &&
                    Same(previous.GeometryPayloadId, geometryPayloadId) &&
                    Same(previous.ColorPayloadId, colorPayloadId) &&
                    Same(previous.SourceFingerprint, sourceFingerprint) &&
                    Same(previous.PolicyFingerprint, policyFingerprint) &&
                    Same(previous.InputColorFingerprint, inputColorFingerprint) &&
                    previous.Climate == climate && previous.Season == season &&
                    previous.WindowStyle == windowStyle && previous.InputMeshHash == inputMeshHash &&
                    previous.CandidateMeshHash == candidateMeshHash)
                    return true;

                IndexEntry entry = new IndexEntry
                {
                    Type = IndexConditionMapping,
                    KeyHash = mappingId,
                    RefA = geometryPayloadId,
                    RefB = colorPayloadId,
                    SourceFingerprint = sourceFingerprint,
                    PolicyFingerprint = policyFingerprint,
                    InputColorFingerprint = inputColorFingerprint,
                    Climate = climate,
                    Season = season,
                    WindowStyle = windowStyle,
                    InputMeshHash = inputMeshHash,
                    CandidateMeshHash = candidateMeshHash,
                };
                if (!AppendIndex(root, state, entry, budget, out error))
                    return false;
                state.Mappings[mappingId] = new ConditionMapping
                {
                    GeometryPayloadId = geometryPayloadId,
                    ColorPayloadId = colorPayloadId,
                    SourceFingerprint = sourceFingerprint,
                    PolicyFingerprint = policyFingerprint,
                    InputColorFingerprint = inputColorFingerprint,
                    Climate = climate,
                    Season = season,
                    WindowStyle = windowStyle,
                    InputMeshHash = inputMeshHash,
                    CandidateMeshHash = candidateMeshHash,
                };
                bytesWritten = IndexRecordBytes;
                return true;
            }
        
#if UNITY_EDITOR
            }
#endif
}

        public static string ComputePayloadId(byte payloadKind, byte[] payload)
        {
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_FPS_BOTTLENECK_DIAGNOSTICS
            using (PortableRuntimeV2FpsBottleneckDiagnostics.Enter(PortableRuntimeV2FpsStage.PayloadHash))
            {
#endif

#if UNITY_EDITOR
            using (PortableRuntimeV2FarCostProbe.Enter(22,"ComputePayloadId"))
            {
#endif

            if (payload == null)
                return null;
            byte[] domainPayload = new byte[payload.Length + 1];
            domainPayload[0] = payloadKind;
            Buffer.BlockCopy(payload, 0, domainPayload, 1, payload.Length);
            return ComputeSha256Hex(domainPayload);
        
#if UNITY_EDITOR
            }
#endif

#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_FPS_BOTTLENECK_DIAGNOSTICS
            }
#endif
}

        internal struct FarPackCensus
        {
            public int Payloads;
            public int Validated;
            public int Geometries;
            public int Mappings;
            public int SourceMap;
            public int Decoded;
            public int MappingCache;
            public int IndexStreams;
            public long EstimatedManagedBytes;
        }

        /// <summary>
        /// Diagnostic census: reads counts from an already loaded state without
        /// loading or creating one. Returns false when the root has no state.
        /// </summary>
        internal static bool TryPeekCensus(string root, out FarPackCensus census)
        {
            census = default(FarPackCensus);
            if (string.IsNullOrWhiteSpace(root))
                return false;
            string fullRoot;
            try
            {
                fullRoot = Path.GetFullPath(root);
            }
            catch (Exception)
            {
                return false;
            }

            StoreState state;
            lock (StatesGate)
            {
                StoreState found;
                if (!States.TryGetValue(fullRoot, out found))
                    return false;
                state = found;
            }
            lock (state.Gate)
            {
                census.Payloads = state.Payloads.Count;
                census.Validated = state.ValidatedPayloads.Count;
                census.Geometries = state.GeometryReferences.Count;
                census.Mappings = state.MappingIndex.Count;
                census.SourceMap = state.SourceMap.Count;
                census.Decoded = state.Decoded.Count;
                census.MappingCache = state.MappingCache.Count;
                census.IndexStreams = state.IndexStreams.Count;

                census.EstimatedManagedBytes =
                    state.Payloads.Count * (long)PayloadEntryBytes +
                    state.ValidatedPayloads.Count * (long)ValidatedEntryBytes +
                    state.GeometryReferences.Count * (long)GeometryEntryBytes +
                    state.MappingIndex.Count * (long)MappingEntryBytes +
                    state.SourceMap.Count * (long)SourceMapEntryBytes +
                    state.Decoded.Count * (long)DecodedEntryBytes +
                    (state.MappingCache.Count + state.Mappings.Count) * (long)ConditionMappingEntryBytes +
                    state.HashPool.Count * (long)HashPoolEntryBytes +
                    state.StringPool.Count * (long)StringPoolEntryBytes;
            }
            return true;
        }

        public static string GetDetails(string root)
        {
            if (!TryGetState(root, out StoreState state, out string error))
                return "FAR packed cache unavailable: " + error;
            lock (state.Gate)
            {
                long bytes = 0;
                int files = 0;
                if (Directory.Exists(root))
                {
                    string[] paths = Directory.GetFiles(root, "*", SearchOption.TopDirectoryOnly);
                    files = paths.Length;
                    for (int i = 0; i < paths.Length; i++)
                        bytes += new FileInfo(paths[i]).Length;
                }
                return "FAR packed cache v" + FormatVersion.ToString(CultureInfo.InvariantCulture) +
                    ": mappings=" + state.MappingIndex.Count.ToString(CultureInfo.InvariantCulture) +
                    "/" + MaximumConditionMappings.ToString(CultureInfo.InvariantCulture) +
                    ", geometries=" + state.GeometryReferences.Count.ToString(CultureInfo.InvariantCulture) +
                    "/" + MaximumGeometryReferences.ToString(CultureInfo.InvariantCulture) +
                    ", payloads=" + state.Payloads.Count.ToString(CultureInfo.InvariantCulture) +
                    "/" + MaximumPayloadRecords.ToString(CultureInfo.InvariantCulture) +
                    ", packSegments=" + state.PackSegments.ToString(CultureInfo.InvariantCulture) +
                    ", indexSegments=" + state.IndexSegments.ToString(CultureInfo.InvariantCulture) +
                    ", files=" + files.ToString(CultureInfo.InvariantCulture) +
                    ", bytes=" + bytes.ToString(CultureInfo.InvariantCulture) +
                    (state.LoadError == null ? string.Empty : ", indexError=" + state.LoadError);
            }
        }

        public static void ForgetCachedStateForTests(string root)
        {
            if (string.IsNullOrWhiteSpace(root))
                return;
            string fullPath = Path.GetFullPath(root);
            lock (StatesGate)
            {
                States.Remove(fullPath);
                if (StateOrder.Count > 0)
                {
                    string[] old = StateOrder.ToArray();
                    StateOrder.Clear();
                    for (int i = 0; i < old.Length; i++)
                        if (!string.Equals(old[i], fullPath, StringComparison.OrdinalIgnoreCase) &&
                            States.ContainsKey(old[i]))
                            StateOrder.Enqueue(old[i]);
                }
            }
        }

        private static bool TryResolveMappingLocked(
            StoreState state,
            string mappingId,
            out ConditionMapping mapping,
            out string error)
        {
            mapping = null;
            error = null;
            string id = mappingId ?? string.Empty;
            if (state.Mappings.TryGetValue(id, out mapping))
                return true;
            if (state.MappingCache.TryGetValue(id, out mapping))
                return true;

            MappingLocation location;
            byte[] idHash = ParseHash(id);
            if (idHash == null ||
                !state.MappingIndex.TryGetValue(MakeHashKey(idHash, 0), out location))
                return false;
            if (!TryReadMappingRecord(state, id, location, out mapping, out error))
                return false;

            if (state.MappingCache.Count >= MaximumMappingCache)
                state.MappingCache.Clear();
            state.MappingCache[id] = mapping;
            return true;
        }

        private static bool TryReadMappingRecord(
            StoreState state,
            string mappingId,
            MappingLocation location,
            out ConditionMapping mapping,
            out string error)
        {
            mapping = null;
            error = null;
            if (location == null || location.Segment < 0 || location.Offset < 0)
            {
                error = "condition mapping index location is invalid";
                return false;
            }
            string path;
            if (!state.IndexPaths.TryGetValue(location.Segment, out path) ||
                string.IsNullOrEmpty(path))
            {
                error = "condition mapping index segment is unavailable";
                return false;
            }

            try
            {
                FileStream stream;
                if (!state.IndexStreams.TryGetValue(location.Segment, out stream) ||
                    stream == null || !stream.CanRead)
                {
                    stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                    state.IndexStreams[location.Segment] = stream;
                }
                stream.Position = location.Offset;
                byte[] record = new byte[IndexRecordBytes];
                ReadExactly(stream, record, 0, record.Length);
                IndexEntry entry;
                if (!TryDeserializeIndexEntry(record, 0, state, out entry) ||
                    entry.Type != IndexConditionMapping ||
                    !string.Equals(entry.KeyHash, mappingId, StringComparison.Ordinal))
                {
                    error = "condition mapping index record failed integrity validation";
                    return false;
                }
                mapping = new ConditionMapping
                {
                    GeometryPayloadId = state.Intern(entry.RefA),
                    ColorPayloadId = state.Intern(entry.RefB),
                    SourceFingerprint = state.Intern(entry.SourceFingerprint),
                    PolicyFingerprint = state.Intern(entry.PolicyFingerprint),
                    InputColorFingerprint = state.Intern(entry.InputColorFingerprint),
                    Climate = entry.Climate,
                    Season = entry.Season,
                    WindowStyle = entry.WindowStyle,
                    InputMeshHash = entry.InputMeshHash,
                    CandidateMeshHash = entry.CandidateMeshHash,
                };
                return true;
            }
            catch (Exception exception)
            {
                FileStream broken;
                if (state.IndexStreams.TryGetValue(location.Segment, out broken))
                {
                    state.IndexStreams.Remove(location.Segment);
                    try { broken.Dispose(); } catch { }
                }
                error = "condition mapping index read failed: " +
                    exception.GetType().Name + ": " + exception.Message;
                return false;
            }
        }

        private static bool TryGetState(string root, out StoreState state, out string error)
        {
            state = null;
            error = null;
            if (string.IsNullOrWhiteSpace(root))
                return Fail("FAR pack root is unavailable", out error);
            string fullRoot;
            try
            {
                fullRoot = Path.GetFullPath(root);
            }
            catch (Exception exception)
            {
                return Fail("FAR pack root is invalid: " + exception.Message, out error);
            }

            StoreState cached;
            lock (StatesGate)
            {
                if (States.TryGetValue(fullRoot, out cached))
                {
                    state = cached;
                    return true;
                }
            }

            /* Parse outside the gate: the first index load takes ~400 ms on
             * this device and used to block the first FAR build, which is the
             * main-thread work the prewarm exists to remove. */
            StoreState loaded = LoadState(fullRoot);

            lock (StatesGate)
            {
                if (States.TryGetValue(fullRoot, out cached))
                {
                    /* Another thread won the race; release this duplicate. */
                    loaded.CloseIndexStreams();
                    state = cached;
                    return true;
                }

                state = loaded;
                States[fullRoot] = loaded;
                StateOrder.Enqueue(fullRoot);
                TrimStateOrder();
                return true;
            }
        }

        private static void TrimStateOrder()
        {
            while (States.Count > 4 && StateOrder.Count > 0)
            {
                string oldest = StateOrder.Dequeue();
                if (StateOrder.Contains(oldest))
                    continue;
                if (States.Count > 4)
                {
                    StoreState oldState;
                    if (States.TryGetValue(oldest, out oldState))
                        oldState.CloseIndexStreams();
                    States.Remove(oldest);
                }
            }
        }

        /// <summary>
        /// Loads the packed index on a worker thread.  The first FAR build in a
        /// session otherwise pays ~400 ms parsing 57k index records on the main
        /// thread; the warmed state is the same one TryGetState returns later.
        /// Errors are ignored: a missing or damaged store simply reloads on
        /// demand at the next build.
        /// </summary>
        public static void Prewarm(string root)
        {
            if (string.IsNullOrWhiteSpace(root))
                return;
            try
            {
                System.Threading.ThreadPool.QueueUserWorkItem(_ =>
                {
                    try
                    {
                        StoreState state;
                        string error;
                        TryGetState(root, out state, out error);
                    }
                    catch
                    {
                    }
                });
            }
            catch
            {
            }
        }

        /// <summary>
        /// Drops cached FAR stores after a cook so the runtime reloads only the
        /// compact mapping index and reads mappings on demand. Existing files
        /// are untouched.
        /// </summary>
        public static void DropCachedStates()
        {
            List<string> dropped = new List<string>();
            lock (StatesGate)
            {
                foreach (StoreState state in States.Values)
                {
                    state.CloseIndexStreams();
                    dropped.Add(state.Root);
                }
                States.Clear();
                StateOrder.Clear();
            }
            /* The cook runs behind a loading card; reload the index now so the
             * first outdoor FAR build does not pay it on the game thread. */
            for (int i = 0; i < dropped.Count; i++)
                Prewarm(dropped[i]);
        }

        private static StoreState LoadState(string root)
        {
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_FPS_BOTTLENECK_DIAGNOSTICS
            using (PortableRuntimeV2FpsBottleneckDiagnostics.Enter(PortableRuntimeV2FpsStage.IndexLoad))
            {
#endif

            StoreState state = new StoreState { Root = root };
            System.Diagnostics.Stopwatch loadWatch = System.Diagnostics.Stopwatch.StartNew();
            try
            {
                if (!Directory.Exists(root))
                    return state;

                string[] indexPaths = SortSegmentPaths(
                    Directory.GetFiles(root, "index-*.idx", SearchOption.TopDirectoryOnly),
                    "index-", ".idx", MaximumIndexSegments, out string indexPathError);
                if (indexPathError != null)
                    SetLoadError(state, indexPathError);
                state.IndexSegments = indexPaths.Length;

                bool mappingSidecarLoaded = false;
                if (state.LoadError == null)
                    mappingSidecarLoaded = TryLoadMappingSidecar(root, indexPaths, state);

                for (int pathIndex = 0; pathIndex < indexPaths.Length; pathIndex++)
                {
                    int indexSegment;
                    if (!TryParseIndexSegment(indexPaths[pathIndex], out indexSegment))
                    {
                        SetLoadError(state, "index segment name is invalid");
                        continue;
                    }
                    state.IndexPaths[indexSegment] = indexPaths[pathIndex];

                    FileInfo indexInfo = new FileInfo(indexPaths[pathIndex]);
                    if (indexInfo.Length > MaximumIndexBytes)
                    {
                        SetLoadError(state, "index segment exceeds the format byte bound");
                        state.ForceNewIndexSegment = true;
                        continue;
                    }
                    if (indexInfo.Length % IndexRecordBytes != 0)
                        state.ForceNewIndexSegment = true;

                    using (FileStream file = new FileStream(indexPaths[pathIndex], FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                    {
#if UNITY_EDITOR
                        CountEditorIo(6);
#endif
                        int indexLength = (int)file.Length;
                        byte[] indexBytes = new byte[indexLength];
                        ReadExactly(file, indexBytes, 0, indexLength);
                        for (int offset = 0;
                             offset + IndexRecordBytes <= indexLength;
                             offset += IndexRecordBytes)
                        {
                            if (state.IndexRecords >= MaximumIndexRecords)
                            {
                                SetLoadError(state, "index entry count exceeds the format bound");
                                state.ForceNewIndexSegment = true;
                                break;
                            }

                            state.IndexRecords++;
                            if (mappingSidecarLoaded &&
                                indexBytes[offset + IndexTypeOffset] == IndexConditionMapping)
                                continue;
                            IndexEntry entry;
                            if (TryDeserializeIndexEntry(indexBytes, offset, state, out entry))
                                ApplyIndexEntry(state, entry, indexSegment, offset);
                            else
                                SetLoadError(state, "one or more complete index records failed integrity validation");
                        }
                    }
                }

                string[] packPaths = SortSegmentPaths(
                    Directory.GetFiles(root, "pack-*.pak", SearchOption.TopDirectoryOnly),
                    "pack-", ".pak", MaximumPackSegments, out string packPathError);
                if (packPathError != null)
                    SetLoadError(state, packPathError);
                state.PackSegments = packPaths.Length;
                for (int i = 0; i < packPaths.Length; i++)
                {
                    int segment;
                    if (!TryParsePackSegment(packPaths[i], out segment))
                        continue;
                    long indexedEnd;
                    if (!state.IndexedPackEnds.TryGetValue(segment, out indexedEnd))
                        indexedEnd = 0;
                    if (new FileInfo(packPaths[i]).Length != indexedEnd)
                        state.ForceNewPackSegment = true;
                }

                if (!mappingSidecarLoaded && state.LoadError == null)
                    TryWriteMappingSidecar(root, indexPaths, state);

                LoadSourceMap(root, state);
                LoadDecodedIndex(root, state);
                // The pool only accelerates one full index scan. Lazy mapping
                // reads re-intern the handful of hashes they touch.
                state.HashPool.Clear();
            }
            catch (Exception exception)
            {
                state.LoadError = exception.GetType().Name + ": " + exception.Message;
            }
            loadWatch.Stop();
            UnityEngine.Debug.Log("[PRV2 LOAD] far-index root=" + root +
                " records=" + state.IndexRecords.ToString(CultureInfo.InvariantCulture) +
                " segments=" + state.IndexSegments.ToString(CultureInfo.InvariantCulture) +
                " mappings=" + state.MappingIndex.Count.ToString(CultureInfo.InvariantCulture) +
                " sidecar=" + (state.MappingIndexSidecar ? "hit" : "miss") +
                " ms=" + loadWatch.Elapsed.TotalMilliseconds.ToString("F1", CultureInfo.InvariantCulture) +
                (state.LoadError == null ? string.Empty : " error=" + state.LoadError));
            return state;
        
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_FPS_BOTTLENECK_DIAGNOSTICS
            }
#endif
}

        private static void ApplyIndexEntry(StoreState state, IndexEntry entry,
            int indexSegment, long recordOffset)
        {
            if (entry.Type == IndexPayload)
            {
                long recordLength = (long)PackHeaderBytes + entry.StoredLength;
                if (!IsHash(entry.KeyHash) ||
                    (entry.Kind != PayloadGeometry && entry.Kind != PayloadColors) ||
                    entry.Segment < 0 || entry.Segment >= MaximumPackSegments ||
                    entry.Offset < 0 || entry.StoredLength <= 0 ||
                    entry.StoredLength > MaximumPayloadBytes || entry.RawLength <= 0 ||
                    entry.RawLength > MaximumPayloadBytes || recordLength > MaximumPackBytes ||
                    entry.Offset > MaximumPackBytes - recordLength)
                {
                    SetLoadError(state, "payload index entry exceeds a segment or payload bound");
                    return;
                }
                if (state.Payloads.Count >= MaximumPayloadRecords &&
                    !state.Payloads.ContainsKey(entry.KeyHash))
                {
                    SetLoadError(state, "payload index count exceeds the format bound");
                    return;
                }
                state.Payloads[state.Intern(entry.KeyHash)] = new PayloadLocation
                {
                    Kind = entry.Kind,
                    Segment = entry.Segment,
                    Offset = entry.Offset,
                    StoredLength = entry.StoredLength,
                    RawLength = entry.RawLength,
                    StoredCrc = entry.PayloadCrc,
                };
                long end = entry.Offset + PackHeaderBytes + entry.StoredLength;
                long previous;
                if (!state.IndexedPackEnds.TryGetValue(entry.Segment, out previous) || end > previous)
                    state.IndexedPackEnds[entry.Segment] = end;
                state.IndexedPayloadBytes += PackHeaderBytes + entry.StoredLength;
                return;
            }

            if (entry.Type == IndexGeometryReference)
            {
                PayloadLocation referencedGeometry;
                if (entry.Kind != PayloadGeometry ||
                    !IsHash(entry.KeyHash) || !IsHash(entry.RefA) ||
                    !IsHash(entry.SourceFingerprint) || !IsHash(entry.PolicyFingerprint))
                {
                    SetLoadError(state, "geometry-reference index entry is malformed");
                    return;
                }
                if (!state.Payloads.TryGetValue(entry.RefA, out referencedGeometry) ||
                    referencedGeometry.Kind != PayloadGeometry)
                {
                    SetLoadError(state, "geometry-reference index entry points to a missing geometry payload");
                    return;
                }
                if (state.GeometryReferences.Count >= MaximumGeometryReferences &&
                    !state.GeometryReferences.ContainsKey(entry.KeyHash))
                {
                    SetLoadError(state, "geometry-reference index count exceeds the format bound");
                    return;
                }
                state.GeometryReferences[state.Intern(entry.KeyHash)] = new GeometryReference
                {
                    PayloadId = state.Intern(entry.RefA),
                    SourceFingerprint = state.Intern(entry.SourceFingerprint),
                    PolicyFingerprint = state.Intern(entry.PolicyFingerprint),
                };
                return;
            }

            if (entry.Type == IndexConditionMapping)
            {
                PayloadLocation referencedGeometry;
                PayloadLocation referencedColors;
                if (!IsHash(entry.KeyHash) || !IsHash(entry.RefA) || !IsHash(entry.RefB) ||
                    !IsHash(entry.SourceFingerprint) || !IsHash(entry.PolicyFingerprint) ||
                    !IsHash(entry.InputColorFingerprint) || entry.InputMeshHash == 0 ||
                    entry.CandidateMeshHash == 0 || entry.Climate < 0 || entry.Climate >= 4 ||
                    entry.Season < 0 || entry.Season >= 3 ||
                    entry.WindowStyle < 0 || entry.WindowStyle >= 5)
                {
                    SetLoadError(state, "condition-mapping index entry is malformed");
                    return;
                }
                if (!state.Payloads.TryGetValue(entry.RefA, out referencedGeometry) ||
                    referencedGeometry.Kind != PayloadGeometry ||
                    !state.Payloads.TryGetValue(entry.RefB, out referencedColors) ||
                    referencedColors.Kind != PayloadColors)
                {
                    SetLoadError(state, "condition-mapping index entry points to a missing or mismatched payload");
                    return;
                }
                if (state.MappingIndex.Count >= MaximumConditionMappings &&
                    !state.MappingIndex.ContainsKey(entry.Key))
                {
                    SetLoadError(state, "condition-mapping index count exceeds the format bound");
                    return;
                }
                state.MappingIndex[entry.Key] = new MappingLocation
                {
                    Segment = indexSegment,
                    Offset = recordOffset,
                };
                return;
            }

            SetLoadError(state, "index record type is not supported by this FAR pack format");
        }

        private static bool TryReadPayloadAtLocation(
            string root,
            string payloadId,
            PayloadLocation location,
            out byte[] payload,
            out string error)
        {
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_FPS_BOTTLENECK_DIAGNOSTICS
            using (PortableRuntimeV2FpsBottleneckDiagnostics.Enter(PortableRuntimeV2FpsStage.PayloadRead))
            {
#endif

#if UNITY_EDITOR
            using (PortableRuntimeV2FarCostProbe.Enter(24,"TryReadPayloadAtLocation"))
            {
#endif

            payload = null;
            error = null;
            try
            {
                string path = GetPackPath(root, location.Segment);
                using (FileStream file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
                using (BinaryReader reader = new BinaryReader(file))
                {
                    if (location.Segment < 0 || location.Segment >= MaximumPackSegments ||
                        location.Offset < 0 || location.StoredLength <= 0 ||
                        location.StoredLength > MaximumPayloadBytes ||
                        location.RawLength <= 0 || location.RawLength > MaximumPayloadBytes ||
                        file.Length < PackHeaderBytes ||
                        location.Offset > file.Length - PackHeaderBytes ||
                        location.StoredLength > file.Length - PackHeaderBytes - location.Offset)
                        throw new InvalidDataException("indexed FAR payload range exceeds its pack segment");
                    file.Position = location.Offset;
                    if (!BytesEqual(reader.ReadBytes(PackMagic.Length), PackMagic) ||
                        reader.ReadUInt16() != FormatVersion)
                        throw new InvalidDataException("FAR payload magic/version mismatch");
                    byte kind = reader.ReadByte();
                    byte encoding = reader.ReadByte();
                    int rawLength = reader.ReadInt32();
                    int storedLength = reader.ReadInt32();
                    byte[] storedId = reader.ReadBytes(32);
                    uint storedCrc = reader.ReadUInt32();
                    if (kind != location.Kind || rawLength != location.RawLength ||
                        storedLength != location.StoredLength || storedCrc != location.StoredCrc ||
                        !BytesEqual(storedId, HexToBytes(payloadId)) ||
                        rawLength <= 0 || rawLength > MaximumPayloadBytes ||
                        storedLength < 0 || storedLength > MaximumPayloadBytes ||
                        (encoding != EncodingRaw && encoding != EncodingGzip))
                        throw new InvalidDataException("FAR payload header disagrees with its validated index entry");

                    byte[] stored = reader.ReadBytes(storedLength);
#if UNITY_EDITOR
                    CountEditorIo(0);
                    CountEditorIo(kind == GeometryPayloadKind ? 1 : 2);
                    CountEditorIo(3, PackHeaderBytes + stored.Length);
#endif
                    if (stored.Length != storedLength ||
                        ComputeCrc32(stored, 0, stored.Length) != storedCrc)
                        throw new InvalidDataException("FAR payload stored-byte checksum mismatch");
                    payload = encoding == EncodingRaw
                        ? stored
                        : Decompress(stored, rawLength);
                    if (payload.Length != rawLength ||
                        !string.Equals(ComputePayloadId(kind, payload), payloadId, StringComparison.Ordinal))
                        throw new InvalidDataException("FAR payload content fingerprint mismatch");
                    return true;
                }
            }
            catch (Exception exception)
            {
                payload = null;
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_FPS_BOTTLENECK_DIAGNOSTICS
                PortableRuntimeV2FpsBottleneckDiagnostics.Count(PortableRuntimeV2FpsEvent.PayloadRejected);
#endif
                error = "invalid FAR packed payload retained for diagnosis: " +
                    exception.GetType().Name + ": " + exception.Message;
                return false;
            }
        
#if UNITY_EDITOR
            }
#endif

#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_FPS_BOTTLENECK_DIAGNOSTICS
            }
#endif
}

        private static bool EnsureValidatedPayload(
            string root,
            StoreState state,
            string payloadId,
            PayloadLocation location,
            out string error)
        {
            error = null;
            if (state.ValidatedPayloads.Contains(payloadId))
                return true;
            byte[] ignored;
            if (!TryReadPayloadAtLocation(root, payloadId, location, out ignored, out error))
                return false;
            state.ValidatedPayloads.Add(payloadId);
            return true;
        }

        private static bool TryChoosePackAppend(
            string root,
            StoreState state,
            int recordBytes,
            out int segment,
            out long offset,
            out string error)
        {
            segment = 0;
            offset = 0;
            error = null;
            try
            {
                Directory.CreateDirectory(root);
                string[] paths = Directory.Exists(root)
                    ? Directory.GetFiles(root, "pack-*.pak", SearchOption.TopDirectoryOnly)
                    : new string[0];
                int maximumSegment = -1;
                string latestPath = null;
                for (int i = 0; i < paths.Length; i++)
                {
                    int current;
                    if (TryParsePackSegment(paths[i], out current) && current > maximumSegment)
                    {
                        maximumSegment = current;
                        latestPath = paths[i];
                    }
                }

                if (!state.ForceNewPackSegment && latestPath != null)
                {
                    long length = new FileInfo(latestPath).Length;
                    long indexedEnd;
                    if (!state.IndexedPackEnds.TryGetValue(maximumSegment, out indexedEnd))
                        indexedEnd = 0;
                    if (length == indexedEnd && length + recordBytes <= MaximumPackBytes)
                    {
                        segment = maximumSegment;
                        offset = length;
                        return true;
                    }
                }

                segment = maximumSegment + 1;
                while (segment < MaximumPackSegments &&
                    File.Exists(GetPackPath(root, segment)))
                    segment++;
                if (segment >= MaximumPackSegments)
                    return Fail("FAR pack segment count reached its hard bound; existing segments were retained", out error);
                if (state.PackSegments >= MaximumPackSegments)
                    return Fail("FAR pack segment count reached its hard bound; existing segments were retained", out error);
                state.PackSegments++;
                state.ForceNewPackSegment = false;
                offset = 0;
                return true;
            }
            catch (Exception exception)
            {
                return Fail("FAR pack segment selection failed: " + exception.Message, out error);
            }
        }

        private static bool AppendIndex(
            string root,
            StoreState state,
            IndexEntry entry,
            WriteBudget budget,
            out string error)
        {
#if UNITY_EDITOR
            using (PortableRuntimeV2FarCostProbe.Enter(23,"AppendIndex"))
            {
#endif

            error = null;
            if (state.LoadError != null)
                return Fail("FAR pack index is unavailable: " + state.LoadError, out error);
            if (state.IndexRecords >= MaximumIndexRecords)
                return Fail("FAR index record count reached its hard bound", out error);
            byte[] bytes = SerializeIndexEntry(entry);
            if (budget != null && !budget(root, bytes.Length, out error))
                return false;
            try
            {
                string path;
                if (!TryChooseIndexAppend(root, state, out path, out error))
                    return false;
                using (FileStream file = new FileStream(path, FileMode.OpenOrCreate, FileAccess.Write, FileShare.Read))
                {
                    if (file.Length + bytes.Length > MaximumIndexBytes ||
                        file.Length % IndexRecordBytes != 0)
                        return Fail("index append would exceed its segment or cross a torn entry", out error);
                    file.Position = file.Length;
                    file.Write(bytes, 0, bytes.Length);
                    file.Flush(true);
#if UNITY_EDITOR
                    CountEditorIo(7);
                    CountEditorIo(8, bytes.Length);
#endif
                }
                state.IndexRecords++;
                return true;
            }
            catch (Exception exception)
            {
                state.ForceNewIndexSegment = true;
                return Fail("FAR index append failed; existing journal records were retained: " +
                    exception.GetType().Name + ": " + exception.Message, out error);
            }
        
#if UNITY_EDITOR
            }
#endif
}

        private static bool TryChooseIndexAppend(
            string root,
            StoreState state,
            out string path,
            out string error)
        {
            path = null;
            error = null;
            try
            {
                Directory.CreateDirectory(root);
                string[] paths = SortSegmentPaths(
                    Directory.Exists(root)
                        ? Directory.GetFiles(root, "index-*.idx", SearchOption.TopDirectoryOnly)
                        : new string[0],
                    "index-", ".idx", MaximumIndexSegments, out error);
                if (error != null)
                    return false;
                if (!state.ForceNewIndexSegment && paths.Length > 0)
                {
                    string latest = paths[paths.Length - 1];
                    FileInfo info = new FileInfo(latest);
                    if (info.Length % IndexRecordBytes == 0 &&
                        info.Length + IndexRecordBytes <= MaximumIndexBytes)
                    {
                        path = latest;
                        return true;
                    }
                }

                int segment = paths.Length == 0 ? 0 : ParseSegmentNumber(paths[paths.Length - 1], "index-", ".idx") + 1;
                if (segment >= MaximumIndexSegments)
                    return Fail("FAR index segment count reached its hard bound", out error);
                path = GetIndexPath(root, segment);
                if (File.Exists(path))
                    return Fail("next FAR index segment already exists and will not be overwritten", out error);
                state.IndexSegments = Math.Max(state.IndexSegments, segment + 1);
                state.ForceNewIndexSegment = false;
                return true;
            }
            catch (Exception exception)
            {
                return Fail("FAR index segment selection failed: " + exception.Message, out error);
            }
        }

        private static byte[] SerializeIndexEntry(IndexEntry entry)
        {
            using (MemoryStream stream = new MemoryStream(IndexRecordBytes))
            using (BinaryWriter writer = new BinaryWriter(stream))
            {
                writer.Write(IndexMagic);
                writer.Write((ushort)FormatVersion);
                writer.Write(entry.Type);
                writer.Write(entry.Kind);
                writer.Write(HashBytesOrZero(entry.KeyHash));
                writer.Write(HashBytesOrZero(entry.RefA));
                writer.Write(HashBytesOrZero(entry.RefB));
                writer.Write(HashBytesOrZero(entry.SourceFingerprint));
                writer.Write(HashBytesOrZero(entry.PolicyFingerprint));
                writer.Write(HashBytesOrZero(entry.InputColorFingerprint));
                writer.Write(entry.Climate);
                writer.Write(entry.Season);
                writer.Write(entry.WindowStyle);
                writer.Write(entry.InputMeshHash);
                writer.Write(entry.CandidateMeshHash);
                writer.Write(entry.Segment);
                writer.Write(entry.Offset);
                writer.Write(entry.StoredLength);
                writer.Write(entry.RawLength);
                writer.Write(entry.PayloadCrc);
                writer.Flush();
                if (stream.Length != IndexRecordBodyBytes)
                    throw new InvalidDataException("FAR index record does not match its fixed schema size");
                byte[] body = stream.ToArray();
                writer.Write(ComputeCrc32(body, 0, body.Length));
                writer.Flush();
                return stream.ToArray();
            }
        }

        private static readonly byte[] MappingIndexMagic = Encoding.ASCII.GetBytes("PRV2MIX1");

        private static bool TryLoadMappingSidecar(string root, string[] indexPaths, StoreState state)
        {
            state.MappingIndexSidecar = false;
            if (indexPaths == null || indexPaths.Length == 0)
                return false;
            string path = Path.Combine(root, MappingIndexFileName);
            try
            {
                if (!File.Exists(path))
                    return false;
                byte[] bytes = File.ReadAllBytes(path);
                int header = MappingIndexHeaderBytes + indexPaths.Length * MappingIndexSegmentBytes;
                if (bytes.Length < header || !BytesEqual(bytes, 0, MappingIndexMagic) ||
                    ReadUInt32LittleEndian(bytes, 8) != MappingIndexVersion)
                    return false;
                int count = (int)ReadUInt32LittleEndian(bytes, 12);
                if (count < 0 || count > MaximumConditionMappings)
                    return false;
                int at = MappingIndexHeaderBytes;
                for (int i = 0; i < indexPaths.Length; i++)
                {
                    int storedSegment = ReadInt32LittleEndian(bytes, at);
                    long storedLength = ReadInt64LittleEndian(bytes, at + 4);
                    at += MappingIndexSegmentBytes;
                    int segment;
                    if (!TryParseIndexSegment(indexPaths[i], out segment) || segment != storedSegment ||
                        new FileInfo(indexPaths[i]).Length != storedLength)
                        return false;
                }
                if (bytes.Length - at != count * MappingIndexEntryBytes)
                    return false;

                Dictionary<HashKey, MappingLocation> mappings =
                    new Dictionary<HashKey, MappingLocation>(count);
                for (int i = 0; i < count; i++)
                {
                    int segment = ReadInt32LittleEndian(bytes, at);
                    long offset = ReadInt64LittleEndian(bytes, at + 4);
                    HashKey key = MakeHashKey(bytes, at + 12);
                    at += MappingIndexEntryBytes;
                    if (segment < 0 || offset < 0)
                        return false;
                    mappings[key] = new MappingLocation { Segment = segment, Offset = offset };
                }

                foreach (KeyValuePair<HashKey, MappingLocation> pair in mappings)
                    state.MappingIndex[pair.Key] = pair.Value;
                state.MappingIndexSidecar = true;
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static void TryWriteMappingSidecar(string root, string[] indexPaths, StoreState state)
        {
            if (indexPaths == null || indexPaths.Length == 0)
                return;
            try
            {
                int count = state.MappingIndex.Count;
                byte[] bytes = new byte[MappingIndexHeaderBytes +
                    indexPaths.Length * MappingIndexSegmentBytes +
                    count * MappingIndexEntryBytes];
                Buffer.BlockCopy(MappingIndexMagic, 0, bytes, 0, MappingIndexMagic.Length);
                WriteUInt32LittleEndian(bytes, 8, MappingIndexVersion);
                WriteUInt32LittleEndian(bytes, 12, (uint)count);
                int at = MappingIndexHeaderBytes;
                for (int i = 0; i < indexPaths.Length; i++)
                {
                    int segment;
                    if (!TryParseIndexSegment(indexPaths[i], out segment))
                        return;
                    WriteInt32LittleEndian(bytes, at, segment);
                    WriteInt64LittleEndian(bytes, at + 4, new FileInfo(indexPaths[i]).Length);
                    at += MappingIndexSegmentBytes;
                }
                foreach (KeyValuePair<HashKey, MappingLocation> pair in state.MappingIndex)
                {
                    MappingLocation location = pair.Value;
                    pair.Key.WriteTo(bytes, at + 12);
                    WriteInt32LittleEndian(bytes, at, location.Segment);
                    WriteInt64LittleEndian(bytes, at + 4, location.Offset);
                    at += MappingIndexEntryBytes;
                }
                string path = Path.Combine(root, MappingIndexFileName);
                string temp = path + ".tmp";
                File.WriteAllBytes(temp, bytes);
                if (File.Exists(path))
                    File.Delete(path);
                File.Move(temp, path);
            }
            catch
            {
                // A missing sidecar only costs rebuild time on the next load.
            }
        }

        private static void LoadSourceMap(string root, StoreState state)
        {
            try
            {
                string path = Path.Combine(root, SourceMapFileName);
                if (!File.Exists(path))
                    return;
                byte[] bytes = File.ReadAllBytes(path);
                if (bytes.Length < SourceMapHeaderBytes || !BytesEqual(bytes, 0, SourceMapMagic) ||
                    ReadUInt32LittleEndian(bytes, 8) != SourceMapVersion)
                    return;
                int count = (int)ReadUInt32LittleEndian(bytes, 12);
                if (count < 0 || bytes.Length - SourceMapHeaderBytes != count * SourceMapRecordBytes)
                    return;
                int at = SourceMapHeaderBytes;
                for (int i = 0; i < count; i++)
                {
                    ulong a = ReadUInt64LittleEndian(bytes, at);
                    ulong b = ReadUInt64LittleEndian(bytes, at + 8);
                    string id = BytesToHex(bytes, at + 16);
                    at += SourceMapRecordBytes;
                    if (id != null)
                        state.SourceMap[new SourceKey(a, b)] = id;
                }
            }
            catch
            {
                // A missing or damaged shortcut only costs proxy rebuild time.
            }
        }

        private static void LoadDecodedIndex(string root, StoreState state)
        {
            try
            {
                string path = Path.Combine(root, DecodedIndexFileName);
                if (!File.Exists(path))
                    return;
                byte[] bytes = File.ReadAllBytes(path);
                if (bytes.Length < DecodedIndexHeaderBytes ||
                    !BytesEqual(bytes, 0, DecodedIndexMagic) ||
                    ReadUInt32LittleEndian(bytes, 8) != DecodedIndexVersion)
                    return;
                int count = (int)ReadUInt32LittleEndian(bytes, 12);
                if (count < 0 || bytes.Length - DecodedIndexHeaderBytes != count * DecodedIndexRecordBytes)
                    return;
                int at = DecodedIndexHeaderBytes;
                for (int i = 0; i < count; i++)
                {
                    HashKey geometry = MakeHashKey(bytes, at);
                    HashKey color = MakeHashKey(bytes, at + 32);
                    long offset = ReadInt64LittleEndian(bytes, at + 64);
                    int geometryLength = ReadInt32LittleEndian(bytes, at + 72);
                    int colorLength = ReadInt32LittleEndian(bytes, at + 76);
                    uint crc = ReadUInt32LittleEndian(bytes, at + 80);
                    at += DecodedIndexRecordBytes;
                    if (offset < 0 || geometryLength <= 0 || colorLength <= 0)
                        continue;
                    state.Decoded[new DecodedKey(geometry, color)] = new DecodedLocation
                    {
                        Offset = offset,
                        GeometryLength = geometryLength,
                        ColorLength = colorLength,
                        Crc = crc,
                    };
                }
            }
            catch
            {
                state.Decoded.Clear();
            }
        }

        private static HashKey MakeHashKey(byte[] bytes, int offset)
        {
            return new HashKey(
                ReadUInt64LittleEndian(bytes, offset),
                ReadUInt64LittleEndian(bytes, offset + 8),
                ReadUInt64LittleEndian(bytes, offset + 16),
                ReadUInt64LittleEndian(bytes, offset + 24));
        }

        public static bool TryReadDecodedPayloads(
            string root,
            string geometryPayloadId,
            string colorPayloadId,
            out byte[] geometryBytes,
            out byte[] colorBytes)
        {
            geometryBytes = null;
            colorBytes = null;
            byte[] geometryHash = ParseHash(geometryPayloadId);
            byte[] colorHash = ParseHash(colorPayloadId);
            if (geometryHash == null || colorHash == null)
                return false;
            StoreState state;
            string stateError;
            if (!TryGetState(root, out state, out stateError))
                return false;
            lock (state.Gate)
            {
                DecodedLocation location;
                if (!state.Decoded.TryGetValue(
                        new DecodedKey(MakeHashKey(geometryHash, 0), MakeHashKey(colorHash, 0)),
                        out location))
                    return false;
                int total = location.GeometryLength + location.ColorLength;
                if (total <= 0 || total > 2 * MaximumPayloadBytes)
                    return false;
                try
                {
                    using (FileStream file = new FileStream(
                        Path.Combine(root, DecodedFileName), FileMode.Open, FileAccess.Read,
                        FileShare.ReadWrite))
                    {
                        if (location.Offset + total > file.Length)
                            return false;
                        file.Position = location.Offset;
                        byte[] buffer = new byte[total];
                        ReadExactly(file, buffer, 0, total);
                        if (ComputeCrc32(buffer, 0, total) != location.Crc)
                            return false;
                        geometryBytes = new byte[location.GeometryLength];
                        Buffer.BlockCopy(buffer, 0, geometryBytes, 0, location.GeometryLength);
                        colorBytes = new byte[location.ColorLength];
                        Buffer.BlockCopy(buffer, location.GeometryLength, colorBytes, 0,
                            location.ColorLength);
                        return true;
                    }
                }
                catch
                {
                    geometryBytes = null;
                    colorBytes = null;
                    return false;
                }
            }
        }

        public static bool AppendDecodedPayloads(
            string root,
            string geometryPayloadId,
            string colorPayloadId,
            byte[] geometryBytes,
            byte[] colorBytes)
        {
            if (geometryBytes == null || colorBytes == null ||
                geometryBytes.Length <= 0 || colorBytes.Length <= 0 ||
                geometryBytes.Length > MaximumPayloadBytes || colorBytes.Length > MaximumPayloadBytes)
                return false;
            byte[] geometryHash = ParseHash(geometryPayloadId);
            byte[] colorHash = ParseHash(colorPayloadId);
            if (geometryHash == null || colorHash == null)
                return false;
            StoreState state;
            string stateError;
            if (!TryGetState(root, out state, out stateError))
                return false;
            lock (state.Gate)
            {
                DecodedKey key = new DecodedKey(
                    MakeHashKey(geometryHash, 0), MakeHashKey(colorHash, 0));
                if (state.Decoded.ContainsKey(key))
                    return true;
                try
                {
                    int total = geometryBytes.Length + colorBytes.Length;
                    byte[] buffer = new byte[total];
                    Buffer.BlockCopy(geometryBytes, 0, buffer, 0, geometryBytes.Length);
                    Buffer.BlockCopy(colorBytes, 0, buffer, geometryBytes.Length, colorBytes.Length);
                    uint crc = ComputeCrc32(buffer, 0, total);

                    string dataPath = Path.Combine(root, DecodedFileName);
                    long offset;
                    using (FileStream file = new FileStream(
                        dataPath, FileMode.Append, FileAccess.Write, FileShare.Read))
                    {
                        offset = file.Position;
                        file.Write(buffer, 0, total);
                        file.Flush();
                    }

                    string indexPath = Path.Combine(root, DecodedIndexFileName);
                    bool fresh = !File.Exists(indexPath) ||
                        new FileInfo(indexPath).Length < DecodedIndexHeaderBytes;
                    using (FileStream file = new FileStream(
                        indexPath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.Read))
                    {
                        if (fresh)
                        {
                            byte[] header = new byte[DecodedIndexHeaderBytes];
                            Buffer.BlockCopy(DecodedIndexMagic, 0, header, 0, DecodedIndexMagic.Length);
                            WriteUInt32LittleEndian(header, 8, DecodedIndexVersion);
                            WriteUInt32LittleEndian(header, 12, 0);
                            file.Write(header, 0, header.Length);
                            file.Flush();
                        }
                        byte[] countBytes = new byte[4];
                        file.Position = 12;
                        int read = file.Read(countBytes, 0, 4);
                        int count = read == 4 ? (int)ReadUInt32LittleEndian(countBytes, 0) : 0;

                        byte[] record = new byte[DecodedIndexRecordBytes];
                        Buffer.BlockCopy(geometryHash, 0, record, 0, 32);
                        Buffer.BlockCopy(colorHash, 0, record, 32, 32);
                        WriteInt64LittleEndian(record, 64, offset);
                        WriteInt32LittleEndian(record, 72, geometryBytes.Length);
                        WriteInt32LittleEndian(record, 76, colorBytes.Length);
                        WriteUInt32LittleEndian(record, 80, crc);
                        file.Position = file.Length;
                        file.Write(record, 0, record.Length);

                        WriteUInt32LittleEndian(countBytes, 0, (uint)(count + 1));
                        file.Position = 12;
                        file.Write(countBytes, 0, 4);
                        file.Flush();
                    }

                    state.Decoded[key] = new DecodedLocation
                    {
                        Offset = offset,
                        GeometryLength = geometryBytes.Length,
                        ColorLength = colorBytes.Length,
                        Crc = crc,
                    };
                    return true;
                }
                catch
                {
                    return false;
                }
            }
        }

        /// <summary>
        /// Resolves a condition mapping from the live source-mesh shortcut.
        /// Returns false without an error when this exact source has never
        /// been mapped, so callers fall back to the full identity path.
        /// </summary>
        public static bool TryResolveSourceMapping(
            string root,
            ulong sourceHash,
            ulong auxHash,
            out ConditionMapping mapping,
            out string error)
        {
            mapping = null;
            error = null;
            StoreState state;
            if (!TryGetState(root, out state, out error))
                return false;
            lock (state.Gate)
            {
                string mappingId;
                if (!state.SourceMap.TryGetValue(new SourceKey(sourceHash, auxHash), out mappingId))
                    return false;
                return TryResolveMappingLocked(state, mappingId, out mapping, out error);
            }
        }

        public static bool AppendSourceMapping(
            string root,
            ulong sourceHash,
            ulong auxHash,
            string mappingId)
        {
            if (!IsHash(mappingId))
                return false;
            StoreState state;
            string stateError;
            if (!TryGetState(root, out state, out stateError))
                return false;
            byte[] id = ParseHash(mappingId);
            if (id == null)
                return false;

            lock (state.Gate)
            {
                SourceKey key = new SourceKey(sourceHash, auxHash);
                if (state.SourceMap.ContainsKey(key))
                    return true;
                try
                {
                    string path = Path.Combine(root, SourceMapFileName);
                    bool fresh = !File.Exists(path) || new FileInfo(path).Length < SourceMapHeaderBytes;
                    using (FileStream file = new FileStream(
                        path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.Read))
                    {
                        if (fresh)
                        {
                            byte[] header = new byte[SourceMapHeaderBytes];
                            Buffer.BlockCopy(SourceMapMagic, 0, header, 0, SourceMapMagic.Length);
                            WriteUInt32LittleEndian(header, 8, SourceMapVersion);
                            WriteUInt32LittleEndian(header, 12, 0);
                            file.Write(header, 0, header.Length);
                            file.Flush();
                            state.SourceMapCount = 0;
                        }

                        byte[] countBytes = new byte[4];
                        file.Position = 12;
                        int read = file.Read(countBytes, 0, 4);
                        int count = read == 4 ? (int)ReadUInt32LittleEndian(countBytes, 0) : 0;
                        if (fresh)
                            count = 0;

                        byte[] record = new byte[SourceMapRecordBytes];
                        WriteInt64LittleEndian(record, 0, (long)sourceHash);
                        WriteInt64LittleEndian(record, 8, (long)auxHash);
                        Buffer.BlockCopy(id, 0, record, 16, 32);
                        file.Position = file.Length;
                        file.Write(record, 0, record.Length);

                        WriteUInt32LittleEndian(countBytes, 0, (uint)(count + 1));
                        file.Position = 12;
                        file.Write(countBytes, 0, 4);
                        file.Flush();
                    }
                    state.SourceMap[key] = mappingId;
                    state.SourceMapCount++;
                    return true;
                }
                catch
                {
                    return false;
                }
            }
        }

        private static byte[] ParseHash(string hex)
        {
            if (hex == null || hex.Length != 64)
                return null;
            byte[] bytes = new byte[32];
            for (int i = 0; i < 32; i++)
            {
                int hi = HexValue(hex[i * 2]);
                int lo = HexValue(hex[i * 2 + 1]);
                if (hi < 0 || lo < 0)
                    return null;
                bytes[i] = (byte)((hi << 4) | lo);
            }
            return bytes;
        }

        private static int HexValue(char c)
        {
            if (c >= '0' && c <= '9') return c - '0';
            if (c >= 'a' && c <= 'f') return c - 'a' + 10;
            if (c >= 'A' && c <= 'F') return c - 'A' + 10;
            return -1;
        }

        private static void WriteUInt32LittleEndian(byte[] bytes, int offset, uint value)
        {
            bytes[offset] = (byte)value;
            bytes[offset + 1] = (byte)(value >> 8);
            bytes[offset + 2] = (byte)(value >> 16);
            bytes[offset + 3] = (byte)(value >> 24);
        }

        private static void WriteInt32LittleEndian(byte[] bytes, int offset, int value)
        {
            WriteUInt32LittleEndian(bytes, offset, (uint)value);
        }

        private static void WriteInt64LittleEndian(byte[] bytes, int offset, long value)
        {
            WriteUInt32LittleEndian(bytes, offset, (uint)value);
            WriteUInt32LittleEndian(bytes, offset + 4, (uint)((ulong)value >> 32));
        }

        private static bool TryDeserializeIndexEntry(byte[] bytes, StoreState state, out IndexEntry entry)
        {
            return TryDeserializeIndexEntry(bytes, 0, state, out entry);
        }

        private static bool TryDeserializeIndexEntry(
            byte[] bytes,
            int offset,
            StoreState state,
            out IndexEntry entry)
        {
            entry = null;
            if (bytes == null || offset < 0 || offset + IndexRecordBytes > bytes.Length ||
                ComputeCrc32(bytes, offset, IndexRecordBodyBytes) !=
                    ReadUInt32LittleEndian(bytes, offset + IndexRecordBodyBytes))
                return false;

            int at = offset;
            if (!BytesEqual(bytes, at, IndexMagic))
                return false;
            at += IndexMagic.Length;
            if (ReadUInt16LittleEndian(bytes, at) != FormatVersion)
                return false;
            at += sizeof(ushort);

            byte type = bytes[at++];
            byte kind = bytes[at++];
            HashKey key = MakeHashKey(bytes, at);
            string keyHash = InternHash(state, bytes, at);
            at += 32;
            string refA = InternHash(state, bytes, at);
            at += 32;
            string refB = InternHash(state, bytes, at);
            at += 32;
            string sourceFingerprint = InternHash(state, bytes, at);
            at += 32;
            string policyFingerprint = InternHash(state, bytes, at);
            at += 32;
            string inputColorFingerprint = InternHash(state, bytes, at);
            at += 32;

            entry = new IndexEntry
            {
                Type = type,
                Kind = kind,
                Key = key,
                KeyHash = keyHash,
                RefA = refA,
                RefB = refB,
                SourceFingerprint = sourceFingerprint,
                PolicyFingerprint = policyFingerprint,
                InputColorFingerprint = inputColorFingerprint,
                Climate = ReadInt32LittleEndian(bytes, at),
                Season = ReadInt32LittleEndian(bytes, at + 4),
                WindowStyle = ReadInt32LittleEndian(bytes, at + 8),
                InputMeshHash = ReadUInt64LittleEndian(bytes, at + 12),
                CandidateMeshHash = ReadUInt64LittleEndian(bytes, at + 20),
                Segment = ReadInt32LittleEndian(bytes, at + 28),
                Offset = ReadInt64LittleEndian(bytes, at + 32),
                StoredLength = ReadInt32LittleEndian(bytes, at + 40),
                RawLength = ReadInt32LittleEndian(bytes, at + 44),
                PayloadCrc = ReadUInt32LittleEndian(bytes, at + 48),
            };
            return at + 52 == offset + IndexRecordBodyBytes;
        }

        private static string InternHash(StoreState state, byte[] bytes, int offset)
        {
            if (state == null)
                return BytesToHex(bytes, offset);
            HashKey key = new HashKey(
                ReadUInt64LittleEndian(bytes, offset),
                ReadUInt64LittleEndian(bytes, offset + 8),
                ReadUInt64LittleEndian(bytes, offset + 16),
                ReadUInt64LittleEndian(bytes, offset + 24));
            string existing;
            if (state.HashPool.TryGetValue(key, out existing))
                return existing;
            string value = BytesToHex(bytes, offset);
            state.HashPool[key] = value;
            return value;
        }

        private static byte[] Compress(byte[] payload, out byte encoding)
        {
#if UNITY_EDITOR
            using (PortableRuntimeV2FarCostProbe.Enter(20,"Compress"))
            {
#endif

            encoding = EncodingRaw;
            if (payload.Length < 64)
                return payload;
            using (MemoryStream stream = new MemoryStream())
            {
                using (GZipStream compressor = new GZipStream(
                    stream, CompressionLevel.Fastest, true))
                    compressor.Write(payload, 0, payload.Length);
                byte[] compressed = stream.ToArray();
                if (compressed.Length >= payload.Length)
                    return payload;
                encoding = EncodingGzip;
                return compressed;
            }
        
#if UNITY_EDITOR
            }
#endif
}

        private static byte[] Decompress(byte[] stored, int expectedLength)
        {
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_FPS_BOTTLENECK_DIAGNOSTICS
            using (PortableRuntimeV2FpsBottleneckDiagnostics.Enter(PortableRuntimeV2FpsStage.Decompress))
            {
#endif

            byte[] result = new byte[expectedLength];
            using (MemoryStream source = new MemoryStream(stored, false))
            using (GZipStream decompressor = new GZipStream(source, CompressionMode.Decompress))
            {
                int offset = 0;
                while (offset < result.Length)
                {
                    int read = decompressor.Read(result, offset, result.Length - offset);
                    if (read <= 0)
                        throw new InvalidDataException("FAR payload ended before its declared raw length");
                    offset += read;
                }
                if (decompressor.ReadByte() != -1)
                    throw new InvalidDataException("FAR payload exceeds its declared raw length");
            }
            return result;
        
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_FPS_BOTTLENECK_DIAGNOSTICS
            }
#endif
}

        private static string[] SortSegmentPaths(
            string[] paths,
            string prefix,
            string suffix,
            int maximumSegments,
            out string error)
        {
            error = null;
            if (paths == null || paths.Length == 0)
                return new string[0];

            Dictionary<int, List<string>> bySegment = new Dictionary<int, List<string>>();
            for (int i = 0; i < paths.Length; i++)
            {
                int segment;
                if (!TryParseSegment(paths[i], prefix, suffix, out segment) || segment >= maximumSegments)
                {
                    if (error == null)
                        error = "one or more FAR segment filenames are invalid or exceed the format bound";
                    continue;
                }

                List<string> matches;
                if (!bySegment.TryGetValue(segment, out matches))
                {
                    matches = new List<string>(1);
                    bySegment.Add(segment, matches);
                }
                matches.Add(paths[i]);
            }

            if (paths.Length > maximumSegments && error == null)
                error = "FAR segment count exceeds the format bound";

            List<int> segments = new List<int>(bySegment.Count);
            foreach (KeyValuePair<int, List<string>> item in bySegment)
            {
                if (item.Value.Count == 1)
                {
                    segments.Add(item.Key);
                }
                else if (error == null)
                {
                    error = "duplicate FAR segment number prevents safe index ordering";
                }
            }
            segments.Sort();

            string[] sorted = new string[segments.Count];
            for (int i = 0; i < segments.Count; i++)
                sorted[i] = bySegment[segments[i]][0];
            return sorted;
        }

        private static void SetLoadError(StoreState state, string error)
        {
            if (state != null && state.LoadError == null && !string.IsNullOrEmpty(error))
                state.LoadError = error;
        }

        private static bool TryParsePackSegment(string path, out int segment)
        {
            return TryParseSegment(path, "pack-", ".pak", out segment);
        }

        private static bool TryParseIndexSegment(string path, out int segment)
        {
            return TryParseSegment(path, "index-", ".idx", out segment);
        }

        private static bool TryParseSegment(string path, string prefix, string suffix, out int segment)
        {
            segment = -1;
            if (string.IsNullOrEmpty(path))
                return false;
            string name = Path.GetFileName(path);
            if (!name.StartsWith(prefix, StringComparison.Ordinal) ||
                !name.EndsWith(suffix, StringComparison.Ordinal))
                return false;
            string number = name.Substring(prefix.Length, name.Length - prefix.Length - suffix.Length);
            return int.TryParse(number, NumberStyles.None, CultureInfo.InvariantCulture, out segment) && segment >= 0;
        }

        private static int ParseSegmentNumber(string path, string prefix, string suffix)
        {
            int segment;
            if (!TryParseSegment(path, prefix, suffix, out segment))
                throw new InvalidDataException("FAR segment filename is invalid");
            return segment;
        }

        private static string GetPackPath(string root, int segment)
        {
            return Path.Combine(root, "pack-" + segment.ToString("D4", CultureInfo.InvariantCulture) + ".pak");
        }

        private static string GetIndexPath(string root, int segment)
        {
            return Path.Combine(root, "index-" + segment.ToString("D2", CultureInfo.InvariantCulture) + ".idx");
        }

        private static bool IsHash(string value)
        {
            if (value == null || value.Length != 64)
                return false;
            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                if (!((c >= '0' && c <= '9') || (c >= 'A' && c <= 'F')))
                    return false;
            }
            return true;
        }

        private static byte[] HashBytesOrZero(string value)
        {
            return IsHash(value) ? HexToBytes(value) : new byte[32];
        }

        private static byte[] HexToBytes(string value)
        {
            if (!IsHash(value))
                throw new InvalidDataException("FAR fingerprint must be a 32-byte uppercase SHA-256 value");
            byte[] result = new byte[32];
            for (int i = 0; i < result.Length; i++)
                result[i] = byte.Parse(value.Substring(i * 2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            return result;
        }

        private static string BytesToHex(byte[] bytes)
        {
            return BytesToHex(bytes, 0);
        }

        private static readonly char[] HexDigits =
        {
            '0', '1', '2', '3', '4', '5', '6', '7',
            '8', '9', 'A', 'B', 'C', 'D', 'E', 'F',
        };

        private static string BytesToHex(byte[] bytes, int offset)
        {
            if (bytes == null || offset < 0 || bytes.Length - offset < 32)
                return null;
            char[] chars = new char[64];
            for (int i = 0; i < 32; i++)
            {
                byte value = bytes[offset + i];
                chars[i * 2] = HexDigits[value >> 4];
                chars[i * 2 + 1] = HexDigits[value & 0x0f];
            }
            return new string(chars);
        }

        private static string ComputeSha256Hex(byte[] bytes)
        {
            using (SHA256 sha = SHA256.Create())
                return BytesToHex(sha.ComputeHash(bytes));
        }

        private static uint[] CreateCrcTable()
        {
            uint[] table = new uint[256];
            for (uint i = 0; i < table.Length; i++)
            {
                uint value = i;
                for (int bit = 0; bit < 8; bit++)
                    value = (value & 1) != 0 ? 0xedb88320u ^ (value >> 1) : value >> 1;
                table[i] = value;
            }
            return table;
        }

        private static uint ComputeCrc32(byte[] bytes, int offset, int length)
        {
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_FPS_BOTTLENECK_DIAGNOSTICS
            using (PortableRuntimeV2FpsBottleneckDiagnostics.Enter(PortableRuntimeV2FpsStage.Crc))
            {
#endif

#if UNITY_EDITOR
            using (PortableRuntimeV2FarCostProbe.Enter(21,"ComputeCrc32"))
            {
#endif

            uint crc = 0xffffffffu;
            for (int i = 0; i < length; i++)
                crc = CrcTable[(crc ^ bytes[offset + i]) & 0xff] ^ (crc >> 8);
            return ~crc;
        
#if UNITY_EDITOR
            }
#endif

#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_FPS_BOTTLENECK_DIAGNOSTICS
            }
#endif
}

        private static uint ReadUInt32LittleEndian(byte[] bytes, int offset)
        {
            return (uint)bytes[offset] |
                ((uint)bytes[offset + 1] << 8) |
                ((uint)bytes[offset + 2] << 16) |
                ((uint)bytes[offset + 3] << 24);
        }

        private static ushort ReadUInt16LittleEndian(byte[] bytes, int offset)
        {
            return (ushort)(bytes[offset] | (bytes[offset + 1] << 8));
        }

        private static int ReadInt32LittleEndian(byte[] bytes, int offset)
        {
            return (int)ReadUInt32LittleEndian(bytes, offset);
        }

        private static ulong ReadUInt64LittleEndian(byte[] bytes, int offset)
        {
            return ReadUInt32LittleEndian(bytes, offset) |
                ((ulong)ReadUInt32LittleEndian(bytes, offset + 4) << 32);
        }

        private static long ReadInt64LittleEndian(byte[] bytes, int offset)
        {
            return (long)ReadUInt64LittleEndian(bytes, offset);
        }

        private static void ReadExactly(Stream stream, byte[] buffer, int offset, int count)
        {
            int readTotal = 0;
            while (readTotal < count)
            {
                int read = stream.Read(buffer, offset + readTotal, count - readTotal);
                if (read <= 0)
                    throw new EndOfStreamException();
                readTotal += read;
            }
        }

        private static ConditionMapping Clone(ConditionMapping mapping)
        {
            return new ConditionMapping
            {
                GeometryPayloadId = mapping.GeometryPayloadId,
                ColorPayloadId = mapping.ColorPayloadId,
                SourceFingerprint = mapping.SourceFingerprint,
                PolicyFingerprint = mapping.PolicyFingerprint,
                InputColorFingerprint = mapping.InputColorFingerprint,
                Climate = mapping.Climate,
                Season = mapping.Season,
                WindowStyle = mapping.WindowStyle,
                InputMeshHash = mapping.InputMeshHash,
                CandidateMeshHash = mapping.CandidateMeshHash,
            };
        }

        private static bool Same(string a, string b)
        {
            return string.Equals(a ?? string.Empty, b ?? string.Empty, StringComparison.Ordinal);
        }

        private static bool BytesEqual(byte[] a, byte[] b)
        {
            if (ReferenceEquals(a, b))
                return true;
            if (a == null || b == null || a.Length != b.Length)
                return false;
            for (int i = 0; i < a.Length; i++)
                if (a[i] != b[i])
                    return false;
            return true;
        }

        private static bool BytesEqual(byte[] bytes, int offset, byte[] expected)
        {
            if (bytes == null || expected == null || offset < 0 ||
                bytes.Length - offset < expected.Length)
                return false;
            for (int i = 0; i < expected.Length; i++)
                if (bytes[offset + i] != expected[i])
                    return false;
            return true;
        }

        private static bool Fail(string message, out string error)
        {
            error = message;
            return false;
        }
    }
}
