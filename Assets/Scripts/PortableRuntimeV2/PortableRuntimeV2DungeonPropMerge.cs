// Project:         Daggerfall Unity
// Copyright:       Copyright (C) 2009-2023 Daggerfall Workshop
// Web Site:        http://www.dfworkshop.net
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
// Source Code:     https://github.com/Interkarma/daggerfall-unity

using System.Collections.Generic;
using System.Globalization;
using DaggerfallWorkshop.Game;
using UnityEngine;
using UnityEngine.Rendering;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    /// <summary>
    /// Collapses the dungeon's static props into one mesh per material per block.
    ///
    /// A dungeon submits every prop as its own renderer: the census counts 80
    /// models under the block's "Models" node and 55 action models, against 88
    /// billboards - 135 of 251 visible renderers, while the frame is draw-call
    /// bound at roughly 0.08 ms per call. Merging by material rather than by
    /// object is what makes that disappear: props rarely share a whole material
    /// list, but they constantly share individual textures, so every triangle
    /// that draws texture X goes into the same mesh.
    ///
    /// Only objects that cannot move are merged - anything carrying an action,
    /// a door or an animation is left untouched - and colliders, transforms and
    /// the original objects all stay in place, so the change is reversible.
    ///
    /// Lab gate: DFU_PROP_MERGE=1.
    /// </summary>
    internal sealed class PortableRuntimeV2DungeonPropMerge : MonoBehaviour
    {
        private const string Variable = "DFU_PROP_MERGE";
        private const string BatchName = "PortablePropBatch";
        private const int MaximumPasses = 3;
        private const int LogLimit = 12;
        private const float PassIntervalSeconds = 2f;

        private static int enabledState = -1;
        private static PortableRuntimeV2DungeonPropMerge instance;
        private static int logCount;

        private struct SubMeshRef
        {
            public MeshRenderer Renderer;
            public int SubMesh;
        }

        private DaggerfallDungeon currentDungeon;
        private int passes;
        private float nextAttempt;

        private readonly List<GameObject> batchObjects = new List<GameObject>(64);
        private readonly List<Mesh> batchMeshes = new List<Mesh>(64);
        private readonly List<MeshRenderer> suppressed = new List<MeshRenderer>(256);
        private readonly HashSet<int> suppressedIds = new HashSet<int>();
        private readonly Dictionary<Material, List<SubMeshRef>> groups =
            new Dictionary<Material, List<SubMeshRef>>();
        private readonly List<Material> groupKeys = new List<Material>();
        private readonly List<MeshRenderer> mergedThisGroup = new List<MeshRenderer>(32);
        private readonly Dictionary<int, int> coveredSubMeshes = new Dictionary<int, int>(256);
        private readonly List<Vector3> verticesScratch = new List<Vector3>(8192);
        private readonly List<Vector3> normalsScratch = new List<Vector3>(8192);
        private readonly List<Vector2> uvsScratch = new List<Vector2>(8192);
        private readonly List<int> trianglesScratch = new List<int>(16384);
        private readonly List<MeshRenderer> candidates = new List<MeshRenderer>(256);

        internal static bool Enabled
        {
            get
            {
                if (enabledState < 0)
                    enabledState = System.Environment.GetEnvironmentVariable(Variable) == "1" ? 1 : 0;
                return enabledState == 1;
            }
        }

        internal static void Install(Transform owner)
        {
            if (instance != null || !Enabled)
                return;

            GameObject host = new GameObject("Portable Runtime V2 Dungeon Prop Merge");
            host.hideFlags = HideFlags.HideInHierarchy;
            if (owner != null)
                host.transform.SetParent(owner, false);
            else
                DontDestroyOnLoad(host);
            instance = host.AddComponent<PortableRuntimeV2DungeonPropMerge>();
        }

        private void Update()
        {
            if (!Enabled)
                return;
            if (Time.unscaledTime < nextAttempt)
                return;
            nextAttempt = Time.unscaledTime + PassIntervalSeconds;

            DaggerfallDungeon dungeon = FindDungeon();
            if (dungeon == null)
            {
                if (currentDungeon != null)
                    Restore();
                return;
            }

            if (dungeon != currentDungeon)
            {
                Restore();
                currentDungeon = dungeon;
                passes = 0;
            }

            // Blocks stream in over the first seconds of a dungeon load, so the
            // pass runs a few times instead of once; already merged renderers are
            // skipped by identity.
            if (passes >= MaximumPasses)
                return;
            passes++;
            MergePass(dungeon, passes);
        }

        private static DaggerfallDungeon FindDungeon()
        {
            try
            {
                // GameManager.PlayerEnterExit resolves through the tag lookup
                // that logs and throws while no player exists, so the dungeon
                // has to come from the object Unity itself can find.
                GameObject playerObject = GameObject.FindGameObjectWithTag("Player");
                if (playerObject == null)
                    return null;
                PlayerEnterExit enterExit = playerObject.GetComponent<PlayerEnterExit>();
                if (enterExit == null || !enterExit.IsPlayerInsideDungeon)
                    return null;
                return enterExit.Dungeon;
            }
            catch (System.Exception)
            {
                return null;
            }
        }

        private void MergePass(DaggerfallDungeon dungeon, int pass)
        {
            DaggerfallRDBBlock[] blocks = dungeon.GetComponentsInChildren<DaggerfallRDBBlock>(true);
            int sources = 0;
            int batches = 0;
            int vertices = 0;

            for (int b = 0; b < blocks.Length; b++)
            {
                DaggerfallRDBBlock block = blocks[b];
                if (block == null)
                    continue;

                candidates.Clear();
                DaggerfallMesh[] meshes = block.GetComponentsInChildren<DaggerfallMesh>(true);
                for (int i = 0; i < meshes.Length; i++)
                {
                    MeshRenderer renderer = CandidateRenderer(meshes[i], block.transform);
                    if (renderer != null)
                        candidates.Add(renderer);
                }
                if (candidates.Count == 0)
                    continue;

                groups.Clear();
                groupKeys.Clear();
                for (int i = 0; i < candidates.Count; i++)
                {
                    MeshRenderer renderer = candidates[i];
                    MeshFilter filter = renderer.GetComponent<MeshFilter>();
                    Mesh mesh = filter.sharedMesh;
                    Material[] materials = renderer.sharedMaterials;
                    if (materials == null || materials.Length != mesh.subMeshCount)
                        continue;
                    for (int s = 0; s < materials.Length; s++)
                    {
                        Material material = materials[s];
                        if (material == null)
                            continue;
                        List<SubMeshRef> list;
                        if (!groups.TryGetValue(material, out list))
                        {
                            list = new List<SubMeshRef>(16);
                            groups[material] = list;
                            groupKeys.Add(material);
                        }
                        SubMeshRef reference = new SubMeshRef();
                        reference.Renderer = renderer;
                        reference.SubMesh = s;
                        list.Add(reference);
                    }
                }

                for (int g = 0; g < groupKeys.Count; g++)
                {
                    List<SubMeshRef> list = groups[groupKeys[g]];
                    if (list.Count < 2)
                        continue;
                    int combined;
                    if (TryCombineGroup(block.transform, groupKeys[g], list, out combined))
                    {
                        batches++;
                        vertices += combined;
                        for (int i = 0; i < mergedThisGroup.Count; i++)
                        {
                            int id = mergedThisGroup[i].GetInstanceID();
                            int count;
                            coveredSubMeshes.TryGetValue(id, out count);
                            coveredSubMeshes[id] = count + 1;
                        }
                        mergedThisGroup.Clear();
                    }
                }

                // A renderer may be suppressed only when every one of its
                // submeshes ended up in a batch; suppressing it earlier would
                // delete the submeshes whose material group was too small.
                for (int i = 0; i < candidates.Count; i++)
                {
                    MeshRenderer renderer = candidates[i];
                    if (renderer == null)
                        continue;
                    Material[] materials = renderer.sharedMaterials;
                    if (materials == null || materials.Length == 0)
                        continue;
                    int covered;
                    if (!coveredSubMeshes.TryGetValue(renderer.GetInstanceID(), out covered) ||
                        covered < materials.Length)
                        continue;
                    if (suppressedIds.Contains(renderer.GetInstanceID()))
                        continue;
                    renderer.enabled = false;
                    suppressed.Add(renderer);
                    suppressedIds.Add(renderer.GetInstanceID());
                    sources++;
                }
                coveredSubMeshes.Clear();
            }

            if (logCount < LogLimit && (sources > 0 || pass == MaximumPasses))
            {
                logCount++;
                Debug.Log("[PRV2 PROPMERGE] pass=" + pass.ToString(CultureInfo.InvariantCulture) +
                    " blocks=" + blocks.Length.ToString(CultureInfo.InvariantCulture) +
                    " sources=" + sources.ToString(CultureInfo.InvariantCulture) +
                    " batches=" + batches.ToString(CultureInfo.InvariantCulture) +
                    " verts=" + vertices.ToString(CultureInfo.InvariantCulture) +
                    " owned=" + suppressed.Count.ToString(CultureInfo.InvariantCulture));
            }
        }

        /// <summary>
        /// Renderer of a prop that may be merged, or null. Only the block's
        /// container nodes are excluded by name; their children are exactly the
        /// props this pass exists for.
        ///
        /// Component checks are by *name*: naming the action and animation types
        /// here would reference them from managed code for the first time, which
        /// makes IL2CPP pull their engine modules back into libunity and moves
        /// the loader's resolver addresses.
        /// </summary>
        private MeshRenderer CandidateRenderer(DaggerfallMesh mesh, Transform blockTransform)
        {
            if (mesh == null)
                return null;

            GameObject go = mesh.gameObject;
            if (go.name == "Models" || go.name == "Action Models")
                return null;
            if (!go.activeInHierarchy)
                return null;
            if (HasDynamicComponent(go))
                return null;
            if (!go.transform.IsChildOf(blockTransform))
                return null;

            MeshFilter filter = mesh.GetComponent<MeshFilter>();
            MeshRenderer renderer = mesh.GetComponent<MeshRenderer>();
            if (filter == null || renderer == null)
                return null;
            if (!renderer.enabled)
                return null;
            if (suppressedIds.Contains(renderer.GetInstanceID()))
                return null;
            Mesh meshData = filter.sharedMesh;
            if (meshData == null || !meshData.isReadable || meshData.subMeshCount == 0)
                return null;
            return renderer;
        }

        private static readonly string[] DynamicComponentNames =
        {
            "DaggerfallAction",
            "DaggerfallActionDoor",
            "DaggerfallActionDoorSpecial",
            "AnimatedMaterial",
            "Animator",
            "Animation",
            "DaggerfallBillboard",
        };

        private static bool HasDynamicComponent(GameObject go)
        {
            Component[] components = go.GetComponents<Component>();
            for (int i = 0; i < components.Length; i++)
            {
                if (components[i] == null)
                    continue;
                string name = components[i].GetType().Name;
                for (int n = 0; n < DynamicComponentNames.Length; n++)
                    if (name == DynamicComponentNames[n])
                        return true;
            }
            return false;
        }

        private bool TryCombineGroup(
            Transform blockTransform,
            Material material,
            List<SubMeshRef> list,
            out int vertices)
        {
            vertices = 0;
            verticesScratch.Clear();
            normalsScratch.Clear();
            uvsScratch.Clear();
            trianglesScratch.Clear();
            mergedThisGroup.Clear();
            Matrix4x4 toLocal = blockTransform.worldToLocalMatrix;

            // Streams are concatenated by hand instead of Mesh.CombineMeshes:
            // that call makes IL2CPP pull the engine's mesh combination module
            // back into libunity, which grows the engine library and moves the
            // loader's resolver addresses.
            for (int i = 0; i < list.Count; i++)
            {
                MeshRenderer renderer = list[i].Renderer;
                if (renderer == null)
                    continue;
                MeshFilter filter = renderer.GetComponent<MeshFilter>();
                Mesh source = filter != null ? filter.sharedMesh : null;
                if (source == null || !source.isReadable)
                    continue;

                Matrix4x4 matrix = toLocal * renderer.transform.localToWorldMatrix;
                Vector3[] sourceVertices = source.vertices;
                Vector3[] sourceNormals = source.normals;
                Vector2[] sourceUvs = source.uv;
                int[] sourceTriangles = source.GetTriangles(list[i].SubMesh);
                if (sourceVertices.Length == 0 || sourceTriangles.Length == 0)
                    continue;

                int baseIndex = verticesScratch.Count;
                for (int k = 0; k < sourceVertices.Length; k++)
                {
                    verticesScratch.Add(matrix.MultiplyPoint3x4(sourceVertices[k]));
                    normalsScratch.Add(sourceNormals.Length == sourceVertices.Length
                        ? matrix.MultiplyVector(sourceNormals[k])
                        : Vector3.up);
                    uvsScratch.Add(sourceUvs.Length == sourceVertices.Length
                        ? sourceUvs[k]
                        : Vector2.zero);
                }
                for (int k = 0; k < sourceTriangles.Length; k++)
                    trianglesScratch.Add(baseIndex + sourceTriangles[k]);

                vertices += sourceVertices.Length;
                if (!mergedThisGroup.Contains(renderer))
                    mergedThisGroup.Add(renderer);
            }

            if (vertices == 0 || trianglesScratch.Count == 0)
                return false;

            Mesh combined = new Mesh();
            combined.name = BatchName;
            if (vertices > 65000)
                combined.indexFormat = IndexFormat.UInt32;
            combined.SetVertices(verticesScratch);
            combined.SetNormals(normalsScratch);
            combined.SetUVs(0, uvsScratch);
            combined.SetTriangles(trianglesScratch, 0);

            GameObject host = new GameObject(BatchName);
            host.transform.SetParent(blockTransform, false);
            MeshFilter batchFilter = host.AddComponent<MeshFilter>();
            MeshRenderer batchRenderer = host.AddComponent<MeshRenderer>();
            batchFilter.sharedMesh = combined;
            batchRenderer.sharedMaterial = material;
            // Renderer flags are deliberately left at the stock defaults: the
            // merged mesh must be lit and shadowed exactly like the props it
            // replaces, and writing those flags is another engine module that the
            // release build does not otherwise need.

            batchObjects.Add(host);
            batchMeshes.Add(combined);
            return true;
        }

        private void Restore()
        {
            for (int i = 0; i < suppressed.Count; i++)
                if (suppressed[i] != null)
                    suppressed[i].enabled = true;
            suppressed.Clear();
            suppressedIds.Clear();

            for (int i = 0; i < batchObjects.Count; i++)
                if (batchObjects[i] != null)
                    Destroy(batchObjects[i]);
            batchObjects.Clear();

            for (int i = 0; i < batchMeshes.Count; i++)
                if (batchMeshes[i] != null)
                    Destroy(batchMeshes[i]);
            batchMeshes.Clear();

            currentDungeon = null;
            passes = 0;
        }

        private void OnDisable()
        {
            Restore();
        }

        private void OnDestroy()
        {
            Restore();
        }
    }
}
