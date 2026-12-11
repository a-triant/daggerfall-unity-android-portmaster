using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using DaggerfallConnect;
using UnityEngine;

namespace DaggerfallWorkshop
{
    /// <summary>
    /// Exact-source catalog for offline-built, one-submesh exterior FAR LODs.
    /// Entries are optional: a missing or mismatched entry leaves the existing
    /// Stock/FAR fallback path in control.
    /// </summary>
    public sealed class PortableRuntimeV2ExteriorFarLodCatalog : ScriptableObject
    {
        public const int CurrentSchemaVersion = 1;
        public const string ExpectedCatalogId = "portable-runtime-v2-exterior-far-lod-20261018-v1";
        public const string ResourcesPath = "PortableRuntimeV2/UniversalRmbFar/PortableRuntimeV2ExteriorFarLodCatalog";
        public const int MaximumEntries = 256;

        [Serializable]
        public sealed class Entry
        {
            [SerializeField] private string blockName;
            [SerializeField] private int blockRecordIndex;
            [SerializeField] private long blockPosition;
            [SerializeField] private ClimateBases climate;
            [SerializeField] private ClimateSeason season;
            [SerializeField] private WindowStyle windowStyle;
            [SerializeField] private ColorSpace colorSpace;
            [SerializeField] private string sourceMeshFingerprint;
            [SerializeField] private int sourceVertexCount;
            [SerializeField] private int sourceTriangleCount;
            [SerializeField] private int sourceSubmeshCount;
            [SerializeField] private Bounds sourceBounds;
            [SerializeField] private int[] sourceDefaultTextureKeys;
            [SerializeField] private string[] sourceMaterialNames;
            [SerializeField] private bool[] sourceMaterialHasColor;
            [SerializeField] private Color[] sourceMaterialColors;
            [SerializeField] private Mesh farLodMesh;
            [SerializeField] private int farLodVertexCount;
            [SerializeField] private int farLodTriangleCount;
            [SerializeField] private int farLodSubmeshCount;
            [SerializeField] private Bounds farLodBounds;
            [SerializeField] private string farLodMeshGuid;
            [SerializeField] private string farLodMeshDependencyHash;

            public string BlockName { get { return blockName; } }
            public int BlockRecordIndex { get { return blockRecordIndex; } }
            public long BlockPosition { get { return blockPosition; } }
            public ClimateBases Climate { get { return climate; } }
            public ClimateSeason Season { get { return season; } }
            public WindowStyle WindowStyle { get { return windowStyle; } }
            public ColorSpace ColorSpace { get { return colorSpace; } }
            public string SourceMeshFingerprint { get { return sourceMeshFingerprint; } }
            public int SourceVertexCount { get { return sourceVertexCount; } }
            public int SourceTriangleCount { get { return sourceTriangleCount; } }
            public int SourceSubmeshCount { get { return sourceSubmeshCount; } }
            public Bounds SourceBounds { get { return sourceBounds; } }
            public int[] SourceDefaultTextureKeys { get { return sourceDefaultTextureKeys; } }
            public string[] SourceMaterialNames { get { return sourceMaterialNames; } }
            public bool[] SourceMaterialHasColor { get { return sourceMaterialHasColor; } }
            public Color[] SourceMaterialColors { get { return sourceMaterialColors; } }
            public Mesh FarLodMesh { get { return farLodMesh; } }
            public int FarLodVertexCount { get { return farLodVertexCount; } }
            public int FarLodTriangleCount { get { return farLodTriangleCount; } }
            public int FarLodSubmeshCount { get { return farLodSubmeshCount; } }
            public Bounds FarLodBounds { get { return farLodBounds; } }
            public string FarLodMeshGuid { get { return farLodMeshGuid; } }
            public string FarLodMeshDependencyHash { get { return farLodMeshDependencyHash; } }

