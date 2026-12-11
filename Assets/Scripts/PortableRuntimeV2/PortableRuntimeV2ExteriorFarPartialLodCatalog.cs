using System;
using System.Collections.Generic;
using System.Globalization;
using DaggerfallConnect;
using DaggerfallWorkshop.Utility;
using UnityEngine;

namespace DaggerfallWorkshop
{
    [Flags]
    public enum PortableRuntimeV2ExteriorFarPartialSlotKind : byte
    {
        None = 0,
        DynamicWindow = 1,
        Emissive = 2,
    }

    /// <summary>
    /// Exact-source FAR catalog for assets that simplify ordinary static
    /// geometry while flattening validated window/emissive source slots into
    /// non-emissive vertex-color surfaces. Every other source slot remains
    /// subject to the ordinary FAR material gates.
    /// </summary>
    public sealed class PortableRuntimeV2ExteriorFarPartialLodCatalog : ScriptableObject
    {
        public const int CurrentSchemaVersion = 2;
        public const string ExpectedCatalogId = "portable-runtime-v2-exterior-far-partial-lod-20261018-v2-non-emissive";
        public const string ResourcesPath = "PortableRuntimeV2/UniversalRmbFar/PortableRuntimeV2ExteriorFarPartialLodCatalog";
        // The global 920-RMB inventory has hundreds of mixed ordinary/window
        // identities. Keep the catalog bounded while allowing a broad exact
        // source batch (Day + Night entries) to share one Resources asset.
        public const int MaximumEntries = 2048;
        public const int HighSubmissionSavingsMinimumSourceSubmeshes = 5;
        // A few very small RMBs cannot be simplified without visible silhouette
        // damage. Their exact source geometry can still qualify when it is
        // flattened to one non-emissive submission.
        public const int MaximumSubmissionOnlySourceTriangles = 256;
        public const float StandardMaximumFarTriangleFraction = 0.90f;
        public const float HighSubmissionSavingsMaximumFarTriangleFraction = 0.95f;

        public static bool IsSubmissionOnlyRepresentationAllowed(
            int sourceTriangleCount,
            int sourceSubmeshCount,
            int sourceVertexCount,
            int farTriangleCount,
            int farVertexCount)
        {
            return sourceTriangleCount > 0 &&
                sourceTriangleCount <= MaximumSubmissionOnlySourceTriangles &&
                sourceSubmeshCount >= 2 &&
                sourceVertexCount > 0 &&
                farTriangleCount == sourceTriangleCount &&
                farVertexCount == sourceVertexCount;
        }

        /// <summary>
        /// Confirms the bounded submission-only fallback keeps every source
        /// vertex, normal, and triangle index while flattening material slots.
        /// FAR colors may differ because distant emission and textures are
        /// intentionally approximated, but the visible geometry must be exact.
        /// </summary>
        public static bool SubmissionOnlyGeometryMatchesSource(Mesh sourceMesh, Mesh farMesh)
        {
            if (sourceMesh == null || farMesh == null || !sourceMesh.isReadable || !farMesh.isReadable ||
                sourceMesh.subMeshCount < 2 || farMesh.subMeshCount != 1 ||
                sourceMesh.vertexCount <= 0 || farMesh.vertexCount != sourceMesh.vertexCount ||
                sourceMesh.GetTopology(0) != MeshTopology.Triangles ||
                farMesh.GetTopology(0) != MeshTopology.Triangles)
                return false;

            Vector3[] sourceVertices = sourceMesh.vertices;
            Vector3[] sourceNormals = sourceMesh.normals;
            Vector3[] farVertices = farMesh.vertices;
            Vector3[] farNormals = farMesh.normals;
            int[] farIndices = farMesh.GetTriangles(0, true);
            if (sourceVertices == null || sourceNormals == null || farVertices == null || farNormals == null ||
                farIndices == null || sourceVertices.Length != sourceMesh.vertexCount ||
                sourceNormals.Length != sourceVertices.Length || farVertices.Length != sourceVertices.Length ||
                farNormals.Length != farVertices.Length)
                return false;

            for (int vertex = 0; vertex < sourceVertices.Length; vertex++)
                if (!sourceVertices[vertex].Equals(farVertices[vertex]) ||
                    !sourceNormals[vertex].Equals(farNormals[vertex]))
                    return false;

            long sourceIndexCount = 0;
            for (int submesh = 0; submesh < sourceMesh.subMeshCount; submesh++)
            {
                if (sourceMesh.GetTopology(submesh) != MeshTopology.Triangles)
                    return false;
                sourceIndexCount += sourceMesh.GetIndexCount(submesh);
                if (sourceIndexCount > int.MaxValue)
                    return false;
            }
            if (sourceIndexCount == 0 || sourceIndexCount != farIndices.Length || sourceIndexCount % 3 != 0)
                return false;

            int cursor = 0;
            for (int submesh = 0; submesh < sourceMesh.subMeshCount; submesh++)
            {
                int[] sourceIndices = sourceMesh.GetTriangles(submesh, true);
                if (sourceIndices == null || sourceIndices.Length != sourceMesh.GetIndexCount(submesh))
                    return false;
                for (int index = 0; index < sourceIndices.Length; index++)
                {
                    if (sourceIndices[index] < 0 || sourceIndices[index] >= sourceVertices.Length ||
                        cursor >= farIndices.Length || farIndices[cursor] != sourceIndices[index])
                        return false;
                    cursor++;
                }
            }
            return cursor == farIndices.Length;
        }

