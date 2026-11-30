#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;
using UnityEngine.Rendering;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    public struct PortableRuntimeV2OcclusionVolumeStatistics
    {
        public int RegisteredGroups;
        public int CertifiedSourceGroups;
        public int SourceOpaqueTriangles;
        public int DerivedOccluderPolygons;
        public int CurrentCameraCandidateOccluders;
        public int CurrentCameraTargetGroups;
        public int VolumeContainmentTests;
        public int ProvenOccludedGroups;
        public int RejectedOrAmbiguousGroups;
        public float CurrentCameraBuildMilliseconds;
        public float EvaluationMilliseconds;
        public long ManagedAllocationBytes;
        public bool CurrentCameraProofReady;
    }

    /// <summary>
    /// Editor feasibility provider. It caches exact certified source triangles,
    /// then constructs conservative current-camera convex shadow volumes from a
    /// bounded set of large, useful triangles. There is no polygon union.
    /// </summary>
    public sealed class PortableRuntimeV2OcclusionVolumeProvider :
        IPortableRuntimeV2VisibilityProvider,
        IPortableRuntimeV2VisibilityProviderLifecycle,
        IPortableRuntimeV2CurrentCameraVisibilityProvider
    {
        private const int MaximumGroups = 512;
        private const int MaximumVerticesPerGroup = 65535;
        private const int MaximumTrianglesPerGroup = 8192;
        private const int MaximumSourceTriangles = 131072;
        private const int MaximumDerivedPolygons = 32768;
        private const int MaximumCurrentCandidates = 256;

        private const int MaximumSubmeshes = 256;
        private const float MinimumWorldDoubleArea = 4f;
        private const float MinimumProjectedDoubleArea = 0.0004f;
        private const float PlaneEpsilon = 0.002f;
        private const float NearSafety = 0.02f;

        private struct LocalTriangle
        {
            public Vector3 A;
            public Vector3 B;
            public Vector3 C;
        }

        private struct GroupEntry
        {
            public IPortableRuntimeV2VisibilityGroup Group;
            public int GroupId;
            public bool Suspended;
            public bool SourceDirty;
            public MeshRenderer Renderer;
            public Mesh Mesh;
            public Material[] Materials;
            public Shader[] Shaders;
            public Texture[] Textures;
            public bool[] CertifiedSlots;
            public LocalTriangle[] Polygons;
            public int OpaqueTriangles;
        }

        private struct Candidate
        {
            public int SourceEntry;
            public int SourceGroupId;
            public Vector3 A;
            public Vector3 B;
            public Vector3 C;
            public Vector3 PlaneNormal;
            public Vector3 Side0;
            public Vector3 Side1;
            public Vector3 Side2;
            public float Score;
        }

        private readonly GroupEntry[] entries = new GroupEntry[MaximumGroups];
        private readonly Candidate[] candidates = new Candidate[MaximumCurrentCandidates];

        private readonly bool[] candidateSourceEntries = new bool[MaximumGroups];


        private readonly Plane[] frustumPlanes = new Plane[6];
        private readonly List<Vector3> vertexScratch = new List<Vector3>(4096);
        private readonly List<int> indexScratch = new List<int>(24576);
        private readonly List<Material> materialScratch = new List<Material>(64);
        private readonly List<LocalTriangle> polygonScratch = new List<LocalTriangle>(2048);

        private int groupCount;
        private int totalOpaqueTriangles;
        private int totalDerivedPolygons;
        private int candidateCount;
        private bool published;

        private Camera proofCamera;
        private int proofCameraId;
        private Vector3 proofPosition;
        private Quaternion proofRotation;
        private Matrix4x4 proofView;
        private Matrix4x4 proofProjection;
        private Rect proofPixelRect;
        private float proofNear;
        private float proofFar;
        private int proofCullingMask;
        private PortableRuntimeV2OcclusionVolumeStatistics statistics;

        public bool HasPublishedProof { get { return published; } }
        public int RegisteredGroupCount { get { return groupCount; } }
        public PortableRuntimeV2OcclusionVolumeStatistics Statistics { get { return statistics; } }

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
            ReleaseSource(index);
            entries[index] = new GroupEntry
            {
                Group = group,
                GroupId = GetGroupId(group),
                SourceDirty = true,
            };
            InvalidateProof();
        }

        public void OnGroupUnregistered(IPortableRuntimeV2VisibilityGroup group)
        {
            int index = FindEntry(group);
            if (index < 0)
                return;
            ReleaseSource(index);
            entries[index] = default(GroupEntry);
            groupCount--;
            InvalidateProof();
        }

        public void OnGroupSuspended(IPortableRuntimeV2VisibilityGroup group)
        {
            int index = FindEntry(group);
            if (index < 0)
                return;
            ReleaseSource(index);
            GroupEntry entry = entries[index];
            entry.Suspended = true;
            entry.SourceDirty = true;
            entries[index] = entry;
            InvalidateProof();
        }

        public void OnGroupVisibilityLeaseChanged(
            IPortableRuntimeV2VisibilityGroup group,
            bool suppressed)
        {
        }

        public void InvalidateProof()
        {
            published = false;
            proofCamera = null;
            candidateCount = 0;
            Array.Clear(candidateSourceEntries, 0, candidateSourceEntries.Length);
            statistics = default(PortableRuntimeV2OcclusionVolumeStatistics);
            SynchronizeCensus();
        }

        public void AdvanceBuild(Camera camera, int groupBudget, int triangleBudget)
        {
            if (camera == null)
            {
                InvalidateProof();
                return;
            }
            long allocationStart = GetAllocatedBytes();
            long start = Stopwatch.GetTimestamp();
            int captures = 0;
            bool dirtyRemains = false;
            for (int i = 0; i < entries.Length; i++)
            {
                if (ReferenceEquals(entries[i].Group, null) || entries[i].Suspended ||
                    !entries[i].SourceDirty)
                    continue;
                if (captures >= 2)
                {
                    dirtyRemains = true;
                    continue;
                }
                RefreshSource(i);
                captures++;
            }
            if (dirtyRemains)
            {
                published = false;
                SynchronizeCensus();
                return;
            }
            BuildCurrentCameraCandidates(camera);
            statistics.CurrentCameraBuildMilliseconds = ElapsedMilliseconds(start);
            statistics.ManagedAllocationBytes +=
                Math.Max(0L, GetAllocatedBytes() - allocationStart);
        }

        public bool IsProofReady(Camera camera)
        {
            if (!published || !CameraMatches(camera))
                return false;
            for (int i = 0; i < candidateCount; i++)
            {
                if (!ValidateCurrentSource(candidates[i].SourceEntry, camera, true))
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
            if (!published || !CameraMatches(camera) || !IsFinite(worldBounds))
                return false;
            int entryIndex = FindEntry(group);
            if (entryIndex < 0)
                return false;
            statistics.CurrentCameraTargetGroups++;
            if (candidateSourceEntries[entryIndex])
            {
                state = PortableRuntimeV2VisibilityState.Visible;
                return true;
            }
            if (!GeometryUtility.TestPlanesAABB(frustumPlanes, worldBounds))
            {
                state = PortableRuntimeV2VisibilityState.Visible;
                statistics.RejectedOrAmbiguousGroups++;
                return true;
            }

            long allocationStart = GetAllocatedBytes();
            long start = Stopwatch.GetTimestamp();
            int targetGroupId = entries[entryIndex].GroupId;
            for (int i = 0; i < candidateCount; i++)
            {
                statistics.VolumeContainmentTests++;
                Candidate candidate = candidates[i];
                if (candidate.SourceGroupId == targetGroupId)
                    continue;
                if (ContainsBounds(candidate, worldBounds))
                {
                    state = PortableRuntimeV2VisibilityState.Occluded;
                    statistics.ProvenOccludedGroups++;
                    statistics.EvaluationMilliseconds += ElapsedMilliseconds(start);
                    statistics.ManagedAllocationBytes +=
                        Math.Max(0L, GetAllocatedBytes() - allocationStart);
                    return true;
                }
            }
            statistics.EvaluationMilliseconds += ElapsedMilliseconds(start);
            statistics.ManagedAllocationBytes +=
                Math.Max(0L, GetAllocatedBytes() - allocationStart);
            statistics.RejectedOrAmbiguousGroups++;
            state = PortableRuntimeV2VisibilityState.Visible;
            return true;
        }

        public static bool TryProveBoundsOccluded(
            Vector3 cameraPosition,
            Vector3 a,
            Vector3 b,
            Vector3 c,
            Bounds targetBounds,
            int sourceGroupId,
            int targetGroupId)
        {
            Candidate candidate;
            if (sourceGroupId == 0 || targetGroupId == 0 ||
                sourceGroupId == targetGroupId ||
                !TryCreateCandidate(cameraPosition, a, b, c, sourceGroupId,
                    0, 0f, out candidate) ||
                !IsFinite(targetBounds))
                return false;
            return ContainsBounds(candidate, targetBounds);
        }

        private void BuildCurrentCameraCandidates(Camera camera)
        {
            candidateCount = 0;
            Array.Clear(candidateSourceEntries, 0, candidateSourceEntries.Length);
            GeometryUtility.CalculateFrustumPlanes(camera, frustumPlanes);
            Vector3 cameraPosition = camera.transform.position;

            for (int entryIndex = 0; entryIndex < entries.Length; entryIndex++)
            {
                GroupEntry entry = entries[entryIndex];
                if (ReferenceEquals(entry.Group, null) || entry.Suspended ||
                    entry.Polygons == null || entry.Polygons.Length == 0 ||
                    !ValidateCurrentSource(entryIndex, camera, false))
                    continue;

                Matrix4x4 localToWorld;
                if (!TryGetCurrentMatrix(entry, out localToWorld))
                    continue;
                for (int polygonIndex = 0; polygonIndex < entry.Polygons.Length; polygonIndex++)
                {
                    LocalTriangle polygon = entry.Polygons[polygonIndex];
                    Vector3 a = localToWorld.MultiplyPoint3x4(polygon.A);
                    Vector3 b = localToWorld.MultiplyPoint3x4(polygon.B);
                    Vector3 c = localToWorld.MultiplyPoint3x4(polygon.C);
                    float projectedArea;
                    float nearestDepth;
                    if (!TryGetProjectedUsefulness(camera, a, b, c,
                            out projectedArea, out nearestDepth))
                        continue;

                    Candidate candidate;
                    float score = projectedArea / Mathf.Max(0.25f, nearestDepth);
                    if (!TryCreateCandidate(cameraPosition, a, b, c, entry.GroupId,
                            entryIndex, score, out candidate))
                        continue;
                    AddCandidate(candidate);
                }
            }

            SortCandidates();
            RebuildCandidateSourceEntries();
            CaptureCamera(camera);
            statistics.CurrentCameraCandidateOccluders = candidateCount;
            statistics.CurrentCameraTargetGroups = 0;
            statistics.VolumeContainmentTests = 0;
            statistics.ProvenOccludedGroups = 0;
            statistics.RejectedOrAmbiguousGroups = 0;
            statistics.EvaluationMilliseconds = 0f;
            statistics.ManagedAllocationBytes = 0L;
            statistics.CurrentCameraProofReady = true;
            SynchronizeCensus();
            published = true;

        }
        private void RefreshSource(int index)
        {
            GroupEntry old = entries[index];
            IPortableRuntimeV2VisibilityGroup group = old.Group;
            int groupId = old.GroupId;
            bool suspended = old.Suspended;
            ReleaseSource(index);
            GroupEntry entry = entries[index];
            entry.Group = group;
            entry.GroupId = groupId;
            entry.Suspended = suspended;
            entry.SourceDirty = false;
            entries[index] = entry;

            IPortableRuntimeV2StaticGeometryVisibilityGroup source =
                group as IPortableRuntimeV2StaticGeometryVisibilityGroup;
            if (source == null || suspended)
                return;

            MeshRenderer renderer;
            Mesh mesh;
            Matrix4x4 localToWorld;
            bool sourceCurrentlyRendered;
            try
            {
                if (!source.TryGetStaticOccluderSource(
                        out renderer, out mesh, out localToWorld,
                        out sourceCurrentlyRendered) ||
                    renderer == null || mesh == null || !mesh.isReadable ||
                    renderer.HasPropertyBlock() || mesh.vertexCount < 3 ||
                    mesh.vertexCount > MaximumVerticesPerGroup ||
                    mesh.subMeshCount < 1 || mesh.subMeshCount > MaximumSubmeshes ||
                    mesh.blendShapeCount != 0 || !IsFinite(localToWorld))
                    return;

                materialScratch.Clear();
                renderer.GetSharedMaterials(materialScratch);
                if (materialScratch.Count != mesh.subMeshCount)
                    return;

                entry.Renderer = renderer;
                entry.Mesh = mesh;
                entry.Materials = new Material[mesh.subMeshCount];
                entry.Shaders = new Shader[mesh.subMeshCount];
                entry.Textures = new Texture[mesh.subMeshCount];
                entry.CertifiedSlots = new bool[mesh.subMeshCount];
                for (int i = 0; i < materialScratch.Count; i++)
                {
                    Material material = materialScratch[i];
                    entry.Materials[i] = material;
                    entry.Shaders[i] = material != null ? material.shader : null;
                    entry.Textures[i] = material != null ? material.mainTexture : null;
                }

                vertexScratch.Clear();
                mesh.GetVertices(vertexScratch);
                if (vertexScratch.Count != mesh.vertexCount)
                    return;
                polygonScratch.Clear();
                int opaqueTriangles = 0;

                for (int submesh = 0; submesh < mesh.subMeshCount; submesh++)
                {
                    Material material = materialScratch[submesh];
                    if (!PortableRuntimeV2SoftwareOcclusionProvider.IsCertifiedOpaqueMaterial(material) ||
                        mesh.GetTopology(submesh) != MeshTopology.Triangles)
                        continue;

                    ulong rawIndexCount = mesh.GetIndexCount(submesh);
                    if (rawIndexCount < 3 || rawIndexCount % 3 != 0 ||
                        rawIndexCount > (ulong)(MaximumTrianglesPerGroup * 3))
                        continue;
                    indexScratch.Clear();
                    mesh.GetIndices(indexScratch, submesh, true);
                    if (indexScratch.Count != (int)rawIndexCount ||
                        indexScratch.Count % 3 != 0)
                        continue;
                    int triangleCount = indexScratch.Count / 3;
                    if (opaqueTriangles + triangleCount > MaximumTrianglesPerGroup ||
                        totalOpaqueTriangles + opaqueTriangles + triangleCount >
                            MaximumSourceTriangles)
                        continue;

                    bool validIndices = true;
                    for (int i = 0; i < indexScratch.Count; i++)
                    {
                        if (indexScratch[i] < 0 || indexScratch[i] >= vertexScratch.Count)
                        {
                            validIndices = false;
                            break;
                        }
                    }
                    if (!validIndices)
                        continue;

                    entry.CertifiedSlots[submesh] = true;
                    opaqueTriangles += triangleCount;
                    for (int i = 0; i < indexScratch.Count; i += 3)
                    {
                        Vector3 a = vertexScratch[indexScratch[i]];
                        Vector3 b = vertexScratch[indexScratch[i + 1]];
                        Vector3 c = vertexScratch[indexScratch[i + 2]];
                        if (!IsFinite(a) || !IsFinite(b) || !IsFinite(c))
                            continue;
                        Vector3 worldA = localToWorld.MultiplyPoint3x4(a);
                        Vector3 worldB = localToWorld.MultiplyPoint3x4(b);
                        Vector3 worldC = localToWorld.MultiplyPoint3x4(c);
                        float doubleArea = Vector3.Cross(
                            worldB - worldA, worldC - worldA).magnitude;
                        if (!IsFinite(doubleArea) ||
                            doubleArea < MinimumWorldDoubleArea ||
                            totalDerivedPolygons + polygonScratch.Count >=
                                MaximumDerivedPolygons)
                            continue;
                        polygonScratch.Add(new LocalTriangle { A = a, B = b, C = c });
                    }
                }

                entry.OpaqueTriangles = opaqueTriangles;
                if (polygonScratch.Count > 0)
                    entry.Polygons = polygonScratch.ToArray();
                entries[index] = entry;
                totalOpaqueTriangles += entry.OpaqueTriangles;
                totalDerivedPolygons += entry.Polygons != null
                    ? entry.Polygons.Length
                    : 0;
            }
            catch (Exception)
            {
                ReleaseSource(index);
                GroupEntry failed = entries[index];
                failed.Group = group;
                failed.GroupId = groupId;
                failed.Suspended = suspended;
                failed.SourceDirty = false;
                entries[index] = failed;
            }
        }

        private bool ValidateCurrentSource(int index, Camera camera, bool requireCandidate)
        {
            if (index < 0 || index >= entries.Length)
                return false;
            GroupEntry entry = entries[index];
            if (ReferenceEquals(entry.Group, null) || entry.Suspended ||
                entry.Renderer == null || entry.Mesh == null ||
                (requireCandidate && !candidateSourceEntries[index]) ||
                !IsGroupAlive(entry.Group))
                return false;

            IPortableRuntimeV2StaticGeometryVisibilityGroup source =
                entry.Group as IPortableRuntimeV2StaticGeometryVisibilityGroup;
            MeshRenderer renderer;
            Mesh mesh;
            Matrix4x4 localToWorld;
            bool sourceCurrentlyRendered;
            if (source == null ||
                !source.TryGetStaticOccluderSource(out renderer, out mesh,
                    out localToWorld, out sourceCurrentlyRendered) ||
                renderer != entry.Renderer || mesh != entry.Mesh)
            {
                MarkDirty(index);
                return false;
            }
            if (!sourceCurrentlyRendered || renderer.forceRenderingOff ||
                !renderer.enabled || !renderer.gameObject.activeInHierarchy ||
                renderer.HasPropertyBlock() ||
                (camera.cullingMask & (1 << renderer.gameObject.layer)) == 0 ||
                !IsFinite(localToWorld) || !ValidateMaterials(entry, renderer))
                return false;
            return true;
        }

        private bool ValidateMaterials(GroupEntry entry, MeshRenderer renderer)
        {
            if (entry.Materials == null || entry.CertifiedSlots == null)
                return false;
            materialScratch.Clear();
            renderer.GetSharedMaterials(materialScratch);
            if (materialScratch.Count != entry.Materials.Length)
                return false;
            for (int i = 0; i < materialScratch.Count; i++)
            {
                Material material = materialScratch[i];
                if (!ReferenceEquals(material, entry.Materials[i]) ||
                    material == null || material.shader != entry.Shaders[i] ||
                    material.mainTexture != entry.Textures[i])
                    return false;
                if (entry.CertifiedSlots[i] && !IsStillOpaque(material))
                    return false;
            }
            return true;
        }

        private static bool IsStillOpaque(Material material)
        {
            return PortableRuntimeV2SoftwareOcclusionProvider
                .IsCertifiedOpaqueMaterial(material);
        }

        private bool TryGetCurrentMatrix(GroupEntry entry, out Matrix4x4 matrix)
        {
            matrix = default(Matrix4x4);
            IPortableRuntimeV2StaticGeometryVisibilityGroup source =
                entry.Group as IPortableRuntimeV2StaticGeometryVisibilityGroup;
            MeshRenderer renderer;
            Mesh mesh;
            bool rendered;
            return source != null &&
                source.TryGetStaticOccluderSource(out renderer, out mesh,
                    out matrix, out rendered) &&
                renderer == entry.Renderer && mesh == entry.Mesh && rendered &&
                IsFinite(matrix);
        }

        private static bool TryCreateCandidate(
            Vector3 camera,
            Vector3 a,
            Vector3 b,
            Vector3 c,
            int sourceGroupId,
            int sourceEntry,
            float score,
            out Candidate candidate)
        {
            candidate = default(Candidate);
            if (!IsFinite(camera) || !IsFinite(a) || !IsFinite(b) || !IsFinite(c))
                return false;
            Vector3 normal = Vector3.Cross(b - a, c - a);
            float magnitude = normal.magnitude;
            if (!(magnitude > PlaneEpsilon))
                return false;
            normal /= magnitude;
            if (!(Vector3.Dot(normal, camera - a) > PlaneEpsilon))
                return false;

            Vector3 centroid = (a + b + c) / 3f;
            Vector3 side0 = Vector3.Cross(b - a, camera - a);
            Vector3 side1 = Vector3.Cross(c - b, camera - b);
            Vector3 side2 = Vector3.Cross(a - c, camera - c);
            if (!OrientSide(ref side0, centroid, a) ||
                !OrientSide(ref side1, centroid, b) ||
                !OrientSide(ref side2, centroid, c))
                return false;

            candidate = new Candidate
            {
                SourceEntry = sourceEntry,
                SourceGroupId = sourceGroupId,
                A = a,
                B = b,
                C = c,
                PlaneNormal = normal,
                Side0 = side0,
                Side1 = side1,
                Side2 = side2,
                Score = score,
            };
            return true;
        }

        private static bool OrientSide(ref Vector3 normal, Vector3 inside, Vector3 point)
        {
            float magnitude = normal.magnitude;
            if (!(magnitude > PlaneEpsilon))
                return false;
            normal /= magnitude;
            float sign = Vector3.Dot(normal, inside - point);
            if (Mathf.Abs(sign) <= PlaneEpsilon)
                return false;
            if (sign < 0f)
                normal = -normal;
            return true;
        }
        private static bool ContainsBounds(Candidate candidate, Bounds bounds)
        {
            Vector3 center = bounds.center;
            Vector3 extents = bounds.extents;
            if (extents.x < 0f || extents.y < 0f || extents.z < 0f)
                return false;

            for (int cornerIndex = 0; cornerIndex < 8; cornerIndex++)
            {
                Vector3 point = center + new Vector3(
                    (cornerIndex & 1) == 0 ? -extents.x : extents.x,
                    (cornerIndex & 2) == 0 ? -extents.y : extents.y,
                    (cornerIndex & 4) == 0 ? -extents.z : extents.z);
                if (!(Vector3.Dot(candidate.PlaneNormal, point - candidate.A) < -PlaneEpsilon) ||
                    !(Vector3.Dot(candidate.Side0, point - candidate.A) > PlaneEpsilon) ||
                    !(Vector3.Dot(candidate.Side1, point - candidate.B) > PlaneEpsilon) ||
                    !(Vector3.Dot(candidate.Side2, point - candidate.C) > PlaneEpsilon))
                    return false;
            }
            return true;
        }

        private static bool TryGetProjectedUsefulness(
            Camera camera,
            Vector3 a,
            Vector3 b,
            Vector3 c,
            out float doubleArea,
            out float nearestDepth)
        {
            doubleArea = 0f;
            nearestDepth = 0f;
            Vector3 pa = camera.WorldToViewportPoint(a);
            Vector3 pb = camera.WorldToViewportPoint(b);
            Vector3 pc = camera.WorldToViewportPoint(c);
            float near = camera.nearClipPlane + NearSafety;
            if (!IsFinite(pa) || !IsFinite(pb) || !IsFinite(pc) ||
                pa.z <= near || pb.z <= near || pc.z <= near ||
                pa.z >= camera.farClipPlane || pb.z >= camera.farClipPlane ||
                pc.z >= camera.farClipPlane)
                return false;
            float minimumX = Mathf.Min(pa.x, Mathf.Min(pb.x, pc.x));
            float maximumX = Mathf.Max(pa.x, Mathf.Max(pb.x, pc.x));
            float minimumY = Mathf.Min(pa.y, Mathf.Min(pb.y, pc.y));
            float maximumY = Mathf.Max(pa.y, Mathf.Max(pb.y, pc.y));
            if (maximumX <= 0f || minimumX >= 1f ||
                maximumY <= 0f || minimumY >= 1f)
                return false;
            doubleArea = Mathf.Abs((pb.x - pa.x) * (pc.y - pa.y) -
                (pb.y - pa.y) * (pc.x - pa.x));
            if (!(doubleArea >= MinimumProjectedDoubleArea))
                return false;
            nearestDepth = Mathf.Min(pa.z, Mathf.Min(pb.z, pc.z));
            return true;
        }

        private void AddCandidate(Candidate candidate)
        {
            if (candidateCount < candidates.Length)
            {
                candidates[candidateCount++] = candidate;
                return;
            }
            int weakest = 0;
            for (int i = 1; i < candidateCount; i++)
            {
                if (candidates[i].Score < candidates[weakest].Score)
                    weakest = i;
            }
            if (candidate.Score > candidates[weakest].Score)
                candidates[weakest] = candidate;
        }

        private void SortCandidates()
        {
            for (int i = 1; i < candidateCount; i++)
            {
                Candidate value = candidates[i];
                int j = i - 1;
                while (j >= 0 && candidates[j].Score < value.Score)
                {
                    candidates[j + 1] = candidates[j];
                    j--;
                }
                candidates[j + 1] = value;
            }
        }

        private void RebuildCandidateSourceEntries()
        {
            Array.Clear(candidateSourceEntries, 0, candidateSourceEntries.Length);
            for (int i = 0; i < candidateCount; i++)
            {
                int sourceEntry = candidates[i].SourceEntry;
                if (sourceEntry >= 0 && sourceEntry < candidateSourceEntries.Length)
                    candidateSourceEntries[sourceEntry] = true;
            }
        }

        private void ReleaseSource(int index)
        {
            GroupEntry entry = entries[index];
            totalOpaqueTriangles -= entry.OpaqueTriangles;
            totalDerivedPolygons -= entry.Polygons != null ? entry.Polygons.Length : 0;
            entry.Renderer = null;
            entry.Mesh = null;
            entry.Materials = null;
            entry.Shaders = null;
            entry.Textures = null;
            entry.CertifiedSlots = null;
            entry.Polygons = null;
            entry.OpaqueTriangles = 0;
            entries[index] = entry;
        }

        private void MarkDirty(int index)
        {
            GroupEntry entry = entries[index];
            entry.SourceDirty = true;
            entries[index] = entry;
        }

        private void SynchronizeCensus()
        {
            int certifiedGroups = 0;
            for (int i = 0; i < entries.Length; i++)
            {
                if (!ReferenceEquals(entries[i].Group, null) &&
                    entries[i].OpaqueTriangles > 0)
                    certifiedGroups++;
            }
            statistics.RegisteredGroups = groupCount;
            statistics.CertifiedSourceGroups = certifiedGroups;
            statistics.SourceOpaqueTriangles = totalOpaqueTriangles;
            statistics.DerivedOccluderPolygons = totalDerivedPolygons;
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
            IPortableRuntimeV2StaticGeometryVisibilityGroup source =
                group as IPortableRuntimeV2StaticGeometryVisibilityGroup;
            if (source != null && source.StaticGeometryVisibilityId != 0)
                return source.StaticGeometryVisibilityId;
            return group != null ? group.GetHashCode() : 0;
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

        private void CaptureCamera(Camera camera)
        {
            proofCamera = camera;
            proofCameraId = camera.GetInstanceID();
            proofPosition = camera.transform.position;
            proofRotation = camera.transform.rotation;
            proofView = camera.worldToCameraMatrix;
            proofProjection = camera.projectionMatrix;
            proofPixelRect = camera.pixelRect;
            proofNear = camera.nearClipPlane;
            proofFar = camera.farClipPlane;
            proofCullingMask = camera.cullingMask;
        }

        private bool CameraMatches(Camera camera)
        {
            return camera != null && camera.transform != null &&
                camera == proofCamera && camera.GetInstanceID() == proofCameraId &&
                camera.transform.position == proofPosition &&
                camera.transform.rotation == proofRotation &&
                ExactlyEqual(camera.worldToCameraMatrix, proofView) &&
                ExactlyEqual(camera.projectionMatrix, proofProjection) &&
                camera.pixelRect == proofPixelRect &&
                camera.nearClipPlane == proofNear &&
                camera.farClipPlane == proofFar &&
                camera.cullingMask == proofCullingMask;
        }

        private static bool ExactlyEqual(Matrix4x4 a, Matrix4x4 b)
        {
            for (int i = 0; i < 16; i++)
            {
                if (a[i] != b[i])
                    return false;
            }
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

        private static bool IsFinite(Bounds value)
        {
            return IsFinite(value.center) && IsFinite(value.extents);
        }

        private static bool IsFinite(Matrix4x4 value)
        {
            for (int i = 0; i < 16; i++)
            {
                if (!IsFinite(value[i]))
                    return false;
            }
            return true;
        }

        private static long GetAllocatedBytes()
        {
            return GC.GetAllocatedBytesForCurrentThread();
        }

        private static float ElapsedMilliseconds(long start)
        {
            return (float)((Stopwatch.GetTimestamp() - start) * 1000.0 /
                Stopwatch.Frequency);
        }
    }
}
#endif