            public Entry(
                string blockName,
                int blockRecordIndex,
                long blockPosition,
                ClimateBases climate,
                ClimateSeason season,
                WindowStyle windowStyle,
                ColorSpace colorSpace,
                string sourceMeshFingerprint,
                int sourceVertexCount,
                int sourceTriangleCount,
                int sourceSubmeshCount,
                Bounds sourceBounds,
                int[] sourceDefaultTextureKeys,
                string[] sourceMaterialNames,
                bool[] sourceMaterialHasColor,
                Color[] sourceMaterialColors,
                Mesh farLodMesh,
                int farLodVertexCount,
                int farLodTriangleCount,
                int farLodSubmeshCount,
                Bounds farLodBounds,
                string farLodMeshGuid,
                string farLodMeshDependencyHash)
            {
                this.blockName = blockName;
                this.blockRecordIndex = blockRecordIndex;
                this.blockPosition = blockPosition;
                this.climate = climate;
                this.season = season;
                this.windowStyle = windowStyle;
                this.colorSpace = colorSpace;
                this.sourceMeshFingerprint = sourceMeshFingerprint;
                this.sourceVertexCount = sourceVertexCount;
                this.sourceTriangleCount = sourceTriangleCount;
                this.sourceSubmeshCount = sourceSubmeshCount;
                this.sourceBounds = sourceBounds;
                this.sourceDefaultTextureKeys = sourceDefaultTextureKeys == null ? null : (int[])sourceDefaultTextureKeys.Clone();
                this.sourceMaterialNames = sourceMaterialNames == null ? null : (string[])sourceMaterialNames.Clone();
                this.sourceMaterialHasColor = sourceMaterialHasColor == null ? null : (bool[])sourceMaterialHasColor.Clone();
                this.sourceMaterialColors = sourceMaterialColors == null ? null : (Color[])sourceMaterialColors.Clone();
                this.farLodMesh = farLodMesh;
                this.farLodVertexCount = farLodVertexCount;
                this.farLodTriangleCount = farLodTriangleCount;
                this.farLodSubmeshCount = farLodSubmeshCount;
                this.farLodBounds = farLodBounds;
                this.farLodMeshGuid = farLodMeshGuid;
                this.farLodMeshDependencyHash = farLodMeshDependencyHash;
            }

            internal bool Matches(
                string candidateBlockName,
                int candidateRecordIndex,
                long candidatePosition,
                DaggerfallMesh identity,
                Mesh sourceMesh,
                IList<Material> materials,
                int[] textureKeys,
                ColorSpace activeColorSpace)
            {
                if (string.IsNullOrEmpty(candidateBlockName) ||
                    !string.Equals(blockName, candidateBlockName, StringComparison.OrdinalIgnoreCase) ||
                    blockRecordIndex != candidateRecordIndex || blockPosition != candidatePosition ||
                    identity == null || sourceMesh == null || materials == null ||
                    identity.Climate != climate || identity.Season != season ||
                    identity.WindowStyle != windowStyle || activeColorSpace != colorSpace ||
                    sourceMesh.vertexCount != sourceVertexCount ||
                    sourceMesh.subMeshCount != sourceSubmeshCount ||
                    sourceMesh.bounds.center != sourceBounds.center ||
                    sourceMesh.bounds.size != sourceBounds.size ||
                    textureKeys == null || !SequenceEqual(sourceDefaultTextureKeys, textureKeys) ||
                    materials.Count != sourceSubmeshCount ||
                    sourceMaterialNames == null || sourceMaterialHasColor == null || sourceMaterialColors == null ||
                    sourceMaterialNames.Length != materials.Count ||
                    sourceMaterialHasColor.Length != materials.Count || sourceMaterialColors.Length != materials.Count)
                    return false;

                for (int i = 0; i < materials.Count; i++)
                {
                    Material material = materials[i];
                    if (material == null ||
                        !string.Equals(material.name, sourceMaterialNames[i], StringComparison.Ordinal) ||
                        material.HasProperty("_Color") != sourceMaterialHasColor[i])
                        return false;
                    Color color = material.HasProperty("_Color") ? material.GetColor("_Color") : Color.white;
                    if (color != sourceMaterialColors[i])
                        return false;
                }

                string fingerprint;
                string ignored;
                return PortableRuntimeV2ExteriorFarLodMeshFingerprint.TryCompute(sourceMesh, out fingerprint, out ignored) &&
                    string.Equals(sourceMeshFingerprint, fingerprint, StringComparison.Ordinal);
            }