        public static float GetMaximumAllowedFarTriangleFraction(int sourceSubmeshCount)
        {
            if (sourceSubmeshCount <= 0 || sourceSubmeshCount > 63)
                throw new ArgumentOutOfRangeException("sourceSubmeshCount");
            return sourceSubmeshCount >= HighSubmissionSavingsMinimumSourceSubmeshes
                ? HighSubmissionSavingsMaximumFarTriangleFraction
                : StandardMaximumFarTriangleFraction;
        }

        public static int GetMaximumAllowedFarTriangleCount(int sourceTriangleCount, int sourceSubmeshCount)
        {
            if (sourceTriangleCount <= 0)
                throw new ArgumentOutOfRangeException("sourceTriangleCount");
            float fraction = GetMaximumAllowedFarTriangleFraction(sourceSubmeshCount);
            return Mathf.FloorToInt(sourceTriangleCount * fraction + 0.0001f);
        }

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
            [SerializeField] private bool[] sourceMaterialHasEmissionColor;
            [SerializeField] private Color[] sourceMaterialEmissionColors;
            [SerializeField] private string[] sourceMaterialKeywordSignatures;
            [SerializeField] private byte[] sourceSlotKinds;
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
            public bool[] SourceMaterialHasEmissionColor { get { return sourceMaterialHasEmissionColor; } }
            public Color[] SourceMaterialEmissionColors { get { return sourceMaterialEmissionColors; } }
            public string[] SourceMaterialKeywordSignatures { get { return sourceMaterialKeywordSignatures; } }
            public byte[] SourceSlotKinds { get { return sourceSlotKinds; } }
            public Mesh FarLodMesh { get { return farLodMesh; } }
            public int FarLodVertexCount { get { return farLodVertexCount; } }
            public int FarLodTriangleCount { get { return farLodTriangleCount; } }
            public int FarLodSubmeshCount { get { return farLodSubmeshCount; } }
            public Bounds FarLodBounds { get { return farLodBounds; } }
            public string FarLodMeshGuid { get { return farLodMeshGuid; } }
            public string FarLodMeshDependencyHash { get { return farLodMeshDependencyHash; } }
            public bool IsSubmissionOnlyFallback
            {
                get
                {
                    return IsSubmissionOnlyRepresentationAllowed(
                        sourceTriangleCount, sourceSubmeshCount, sourceVertexCount,
                        farLodTriangleCount, farLodVertexCount);
                }
            }
            public int PartialSlotCount
            {
                get
                {
                    int count = 0;
                    if (sourceSlotKinds != null)
                        for (int i = 0; i < sourceSlotKinds.Length; i++)
                            if (sourceSlotKinds[i] != 0) count++;
                    return count;
                }
            }
            public ulong PartialSlotMask
            {
                get
                {
                    ulong mask = 0;
                    if (sourceSlotKinds != null)
                    {
                        int count = Math.Min(sourceSlotKinds.Length, 63);
                        for (int i = 0; i < count; i++)
                            if (sourceSlotKinds[i] != 0)
                                mask |= 1UL << i;
                    }
                    return mask;
                }
            }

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
                bool[] sourceMaterialHasEmissionColor,
                Color[] sourceMaterialEmissionColors,
                string[] sourceMaterialKeywordSignatures,
                byte[] sourceSlotKinds,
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
                this.sourceDefaultTextureKeys = Clone(sourceDefaultTextureKeys);
                this.sourceMaterialNames = Clone(sourceMaterialNames);
                this.sourceMaterialHasColor = Clone(sourceMaterialHasColor);
                this.sourceMaterialColors = Clone(sourceMaterialColors);
                this.sourceMaterialHasEmissionColor = Clone(sourceMaterialHasEmissionColor);
                this.sourceMaterialEmissionColors = Clone(sourceMaterialEmissionColors);
                this.sourceMaterialKeywordSignatures = Clone(sourceMaterialKeywordSignatures);
                this.sourceSlotKinds = Clone(sourceSlotKinds);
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
                    sourceMesh.vertexCount != sourceVertexCount || sourceMesh.subMeshCount != sourceSubmeshCount ||
                    sourceMesh.bounds.center != sourceBounds.center || sourceMesh.bounds.size != sourceBounds.size ||
                    textureKeys == null || !SequenceEqual(sourceDefaultTextureKeys, textureKeys) ||
                    materials.Count != sourceSubmeshCount ||
                    !ArrayLength(sourceMaterialNames, sourceSubmeshCount) ||
                    !ArrayLength(sourceMaterialHasColor, sourceSubmeshCount) ||
                    !ArrayLength(sourceMaterialColors, sourceSubmeshCount) ||
                    !ArrayLength(sourceMaterialHasEmissionColor, sourceSubmeshCount) ||
                    !ArrayLength(sourceMaterialEmissionColors, sourceSubmeshCount) ||
                    !ArrayLength(sourceMaterialKeywordSignatures, sourceSubmeshCount) ||
                    !ArrayLength(sourceSlotKinds, sourceSubmeshCount))
                    return false;

