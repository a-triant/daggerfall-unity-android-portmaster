using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using UnityEngine;
using UnityEngine.Rendering;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    /// <summary>
    /// Partial ownership is deliberately separate from the Full30 state
    /// machine. PartialV2 means that the candidate renderer and the
    /// legacy-only render fallback are both visible while the original stock
    /// coarse renderer is suppressed.
    /// </summary>
    public enum PortableRuntimeV2ExteriorPartialAuthorityState : byte
    {
        Legacy = 0,
        Prepared = 1,
        PartialV2 = 2,
    }

    public static class PortableRuntimeV2ExteriorPartialContract
    {
        public const int ExpectedRmbCount = PortableRuntimeV2ExteriorH1Contract.PartialRmbCount;
        public const int ExpectedCandidateBucketCount = 870;
        public const int ExpectedCandidateUnitCount = 3758;
        public const long ExpectedCandidateTriangleCount = 48272L;
        public const int ExpectedLegacySlotCount = 153;
        public const string LegacyCollisionAuthority = "Legacy";
        public const string LegacySemanticAuthority = "Legacy";
    }

    /// <summary>
    /// One exact stock CombinedModels submesh/material slot. The index
    /// sequence is copied from the original shared Mesh and is never used to
    /// mutate that Mesh.
    /// </summary>
    public sealed class PortableRuntimeV2ExteriorPartialStockSlot
    {
        private readonly int[] indexSequence;

        public int SlotIndex { get; private set; }
        public int StockMaterialKey { get; private set; }
        public string EffectiveMaterialIdentity { get; private set; }
        public Material StockMaterial { get; private set; }
        public MeshTopology Topology { get; private set; }
        public int BaseVertex { get; private set; }
        public bool IsCandidate { get; private set; }
        public int TriangleCount
        {
            get { return indexSequence.Length / 3; }
        }

        public IReadOnlyList<int> IndexSequence
        {
            get { return new ReadOnlyCollection<int>(indexSequence); }
        }

        public PortableRuntimeV2ExteriorPartialStockSlot(
            int slotIndex,
            int stockMaterialKey,
            string effectiveMaterialIdentity,
            Material stockMaterial,
            MeshTopology topology,
            int baseVertex,
            bool isCandidate,
            IList<int> indices)
        {
            SlotIndex = slotIndex;
            StockMaterialKey = stockMaterialKey;
            EffectiveMaterialIdentity = effectiveMaterialIdentity ?? string.Empty;
            StockMaterial = stockMaterial;
            Topology = topology;
            BaseVertex = baseVertex;
            IsCandidate = isCandidate;
            indexSequence = indices == null ? new int[0] : new List<int>(indices).ToArray();
        }
    }

    /// <summary>
    /// Immutable stopped/live boundary record for one Partial RMB. It retains
    /// references to stock objects but owns none of them.
    /// </summary>
    public sealed class PortableRuntimeV2ExteriorPartialStockBoundary
    {
        private readonly ReadOnlyCollection<PortableRuntimeV2ExteriorPartialStockSlot> slots;
        private readonly ReadOnlyCollection<int> candidateSlots;
        private readonly ReadOnlyCollection<int> legacySlots;
        private readonly Material[] stockMaterials;
        private readonly int[] defaultTextureKeys;
        private readonly string[] effectiveMaterialIdentities;

        public string RmbIdentity { get; private set; }
        public string BlockName { get; private set; }
        public int LayoutX { get; private set; }
        public int LayoutY { get; private set; }
        public Transform NaturalPlacementOwner { get; private set; }
        public MeshFilter StockFilter { get; private set; }
        public MeshRenderer StockRenderer { get; private set; }
        public MeshCollider StockCollider { get; private set; }
        public Mesh OriginalMesh { get; private set; }
        public Matrix4x4 StockLocalToLocation { get; private set; }
        public PortableRuntimeV2ExteriorVisualContentToken Token { get; private set; }
        public PortableRuntimeV2ExteriorSeason EffectiveSeason
        {
            get { return Token.EffectiveSeason; }
        }
        public PortableRuntimeV2ExteriorRendererPresentationState RendererState { get; private set; }

        public IReadOnlyList<PortableRuntimeV2ExteriorPartialStockSlot> Slots
        {
            get { return slots; }
        }

        public IReadOnlyList<int> CandidateSlotIndices
        {
            get { return candidateSlots; }
        }

        public IReadOnlyList<int> LegacySlotIndices
        {
            get { return legacySlots; }
        }

        public Material[] StockMaterials
        {
            get { return (Material[])stockMaterials.Clone(); }
        }

        public int[] DefaultTextureKeys
        {
            get { return (int[])defaultTextureKeys.Clone(); }
        }

        public string[] EffectiveMaterialIdentities
        {
            get { return (string[])effectiveMaterialIdentities.Clone(); }
        }

        public int CandidateSlotCount
        {
            get { return candidateSlots.Count; }
        }

        public int LegacySlotCount
        {
            get { return legacySlots.Count; }
        }

        public int CandidateTriangleCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < slots.Count; i++)
                    if (slots[i].IsCandidate)
                        count += slots[i].TriangleCount;
                return count;
            }
        }

        public int LegacyTriangleCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < slots.Count; i++)
                    if (!slots[i].IsCandidate)
                        count += slots[i].TriangleCount;
                return count;
            }
        }

        public bool IsValid
        {
            get
            {
                if (string.IsNullOrEmpty(RmbIdentity) || string.IsNullOrEmpty(BlockName) ||
                    LayoutX < 0 || LayoutY < 0 || NaturalPlacementOwner == null ||
                    StockFilter == null || StockRenderer == null || OriginalMesh == null ||
                    StockFilter.sharedMesh != OriginalMesh || !StockRenderer.enabled ||
                    !StockRenderer.transform.IsChildOf(NaturalPlacementOwner) ||
                    StockRenderer.transform == NaturalPlacementOwner ||
                    !PortableRuntimeV2Bounds.IsFinite(StockLocalToLocation) ||
                    !Token.IsValid || !RendererState.IsValid ||
                    !RendererState.Matches(StockRenderer) ||
                    slots == null || slots.Count != OriginalMesh.subMeshCount ||
                    stockMaterials.Length != OriginalMesh.subMeshCount ||
                    defaultTextureKeys.Length != OriginalMesh.subMeshCount ||
                    effectiveMaterialIdentities.Length != OriginalMesh.subMeshCount ||
                    StockCollider != null && StockCollider.sharedMesh != OriginalMesh)
                    return false;

                Material[] rendererMaterials = StockRenderer.sharedMaterials;
                if (rendererMaterials == null || rendererMaterials.Length != stockMaterials.Length)
                    return false;
                for (int materialIndex = 0; materialIndex < rendererMaterials.Length; materialIndex++)
                    if (rendererMaterials[materialIndex] != stockMaterials[materialIndex])
                        return false;

                HashSet<int> keys = new HashSet<int>();
                HashSet<int> slotIndices = new HashSet<int>();
                int candidateCount = 0;
                int legacyCount = 0;
                for (int i = 0; i < slots.Count; i++)
                {
                    PortableRuntimeV2ExteriorPartialStockSlot slot = slots[i];
                    if (slot == null || slot.SlotIndex != i || slot.StockMaterial == null ||
                        string.IsNullOrEmpty(slot.EffectiveMaterialIdentity) ||
                        !slotIndices.Add(slot.SlotIndex) ||
                        !keys.Add(slot.StockMaterialKey) ||
                        slot.IndexSequence == null || slot.IndexSequence.Count == 0 ||
                        slot.IndexSequence.Count % 3 != 0 ||
                        OriginalMesh.GetIndexCount(i) != slot.IndexSequence.Count ||
                        OriginalMesh.GetTopology(i) != slot.Topology ||
                        checked((int)OriginalMesh.GetBaseVertex(i)) != slot.BaseVertex ||
                        stockMaterials[i] != slot.StockMaterial ||
                        effectiveMaterialIdentities[i] != slot.EffectiveMaterialIdentity)
                        return false;
                    if (slot.IsCandidate)
                        candidateCount++;
                    else
                        legacyCount++;
                }

                return candidateCount == candidateSlots.Count &&
                    legacyCount == legacySlots.Count &&
                    candidateCount > 0 && legacyCount > 0 &&
                    candidateCount + legacyCount == OriginalMesh.subMeshCount &&
                    CandidateTriangleCount > 0 && LegacyTriangleCount > 0;
            }
        }

        public PortableRuntimeV2ExteriorPartialStockBoundary(
            string rmbIdentity,
            string blockName,
            int layoutX,
            int layoutY,
            Transform naturalPlacementOwner,
            MeshFilter stockFilter,
            MeshRenderer stockRenderer,
            MeshCollider stockCollider,
            Mesh originalMesh,
            Material[] stockMaterials,
            int[] defaultTextureKeys,
            string[] effectiveMaterialIdentities,
            Matrix4x4 stockLocalToLocation,
            PortableRuntimeV2ExteriorVisualContentToken token,
            PortableRuntimeV2ExteriorRendererPresentationState rendererState,
            IList<PortableRuntimeV2ExteriorPartialStockSlot> sourceSlots)
        {
            RmbIdentity = rmbIdentity;
            BlockName = blockName;
            LayoutX = layoutX;
            LayoutY = layoutY;
            NaturalPlacementOwner = naturalPlacementOwner;
            StockFilter = stockFilter;
            StockRenderer = stockRenderer;
            StockCollider = stockCollider;
            OriginalMesh = originalMesh;
            this.stockMaterials = stockMaterials == null ? new Material[0] : (Material[])stockMaterials.Clone();
            this.defaultTextureKeys = defaultTextureKeys == null ? new int[0] : (int[])defaultTextureKeys.Clone();
            this.effectiveMaterialIdentities = effectiveMaterialIdentities == null
                ? new string[0]
                : (string[])effectiveMaterialIdentities.Clone();
            StockLocalToLocation = stockLocalToLocation;
            Token = token;
            RendererState = rendererState;

            List<PortableRuntimeV2ExteriorPartialStockSlot> slotCopy =
                sourceSlots == null
                    ? new List<PortableRuntimeV2ExteriorPartialStockSlot>()
                    : new List<PortableRuntimeV2ExteriorPartialStockSlot>(sourceSlots);
            slots = new ReadOnlyCollection<PortableRuntimeV2ExteriorPartialStockSlot>(slotCopy);

            List<int> candidates = new List<int>();
            List<int> legacy = new List<int>();
            for (int i = 0; i < slotCopy.Count; i++)
            {
                if (slotCopy[i] != null && slotCopy[i].IsCandidate)
                    candidates.Add(i);
                else
                    legacy.Add(i);
            }
            candidateSlots = new ReadOnlyCollection<int>(candidates);
            legacySlots = new ReadOnlyCollection<int>(legacy);
        }
    }

    /// <summary>
    /// V2-owned render-only fallback Mesh. It borrows the exact stock material
    /// references and never owns or destroys those Materials or the source
    /// CombinedModels Mesh.
    /// </summary>
    public sealed class PortableRuntimeV2ExteriorPartialLegacyFallback : IDisposable
    {
        private bool disposed;

        public Mesh SourceMesh { get; private set; }
        public Mesh FallbackMesh { get; private set; }
        public Material[] BorrowedMaterials { get; private set; }
        public int[] SourceSlotIndices { get; private set; }
        public long AccountedBytes { get; private set; }
        public bool IsDisposed
        {
            get { return disposed; }
        }

        public bool IsValid
        {
            get
            {
                return !disposed && SourceMesh != null && FallbackMesh != null &&
                    BorrowedMaterials != null && BorrowedMaterials.Length == SourceSlotIndices.Length &&
                    SourceSlotIndices.Length > 0 && FallbackMesh.subMeshCount == SourceSlotIndices.Length &&
                    FallbackMesh.indexFormat == SourceMesh.indexFormat && AccountedBytes > 0;
            }
        }

        private PortableRuntimeV2ExteriorPartialLegacyFallback()
        {
        }

        public static bool TryBuild(
            PortableRuntimeV2ExteriorPartialStockBoundary boundary,
            out PortableRuntimeV2ExteriorPartialLegacyFallback fallback,
            out string error)
        {
            fallback = null;
            error = null;
            if (boundary == null || !boundary.IsValid)
                return Fail("The Partial fallback requires a valid stock boundary.", out error);
            if (boundary.LegacySlotIndices == null || boundary.LegacySlotIndices.Count == 0)
                return Fail("The Partial fallback requires at least one legacy-only stock slot.", out error);

            Mesh source = boundary.OriginalMesh;
            Mesh mesh = null;
            try
            {
                mesh = new Mesh
                {
                    name = "PortableRuntimeV2.R6B.LegacyFallback." + boundary.RmbIdentity,
                    hideFlags = HideFlags.HideAndDontSave,
                    indexFormat = source.indexFormat,
                    subMeshCount = boundary.LegacySlotIndices.Count,
                };

                long vertexBytes;
                if (!CopyVertexStreams(source, mesh, out vertexBytes, out error))
                    throw new InvalidOperationException(error);

                Material[] stockMaterials = boundary.StockMaterials;
                int[] sourceSlots = new int[boundary.LegacySlotIndices.Count];
                long indexBytes = 0L;
                for (int i = 0; i < sourceSlots.Length; i++)
                {
                    int sourceSlot = boundary.LegacySlotIndices[i];
                    if (sourceSlot < 0 || sourceSlot >= source.subMeshCount ||
                        sourceSlot >= stockMaterials.Length || stockMaterials[sourceSlot] == null)
                        throw new InvalidOperationException("The Partial fallback selected an invalid stock slot.");

                    int[] indices = source.GetIndices(sourceSlot);
                    MeshTopology topology = source.GetTopology(sourceSlot);
                    int baseVertex = checked((int)source.GetBaseVertex(sourceSlot));
                    mesh.SetIndices(indices, topology, i, false, baseVertex);
                    sourceSlots[i] = sourceSlot;
                    indexBytes = checked(indexBytes + (long)indices.Length *
                        (source.indexFormat == IndexFormat.UInt32 ? 4L : 2L));
                }
                mesh.bounds = source.bounds;

                fallback = new PortableRuntimeV2ExteriorPartialLegacyFallback
                {
                    SourceMesh = source,
                    FallbackMesh = mesh,
                    BorrowedMaterials = new Material[sourceSlots.Length],
                    SourceSlotIndices = sourceSlots,
                    AccountedBytes = checked(vertexBytes + indexBytes),
                };
                for (int i = 0; i < sourceSlots.Length; i++)
                    fallback.BorrowedMaterials[i] = stockMaterials[sourceSlots[i]];
                if (!fallback.IsValid)
                    throw new InvalidOperationException("The Partial fallback did not satisfy its mesh ownership contract.");
                return true;
            }
            catch (Exception exception)
            {
                if (mesh != null)
                    DestroyMesh(mesh);
                fallback = null;
                if (string.IsNullOrEmpty(error))
                    error = exception.GetType().Name + ": " + exception.Message;
                else
                    error = exception.GetType().Name + ": " + error;
                return false;
            }
        }

        public void Dispose()
        {
            if (disposed)
                return;
            disposed = true;
            Mesh mesh = FallbackMesh;
            FallbackMesh = null;
            BorrowedMaterials = null;
            SourceSlotIndices = new int[0];
            if (mesh != null)
                DestroyMesh(mesh);
            SourceMesh = null;
        }

        private static bool CopyVertexStreams(
            Mesh source,
            Mesh destination,
            out long vertexBytes,
            out string error)
        {
            vertexBytes = 0L;
            error = null;
            if (source == null || destination == null)
                return Fail("The fallback mesh stream copy received a null Mesh.", out error);

            VertexAttributeDescriptor[] attributes = source.GetVertexAttributes();
            for (int i = 0; i < attributes.Length; i++)
            {
                VertexAttribute attribute = attributes[i].attribute;
                bool supported = attribute == VertexAttribute.Position ||
                    attribute == VertexAttribute.Normal ||
                    attribute == VertexAttribute.Tangent ||
                    attribute == VertexAttribute.Color ||
                    attribute == VertexAttribute.TexCoord0 ||
                    attribute == VertexAttribute.TexCoord1 ||
                    attribute == VertexAttribute.TexCoord2 ||
                    attribute == VertexAttribute.TexCoord3 ||
                    attribute == VertexAttribute.TexCoord4 ||
                    attribute == VertexAttribute.TexCoord5 ||
                    attribute == VertexAttribute.TexCoord6 ||
                    attribute == VertexAttribute.TexCoord7 ||
                    attribute == VertexAttribute.BlendWeight ||
                    attribute == VertexAttribute.BlendIndices;
                if (!supported)
                    return Fail("The stock CombinedModels Mesh contains an unsupported vertex attribute: " + attribute, out error);
            }

            List<Vector3> vertices = new List<Vector3>();
            source.GetVertices(vertices);
            if (vertices.Count != source.vertexCount || vertices.Count == 0)
                return Fail("The stock CombinedModels Mesh has an invalid vertex stream.", out error);
            destination.SetVertices(vertices);
            vertexBytes = checked(vertexBytes + (long)vertices.Count * 12L);

            List<Vector3> normals = new List<Vector3>();
            source.GetNormals(normals);
            if (normals.Count > 0)
            {
                if (normals.Count != vertices.Count)
                    return Fail("The stock normal stream is not vertex-complete.", out error);
                destination.SetNormals(normals);
                vertexBytes = checked(vertexBytes + (long)normals.Count * 12L);
            }

            List<Vector4> tangents = new List<Vector4>();
            source.GetTangents(tangents);
            if (tangents.Count > 0)
            {
                if (tangents.Count != vertices.Count)
                    return Fail("The stock tangent stream is not vertex-complete.", out error);
                destination.SetTangents(tangents);
                vertexBytes = checked(vertexBytes + (long)tangents.Count * 16L);
            }

            List<Color32> colors = new List<Color32>();
            source.GetColors(colors);
            if (colors.Count > 0)
            {
                if (colors.Count != vertices.Count)
                    return Fail("The stock color stream is not vertex-complete.", out error);
                destination.SetColors(colors);
                vertexBytes = checked(vertexBytes + (long)colors.Count * 4L);
            }

            for (int channel = 0; channel < 8; channel++)
            {
                List<Vector4> uvs = new List<Vector4>();
                source.GetUVs(channel, uvs);
                if (uvs.Count == 0)
                    continue;
                if (uvs.Count != vertices.Count)
                    return Fail("The stock UV" + channel + " stream is not vertex-complete.", out error);
                destination.SetUVs(channel, uvs);
                vertexBytes = checked(vertexBytes + (long)uvs.Count * 16L);
            }

            if (source.HasVertexAttribute(VertexAttribute.BlendWeight) ||
                source.HasVertexAttribute(VertexAttribute.BlendIndices))
            {
                if (source.boneWeights == null || source.boneWeights.Length != vertices.Count)
                    return Fail("The stock blend stream is not vertex-complete.", out error);
                destination.boneWeights = source.boneWeights;
                destination.bindposes = source.bindposes;
                vertexBytes = checked(vertexBytes + (long)vertices.Count * 32L);
            }
            return true;
        }

        private static void DestroyMesh(Mesh mesh)
        {
            if (mesh == null)
                return;
            if (Application.isPlaying)
                UnityEngine.Object.Destroy(mesh);
            else
                UnityEngine.Object.DestroyImmediate(mesh);
        }

        private static bool Fail(string message, out string error)
        {
            error = message;
            return false;
        }
    }

    public sealed class PortableRuntimeV2ExteriorPartialCandidateBinding
    {
        public int SubmeshIndex { get; private set; }
        public string BindingStableIdentity { get; private set; }
        public PortableRuntimeV2H1BindingRepresentation Representation { get; private set; }
        public string TextureStableIdentity { get; private set; }
        public string SourceMaterialIdentity { get; private set; }
        public int IndexCount { get; private set; }
        public int SourceTriangleCount { get; private set; }
        public Material Material { get; private set; }
        public PortableRuntimeV2ExteriorOpaqueMaterialIdentity MaterialIdentity { get; private set; }

        public bool IsValid
        {
            get
            {
                return SubmeshIndex >= 0 && !string.IsNullOrEmpty(BindingStableIdentity) &&
                    !string.IsNullOrEmpty(TextureStableIdentity) &&
                    !string.IsNullOrEmpty(SourceMaterialIdentity) &&
                    IndexCount > 0 && IndexCount % 3 == 0 &&
                    SourceTriangleCount == IndexCount / 3 && Material != null &&
                    MaterialIdentity.IsValid;
            }
        }

        public PortableRuntimeV2ExteriorPartialCandidateBinding(
            int submeshIndex,
            string bindingStableIdentity,
            PortableRuntimeV2H1BindingRepresentation representation,
            string textureStableIdentity,
            string sourceMaterialIdentity,
            int indexCount,
            int sourceTriangleCount,
            Material material,
            PortableRuntimeV2ExteriorOpaqueMaterialIdentity materialIdentity)
        {
            SubmeshIndex = submeshIndex;
            BindingStableIdentity = bindingStableIdentity ?? string.Empty;
            Representation = representation;
            TextureStableIdentity = textureStableIdentity ?? string.Empty;
            SourceMaterialIdentity = sourceMaterialIdentity ?? string.Empty;
            IndexCount = indexCount;
            SourceTriangleCount = sourceTriangleCount;
            Material = material;
            MaterialIdentity = materialIdentity;
        }

        public static PortableRuntimeV2ExteriorPartialCandidateBinding FromPrepared(
            int submeshIndex,
            PortableRuntimeV2H1BindingDescriptor descriptor,
            PortableRuntimeV2H1TextureIdentity textureIdentity,
            PortableRuntimeV2ExteriorOpaqueMaterialLease materialLease)
        {
            if (descriptor == null || !descriptor.IsValid ||
                !textureIdentity.IsValid ||
                materialLease == null || !materialLease.IsValid)
                throw new ArgumentException("The Partial candidate binding inputs are invalid.");
            return new PortableRuntimeV2ExteriorPartialCandidateBinding(
                submeshIndex,
                descriptor.StableIdentity,
                descriptor.Representation,
                textureIdentity.StableIdentity,
                descriptor.SourceMaterialIdentity,
                descriptor.IndexCount,
                descriptor.SourceTriangleCount,
                materialLease.Material,
                materialLease.Identity);
        }
    }

    /// <summary>
    /// Immutable direct-source candidate packet for one Partial RMB. It never
    /// contains stock CombinedModels geometry or legacy fallback indices.
    /// </summary>
    public sealed class PortableRuntimeV2ExteriorPartialCandidatePacket : IDisposable
    {
        private readonly ReadOnlyCollection<PortableRuntimeV2ExteriorPartialCandidateBinding> bindings;
        private readonly ReadOnlyCollection<PortableRuntimeV2ExteriorOpaqueMaterialLease> materialLeases;
        private readonly ReadOnlyCollection<PortableRuntimeV2H1TriangleCoverage> triangleCoverage;
        private bool disposed;

        public string RmbIdentity { get; private set; }
        public string BlockName { get; private set; }
        public int LayoutX { get; private set; }
        public int LayoutY { get; private set; }
        public PortableRuntimeV2ExteriorVisualContentToken Token { get; private set; }
        public PortableRuntimeV2ExteriorSeason EffectiveSeason
        {
            get { return Token.EffectiveSeason; }
        }
        public Mesh CandidateMesh { get; private set; }
        public Transform NaturalPlacementOwner { get; private set; }
        public Matrix4x4 RmbLocalToLocationMatrix { get; private set; }
        public PortableRuntimeV2Bounds LocalBounds { get; private set; }
        public int CandidateBucketCount { get; private set; }
        public int CandidateUnitCount { get; private set; }
        public long CandidateTriangleCount { get; private set; }
        public string CollisionAuthority { get; private set; }
        public string SemanticAuthority { get; private set; }
        public bool ContainsLegacySourceGeometry
        {
            get { return false; }
        }
        public bool IsDisposed
        {
            get { return disposed; }
        }
        public IReadOnlyList<PortableRuntimeV2ExteriorPartialCandidateBinding> Bindings
        {
            get { return bindings; }
        }

        public Material[] Materials
        {
            get
            {
                Material[] result = new Material[bindings.Count];
                for (int i = 0; i < bindings.Count; i++)
                    result[i] = bindings[i].Material;
                return result;
            }
        }
        public IReadOnlyList<PortableRuntimeV2H1TriangleCoverage> TriangleCoverage
        {
            get { return triangleCoverage; }
        }
        public IReadOnlyList<PortableRuntimeV2ExteriorOpaqueMaterialLease> MaterialLeases
        {
            get { return materialLeases; }
        }

        public bool IsValid
        {
            get
            {
                if (disposed || string.IsNullOrEmpty(RmbIdentity) || string.IsNullOrEmpty(BlockName) ||
                    !Token.IsValid || CandidateMesh == null || NaturalPlacementOwner == null ||
                    !PortableRuntimeV2Bounds.IsFinite(RmbLocalToLocationMatrix) ||
                    !LocalBounds.IsValid || CandidateBucketCount <= 0 || CandidateUnitCount <= 0 ||
                    CandidateTriangleCount <= 0 || bindings == null ||
                    bindings.Count != CandidateMesh.subMeshCount ||
                    triangleCoverage == null || triangleCoverage.Count != CandidateTriangleCount ||
                    !string.Equals(CollisionAuthority, PortableRuntimeV2ExteriorPartialContract.LegacyCollisionAuthority, StringComparison.Ordinal) ||
                    !string.Equals(SemanticAuthority, PortableRuntimeV2ExteriorPartialContract.LegacySemanticAuthority, StringComparison.Ordinal))
                    return false;

                HashSet<string> identities = new HashSet<string>(StringComparer.Ordinal);
                for (int i = 0; i < bindings.Count; i++)
                {
                    PortableRuntimeV2ExteriorPartialCandidateBinding binding = bindings[i];
                    if (binding == null || !binding.IsValid || binding.SubmeshIndex != i ||
                        !identities.Add(binding.BindingStableIdentity) ||
                        CandidateMesh.GetIndexCount(i) != binding.IndexCount)
                        return false;
                }

                HashSet<string> triangles = new HashSet<string>(StringComparer.Ordinal);
                for (int i = 0; i < triangleCoverage.Count; i++)
                {
                    PortableRuntimeV2H1TriangleCoverage coverage = triangleCoverage[i];
                    if (!coverage.IsValid || !triangles.Add(coverage.SourceTriangleIdentity) ||
                        string.IsNullOrEmpty(coverage.SourceVisualUnitId) ||
                        string.IsNullOrEmpty(coverage.BindingStableIdentity) ||
                        !identities.Contains(coverage.BindingStableIdentity))
                        return false;
                }
                return true;
            }
        }

        public PortableRuntimeV2ExteriorPartialCandidatePacket(
            string rmbIdentity,
            string blockName,
            int layoutX,
            int layoutY,
            PortableRuntimeV2ExteriorVisualContentToken token,
            Mesh candidateMesh,
            Transform naturalPlacementOwner,
            Matrix4x4 rmbLocalToLocationMatrix,
            PortableRuntimeV2Bounds localBounds,
            int candidateBucketCount,
            int candidateUnitCount,
            long candidateTriangleCount,
            IList<PortableRuntimeV2ExteriorPartialCandidateBinding> sourceBindings,
            IList<PortableRuntimeV2H1TriangleCoverage> sourceCoverage,
            IList<PortableRuntimeV2ExteriorOpaqueMaterialLease> sourceMaterialLeases,
            string collisionAuthority,
            string semanticAuthority)
        {
            RmbIdentity = rmbIdentity;
            BlockName = blockName;
            LayoutX = layoutX;
            LayoutY = layoutY;
            Token = token;
            CandidateMesh = candidateMesh;
            NaturalPlacementOwner = naturalPlacementOwner;
            RmbLocalToLocationMatrix = rmbLocalToLocationMatrix;
            LocalBounds = localBounds;
            CandidateBucketCount = candidateBucketCount;
            CandidateUnitCount = candidateUnitCount;
            CandidateTriangleCount = candidateTriangleCount;
            CollisionAuthority = collisionAuthority ?? string.Empty;
            SemanticAuthority = semanticAuthority ?? string.Empty;
            bindings = new ReadOnlyCollection<PortableRuntimeV2ExteriorPartialCandidateBinding>(
                sourceBindings == null
                    ? new List<PortableRuntimeV2ExteriorPartialCandidateBinding>()
                    : new List<PortableRuntimeV2ExteriorPartialCandidateBinding>(sourceBindings));
            triangleCoverage = new ReadOnlyCollection<PortableRuntimeV2H1TriangleCoverage>(
                sourceCoverage == null
                    ? new List<PortableRuntimeV2H1TriangleCoverage>()
                    : new List<PortableRuntimeV2H1TriangleCoverage>(sourceCoverage));
            materialLeases = new ReadOnlyCollection<PortableRuntimeV2ExteriorOpaqueMaterialLease>(
                sourceMaterialLeases == null
                    ? new List<PortableRuntimeV2ExteriorOpaqueMaterialLease>()
                    : new List<PortableRuntimeV2ExteriorOpaqueMaterialLease>(sourceMaterialLeases));
        }

        public void Dispose()
        {
            if (disposed)
                return;
            disposed = true;
            for (int i = materialLeases.Count - 1; i >= 0; i--)
                if (materialLeases[i] != null)
                    materialLeases[i].Dispose();
            Mesh mesh = CandidateMesh;
            CandidateMesh = null;
            if (mesh != null)
            {
                if (Application.isPlaying)
                    UnityEngine.Object.Destroy(mesh);
                else
                    UnityEngine.Object.DestroyImmediate(mesh);
            }
        }
    }

    public static class PortableRuntimeV2ExteriorPartialCandidateMeshFactory
    {
        public static Mesh Create(
            string name,
            PortableRuntimeV2H1PreparedGeometry geometry,
            IList<PortableRuntimeV2H1BindingDescriptor> bindings)
        {
            if (geometry == null || !geometry.IsValid || bindings == null ||
                bindings.Count == 0 || bindings.Count > PortableRuntimeV2ExteriorH1Contract.PageCap ||
                geometry.VertexCount > ushort.MaxValue)
                throw new ArgumentException("The Partial candidate geometry is invalid.");

            Mesh mesh = new Mesh
            {
                name = name ?? "PortableRuntimeV2.R6B.Candidate",
                hideFlags = HideFlags.HideAndDontSave,
                indexFormat = IndexFormat.UInt16,
                vertices = geometry.Vertices,
                normals = geometry.Normals,
                uv = geometry.UVs,
                bounds = geometry.LocalBounds.ToUnityBounds(),
                subMeshCount = bindings.Count,
            };
            if (geometry.HasAtlasAddressingMetadata)
            {
                List<Vector4> packedRects = new List<Vector4>(geometry.VertexCount);
                for (int i = 0; i < geometry.VertexCount; i++)
                    packedRects.Add(
                        PortableRuntimeV2H1PreparedGeometry.PackAtlasRectAndWrapMode(
                            geometry.AtlasRects[i],
                            geometry.WrapModes[i]));
                mesh.SetUVs(1, packedRects);
            }
            for (int i = 0; i < bindings.Count; i++)
            {
                PortableRuntimeV2H1BindingDescriptor binding = bindings[i];
                if (binding == null || !binding.IsValid ||
                    binding.IndexStart + binding.IndexCount > geometry.Indices.Length)
                {
                    Destroy(mesh);
                    throw new ArgumentException("The Partial candidate binding range is invalid.");
                }
                int[] indices = new int[binding.IndexCount];
                Array.Copy(geometry.Indices, binding.IndexStart, indices, 0, binding.IndexCount);
                mesh.SetIndices(indices, MeshTopology.Triangles, i, false);
            }
            return mesh;
        }

        private static void Destroy(Mesh mesh)
        {
            if (mesh == null)
                return;
            if (Application.isPlaying)
                UnityEngine.Object.Destroy(mesh);
            else
                UnityEngine.Object.DestroyImmediate(mesh);
        }
    }

    public static class PortableRuntimeV2ExteriorPartialCandidatePacketBuilder
    {
        /// <summary>
        /// Converts the existing direct-source H1 payload shape into the
        /// Partial-specific packet without admitting it to the Full30 packet
        /// or authority contracts.
        /// </summary>
        public static bool TryBuildFromPreparedPayload(
            PortableRuntimeV2ExteriorH1PreparedPayload payload,
            Transform naturalPlacementOwner,
            PortableRuntimeV2ExteriorOpaqueMaterialCache materialCache,
            out PortableRuntimeV2ExteriorPartialCandidatePacket packet,
            out string error)
        {
            packet = null;
            error = null;
            if (payload == null || !payload.IsValid || naturalPlacementOwner == null ||
                materialCache == null || payload.Coverage == null ||
                payload.Coverage.PartialSuppressionCredit != 0)
                return Fail("The Partial candidate builder received an invalid direct-source payload.", out error);

            List<PortableRuntimeV2ExteriorPartialCandidateBinding> bindings =
                new List<PortableRuntimeV2ExteriorPartialCandidateBinding>();
            List<PortableRuntimeV2ExteriorOpaqueMaterialLease> leases =
                new List<PortableRuntimeV2ExteriorOpaqueMaterialLease>();
            Mesh mesh = null;
            try
            {
                Dictionary<string, PortableRuntimeV2H1PreparedTexture> textures =
                    new Dictionary<string, PortableRuntimeV2H1PreparedTexture>(StringComparer.Ordinal);
                for (int i = 0; i < payload.Textures.Count; i++)
                {
                    PortableRuntimeV2H1PreparedTexture texture = payload.Textures[i];
                    if (texture == null || !texture.IsValid ||
                        !textures.TryAdd(texture.Identity.StableIdentity, texture))
                        throw new InvalidOperationException("The Partial payload contains invalid or duplicate texture identities.");
                }

                for (int i = 0; i < payload.Bindings.Count; i++)
                {
                    PortableRuntimeV2H1BindingDescriptor descriptor = payload.Bindings[i];
                    PortableRuntimeV2H1PreparedTexture texture;
                    if (descriptor == null || !descriptor.IsValid ||
                        !textures.TryGetValue(descriptor.TextureStableIdentity, out texture) ||
                        texture.Identity.Representation != descriptor.Representation)
                        throw new InvalidOperationException("The Partial payload binding does not resolve to its prepared texture.");
                    PortableRuntimeV2ExteriorOpaqueMaterialIdentity identity =
                        PortableRuntimeV2ExteriorOpaqueMaterialContract.CreateIdentity(
                            payload.Token,
                            texture.Identity);
                    PortableRuntimeV2ExteriorOpaqueMaterialLease lease =
                        materialCache.Acquire(identity, texture.Texture);
                    leases.Add(lease);
                    bindings.Add(
                        PortableRuntimeV2ExteriorPartialCandidateBinding.FromPrepared(
                            i,
                            descriptor,
                            texture.Identity,
                            lease));
                }

                mesh = PortableRuntimeV2ExteriorPartialCandidateMeshFactory.Create(
                    "PortableRuntimeV2.R6B.Candidate." + payload.RmbIdentity,
                    payload.Geometry,
                    payload.Bindings);
                packet = new PortableRuntimeV2ExteriorPartialCandidatePacket(
                    payload.RmbIdentity,
                    payload.BlockName,
                    payload.LayoutX,
                    payload.LayoutY,
                    payload.Token,
                    mesh,
                    naturalPlacementOwner,
                    payload.RmbLocalToLocationMatrix,
                    payload.Geometry.LocalBounds,
                    payload.Coverage.StockCandidateBucketCount,
                    payload.Coverage.CandidateUnitCount,
                    payload.Coverage.CandidateTriangleCount,
                    bindings,
                    payload.Geometry.TriangleCoverage,
                    leases,
                    PortableRuntimeV2ExteriorPartialContract.LegacyCollisionAuthority,
                    PortableRuntimeV2ExteriorPartialContract.LegacySemanticAuthority);
                if (!packet.IsValid)
                    throw new InvalidOperationException("The Partial candidate packet failed its immutable contract.");
                return true;
            }
            catch (Exception exception)
            {
                if (packet != null)
                    packet.Dispose();
                else
                {
                    for (int i = leases.Count - 1; i >= 0; i--)
                        if (leases[i] != null)
                            leases[i].Dispose();
                    if (mesh != null)
                    {
                        if (Application.isPlaying)
                            UnityEngine.Object.Destroy(mesh);
                        else
                            UnityEngine.Object.DestroyImmediate(mesh);
                    }
                }
                packet = null;
                error = exception.GetType().Name + ": " + exception.Message;
                return false;
            }
        }

        private static bool Fail(string message, out string error)
        {
            error = message;
            return false;
        }
    }

    /// <summary>
    /// Owns all 34 Partial candidate packets and their M1 occurrence leases.
    /// Candidate Meshes are disposed only after visible owners have been
    /// destroyed by the Partial authority manager.
    /// </summary>
    public sealed class PortableRuntimeV2ExteriorPartialCandidatePacketSet : IDisposable
    {
        private readonly List<PortableRuntimeV2ExteriorPartialCandidatePacket> packets;
        private bool disposed;

        private PortableRuntimeV2ExteriorPartialCandidatePacketSet(
            IList<PortableRuntimeV2ExteriorPartialCandidatePacket> source)
        {
            packets = new List<PortableRuntimeV2ExteriorPartialCandidatePacket>(source);
        }

        public bool IsDisposed
        {
            get { return disposed; }
        }

        public IReadOnlyList<PortableRuntimeV2ExteriorPartialCandidatePacket> Packets
        {
            get { return packets.AsReadOnly(); }
        }

        public int PacketCount
        {
            get { return packets.Count; }
        }

        public int CandidateBindingCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < packets.Count; i++)
                    count += packets[i] == null ? 0 : packets[i].Bindings.Count;
                return count;
            }
        }

        public int CandidateMaterialIdentityCount
        {
            get
            {
                HashSet<string> identities = new HashSet<string>(StringComparer.Ordinal);
                for (int i = 0; i < packets.Count; i++)
                    if (packets[i] != null)
                        for (int b = 0; b < packets[i].Bindings.Count; b++)
                            identities.Add(packets[i].Bindings[b].MaterialIdentity.StableIdentity);
                return identities.Count;
            }
        }

        public int MaterialLeaseCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < packets.Count; i++)
                    count += packets[i] == null ? 0 : packets[i].MaterialLeases.Count;
                return count;
            }
        }

        public int CandidateBucketCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < packets.Count; i++)
                    count += packets[i] == null ? 0 : packets[i].CandidateBucketCount;
                return count;
            }
        }

        public int CandidateUnitCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < packets.Count; i++)
                    count += packets[i] == null ? 0 : packets[i].CandidateUnitCount;
                return count;
            }
        }

        public long CandidateTriangleCount
        {
            get
            {
                long count = 0L;
                for (int i = 0; i < packets.Count; i++)
                    count += packets[i] == null ? 0L : packets[i].CandidateTriangleCount;
                return count;
            }
        }

        public static bool TryBuild(
            IReadOnlyList<PortableRuntimeV2ExteriorPartialCandidatePacket> source,
            PortableRuntimeV2ExteriorVisualContentToken currentToken,
            out PortableRuntimeV2ExteriorPartialCandidatePacketSet packetSet,
            out string error)
        {
            packetSet = null;
            error = null;
            if (!TryValidate(source, currentToken, out error))
                return false;
            List<PortableRuntimeV2ExteriorPartialCandidatePacket> ordered =
                new List<PortableRuntimeV2ExteriorPartialCandidatePacket>(source);
            ordered.Sort(delegate (
                PortableRuntimeV2ExteriorPartialCandidatePacket left,
                PortableRuntimeV2ExteriorPartialCandidatePacket right)
            {
                return string.CompareOrdinal(left.RmbIdentity, right.RmbIdentity);
            });
            packetSet = new PortableRuntimeV2ExteriorPartialCandidatePacketSet(ordered);
            return true;
        }

        public static bool TryValidate(
            IReadOnlyList<PortableRuntimeV2ExteriorPartialCandidatePacket> source,
            PortableRuntimeV2ExteriorVisualContentToken currentToken,
            out string error)
        {
            error = null;
            if (source == null || source.Count != PortableRuntimeV2ExteriorPartialContract.ExpectedRmbCount)
                return Fail("The Partial packet set requires exactly 34 RMB packets.", out error);
            if (!currentToken.IsValid)
                return Fail("The Partial packet set requires a valid current token.", out error);

            HashSet<string> identities = new HashSet<string>(StringComparer.Ordinal);
            int buckets = 0;
            int units = 0;
            long triangles = 0L;
            for (int i = 0; i < source.Count; i++)
            {
                PortableRuntimeV2ExteriorPartialCandidatePacket packet = source[i];
                if (packet == null || !packet.IsValid ||
                    !identities.Add(packet.RmbIdentity) ||
                    packet.Token != currentToken ||
                    packet.CandidateMesh.subMeshCount != packet.Bindings.Count)
                    return Fail("The Partial packet set contains a stale, duplicate, or invalid packet.", out error);
                buckets = checked(buckets + packet.CandidateBucketCount);
                units = checked(units + packet.CandidateUnitCount);
                triangles = checked(triangles + packet.CandidateTriangleCount);
            }

            if (buckets != PortableRuntimeV2ExteriorPartialContract.ExpectedCandidateBucketCount ||
                units != PortableRuntimeV2ExteriorPartialContract.ExpectedCandidateUnitCount ||
                triangles != PortableRuntimeV2ExteriorPartialContract.ExpectedCandidateTriangleCount)
                return Fail("The Partial packet set did not reconcile to 870 buckets, 3,758 units, and 48,272 triangles.", out error);
            return true;
        }

        public void Dispose()
        {
            if (disposed)
                return;
            disposed = true;
            for (int i = packets.Count - 1; i >= 0; i--)
                if (packets[i] != null)
                    packets[i].Dispose();
            packets.Clear();
        }

        private static bool Fail(string message, out string error)
        {
            error = message;
            return false;
        }
    }

    public sealed class PortableRuntimeV2ExteriorPartialVisibleSubmission
    {
        public PortableRuntimeV2ExteriorPartialCandidatePacket Packet { get; private set; }
        public PortableRuntimeV2ExteriorPartialStockBoundary StockBoundary { get; private set; }
        public PortableRuntimeV2ExteriorPartialLegacyFallback LegacyFallback { get; private set; }
        public GameObject CandidateGameObject { get; private set; }
        public MeshFilter CandidateMeshFilter { get; private set; }
        public MeshRenderer CandidateRenderer { get; private set; }
        public GameObject FallbackGameObject { get; private set; }
        public MeshFilter FallbackMeshFilter { get; private set; }
        public MeshRenderer FallbackRenderer { get; private set; }

        internal PortableRuntimeV2ExteriorPartialVisibleSubmission(
            PortableRuntimeV2ExteriorPartialCandidatePacket packet,
            PortableRuntimeV2ExteriorPartialStockBoundary stockBoundary,
            PortableRuntimeV2ExteriorPartialLegacyFallback legacyFallback,
            GameObject candidateGameObject,
            MeshFilter candidateMeshFilter,
            MeshRenderer candidateRenderer,
            GameObject fallbackGameObject,
            MeshFilter fallbackMeshFilter,
            MeshRenderer fallbackRenderer)
        {
            Packet = packet;
            StockBoundary = stockBoundary;
            LegacyFallback = legacyFallback;
            CandidateGameObject = candidateGameObject;
            CandidateMeshFilter = candidateMeshFilter;
            CandidateRenderer = candidateRenderer;
            FallbackGameObject = fallbackGameObject;
            FallbackMeshFilter = fallbackMeshFilter;
            FallbackRenderer = fallbackRenderer;
        }
    }

    [Serializable]
    public struct PortableRuntimeV2ExteriorPartialOwnershipSnapshot
    {
        public PortableRuntimeV2ExteriorPartialAuthorityState State;
        public int PartialRmbCount;
        public int CandidateRendererCount;
        public int FallbackRendererCount;
        public int FallbackMeshCount;
        public int CandidatePacketCount;
        public int CandidateBindingCount;
        public int CandidateMaterialIdentityCount;
        public int BorrowedStockMaterialReferenceCount;
        public long FallbackMeshBytes;

        public bool IsZero
        {
            get
            {
                return PartialRmbCount == 0 && CandidateRendererCount == 0 &&
                    FallbackRendererCount == 0 && FallbackMeshCount == 0 &&
                    CandidatePacketCount == 0 && CandidateBindingCount == 0 &&
                    CandidateMaterialIdentityCount == 0 &&
                    BorrowedStockMaterialReferenceCount == 0 && FallbackMeshBytes == 0L;
            }
        }
    }

    /// <summary>
    /// Partial-specific stock-first authority owner. It is intentionally not
    /// connected to gameplay lifecycle and is safe to exercise in stopped
    /// Editor fixtures.
    /// </summary>
    public sealed class PortableRuntimeV2ExteriorPartialVisibleAuthority : IDisposable
    {
        public const float PlacementTolerance = 0.01f;

        private readonly IPortableRuntimeV2ExteriorVisibleObjectFactory objectFactory;
        private readonly IPortableRuntimeV2ExteriorVisibleRendererOperations rendererOperations;
        private readonly int rendererAuthorityOwnerId;
        private readonly List<PortableRuntimeV2ExteriorPartialVisibleSubmission> submissions =
            new List<PortableRuntimeV2ExteriorPartialVisibleSubmission>();
        private PortableRuntimeV2ExteriorPartialCandidatePacketSet packetSet;
        private PortableRuntimeV2ExteriorVisualContentToken preparedToken;
        private PortableRuntimeV2ExteriorPartialAuthorityState state =
            PortableRuntimeV2ExteriorPartialAuthorityState.Legacy;
        private bool disposed;
        private string lastError;

        public PortableRuntimeV2ExteriorPartialVisibleAuthority(
            IPortableRuntimeV2ExteriorVisibleObjectFactory objectFactory = null,
            IPortableRuntimeV2ExteriorVisibleRendererOperations rendererOperations = null)
        {
            this.objectFactory = objectFactory ?? new PortableRuntimeV2ExteriorUnityVisibleObjectFactory();
            this.rendererOperations = rendererOperations ?? new PortableRuntimeV2ExteriorUnityVisibleRendererOperations();
            rendererAuthorityOwnerId = PortableRuntimeV2ExteriorRendererAuthorityRegistry.CreateOwnerId();
        }

        public PortableRuntimeV2ExteriorPartialAuthorityState State
        {
            get { return state; }
        }

        public PortableRuntimeV2ExteriorPartialAuthorityState AuthorityState
        {
            get { return state; }
        }

        public PortableRuntimeV2ExteriorPartialAuthorityState VisualAuthority
        {
            get
            {
                return state == PortableRuntimeV2ExteriorPartialAuthorityState.PartialV2
                    ? PortableRuntimeV2ExteriorPartialAuthorityState.PartialV2
                    : PortableRuntimeV2ExteriorPartialAuthorityState.Legacy;
            }
        }

        public bool IsDisposed
        {
            get { return disposed; }
        }

        public string LastError
        {
            get { return lastError; }
        }

        public PortableRuntimeV2ExteriorVisualContentToken PreparedToken
        {
            get { return preparedToken; }
        }

        public int VisibleRmbCount
        {
            get { return submissions.Count; }
        }

        public IReadOnlyList<PortableRuntimeV2ExteriorPartialVisibleSubmission> Submissions
        {
            get { return new ReadOnlyCollection<PortableRuntimeV2ExteriorPartialVisibleSubmission>(submissions); }
        }

        public bool TryPrepare(
            PortableRuntimeV2ExteriorPartialCandidatePacketSet sourcePacketSet,
            IReadOnlyList<PortableRuntimeV2ExteriorPartialStockBoundary> boundaries,
            PortableRuntimeV2ExteriorVisualContentToken currentToken,
            out string error)
        {
            error = null;
            lastError = null;
            if (disposed)
                return Fail("The Partial authority has been disposed.", out error);
            if (state != PortableRuntimeV2ExteriorPartialAuthorityState.Legacy ||
                submissions.Count != 0 || packetSet != null)
                return Fail("The Partial authority already owns a prepared set.", out error);
            if (sourcePacketSet == null || sourcePacketSet.IsDisposed ||
                !PortableRuntimeV2ExteriorPartialCandidatePacketSet.TryValidate(
                    sourcePacketSet.Packets,
                    currentToken,
                    out error))
                return false;
            if (boundaries == null || boundaries.Count != PortableRuntimeV2ExteriorPartialContract.ExpectedRmbCount)
                return Fail("The Partial authority requires exactly 34 stock boundaries.", out error);

            Dictionary<string, PortableRuntimeV2ExteriorPartialStockBoundary> boundaryByIdentity =
                new Dictionary<string, PortableRuntimeV2ExteriorPartialStockBoundary>(StringComparer.Ordinal);
            for (int i = 0; i < boundaries.Count; i++)
            {
                PortableRuntimeV2ExteriorPartialStockBoundary boundary = boundaries[i];
                if (boundary == null || !boundary.IsValid || !boundary.StockRenderer.enabled ||
                    !boundary.NaturalPlacementOwner.gameObject.activeInHierarchy ||
                    !boundaryByIdentity.TryAdd(boundary.RmbIdentity, boundary))
                    return Fail("The Partial stock boundary set is invalid, disabled, or duplicated.", out error);
                if (boundary.Token != currentToken)
                    return Fail("The Partial stock boundary token is stale.", out error);
            }

            List<PortableRuntimeV2ExteriorPartialVisibleSubmission> created =
                new List<PortableRuntimeV2ExteriorPartialVisibleSubmission>(boundaries.Count);
            List<GameObject> createdObjects = new List<GameObject>(boundaries.Count * 2);
            List<PortableRuntimeV2ExteriorPartialLegacyFallback> createdFallbacks =
                new List<PortableRuntimeV2ExteriorPartialLegacyFallback>(boundaries.Count);
            try
            {
                List<PortableRuntimeV2ExteriorPartialCandidatePacket> orderedPackets =
                    new List<PortableRuntimeV2ExteriorPartialCandidatePacket>(sourcePacketSet.Packets);
                orderedPackets.Sort(delegate (
                    PortableRuntimeV2ExteriorPartialCandidatePacket left,
                    PortableRuntimeV2ExteriorPartialCandidatePacket right)
                {
                    return string.CompareOrdinal(left.RmbIdentity, right.RmbIdentity);
                });

                for (int i = 0; i < orderedPackets.Count; i++)
                {
                    PortableRuntimeV2ExteriorPartialCandidatePacket packet = orderedPackets[i];
                    PortableRuntimeV2ExteriorPartialStockBoundary boundary =
                        boundaryByIdentity[packet.RmbIdentity];
                    if (packet.NaturalPlacementOwner != boundary.NaturalPlacementOwner ||
                        packet.LayoutX != boundary.LayoutX || packet.LayoutY != boundary.LayoutY ||
                        !MatricesNear(packet.RmbLocalToLocationMatrix, boundary.StockLocalToLocation, PlacementTolerance))
                        throw new InvalidOperationException("The Partial packet placement does not reconcile to its stock boundary.");

                    PortableRuntimeV2ExteriorPartialLegacyFallback fallback;
                    if (!PortableRuntimeV2ExteriorPartialLegacyFallback.TryBuild(
                        boundary,
                        out fallback,
                        out error))
                        throw new InvalidOperationException(error);
                    createdFallbacks.Add(fallback);

                    GameObject candidate = CreateReplacementObject(
                        "PortableRuntimeV2.Partial.Candidate." + packet.RmbIdentity,
                        boundary.NaturalPlacementOwner,
                        boundary.RendererState,
                        packet.CandidateMesh,
                        packet.Bindings,
                        false);
                    createdObjects.Add(candidate);
                    MeshFilter candidateFilter = candidate.GetComponent<MeshFilter>();
                    MeshRenderer candidateRenderer = candidate.GetComponent<MeshRenderer>();

                    GameObject fallbackObject = CreateReplacementObject(
                        "PortableRuntimeV2.Partial.LegacyFallback." + packet.RmbIdentity,
                        boundary.NaturalPlacementOwner,
                        boundary.RendererState,
                        fallback.FallbackMesh,
                        fallback.BorrowedMaterials,
                        false);
                    createdObjects.Add(fallbackObject);
                    MeshFilter fallbackFilter = fallbackObject.GetComponent<MeshFilter>();
                    MeshRenderer fallbackRenderer = fallbackObject.GetComponent<MeshRenderer>();

                    if (!IsExactReplacement(
                        candidate,
                        candidateFilter,
                        candidateRenderer,
                        packet.CandidateMesh,
                        packet.Materials,
                        boundary.RendererState,
                        false,
                        out error) ||
                        !IsExactReplacement(
                        fallbackObject,
                        fallbackFilter,
                        fallbackRenderer,
                        fallback.FallbackMesh,
                        fallback.BorrowedMaterials,
                        boundary.RendererState,
                        false,
                        out error))
                        throw new InvalidOperationException(error);

                    created.Add(new PortableRuntimeV2ExteriorPartialVisibleSubmission(
                        packet,
                        boundary,
                        fallback,
                        candidate,
                        candidateFilter,
                        candidateRenderer,
                        fallbackObject,
                        fallbackFilter,
                        fallbackRenderer));
                }

                if (created.Count != PortableRuntimeV2ExteriorPartialContract.ExpectedRmbCount)
                    throw new InvalidOperationException("The Partial authority did not create all 34 replacement pairs.");
                submissions.AddRange(created);
                packetSet = sourcePacketSet;
                preparedToken = currentToken;
                state = PortableRuntimeV2ExteriorPartialAuthorityState.Prepared;
                return true;
            }
            catch (Exception exception)
            {
                for (int i = createdObjects.Count - 1; i >= 0; i--)
                    DestroyObject(createdObjects[i]);
                for (int i = createdFallbacks.Count - 1; i >= 0; i--)
                    if (createdFallbacks[i] != null)
                        createdFallbacks[i].Dispose();
                error = exception.GetType().Name + ": " + exception.Message;
                lastError = error;
                return false;
            }
        }

        public bool TryCommitToPartialV2(
            PortableRuntimeV2ExteriorVisualContentToken currentToken,
            out string error)
        {
            error = null;
            lastError = null;
            if (disposed)
                return Fail("The Partial authority has been disposed.", out error);
            if (state != PortableRuntimeV2ExteriorPartialAuthorityState.Prepared)
                return Fail("The Partial authority requires Prepared before commit.", out error);
            if (preparedToken != currentToken)
                return Fail("The Partial commit rejected a stale world/visibility/content token.", out error);
            if (!TryValidatePreparedSet(currentToken, out error))
                return false;
            if (!TryClaimVisualAuthority(out error))
                return false;

            try
            {
                for (int i = 0; i < submissions.Count; i++)
                    rendererOperations.SetEnabled(submissions[i].CandidateRenderer, true);
                for (int i = 0; i < submissions.Count; i++)
                    rendererOperations.SetEnabled(submissions[i].FallbackRenderer, true);

                if (!TryVerifyReplacementsEnabled(out error))
                    throw new InvalidOperationException(error);
                for (int i = 0; i < submissions.Count; i++)
                    rendererOperations.SetEnabled(submissions[i].StockBoundary.StockRenderer, false);
                if (!TryVerifyPartialV2(out error))
                    throw new InvalidOperationException(error);
                state = PortableRuntimeV2ExteriorPartialAuthorityState.PartialV2;
                return true;
            }
            catch (Exception exception)
            {
                string failure = exception.GetType().Name + ": " + exception.Message;
                string rollbackError;
                if (!RollbackToPrepared(out rollbackError))
                {
                    error = failure + " rollback=" + rollbackError;
                    lastError = error;
                    return false;
                }
                error = failure;
                lastError = error;
                return false;
            }
        }

        public bool TryRestoreLegacy(out string error)
        {
            error = null;
            lastError = null;
            if (disposed)
                return Fail("The Partial authority has been disposed.", out error);
            if (state == PortableRuntimeV2ExteriorPartialAuthorityState.Legacy)
                return true;
            if (!HasCompletePreparedSet())
                return Fail("The Partial authority does not hold a complete set.", out error);

            try
            {
                for (int i = 0; i < submissions.Count; i++)
                    rendererOperations.SetEnabled(submissions[i].StockBoundary.StockRenderer, true);
                if (!TryVerifyStockEnabled(out error))
                    return false;
                for (int i = 0; i < submissions.Count; i++)
                {
                    rendererOperations.SetEnabled(submissions[i].CandidateRenderer, false);
                    rendererOperations.SetEnabled(submissions[i].FallbackRenderer, false);
                }
                if (!TryVerifyReplacementsDisabled(out error))
                    return false;
                ReleaseVisualAuthorityClaims();
                state = PortableRuntimeV2ExteriorPartialAuthorityState.Prepared;
                return true;
            }
            catch (Exception exception)
            {
                error = "Partial stock-first restore failed: " +
                    exception.GetType().Name + ": " + exception.Message;
                lastError = error;
                return false;
            }
        }

        public bool TryClear(out string error)
        {
            error = null;
            lastError = null;
            if (disposed)
                return true;
            if (state == PortableRuntimeV2ExteriorPartialAuthorityState.PartialV2 ||
                state == PortableRuntimeV2ExteriorPartialAuthorityState.Prepared)
            {
                if (!TryRestoreLegacy(out error))
                    return false;
            }
            if (submissions.Count == 0)
            {
                packetSet = null;
                preparedToken = default(PortableRuntimeV2ExteriorVisualContentToken);
                state = PortableRuntimeV2ExteriorPartialAuthorityState.Legacy;
                return true;
            }

            for (int i = submissions.Count - 1; i >= 0; i--)
            {
                DestroyObject(submissions[i].CandidateGameObject);
                DestroyObject(submissions[i].FallbackGameObject);
                if (submissions[i].LegacyFallback != null)
                    submissions[i].LegacyFallback.Dispose();
            }
            submissions.Clear();

            if (packetSet != null)
                packetSet.Dispose();
            packetSet = null;
            preparedToken = default(PortableRuntimeV2ExteriorVisualContentToken);
            state = PortableRuntimeV2ExteriorPartialAuthorityState.Legacy;
            return true;
        }

        public PortableRuntimeV2ExteriorPartialOwnershipSnapshot CaptureOwnershipSnapshot()
        {
            PortableRuntimeV2ExteriorPartialOwnershipSnapshot snapshot =
                new PortableRuntimeV2ExteriorPartialOwnershipSnapshot
                {
                    State = state,
                    PartialRmbCount = submissions.Count,
                    CandidateRendererCount = submissions.Count,
                    FallbackRendererCount = submissions.Count,
                    FallbackMeshCount = 0,
                    CandidatePacketCount = packetSet == null ? 0 : packetSet.PacketCount,
                    CandidateBindingCount = packetSet == null ? 0 : packetSet.CandidateBindingCount,
                    CandidateMaterialIdentityCount = packetSet == null ? 0 : packetSet.CandidateMaterialIdentityCount,
                    BorrowedStockMaterialReferenceCount = 0,
                    FallbackMeshBytes = 0L,
                };
            HashSet<Material> borrowedMaterials = new HashSet<Material>();
            for (int i = 0; i < submissions.Count; i++)
            {
                PortableRuntimeV2ExteriorPartialLegacyFallback fallback = submissions[i].LegacyFallback;
                if (fallback != null && fallback.IsValid)
                {
                    snapshot.FallbackMeshCount++;
                    snapshot.FallbackMeshBytes = checked(snapshot.FallbackMeshBytes + fallback.AccountedBytes);
                    for (int m = 0; m < fallback.BorrowedMaterials.Length; m++)
                        if (fallback.BorrowedMaterials[m] != null)
                            borrowedMaterials.Add(fallback.BorrowedMaterials[m]);
                }
            }
            snapshot.BorrowedStockMaterialReferenceCount = borrowedMaterials.Count;
            return snapshot;
        }

        public void Dispose()
        {
            if (disposed)
                return;
            string error;
            if (!TryClear(out error))
            {
                lastError = error;
                return;
            }
            disposed = true;
        }

        private bool TryValidatePreparedSet(
            PortableRuntimeV2ExteriorVisualContentToken currentToken,
            out string error)
        {
            error = null;
            if (!HasCompletePreparedSet() || preparedToken != currentToken ||
                !PortableRuntimeV2ExteriorPartialCandidatePacketSet.TryValidate(
                    packetSet.Packets,
                    currentToken,
                    out error))
                return false;

            for (int i = 0; i < submissions.Count; i++)
            {
                PortableRuntimeV2ExteriorPartialVisibleSubmission submission = submissions[i];
                if (!submission.StockBoundary.IsValid ||
                    submission.StockBoundary.Token != currentToken ||
                    !submission.StockBoundary.StockRenderer.enabled ||
                    !IsExactReplacement(
                        submission.CandidateGameObject,
                        submission.CandidateMeshFilter,
                        submission.CandidateRenderer,
                        submission.Packet.CandidateMesh,
                        submission.Packet.Materials,
                        submission.StockBoundary.RendererState,
                        false,
                        out error) ||
                    !IsExactReplacement(
                        submission.FallbackGameObject,
                        submission.FallbackMeshFilter,
                        submission.FallbackRenderer,
                        submission.LegacyFallback.FallbackMesh,
                        submission.LegacyFallback.BorrowedMaterials,
                        submission.StockBoundary.RendererState,
                        false,
                        out error))
                    return false;
            }
            return true;
        }

        private bool TryVerifyReplacementsEnabled(out string error)
        {
            error = null;
            for (int i = 0; i < submissions.Count; i++)
            {
                if (!rendererOperations.GetEnabled(submissions[i].CandidateRenderer) ||
                    !rendererOperations.GetEnabled(submissions[i].FallbackRenderer) ||
                    !rendererOperations.GetEnabled(submissions[i].StockBoundary.StockRenderer))
                    return Fail("The Partial commit did not keep stock enabled during replacement verification.", out error);
            }
            return true;
        }

        private bool TryVerifyPartialV2(out string error)
        {
            error = null;
            for (int i = 0; i < submissions.Count; i++)
            {
                if (rendererOperations.GetEnabled(submissions[i].StockBoundary.StockRenderer) ||
                    !rendererOperations.GetEnabled(submissions[i].CandidateRenderer) ||
                    !rendererOperations.GetEnabled(submissions[i].FallbackRenderer))
                    return Fail("The PartialV2 authority did not prove candidate/fallback ON and stock OFF.", out error);
            }
            return true;
        }

        private bool TryVerifyStockEnabled(out string error)
        {
            error = null;
            for (int i = 0; i < submissions.Count; i++)
                if (!rendererOperations.GetEnabled(submissions[i].StockBoundary.StockRenderer))
                    return Fail("A Partial stock renderer is not enabled.", out error);
            return true;
        }

        private bool TryVerifyReplacementsDisabled(out string error)
        {
            error = null;
            for (int i = 0; i < submissions.Count; i++)
                if (rendererOperations.GetEnabled(submissions[i].CandidateRenderer) ||
                    rendererOperations.GetEnabled(submissions[i].FallbackRenderer))
                    return Fail("A Partial replacement renderer remains enabled after restore.", out error);
            return true;
        }

        private bool RollbackToPrepared(out string error)
        {
            error = null;
            string firstError = null;
            try
            {
                for (int i = 0; i < submissions.Count; i++)
                    rendererOperations.SetEnabled(submissions[i].StockBoundary.StockRenderer, true);
            }
            catch (Exception exception)
            {
                firstError = exception.GetType().Name + ": " + exception.Message;
            }
            try
            {
                for (int i = 0; i < submissions.Count; i++)
                {
                    rendererOperations.SetEnabled(submissions[i].CandidateRenderer, false);
                    rendererOperations.SetEnabled(submissions[i].FallbackRenderer, false);
                }
            }
            catch (Exception exception)
            {
                if (firstError == null)
                    firstError = exception.GetType().Name + ": " + exception.Message;
            }
            string stockError = null;
            string replacementError = null;
            bool complete = firstError == null &&
                TryVerifyStockEnabled(out stockError) &&
                TryVerifyReplacementsDisabled(out replacementError);
            if (!complete)
            {
                error = firstError ?? stockError ?? replacementError ?? "Partial rollback could not be proven.";
                return false;
            }
            state = PortableRuntimeV2ExteriorPartialAuthorityState.Prepared;
            ReleaseVisualAuthorityClaims();
            return true;
        }

        private bool TryClaimVisualAuthority(out string error)
        {
            error = null;
            for (int i = 0; i < submissions.Count; i++)
            {
                MeshRenderer renderer = submissions[i].StockBoundary.StockRenderer;
                if (!PortableRuntimeV2ExteriorRendererAuthorityRegistry.TryClaimVisualAuthority(
                        renderer,
                        rendererAuthorityOwnerId,
                        PortableRuntimeV2ExteriorRendererAuthorityKind.PartialV2))
                {
                    ReleaseVisualAuthorityClaims();
                    return Fail("The Partial visual authority could not claim a stock renderer ownership seam; transfer failed closed.", out error);
                }
            }
            return true;
        }

        private void ReleaseVisualAuthorityClaims()
        {
            for (int i = 0; i < submissions.Count; i++)
                PortableRuntimeV2ExteriorRendererAuthorityRegistry.ReleaseVisualAuthority(
                    submissions[i].StockBoundary.StockRenderer,
                    rendererAuthorityOwnerId,
                    PortableRuntimeV2ExteriorRendererAuthorityKind.PartialV2);
        }

        private bool HasCompletePreparedSet()
        {
            return packetSet != null && !packetSet.IsDisposed &&
                submissions.Count == PortableRuntimeV2ExteriorPartialContract.ExpectedRmbCount;
        }

        private GameObject CreateReplacementObject(
            string name,
            Transform parent,
            PortableRuntimeV2ExteriorRendererPresentationState rendererState,
            Mesh mesh,
            IReadOnlyList<PortableRuntimeV2ExteriorPartialCandidateBinding> bindings,
            bool enabled)
        {
            Material[] materials = new Material[bindings.Count];
            for (int i = 0; i < bindings.Count; i++)
                materials[i] = bindings[i].Material;
            return CreateReplacementObject(name, parent, rendererState, mesh, materials, enabled);
        }

        private GameObject CreateReplacementObject(
            string name,
            Transform parent,
            PortableRuntimeV2ExteriorRendererPresentationState rendererState,
            Mesh mesh,
            Material[] materials,
            bool enabled)
        {
            GameObject value = objectFactory.Create(name, parent);
            if (value == null || value.transform == null)
                throw new InvalidOperationException("The Partial object factory returned an invalid object.");
            value.transform.SetParent(parent, false);
            value.transform.localPosition = Vector3.zero;
            value.transform.localRotation = Quaternion.identity;
            value.transform.localScale = Vector3.one;
            value.hideFlags = HideFlags.DontSave;
            value.layer = rendererState.Layer;
            Component[] initial = value.GetComponents<Component>();
            if (initial == null || initial.Length != 1 || initial[0] as Transform == null)
                throw new InvalidOperationException("The Partial replacement object contains an unexpected component.");
            MeshFilter filter = value.AddComponent<MeshFilter>();
            MeshRenderer renderer = value.AddComponent<MeshRenderer>();
            filter.sharedMesh = mesh;
            renderer.sharedMaterials = materials;
            rendererState.Apply(renderer);
            renderer.enabled = enabled;
            return value;
        }

        private static bool IsExactReplacement(
            GameObject value,
            MeshFilter filter,
            MeshRenderer renderer,
            Mesh expectedMesh,
            Material[] expectedMaterials,
            PortableRuntimeV2ExteriorRendererPresentationState rendererState,
            bool expectedEnabled,
            out string error)
        {
            error = null;
            if (value == null || filter == null || renderer == null || expectedMesh == null ||
                value.transform == null || filter.sharedMesh != expectedMesh ||
                renderer.enabled != expectedEnabled || !rendererState.Matches(renderer) ||
                value.transform.localPosition != Vector3.zero ||
                value.transform.localRotation != Quaternion.identity ||
                value.transform.localScale != Vector3.one)
                return Fail("A Partial replacement object failed its P3/presentation/mesh contract.", out error);
            Component[] components = value.GetComponents<Component>();
            if (components == null || components.Length != 3 ||
                value.GetComponents<Collider>().Length != 0 ||
                value.GetComponents<Rigidbody>().Length != 0)
                return Fail("A Partial replacement object contains a non-render component.", out error);
            Material[] actual = renderer.sharedMaterials;
            if (actual == null || expectedMaterials == null || actual.Length != expectedMaterials.Length)
                return Fail("A Partial replacement object has the wrong shared-material count.", out error);
            for (int i = 0; i < actual.Length; i++)
                if (actual[i] != expectedMaterials[i])
                    return Fail("A Partial replacement object changed a borrowed/shared material reference.", out error);
            return true;
        }

        private void DestroyObject(GameObject value)
        {
            if (value == null)
                return;
            objectFactory.Destroy(value);
        }

        private static bool MatricesNear(Matrix4x4 left, Matrix4x4 right, float tolerance)
        {
            for (int row = 0; row < 4; row++)
                for (int column = 0; column < 4; column++)
                    if (Mathf.Abs(left[row, column] - right[row, column]) > tolerance)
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
