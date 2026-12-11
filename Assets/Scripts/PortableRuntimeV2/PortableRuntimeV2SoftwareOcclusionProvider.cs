using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    /// <summary>Exact static renderer/mesh source for software occlusion.</summary>
    public interface IPortableRuntimeV2StaticGeometryVisibilityGroup : IPortableRuntimeV2VisibilityGroup
    {
        int StaticGeometryVisibilityId { get; }
        bool TryGetStaticOccluderSource(
            out MeshRenderer renderer,
            out Mesh mesh,
            out Matrix4x4 localToWorld,
            out bool sourceCurrentlyRendered);
    }

    public struct PortableRuntimeV2SoftwareOcclusionStatistics
    {
        public int RegisteredGroups;
        public int ActiveOccluderGroups;
        public int CertifiedOpaqueSubmeshes;
        public int SourceOccluderTriangles;
        public int RasterizedTriangles;
        public int RejectedTriangles;
        public int CoveredCells;
        public int BuildFrames;
        public float BuildMilliseconds;
        public int SelfProofRejects;
        public bool Published;
    }

    public struct PortableRuntimeV2SoftwareOcclusionTriangle
    {
        public Vector3 A;
        public Vector3 B;
        public Vector3 C;

        public PortableRuntimeV2SoftwareOcclusionTriangle(Vector3 a, Vector3 b, Vector3 c)
        {
            A = a;
            B = b;
            C = c;
        }
    }

    /// <summary>
    /// Fixed 64x48 CPU proof buffer. A cell is valid only when one front-facing
    /// triangle contains all four closed cell corners with an inward margin.
    /// </summary>
    public sealed class PortableRuntimeV2SoftwareOcclusionBuffer
    {
        public const int Width = 64;
        public const int Height = 48;
        public const int CellCount = Width * Height;

        private const float TriangleAreaEpsilon = 0.05f;
        private const float CellInsetEpsilon = 0.05f;
        private const float NearSafety = 0.02f;
        private const float DepthSeparation = 0.02f;

        private readonly float[] farDepth = new float[CellCount];
        private readonly int[] sourceGroup = new int[CellCount];
        private int coveredCellCount;

        public int CoveredCellCount { get { return coveredCellCount; } }

        public PortableRuntimeV2SoftwareOcclusionBuffer()
        {
            Clear();
        }

        public void Clear()
        {
            for (int i = 0; i < CellCount; i++)
            {
                farDepth[i] = float.PositiveInfinity;
                sourceGroup[i] = 0;
            }
            coveredCellCount = 0;
        }

        /// <summary>
        /// Adds one exact rendered triangle if its projection is complete and
        /// the known Cull Back winding says it faces the camera.
        /// </summary>
        public bool RasterizeTriangle(
            Camera camera,
            Vector3 worldA,
            Vector3 worldB,
            Vector3 worldC,
            int groupId,
            out int newlyCoveredCells)
        {
            newlyCoveredCells = 0;
            if (camera == null || groupId == 0 ||
                !IsFinite(worldA) || !IsFinite(worldB) || !IsFinite(worldC))
                return false;

            Vector3 a = camera.WorldToViewportPoint(worldA);
            Vector3 b = camera.WorldToViewportPoint(worldB);
            Vector3 c = camera.WorldToViewportPoint(worldC);
            float near = camera.nearClipPlane + NearSafety;
            float far = camera.farClipPlane;
            if (!IsProjectable(a, near, far) || !IsProjectable(b, near, far) ||
                !IsProjectable(c, near, far))
                return false;

            if (a.x < 0f || a.x > 1f || a.y < 0f || a.y > 1f ||
                b.x < 0f || b.x > 1f || b.y < 0f || b.y > 1f ||
                c.x < 0f || c.x > 1f || c.y < 0f || c.y > 1f)
                return false;

            Vector2 pa = new Vector2(a.x * Width, a.y * Height);
            Vector2 pb = new Vector2(b.x * Width, b.y * Height);
            Vector2 pc = new Vector2(c.x * Width, c.y * Height);
            float signedArea = Cross(pb - pa, pc - pa);

            // Unity's default Cull Back treats clockwise projected winding as
            // front-facing. Viewport Y increases upward, so clockwise is < 0.
            if (!(signedArea < -TriangleAreaEpsilon))
                return false;

            float minimumX = Mathf.Min(pa.x, Mathf.Min(pb.x, pc.x));
            float maximumX = Mathf.Max(pa.x, Mathf.Max(pb.x, pc.x));
            float minimumY = Mathf.Min(pa.y, Mathf.Min(pb.y, pc.y));
            float maximumY = Mathf.Max(pa.y, Mathf.Max(pb.y, pc.y));
            int firstX = Mathf.Clamp(Mathf.FloorToInt(minimumX), 0, Width - 1);
            int lastX = Mathf.Clamp(Mathf.FloorToInt(maximumX), 0, Width - 1);
            int firstY = Mathf.Clamp(Mathf.FloorToInt(minimumY), 0, Height - 1);
            int lastY = Mathf.Clamp(Mathf.FloorToInt(maximumY), 0, Height - 1);
            float conservativeFarDepth = Mathf.Max(a.z, Mathf.Max(b.z, c.z));
            conservativeFarDepth += Mathf.Max(0.02f, conservativeFarDepth * 0.0005f);

            for (int y = firstY; y <= lastY; y++)
            {
                for (int x = firstX; x <= lastX; x++)
                {
                    if (!TriangleContainsCell(pa, pb, pc, x, y))
                        continue;

                    int index = y * Width + x;
                    if (sourceGroup[index] == 0)
                        coveredCellCount++;
                    if (conservativeFarDepth < farDepth[index])
                    {
                        farDepth[index] = conservativeFarDepth;
                        sourceGroup[index] = groupId;
                        newlyCoveredCells++;
                    }
                }
            }
            return true;
        }

        /// <summary>
        /// Returns true only when every conservatively relevant cell is fully
        /// proven by a different group at a safely nearer depth.
        /// </summary>
        public bool IsBoundsCompletelyOccluded(
            Camera camera,
            Bounds bounds,
            int targetGroupId,
            out int selfProofRejects)
        {
            selfProofRejects = 0;
            if (camera == null || targetGroupId == 0 || !IsFinite(bounds) ||
                bounds.extents.x < 0f || bounds.extents.y < 0f || bounds.extents.z < 0f)
                return false;

            Matrix4x4 worldToCamera = camera.worldToCameraMatrix;
            float minimumDepth = float.PositiveInfinity;
            float minimumX = float.PositiveInfinity;
            float minimumY = float.PositiveInfinity;
            float maximumX = float.NegativeInfinity;
            float maximumY = float.NegativeInfinity;
            Vector3 center = bounds.center;
            Vector3 extents = bounds.extents;

            for (int corner = 0; corner < 8; corner++)
            {
                Vector3 point = center + new Vector3(
                    (corner & 1) == 0 ? -extents.x : extents.x,
                    (corner & 2) == 0 ? -extents.y : extents.y,
                    (corner & 4) == 0 ? -extents.z : extents.z);
                Vector3 viewPoint = worldToCamera.MultiplyPoint3x4(point);
                float depth = -viewPoint.z;
                Vector3 projected = camera.WorldToViewportPoint(point);
                if (!IsFinite(projected) || !IsFinite(depth) ||
                    depth <= camera.nearClipPlane + NearSafety ||
                    depth > camera.farClipPlane ||
                    projected.x < 0f || projected.x > 1f ||
                    projected.y < 0f || projected.y > 1f)
                    return false;

                minimumDepth = Mathf.Min(minimumDepth, depth);
                minimumX = Mathf.Min(minimumX, projected.x);
                minimumY = Mathf.Min(minimumY, projected.y);
                maximumX = Mathf.Max(maximumX, projected.x);
                maximumY = Mathf.Max(maximumY, projected.y);
            }

            if (!IsFinite(minimumDepth) || minimumX > maximumX || minimumY > maximumY)
                return false;

            // One-cell expansion deliberately includes cells touched at an
            // exact projected edge. Viewport-edge targets fail visible.
            int firstX = Mathf.FloorToInt(minimumX * Width) - 1;
            int lastX = Mathf.FloorToInt(maximumX * Width);
            int firstY = Mathf.FloorToInt(minimumY * Height) - 1;
            int lastY = Mathf.FloorToInt(maximumY * Height);
            if (firstX < 0 || firstY < 0 || lastX >= Width || lastY >= Height)
                return false;

            for (int y = firstY; y <= lastY; y++)
            {
                for (int x = firstX; x <= lastX; x++)
                {
                    int index = y * Width + x;
                    int proofGroup = sourceGroup[index];
                    if (proofGroup == targetGroupId)
                    {
                        selfProofRejects++;
                        return false;
                    }
                    if (proofGroup == 0 || !(farDepth[index] + DepthSeparation < minimumDepth))
                        return false;
                }
            }
            return true;
        }

        private bool TriangleContainsCell(Vector2 a, Vector2 b, Vector2 c, int x, int y)
        {
            return ContainsInset(a, b, c, x, y) &&
                ContainsInset(a, b, c, x + 1f, y) &&
                ContainsInset(a, b, c, x + 1f, y + 1f) &&
                ContainsInset(a, b, c, x, y + 1f);
        }

        private static bool ContainsInset(Vector2 a, Vector2 b, Vector2 c, float x, float y)
        {
            Vector2 p = new Vector2(x, y);
            return Cross(b - a, p - a) <= -CellInsetEpsilon &&
                Cross(c - b, p - b) <= -CellInsetEpsilon &&
                Cross(a - c, p - c) <= -CellInsetEpsilon;
        }

        private static float Cross(Vector2 a, Vector2 b)
        {
            return a.x * b.y - a.y * b.x;
        }

        private static bool IsProjectable(Vector3 value, float near, float far)
        {
            return IsFinite(value) && value.z > near && value.z < far;
        }

        private static bool IsFinite(Bounds value)
        {
            return IsFinite(value.center) && IsFinite(value.extents);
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

    /// <summary>
    /// Bounded front-to-back provider. It builds one unpublished 64x48 proof
    /// epoch in place, and publishes only after every eligible group is done.
    /// </summary>
    public sealed class PortableRuntimeV2SoftwareOcclusionProvider :
        IPortableRuntimeV2VisibilityProvider,
        IPortableRuntimeV2VisibilityProviderLifecycle
    {
        public const int MaximumGroups = PortableRuntimeV2VisibilityManagerSettings.MaximumCapacity;
        public const int MaximumSourceTriangles = 65536;
        public const int MaximumTrianglesPerGroup = 8192;
        public const int MaximumSourceVerticesPerGroup = 65535;
        public const int MaximumIndicesPerSubmesh = 196608;
        public const int MaximumIndicesPerGroup = MaximumTrianglesPerGroup * 3;
        public const int MaximumSubmeshes = 128;

        private struct GroupEntry
        {
            public IPortableRuntimeV2VisibilityGroup Group;
            public Triangle[] Triangles;
            public Material[] CachedMaterials;
            public Shader[] CachedShaders;
            public Texture[] CachedMainTextures;
            public bool[] CertifiedMaterialSlots;

            public MeshRenderer CachedRenderer;
            public Mesh CachedMesh;
            public Matrix4x4 BuildMatrix;
            public Bounds BuildBounds;
            public float NearestDepth;
            public int GroupId;
            public int BuildLayer;
            public bool BuildForceRenderingOff;
            public bool BuildCameraCullsLayer;
            public bool BuildSourceCurrentlyRendered;
            public int TriangleCount;
            public int CertifiedSubmeshes;
            public PortableRuntimeV2VisibilityState BuiltState;
            public bool SourceDirty;
            public bool SourceCached;
            public bool Candidate;
            public bool UseAsOccluder;
            public bool ProviderOwnsVisibilityLease;
            public bool Suspended;
        }

        private struct Triangle
        {
            public Vector3 A;
            public Vector3 B;
            public Vector3 C;
        }

        private enum BuildPhase : byte
        {
            Idle = 0,
            Collect = 1,
            Sort = 2,
            Process = 3,
        }

        private static readonly List<Material> MaterialScratch = new List<Material>(MaximumSubmeshes);
        private static readonly List<Vector3> VertexScratch = new List<Vector3>(MaximumSourceVerticesPerGroup);
        private static readonly List<int> IndexScratch = new List<int>(MaximumIndicesPerGroup);
        private static readonly List<Material> ProofMaterialScratch = new List<Material>(MaximumSubmeshes);
        private static readonly ShaderTagId RenderTypeTag = new ShaderTagId("RenderType");
        private static readonly ShaderTagId OpaqueTag = new ShaderTagId("Opaque");
        private static readonly List<Triangle> TriangleScratch = new List<Triangle>(MaximumTrianglesPerGroup);

        private readonly GroupEntry[] entries = new GroupEntry[MaximumGroups];
        private readonly int[] orderedEntries = new int[MaximumGroups];
        private readonly PortableRuntimeV2SoftwareOcclusionBuffer buffer =
            new PortableRuntimeV2SoftwareOcclusionBuffer();

        private int groupCount;
        private int totalCachedTriangles;
        private int collectCursor;
        private int collectedCount;
        private int processCursor;
        private int currentEntryIndex = -1;
        private int currentTriangleIndex;
        private int remainingDirtyGroups;
        private bool building;
        private bool published;
        private BuildPhase phase;
        private Camera buildCamera;
        private int buildCameraId;
        private Matrix4x4 buildView;
        private Matrix4x4 buildProjection;
        private Rect buildPixelRect;
        private float buildNear;
        private float buildFar;
        private int buildCullingMask;
        private float buildStartTime;
        private PortableRuntimeV2SoftwareOcclusionStatistics statistics;

        public bool HasPublishedProof { get { return published; } }
        public int RegisteredGroupCount { get { return groupCount; } }
        public PortableRuntimeV2SoftwareOcclusionStatistics Statistics { get { return statistics; } }

        public static bool IsCertifiedOpaqueMaterial(Material material)
        {
            if (material == null || material.shader == null || !material.shader.isSupported)
                return false;

            string shaderName = material.shader.name;
            bool knownShader = string.Equals(shaderName,
                    "Portable Runtime V2/RK3326/Default", StringComparison.Ordinal) ||
                string.Equals(shaderName,
                    "Portable Runtime V2/RK3326/ExteriorH1Opaque", StringComparison.Ordinal);
            if (!knownShader || material.shader.renderQueue != (int)RenderQueue.Geometry)
                return false;

            string renderType = material.GetTag("RenderType", false, string.Empty);
            if (!string.Equals(renderType, "Opaque", StringComparison.Ordinal) ||
                (material.renderQueue != -1 && material.renderQueue != (int)RenderQueue.Geometry) ||
                material.passCount != 1 || !material.GetShaderPassEnabled("FORWARD"))
                return false;

            string[] keywords = material.shaderKeywords;
            if (keywords == null || keywords.Length != 0)
                return false;
            if (!material.HasProperty("_Color") || material.color.a < 0.999f ||
                !material.HasProperty("_MainTex") || material.mainTexture == null ||
                material.mainTextureScale != Vector2.one || material.mainTextureOffset != Vector2.zero)
                return false;

            if (string.Equals(shaderName, "Portable Runtime V2/RK3326/Default", StringComparison.Ordinal))
            {
                if (!material.HasProperty("_EmissionColor"))
                    return false;
                Color emission = material.GetColor("_EmissionColor");
                if (emission.r != 0f || emission.g != 0f || emission.b != 0f)
                    return false;
            }

            return true;
        }

        public void OnGroupRegistered(IPortableRuntimeV2VisibilityGroup group)
        {
            if (ReferenceEquals(group, null))
                return;
            int index = FindEntry(group);
            if (index < 0)
            {
                index = FindFreeEntry();
                if (index < 0)
                    return;
                groupCount++;
            }
            ReleaseSourceCache(index);
            entries[index] = new GroupEntry
            {
                Group = group,
                SourceDirty = true,
                BuiltState = PortableRuntimeV2VisibilityState.Unknown,
                GroupId = GetGroupId(group),
            };
        }

        public void OnGroupUnregistered(IPortableRuntimeV2VisibilityGroup group)
        {
            int index = FindEntry(group);
            if (index < 0)
                return;
            ReleaseSourceCache(index);
            entries[index] = default(GroupEntry);
            groupCount--;
        }

        public void OnGroupSuspended(IPortableRuntimeV2VisibilityGroup group)
        {
            int index = FindEntry(group);
            if (index < 0)
                return;
            ReleaseSourceCache(index);
            entries[index].SourceDirty = true;
            entries[index].Suspended = true;
            entries[index].BuiltState = PortableRuntimeV2VisibilityState.Unknown;
        }

public void OnGroupVisibilityLeaseChanged(IPortableRuntimeV2VisibilityGroup group, bool suppressed)
        {
            int index = FindEntry(group);
            if (index < 0)
                return;
            entries[index].ProviderOwnsVisibilityLease = suppressed && published &&
                entries[index].BuiltState == PortableRuntimeV2VisibilityState.Occluded;
        }


        public void InvalidateProof()
        {
            published = false;
            building = false;
            phase = BuildPhase.Idle;
            buildCamera = null;
            currentEntryIndex = -1;
            currentTriangleIndex = 0;
            collectCursor = 0;
            collectedCount = 0;
            processCursor = 0;
            statistics = default(PortableRuntimeV2SoftwareOcclusionStatistics);
            statistics.RegisteredGroups = groupCount;
            buffer.Clear();
            for (int i = 0; i < entries.Length; i++)
            {
                if (ReferenceEquals(entries[i].Group, null))
                    continue;
                entries[i].Candidate = false;
                entries[i].UseAsOccluder = false;
                entries[i].ProviderOwnsVisibilityLease = false;
                entries[i].BuiltState = PortableRuntimeV2VisibilityState.Unknown;
            }
        }

        public void AdvanceBuild(Camera camera, int groupBudget, int triangleBudget)
        {
            if (published || camera == null || groupBudget < 1 || triangleBudget < 1)
                return;

            if (!building)
                BeginBuild(camera);
            if (!CameraMatchesBuild(camera))
            {
                InvalidateProof();
                return;
            }
            statistics.BuildFrames++;

            int captures = 0;
            remainingDirtyGroups = 0;
            for (int i = 0; i < entries.Length; i++)
            {
                if (ReferenceEquals(entries[i].Group, null) || entries[i].Suspended ||
                    !entries[i].SourceDirty)
                    continue;
                if (captures >= 2)
                {
                    remainingDirtyGroups++;
                    continue;
                }
                RefreshSourceCache(i);
                captures++;
            }
            statistics.SourceOccluderTriangles = totalCachedTriangles;
            if (remainingDirtyGroups > 0)
                return;

            if (phase == BuildPhase.Collect)
            {
                int processedGroups = 0;
                while (collectCursor < entries.Length && processedGroups < groupBudget)
                {
                    int index = collectCursor++;
                    GroupEntry entry = entries[index];
                    if (ReferenceEquals(entry.Group, null) || entry.Suspended)
                        continue;
                    processedGroups++;
                    CollectGroup(index, camera);
                    if (!building)
                        return;
                }
                if (collectCursor < entries.Length)
                    return;
                SortCollectedEntries();
                phase = BuildPhase.Process;
            }

            int groupsProcessed = 0;
            int trianglesProcessed = 0;
            while (processCursor < collectedCount && groupsProcessed < groupBudget)
            {
                if (currentEntryIndex < 0)
                {
                    currentEntryIndex = orderedEntries[processCursor];
                    currentTriangleIndex = 0;
                    GroupEntry entry = entries[currentEntryIndex];
                    int selfRejects;
                    bool hidden = buffer.IsBoundsCompletelyOccluded(
                        camera,
                        entry.BuildBounds,
                        entry.GroupId,
                        out selfRejects);
                    statistics.SelfProofRejects += selfRejects;
                    entry.BuiltState = hidden
                        ? PortableRuntimeV2VisibilityState.Occluded
                        : PortableRuntimeV2VisibilityState.Visible;
                    entries[currentEntryIndex] = entry;
                    if (hidden || !entry.UseAsOccluder || entry.TriangleCount <= 0)
                    {
                        processCursor++;
                        currentEntryIndex = -1;
                        groupsProcessed++;
                        continue;
                    }
                }

                GroupEntry current = entries[currentEntryIndex];
                int remaining = current.TriangleCount - currentTriangleIndex;
                int take = Mathf.Min(remaining, triangleBudget - trianglesProcessed);
                if (take <= 0)
                    return;
                for (int triangleOffset = 0; triangleOffset < take; triangleOffset++)
                {
                    Triangle triangle = current.Triangles[currentTriangleIndex++];
                    Vector3 worldA = current.BuildMatrix.MultiplyPoint3x4(triangle.A);
                    Vector3 worldB = current.BuildMatrix.MultiplyPoint3x4(triangle.B);
                    Vector3 worldC = current.BuildMatrix.MultiplyPoint3x4(triangle.C);
                    int newlyCovered;
                    if (buffer.RasterizeTriangle(
                            camera, worldA, worldB, worldC, current.GroupId, out newlyCovered))
                        statistics.RasterizedTriangles++;
                    else
                        statistics.RejectedTriangles++;
                    statistics.CoveredCells = buffer.CoveredCellCount;
                }
                trianglesProcessed += take;
                if (currentTriangleIndex < current.TriangleCount)
                    return;

                processCursor++;
                currentEntryIndex = -1;
                groupsProcessed++;
            }

            if (processCursor >= collectedCount)
            {
                published = true;
                building = false;
                phase = BuildPhase.Idle;
                statistics.Published = true;
                statistics.BuildMilliseconds = Mathf.Max(0f,
                    (Time.realtimeSinceStartup - buildStartTime) * 1000f);
            }
        }

public bool IsProofReady(Camera camera)
{
    if (!published || camera == null || !CameraMatchesBuild(camera))
        return false;

    for (int i = 0; i < entries.Length; i++)
    {
        GroupEntry entry = entries[i];
        if (ReferenceEquals(entry.Group, null) || entry.Suspended || !entry.Candidate)
            continue;
        if (!IsGroupAlive(entry.Group))
            return false;

        Bounds bounds;
        if (!entry.Group.TryGetVisibilityBounds(out bounds) ||
            !BoundsExactlyEqual(bounds, entry.BuildBounds))
            return false;

        IPortableRuntimeV2StaticGeometryVisibilityGroup sourceGroup =
            entry.Group as IPortableRuntimeV2StaticGeometryVisibilityGroup;
        if (sourceGroup == null)
            continue;

        MeshRenderer renderer;
        Mesh mesh;
        Matrix4x4 localToWorld;
        bool currentlyRendered;
        if (!sourceGroup.TryGetStaticOccluderSource(
                out renderer, out mesh, out localToWorld, out currentlyRendered))
            return false;
        if (renderer != entry.CachedRenderer || mesh != entry.CachedMesh)
        {
            entry.SourceDirty = true;
            entries[i] = entry;
            return false;
        }
        if (!MatrixExactlyEqual(localToWorld, entry.BuildMatrix) || renderer == null)
            return false;

        int currentLayer = renderer.gameObject.layer;
        bool cameraCullsLayer = IsCameraRenderingLayer(camera, currentLayer);
        if (currentLayer != entry.BuildLayer ||
            renderer.forceRenderingOff != entry.BuildForceRenderingOff ||
            cameraCullsLayer != entry.BuildCameraCullsLayer)
            return false;

        bool ownOcclusionLease = entry.ProviderOwnsVisibilityLease &&
            entry.BuiltState == PortableRuntimeV2VisibilityState.Occluded &&
            HasSuppressedRenderer(entry.Group);
        bool expectedRendered = entry.BuildSourceCurrentlyRendered && !ownOcclusionLease;
        if (currentlyRendered != expectedRendered)
            return false;

        if (!entry.UseAsOccluder)
            continue;
        if (!entry.BuildCameraCullsLayer || entry.BuildForceRenderingOff)
            return false;
        if (!HasCertifiedMaterialState(entry, renderer, mesh))
        {
            entry.SourceDirty = true;
            entries[i] = entry;
            return false;
        }
    }
    return true;
}

private static bool IsCameraRenderingLayer(Camera camera, int layer)
        {
            return camera != null && layer >= 0 && layer < 32 &&
                (camera.cullingMask & (1 << layer)) != 0;
        }

        private static bool HasSuppressedRenderer(IPortableRuntimeV2VisibilityGroup group)
        {
            try
            {
                return !ReferenceEquals(group, null) && group.VisibilitySuppressedRendererCount > 0;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static bool HasCertifiedMaterialState(
            GroupEntry entry,
            MeshRenderer renderer,
            Mesh mesh)
        {
            if (renderer == null || mesh == null || renderer.HasPropertyBlock() ||
                entry.CachedMaterials == null || entry.CachedShaders == null ||
                entry.CachedMainTextures == null || entry.CertifiedMaterialSlots == null ||
                mesh.subMeshCount != entry.CachedMaterials.Length ||
                entry.CachedShaders.Length != entry.CachedMaterials.Length ||
                entry.CachedMainTextures.Length != entry.CachedMaterials.Length ||
                entry.CertifiedMaterialSlots.Length != entry.CachedMaterials.Length)
                return false;

            ProofMaterialScratch.Clear();
            renderer.GetSharedMaterials(ProofMaterialScratch);
            if (ProofMaterialScratch.Count != entry.CachedMaterials.Length)
                return false;

            for (int i = 0; i < ProofMaterialScratch.Count; i++)
            {
                Material material = ProofMaterialScratch[i];
                if (!ReferenceEquals(material, entry.CachedMaterials[i]) ||
                    material == null || material.shader != entry.CachedShaders[i] ||
                    material.mainTexture != entry.CachedMainTextures[i])
                    return false;
                if (entry.CertifiedMaterialSlots[i] &&
                    !IsCertifiedOpaqueMaterialCurrent(material))
                    return false;
            }
            return true;
        }

        private static bool IsCertifiedOpaqueMaterialCurrent(Material material)
        {
            if (material == null || material.shader == null || !material.shader.isSupported ||
                material.shader.renderQueue != (int)RenderQueue.Geometry ||
                !material.shader.FindSubshaderTagValue(0, RenderTypeTag).Equals(OpaqueTag) ||
                (material.renderQueue != -1 && material.renderQueue != (int)RenderQueue.Geometry) ||
                material.passCount != 1 || !material.GetShaderPassEnabled("FORWARD") ||
                !material.HasProperty("_Color") || material.color.a < 0.999f ||
                !material.HasProperty("_MainTex") || material.mainTexture == null ||
                material.mainTextureScale != Vector2.one ||
                material.mainTextureOffset != Vector2.zero)
                return false;

            // These exact RK shaders compile only vertex-light, fog, and (for
            // Default) emission variants. None changes alpha test, blending,
            // culling, or depth writes. Still reject known transparency/cutout
            // keywords in case a shader variant is added later.
            if (material.IsKeywordEnabled("_ALPHATEST_ON") ||
                material.IsKeywordEnabled("_ALPHABLEND_ON") ||
                material.IsKeywordEnabled("_ALPHAPREMULTIPLY_ON") ||
                material.IsKeywordEnabled("_ALPHAMODULATE_ON") ||
                material.IsKeywordEnabled("_SURFACE_TYPE_TRANSPARENT"))
                return false;

            if (material.HasProperty("_EmissionColor"))
            {
                Color emission = material.GetColor("_EmissionColor");
                if (emission.r != 0f || emission.g != 0f || emission.b != 0f)
                    return false;
            }
            return true;
        }


        public bool TryEvaluate(
            IPortableRuntimeV2VisibilityGroup group,
            Bounds worldBounds,
            Camera camera,
            out PortableRuntimeV2VisibilityState state)
        {
            state = PortableRuntimeV2VisibilityState.Unknown;
            if (!published || camera == null || !CameraMatchesBuild(camera))
                return false;
            int index = FindEntry(group);
            if (index < 0 || !BoundsExactlyEqual(worldBounds, entries[index].BuildBounds))
                return false;
            state = entries[index].BuiltState;
            return state == PortableRuntimeV2VisibilityState.Visible ||
                state == PortableRuntimeV2VisibilityState.Occluded;
        }

        private void BeginBuild(Camera camera)
        {
            building = true;
            published = false;
            phase = BuildPhase.Collect;
            buildCamera = camera;
            buildCameraId = camera.GetInstanceID();
            buildView = camera.worldToCameraMatrix;
            buildProjection = camera.projectionMatrix;
            buildPixelRect = camera.pixelRect;
            buildNear = camera.nearClipPlane;
            buildFar = camera.farClipPlane;
            buildCullingMask = camera.cullingMask;
            buildStartTime = Time.realtimeSinceStartup;
            collectCursor = 0;
            collectedCount = 0;
            processCursor = 0;
            currentEntryIndex = -1;
            currentTriangleIndex = 0;
            statistics = default(PortableRuntimeV2SoftwareOcclusionStatistics);
            statistics.RegisteredGroups = groupCount;
            statistics.SourceOccluderTriangles = totalCachedTriangles;
            buffer.Clear();
        }

private void CollectGroup(int index, Camera camera)
{
    GroupEntry entry = entries[index];
    entry.Candidate = false;
    entry.UseAsOccluder = false;
    entry.BuiltState = PortableRuntimeV2VisibilityState.Visible;
    if (!IsGroupAlive(entry.Group))
    {
        entries[index] = entry;
        return;
    }

    Bounds bounds;
    if (!entry.Group.TryGetVisibilityBounds(out bounds) || !IsFinite(bounds))
    {
        entries[index] = entry;
        return;
    }
    entry.BuildBounds = bounds;
    entry.NearestDepth = GetNearestDepth(camera.worldToCameraMatrix, bounds);
    entry.Candidate = IsFinite(entry.NearestDepth);

    IPortableRuntimeV2StaticGeometryVisibilityGroup sourceGroup =
        entry.Group as IPortableRuntimeV2StaticGeometryVisibilityGroup;
    if (sourceGroup != null)
    {
        MeshRenderer renderer;
        Mesh mesh;
        Matrix4x4 localToWorld;
        bool currentlyRendered;
        if (!sourceGroup.TryGetStaticOccluderSource(
                out renderer, out mesh, out localToWorld, out currentlyRendered))
        {
            entry.Candidate = false;
            entries[index] = entry;
            return;
        }
        if (renderer != entry.CachedRenderer || mesh != entry.CachedMesh)
        {
            entry.SourceDirty = true;
            entries[index] = entry;
            InvalidateProof();
            return;
        }
        if (renderer == null)
        {
            entry.Candidate = false;
            entries[index] = entry;
            return;
        }

        entry.BuildMatrix = localToWorld;
        entry.BuildLayer = renderer.gameObject.layer;
        entry.BuildForceRenderingOff = renderer.forceRenderingOff;
        entry.BuildCameraCullsLayer = IsCameraRenderingLayer(camera, entry.BuildLayer);
        entry.BuildSourceCurrentlyRendered = currentlyRendered;
        entry.UseAsOccluder = currentlyRendered && !entry.BuildForceRenderingOff &&
            entry.BuildCameraCullsLayer && entry.TriangleCount > 0 &&
            entry.Triangles != null && entry.SourceCached;
        if (entry.UseAsOccluder)
            statistics.ActiveOccluderGroups++;
        statistics.CertifiedOpaqueSubmeshes += entry.CertifiedSubmeshes;
    }

    if (entry.Candidate)
        orderedEntries[collectedCount++] = index;
    entries[index] = entry;
}

        private void SortCollectedEntries()
        {
            // Shell sort has a fixed upper bound and needs no comparer/delegate
            // or transient array allocation.
            for (int gap = collectedCount / 2; gap > 0; gap /= 2)
            {
                for (int i = gap; i < collectedCount; i++)
                {
                    int value = orderedEntries[i];
                    float depth = entries[value].NearestDepth;
                    int j = i;
                    while (j >= gap && entries[orderedEntries[j - gap]].NearestDepth > depth)
                    {
                        orderedEntries[j] = orderedEntries[j - gap];
                        j -= gap;
                    }
                    orderedEntries[j] = value;
                }
            }
        }

private void RefreshSourceCache(int index)
{
    GroupEntry entry = entries[index];
    ReleaseSourceCache(index);
    entry = entries[index];
    entry.SourceDirty = false;
    entry.SourceCached = true;
    entry.CertifiedSubmeshes = 0;
    entry.TriangleCount = 0;
    entry.Triangles = null;
    IPortableRuntimeV2StaticGeometryVisibilityGroup sourceGroup =
        entry.Group as IPortableRuntimeV2StaticGeometryVisibilityGroup;
    if (sourceGroup == null)
    {
        entries[index] = entry;
        return;
    }

    MeshRenderer renderer;
    Mesh mesh;
    Matrix4x4 localToWorld;
    bool currentlyRendered;
    try
    {
        if (!sourceGroup.TryGetStaticOccluderSource(
                out renderer, out mesh, out localToWorld, out currentlyRendered))
        {
            entries[index] = entry;
            return;
        }
        entry.CachedRenderer = renderer;
        entry.CachedMesh = mesh;
        if (renderer == null || mesh == null || !mesh.isReadable ||
            renderer.HasPropertyBlock() || mesh.vertexCount < 3 ||
            mesh.vertexCount > MaximumSourceVerticesPerGroup ||
            mesh.subMeshCount < 1 || mesh.subMeshCount > MaximumSubmeshes ||
            mesh.blendShapeCount != 0)
        {
            entries[index] = entry;
            return;
        }

        MaterialScratch.Clear();
        renderer.GetSharedMaterials(MaterialScratch);
        if (MaterialScratch.Count != mesh.subMeshCount)
        {
            entries[index] = entry;
            return;
        }

        int submeshCount = mesh.subMeshCount;
        entry.CachedMaterials = new Material[submeshCount];
        entry.CachedShaders = new Shader[submeshCount];
        entry.CachedMainTextures = new Texture[submeshCount];
        entry.CertifiedMaterialSlots = new bool[submeshCount];
        for (int submesh = 0; submesh < submeshCount; submesh++)
        {
            Material material = MaterialScratch[submesh];
            entry.CachedMaterials[submesh] = material;
            entry.CachedShaders[submesh] = material != null ? material.shader : null;
            entry.CachedMainTextures[submesh] = material != null ? material.mainTexture : null;
        }

        VertexScratch.Clear();
        mesh.GetVertices(VertexScratch);
        if (VertexScratch.Count != mesh.vertexCount)
        {
            entries[index] = entry;
            return;
        }

        TriangleScratch.Clear();
        int copiedIndices = 0;
        for (int submesh = 0; submesh < submeshCount; submesh++)
        {
            Material material = MaterialScratch[submesh];
            if (!IsCertifiedOpaqueMaterial(material) ||
                mesh.GetTopology(submesh) != MeshTopology.Triangles)
                continue;

            int remainingGroupIndices = MaximumIndicesPerGroup - copiedIndices;
            int remainingTriangleCapacity = MaximumTrianglesPerGroup - TriangleScratch.Count;
            int remainingCopyCapacity = Mathf.Min(
                MaximumIndicesPerSubmesh,
                Mathf.Min(remainingGroupIndices, remainingTriangleCapacity * 3));
            if (remainingCopyCapacity < 3)
                break;

            ulong indexCount = mesh.GetIndexCount(submesh);
            if (indexCount < 3 || indexCount > (ulong)remainingCopyCapacity ||
                indexCount % 3 != 0)
                continue;

            IndexScratch.Clear();
            mesh.GetIndices(IndexScratch, submesh, true);
            if (IndexScratch.Count != (int)indexCount ||
                IndexScratch.Count > remainingCopyCapacity ||
                IndexScratch.Count % 3 != 0)
                continue;
            copiedIndices += IndexScratch.Count;

            bool valid = true;
            for (int i = 0; i < IndexScratch.Count; i++)
            {
                int vertex = IndexScratch[i];
                if (vertex < 0 || vertex >= VertexScratch.Count)
                {
                    valid = false;
                    break;
                }
            }
            if (!valid)
                continue;

            int triangleCount = IndexScratch.Count / 3;
            int remainingTriangles = MaximumTrianglesPerGroup - TriangleScratch.Count;
            if (triangleCount > remainingTriangles)
                continue;

            int previousTriangleCount = TriangleScratch.Count;
            for (int i = 0; i < IndexScratch.Count; i += 3)
            {
                Vector3 a = VertexScratch[IndexScratch[i]];
                Vector3 b = VertexScratch[IndexScratch[i + 1]];
                Vector3 c = VertexScratch[IndexScratch[i + 2]];
                if (!IsFinite(a) || !IsFinite(b) || !IsFinite(c))
                    continue;
                TriangleScratch.Add(new Triangle { A = a, B = b, C = c });
            }
            if (TriangleScratch.Count > previousTriangleCount)
            {
                entry.CertifiedMaterialSlots[submesh] = true;
                entry.CertifiedSubmeshes++;
            }
        }

        if (TriangleScratch.Count > 0 &&
            totalCachedTriangles + TriangleScratch.Count <= MaximumSourceTriangles)
        {
            entry.Triangles = TriangleScratch.ToArray();
            entry.TriangleCount = entry.Triangles.Length;
            totalCachedTriangles += entry.TriangleCount;
        }
    }
    catch (Exception)
    {
        entry.Triangles = null;
        entry.TriangleCount = 0;
        entry.CertifiedSubmeshes = 0;
        if (entry.CertifiedMaterialSlots != null)
            Array.Clear(entry.CertifiedMaterialSlots, 0, entry.CertifiedMaterialSlots.Length);
    }
    finally
    {
        MaterialScratch.Clear();
        VertexScratch.Clear();
        IndexScratch.Clear();
        TriangleScratch.Clear();
        entries[index] = entry;
    }
}

private void ReleaseSourceCache(int index)
{
    GroupEntry entry = entries[index];
    totalCachedTriangles -= entry.TriangleCount;
    if (totalCachedTriangles < 0)
        totalCachedTriangles = 0;
    entry.Triangles = null;
    entry.TriangleCount = 0;
    entry.CertifiedSubmeshes = 0;
    entry.CachedRenderer = null;
    entry.CachedMesh = null;
    entry.CachedMaterials = null;
    entry.CachedShaders = null;
    entry.CachedMainTextures = null;
    entry.CertifiedMaterialSlots = null;
    entry.SourceCached = false;
    entry.SourceDirty = false;
    entries[index] = entry;
}

        private bool CameraMatchesBuild(Camera camera)
        {
            if (camera == null || buildCamera == null || camera.GetInstanceID() != buildCameraId ||
                !MatrixExactlyEqual(camera.worldToCameraMatrix, buildView) ||
                !MatrixExactlyEqual(camera.projectionMatrix, buildProjection))
                return false;
            Rect rect = camera.pixelRect;
            return rect.x == buildPixelRect.x && rect.y == buildPixelRect.y &&
                rect.width == buildPixelRect.width && rect.height == buildPixelRect.height &&
                camera.nearClipPlane == buildNear && camera.farClipPlane == buildFar &&
                camera.cullingMask == buildCullingMask;
        }

        private int FindEntry(IPortableRuntimeV2VisibilityGroup group)
        {
            for (int i = 0; i < entries.Length; i++)
            {
                if (ReferenceEquals(entries[i].Group, group))
                    return i;
            }
            return -1;
        }

        private int FindFreeEntry()
        {
            for (int i = 0; i < entries.Length; i++)
            {
                if (ReferenceEquals(entries[i].Group, null))
                    return i;
            }
            return -1;
        }

        private static int GetGroupId(IPortableRuntimeV2VisibilityGroup group)
        {
            IPortableRuntimeV2StaticGeometryVisibilityGroup sourceGroup =
                group as IPortableRuntimeV2StaticGeometryVisibilityGroup;
            if (sourceGroup != null && sourceGroup.StaticGeometryVisibilityId != 0)
                return sourceGroup.StaticGeometryVisibilityId;
            return group.GetHashCode() == 0 ? 1 : group.GetHashCode();
        }

        private static float GetNearestDepth(Matrix4x4 view, Bounds bounds)
        {
            Vector3 center = bounds.center;
            Vector3 extents = bounds.extents;
            float centerDepth = -(view.m20 * center.x + view.m21 * center.y +
                view.m22 * center.z + view.m23);
            float radius = Mathf.Abs(view.m20) * extents.x +
                Mathf.Abs(view.m21) * extents.y + Mathf.Abs(view.m22) * extents.z;
            return centerDepth - radius;
        }

        private static bool IsGroupAlive(IPortableRuntimeV2VisibilityGroup group)
        {
            try
            {
                return !ReferenceEquals(group, null) && group.IsAlive;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static bool BoundsExactlyEqual(Bounds left, Bounds right)
        {
            return left.center.x == right.center.x && left.center.y == right.center.y &&
                left.center.z == right.center.z && left.extents.x == right.extents.x &&
                left.extents.y == right.extents.y && left.extents.z == right.extents.z;
        }

        private static bool MatrixExactlyEqual(Matrix4x4 left, Matrix4x4 right)
        {
            for (int i = 0; i < 16; i++)
            {
                if (left[i] != right[i])
                    return false;
            }
            return true;
        }

        private static bool IsFinite(Bounds value)
        {
            return IsFinite(value.center) && IsFinite(value.extents) &&
                value.extents.x >= 0f && value.extents.y >= 0f && value.extents.z >= 0f;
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