                for (int i = 0; i < materials.Count; i++)
                {
                    Material material = materials[i];
                    if (material == null ||
                        !string.Equals(material.name, sourceMaterialNames[i], StringComparison.Ordinal) ||
                        material.HasProperty("_Color") != sourceMaterialHasColor[i] ||
                        material.HasProperty("_EmissionColor") != sourceMaterialHasEmissionColor[i] ||
                        !string.Equals(CanonicalKeywordSignature(material.shaderKeywords),
                            sourceMaterialKeywordSignatures[i], StringComparison.Ordinal))
                        return false;

                    Color color = material.HasProperty("_Color") ? material.GetColor("_Color") : Color.white;
                    Color emission = material.HasProperty("_EmissionColor")
                        ? material.GetColor("_EmissionColor")
                        : Color.black;
                    if (color != sourceMaterialColors[i] || emission != sourceMaterialEmissionColors[i])
                        return false;
                }

                string fingerprint;
                string ignored;
                if (!PortableRuntimeV2ExteriorFarLodMeshFingerprint.TryCompute(sourceMesh, out fingerprint, out ignored) ||
                    !string.Equals(sourceMeshFingerprint, fingerprint, StringComparison.Ordinal))
                    return false;

                return !IsSubmissionOnlyFallback ||
                    SubmissionOnlyGeometryMatchesSource(sourceMesh, farLodMesh);
            }

