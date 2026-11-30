using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    public enum PortableRuntimeV2ExteriorFarProxyMeshFailure : byte
    {
        None = 0,
        MissingSourceMesh = 1,
        SourceNotReadable = 2,
        InvalidLimits = 3,
        VertexLimitExceeded = 4,
        SubmeshLimitExceeded = 5,
        IndexLimitExceeded = 6,
        MissingPositions = 7,
        MissingNormals = 8,
        SubmeshColorCountMismatch = 9,
        UnsupportedBlendShapes = 10,
        UnsupportedVertexAttribute = 11,
        UnsupportedTopology = 12,
        InvalidBounds = 13,
        InvalidVertexData = 14,
        InvalidIndexData = 15,
        ConflictingSubmeshVertexColors = 16,
        EmptyTriangleData = 17,
        ProxyCreationFailed = 18,
        NonOpaqueSubmeshColor = 19,
    }

    /// <summary>
    /// Hard input bounds for building a single-submesh FAR exterior proxy.
    /// This bounds CPU arrays and generated mesh memory; caller policy may use
    /// a smaller budget, but cannot bypass the structural validations.
    /// </summary>
    [Serializable]
    public struct PortableRuntimeV2ExteriorFarProxyMeshLimits
    {
        public int MaxVertices;
        public int MaxSourceSubmeshes;
        public int MaxIndices;

        public PortableRuntimeV2ExteriorFarProxyMeshLimits(
            int maxVertices,
            int maxSourceSubmeshes,
            int maxIndices)
        {
            MaxVertices = maxVertices;
            MaxSourceSubmeshes = maxSourceSubmeshes;
            MaxIndices = maxIndices;
        }

        public bool IsValid
        {
            get
            {
                return MaxVertices > 0 && MaxSourceSubmeshes > 0 && MaxIndices > 0;
            }
        }

        public static PortableRuntimeV2ExteriorFarProxyMeshLimits Default
        {
            get
            {
                return new PortableRuntimeV2ExteriorFarProxyMeshLimits(
                    65535,
                    128,
                    196608);
            }
        }
    }

    /// <summary>
    /// Result of a bounded FAR proxy mesh build. A successful mesh is owned by
    /// the caller and must be destroyed when its proxy owner is retired.
    /// </summary>
    public sealed class PortableRuntimeV2ExteriorFarProxyMeshBuildResult
    {
        public bool Succeeded { get; internal set; }
        public Mesh Mesh { get; internal set; }
        public PortableRuntimeV2ExteriorFarProxyMeshFailure Failure { get; internal set; }
        public string FailureDetail { get; internal set; }
        public int SourceVertexCount { get; internal set; }
        public int ProxyVertexCount { get; internal set; }
        public int SourceSubmeshCount { get; internal set; }
        public int ProxySubmeshCount { get; internal set; }
        public int SourceIndexCount { get; internal set; }
        public int ProxyIndexCount { get; internal set; }
        public int SourceTriangleCount { get; internal set; }
        public int ProxyTriangleCount { get; internal set; }
        public long EstimatedProxyMeshBytes { get; internal set; }
        public Bounds PreservedBounds { get; internal set; }
    }

    /// <summary>
    /// Builds the geometry core for an exterior FAR representation. The proxy
    /// preserves the source vertex positions, normals, triangle order/winding,
    /// and exact bounds, while flattening every source submesh into one output
    /// submesh and assigning the caller's flat Color32 tint per source slot.
    ///
    /// The FAR vertex-color shader deliberately consumes only POSITION,
    /// NORMAL, and COLOR. Tangents and UV channels are accepted as stock static
    /// mesh inputs but omitted from the proxy to reduce its vertex footprint.
    /// This core does not classify materials or extract texture colors; callers
    /// must provide a conservative per-material color and reject materials
    /// whose appearance cannot be represented by one opaque tint.
    /// </summary>
    public static class PortableRuntimeV2ExteriorFarProxyMeshBuilder
    {
        private const int PositionBytes = 12;
        private const int NormalBytes = 12;
        private const int ColorBytes = 4;

        public static PortableRuntimeV2ExteriorFarProxyMeshBuildResult Build(
            Mesh sourceMesh,
            IList<Color32> sourceSubmeshColors)
        {
            return Build(
                sourceMesh,
                sourceSubmeshColors,
                PortableRuntimeV2ExteriorFarProxyMeshLimits.Default);
        }

        public static PortableRuntimeV2ExteriorFarProxyMeshBuildResult Build(
            Mesh sourceMesh,
            IList<Color32> sourceSubmeshColors,
            PortableRuntimeV2ExteriorFarProxyMeshLimits limits)
        {
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_FPS_BOTTLENECK_DIAGNOSTICS
            using (PortableRuntimeV2FpsBottleneckDiagnostics.Enter(PortableRuntimeV2FpsStage.BaseProxy))
            {
#endif

            PortableRuntimeV2ExteriorFarProxyMeshBuildResult result =
                new PortableRuntimeV2ExteriorFarProxyMeshBuildResult();

            if (sourceMesh == null)
                return Fail(result, PortableRuntimeV2ExteriorFarProxyMeshFailure.MissingSourceMesh,
                    "A readable source Mesh is required.");
            if (!sourceMesh.isReadable)
                return Fail(result, PortableRuntimeV2ExteriorFarProxyMeshFailure.SourceNotReadable,
                    "The source Mesh is not CPU-readable.");
            if (!limits.IsValid)
                return Fail(result, PortableRuntimeV2ExteriorFarProxyMeshFailure.InvalidLimits,
                    "All mesh limits must be positive.");

            int vertexCount = sourceMesh.vertexCount;
            int submeshCount = sourceMesh.subMeshCount;
            result.SourceVertexCount = vertexCount;
            result.SourceSubmeshCount = submeshCount;

            if (vertexCount <= 0 || !sourceMesh.HasVertexAttribute(VertexAttribute.Position))
                return Fail(result, PortableRuntimeV2ExteriorFarProxyMeshFailure.MissingPositions,
                    "The source Mesh must contain at least one positioned vertex.");
            if (vertexCount > limits.MaxVertices)
                return Fail(result, PortableRuntimeV2ExteriorFarProxyMeshFailure.VertexLimitExceeded,
                    "The source vertex count exceeds the configured FAR proxy cap.");
            if (submeshCount <= 0 || sourceSubmeshColors == null ||
                sourceSubmeshColors.Count != submeshCount)
            {
                return Fail(result, PortableRuntimeV2ExteriorFarProxyMeshFailure.SubmeshColorCountMismatch,
                    "Exactly one supplied Color32 is required for each source submesh.");
            }
            if (submeshCount > limits.MaxSourceSubmeshes)
                return Fail(result, PortableRuntimeV2ExteriorFarProxyMeshFailure.SubmeshLimitExceeded,
                    "The source submesh count exceeds the configured FAR proxy cap.");
            for (int i = 0; i < sourceSubmeshColors.Count; i++)
            {
                if (sourceSubmeshColors[i].a != 255)
                {
                    return Fail(result,
                        PortableRuntimeV2ExteriorFarProxyMeshFailure.NonOpaqueSubmeshColor,
                        "The FAR vertex-color proxy supports opaque per-submesh colors only.");
                }
            }
            if (!sourceMesh.HasVertexAttribute(VertexAttribute.Normal))
                return Fail(result, PortableRuntimeV2ExteriorFarProxyMeshFailure.MissingNormals,
                    "FAR vertex lighting requires source normals.");
            if (sourceMesh.blendShapeCount != 0)
                return Fail(result, PortableRuntimeV2ExteriorFarProxyMeshFailure.UnsupportedBlendShapes,
                    "Blend-shape meshes are outside the static exterior proxy contract.");

            string unsupportedAttribute;
            if (!HasOnlySupportedStaticInputAttributes(sourceMesh, out unsupportedAttribute))
            {
                return Fail(result, PortableRuntimeV2ExteriorFarProxyMeshFailure.UnsupportedVertexAttribute,
                    "Unsupported vertex attribute: " + unsupportedAttribute + ".");
            }

            Bounds bounds = sourceMesh.bounds;
            if (!IsFinite(bounds.center) || !IsFinite(bounds.size) ||
                bounds.size.x < 0f || bounds.size.y < 0f || bounds.size.z < 0f)
            {
                return Fail(result, PortableRuntimeV2ExteriorFarProxyMeshFailure.InvalidBounds,
                    "The source Mesh bounds are invalid.");
            }

            long indexCountLong = 0;
            for (int submeshIndex = 0; submeshIndex < submeshCount; submeshIndex++)
            {
                if (sourceMesh.GetTopology(submeshIndex) != MeshTopology.Triangles)
                {
                    return Fail(result, PortableRuntimeV2ExteriorFarProxyMeshFailure.UnsupportedTopology,
                        "All source submeshes must use triangle topology.");
                }

                indexCountLong += sourceMesh.GetIndexCount(submeshIndex);
                if (indexCountLong > limits.MaxIndices || indexCountLong > int.MaxValue)
                {
                    return Fail(result, PortableRuntimeV2ExteriorFarProxyMeshFailure.IndexLimitExceeded,
                        "The source index count exceeds the configured FAR proxy cap.");
                }
            }

            int indexCount = (int)indexCountLong;
            result.SourceIndexCount = indexCount;
            if (indexCount == 0)
                return Fail(result, PortableRuntimeV2ExteriorFarProxyMeshFailure.EmptyTriangleData,
                    "The source Mesh contains no triangles.");
            if ((indexCount % 3) != 0)
                return Fail(result, PortableRuntimeV2ExteriorFarProxyMeshFailure.InvalidIndexData,
                    "Triangle topology requires an index count divisible by three.");

            try
            {
                Vector3[] vertices = sourceMesh.vertices;
                Vector3[] normals = sourceMesh.normals;
                if (vertices == null || vertices.Length != vertexCount ||
                    normals == null || normals.Length != vertexCount)
                {
                    return Fail(result, PortableRuntimeV2ExteriorFarProxyMeshFailure.InvalidVertexData,
                        "Source position or normal data does not match the declared vertex count.");
                }

                for (int i = 0; i < vertexCount; i++)
                {
                    if (!IsFinite(vertices[i]) || !IsFinite(normals[i]))
                    {
                        return Fail(result, PortableRuntimeV2ExteriorFarProxyMeshFailure.InvalidVertexData,
                            "The source Mesh contains a non-finite position or normal.");
                    }
                }

                int[] combinedIndices = new int[indexCount];
                Color32[] vertexColors = new Color32[vertexCount];
                bool[] hasVertexColor = new bool[vertexCount];
                int writeIndex = 0;

                for (int submeshIndex = 0; submeshIndex < submeshCount; submeshIndex++)
                {
                    int[] sourceIndices = sourceMesh.GetTriangles(submeshIndex, true);
                    if (sourceIndices == null || sourceIndices.Length != sourceMesh.GetIndexCount(submeshIndex))
                    {
                        return Fail(result, PortableRuntimeV2ExteriorFarProxyMeshFailure.InvalidIndexData,
                            "A source submesh returned inconsistent triangle indices.");
                    }

                    Color32 submeshColor = sourceSubmeshColors[submeshIndex];
                    for (int indexIndex = 0; indexIndex < sourceIndices.Length; indexIndex++)
                    {
                        int vertexIndex = sourceIndices[indexIndex];
                        if (vertexIndex < 0 || vertexIndex >= vertexCount || writeIndex >= combinedIndices.Length)
                        {
                            return Fail(result, PortableRuntimeV2ExteriorFarProxyMeshFailure.InvalidIndexData,
                                "A source triangle references an invalid vertex index.");
                        }

                        combinedIndices[writeIndex++] = vertexIndex;
                        if (!hasVertexColor[vertexIndex])
                        {
                            vertexColors[vertexIndex] = submeshColor;
                            hasVertexColor[vertexIndex] = true;
                        }
                        else if (!vertexColors[vertexIndex].Equals(submeshColor))
                        {
                            return Fail(result,
                                PortableRuntimeV2ExteriorFarProxyMeshFailure.ConflictingSubmeshVertexColors,
                                "A vertex is shared by source submeshes with different FAR colors.");
                        }
                    }
                }

                // Unreferenced vertices do not contribute triangles. Keep their
                // positions for exact vertex-array preservation and assign the
                // neutral tint so they cannot invent a color edge if referenced
                // by a later caller-side edit.
                for (int i = 0; i < vertexCount; i++)
                {
                    if (!hasVertexColor[i])
                        vertexColors[i] = new Color32(255, 255, 255, 255);
                }

                Mesh proxy = null;
                try
                {
                    proxy = new Mesh();
                    proxy.name = "PortableRuntimeV2ExteriorFarProxy_" + sourceMesh.name;
                    proxy.indexFormat = sourceMesh.indexFormat;
                    proxy.vertices = vertices;
                    proxy.normals = normals;
                    proxy.colors32 = vertexColors;
                    proxy.subMeshCount = 1;
                    proxy.SetTriangles(combinedIndices, 0, false);
                    proxy.bounds = bounds;

                    result.Succeeded = true;
                    result.Mesh = proxy;
                    result.Failure = PortableRuntimeV2ExteriorFarProxyMeshFailure.None;
                    result.FailureDetail = string.Empty;
                    result.ProxyVertexCount = proxy.vertexCount;
                    result.ProxySubmeshCount = proxy.subMeshCount;
                    result.ProxyIndexCount = combinedIndices.Length;
                    result.ProxyTriangleCount = combinedIndices.Length / 3;
                    result.SourceTriangleCount = indexCount / 3;
                    result.EstimatedProxyMeshBytes = EstimateProxyBytes(
                        vertexCount,
                        indexCount,
                        proxy.indexFormat);
                    result.PreservedBounds = bounds;
                    return result;
                }
                catch (Exception exception)
                {
                    DestroyPartialMesh(proxy);
                    return Fail(result,
                        PortableRuntimeV2ExteriorFarProxyMeshFailure.ProxyCreationFailed,
                        exception.Message);
                }
            }
            catch (Exception exception)
            {
                return Fail(result,
                    PortableRuntimeV2ExteriorFarProxyMeshFailure.InvalidVertexData,
                    exception.Message);
            }
        
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_FPS_BOTTLENECK_DIAGNOSTICS
            }
#endif
}

        /// <summary>
        /// Builds one flat-color subset while duplicating vertices across source
        /// material slots. This lets an offline partial FAR candidate keep the
        /// ordinary building mesh and the window/emissive approximation in
        /// separate geometry groups without weakening the legacy builder's
        /// shared-vertex conflict check.
        /// </summary>
        public static PortableRuntimeV2ExteriorFarProxyMeshBuildResult BuildSlotSubset(
            Mesh sourceMesh,
            IList<Color32> sourceSubmeshColors,
            IList<bool> includedSlots,
            IList<bool> unlitSlots,
            PortableRuntimeV2ExteriorFarProxyMeshLimits limits)
        {
            PortableRuntimeV2ExteriorFarProxyMeshBuildResult failed =
                new PortableRuntimeV2ExteriorFarProxyMeshBuildResult();
            if (sourceMesh == null)
                return Fail(failed, PortableRuntimeV2ExteriorFarProxyMeshFailure.MissingSourceMesh,
                    "A readable source Mesh is required.");
            if (!sourceMesh.isReadable)
                return Fail(failed, PortableRuntimeV2ExteriorFarProxyMeshFailure.SourceNotReadable,
                    "The source Mesh is not CPU-readable.");
            if (!limits.IsValid)
                return Fail(failed, PortableRuntimeV2ExteriorFarProxyMeshFailure.InvalidLimits,
                    "All mesh limits must be positive.");

            int sourceSubmeshCount = sourceMesh.subMeshCount;
            int sourceVertexCount = sourceMesh.vertexCount;
            if (sourceVertexCount <= 0 || !sourceMesh.HasVertexAttribute(VertexAttribute.Position))
                return Fail(failed, PortableRuntimeV2ExteriorFarProxyMeshFailure.MissingPositions,
                    "The source Mesh must contain positioned vertices.");
            if (sourceVertexCount > limits.MaxVertices)
                return Fail(failed, PortableRuntimeV2ExteriorFarProxyMeshFailure.VertexLimitExceeded,
                    "The source vertex count exceeds the configured FAR proxy cap.");
            if (!sourceMesh.HasVertexAttribute(VertexAttribute.Normal))
                return Fail(failed, PortableRuntimeV2ExteriorFarProxyMeshFailure.MissingNormals,
                    "FAR vertex lighting requires source normals.");
            if (sourceMesh.blendShapeCount != 0)
                return Fail(failed, PortableRuntimeV2ExteriorFarProxyMeshFailure.UnsupportedBlendShapes,
                    "Blend-shape meshes are outside the static exterior proxy contract.");
            if (sourceSubmeshCount <= 0 || sourceSubmeshCount > limits.MaxSourceSubmeshes)
                return Fail(failed, PortableRuntimeV2ExteriorFarProxyMeshFailure.SubmeshLimitExceeded,
                    "The source submesh count exceeds the configured FAR proxy cap.");
            string unsupportedAttribute;
            if (!HasOnlySupportedStaticInputAttributes(sourceMesh, out unsupportedAttribute))
                return Fail(failed, PortableRuntimeV2ExteriorFarProxyMeshFailure.UnsupportedVertexAttribute,
                    "Unsupported vertex attribute: " + unsupportedAttribute + ".");
            Bounds sourceBounds = sourceMesh.bounds;
            if (!IsFinite(sourceBounds.center) || !IsFinite(sourceBounds.size) ||
                sourceBounds.size.x < 0f || sourceBounds.size.y < 0f || sourceBounds.size.z < 0f)
                return Fail(failed, PortableRuntimeV2ExteriorFarProxyMeshFailure.InvalidBounds,
                    "The source Mesh bounds are invalid.");

            if (sourceSubmeshColors == null || sourceSubmeshColors.Count != sourceSubmeshCount ||
                includedSlots == null || includedSlots.Count != sourceSubmeshCount ||
                unlitSlots == null || unlitSlots.Count != sourceSubmeshCount)
            {
                return Fail(failed, PortableRuntimeV2ExteriorFarProxyMeshFailure.SubmeshColorCountMismatch,
                    "Slot colors and masks must exactly match the source submesh count.");
            }

            Vector3[] sourceVertices = sourceMesh.vertices;
            Vector3[] sourceNormals = sourceMesh.normals;
            if (sourceVertices == null || sourceNormals == null || sourceNormals.Length != sourceVertices.Length)
            {
                return Fail(failed, PortableRuntimeV2ExteriorFarProxyMeshFailure.MissingNormals,
                    "The source Mesh must contain matching positions and normals.");
            }

            for (int i = 0; i < sourceVertexCount; i++)
            {
                if (!IsFinite(sourceVertices[i]) || !IsFinite(sourceNormals[i]))
                    return Fail(failed, PortableRuntimeV2ExteriorFarProxyMeshFailure.InvalidVertexData,
                        "The source Mesh contains a non-finite position or normal.");
            }

            long sourceIndexCount = 0;
            for (int slot = 0; slot < sourceSubmeshCount; slot++)
            {
                if (sourceMesh.GetTopology(slot) != MeshTopology.Triangles)
                    return Fail(failed, PortableRuntimeV2ExteriorFarProxyMeshFailure.UnsupportedTopology,
                        "All source submeshes must use triangle topology.");
                sourceIndexCount += sourceMesh.GetIndexCount(slot);
                if (sourceIndexCount > limits.MaxIndices || sourceIndexCount > int.MaxValue)
                    return Fail(failed, PortableRuntimeV2ExteriorFarProxyMeshFailure.IndexLimitExceeded,
                        "The source index count exceeds the configured FAR proxy cap.");
                if (!includedSlots[slot] && unlitSlots[slot])
                    return Fail(failed, PortableRuntimeV2ExteriorFarProxyMeshFailure.InvalidIndexData,
                        "An unlit marker cannot target an excluded source slot.");
            }
            if (sourceIndexCount == 0 || sourceIndexCount % 3 != 0)
                return Fail(failed, PortableRuntimeV2ExteriorFarProxyMeshFailure.EmptyTriangleData,
                    "The source Mesh must contain a non-empty triangle list.");

            List<Vector3> duplicatedVertices = new List<Vector3>(sourceMesh.triangles.Length);
            List<Vector3> duplicatedNormals = new List<Vector3>(sourceMesh.triangles.Length);
            List<int[]> submeshIndices = new List<int[]>(sourceSubmeshCount);
            List<Color32> includedColors = new List<Color32>(sourceSubmeshCount);
            List<bool> includedUnlitSlots = new List<bool>(sourceSubmeshCount);
            long indexCount = 0;
            for (int slot = 0; slot < sourceSubmeshCount; slot++)
            {
                if (!includedSlots[slot])
                    continue;
                Color32 color = sourceSubmeshColors[slot];
                if (color.a != 255)
                    return Fail(failed, PortableRuntimeV2ExteriorFarProxyMeshFailure.NonOpaqueSubmeshColor,
                        "Slot source colors must be opaque; emissive markers are applied after validation.");

                int[] indices = sourceMesh.GetTriangles(slot, true);
                if (indices == null || indices.Length == 0 || indices.Length % 3 != 0)
                    return Fail(failed, PortableRuntimeV2ExteriorFarProxyMeshFailure.EmptyTriangleData,
                        "Every included source slot must contain valid triangle data.");
                int firstVertex = duplicatedVertices.Count;
                for (int i = 0; i < indices.Length; i++)
                {
                    int sourceIndex = indices[i];
                    if (sourceIndex < 0 || sourceIndex >= sourceVertices.Length)
                        return Fail(failed, PortableRuntimeV2ExteriorFarProxyMeshFailure.InvalidIndexData,
                            "An included source triangle references an invalid vertex index.");
                    duplicatedVertices.Add(sourceVertices[sourceIndex]);
                    duplicatedNormals.Add(sourceNormals[sourceIndex]);
                }

                int[] localIndices = new int[indices.Length];
                for (int i = 0; i < localIndices.Length; i++)
                    localIndices[i] = firstVertex + i;
                submeshIndices.Add(localIndices);
                includedColors.Add(color);
                includedUnlitSlots.Add(unlitSlots[slot]);
                indexCount += indices.Length;
                if (indexCount > limits.MaxIndices || duplicatedVertices.Count > limits.MaxVertices ||
                    submeshIndices.Count > limits.MaxSourceSubmeshes)
                {
                    return Fail(failed, indexCount > limits.MaxIndices
                        ? PortableRuntimeV2ExteriorFarProxyMeshFailure.IndexLimitExceeded
                        : duplicatedVertices.Count > limits.MaxVertices
                            ? PortableRuntimeV2ExteriorFarProxyMeshFailure.VertexLimitExceeded
                            : PortableRuntimeV2ExteriorFarProxyMeshFailure.SubmeshLimitExceeded,
                        "The selected-slot geometry exceeds the bounded FAR proxy limits.");
                }
            }

            if (submeshIndices.Count == 0)
                return Fail(failed, PortableRuntimeV2ExteriorFarProxyMeshFailure.EmptyTriangleData,
                    "The selected FAR slot subset contains no triangles.");

            Mesh selectedMesh = null;
            Mesh resultMesh = null;
            try
            {
                selectedMesh = new Mesh();
                selectedMesh.name = "PortableRuntimeV2ExteriorFarSubsetSource_" + sourceMesh.name;
                selectedMesh.indexFormat = duplicatedVertices.Count > 65535
                    ? IndexFormat.UInt32
                    : IndexFormat.UInt16;
                selectedMesh.SetVertices(duplicatedVertices);
                selectedMesh.SetNormals(duplicatedNormals);
                selectedMesh.subMeshCount = submeshIndices.Count;
                for (int i = 0; i < submeshIndices.Count; i++)
                    selectedMesh.SetTriangles(submeshIndices[i], i, false);
                selectedMesh.bounds = sourceMesh.bounds;

                PortableRuntimeV2ExteriorFarProxyMeshBuildResult result =
                    Build(selectedMesh, includedColors, limits);
                if (!result.Succeeded || result.Mesh == null)
                    return result;
                resultMesh = result.Mesh;

                Color32[] colors = result.Mesh.colors32;
                int vertexOffset = 0;
                for (int i = 0; i < submeshIndices.Count; i++)
                {
                    int vertexCount = submeshIndices[i].Length;
                    if (includedUnlitSlots[i])
                    {
                        int end = vertexOffset + vertexCount;
                        for (int vertex = vertexOffset; vertex < end; vertex++)
                        {
                            Color32 color = colors[vertex];
                            color.a = 0;
                            colors[vertex] = color;
                        }
                    }
                    vertexOffset += vertexCount;
                }
                result.Mesh.colors32 = colors;
                resultMesh = null;
                return result;
            }
            catch (Exception exception)
            {
                if (resultMesh != null)
                    DestroyPartialMesh(resultMesh);
                return Fail(failed, PortableRuntimeV2ExteriorFarProxyMeshFailure.ProxyCreationFailed,
                    exception.Message);
            }
            finally
            {
                if (selectedMesh != null)
                    DestroyPartialMesh(selectedMesh);
            }
        }

        /// <summary>Combines two one-submesh FAR meshes into one draw submission.</summary>
        public static PortableRuntimeV2ExteriorFarProxyMeshBuildResult CombineSingleSubmeshMeshes(
            Mesh first,
            Mesh second,
            Bounds conservativeBounds,
            PortableRuntimeV2ExteriorFarProxyMeshLimits limits)
        {
            PortableRuntimeV2ExteriorFarProxyMeshBuildResult result =
                new PortableRuntimeV2ExteriorFarProxyMeshBuildResult();
            if (first == null || second == null || first.subMeshCount != 1 || second.subMeshCount != 1 ||
                !first.isReadable || !second.isReadable || !limits.IsValid)
                return Fail(result, PortableRuntimeV2ExteriorFarProxyMeshFailure.InvalidIndexData,
                    "Combining FAR subsets requires two readable, one-submesh meshes.");

            if (!IsFinite(conservativeBounds.center) || !IsFinite(conservativeBounds.size) ||
                conservativeBounds.size.x < 0f || conservativeBounds.size.y < 0f ||
                conservativeBounds.size.z < 0f ||
                !conservativeBounds.Contains(first.bounds.min) || !conservativeBounds.Contains(first.bounds.max) ||
                !conservativeBounds.Contains(second.bounds.min) || !conservativeBounds.Contains(second.bounds.max))
                return Fail(result, PortableRuntimeV2ExteriorFarProxyMeshFailure.InvalidBounds,
                    "The combined conservative bounds must contain both source subset bounds.");

            Mesh combined = null;
            try
            {
                Vector3[] firstVertices = first.vertices;
                Vector3[] secondVertices = second.vertices;
                Vector3[] firstNormals = first.normals;
                Vector3[] secondNormals = second.normals;
                Color32[] firstColors = first.colors32;
                Color32[] secondColors = second.colors32;
                int[] firstIndices = first.GetTriangles(0, true);
                int[] secondIndices = second.GetTriangles(0, true);
                if (firstVertices == null || secondVertices == null ||
                    firstNormals == null || secondNormals == null ||
                    firstColors == null || secondColors == null ||
                    firstNormals.Length != firstVertices.Length || secondNormals.Length != secondVertices.Length ||
                    firstColors.Length != firstVertices.Length || secondColors.Length != secondVertices.Length ||
                    firstIndices == null || secondIndices == null || firstIndices.Length == 0 ||
                    secondIndices.Length == 0 || firstIndices.Length % 3 != 0 || secondIndices.Length % 3 != 0)
                    return Fail(result, PortableRuntimeV2ExteriorFarProxyMeshFailure.InvalidVertexData,
                        "A FAR subset has incomplete vertex or triangle data.");

                int vertexCount = firstVertices.Length + secondVertices.Length;
                int indexCount = firstIndices.Length + secondIndices.Length;
                if (vertexCount > limits.MaxVertices || indexCount > limits.MaxIndices)
                    return Fail(result, vertexCount > limits.MaxVertices
                        ? PortableRuntimeV2ExteriorFarProxyMeshFailure.VertexLimitExceeded
                        : PortableRuntimeV2ExteriorFarProxyMeshFailure.IndexLimitExceeded,
                        "Combined FAR subsets exceed the bounded proxy limits.");

                Vector3[] vertices = new Vector3[vertexCount];
                Vector3[] normals = new Vector3[vertexCount];
                Color32[] colors = new Color32[vertexCount];
                Array.Copy(firstVertices, 0, vertices, 0, firstVertices.Length);
                Array.Copy(secondVertices, 0, vertices, firstVertices.Length, secondVertices.Length);
                Array.Copy(firstNormals, 0, normals, 0, firstNormals.Length);
                Array.Copy(secondNormals, 0, normals, firstNormals.Length, secondNormals.Length);
                Array.Copy(firstColors, 0, colors, 0, firstColors.Length);
                Array.Copy(secondColors, 0, colors, firstColors.Length, secondColors.Length);

                int[] indices = new int[indexCount];
                Array.Copy(firstIndices, 0, indices, 0, firstIndices.Length);
                for (int i = 0; i < firstIndices.Length; i++)
                    if (firstIndices[i] < 0 || firstIndices[i] >= firstVertices.Length)
                        return Fail(result, PortableRuntimeV2ExteriorFarProxyMeshFailure.InvalidIndexData,
                            "The first FAR subset contains an invalid triangle index.");
                for (int i = 0; i < secondIndices.Length; i++)
                {
                    if (secondIndices[i] < 0 || secondIndices[i] >= secondVertices.Length)
                        return Fail(result, PortableRuntimeV2ExteriorFarProxyMeshFailure.InvalidIndexData,
                            "The second FAR subset contains an invalid triangle index.");
                    indices[firstIndices.Length + i] = secondIndices[i] + firstVertices.Length;
                }

                combined = new Mesh();
                combined.name = "PortableRuntimeV2ExteriorFarProxy_PartialCombined";
                combined.indexFormat = vertexCount > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
                combined.SetVertices(vertices);
                combined.SetNormals(normals);
                combined.SetColors(colors);
                combined.subMeshCount = 1;
                combined.SetTriangles(indices, 0, false);
                combined.bounds = conservativeBounds;

                result.Succeeded = true;
                result.Mesh = combined;
                result.Failure = PortableRuntimeV2ExteriorFarProxyMeshFailure.None;
                result.FailureDetail = string.Empty;
                result.SourceVertexCount = firstVertices.Length + secondVertices.Length;
                result.ProxyVertexCount = combined.vertexCount;
                result.SourceSubmeshCount = 2;
                result.ProxySubmeshCount = 1;
                result.SourceIndexCount = indexCount;
                result.ProxyIndexCount = indexCount;
                result.SourceTriangleCount = indexCount / 3;
                result.ProxyTriangleCount = indexCount / 3;
                result.EstimatedProxyMeshBytes = EstimateProxyBytes(
                    vertexCount, indexCount, combined.indexFormat);
                result.PreservedBounds = conservativeBounds;
                return result;
            }
            catch (Exception exception)
            {
                if (combined != null)
                    DestroyPartialMesh(combined);
                return Fail(result, PortableRuntimeV2ExteriorFarProxyMeshFailure.ProxyCreationFailed,
                    exception.Message);
            }
        }

        private static bool HasOnlySupportedStaticInputAttributes(
            Mesh sourceMesh,
            out string unsupportedAttribute)
        {
            unsupportedAttribute = null;
            VertexAttributeDescriptor[] attributes = sourceMesh.GetVertexAttributes();
            for (int i = 0; i < attributes.Length; i++)
            {
                VertexAttribute attribute = attributes[i].attribute;
                if (attribute == VertexAttribute.Position ||
                    attribute == VertexAttribute.Normal ||
                    attribute == VertexAttribute.Tangent ||
                    attribute == VertexAttribute.TexCoord0 ||
                    attribute == VertexAttribute.TexCoord1 ||
                    attribute == VertexAttribute.TexCoord2 ||
                    attribute == VertexAttribute.TexCoord3 ||
                    attribute == VertexAttribute.TexCoord4 ||
                    attribute == VertexAttribute.TexCoord5 ||
                    attribute == VertexAttribute.TexCoord6 ||
                    attribute == VertexAttribute.TexCoord7)
                {
                    continue;
                }

                // Existing vertex colors cannot be silently replaced by the
                // caller's per-material FAR tints; skinning and other formats
                // are likewise outside the static CombinedModels contract.
                unsupportedAttribute = attribute.ToString();
                return false;
            }

            return true;
        }

        private static long EstimateProxyBytes(int vertexCount, int indexCount, IndexFormat indexFormat)
        {
            int indexBytes = indexFormat == IndexFormat.UInt32 ? 4 : 2;
            return (long)vertexCount * (PositionBytes + NormalBytes + ColorBytes) +
                (long)indexCount * indexBytes;
        }

        private static PortableRuntimeV2ExteriorFarProxyMeshBuildResult Fail(
            PortableRuntimeV2ExteriorFarProxyMeshBuildResult result,
            PortableRuntimeV2ExteriorFarProxyMeshFailure failure,
            string detail)
        {
            result.Succeeded = false;
            result.Mesh = null;
            result.Failure = failure;
            result.FailureDetail = detail ?? string.Empty;
            return result;
        }

        private static void DestroyPartialMesh(Mesh mesh)
        {
            if (mesh == null)
                return;

            if (Application.isPlaying)
                UnityEngine.Object.Destroy(mesh);
            else
                UnityEngine.Object.DestroyImmediate(mesh);
        }

        private static bool IsFinite(Vector3 value)
        {
            return IsFinite(value.x) && IsFinite(value.y) && IsFinite(value.z);
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }
    }
}