            internal bool Validate(out string error)
            {
                error = null;
                if (string.IsNullOrWhiteSpace(blockName) || !blockName.EndsWith(".RMB", StringComparison.OrdinalIgnoreCase) ||
                    blockRecordIndex < 0 || blockPosition < 0 ||
                    string.IsNullOrEmpty(sourceMeshFingerprint) || sourceMeshFingerprint.Length != 16 ||
                    sourceVertexCount <= 0 || sourceTriangleCount <= 0 || sourceSubmeshCount <= 0 ||
                    sourceDefaultTextureKeys == null || sourceDefaultTextureKeys.Length != sourceSubmeshCount ||
                    sourceMaterialNames == null || sourceMaterialNames.Length != sourceSubmeshCount ||
                    sourceMaterialHasColor == null || sourceMaterialHasColor.Length != sourceSubmeshCount ||
                    sourceMaterialColors == null || sourceMaterialColors.Length != sourceSubmeshCount ||
                    farLodMesh == null || !farLodMesh.isReadable ||
                    farLodVertexCount <= 0 || farLodTriangleCount <= 0 || farLodSubmeshCount != 1 ||
                    farLodVertexCount >= sourceVertexCount || farLodTriangleCount >= sourceTriangleCount ||
                    farLodMesh.vertexCount != farLodVertexCount || farLodMesh.subMeshCount != farLodSubmeshCount ||
                    !string.Equals(farLodMeshGuid, farLodMeshGuid == null ? string.Empty : farLodMeshGuid.Trim(), StringComparison.Ordinal) ||
                    string.IsNullOrWhiteSpace(farLodMeshGuid) || string.IsNullOrWhiteSpace(farLodMeshDependencyHash) ||
                    farLodMesh.bounds.center != farLodBounds.center || farLodMesh.bounds.size != farLodBounds.size ||
                    farLodBounds.center != sourceBounds.center || farLodBounds.size != sourceBounds.size ||
                    farLodMesh.colors32 == null || farLodMesh.colors32.Length != farLodMesh.vertexCount)
                {
                    error = "FAR LOD entry has missing pins, invalid source metadata, or an unqualified output mesh.";
                    return false;
                }

                long triangles = 0;
                for (int submesh = 0; submesh < farLodMesh.subMeshCount; submesh++)
                {
                    if (farLodMesh.GetTopology(submesh) != MeshTopology.Triangles)
                    {
                        error = "FAR LOD entry contains a non-triangle output submesh.";
                        return false;
                    }
                    triangles += (long)farLodMesh.GetIndexCount(submesh) / 3L;
                }
                if (triangles != farLodTriangleCount)
                {
                    error = "FAR LOD triangle count does not match the pinned entry.";
                    return false;
                }

                return true;
            }
        }

        [SerializeField] private int schemaVersion = CurrentSchemaVersion;
        [SerializeField] private string catalogId = ExpectedCatalogId;
        [SerializeField] private Entry[] entries = Array.Empty<Entry>();
        [NonSerialized] private int runtimeValidationState;
        [NonSerialized] private string runtimeValidationError;

        public int SchemaVersion { get { return schemaVersion; } }
        public string CatalogId { get { return catalogId; } }
        public Entry[] Entries { get { return entries; } }

        public void ConfigureForBuild(string id, Entry[] candidateEntries)
        {
            schemaVersion = CurrentSchemaVersion;
            catalogId = id;
            entries = candidateEntries == null ? Array.Empty<Entry>() : (Entry[])candidateEntries.Clone();
            runtimeValidationState = 0;
            runtimeValidationError = null;
        }