#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_VISIBILITY_SNAPSHOT_ONLY_DIAGNOSTICS
            // Diagnostic-only explanation for bounded Android high-complexity
            // FAR failure probes. This does not participate in Matches() or selection.
            internal string DescribeFirstMismatch(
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
                    !string.Equals(blockName, candidateBlockName, StringComparison.OrdinalIgnoreCase))
                    return PinMismatch("blockName", blockName, candidateBlockName);
                if (blockRecordIndex != candidateRecordIndex)
                    return PinMismatch("blockRecordIndex", blockRecordIndex, candidateRecordIndex);
                if (blockPosition != candidatePosition)
                    return PinMismatch("blockPosition", blockPosition, candidatePosition);
                if (identity == null)
                    return PinMismatch("identity", "non-null", "null");
                if (sourceMesh == null)
                    return PinMismatch("sourceMesh", "non-null", "null");
                if (materials == null)
                    return PinMismatch("materials", "non-null", "null");
                if (identity.Climate != climate)
                    return PinMismatch("climate", climate, identity.Climate);
                if (identity.Season != season)
                    return PinMismatch("season", season, identity.Season);
                if (identity.WindowStyle != windowStyle)
                    return PinMismatch("windowStyle", windowStyle, identity.WindowStyle);
                if (activeColorSpace != colorSpace)
                    return PinMismatch("activeColorSpace", colorSpace, activeColorSpace);
                if (sourceMesh.vertexCount != sourceVertexCount)
                    return PinMismatch("sourceMesh.vertexCount", sourceVertexCount, sourceMesh.vertexCount);
                if (sourceMesh.subMeshCount != sourceSubmeshCount)
                    return PinMismatch("sourceMesh.subMeshCount", sourceSubmeshCount, sourceMesh.subMeshCount);
                if (sourceMesh.bounds.center != sourceBounds.center)
                    return PinMismatch("sourceMesh.bounds.center", FormatDiagnosticVector(sourceBounds.center),
                        FormatDiagnosticVector(sourceMesh.bounds.center));
                if (sourceMesh.bounds.size != sourceBounds.size)
                    return PinMismatch("sourceMesh.bounds.size", FormatDiagnosticVector(sourceBounds.size),
                        FormatDiagnosticVector(sourceMesh.bounds.size));
                if (textureKeys == null)
                    return PinMismatch("textureKeys", "non-null", "null");
                if (!SequenceEqual(sourceDefaultTextureKeys, textureKeys))
                {
                    int expectedLength = sourceDefaultTextureKeys == null ? -1 : sourceDefaultTextureKeys.Length;
                    int actualLength = textureKeys.Length;
                    int compareLength = Math.Min(expectedLength < 0 ? 0 : expectedLength, actualLength);
                    for (int i = 0; i < compareLength; i++)
                    {
                        if (sourceDefaultTextureKeys[i] != textureKeys[i])
                            return PinMismatch("textureKeys[" + i.ToString(CultureInfo.InvariantCulture) + "]",
                                sourceDefaultTextureKeys[i], textureKeys[i]);
                    }
                    return PinMismatch("textureKeys.length", expectedLength, actualLength);
                }
                if (materials.Count != sourceSubmeshCount)
                    return PinMismatch("materials.Count", sourceSubmeshCount, materials.Count);
                if (!ArrayLength(sourceMaterialNames, sourceSubmeshCount))
                    return PinMismatch("catalog.sourceMaterialNames.length", sourceSubmeshCount,
                        sourceMaterialNames == null ? "null" : sourceMaterialNames.Length.ToString(CultureInfo.InvariantCulture));
                if (!ArrayLength(sourceMaterialHasColor, sourceSubmeshCount))
                    return PinMismatch("catalog.sourceMaterialHasColor.length", sourceSubmeshCount,
                        sourceMaterialHasColor == null ? "null" : sourceMaterialHasColor.Length.ToString(CultureInfo.InvariantCulture));
                if (!ArrayLength(sourceMaterialColors, sourceSubmeshCount))
                    return PinMismatch("catalog.sourceMaterialColors.length", sourceSubmeshCount,
                        sourceMaterialColors == null ? "null" : sourceMaterialColors.Length.ToString(CultureInfo.InvariantCulture));
                if (!ArrayLength(sourceMaterialHasEmissionColor, sourceSubmeshCount))
                    return PinMismatch("catalog.sourceMaterialHasEmissionColor.length", sourceSubmeshCount,
                        sourceMaterialHasEmissionColor == null ? "null" : sourceMaterialHasEmissionColor.Length.ToString(CultureInfo.InvariantCulture));
                if (!ArrayLength(sourceMaterialEmissionColors, sourceSubmeshCount))
                    return PinMismatch("catalog.sourceMaterialEmissionColors.length", sourceSubmeshCount,
                        sourceMaterialEmissionColors == null ? "null" : sourceMaterialEmissionColors.Length.ToString(CultureInfo.InvariantCulture));
                if (!ArrayLength(sourceMaterialKeywordSignatures, sourceSubmeshCount))
                    return PinMismatch("catalog.sourceMaterialKeywordSignatures.length", sourceSubmeshCount,
                        sourceMaterialKeywordSignatures == null ? "null" : sourceMaterialKeywordSignatures.Length.ToString(CultureInfo.InvariantCulture));
                if (!ArrayLength(sourceSlotKinds, sourceSubmeshCount))
                    return PinMismatch("catalog.sourceSlotKinds.length", sourceSubmeshCount,
                        sourceSlotKinds == null ? "null" : sourceSlotKinds.Length.ToString(CultureInfo.InvariantCulture));

                for (int i = 0; i < materials.Count; i++)
                {
                    string slot = "materials[" + i.ToString(CultureInfo.InvariantCulture) + "]";
                    Material material = materials[i];
                    if (material == null)
                        return PinMismatch(slot, sourceMaterialNames[i], "null");
                    if (!string.Equals(material.name, sourceMaterialNames[i], StringComparison.Ordinal))
                        return PinMismatch(slot + ".name", sourceMaterialNames[i], material.name);
                    if (material.HasProperty("_Color") != sourceMaterialHasColor[i])
                        return PinMismatch(slot + ".HasProperty(_Color)", sourceMaterialHasColor[i], material.HasProperty("_Color"));
                    if (material.HasProperty("_EmissionColor") != sourceMaterialHasEmissionColor[i])
                        return PinMismatch(slot + ".HasProperty(_EmissionColor)", sourceMaterialHasEmissionColor[i], material.HasProperty("_EmissionColor"));
                    string actualKeywords = CanonicalKeywordSignature(material.shaderKeywords);
                    if (!string.Equals(actualKeywords, sourceMaterialKeywordSignatures[i], StringComparison.Ordinal))
                        return PinMismatch(slot + ".keywordSignature", sourceMaterialKeywordSignatures[i], actualKeywords);

                    Color actualColor = material.HasProperty("_Color") ? material.GetColor("_Color") : Color.white;
                    if (actualColor != sourceMaterialColors[i])
                        return PinMismatch(slot + ".color", FormatDiagnosticColor(sourceMaterialColors[i]),
                            FormatDiagnosticColor(actualColor));
                    Color actualEmission = material.HasProperty("_EmissionColor")
                        ? material.GetColor("_EmissionColor")
                        : Color.black;
                    if (actualEmission != sourceMaterialEmissionColors[i])
                        return PinMismatch(slot + ".emissionColor", FormatDiagnosticColor(sourceMaterialEmissionColors[i]),
                            FormatDiagnosticColor(actualEmission));
                }

                string actualFingerprint;
                string fingerprintError;
                if (!PortableRuntimeV2ExteriorFarLodMeshFingerprint.TryCompute(
                    sourceMesh, out actualFingerprint, out fingerprintError))
                    return PinMismatch("sourceMesh.fingerprint", sourceMeshFingerprint,
                        "unavailable:" + fingerprintError);
                if (!string.Equals(sourceMeshFingerprint, actualFingerprint, StringComparison.Ordinal))
                    return PinMismatch("sourceMesh.fingerprint", sourceMeshFingerprint, actualFingerprint) +
                        " channels={" + PortableRuntimeV2ExteriorFarLodMeshFingerprint.DescribeChannelDigests(sourceMesh) + "}";
                if (IsSubmissionOnlyFallback && !SubmissionOnlyGeometryMatchesSource(sourceMesh, farLodMesh))
                    return PinMismatch("submissionOnlyGeometry", "matches source", "does not match source");

                return "pin=unclassified; Matches returned false but diagnostic checks passed";
            }

            private static string PinMismatch(string field, object expected, object actual)
            {
                return "pin=" + field + " expected=" + ConvertDiagnosticValue(expected) +
                    " actual=" + ConvertDiagnosticValue(actual);
            }

            private static string ConvertDiagnosticValue(object value)
            {
                return value == null ? "null" : Convert.ToString(value, CultureInfo.InvariantCulture);
            }

            private static string FormatDiagnosticVector(Vector3 value)
            {
                return "(" + value.x.ToString("R", CultureInfo.InvariantCulture) + "," +
                    value.y.ToString("R", CultureInfo.InvariantCulture) + "," +
                    value.z.ToString("R", CultureInfo.InvariantCulture) + ")";
            }

            private static string FormatDiagnosticColor(Color value)
            {
                return "(" + value.r.ToString("R", CultureInfo.InvariantCulture) + "," +
                    value.g.ToString("R", CultureInfo.InvariantCulture) + "," +
                    value.b.ToString("R", CultureInfo.InvariantCulture) + "," +
                    value.a.ToString("R", CultureInfo.InvariantCulture) + ")";
            }
