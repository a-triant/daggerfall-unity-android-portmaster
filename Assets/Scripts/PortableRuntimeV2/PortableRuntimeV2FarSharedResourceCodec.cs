using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    public sealed class PortableRuntimeV2FarSharedGeometryPayload
    {
        public string GeometryIdentity;
        public string GeometrySourceFingerprint;
        public string PolicyFingerprint;
        public string InputGeometryFingerprint;
        public string CandidateGeometryFingerprint;
        public int SourceColorCount;
        public int VertexCount;
        public int TriangleCount;
        public int EdgeCollapses;
        public int BoundaryEdgeCollapses;
        public int TargetTriangles;
        public int TargetTriangleOverrun;
        public float TargetTriangleRatio;
        public float EdgeScaleDenominator;
        public Vector3[] Vertices;
        public Vector3[] Normals;
        public int[] ColorSourceIndices;
        public int[] Indices;
        public Bounds Bounds;
    }

    /// <summary>
    /// Bounded codecs for invariant FAR geometry and exact condition colors.
    /// Geometry is stored without colors; ColorSourceIndices preserve the
    /// simplifier's original per-corner selection so each condition can supply
    /// its own lossless Color32 stream.
    /// </summary>
    public static class PortableRuntimeV2FarSharedResourceCodec
    {
        public const int SchemaVersion = 1;
        public const int MaximumVertices = 65535;
        public const int MaximumIndices = 196608;
        public const int MaximumPayloadBytes = PortableRuntimeV2FarPackStore.MaximumPayloadBytes;

        private const string GeometryFingerprintDomain = "PRV2.FAR.Geometry.v1";
        private const string ColorFingerprintDomain = "PRV2.FAR.Colors.v1";
#if UNITY_EDITOR
        private static bool editorPhase124BufferedFingerprints = false;
#endif

        public static string ComputeFingerprint(byte[] bytes)
        {
            if (bytes == null)
                return null;

            using (SHA256 sha = SHA256.Create())
                return ToHex(sha.ComputeHash(bytes));
        }

        public static string ComputeGeometryFingerprint(
            Vector3[] vertices,
            Vector3[] normals,
            int[] indices,
            Bounds bounds,
            int[] colorSourceIndices,
            int subMeshCount)
        {
#if UNITY_EDITOR
            using (PortableRuntimeV2FarCostProbe.Enter(26,"ComputeGeometryFingerprint"))
            {
#endif

            if (vertices == null || normals == null || indices == null)
                return null;

            try
            {
                return ComputeStreamingFingerprint(delegate(BinaryWriter writer)
                {
                    writer.Write(GeometryFingerprintDomain);
                    writer.Write(SchemaVersion);
                    writer.Write(subMeshCount);
                    writer.Write(vertices.Length);
                    writer.Write(normals.Length);
                    writer.Write(indices.Length);
                    WriteVector3(writer, bounds.center);
                    WriteVector3(writer, bounds.size);
                    for (int i = 0; i < vertices.Length; i++)
                        WriteVector3(writer, vertices[i]);
                    for (int i = 0; i < normals.Length; i++)
                        WriteVector3(writer, normals[i]);
                    for (int i = 0; i < indices.Length; i++)
                        writer.Write(indices[i]);
                    writer.Write(colorSourceIndices == null ? -1 : colorSourceIndices.Length);
                    if (colorSourceIndices != null)
                    {
                        for (int i = 0; i < colorSourceIndices.Length; i++)
                            writer.Write(colorSourceIndices[i]);
                    }
                });
            }
            catch
            {
                return null;
            }
        
#if UNITY_EDITOR
            }
#endif
}

        public static string ComputeColorFingerprint(Color32[] colors)
        {
#if UNITY_EDITOR
            using (PortableRuntimeV2FarCostProbe.Enter(27,"ComputeColorFingerprint"))
            {
#endif

            if (colors == null)
                return null;

            try
            {
                return ComputeStreamingFingerprint(delegate(BinaryWriter writer)
                {
                    writer.Write(ColorFingerprintDomain);
                    writer.Write(SchemaVersion);
                    writer.Write(colors.Length);
                    for (int i = 0; i < colors.Length; i++)
                    {
                        writer.Write(colors[i].r);
                        writer.Write(colors[i].g);
                        writer.Write(colors[i].b);
                        writer.Write(colors[i].a);
                    }
                });
            }
            catch
            {
                return null;
            }
        
#if UNITY_EDITOR
            }
#endif
}

        public static bool TrySerializeGeometry(
            PortableRuntimeV2FarSharedGeometryPayload geometry,
            out byte[] payload,
            out string error)
        {
#if UNITY_EDITOR
            using (PortableRuntimeV2FarCostProbe.Enter(28,"TrySerializeGeometry"))
            {
#endif

            payload = null;
            if (!ValidateGeometry(geometry, out error))
                return false;

            try
            {
                using (MemoryStream stream = new MemoryStream())
                using (BinaryWriter writer = new BinaryWriter(stream))
                {
                    writer.Write(SchemaVersion);
                    writer.Write(geometry.GeometryIdentity);
                    writer.Write(geometry.GeometrySourceFingerprint);
                    writer.Write(geometry.PolicyFingerprint);
                    writer.Write(geometry.InputGeometryFingerprint);
                    writer.Write(geometry.CandidateGeometryFingerprint);
                    writer.Write(geometry.SourceColorCount);
                    writer.Write(geometry.VertexCount);
                    writer.Write(geometry.TriangleCount);
                    writer.Write(geometry.EdgeCollapses);
                    writer.Write(geometry.BoundaryEdgeCollapses);
                    writer.Write(geometry.TargetTriangles);
                    writer.Write(geometry.TargetTriangleOverrun);
                    writer.Write(geometry.TargetTriangleRatio);
                    writer.Write(geometry.EdgeScaleDenominator);
                    WriteVector3Array(writer, geometry.Vertices);
                    WriteVector3Array(writer, geometry.Normals);
                    WriteIntArray(writer, geometry.ColorSourceIndices);
                    WriteIntArray(writer, geometry.Indices);
                    WriteVector3(writer, geometry.Bounds.center);
                    WriteVector3(writer, geometry.Bounds.size);
                    writer.Flush();
                    if (stream.Length <= 0 || stream.Length > MaximumPayloadBytes)
                        return Fail("geometry payload exceeds the FAR pack payload bound", out error);
                    payload = stream.ToArray();
                    error = null;
                    return true;
                }
            }
            catch (Exception exception)
            {
                return Fail("geometry payload serialization failed: " + exception.Message, out error);
            }
        
#if UNITY_EDITOR
            }
#endif
}

        public static bool TryDeserializeGeometry(
            byte[] payload,
            string expectedGeometryIdentity,
            string expectedGeometrySourceFingerprint,
            string expectedPolicyFingerprint,
            string expectedInputGeometryFingerprint,
            int expectedSourceColorCount,
            out PortableRuntimeV2FarSharedGeometryPayload geometry,
            out string error)
        {
            if (!TryParseGeometryPayload(payload, true, out geometry, out error))
                return false;
            if (!string.Equals(geometry.GeometryIdentity, expectedGeometryIdentity, StringComparison.Ordinal) ||
                !string.Equals(geometry.GeometrySourceFingerprint, expectedGeometrySourceFingerprint, StringComparison.Ordinal) ||
                !string.Equals(geometry.PolicyFingerprint, expectedPolicyFingerprint, StringComparison.Ordinal) ||
                !string.Equals(geometry.InputGeometryFingerprint, expectedInputGeometryFingerprint, StringComparison.Ordinal) ||
                geometry.SourceColorCount != expectedSourceColorCount)
            {
                geometry = null;
                return Fail("geometry payload identity or exact source/policy metadata does not match", out error);
            }
            return true;
        }

        /// <summary>
        /// Parses a geometry payload that was already selected by identity in
        /// the store index. Structural bounds, finiteness and index ranges are
        /// still enforced; only the self-referential SHA of the arrays is
        /// skipped, because the payload bytes were CRC-validated on read and
        /// the record was addressed by its content identity.
        /// </summary>
        public static bool TryDeserializeGeometryTrusted(
            byte[] payload,
            out PortableRuntimeV2FarSharedGeometryPayload geometry,
            out string error)
        {
            return TryParseGeometryPayload(payload, false, out geometry, out error);
        }

        private static bool TryParseGeometryPayload(
            byte[] payload,
            bool verifyFingerprint,
            out PortableRuntimeV2FarSharedGeometryPayload geometry,
            out string error)
        {
#if UNITY_EDITOR
            using (PortableRuntimeV2FarCostProbe.Enter(30,"TryDeserializeGeometry"))
            {
#endif

            geometry = null;
            error = null;
            if (payload == null || payload.Length <= 0 || payload.Length > MaximumPayloadBytes)
                return Fail("geometry payload is empty or exceeds the FAR pack payload bound", out error);

            try
            {
                using (MemoryStream stream = new MemoryStream(payload, false))
                using (BinaryReader reader = new BinaryReader(stream))
                {
                    if (reader.ReadInt32() != SchemaVersion)
                        return Fail("geometry payload schema is unsupported", out error);

                    PortableRuntimeV2FarSharedGeometryPayload result = new PortableRuntimeV2FarSharedGeometryPayload
                    {
                        GeometryIdentity = reader.ReadString(),
                        GeometrySourceFingerprint = reader.ReadString(),
                        PolicyFingerprint = reader.ReadString(),
                        InputGeometryFingerprint = reader.ReadString(),
                        CandidateGeometryFingerprint = reader.ReadString(),
                        SourceColorCount = reader.ReadInt32(),
                        VertexCount = reader.ReadInt32(),
                        TriangleCount = reader.ReadInt32(),
                        EdgeCollapses = reader.ReadInt32(),
                        BoundaryEdgeCollapses = reader.ReadInt32(),
                        TargetTriangles = reader.ReadInt32(),
                        TargetTriangleOverrun = reader.ReadInt32(),
                        TargetTriangleRatio = reader.ReadSingle(),
                        EdgeScaleDenominator = reader.ReadSingle(),
                    };

                    if (!HasCount(result.VertexCount, MaximumVertices) ||
                        !HasCount(result.TriangleCount * 3L, MaximumIndices))
                        return Fail("geometry payload declares counts outside the FAR bounds", out error);

                    result.Vertices = ReadVector3Array(reader, result.VertexCount);
                    result.Normals = ReadVector3Array(reader, result.VertexCount);
                    result.ColorSourceIndices = ReadIntArray(reader, result.VertexCount);
                    int indexCount = result.TriangleCount * 3;
                    result.Indices = ReadIntArray(reader, indexCount);
                    result.Bounds = new Bounds(ReadVector3(reader), ReadVector3(reader));

                    if (stream.Position != stream.Length ||
                        !ValidateGeometryShape(result, verifyFingerprint, out error))
                    {
                        if (string.IsNullOrEmpty(error))
                            error = "geometry payload structure is invalid";
                        geometry = null;
                        return false;
                    }

                    geometry = result;
                    error = null;
                    return true;
                }
            }
            catch (Exception exception)
            {
                return Fail("geometry payload failed structural validation: " + exception.Message, out error);
            }
        
#if UNITY_EDITOR
            }
#endif
}

        public static bool TrySerializeColors(Color32[] colors, out byte[] payload, out string error)
        {
#if UNITY_EDITOR
            using (PortableRuntimeV2FarCostProbe.Enter(29,"TrySerializeColors"))
            {
#endif

            payload = null;
            if (!ValidateColors(colors, out error))
                return false;

            try
            {
                using (MemoryStream stream = new MemoryStream(8 + colors.Length * 4))
                using (BinaryWriter writer = new BinaryWriter(stream))
                {
                    writer.Write(SchemaVersion);
                    writer.Write(colors.Length);
                    for (int i = 0; i < colors.Length; i++)
                    {
                        writer.Write(colors[i].r);
                        writer.Write(colors[i].g);
                        writer.Write(colors[i].b);
                        writer.Write(colors[i].a);
                    }
                    writer.Flush();
                    if (stream.Length > MaximumPayloadBytes)
                        return Fail("color payload exceeds the FAR pack payload bound", out error);
                    payload = stream.ToArray();
                    error = null;
                    return true;
                }
            }
            catch (Exception exception)
            {
                return Fail("color payload serialization failed: " + exception.Message, out error);
            }
        
#if UNITY_EDITOR
            }
#endif
}

        public static bool TryDeserializeColors(byte[] payload, int expectedColorCount, out Color32[] colors, out string error)
        {
            colors = null;
            if (payload == null || payload.Length < 8 || payload.Length > MaximumPayloadBytes)
                return Fail("color payload is empty or exceeds the FAR pack payload bound", out error);

            try
            {
                using (MemoryStream stream = new MemoryStream(payload, false))
                using (BinaryReader reader = new BinaryReader(stream))
                {
                    if (reader.ReadInt32() != SchemaVersion)
                        return Fail("color payload schema is unsupported", out error);
                    int count = reader.ReadInt32();
                    if (count <= 0 || count > MaximumVertices || count != expectedColorCount ||
                        stream.Length - stream.Position != (long)count * 4)
                        return Fail("color payload count does not match the geometry mapping", out error);

                    Color32[] result = new Color32[count];
                    byte[] raw = reader.ReadBytes(count * 4);
                    if (raw.Length != count * 4)
                        return Fail("color payload is truncated", out error);
                    for (int i = 0; i < count; i++)
                    {
                        int b = i * 4;
                        result[i] = new Color32(raw[b], raw[b + 1], raw[b + 2], raw[b + 3]);
                    }
                    if (!ValidateColors(result, out error))
                        return false;
                    colors = result;
                    error = null;
                    return true;
                }
            }
            catch (Exception exception)
            {
                return Fail("color payload failed structural validation: " + exception.Message, out error);
            }
        }

        public static bool TryRecolor(
            PortableRuntimeV2FarSharedGeometryPayload geometry,
            Color32[] sourceColors,
            out Color32[] colors,
            out string error)
        {
#if UNITY_EDITOR
            using (PortableRuntimeV2FarCostProbe.Enter(31,"TryRecolor"))
            {
#endif

            colors = null;
            if (!ValidateGeometry(geometry, out error) ||
                !ValidateColors(sourceColors, out error) ||
                sourceColors.Length != geometry.SourceColorCount)
                return Fail("source colors do not match the shared geometry's exact source vertex count", out error);

            Color32[] result = new Color32[geometry.ColorSourceIndices.Length];
            for (int i = 0; i < result.Length; i++)
            {
                int sourceIndex = geometry.ColorSourceIndices[i];
                if (sourceIndex < 0 || sourceIndex >= sourceColors.Length)
                    return Fail("geometry color-source remap is outside the exact source color stream", out error);
                result[i] = sourceColors[sourceIndex];
            }
            colors = result;
            error = null;
            return true;
        
#if UNITY_EDITOR
            }
#endif
}

        public static Mesh CreateMesh(
            PortableRuntimeV2FarSharedGeometryPayload geometry,
            Color32[] colors,
            string meshName)
        {
            return CreateMeshCore(geometry, colors, meshName, true);
        }

        public static Mesh CreateMeshTrusted(
            PortableRuntimeV2FarSharedGeometryPayload geometry,
            Color32[] colors,
            string meshName)
        {
            return CreateMeshCore(geometry, colors, meshName, false);
        }

        private static Mesh CreateMeshCore(
            PortableRuntimeV2FarSharedGeometryPayload geometry,
            Color32[] colors,
            string meshName,
            bool verifyFingerprint)
        {
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_FPS_BOTTLENECK_DIAGNOSTICS
            using (PortableRuntimeV2FpsBottleneckDiagnostics.Enter(PortableRuntimeV2FpsStage.MeshCreate))
            {
#endif

            string error;
            if (!ValidateGeometryShape(geometry, verifyFingerprint, out error) ||
                !ValidateColors(colors, out error) || colors.Length != geometry.VertexCount)
                throw new InvalidDataException(error ?? "FAR geometry/color counts do not match");

            Mesh mesh = new Mesh();
            mesh.name = string.IsNullOrEmpty(meshName) ? "RuntimeCookerPoc_FarSharedCandidate" : meshName;
            mesh.indexFormat = geometry.VertexCount > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.vertices = geometry.Vertices;
            mesh.normals = geometry.Normals;
            mesh.colors32 = colors;
            mesh.subMeshCount = 1;
            mesh.SetTriangles(geometry.Indices, 0, true);
            mesh.bounds = geometry.Bounds;
            return mesh;
        
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_FPS_BOTTLENECK_DIAGNOSTICS
            }
#endif
}

        private static bool ValidateGeometry(PortableRuntimeV2FarSharedGeometryPayload geometry, out string error)
        {
            return ValidateGeometryShape(geometry, true, out error);
        }

        private static bool ValidateGeometryShape(
            PortableRuntimeV2FarSharedGeometryPayload geometry,
            bool verifyFingerprint,
            out string error)
        {
            error = null;
            if (geometry == null || !IsHash(geometry.GeometryIdentity) ||
                !IsHash(geometry.GeometrySourceFingerprint) || !IsHash(geometry.PolicyFingerprint) ||
                !IsHash(geometry.InputGeometryFingerprint) || !IsHash(geometry.CandidateGeometryFingerprint) ||
                !HasCount(geometry.VertexCount, MaximumVertices) ||
                !HasCount((long)geometry.TriangleCount * 3, MaximumIndices) ||
                geometry.Vertices == null || geometry.Normals == null || geometry.ColorSourceIndices == null ||
                geometry.Indices == null || geometry.Vertices.Length != geometry.VertexCount ||
                geometry.Normals.Length != geometry.VertexCount ||
                geometry.ColorSourceIndices.Length != geometry.VertexCount ||
                geometry.Indices.Length != geometry.TriangleCount * 3 ||
                geometry.SourceColorCount <= 0 || geometry.SourceColorCount > MaximumVertices ||
                geometry.TargetTriangles < geometry.TriangleCount || geometry.TargetTriangleOverrun != 0 ||
                geometry.EdgeCollapses < 0 || geometry.BoundaryEdgeCollapses < 0 ||
                geometry.BoundaryEdgeCollapses > geometry.EdgeCollapses ||
                !IsFinite(geometry.TargetTriangleRatio) || geometry.TargetTriangleRatio <= 0f ||
                geometry.TargetTriangleRatio > 1f || !IsFinite(geometry.EdgeScaleDenominator) ||
                geometry.EdgeScaleDenominator < 0f || !IsValidBounds(geometry.Bounds))
                return Fail("shared FAR geometry metadata or counts are invalid", out error);

            for (int i = 0; i < geometry.VertexCount; i++)
            {
                if (!IsFinite(geometry.Vertices[i]) || !IsFinite(geometry.Normals[i]) ||
                    geometry.ColorSourceIndices[i] < 0 ||
                    geometry.ColorSourceIndices[i] >= geometry.SourceColorCount)
                    return Fail("shared FAR geometry contains invalid vertex or color-source data", out error);
            }
            for (int i = 0; i < geometry.Indices.Length; i++)
                if (geometry.Indices[i] < 0 || geometry.Indices[i] >= geometry.VertexCount)
                    return Fail("shared FAR geometry index is outside its vertex array", out error);

            if (!verifyFingerprint)
                return true;

            string computed = ComputeGeometryFingerprint(
                geometry.Vertices, geometry.Normals, geometry.Indices, geometry.Bounds,
                geometry.ColorSourceIndices, 1);
            if (!string.Equals(computed, geometry.CandidateGeometryFingerprint, StringComparison.Ordinal))
                return Fail("shared FAR geometry fingerprint does not match its arrays", out error);
            return true;
        }

        private static bool ValidateColors(Color32[] colors, out string error)
        {
            error = null;
            if (colors == null || colors.Length <= 0 || colors.Length > MaximumVertices)
                return Fail("FAR color stream is empty or exceeds the vertex bound", out error);
            for (int i = 0; i < colors.Length; i++)
                if (colors[i].a != 255)
                    return Fail("FAR color stream contains a non-opaque vertex color", out error);
            return true;
        }

        private static bool HasCount(long count, int maximum)
        {
            return count > 0 && count <= maximum;
        }

        private static bool IsHash(string value)
        {
            if (value == null || value.Length != 64)
                return false;
            for (int i = 0; i < value.Length; i++)
                if (!Uri.IsHexDigit(value[i]))
                    return false;
            return true;
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }

        private static bool IsFinite(Vector3 value)
        {
            return IsFinite(value.x) && IsFinite(value.y) && IsFinite(value.z);
        }

        private static bool IsValidBounds(Bounds bounds)
        {
            return IsFinite(bounds.center) && IsFinite(bounds.size) &&
                bounds.size.x >= 0f && bounds.size.y >= 0f && bounds.size.z >= 0f;
        }

        private static void WriteVector3Array(BinaryWriter writer, Vector3[] values)
        {
            writer.Write(values.Length);
            for (int i = 0; i < values.Length; i++)
                WriteVector3(writer, values[i]);
        }

        private static Vector3[] ReadVector3Array(BinaryReader reader, int expectedCount)
        {
            int count = reader.ReadInt32();
            if (count != expectedCount || count <= 0 || count > MaximumVertices)
                throw new InvalidDataException("FAR vector array count is outside the geometry bound");
            byte[] raw = reader.ReadBytes(count * 12);
            if (raw.Length != count * 12)
                throw new InvalidDataException("FAR vector array is truncated");
            float[] values = new float[count * 3];
            Buffer.BlockCopy(raw, 0, values, 0, raw.Length);
            Vector3[] result = new Vector3[count];
            for (int i = 0; i < count; i++)
            {
                int f = i * 3;
                result[i] = new Vector3(values[f], values[f + 1], values[f + 2]);
            }
            return result;
        }

        private static void WriteIntArray(BinaryWriter writer, int[] values)
        {
            writer.Write(values.Length);
            for (int i = 0; i < values.Length; i++)
                writer.Write(values[i]);
        }

        private static int[] ReadIntArray(BinaryReader reader, int expectedCount)
        {
            int count = reader.ReadInt32();
            if (count != expectedCount || count <= 0 || count > MaximumIndices)
                throw new InvalidDataException("FAR integer array count is outside the geometry bound");
            byte[] raw = reader.ReadBytes(count * 4);
            if (raw.Length != count * 4)
                throw new InvalidDataException("FAR integer array is truncated");
            int[] result = new int[count];
            Buffer.BlockCopy(raw, 0, result, 0, raw.Length);
            return result;
        }

        private static void WriteVector3(BinaryWriter writer, Vector3 value)
        {
            writer.Write(value.x);
            writer.Write(value.y);
            writer.Write(value.z);
        }

        private static Vector3 ReadVector3(BinaryReader reader)
        {
            return new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
        }

        private static string ToHex(byte[] bytes)
        {
            StringBuilder builder = new StringBuilder(bytes.Length * 2);
            for (int i = 0; i < bytes.Length; i++)
                builder.Append(bytes[i].ToString("X2", System.Globalization.CultureInfo.InvariantCulture));
            return builder.ToString();
        }

        private static string ComputeStreamingFingerprint(Action<BinaryWriter> writeData)
        {
            using (SHA256 sha = SHA256.Create())
            using (CryptoStream crypto = new CryptoStream(Stream.Null, sha, CryptoStreamMode.Write))
            {
#if UNITY_EDITOR
                // Retain the exact family-55 stream for matched qualification.
                if (!editorPhase124BufferedFingerprints)
                {
                    using (BinaryWriter writer = new BinaryWriter(crypto, Encoding.UTF8, true))
                    {
                        writeData(writer);
                        writer.Flush();
                    }
                    crypto.FlushFinalBlock();
                    return ToHex(sha.Hash);
                }
#endif
                // The serialized bytes and SHA domain are unchanged. Batch the
                // tiny scalar writes rather than hashing through each write.
                using (BufferedStream buffer = new BufferedStream(crypto, 8192))
                {
                    using (BinaryWriter writer = new BinaryWriter(buffer, Encoding.UTF8, true))
                    {
                        writeData(writer);
                        writer.Flush();
                    }
                    // BinaryWriter.Flush drained the buffer before finalization.
                    crypto.FlushFinalBlock();
                    return ToHex(sha.Hash);
                }
            }
        }

        private static bool Fail(string message, out string error)
        {
            error = message;
            return false;
        }
    }
}
