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
    /// Draws a dungeon block's flats as one mesh per material.
    ///
    /// Every dungeon flat is its own GameObject with its own four-vertex mesh:
    /// a dungeon holds 742 of them, and the 50-odd visible at any moment are 50
    /// submissions in a frame that is draw-call bound. The engine already solves
    /// this for exteriors with DaggerfallBillboardBatch; its own comment says
    /// dungeon support "will be added later". This is that later.
    ///
    /// The picture cannot shift, because every flat receives the *same* facing
    /// rotation (LookRotation of the flattened camera forward), so baking that
    /// rotation into the merged vertices is exact, and the merged mesh keeps the
    /// source material object - same shader, same atlas, same alpha cutoff.
    ///
    /// Animated flats (torches, fires) are included, but each quad keeps its own
    /// animation frame: the source component keeps running on the suppressed
    /// object and its current frame is copied into the merged UVs, so flames do
    /// not fall into lockstep.
    ///
    /// Only flats that cannot move on their own are merged; markers, NPCs,
    /// treasure, action targets and modded flats stay exactly as they are.
    /// Colliders and the original objects are untouched - only their renderers
    /// are suppressed, so the change is reversible.
    ///
    /// Lab gate: DFU_DUNGEON_FLATS_BATCH=1.
    /// </summary>
    internal sealed class PortableRuntimeV2DungeonFlatsBatch : MonoBehaviour
    {
        private const string Variable = "DFU_DUNGEON_FLATS_BATCH";
        private const string BatchName = "PortableFlatsBatch";
        private const int MaximumPasses = 3;
        private const int LogLimit = 12;
        private const float PassIntervalSeconds = 2f;
        private const float AngleThresholdDegrees = 0.5f;
        private const int EditorFlatsArchive = 199;
        private const int TreasureArchive = 216;

        private sealed class Quad
        {
            public DaggerfallBillboard Billboard;
            public MeshRenderer Owner;
            public MeshFilter Filter;
            public Vector3 WorldPosition;
            public Vector3[] Vertices;
            public Vector3[] Normals;
            public Vector2[] Uvs;
            public int Frame;
            public bool Animated;
        }

        private sealed class Batch
        {
            public GameObject Host;
            public Mesh Mesh;
            public MeshRenderer Renderer;
            public MeshRenderer StockRenderer;
            public MeshRenderer ArrayRenderer;
            public Renderer FallbackProbe;
            public List<Quad> Quads;
            public Vector3[] VertexBuffer;
            public Vector3[] NormalBuffer;
            public Vector2[] UvBuffer;
        }

        private static int enabledState = -1;
        private static PortableRuntimeV2DungeonFlatsBatch instance;
        private static int logCount;

        private DaggerfallDungeon currentDungeon;
        private int passes;
        private float nextAttempt;
        private Quaternion lastRotation;
        private bool hasSample;

        private readonly List<Batch> batches = new List<Batch>(64);
        private readonly List<MeshRenderer> suppressed = new List<MeshRenderer>(256);
        private readonly HashSet<int> suppressedIds = new HashSet<int>();
        private readonly Dictionary<Material, List<Quad>> groups =
            new Dictionary<Material, List<Quad>>();
        private readonly List<Material> groupKeys = new List<Material>();
        private readonly List<Vector2> uvScratch = new List<Vector2>(4);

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

            GameObject host = new GameObject("Portable Runtime V2 Dungeon Flats Batch");
            host.hideFlags = HideFlags.HideInHierarchy;
            if (owner != null)
                host.transform.SetParent(owner, false);
            else
                DontDestroyOnLoad(host);
            instance = host.AddComponent<PortableRuntimeV2DungeonFlatsBatch>();
        }

        private void Update()
        {
            if (!Enabled)
                return;

            Camera camera = Camera.main;
            if (camera == null)
                return;

            // Facing depends on camera rotation only - the stock code builds the
            // look direction from the camera forward with Y flattened, so moving
            // the camera without turning changes nothing.
            bool turning = !hasSample ||
                Quaternion.Angle(camera.transform.rotation, lastRotation) > AngleThresholdDegrees;
            if (turning)
            {
                lastRotation = camera.transform.rotation;
                hasSample = true;
                Rebuild(camera);
            }

            UpdateAnimation();
            MirrorBlockVisibility();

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

            if (passes >= MaximumPasses)
            {
                RefreshProbes();
                return;
            }
            passes++;
            CollectPass(dungeon, passes);
            Rebuild(camera);
        }

        private static DaggerfallDungeon FindDungeon()
        {
            try
            {
                // Same rule as the prop merge: the GameManager player property
                // throws before the player exists, so resolve the component from
                // the tagged object instead.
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

        private void CollectPass(DaggerfallDungeon dungeon, int pass)
        {
            DaggerfallRDBBlock[] blocks = dungeon.GetComponentsInChildren<DaggerfallRDBBlock>(true);
            int flats = 0;
            int merged = 0;
            int skipped = 0;

            for (int b = 0; b < blocks.Length; b++)
            {
                DaggerfallRDBBlock block = blocks[b];
                if (block == null)
                    continue;

                DaggerfallBillboard[] billboards = block.GetComponentsInChildren<DaggerfallBillboard>(true);
                if (billboards.Length == 0)
                    continue;

                groups.Clear();
                groupKeys.Clear();

                for (int i = 0; i < billboards.Length; i++)
                {
                    DaggerfallBillboard billboard = billboards[i];
                    flats++;
                    Quad quad = CandidateQuad(billboard, block.transform);
                    if (quad == null)
                    {
                        skipped++;
                        continue;
                    }

                    Material material = quad.Owner.sharedMaterial;
                    List<Quad> list;
                    if (!groups.TryGetValue(material, out list))
                    {
                        list = new List<Quad>(16);
                        groups[material] = list;
                        groupKeys.Add(material);
                    }
                    list.Add(quad);
                }

                for (int g = 0; g < groupKeys.Count; g++)
                {
                    List<Quad> list = groups[groupKeys[g]];
                    if (list.Count < 2)
                        continue;
                    Batch batch = CreateBatch(block.transform, groupKeys[g], list);
                    if (batch == null)
                        continue;
                    merged += list.Count;
                    // Only flats whose quad entered a batch may be suppressed; a
                    // material with a single member stays on the stock path.
                    for (int i = 0; i < list.Count; i++)
                    {
                        MeshRenderer renderer = list[i].Owner;
                        if (renderer == null || suppressedIds.Contains(renderer.GetInstanceID()))
                            continue;
                        renderer.enabled = false;
                        suppressed.Add(renderer);
                        suppressedIds.Add(renderer.GetInstanceID());
                    }
                }
            }

            if (logCount < LogLimit && (merged > 0 || pass == MaximumPasses))
            {
                logCount++;
                Debug.Log("[PRV2 FLATBATCH] pass=" + pass.ToString(CultureInfo.InvariantCulture) +
                    " blocks=" + blocks.Length.ToString(CultureInfo.InvariantCulture) +
                    " flats=" + flats.ToString(CultureInfo.InvariantCulture) +
                    " merged=" + merged.ToString(CultureInfo.InvariantCulture) +
                    " skipped=" + skipped.ToString(CultureInfo.InvariantCulture) +
                    " batches=" + batches.Count.ToString(CultureInfo.InvariantCulture));
            }
        }

        /// <summary>
        /// Flat that may be merged, or null. Everything that can change its own
        /// position or identity is excluded; the tests use the billboard's own
        /// summary plus component *names*, because naming the action or animation
        /// types from managed code pulls their engine modules back into libunity
        /// and moves the loader's resolver addresses.
        /// </summary>
        private Quad CandidateQuad(DaggerfallBillboard billboard, Transform blockTransform)
        {
            if (billboard == null)
                return null;
            if (billboard.GetType() != typeof(DaggerfallBillboard))
                return null;
            if (billboard.FaceY)
                return null;

            BillboardSummary summary = billboard.Summary;
            if (summary.IsMobile)
                return null;
            if (!summary.AtlasedMaterial)
                return null;
            if (summary.Archive == EditorFlatsArchive || summary.Archive == TreasureArchive)
                return null;
            if (summary.ImportedTextures.HasImportedTextures)
                return null;

            GameObject go = billboard.gameObject;
            if (!go.activeInHierarchy || go.transform.childCount != 0)
                return null;
            if (HasDynamicComponent(go))
                return null;
            if (!go.transform.IsChildOf(blockTransform))
                return null;

            MeshRenderer renderer = billboard.GetComponent<MeshRenderer>();
            MeshFilter filter = billboard.GetComponent<MeshFilter>();
            if (renderer == null || filter == null)
                return null;
            if (!renderer.enabled || renderer.forceRenderingOff)
                return null;
            if (suppressedIds.Contains(renderer.GetInstanceID()))
                return null;
            Mesh mesh = filter.sharedMesh;
            if (mesh == null || !mesh.isReadable)
                return null;
            Vector3[] vertices = mesh.vertices;
            Vector3[] normals = mesh.normals;
            Vector2[] uvs = mesh.uv;
            if (vertices.Length != 4 || normals.Length != 4 || uvs.Length != 4 ||
                mesh.triangles.Length != 6)
                return null;
            if (renderer.sharedMaterial == null)
                return null;

            Quad quad = new Quad();
            quad.Billboard = billboard;
            quad.Owner = renderer;
            quad.Filter = filter;
            quad.WorldPosition = billboard.transform.position;
            quad.Vertices = vertices;
            quad.Normals = normals;
            quad.Uvs = uvs;
            quad.Frame = summary.CurrentFrame;
            quad.Animated = summary.AnimatedMaterial;
            return quad;
        }

        private static readonly string[] DynamicComponentNames =
        {
            "DaggerfallAction",
            "DaggerfallActionDoor",
            "DaggerfallActionDoorSpecial",
            "AnimatedMaterial",
            "Animator",
            "Animation",
            "DaggerfallMarker",
            "StaticNPC",
            "DaggerfallActionCollision",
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

        private Batch CreateBatch(Transform blockTransform, Material material, List<Quad> quads)
        {
            int vertexCount = quads.Count * 4;
            Vector3[] vertices = new Vector3[vertexCount];
            Vector3[] normals = new Vector3[vertexCount];
            Vector2[] uvs = new Vector2[vertexCount];
            int[] triangles = new int[quads.Count * 6];

            for (int i = 0; i < quads.Count; i++)
            {
                Quad quad = quads[i];
                for (int v = 0; v < 4; v++)
                    uvs[i * 4 + v] = quad.Uvs[v];
                int b = i * 4;
                triangles[i * 6 + 0] = b + 0;
                triangles[i * 6 + 1] = b + 1;
                triangles[i * 6 + 2] = b + 2;
                triangles[i * 6 + 3] = b + 3;
                triangles[i * 6 + 4] = b + 2;
                triangles[i * 6 + 5] = b + 1;
            }

            Mesh mesh = new Mesh();
            mesh.name = BatchName;
            if (vertexCount > 65000)
                mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);

            GameObject host = new GameObject(BatchName);
            host.transform.SetParent(blockTransform, false);
            host.layer = quads[0].Owner.gameObject.layer;
            MeshFilter filter = host.AddComponent<MeshFilter>();
            MeshRenderer renderer = host.AddComponent<MeshRenderer>();
            filter.sharedMesh = mesh;
            renderer.sharedMaterial = material;
            // The source flats force shadows off (or two-sided) explicitly; a
            // renderer created at runtime defaults to On and would cast shadows
            // the original never did.
            renderer.shadowCastingMode = quads[0].Owner.shadowCastingMode;
            renderer.receiveShadows = quads[0].Owner.receiveShadows;
            renderer.lightProbeUsage = quads[0].Owner.lightProbeUsage;
            renderer.reflectionProbeUsage = quads[0].Owner.reflectionProbeUsage;

            Transform models = blockTransform.Find("Models");
            Batch batch = new Batch();
            batch.Host = host;
            batch.Mesh = mesh;
            batch.Renderer = renderer;
            // The block presents itself through exactly one of these two
            // renderers: the array presentation (when applied) or the stock
            // combined mesh. Mirroring them directly is O(1) and cannot be
            // fooled by hierarchy order or by a renderer that dies with the
            // array owner's target.
            batch.StockRenderer = FindRenderer(models, "CombinedModels");
            batch.ArrayRenderer = FindRenderer(models, "CombinedModels.Array");
            batch.FallbackProbe = FindBlockProbe(models);
            // A newly created renderer defaults to enabled; the mirror pass
            // decides on the first frame.
            renderer.enabled = false;
            batch.Quads = quads;
            batch.VertexBuffer = vertices;
            batch.NormalBuffer = normals;
            batch.UvBuffer = uvs;
            batches.Add(batch);
            return batch;
        }

        /// <summary>
        /// Rewrites every batch for the current camera facing. Flats all share
        /// one rotation, so this rotates a few hundred vertices, not the scene.
        /// </summary>
        private void Rebuild(Camera camera)
        {
            if (batches.Count == 0)
                return;

            Quaternion facing = FacingRotation(camera);
            for (int b = 0; b < batches.Count; b++)
            {
                Batch batch = batches[b];
                if (batch == null || batch.Mesh == null || batch.Quads == null)
                    continue;

                int count = batch.Quads.Count * 4;
                if (batch.VertexBuffer == null || batch.VertexBuffer.Length != count)
                {
                    batch.VertexBuffer = new Vector3[count];
                    batch.NormalBuffer = new Vector3[count];
                }
                Vector3[] vertices = batch.VertexBuffer;
                Vector3[] normals = batch.NormalBuffer;
                Bounds bounds = new Bounds();
                int index = 0;
                Transform parent = batch.Host != null ? batch.Host.transform.parent : null;
                Matrix4x4 toLocal = parent != null ? parent.worldToLocalMatrix : Matrix4x4.identity;

                for (int q = 0; q < batch.Quads.Count; q++)
                {
                    Quad quad = batch.Quads[q];
                    for (int v = 0; v < 4; v++)
                    {
                        Vector3 world = quad.WorldPosition + facing * quad.Vertices[v];
                        vertices[index] = toLocal.MultiplyPoint3x4(world);
                        normals[index] = toLocal.MultiplyVector(facing * quad.Normals[v]);
                        if (index == 0)
                            bounds = new Bounds(vertices[index], Vector3.zero);
                        else
                            bounds.Encapsulate(vertices[index]);
                        index++;
                    }
                }

                batch.Mesh.SetVertices(vertices);
                batch.Mesh.SetNormals(normals);
                bounds.Expand(1f);
                batch.Mesh.bounds = bounds;
            }
        }

        /// <summary>
        /// Copies each animated flat's current frame into the merged UVs. The
        /// source component keeps running on the suppressed object, so every
        /// flame keeps its own phase instead of falling into lockstep.
        /// </summary>
        private void UpdateAnimation()
        {
            for (int b = 0; b < batches.Count; b++)
            {
                Batch batch = batches[b];
                if (batch == null || batch.UvBuffer == null || batch.Quads == null)
                    continue;

                bool dirty = false;
                for (int q = 0; q < batch.Quads.Count; q++)
                {
                    Quad quad = batch.Quads[q];
                    if (!quad.Animated || quad.Billboard == null || quad.Filter == null)
                        continue;
                    int frame = quad.Billboard.Summary.CurrentFrame;
                    if (frame == quad.Frame)
                        continue;
                    Mesh source = quad.Filter.sharedMesh;
                    if (source == null)
                        continue;
                    uvScratch.Clear();
                    source.GetUVs(0, uvScratch);
                    if (uvScratch.Count != 4)
                        continue;
                    for (int v = 0; v < 4; v++)
                        batch.UvBuffer[q * 4 + v] = uvScratch[v];
                    quad.Frame = frame;
                    dirty = true;
                }

                if (dirty)
                    batch.Mesh.SetUVs(0, batch.UvBuffer);
            }
        }

        private static Quaternion FacingRotation(Camera camera)
        {
            if (camera == null)
                return Quaternion.identity;
            Vector3 forward = camera.transform.forward;
            Vector3 direction = -new Vector3(forward.x, 0f, forward.z);
            if (direction.sqrMagnitude < 0.0001f)
                return Quaternion.identity;
            return Quaternion.LookRotation(direction);
        }

        /// <summary>
        /// A batch must disappear with its block. Block dormancy and the static
        /// visibility layer only disable renderers, so the batch follows the
        /// block's own presentation: the array target when the array presentation
        /// is applied, otherwise the stock combined mesh.
        /// </summary>
        private void MirrorBlockVisibility()
        {
            for (int i = 0; i < batches.Count; i++)
            {
                Batch batch = batches[i];
                if (batch == null || batch.Renderer == null)
                    continue;

                bool visible;
                if (batch.StockRenderer != null || batch.ArrayRenderer != null)
                {
                    visible =
                        (batch.StockRenderer != null && batch.StockRenderer.enabled &&
                            batch.StockRenderer.gameObject.activeInHierarchy) ||
                        (batch.ArrayRenderer != null && batch.ArrayRenderer.enabled &&
                            batch.ArrayRenderer.gameObject.activeInHierarchy);
                }
                else
                {
                    visible = batch.FallbackProbe == null ||
                        (batch.FallbackProbe.enabled && batch.FallbackProbe.gameObject.activeInHierarchy);
                }

                if (batch.Renderer.enabled != visible)
                    batch.Renderer.enabled = visible;
            }
        }

        private static MeshRenderer FindRenderer(Transform models, string name)
        {
            if (models == null)
                return null;
            Transform child = models.Find(name);
            return child != null ? child.GetComponent<MeshRenderer>() : null;
        }

        /// <summary>
        /// Last resort when a block has neither combined mesh: the first enabled
        /// renderer under "Models", or the first one at all.
        /// </summary>
        private static Renderer FindBlockProbe(Transform models)
        {
            if (models == null)
                return null;
            Renderer[] renderers = models.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
                if (renderers[i] != null && renderers[i].enabled)
                    return renderers[i];
            return renderers.Length > 0 ? renderers[0] : null;
        }

        /// <summary>
        /// Re-resolves the presentation renderers on the slow tick: the array
        /// owner destroys and rebuilds its target on a retire/re-apply, so the
        /// cached reference can become null. Unity reports a destroyed object as
        /// null here, which is why both slots are refreshed together.
        /// </summary>
        private void RefreshProbes()
        {
            for (int i = 0; i < batches.Count; i++)
            {
                Batch batch = batches[i];
                if (batch == null || batch.Host == null)
                    continue;
                Transform block = batch.Host.transform.parent;
                if (block == null)
                    continue;
                Transform models = block.Find("Models");
                MeshRenderer stock = FindRenderer(models, "CombinedModels");
                MeshRenderer array = FindRenderer(models, "CombinedModels.Array");
                if (stock != null)
                    batch.StockRenderer = stock;
                if (array != null)
                    batch.ArrayRenderer = array;
                if (batch.FallbackProbe == null)
                    batch.FallbackProbe = FindBlockProbe(models);
            }
        }

        private void Restore()
        {
            for (int i = 0; i < suppressed.Count; i++)
                if (suppressed[i] != null)
                    suppressed[i].enabled = true;
            suppressed.Clear();
            suppressedIds.Clear();

            for (int i = 0; i < batches.Count; i++)
            {
                Batch batch = batches[i];
                if (batch == null)
                    continue;
                if (batch.Host != null)
                    Destroy(batch.Host);
                if (batch.Mesh != null)
                    Destroy(batch.Mesh);
            }
            batches.Clear();
            groups.Clear();
            groupKeys.Clear();

            currentDungeon = null;
            passes = 0;
            hasSample = false;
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
