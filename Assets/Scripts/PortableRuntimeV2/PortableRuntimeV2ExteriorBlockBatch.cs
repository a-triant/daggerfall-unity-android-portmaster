using System;
using System.Collections.Generic;
using System.Globalization;
using DaggerfallConnect.Utility;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    /// <summary>
    /// Lab-gated exterior draw-call batch.
    ///
    /// The dense city view is CPU/draw-call bound: every RMB block is its own
    /// MeshRenderer with one submesh per material, and the render graph shows
    /// ~230 draws per frame at 20 FPS with the GPU at a third.  This pass groups
    /// the normal stock CombinedModels renderers of one location by a small
    /// world cell and by shared material, concatenates their submeshes into one
    /// mesh per cell/material, and suppresses the sources through the existing
    /// renderer authority registry.  Billboards, mobiles, lights, props and the
    /// hybrid owner are excluded; colliders stay on the sources.
    ///
    /// The stock tier owner claims Renderer.enabled first, so the batch releases
    /// that claim by disabling the tier component, then reads the presentation
    /// that is actually visible.  Both presentations are supported: the RK3326
    /// Array path keeps page/slice/wrap data in TEXCOORD1/TEXCOORD2 and may
    /// carry tangents and vertex colours, and every source channel is copied.
    ///
    /// DFU_EXTERIOR_BLOCK_BATCH=1 enables it.  The pass is fail-closed: any
    /// ownership conflict or unreadable mesh restores the whole location to
    /// stock instead of leaving a partial double draw, and a periodic guard
    /// restores stock if any source renderer is re-enabled underneath us.
    /// </summary>
    internal static class PortableRuntimeV2ExteriorBlockBatch
    {
        private const string Variable = "DFU_EXTERIOR_BLOCK_BATCH";
        private const string BatchName = "PortableRuntimeV2 Exterior Block Batch";
        private const float CellSize = 256f;
        private const int MaximumCandidates = 2048;
        private const int MaximumVerticesPerGroup = 200000;
        private const int MaximumPasses = 8;
        private const int GuardFrameInterval = 30;
        private const int LogLimit = 12;

        private sealed class Candidate
        {
            public MeshRenderer Renderer;
            public MeshFilter Filter;
            public Mesh Mesh;
            public Material[] Materials;
            public int[] IndexCounts;
            public bool Excluded;
            public int CellX;
            public int CellZ;
        }

        private struct SubMeshRef
        {
            public int CandidateIndex;
            public int SubMesh;
        }

        private struct GroupKey : IEquatable<GroupKey>
        {
            public int CellX;
            public int CellZ;
            public int MaterialId;

            public bool Equals(GroupKey other)
            {
                return CellX == other.CellX && CellZ == other.CellZ &&
                    MaterialId == other.MaterialId;
            }

            public override bool Equals(object obj)
            {
                return obj is GroupKey && Equals((GroupKey)obj);
            }

            public override int GetHashCode()
            {
                unchecked
                {
                    int hash = CellX;
                    hash = (hash * 397) ^ CellZ;
                    hash = (hash * 397) ^ MaterialId;
                    return hash;
                }
            }
        }

        private sealed class Ticker : MonoBehaviour
        {
            private void Update()
            {
                Tick();
            }
        }

        private static readonly List<Candidate> candidates = new List<Candidate>(256);
        private static readonly List<MeshRenderer> claimed = new List<MeshRenderer>(256);
        private static readonly List<PortableRuntimeV2StockCombinedModelsTierTarget> disabledTiers =
            new List<PortableRuntimeV2StockCombinedModelsTierTarget>(256);
        private static readonly List<GameObject> batchObjects = new List<GameObject>(256);
        private static readonly List<Mesh> batchMeshes = new List<Mesh>(256);
        private static readonly Dictionary<GroupKey, List<SubMeshRef>> groups =
            new Dictionary<GroupKey, List<SubMeshRef>>(256);
        private static readonly Dictionary<GroupKey, bool> usableGroups =
            new Dictionary<GroupKey, bool>(256);
        private static readonly Dictionary<int, int> coveredSubMeshes =
            new Dictionary<int, int>(256);

        private static GameObject locationObject;
        private static int ownerId;
        private static int enabledState = -1;
        private static bool installed;
        private static int logCount;
        private static int guardCounter;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            if (installed)
                return;
            installed = true;
            StreamingWorld.OnCreateLocationGameObject += OnCreateLocation;
            StreamingWorld.OnUpdateLocationGameObject += OnUpdateLocation;
            StreamingWorld.OnClearStreamingWorld += Restore;
            StreamingWorld.OnTeleportToCoordinates += OnTeleport;
            if (Enabled)
            {
                GameObject tickerHost = new GameObject("PortableRuntimeV2 Exterior Block Batch Ticker");
                tickerHost.hideFlags = HideFlags.HideAndDontSave;
                UnityEngine.Object.DontDestroyOnLoad(tickerHost);
                tickerHost.AddComponent<Ticker>();
            }
        }

        private static bool Enabled
        {
            get
            {
                if (enabledState < 0)
                    enabledState = Environment.GetEnvironmentVariable(Variable) == "1" ? 1 : 0;
                return enabledState == 1;
            }
        }

        private static void OnCreateLocation(DaggerfallLocation dfLocation)
        {
            if (!Enabled)
                return;
            Restore();
        }

        private static void OnTeleport(DFPosition worldPos)
        {
            // The batch lives under the location root; an in-location teleport
            // and the floating origin both move that root with the meshes.
            _ = worldPos;
        }

        private static void OnUpdateLocation(GameObject updated, bool allowYield)
        {
            if (!Enabled || updated == null || updated == locationObject)
                return;
            Restore();
            locationObject = updated;
            guardCounter = 0;
            Build(updated);
        }

        private static void Build(GameObject root)
        {
            if (root == null)
                return;
            if (ownerId <= 0)
                ownerId = PortableRuntimeV2ExteriorRendererAuthorityRegistry.CreateOwnerId();

            CollectCandidates(root);
            PrepareCandidates();
            if (candidates.Count < 2)
            {
                Log("no-candidates reasonable=" + candidates.Count.ToString(CultureInfo.InvariantCulture));
                candidates.Clear();
                return;
            }

            if (!ResolveGroups())
            {
                Log("fail groups=unresolved candidates=" + candidates.Count.ToString(CultureInfo.InvariantCulture));
                Restore();
                return;
            }

            Matrix4x4 toLocal = root.transform.worldToLocalMatrix;
            int batchCount = 0;
            long vertices = 0;
            foreach (KeyValuePair<GroupKey, List<SubMeshRef>> pair in groups)
            {
                if (!usableGroups[pair.Key] || pair.Value.Count < 2)
                    continue;
                int built;
                if (!TryBuildBatch(root.transform, toLocal, pair.Value, out built))
                {
                    Log("fail group cell=" + pair.Key.CellX.ToString(CultureInfo.InvariantCulture) +
                        "," + pair.Key.CellZ.ToString(CultureInfo.InvariantCulture) +
                        " refs=" + pair.Value.Count.ToString(CultureInfo.InvariantCulture));
                    Restore();
                    return;
                }
                batchCount++;
                vertices += built;
            }

            for (int i = 0; i < candidates.Count; i++)
            {
                Candidate candidate = candidates[i];
                if (candidate.Excluded)
                    continue;
                if (!TryClaimCandidate(candidate))
                {
                    Log("fail claim cell=" + candidate.CellX.ToString(CultureInfo.InvariantCulture) +
                        "," + candidate.CellZ.ToString(CultureInfo.InvariantCulture) +
                        " renderer=" + (candidate.Renderer != null ? candidate.Renderer.name : "<null>"));
                    Restore();
                    return;
                }
            }

            Log("built cells=" + CountCells().ToString(CultureInfo.InvariantCulture) +
                " groups=" + batchCount.ToString(CultureInfo.InvariantCulture) +
                " sources=" + claimed.Count.ToString(CultureInfo.InvariantCulture) +
                " verts=" + vertices.ToString(CultureInfo.InvariantCulture) +
                " tiers=" + disabledTiers.Count.ToString(CultureInfo.InvariantCulture));
            candidates.Clear();
            groups.Clear();
            usableGroups.Clear();
            coveredSubMeshes.Clear();
        }

        private static int CountCells()
        {
            HashSet<long> cells = new HashSet<long>();
            for (int i = 0; i < candidates.Count; i++)
            {
                if (candidates[i].Excluded)
                    continue;
                cells.Add(((long)candidates[i].CellX << 32) ^ (uint)candidates[i].CellZ);
            }
            return cells.Count;
        }

        private static void CollectCandidates(GameObject root)
        {
            candidates.Clear();
            DaggerfallRMBBlock[] blocks = root.GetComponentsInChildren<DaggerfallRMBBlock>(true);
            for (int b = 0; b < blocks.Length && candidates.Count < MaximumCandidates; b++)
            {
                DaggerfallRMBBlock block = blocks[b];
                if (block == null)
                    continue;
                Transform combined = block.transform.Find("Models/CombinedModels");
                if (combined == null)
                    continue;
                MeshRenderer renderer = combined.GetComponent<MeshRenderer>();
                MeshFilter filter = combined.GetComponent<MeshFilter>();
                if (renderer == null || filter == null)
                    continue;
                if (!PortableRuntimeV2ExteriorCombinedModelsDistanceCullingProfileAccess.IsEligible(renderer))
                    continue;
                if (!renderer.gameObject.activeInHierarchy)
                    continue;
                if (renderer.GetComponent<PortableRuntimeV2UniversalRmbRuntimeTarget>() != null ||
                    renderer.GetComponent<PortableRuntimeV2StaticGeometryVisibilityTarget>() != null)
                    continue;
                PortableRuntimeV2ExteriorRendererAuthorityKind kind =
                    PortableRuntimeV2ExteriorRendererAuthorityRegistry.GetAuthorityKind(renderer);
                if (kind == PortableRuntimeV2ExteriorRendererAuthorityKind.FullV2 ||
                    kind == PortableRuntimeV2ExteriorRendererAuthorityKind.PartialV2)
                    continue;

                Vector3 position = combined.position;
                candidates.Add(new Candidate
                {
                    Renderer = renderer,
                    Filter = filter,
                    CellX = Mathf.FloorToInt(position.x / CellSize),
                    CellZ = Mathf.FloorToInt(position.z / CellSize),
                });
            }
        }

        /// <summary>
        /// The stock tier owner claims the renderer before this pass runs.  Drop
        /// that owner, then read whatever presentation is actually visible
        /// (Stock or Array) and keep only candidates that can be merged.
        /// </summary>
        private static void PrepareCandidates()
        {
            int dropped = 0;
            for (int i = 0; i < candidates.Count; i++)
            {
                Candidate candidate = candidates[i];
                MeshRenderer renderer = candidate.Renderer;
                if (renderer == null)
                {
                    candidate.Excluded = true;
                    dropped++;
                    continue;
                }

                PortableRuntimeV2StockCombinedModelsTierTarget tier =
                    renderer.GetComponent<PortableRuntimeV2StockCombinedModelsTierTarget>();
                if (tier != null)
                {
                    if (tier.enabled)
                    {
                        tier.enabled = false;
                        disabledTiers.Add(tier);
                    }
                }

                if (renderer == null || !renderer.enabled)
                {
                    candidate.Excluded = true;
                    dropped++;
                    continue;
                }

                if (PortableRuntimeV2ExteriorRendererAuthorityRegistry.GetAuthorityKind(renderer) !=
                    PortableRuntimeV2ExteriorRendererAuthorityKind.None)
                {
                    candidate.Excluded = true;
                    dropped++;
                    continue;
                }

                MeshFilter filter = candidate.Filter;
                Mesh mesh = filter == null ? null : filter.sharedMesh;
                Material[] materials = renderer.sharedMaterials;
                if (mesh == null || !mesh.isReadable || materials == null ||
                    materials.Length == 0 || materials.Length != mesh.subMeshCount)
                {
                    candidate.Excluded = true;
                    dropped++;
                    continue;
                }

                bool valid = true;
                int[] indexCounts = new int[mesh.subMeshCount];
                for (int s = 0; s < mesh.subMeshCount; s++)
                {
                    if (materials[s] == null)
                    {
                        valid = false;
                        break;
                    }
                    int[] triangles = mesh.GetTriangles(s);
                    if (triangles == null || triangles.Length == 0)
                    {
                        valid = false;
                        break;
                    }
                    indexCounts[s] = triangles.Length;
                }
                if (!valid)
                {
                    candidate.Excluded = true;
                    dropped++;
                    continue;
                }

                candidate.Mesh = mesh;
                candidate.Materials = materials;
                candidate.IndexCounts = indexCounts;
            }

            if (dropped > 0)
                Log("prepared kept=" + (candidates.Count - dropped).ToString(CultureInfo.InvariantCulture) +
                    " dropped=" + dropped.ToString(CultureInfo.InvariantCulture));

            int write = 0;
            for (int i = 0; i < candidates.Count; i++)
            {
                if (!candidates[i].Excluded)
                    candidates[write++] = candidates[i];
            }
            if (write < candidates.Count)
                candidates.RemoveRange(write, candidates.Count - write);
        }

        private static bool ResolveGroups()
        {
            for (int pass = 0; pass < MaximumPasses; pass++)
            {
                groups.Clear();
                usableGroups.Clear();
                for (int i = 0; i < candidates.Count; i++)
                {
                    Candidate candidate = candidates[i];
                    if (candidate.Excluded)
                        continue;
                    for (int s = 0; s < candidate.Materials.Length; s++)
                    {
                        GroupKey key = new GroupKey
                        {
                            CellX = candidate.CellX,
                            CellZ = candidate.CellZ,
                            MaterialId = candidate.Materials[s].GetInstanceID(),
                        };
                        List<SubMeshRef> list;
                        if (!groups.TryGetValue(key, out list))
                        {
                            list = new List<SubMeshRef>(4);
                            groups[key] = list;
                        }
                        list.Add(new SubMeshRef { CandidateIndex = i, SubMesh = s });
                    }
                }

                foreach (KeyValuePair<GroupKey, List<SubMeshRef>> pair in groups)
                {
                    long weight = 0;
                    for (int r = 0; r < pair.Value.Count; r++)
                    {
                        SubMeshRef reference = pair.Value[r];
                        weight += candidates[reference.CandidateIndex].IndexCounts[reference.SubMesh];
                    }
                    usableGroups[pair.Key] = pair.Value.Count >= 2 && weight <= MaximumVerticesPerGroup;
                }

                coveredSubMeshes.Clear();
                foreach (KeyValuePair<GroupKey, List<SubMeshRef>> pair in groups)
                {
                    if (!usableGroups[pair.Key])
                        continue;
                    for (int r = 0; r < pair.Value.Count; r++)
                    {
                        int id = pair.Value[r].CandidateIndex;
                        int count;
                        coveredSubMeshes.TryGetValue(id, out count);
                        coveredSubMeshes[id] = count + 1;
                    }
                }

                bool changed = false;
                for (int i = 0; i < candidates.Count; i++)
                {
                    Candidate candidate = candidates[i];
                    if (candidate.Excluded)
                        continue;
                    int covered;
                    coveredSubMeshes.TryGetValue(i, out covered);
                    if (covered < candidate.Materials.Length)
                    {
                        candidate.Excluded = true;
                        changed = true;
                    }
                }
                if (!changed)
                    return true;
            }
            return false;
        }

        private static bool TryBuildBatch(Transform root, Matrix4x4 toLocal,
                                          List<SubMeshRef> refs, out int vertices)
        {
            vertices = 0;
            List<Vector3> vertexScratch = new List<Vector3>(1024);
            List<Vector3> normalScratch = new List<Vector3>(1024);
            List<Vector2> uvScratch = new List<Vector2>(1024);
            List<Vector4> uv1Scratch = new List<Vector4>(1024);
            List<Vector4> uv2Scratch = new List<Vector4>(1024);
            List<Vector4> tangentScratch = new List<Vector4>(1024);
            List<Color32> colorScratch = new List<Color32>(1024);
            List<int> triangleScratch = new List<int>(2048);
            bool anyUv1 = false;
            bool anyUv2 = false;
            bool anyTangent = false;
            bool anyColor = false;
            List<Vector4> channelScratch = new List<Vector4>(1024);

            Material material = null;
            for (int i = 0; i < refs.Count; i++)
            {
                Candidate candidate = candidates[refs[i].CandidateIndex];
                MeshRenderer renderer = candidate.Renderer;
                if (renderer == null)
                    return false;
                Mesh source = candidate.Mesh;
                if (source == null || !source.isReadable)
                    return false;
                Matrix4x4 matrix = toLocal * renderer.transform.localToWorldMatrix;
                Vector3[] sourceVertices = source.vertices;
                Vector3[] sourceNormals = source.normals;
                Vector2[] sourceUvs = source.uv;
                int[] sourceTriangles = source.GetTriangles(refs[i].SubMesh);
                if (sourceVertices.Length == 0 || sourceTriangles.Length == 0)
                    return false;
                if (vertices + sourceVertices.Length > MaximumVerticesPerGroup)
                    return false;

                if (material == null)
                    material = candidate.Materials[refs[i].SubMesh];

                int baseIndex = vertexScratch.Count;
                for (int k = 0; k < sourceVertices.Length; k++)
                {
                    vertexScratch.Add(matrix.MultiplyPoint3x4(sourceVertices[k]));
                    normalScratch.Add(sourceNormals.Length == sourceVertices.Length
                        ? matrix.MultiplyVector(sourceNormals[k])
                        : Vector3.up);
                    uvScratch.Add(sourceUvs.Length == sourceVertices.Length
                        ? sourceUvs[k]
                        : Vector2.zero);
                }

                channelScratch.Clear();
                source.GetUVs(1, channelScratch);
                if (channelScratch.Count == sourceVertices.Length)
                {
                    anyUv1 = true;
                    for (int k = 0; k < channelScratch.Count; k++)
                        uv1Scratch.Add(channelScratch[k]);
                }
                else
                {
                    for (int k = 0; k < sourceVertices.Length; k++)
                        uv1Scratch.Add(Vector4.zero);
                }

                channelScratch.Clear();
                source.GetUVs(2, channelScratch);
                if (channelScratch.Count == sourceVertices.Length)
                {
                    anyUv2 = true;
                    for (int k = 0; k < channelScratch.Count; k++)
                        uv2Scratch.Add(channelScratch[k]);
                }
                else
                {
                    for (int k = 0; k < sourceVertices.Length; k++)
                        uv2Scratch.Add(Vector4.zero);
                }

                Vector4[] sourceTangents = source.tangents;
                if (sourceTangents.Length == sourceVertices.Length)
                {
                    anyTangent = true;
                    for (int k = 0; k < sourceTangents.Length; k++)
                        tangentScratch.Add(sourceTangents[k]);
                }
                else
                {
                    for (int k = 0; k < sourceVertices.Length; k++)
                        tangentScratch.Add(Vector4.zero);
                }

                Color32[] sourceColors = source.colors32;
                if (sourceColors.Length == sourceVertices.Length)
                {
                    anyColor = true;
                    for (int k = 0; k < sourceColors.Length; k++)
                        colorScratch.Add(sourceColors[k]);
                }
                else
                {
                    for (int k = 0; k < sourceVertices.Length; k++)
                        colorScratch.Add(new Color32(255, 255, 255, 255));
                }

                for (int k = 0; k < sourceTriangles.Length; k++)
                    triangleScratch.Add(baseIndex + sourceTriangles[k]);
                vertices += sourceVertices.Length;
            }

            if (vertices == 0 || triangleScratch.Count == 0 || material == null)
                return false;

            Mesh combined = new Mesh();
            combined.name = BatchName;
            if (vertices > 65000)
                combined.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            combined.SetVertices(vertexScratch);
            combined.SetNormals(normalScratch);
            combined.SetUVs(0, uvScratch);
            if (anyUv1)
                combined.SetUVs(1, uv1Scratch);
            if (anyUv2)
                combined.SetUVs(2, uv2Scratch);
            if (anyTangent)
                combined.SetTangents(tangentScratch);
            if (anyColor)
                combined.SetColors(colorScratch);
            combined.SetTriangles(triangleScratch, 0);

            Vector3 min = vertexScratch[0];
            Vector3 max = min;
            for (int i = 1; i < vertexScratch.Count; i++)
            {
                Vector3 v = vertexScratch[i];
                if (v.x < min.x) min.x = v.x;
                if (v.y < min.y) min.y = v.y;
                if (v.z < min.z) min.z = v.z;
                if (v.x > max.x) max.x = v.x;
                if (v.y > max.y) max.y = v.y;
                if (v.z > max.z) max.z = v.z;
            }
            combined.bounds = new Bounds((min + max) * 0.5f, max - min);

            MeshRenderer sourceRenderer = candidates[refs[0].CandidateIndex].Renderer;
            GameObject host = new GameObject(BatchName);
            host.layer = sourceRenderer.gameObject.layer;
            host.transform.SetParent(root, false);
            MeshFilter batchFilter = host.AddComponent<MeshFilter>();
            MeshRenderer batchRenderer = host.AddComponent<MeshRenderer>();
            batchFilter.sharedMesh = combined;
            batchRenderer.sharedMaterial = material;
            batchRenderer.shadowCastingMode = sourceRenderer.shadowCastingMode;
            batchRenderer.receiveShadows = sourceRenderer.receiveShadows;
            batchObjects.Add(host);
            batchMeshes.Add(combined);
            return true;
        }

        private static bool TryClaimCandidate(Candidate candidate)
        {
            MeshRenderer renderer = candidate.Renderer;
            if (renderer == null || !renderer.enabled)
                return false;
            if (renderer.GetComponent<MeshFilter>().sharedMesh != candidate.Mesh)
                return false;
            Material[] liveMaterials = renderer.sharedMaterials;
            if (liveMaterials == null || liveMaterials.Length != candidate.Materials.Length)
                return false;
            for (int i = 0; i < liveMaterials.Length; i++)
            {
                if (!ReferenceEquals(liveMaterials[i], candidate.Materials[i]))
                    return false;
            }

            PortableRuntimeV2ExteriorRendererAuthorityKind kind =
                PortableRuntimeV2ExteriorRendererAuthorityRegistry.GetAuthorityKind(renderer);
            if (kind != PortableRuntimeV2ExteriorRendererAuthorityKind.None)
                return false;

            if (!PortableRuntimeV2ExteriorRendererAuthorityRegistry.TryClaimVisualAuthority(
                    renderer, ownerId,
                    PortableRuntimeV2ExteriorRendererAuthorityKind.FullV2))
                return false;

            renderer.enabled = false;
            claimed.Add(renderer);
            return true;
        }

        private static void Tick()
        {
            if (!Enabled || claimed.Count == 0)
                return;
            guardCounter++;
            if (guardCounter % GuardFrameInterval != 0)
                return;

            if (locationObject == null)
            {
                Restore();
                return;
            }

            for (int i = 0; i < claimed.Count; i++)
            {
                MeshRenderer renderer = claimed[i];
                if (renderer == null ||
                    renderer.enabled ||
                    !PortableRuntimeV2ExteriorRendererAuthorityRegistry.IsOwner(
                        renderer, ownerId,
                        PortableRuntimeV2ExteriorRendererAuthorityKind.FullV2))
                {
                    Log("guard-release lost=" + i.ToString(CultureInfo.InvariantCulture));
                    Restore();
                    return;
                }
            }
        }

        private static void Restore()
        {
            for (int i = 0; i < claimed.Count; i++)
            {
                MeshRenderer renderer = claimed[i];
                if (renderer != null)
                {
                    PortableRuntimeV2ExteriorRendererAuthorityRegistry.ReleaseVisualAuthority(
                        renderer, ownerId,
                        PortableRuntimeV2ExteriorRendererAuthorityKind.FullV2);
                    renderer.enabled = true;
                }
            }
            claimed.Clear();
            for (int i = 0; i < disabledTiers.Count; i++)
                if (disabledTiers[i] != null)
                    disabledTiers[i].enabled = true;
            disabledTiers.Clear();
            for (int i = 0; i < batchObjects.Count; i++)
                if (batchObjects[i] != null)
                    UnityEngine.Object.Destroy(batchObjects[i]);
            batchObjects.Clear();
            for (int i = 0; i < batchMeshes.Count; i++)
                if (batchMeshes[i] != null)
                    UnityEngine.Object.Destroy(batchMeshes[i]);
            batchMeshes.Clear();
            candidates.Clear();
            groups.Clear();
            usableGroups.Clear();
            coveredSubMeshes.Clear();
            locationObject = null;
        }

        private static void Log(string detail)
        {
            if (logCount >= LogLimit)
                return;
            logCount++;
            Debug.Log("[PRV2 BLOCKBATCH] " + detail);
        }
    }

    /// <summary>
    /// Small accessor so the batch can use the culler's exact eligibility rule
    /// without duplicating the hierarchy/component test.
    /// </summary>
    internal static class PortableRuntimeV2ExteriorCombinedModelsDistanceCullingProfileAccess
    {
        internal static bool IsEligible(MeshRenderer renderer)
        {
            return PortableRuntimeV2ExteriorCombinedModelsDistanceCullingManager.IsEligibleNormalExteriorCombinedModels(renderer);
        }
    }
}