        public bool Validate(out string error)
        {
            error = null;
            if (schemaVersion != CurrentSchemaVersion || catalogId != ExpectedCatalogId ||
                entries == null || entries.Length < 1 || entries.Length > MaximumEntries)
            {
                error = "FAR LOD catalog schema, identity, or bounded entry count is invalid.";
                return false;
            }

            for (int i = 0; i < entries.Length; i++)
            {
                Entry entry = entries[i];
                if (entry == null || !entry.Validate(out error))
                {
                    error = "FAR LOD entry " + i.ToString(CultureInfo.InvariantCulture) + ": " + error;
                    return false;
                }
                for (int previous = 0; previous < i; previous++)
                {
                    Entry other = entries[previous];
                    if (string.Equals(other.BlockName, entry.BlockName, StringComparison.OrdinalIgnoreCase) &&
                        other.BlockRecordIndex == entry.BlockRecordIndex && other.BlockPosition == entry.BlockPosition &&
                        other.Climate == entry.Climate && other.Season == entry.Season &&
                        other.WindowStyle == entry.WindowStyle)
                    {
                        error = "FAR LOD catalog contains a duplicate exact source-condition key.";
                        return false;
                    }
                }
            }
            return true;
        }

        public bool TryResolve(
            string blockName,
            int blockRecordIndex,
            long blockPosition,
            DaggerfallMesh identity,
            Mesh sourceMesh,
            IList<Material> sourceMaterials,
            int[] sourceTextureKeys,
            ColorSpace activeColorSpace,
            out Entry resolvedEntry,
            out string fallbackReason)
        {
            resolvedEntry = null;
            fallbackReason = "no exact offline FAR LOD catalog entry";
            if (runtimeValidationState == 0)
            {
                runtimeValidationState = Validate(out runtimeValidationError) ? 1 : -1;
            }
            if (runtimeValidationState != 1)
            {
                fallbackReason = "invalid FAR LOD catalog: " + runtimeValidationError;
                return false;
            }

            for (int i = 0; i < entries.Length; i++)
            {
                Entry entry = entries[i];
                if (!string.Equals(entry.BlockName, blockName, StringComparison.OrdinalIgnoreCase) ||
                    entry.BlockRecordIndex != blockRecordIndex || entry.BlockPosition != blockPosition ||
                    identity == null || entry.Climate != identity.Climate || entry.Season != identity.Season ||
                    entry.WindowStyle != identity.WindowStyle)
                    continue;

                if (!entry.Matches(blockName, blockRecordIndex, blockPosition, identity, sourceMesh,
                    sourceMaterials, sourceTextureKeys, activeColorSpace))
                {
                    fallbackReason = "offline FAR LOD source mesh, condition, material, or color-space pin mismatch";
                    return false;
                }

                resolvedEntry = entry;
                fallbackReason = null;
                return true;
            }
            return false;
        }

        private static bool SequenceEqual(int[] a, int[] b)
        {
            if (a == null || b == null || a.Length != b.Length)
                return false;
            for (int i = 0; i < a.Length; i++)
            {
                if (a[i] != b[i])
                    return false;
            }
            return true;
        }
    }

    /// <summary>
    /// Stable FNV-1a fingerprint of mesh channels that define CombinedModels
    /// geometry and its source partition. This is evaluated only while an
    /// exact FAR catalog key is being considered, never in the frame loop.
    /// </summary>
    public static class PortableRuntimeV2ExteriorFarLodMeshFingerprint
    {
        [StructLayout(LayoutKind.Explicit)]
        private struct FloatBits
        {
            [FieldOffset(0)] public float Value;
            [FieldOffset(0)] public uint Bits;
        }

        private const ulong OffsetBasis = 14695981039346656037UL;
        private const ulong Prime = 1099511628211UL;