#endif

            public bool Validate(out string error)
            {
                error = null;
                bool submissionOnlyFallback = IsSubmissionOnlyFallback;
                if (string.IsNullOrWhiteSpace(blockName) || !blockName.EndsWith(".RMB", StringComparison.OrdinalIgnoreCase) ||
                    blockRecordIndex < 0 || blockPosition < 0 ||
                    string.IsNullOrWhiteSpace(sourceMeshFingerprint) || sourceMeshFingerprint.Length != 16 ||
                    sourceVertexCount <= 0 || sourceTriangleCount <= 0 || sourceSubmeshCount <= 0 ||
                    !ArrayLength(sourceDefaultTextureKeys, sourceSubmeshCount) ||
                    !ArrayLength(sourceMaterialNames, sourceSubmeshCount) ||
                    !ArrayLength(sourceMaterialHasColor, sourceSubmeshCount) ||
                    !ArrayLength(sourceMaterialColors, sourceSubmeshCount) ||
                    !ArrayLength(sourceMaterialHasEmissionColor, sourceSubmeshCount) ||
                    !ArrayLength(sourceMaterialEmissionColors, sourceSubmeshCount) ||
                    !ArrayLength(sourceMaterialKeywordSignatures, sourceSubmeshCount) ||
                    !ArrayLength(sourceSlotKinds, sourceSubmeshCount) ||
                    farLodMesh == null || !farLodMesh.isReadable ||
                    farLodVertexCount <= 0 || farLodTriangleCount <= 0 || farLodSubmeshCount != 1 ||
                    farLodVertexCount != farLodMesh.vertexCount || farLodMesh.subMeshCount != 1 ||
                    farLodTriangleCount > sourceTriangleCount ||
                    (farLodTriangleCount == sourceTriangleCount && !submissionOnlyFallback) ||
                    farLodTriangleCount != farLodMesh.triangles.Length / 3 ||
                    farLodMesh.bounds.center != farLodBounds.center || farLodMesh.bounds.size != farLodBounds.size ||
                    farLodBounds.center != sourceBounds.center || farLodBounds.size != sourceBounds.size ||
                    farLodMesh.colors32 == null || farLodMesh.colors32.Length != farLodMesh.vertexCount ||
                    string.IsNullOrWhiteSpace(farLodMeshGuid) || string.IsNullOrWhiteSpace(farLodMeshDependencyHash))
                {
                    error = "Partial FAR LOD entry has missing pins, invalid source metadata, or an unqualified output mesh.";
                    return false;
                }

                if (sourceSubmeshCount > 63)
                {
                    error = "Partial FAR source slot count exceeds the bounded failure-slot mask.";
                    return false;
                }

                bool hasPartialSlot = false;
                for (int slot = 0; slot < sourceSubmeshCount; slot++)
                {
                    PortableRuntimeV2ExteriorFarPartialSlotKind kind =
                        (PortableRuntimeV2ExteriorFarPartialSlotKind)sourceSlotKinds[slot];
                    if ((kind & ~(PortableRuntimeV2ExteriorFarPartialSlotKind.DynamicWindow |
                        PortableRuntimeV2ExteriorFarPartialSlotKind.Emissive)) != 0)
                    {
                        error = "Partial FAR slot mask contains an unsupported classification.";
                        return false;
                    }
                    int archive, record, frame;
                    MaterialReader.ReverseTextureKey(sourceDefaultTextureKeys[slot], out archive, out record, out frame);
                    int effectiveArchive = ClimateSwaps.ApplyClimate(archive, record, climate, season);
                    bool isWindow = ClimateSwaps.IsExteriorWindow(effectiveArchive, record);
                    Color emissionColor = sourceMaterialEmissionColors[slot];
                    bool isEmissive = sourceMaterialHasEmissionColor[slot] &&
                        Mathf.Max(emissionColor.r, emissionColor.g, emissionColor.b) > 0.0001f;
                    PortableRuntimeV2ExteriorFarPartialSlotKind expectedKind =
                        (isWindow ? PortableRuntimeV2ExteriorFarPartialSlotKind.DynamicWindow :
                            PortableRuntimeV2ExteriorFarPartialSlotKind.None) |
                        (isEmissive ? PortableRuntimeV2ExteriorFarPartialSlotKind.Emissive :
                            PortableRuntimeV2ExteriorFarPartialSlotKind.None);
                    if (kind != expectedKind)
                    {
                        error = "Partial FAR slot classification does not match its exact texture/emission identity.";
                        return false;
                    }
                    string keywordSignature = sourceMaterialKeywordSignatures[slot];
                    if (keywordSignature == null ||
                        (keywordSignature.Length != 0 && keywordSignature != "_EMISSION") ||
                        (keywordSignature.Length != 0 && kind == PortableRuntimeV2ExteriorFarPartialSlotKind.None))
                    {
                        error = "Partial FAR slot contains an unapproved material keyword or an unclassified keyword slot.";
                        return false;
                    }
                    hasPartialSlot |= kind != PortableRuntimeV2ExteriorFarPartialSlotKind.None;
                }
                if (!hasPartialSlot)
                {
                    error = "Partial FAR entry must isolate at least one window or emissive source slot.";
                    return false;
                }

                float maximumFarTriangleFraction = GetMaximumAllowedFarTriangleFraction(sourceSubmeshCount);
                int maximumFarTriangleCount = GetMaximumAllowedFarTriangleCount(sourceTriangleCount, sourceSubmeshCount);
                if (!submissionOnlyFallback && farLodTriangleCount > maximumFarTriangleCount)
                {
                    error = "Partial FAR entry exceeds its " +
                        (maximumFarTriangleFraction * 100f).ToString("F1", CultureInfo.InvariantCulture) +
                        "% source-triangle budget (" + maximumFarTriangleCount + " triangles) for " +
                        sourceSubmeshCount + " source submeshes.";
                    return false;
                }

                long triangles = 0;
                for (int submesh = 0; submesh < farLodMesh.subMeshCount; submesh++)
                {
                    if (farLodMesh.GetTopology(submesh) != MeshTopology.Triangles)
                    {
                        error = "Partial FAR output contains a non-triangle submesh.";
                        return false;
                    }
                    triangles += (long)farLodMesh.GetIndexCount(submesh) / 3L;
                }
                if (triangles != farLodTriangleCount)
                {
                    error = "Partial FAR triangle count does not match the pinned entry.";
                    return false;
                }

                Color32[] outputColors = farLodMesh.colors32;
                for (int i = 0; i < outputColors.Length; i++)
                {
                    if (outputColors[i].a != 255)
                    {
                        error = "Partial FAR output must use fully opaque, non-emissive vertex colors.";
                        return false;
                    }
                }

                return true;
            }
        }

        [SerializeField] private int schemaVersion = CurrentSchemaVersion;
        [SerializeField] private string catalogId = ExpectedCatalogId;
        [SerializeField] private Entry[] entries = Array.Empty<Entry>();
        [NonSerialized] private int runtimeValidationState;
        [NonSerialized] private string runtimeValidationError;
        [NonSerialized] private Dictionary<EntryKey, Entry> runtimeEntriesByKey;
        [NonSerialized] private Entry[] runtimeIndexedEntries;

        private struct EntryKey : IEquatable<EntryKey>
        {
            private readonly string blockName;
            private readonly int blockRecordIndex;
            private readonly long blockPosition;
            private readonly ClimateBases climate;
            private readonly ClimateSeason season;
            private readonly WindowStyle windowStyle;

            public EntryKey(Entry entry)
                : this(entry.BlockName, entry.BlockRecordIndex, entry.BlockPosition,
                    entry.Climate, entry.Season, entry.WindowStyle)
            {
            }

            public EntryKey(
                string blockName,
                int blockRecordIndex,
                long blockPosition,
                ClimateBases climate,
                ClimateSeason season,
                WindowStyle windowStyle)
            {
                this.blockName = blockName;
                this.blockRecordIndex = blockRecordIndex;
                this.blockPosition = blockPosition;
                this.climate = climate;
                this.season = season;
                this.windowStyle = windowStyle;
            }

            public bool Equals(EntryKey other)
            {
                return string.Equals(blockName, other.blockName, StringComparison.OrdinalIgnoreCase) &&
                    blockRecordIndex == other.blockRecordIndex && blockPosition == other.blockPosition &&
                    climate == other.climate && season == other.season && windowStyle == other.windowStyle;
            }

            public override bool Equals(object obj)
            {
                return obj is EntryKey && Equals((EntryKey)obj);
            }

            public override int GetHashCode()
            {
                unchecked
                {
                    int hash = StringComparer.OrdinalIgnoreCase.GetHashCode(blockName ?? string.Empty);
                    hash = (hash * 397) ^ blockRecordIndex;
                    hash = (hash * 397) ^ blockPosition.GetHashCode();
                    hash = (hash * 397) ^ (int)climate;
                    hash = (hash * 397) ^ (int)season;
                    hash = (hash * 397) ^ (int)windowStyle;
                    return hash;
                }
            }
        }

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
            runtimeEntriesByKey = null;
            runtimeIndexedEntries = null;
        }

        private void OnValidate()
        {
            runtimeValidationState = 0;
            runtimeValidationError = null;
            runtimeEntriesByKey = null;
            runtimeIndexedEntries = null;
        }

        public bool Validate(out string error)
        {
            runtimeEntriesByKey = null;
            runtimeIndexedEntries = null;
            error = null;
            if (schemaVersion != CurrentSchemaVersion || catalogId != ExpectedCatalogId ||
                entries == null || entries.Length < 1 || entries.Length > MaximumEntries)
            {
                error = "Partial FAR catalog schema, identity, or bounded entry count is invalid.";
                return false;
            }

            Dictionary<EntryKey, Entry> candidateLookup = new Dictionary<EntryKey, Entry>(entries.Length);
            for (int i = 0; i < entries.Length; i++)
            {
                Entry entry = entries[i];
                if (entry == null || !entry.Validate(out error))
                {
                    error = "Partial FAR entry " + i.ToString(CultureInfo.InvariantCulture) + ": " + error;
                    return false;
                }
                EntryKey key = new EntryKey(entry);
                if (candidateLookup.ContainsKey(key))
                {
                    error = "Partial FAR catalog contains a duplicate exact source-condition key.";
                    return false;
                }
                candidateLookup.Add(key, entry);
            }
            runtimeEntriesByKey = candidateLookup;
            runtimeIndexedEntries = entries;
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
            fallbackReason = "no exact partial FAR LOD catalog entry";
            if (runtimeValidationState == 0 || !ReferenceEquals(runtimeIndexedEntries, entries))
                runtimeValidationState = Validate(out runtimeValidationError) ? 1 : -1;
            if (runtimeValidationState != 1)
            {
                fallbackReason = "invalid partial FAR catalog: " + runtimeValidationError;
                return false;
            }

            if (identity == null)
                return false;
            if (runtimeEntriesByKey == null)
            {
                fallbackReason = "invalid partial FAR catalog: runtime exact-source index is unavailable";
                return false;
            }
            Entry entry;
            EntryKey key = new EntryKey(
                blockName, blockRecordIndex, blockPosition,
                identity.Climate, identity.Season, identity.WindowStyle);
            if (!runtimeEntriesByKey.TryGetValue(key, out entry))
                return false;
            if (!entry.Matches(blockName, blockRecordIndex, blockPosition, identity, sourceMesh,
                sourceMaterials, sourceTextureKeys, activeColorSpace))
            {
                fallbackReason = "partial FAR source mesh, condition, material, or color-space pin mismatch";
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_VISIBILITY_SNAPSHOT_ONLY_DIAGNOSTICS
                if (IsComplexFarFailureDiagnosticTarget(blockName))
                    fallbackReason = entry.DescribeFirstMismatch(
                        blockName, blockRecordIndex, blockPosition, identity, sourceMesh,
                        sourceMaterials, sourceTextureKeys, activeColorSpace);
#endif
                return false;
            }
            resolvedEntry = entry;
            fallbackReason = null;
            return true;
        }

