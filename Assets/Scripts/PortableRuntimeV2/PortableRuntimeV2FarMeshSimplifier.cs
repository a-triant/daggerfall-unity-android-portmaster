using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    public sealed class PortableRuntimeV2FarMeshSimplificationResult
    {
        public Mesh Mesh;
        public Vector3[] Vertices;
        public Vector3[] Normals;
        public Color32[] Colors;
        public int[] ColorSourceIndices;
        public int[] Indices;
        public Bounds Bounds;
        public int EdgeCollapses;
        public int BoundaryEdgeCollapses;
        public float MaximumEdgeLength;
        public int TargetTriangles;
        public int TargetTriangleOverrun;
        public float TargetTriangleRatio;
    }

    /// <summary>
    /// Player-compatible extraction of the offline FAR edge-collapse algorithm.
    /// It preserves the offline topology, normal, duplicate-face, bounds, and
    /// target-triangle checks. It does not create a runtime fallback proxy.
    /// </summary>
    public static class PortableRuntimeV2FarMeshSimplifier
    {
        private static long executionCount;
#if UNITY_EDITOR
        private static bool editorPhase124ReuseScratch;
        internal static long Phase124CandidateCollections;
#endif
        // Private to one attempt; never shared between workers or retained RMBs.
        private sealed class CandidateScratch
        {
            public readonly List<int> Affected = new List<int>();
            public readonly HashSet<int> Seen = new HashSet<int>();
            public readonly HashSet<int> Common = new HashSet<int>();
            public readonly HashSet<int> Opposite = new HashSet<int>();
            public readonly Dictionary<FaceKey, int> FaceCounts = new Dictionary<FaceKey, int>();
            public readonly HashSet<FaceKey> Replacements = new HashSet<FaceKey>();
        }

        /// <summary>Process-local count of actual simplifier invocations, including rejected attempts.</summary>
        public static long ExecutionCount { get { return System.Threading.Interlocked.Read(ref executionCount); } }

        private const float PositionWeldTolerance = 0.00005f;
        private const float MaximumNormalDeviationDot = 0.5f;
        private const float MinimumTriangleArea2 = 0.0000001f;

        private sealed class Triangle
        {
            public int A; public int B; public int C;
            public int SourceA; public int SourceB; public int SourceC;
            public bool Alive = true;
        }
        private struct PositionKey : IEquatable<PositionKey>
        {
            public int X; public int Y; public int Z;
            public PositionKey(Vector3 position)
            {
                X = Mathf.RoundToInt(position.x / PositionWeldTolerance);
                Y = Mathf.RoundToInt(position.y / PositionWeldTolerance);
                Z = Mathf.RoundToInt(position.z / PositionWeldTolerance);
            }
            public bool Equals(PositionKey other) { return X == other.X && Y == other.Y && Z == other.Z; }
            public override bool Equals(object obj) { return obj is PositionKey && Equals((PositionKey)obj); }
            public override int GetHashCode() { unchecked { int hash = X; hash = (hash * 397) ^ Y; return (hash * 397) ^ Z; } }
        }
        private struct FaceKey : IEquatable<FaceKey>
        {
            public int A; public int B; public int C;
            public FaceKey(int a, int b, int c)
            {
                if (a > b) Swap(ref a, ref b);
                if (b > c) Swap(ref b, ref c);
                if (a > b) Swap(ref a, ref b);
                A = a; B = b; C = c;
            }
            public bool Equals(FaceKey other) { return A == other.A && B == other.B && C == other.C; }
            public override bool Equals(object obj) { return obj is FaceKey && Equals((FaceKey)obj); }
            public override int GetHashCode() { unchecked { return ((A * 397) ^ B) * 397 ^ C; } }
        }
        private struct EdgeCandidate
        {
            public int A; public int B; public float LengthSquared; public int FaceCount;
        }

        private sealed class EdgeCandidateComparer : IComparer<EdgeCandidate>
        {
            public static readonly EdgeCandidateComparer Instance = new EdgeCandidateComparer();

            public int Compare(EdgeCandidate x, EdgeCandidate y)
            {
                int comparison = x.LengthSquared.CompareTo(y.LengthSquared);
                if (comparison != 0)
                    return comparison;
                comparison = x.A.CompareTo(y.A);
                return comparison != 0 ? comparison : x.B.CompareTo(y.B);
            }
        }

        private static void Swap(ref int a, ref int b) { int temp = a; a = b; b = temp; }
        public static PortableRuntimeV2FarMeshSimplificationResult SimplifyConservatively(
            Mesh sourceMesh,
            Mesh farProxyMesh,
            float targetTriangleRatio,
            string blockAssetStem = null,
            float maximumEdgeLengthScaleDenominator = 128f,
            int maximumTargetTriangleOverrun = 0,
            int maximumEdgeCollapseIterations = 0,
            int firstCollapseCandidateOffset = 0,
            int minimumTriangleReduction = 0)
        {
            if (sourceMesh == null || farProxyMesh == null)
                throw new ArgumentNullException(sourceMesh == null ? "sourceMesh" : "farProxyMesh");

            PortableRuntimeV2FarMeshSimplificationResult result = SimplifyConservativelyData(
                farProxyMesh.vertices,
                farProxyMesh.normals,
                farProxyMesh.colors32,
                farProxyMesh.GetTriangles(0, true),
                sourceMesh.bounds,
                targetTriangleRatio,
                maximumEdgeLengthScaleDenominator,
                maximumTargetTriangleOverrun,
                maximumEdgeCollapseIterations,
                null,
                firstCollapseCandidateOffset,
                minimumTriangleReduction);
            CreateUnityMesh(result, blockAssetStem);
            return result;
        }

        /// <summary>
        /// Runs the topology/edge-collapse work on immutable mesh data. It does
        /// not access Unity Mesh or GameObject APIs, so a caller may run it on a
        /// worker and report bounded progress through checkpoint.
        /// </summary>
        public static PortableRuntimeV2FarMeshSimplificationResult SimplifyConservativelyData(
            Vector3[] sourceVertices,
            Vector3[] sourceNormals,
            Color32[] sourceColors,
            int[] indices,
            Bounds sourceBounds,
            float targetTriangleRatio,
            float maximumEdgeLengthScaleDenominator,
            int maximumTargetTriangleOverrun,
            int maximumEdgeCollapseIterations,
            Action<string, int, int> checkpoint,
            int firstCollapseCandidateOffset = 0,
            int minimumTriangleReduction = 0)
        {
#if UNITY_EDITOR
            using (PortableRuntimeV2FarCostProbe.Enter(25,"SimplifyConservativelyData"))
            {
#endif

            System.Threading.Interlocked.Increment(ref executionCount);
            if (targetTriangleRatio <= 0f || targetTriangleRatio >= 1f)
                throw new ArgumentOutOfRangeException("targetTriangleRatio", "The offline LOD target must be strictly between zero and one.");
            if (float.IsNaN(maximumEdgeLengthScaleDenominator) ||
                float.IsInfinity(maximumEdgeLengthScaleDenominator) ||
                maximumEdgeLengthScaleDenominator <= 0f)
                throw new ArgumentOutOfRangeException("maximumEdgeLengthScaleDenominator", "The safe edge-length scale denominator must be finite and positive.");
            if (maximumTargetTriangleOverrun < 0)
                throw new ArgumentOutOfRangeException("maximumTargetTriangleOverrun", "The safe target overrun allowance cannot be negative.");
            if (maximumEdgeCollapseIterations < 0)
                throw new ArgumentOutOfRangeException("maximumEdgeCollapseIterations", "The safe collapse iteration limit cannot be negative.");
            if (firstCollapseCandidateOffset < 0)
                throw new ArgumentOutOfRangeException("firstCollapseCandidateOffset", "The first-collapse candidate offset cannot be negative.");
            if (minimumTriangleReduction < 0)
                throw new ArgumentOutOfRangeException("minimumTriangleReduction", "The minimum triangle reduction cannot be negative.");
            if (minimumTriangleReduction > indices.Length / 3)
                throw new ArgumentOutOfRangeException("minimumTriangleReduction", "The minimum triangle reduction cannot exceed the source triangle count.");

            if (sourceVertices == null || sourceNormals == null || sourceColors == null ||
                sourceVertices.Length != sourceNormals.Length || sourceVertices.Length != sourceColors.Length ||
                indices == null || indices.Length == 0 || indices.Length % 3 != 0)
                throw new InvalidOperationException("The FAR proxy did not provide complete position, normal, color, and triangle data.");

            Dictionary<PositionKey, int> vertexLookup = new Dictionary<PositionKey, int>();
            List<Vector3> positions = new List<Vector3>();
            int[] sourceToTopology = new int[sourceVertices.Length];
            Report(checkpoint, "welding source vertices", 0, sourceVertices.Length);
            for (int i = 0; i < sourceVertices.Length; i++)
            {
                PositionKey key = new PositionKey(sourceVertices[i]);
                int topologyIndex;
                if (!vertexLookup.TryGetValue(key, out topologyIndex))
                {
                    topologyIndex = positions.Count;
                    positions.Add(sourceVertices[i]);
                    vertexLookup.Add(key, topologyIndex);
                }
                else if ((positions[topologyIndex] - sourceVertices[i]).sqrMagnitude > PositionWeldTolerance * PositionWeldTolerance * 4f)
                {
                    throw new InvalidOperationException("Position welding exceeded its tolerance.");
                }
                sourceToTopology[i] = topologyIndex;
                if ((i & 63) == 63 || i + 1 == sourceVertices.Length)
                    Report(checkpoint, "welding source vertices", i + 1, sourceVertices.Length);
            }

            List<Triangle> triangles = new List<Triangle>(indices.Length / 3);
            int sourceTriangleCount = indices.Length / 3;
            Report(checkpoint, "mapping source triangles", 0, sourceTriangleCount);
            for (int i = 0; i < indices.Length; i += 3)
            {
                int sourceA = indices[i];
                int sourceB = indices[i + 1];
                int sourceC = indices[i + 2];
                int a = sourceToTopology[sourceA];
                int b = sourceToTopology[sourceB];
                int c = sourceToTopology[sourceC];
                if (a == b || b == c || c == a)
                    throw new InvalidOperationException("Source geometry contains a triangle degenerate at the weld tolerance.");
                triangles.Add(new Triangle { A = a, B = b, C = c, SourceA = sourceA, SourceB = sourceB, SourceC = sourceC });
                int completed = i / 3 + 1;
                if ((completed & 63) == 0 || completed == sourceTriangleCount)
                    Report(checkpoint, "mapping source triangles", completed, sourceTriangleCount);
            }

            int targetTriangles = Mathf.CeilToInt(triangles.Count * targetTriangleRatio);
            int loopTargetTriangles = Mathf.Min(
                targetTriangles,
                Mathf.Max(0, triangles.Count - minimumTriangleReduction));
            float maximumEdgeLength = Mathf.Max(0.05f,
                Mathf.Max(sourceBounds.size.x, sourceBounds.size.z) / maximumEdgeLengthScaleDenominator);
            int collapses = 0;
            int boundaryCollapses = 0;
            int aliveTriangles = triangles.Count;
            Dictionary<ulong, List<int>> edgeFaces = new Dictionary<ulong, List<int>>();
            Dictionary<FaceKey, int> liveFaceCounts = new Dictionary<FaceKey, int>(triangles.Count);
            List<int>[] incident = new List<int>[positions.Count];
            HashSet<int>[] neighbors = new HashSet<int>[positions.Count];
            Report(checkpoint, "initializing topology vertices", 0, positions.Count);
            for (int i = 0; i < positions.Count; i++)
            {
                incident[i] = new List<int>();
                neighbors[i] = new HashSet<int>();
                if ((i & 63) == 63 || i + 1 == positions.Count)
                    Report(checkpoint, "initializing topology vertices", i + 1, positions.Count);
            }
            Report(checkpoint, "building edge adjacency", 0, triangles.Count);
            for (int triIndex = 0; triIndex < triangles.Count; triIndex++)
            {
                Triangle tri = triangles[triIndex];
                if (tri.Alive)
                    AddTriangleToTopology(
                        triIndex, tri, incident, edgeFaces, neighbors, liveFaceCounts);
                if ((triIndex & 63) == 63 || triIndex + 1 == triangles.Count)
                    Report(checkpoint, "building edge adjacency", triIndex + 1, triangles.Count);
            }

            float maximumEdgeLengthSquared = maximumEdgeLength * maximumEdgeLength;
            SortedSet<EdgeCandidate> candidates =
                new SortedSet<EdgeCandidate>(EdgeCandidateComparer.Instance);
            Dictionary<ulong, EdgeCandidate> candidateByEdge =
                new Dictionary<ulong, EdgeCandidate>(edgeFaces.Count);
            Report(checkpoint, "building edge candidates", 0, edgeFaces.Count);
            int edgeCount = 0;
            foreach (KeyValuePair<ulong, List<int>> item in edgeFaces)
            {
                RefreshEdgeCandidate(
                    item.Key, positions, edgeFaces, maximumEdgeLengthSquared, candidates, candidateByEdge);
                edgeCount++;
                if ((edgeCount & 63) == 0 || edgeCount == edgeFaces.Count)
                    Report(checkpoint, "building edge candidates", edgeCount, edgeFaces.Count);
            }
            Report(checkpoint, "ordering edge candidates", candidates.Count, candidates.Count);

            CandidateScratch scratch = null;
            bool reuseScratch = true;
#if UNITY_EDITOR
            reuseScratch = editorPhase124ReuseScratch;
#endif
            if (reuseScratch) scratch = new CandidateScratch();
            int iterations = 0;
            bool changed = true;
            HashSet<ulong> candidateRefreshKeys = new HashSet<ulong>();
            while (aliveTriangles > loopTargetTriangles && changed)
            {
                if (maximumEdgeCollapseIterations > 0 && iterations >= maximumEdgeCollapseIterations)
                    break;
                iterations++;
                changed = false;

                Report(checkpoint, "checking candidate edges", 0, candidates.Count);
                int candidateIndex = 0;
                int acceptedKeep = -1;
                int acceptedRemove = -1;
                EdgeCandidate acceptedEdge = default(EdgeCandidate);
                List<int> acceptedAffected = null;
                int eligibleCandidateOrdinal = 0;
                foreach (EdgeCandidate edge in candidates)
                {
                    // Report inspected candidates only. A successful collapse
                    // intentionally ends this pass early; reporting the full
                    // candidate count after that break would invent progress.
                    if ((candidateIndex & 63) == 0 || candidateIndex + 1 == candidates.Count)
                        Report(checkpoint, "checking candidate edges", candidateIndex + 1, candidates.Count);
                    candidateIndex++;
                    List<int> edgeTriangleIndices;
                    if (!edgeFaces.TryGetValue(EdgeKey(edge.A, edge.B), out edgeTriangleIndices) ||
                        edgeTriangleIndices.Count != edge.FaceCount || edge.FaceCount < 1 || edge.FaceCount > 2)
                        continue;

                    if (edge.FaceCount == 1 && !(neighbors[edge.A].Contains(edge.B) && neighbors[edge.B].Contains(edge.A)))
                        continue;
                    if (edge.FaceCount == 2 && (incident[edge.A].Count < 3 || incident[edge.B].Count < 3))
                        continue;

                    int keep = incident[edge.A].Count > incident[edge.B].Count ? edge.A :
                        incident[edge.B].Count > incident[edge.A].Count ? edge.B : Mathf.Min(edge.A, edge.B);
                    int remove = keep == edge.A ? edge.B : edge.A;
                    List<int> affected = UnionIncident(incident[keep], incident[remove], checkpoint, scratch);
                    if (affected.Count <= edge.FaceCount)
                        continue;
                    if (!PassesLinkCondition(edge, edgeTriangleIndices, neighbors, triangles, checkpoint, scratch))
                        continue;
                    if (!PassesFaceAndNormalChecks(affected, keep, remove, triangles, positions, checkpoint))
                        continue;
                    if (CreatesDuplicateFaces(affected, keep, remove, triangles, liveFaceCounts, checkpoint, scratch))
                        continue;
                    if (iterations == 1 && eligibleCandidateOrdinal++ < firstCollapseCandidateOffset)
                        continue;
                    acceptedEdge = edge;
                    acceptedKeep = keep;
                    acceptedRemove = remove;
                    acceptedAffected = affected;
                    break;
                }

                if (acceptedAffected == null)
                    continue;

                Report(checkpoint, "applying accepted edge collapse", 0, acceptedAffected.Count);
                candidateRefreshKeys.Clear();
                for (int i = 0; i < acceptedAffected.Count; i++)
                {
                    int triIndex = acceptedAffected[i];
                    Triangle tri = triangles[triIndex];
                    if (!tri.Alive)
                        continue;
                    AddTriangleEdgeKeys(candidateRefreshKeys, tri);
                    RemoveTriangleFromTopology(
                        triIndex, tri, incident, edgeFaces, neighbors, liveFaceCounts);
                    bool hasKeep = tri.A == acceptedKeep || tri.B == acceptedKeep || tri.C == acceptedKeep;
                    bool hasRemove = tri.A == acceptedRemove || tri.B == acceptedRemove || tri.C == acceptedRemove;
                    if (hasKeep && hasRemove)
                    {
                        tri.Alive = false;
                        aliveTriangles--;
                    }
                    else if (hasRemove)
                    {
                        if (tri.A == acceptedRemove) tri.A = acceptedKeep;
                        if (tri.B == acceptedRemove) tri.B = acceptedKeep;
                        if (tri.C == acceptedRemove) tri.C = acceptedKeep;
                    }
                    if (tri.Alive)
                    {
                        AddTriangleToTopology(
                            triIndex, tri, incident, edgeFaces, neighbors, liveFaceCounts);
                        AddTriangleEdgeKeys(candidateRefreshKeys, tri);
                    }
                    if ((i & 63) == 63 || i + 1 == acceptedAffected.Count)
                        Report(checkpoint, "applying accepted edge collapse", i + 1, acceptedAffected.Count);
                }

                Report(checkpoint, "updating edge candidates", 0, candidateRefreshKeys.Count);
                int refreshedCandidateCount = 0;
                foreach (ulong edgeKey in candidateRefreshKeys)
                {
                    RefreshEdgeCandidate(
                        edgeKey, positions, edgeFaces, maximumEdgeLengthSquared, candidates, candidateByEdge);
                    refreshedCandidateCount++;
                    if ((refreshedCandidateCount & 63) == 0 || refreshedCandidateCount == candidateRefreshKeys.Count)
                        Report(checkpoint, "updating edge candidates", refreshedCandidateCount, candidateRefreshKeys.Count);
                }

                collapses++;
                if (acceptedEdge.FaceCount == 1)
                    boundaryCollapses++;
                changed = true;
            }

            if ((long)aliveTriangles > (long)targetTriangles + maximumTargetTriangleOverrun)
                throw new InvalidOperationException("Safe edge collapse reached " + aliveTriangles + " triangles; target " + targetTriangles +
                    (maximumTargetTriangleOverrun == 0 ? string.Empty : " plus a bounded " +
                        maximumTargetTriangleOverrun + "-triangle allowance") +
                    " was not met. No asset was published.");

            List<Vector3> outputVertices = new List<Vector3>(aliveTriangles * 3);
            List<Vector3> outputNormals = new List<Vector3>(aliveTriangles * 3);
            List<Color32> outputColors = new List<Color32>(aliveTriangles * 3);
            List<int> outputColorSourceIndices = new List<int>(aliveTriangles * 3);
            List<int> outputIndices = new List<int>(aliveTriangles * 3);
            Report(checkpoint, "compacting validated mesh", 0, triangles.Count);
            for (int triIndex = 0; triIndex < triangles.Count; triIndex++)
            {
                Triangle tri = triangles[triIndex];
                if (tri.Alive)
                {
                    AppendCorner(tri.A, tri.SourceA, positions, sourceVertices, sourceNormals, sourceColors, outputVertices, outputNormals, outputColors, outputColorSourceIndices, outputIndices);
                    AppendCorner(tri.B, tri.SourceB, positions, sourceVertices, sourceNormals, sourceColors, outputVertices, outputNormals, outputColors, outputColorSourceIndices, outputIndices);
                    AppendCorner(tri.C, tri.SourceC, positions, sourceVertices, sourceNormals, sourceColors, outputVertices, outputNormals, outputColors, outputColorSourceIndices, outputIndices);
                }
                if ((triIndex & 63) == 63 || triIndex + 1 == triangles.Count)
                    Report(checkpoint, "compacting validated mesh", triIndex + 1, triangles.Count);
            }

            return new PortableRuntimeV2FarMeshSimplificationResult
            {
                Vertices = outputVertices.ToArray(),
                Normals = outputNormals.ToArray(),
                Colors = outputColors.ToArray(),
                ColorSourceIndices = outputColorSourceIndices.ToArray(),
                Indices = outputIndices.ToArray(),
                Bounds = sourceBounds,
                EdgeCollapses = collapses,
                BoundaryEdgeCollapses = boundaryCollapses,
                MaximumEdgeLength = maximumEdgeLength,
                TargetTriangles = targetTriangles,
                TargetTriangleOverrun = Math.Max(0, aliveTriangles - targetTriangles),
                TargetTriangleRatio = targetTriangleRatio,
            };
        
#if UNITY_EDITOR
            }
#endif
}

        public static Mesh CreateUnityMesh(PortableRuntimeV2FarMeshSimplificationResult result, string blockAssetStem)
        {
            if (result == null || result.Vertices == null || result.Normals == null ||
                result.Colors == null || result.ColorSourceIndices == null || result.Indices == null ||
                result.Normals.Length != result.Vertices.Length ||
                result.Colors.Length != result.Vertices.Length ||
                result.ColorSourceIndices.Length != result.Vertices.Length)
                throw new ArgumentException("Simplifier output data is incomplete.", "result");

            Mesh lod = new Mesh();
            lod.name = (String.IsNullOrEmpty(blockAssetStem) ? "RMB" : blockAssetStem) + "_CombinedModels_OfflineLOD";
            lod.indexFormat = result.Vertices.Length > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            lod.vertices = result.Vertices;
            lod.normals = result.Normals;
            lod.colors32 = result.Colors;
            lod.subMeshCount = 1;
            lod.SetTriangles(result.Indices, 0, false);
            lod.bounds = result.Bounds;
            VerifyBoundsContained(lod, result.Bounds);
            result.Mesh = lod;
            return lod;
        }

        private static void AppendCorner(
            int topologyIndex,
            int sourceIndex,
            List<Vector3> positions,
            Vector3[] sourceVertices,
            Vector3[] sourceNormals,
            Color32[] sourceColors,
            List<Vector3> vertices,
            List<Vector3> normals,
            List<Color32> colors,
            List<int> colorSourceIndices,
            List<int> indices)
        {
            indices.Add(vertices.Count);
            vertices.Add(positions[topologyIndex]);
            normals.Add(sourceNormals[sourceIndex]);
            colors.Add(sourceColors[sourceIndex]);
            colorSourceIndices.Add(sourceIndex);
        }

        private static bool PassesLinkCondition(
            EdgeCandidate edge,
            List<int> edgeTriangles,
            HashSet<int>[] neighbors,
            List<Triangle> triangles,
            Action<string, int, int> checkpoint, CandidateScratch scratch)
        {
#if UNITY_EDITOR
            if (scratch == null) System.Threading.Interlocked.Add(ref Phase124CandidateCollections, 2);
#endif
            HashSet<int> common = scratch != null ? scratch.Common : new HashSet<int>();
            common.Clear();
            int neighborCount = 0;
            foreach (int neighbor in neighbors[edge.A])
            {
                common.Add(neighbor);
                neighborCount++;
                if ((neighborCount & 63) == 0)
                    Report(checkpoint, "checking shared edge neighbors", neighborCount, neighbors[edge.A].Count);
            }
            HashSet<int> opposite = scratch != null ? scratch.Opposite : new HashSet<int>();
            opposite.Clear();
            for (int i = 0; i < edgeTriangles.Count; i++)
            {
                Triangle tri = triangles[edgeTriangles[i]];
                if (tri.A != edge.A && tri.A != edge.B) opposite.Add(tri.A);
                if (tri.B != edge.A && tri.B != edge.B) opposite.Add(tri.B);
                if (tri.C != edge.A && tri.C != edge.B) opposite.Add(tri.C);
            }

            int commonOppositeCount = 0;
            int checkedNeighbors = 0;
            foreach (int neighbor in common)
            {
                if (neighbors[edge.B].Contains(neighbor))
                {
                    if (!opposite.Contains(neighbor))
                        return false;
                    commonOppositeCount++;
                }
                checkedNeighbors++;
                if ((checkedNeighbors & 63) == 0)
                    Report(checkpoint, "checking shared edge neighbors", checkedNeighbors, common.Count);
            }
            Report(checkpoint, "checking shared edge neighbors", checkedNeighbors, common.Count);
            return commonOppositeCount == edge.FaceCount && commonOppositeCount == opposite.Count;
        }

        private static bool PassesFaceAndNormalChecks(
            List<int> affected,
            int keep,
            int remove,
            List<Triangle> triangles,
            List<Vector3> positions,
            Action<string, int, int> checkpoint)
        {
            for (int i = 0; i < affected.Count; i++)
            {
                Triangle tri = triangles[affected[i]];
                bool removedFace = !tri.Alive || (tri.A == keep && tri.B == remove) || (tri.A == remove && tri.B == keep) ||
                    (tri.B == keep && tri.C == remove) || (tri.B == remove && tri.C == keep) ||
                    (tri.C == keep && tri.A == remove) || (tri.C == remove && tri.A == keep);
                if (!removedFace)
                {
                    int a = tri.A == remove ? keep : tri.A;
                    int b = tri.B == remove ? keep : tri.B;
                    int c = tri.C == remove ? keep : tri.C;
                    Vector3 oldNormal = Vector3.Cross(positions[tri.B] - positions[tri.A], positions[tri.C] - positions[tri.A]);
                    Vector3 newNormal = Vector3.Cross(positions[b] - positions[a], positions[c] - positions[a]);
                    float oldArea2 = oldNormal.magnitude;
                    float newArea2 = newNormal.magnitude;
                    if (newArea2 < MinimumTriangleArea2 || oldArea2 < MinimumTriangleArea2 ||
                        newArea2 < oldArea2 * 0.05f || Vector3.Dot(oldNormal / oldArea2, newNormal / newArea2) < MaximumNormalDeviationDot)
                    {
                        Report(checkpoint, "checking affected face normals", i + 1, affected.Count);
                        return false;
                    }
                }
                if ((i & 63) == 63 || i + 1 == affected.Count)
                    Report(checkpoint, "checking affected face normals", i + 1, affected.Count);
            }
            return true;
        }

        private static bool CreatesDuplicateFaces(
            List<int> affected,
            int keep,
            int remove,
            List<Triangle> triangles,
            Dictionary<FaceKey, int> liveFaceCounts,
            Action<string, int, int> checkpoint, CandidateScratch scratch)
        {
#if UNITY_EDITOR
            if (scratch == null) System.Threading.Interlocked.Add(ref Phase124CandidateCollections, 2);
#endif
            Dictionary<FaceKey, int> affectedFaceCounts = scratch != null ? scratch.FaceCounts : new Dictionary<FaceKey, int>(affected.Count);
            affectedFaceCounts.Clear();
            for (int i = 0; i < affected.Count; i++)
            {
                Triangle tri = triangles[affected[i]];
                if (tri.Alive)
                {
                    FaceKey key = new FaceKey(tri.A, tri.B, tri.C);
                    int count;
                    affectedFaceCounts.TryGetValue(key, out count);
                    affectedFaceCounts[key] = count + 1;
                }
                if ((i & 63) == 63 || i + 1 == affected.Count)
                    Report(checkpoint, "indexing affected faces", i + 1, affected.Count);
            }
            HashSet<FaceKey> replacements = scratch != null ? scratch.Replacements : new HashSet<FaceKey>();
            replacements.Clear();
            for (int i = 0; i < affected.Count; i++)
            {
                Triangle tri = triangles[affected[i]];
                if (tri.Alive)
                {
                    bool hasKeep = tri.A == keep || tri.B == keep || tri.C == keep;
                    bool hasRemove = tri.A == remove || tri.B == remove || tri.C == remove;
                    if (!(hasKeep && hasRemove))
                    {
                        int a = tri.A == remove ? keep : tri.A;
                        int b = tri.B == remove ? keep : tri.B;
                        int c = tri.C == remove ? keep : tri.C;
                        FaceKey key = new FaceKey(a, b, c);
                        int liveFaceCount;
                        int affectedFaceCount;
                        liveFaceCounts.TryGetValue(key, out liveFaceCount);
                        affectedFaceCounts.TryGetValue(key, out affectedFaceCount);
                        if (liveFaceCount > affectedFaceCount || !replacements.Add(key))
                        {
                            Report(checkpoint, "checking duplicate faces", i + 1, affected.Count);
                            return true;
                        }
                    }
                }
                if ((i & 63) == 63 || i + 1 == affected.Count)
                    Report(checkpoint, "checking duplicate faces", i + 1, affected.Count);
            }
            return false;
        }

        private static List<int> UnionIncident(List<int> a, List<int> b, Action<string, int, int> checkpoint, CandidateScratch scratch)
        {
#if UNITY_EDITOR
            if (scratch == null) System.Threading.Interlocked.Add(ref Phase124CandidateCollections, 2);
#endif
            List<int> union = scratch != null ? scratch.Affected : new List<int>(a.Count + b.Count);
            HashSet<int> seen = scratch != null ? scratch.Seen : new HashSet<int>();
            union.Clear();
            seen.Clear();
            int total = a.Count + b.Count;
            int completed = 0;
            for (int i = 0; i < a.Count; i++)
            {
                if (seen.Add(a[i])) union.Add(a[i]);
                completed++;
                if ((completed & 63) == 0 || completed == total)
                    Report(checkpoint, "collecting affected triangles", completed, total);
            }
            for (int i = 0; i < b.Count; i++)
            {
                if (seen.Add(b[i])) union.Add(b[i]);
                completed++;
                if ((completed & 63) == 0 || completed == total)
                    Report(checkpoint, "collecting affected triangles", completed, total);
            }
            return union;
        }

        private static void Report(Action<string, int, int> checkpoint, string stage, int completed, int total)
        {
            if (checkpoint != null)
                checkpoint(stage, completed, total);
        }

        private static void AddTriangleToTopology(
            int triangleIndex,
            Triangle tri,
            List<int>[] incident,
            Dictionary<ulong, List<int>> edgeFaces,
            HashSet<int>[] neighbors,
            Dictionary<FaceKey, int> liveFaceCounts)
        {
            incident[tri.A].Add(triangleIndex);
            incident[tri.B].Add(triangleIndex);
            incident[tri.C].Add(triangleIndex);
            AddEdge(edgeFaces, tri.A, tri.B, triangleIndex);
            AddEdge(edgeFaces, tri.B, tri.C, triangleIndex);
            AddEdge(edgeFaces, tri.C, tri.A, triangleIndex);
            neighbors[tri.A].Add(tri.B); neighbors[tri.A].Add(tri.C);
            neighbors[tri.B].Add(tri.A); neighbors[tri.B].Add(tri.C);
            neighbors[tri.C].Add(tri.A); neighbors[tri.C].Add(tri.B);
            AddFaceCount(liveFaceCounts, new FaceKey(tri.A, tri.B, tri.C));
        }

        private static void RemoveTriangleFromTopology(
            int triangleIndex,
            Triangle tri,
            List<int>[] incident,
            Dictionary<ulong, List<int>> edgeFaces,
            HashSet<int>[] neighbors,
            Dictionary<FaceKey, int> liveFaceCounts)
        {
            RemoveIncidentTriangle(incident[tri.A], triangleIndex);
            RemoveIncidentTriangle(incident[tri.B], triangleIndex);
            RemoveIncidentTriangle(incident[tri.C], triangleIndex);
            RemoveEdge(edgeFaces, neighbors, tri.A, tri.B, triangleIndex);
            RemoveEdge(edgeFaces, neighbors, tri.B, tri.C, triangleIndex);
            RemoveEdge(edgeFaces, neighbors, tri.C, tri.A, triangleIndex);
            RemoveFaceCount(liveFaceCounts, new FaceKey(tri.A, tri.B, tri.C));
        }

        private static void RemoveIncidentTriangle(List<int> incident, int triangleIndex)
        {
            if (incident == null || !incident.Remove(triangleIndex))
                throw new InvalidOperationException("The topology index lost an incident triangle.");
        }

        private static void RemoveEdge(
            Dictionary<ulong, List<int>> edgeFaces,
            HashSet<int>[] neighbors,
            int a,
            int b,
            int triangleIndex)
        {
            ulong key = EdgeKey(a, b);
            List<int> faces;
            if (!edgeFaces.TryGetValue(key, out faces) || !faces.Remove(triangleIndex))
                throw new InvalidOperationException("The topology index lost an edge face.");
            if (faces.Count == 0)
            {
                edgeFaces.Remove(key);
                neighbors[a].Remove(b);
                neighbors[b].Remove(a);
            }
        }

        private static void AddFaceCount(Dictionary<FaceKey, int> faceCounts, FaceKey key)
        {
            int count;
            faceCounts.TryGetValue(key, out count);
            faceCounts[key] = count + 1;
        }

        private static void RemoveFaceCount(Dictionary<FaceKey, int> faceCounts, FaceKey key)
        {
            int count;
            if (!faceCounts.TryGetValue(key, out count) || count <= 0)
                throw new InvalidOperationException("The topology index lost a live face.");
            if (count == 1)
                faceCounts.Remove(key);
            else
                faceCounts[key] = count - 1;
        }

        private static void AddEdge(Dictionary<ulong, List<int>> edgeFaces, int a, int b, int triangleIndex)
        {
            ulong key = EdgeKey(a, b);
            List<int> faces;
            if (!edgeFaces.TryGetValue(key, out faces))
            {
                faces = new List<int>(2);
                edgeFaces.Add(key, faces);
            }
            faces.Add(triangleIndex);
        }

        private static void AddTriangleEdgeKeys(HashSet<ulong> edgeKeys, Triangle tri)
        {
            edgeKeys.Add(EdgeKey(tri.A, tri.B));
            edgeKeys.Add(EdgeKey(tri.B, tri.C));
            edgeKeys.Add(EdgeKey(tri.C, tri.A));
        }

        private static void RefreshEdgeCandidate(
            ulong edgeKey,
            List<Vector3> positions,
            Dictionary<ulong, List<int>> edgeFaces,
            float maximumEdgeLengthSquared,
            SortedSet<EdgeCandidate> candidates,
            Dictionary<ulong, EdgeCandidate> candidateByEdge)
        {
            EdgeCandidate previous;
            if (candidateByEdge.TryGetValue(edgeKey, out previous))
            {
                if (!candidates.Remove(previous))
                    throw new InvalidOperationException("The ordered edge candidate index lost an existing edge.");
                candidateByEdge.Remove(edgeKey);
            }

            List<int> faces;
            if (!edgeFaces.TryGetValue(edgeKey, out faces) || faces.Count < 1 || faces.Count > 2)
                return;

            int a = unchecked((int)(uint)(edgeKey >> 32));
            int b = unchecked((int)(uint)edgeKey);
            float lengthSquared = (positions[a] - positions[b]).sqrMagnitude;
            if (lengthSquared > maximumEdgeLengthSquared)
                return;

            EdgeCandidate candidate = new EdgeCandidate
            {
                A = a,
                B = b,
                LengthSquared = lengthSquared,
                FaceCount = faces.Count,
            };
            if (!candidates.Add(candidate))
                throw new InvalidOperationException("The ordered edge candidate index contains a duplicate edge ordering key.");
            candidateByEdge.Add(edgeKey, candidate);
        }

        private static ulong EdgeKey(int a, int b)
        {
            uint first = (uint)Mathf.Min(a, b);
            uint second = (uint)Mathf.Max(a, b);
            return ((ulong)first << 32) | second;
        }

        private static void VerifyBoundsContained(Mesh mesh, Bounds bounds)
        {
            Vector3[] vertices = mesh.vertices;
            Vector3 min = bounds.min - Vector3.one * PositionWeldTolerance;
            Vector3 max = bounds.max + Vector3.one * PositionWeldTolerance;
            for (int i = 0; i < vertices.Length; i++)
            {
                Vector3 vertex = vertices[i];
                if (vertex.x < min.x || vertex.y < min.y || vertex.z < min.z ||
                    vertex.x > max.x || vertex.y > max.y || vertex.z > max.z)
                    throw new InvalidOperationException("A simplified vertex escaped the source CombinedModels bounds.");
            }
        }


    }
}