        public static bool TryCompute(Mesh mesh, out string fingerprint, out string error)
        {
            fingerprint = null;
            error = null;
            if (mesh == null || !mesh.isReadable)
            {
                error = "Source mesh is missing or unreadable.";
                return false;
            }

            try
            {
                ulong hash = OffsetBasis;
                Vector3[] vertices = mesh.vertices;
                Vector3[] normals = mesh.normals;
                Vector4[] tangents = mesh.tangents;
                Color32[] colors = mesh.colors32;
                Add(ref hash, (uint)vertices.Length);
                Add(ref hash, (uint)normals.Length);
                Add(ref hash, (uint)tangents.Length);
                Add(ref hash, (uint)colors.Length);
                AddVector3(ref hash, mesh.bounds.center);
                AddVector3(ref hash, mesh.bounds.size);
                for (int i = 0; i < vertices.Length; i++) AddVector3(ref hash, vertices[i]);
                for (int i = 0; i < normals.Length; i++) AddVector3(ref hash, normals[i]);
                for (int i = 0; i < tangents.Length; i++) AddVector4(ref hash, tangents[i]);
                for (int i = 0; i < colors.Length; i++)
                {
                    Color32 color = colors[i];
                    Add(ref hash, (uint)(color.r | (color.g << 8) | (color.b << 16) | (color.a << 24)));
                }

                List<Vector4> uv = new List<Vector4>(vertices.Length);
                for (int channel = 0; channel < 8; channel++)
                {
                    uv.Clear();
                    mesh.GetUVs(channel, uv);
                    Add(ref hash, (uint)uv.Count);
                    for (int i = 0; i < uv.Count; i++) AddVector4(ref hash, uv[i]);
                }

                Add(ref hash, (uint)mesh.subMeshCount);
                for (int submesh = 0; submesh < mesh.subMeshCount; submesh++)
                {
                    Add(ref hash, (uint)mesh.GetTopology(submesh));
                    int[] indices = mesh.GetIndices(submesh);
                    Add(ref hash, (uint)indices.Length);
                    for (int i = 0; i < indices.Length; i++) Add(ref hash, (uint)indices[i]);
                }

                fingerprint = hash.ToString("x16", CultureInfo.InvariantCulture);
                return true;
            }
            catch (Exception exception)
            {
                error = "Mesh fingerprint failed: " + exception.GetType().Name;
                return false;
            }
        }

#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_VISIBILITY_SNAPSHOT_ONLY_DIAGNOSTICS
        // Diagnostic-only component digests for the bounded complex-RMB FAR
        // mismatch cohort. The main fingerprint remains authoritative and unchanged.
        internal static string DescribeChannelDigests(Mesh mesh)
        {
            if (mesh == null || !mesh.isReadable)
                return "unavailable";

            try
            {
                Vector3[] vertices = mesh.vertices;
                Vector3[] normals = mesh.normals;
                Vector4[] tangents = mesh.tangents;
                Color32[] colors = mesh.colors32;
                Bounds bounds = mesh.bounds;
                StringBuilder result = new StringBuilder(640);
                result.Append("v=").Append(vertices.Length).Append(':').Append(HashVector3Array(vertices))
                    .Append('/').Append(HashCanonicalVector3Array(vertices));
                result.Append(";n=").Append(normals.Length).Append(':').Append(HashVector3Array(normals))
                    .Append('/').Append(HashCanonicalVector3Array(normals));
                result.Append(";t=").Append(tangents.Length).Append(':').Append(HashVector4Array(tangents))
                    .Append('/').Append(HashCanonicalVector4Array(tangents));
                result.Append(";c=").Append(colors.Length).Append(':').Append(HashColorArray(colors));
                result.Append(";b=").Append(HashBounds(bounds)).Append('/')
                    .Append(HashCanonicalBounds(bounds));

                List<Vector4> uv = new List<Vector4>(vertices.Length);
                for (int channel = 0; channel < 8; channel++)
                {
                    uv.Clear();
                    mesh.GetUVs(channel, uv);
                    result.Append(";uv").Append(channel).Append('=')
                        .Append(uv.Count).Append(':').Append(HashVector4List(uv));
                    if (uv.Count > 0)
                        result.Append('/').Append(HashCanonicalVector4List(uv));
                }

                int indexCount;
                result.Append(";geometry=").Append(mesh.subMeshCount).Append('/')
                    .Append(HashGeometry(mesh, out indexCount));
                result.Append(";indices=").Append(indexCount);
                AppendTangentSpecialValues(result, tangents);
                return result.ToString();
            }
            catch (Exception exception)
            {
                return "unavailable:" + exception.GetType().Name;
            }
        }