#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_VISIBILITY_SNAPSHOT_ONLY_DIAGNOSTICS
        private static bool IsComplexFarFailureDiagnosticTarget(string blockName)
        {
            return string.Equals(blockName, "BOOKAL02.RMB", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(blockName, "ALCHAL03.RMB", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(blockName, "THIEAL00.RMB", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(blockName, "BANKAL02.RMB", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(blockName, "CUSTAA00.RMB", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(blockName, "PAWNAL00.RMB", StringComparison.OrdinalIgnoreCase);
        }
#endif

        private static bool ArrayLength<T>(T[] values, int count)
        {
            return values != null && values.Length == count;
        }

        private static T[] Clone<T>(T[] values)
        {
            return values == null ? null : (T[])values.Clone();
        }

        private static bool SequenceEqual(int[] a, int[] b)
        {
            if (a == null || b == null || a.Length != b.Length)
                return false;
            for (int i = 0; i < a.Length; i++)
                if (a[i] != b[i]) return false;
            return true;
        }

        internal static string CanonicalKeywordSignature(string[] keywords)
        {
            if (keywords == null || keywords.Length == 0)
                return string.Empty;
            string[] ordered = (string[])keywords.Clone();
            Array.Sort(ordered, StringComparer.Ordinal);
            return string.Join(";", ordered);
        }
    }
}