        private static string HashVector3Array(Vector3[] values)
        {
            ulong hash = OffsetBasis;
            Add(ref hash, (uint)values.Length);
            for (int i = 0; i < values.Length; i++) AddVector3(ref hash, values[i]);
            return hash.ToString("x16", CultureInfo.InvariantCulture);
        }

        private static string HashCanonicalVector3Array(Vector3[] values)
        {
            ulong hash = OffsetBasis;
            Add(ref hash, (uint)values.Length);
            for (int i = 0; i < values.Length; i++) AddCanonicalVector3(ref hash, values[i]);
            return hash.ToString("x16", CultureInfo.InvariantCulture);
        }

        private static string HashVector4Array(Vector4[] values)
        {
            ulong hash = OffsetBasis;
            Add(ref hash, (uint)values.Length);
            for (int i = 0; i < values.Length; i++) AddVector4(ref hash, values[i]);
            return hash.ToString("x16", CultureInfo.InvariantCulture);
        }

        private static string HashCanonicalVector4Array(Vector4[] values)
        {
            ulong hash = OffsetBasis;
            Add(ref hash, (uint)values.Length);
            for (int i = 0; i < values.Length; i++) AddCanonicalVector4(ref hash, values[i]);
            return hash.ToString("x16", CultureInfo.InvariantCulture);
        }

        private static string HashVector4List(List<Vector4> values)
        {
            ulong hash = OffsetBasis;
            Add(ref hash, (uint)values.Count);
            for (int i = 0; i < values.Count; i++) AddVector4(ref hash, values[i]);
            return hash.ToString("x16", CultureInfo.InvariantCulture);
        }

        private static string HashCanonicalVector4List(List<Vector4> values)
        {
            ulong hash = OffsetBasis;
            Add(ref hash, (uint)values.Count);
            for (int i = 0; i < values.Count; i++) AddCanonicalVector4(ref hash, values[i]);
            return hash.ToString("x16", CultureInfo.InvariantCulture);
        }

        private static string HashColorArray(Color32[] values)
        {
            ulong hash = OffsetBasis;
            Add(ref hash, (uint)values.Length);
            for (int i = 0; i < values.Length; i++)
            {
                Color32 color = values[i];
                Add(ref hash, (uint)(color.r | (color.g << 8) | (color.b << 16) | (color.a << 24)));
            }
            return hash.ToString("x16", CultureInfo.InvariantCulture);
        }

        private static string HashBounds(Bounds bounds)
        {
            ulong hash = OffsetBasis;
            AddVector3(ref hash, bounds.center);
            AddVector3(ref hash, bounds.size);
            return hash.ToString("x16", CultureInfo.InvariantCulture);
        }

        private static string HashCanonicalBounds(Bounds bounds)
        {
            ulong hash = OffsetBasis;
            AddCanonicalVector3(ref hash, bounds.center);
            AddCanonicalVector3(ref hash, bounds.size);
            return hash.ToString("x16", CultureInfo.InvariantCulture);
        }

        private static void AddCanonicalVector3(ref ulong hash, Vector3 value)
        {
            AddCanonicalFloat(ref hash, value.x);
            AddCanonicalFloat(ref hash, value.y);
            AddCanonicalFloat(ref hash, value.z);
        }

        private static void AddCanonicalVector4(ref ulong hash, Vector4 value)
        {
            AddCanonicalFloat(ref hash, value.x);
            AddCanonicalFloat(ref hash, value.y);
            AddCanonicalFloat(ref hash, value.z);
            AddCanonicalFloat(ref hash, value.w);
        }

        private static void AddCanonicalFloat(ref ulong hash, float value)
        {
            FloatBits bits = new FloatBits { Value = value };
            if (float.IsNaN(value))
                bits.Bits = 0x7fc00000u;
            else if ((bits.Bits & 0x7fffffffu) == 0)
                bits.Bits = 0;
            Add(ref hash, bits.Bits);
        }

        private static string HashGeometry(Mesh mesh, out int indexCount)
        {
            ulong hash = OffsetBasis;
            indexCount = 0;
            Add(ref hash, (uint)mesh.subMeshCount);
            for (int submesh = 0; submesh < mesh.subMeshCount; submesh++)
            {
                Add(ref hash, (uint)mesh.GetTopology(submesh));
                int[] indices = mesh.GetIndices(submesh);
                indexCount += indices.Length;
                Add(ref hash, (uint)indices.Length);
                for (int i = 0; i < indices.Length; i++) Add(ref hash, (uint)indices[i]);
            }
            return hash.ToString("x16", CultureInfo.InvariantCulture);
        }

        private static void AppendTangentSpecialValues(StringBuilder result, Vector4[] tangents)
        {
            int nanCount = 0;
            int infinityCount = 0;
            int negativeZeroCount = 0;
            uint firstNanBits = 0;
            bool nanBitsMatch = true;
            for (int i = 0; i < tangents.Length; i++)
            {
                CountTangentSpecial(tangents[i].x, ref nanCount, ref infinityCount,
                    ref negativeZeroCount, ref firstNanBits, ref nanBitsMatch);
                CountTangentSpecial(tangents[i].y, ref nanCount, ref infinityCount,
                    ref negativeZeroCount, ref firstNanBits, ref nanBitsMatch);
                CountTangentSpecial(tangents[i].z, ref nanCount, ref infinityCount,
                    ref negativeZeroCount, ref firstNanBits, ref nanBitsMatch);
                CountTangentSpecial(tangents[i].w, ref nanCount, ref infinityCount,
                    ref negativeZeroCount, ref firstNanBits, ref nanBitsMatch);
            }

            result.Append(";tSpecial=nan").Append(nanCount).Append(':');
            if (nanCount == 0)
                result.Append("none");
            else if (nanBitsMatch)
                result.Append(firstNanBits.ToString("x8", CultureInfo.InvariantCulture));
            else
                result.Append("mixed");
            result.Append(",inf").Append(infinityCount).Append(",neg0").Append(negativeZeroCount);
        }

        private static void CountTangentSpecial(
            float value,
            ref int nanCount,
            ref int infinityCount,
            ref int negativeZeroCount,
            ref uint firstNanBits,
            ref bool nanBitsMatch)
        {
            FloatBits bits = new FloatBits { Value = value };
            if (float.IsNaN(value))
            {
                if (nanCount == 0) firstNanBits = bits.Bits;
                else if (firstNanBits != bits.Bits) nanBitsMatch = false;
                nanCount++;
            }
            else if (float.IsInfinity(value))
                infinityCount++;
            else if (bits.Bits == 0x80000000u)
                negativeZeroCount++;
        }
#endif

        private static void AddVector3(ref ulong hash, Vector3 value)
        {
            AddFloat(ref hash, value.x);
            AddFloat(ref hash, value.y);
            AddFloat(ref hash, value.z);
        }

        private static void AddVector4(ref ulong hash, Vector4 value)
        {
            AddFloat(ref hash, value.x);
            AddFloat(ref hash, value.y);
            AddFloat(ref hash, value.z);
            AddFloat(ref hash, value.w);
        }

        private static void AddFloat(ref ulong hash, float value)
        {
            FloatBits bits = new FloatBits { Value = value };
            Add(ref hash, bits.Bits);
        }

        private static void Add(ref ulong hash, uint value)
        {
            for (int i = 0; i < 4; i++)
            {
                hash ^= (byte)value;
                hash *= Prime;
                value >>= 8;
            }
        }
    }
}
