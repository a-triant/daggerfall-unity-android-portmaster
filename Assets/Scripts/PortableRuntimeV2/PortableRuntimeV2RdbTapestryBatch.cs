using System;
using System.Collections.Generic;
using System.Text;
using DaggerfallWorkshop;
using UnityEngine;
using UnityEngine.Rendering;

#if UNITY_EDITOR
namespace DaggerfallWorkshop.PortableRuntimeV2
{
    /// <summary>
    /// Reversibly batches only passive tapestry/banner renderers from one RDB block.
    /// The component and every generated Mesh are owned by that block generation.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PortableRuntimeV2RdbTapestryBatch : MonoBehaviour
    {
        public const int MinModelId = 42500;
        public const int MaxModelId = 42571;
        public const int MaxCandidatesPerBlock = 128;
        public const int MaxPagesPerBlock = 32;
        private const int MaxVerticesPerPage = 65535;

        [Serializable]
        public struct SourceCandidate
        {
            public int ModelId;
            public MeshRenderer Renderer;

            public SourceCandidate(int modelId, MeshRenderer renderer)
            {
                ModelId = modelId;
                Renderer = renderer;
            }
        }

        private sealed class PageGroup
        {
            public Material Material;
            public RendererState State;
            public string VertexLayout;
            public readonly List<CombineInstance> Instances = new List<CombineInstance>();
            public readonly List<MeshRenderer> Sources = new List<MeshRenderer>();
            public int EstimatedVertexCount;
        }

        private struct RendererState
        {
            public int Layer;
            public ShadowCastingMode ShadowCastingMode;
            public bool ReceiveShadows;
            public MotionVectorGenerationMode MotionVectorGenerationMode;
            public LightProbeUsage LightProbeUsage;
            public ReflectionProbeUsage ReflectionProbeUsage;
            public Transform ProbeAnchor;
            public int SortingLayerId;
            public int SortingOrder;
            public uint RenderingLayerMask;
            public bool AllowOcclusionWhenDynamic;
            public bool ForceRenderingOff;
            public int RendererPriority;

            public static RendererState Capture(MeshRenderer renderer)
            {
                RendererState state = new RendererState();
                state.Layer = renderer.gameObject.layer;
                state.ShadowCastingMode = renderer.shadowCastingMode;
                state.ReceiveShadows = renderer.receiveShadows;
                state.MotionVectorGenerationMode = renderer.motionVectorGenerationMode;
                state.LightProbeUsage = renderer.lightProbeUsage;
                state.ReflectionProbeUsage = renderer.reflectionProbeUsage;
                state.ProbeAnchor = renderer.probeAnchor;
                state.SortingLayerId = renderer.sortingLayerID;
                state.SortingOrder = renderer.sortingOrder;
                state.RenderingLayerMask = renderer.renderingLayerMask;
                state.AllowOcclusionWhenDynamic = renderer.allowOcclusionWhenDynamic;
                state.ForceRenderingOff = renderer.forceRenderingOff;
                state.RendererPriority = renderer.rendererPriority;
                return state;
            }

            public bool Matches(MeshRenderer renderer)
            {
                return Layer == renderer.gameObject.layer &&
                       ShadowCastingMode == renderer.shadowCastingMode &&
                       ReceiveShadows == renderer.receiveShadows &&
                       MotionVectorGenerationMode == renderer.motionVectorGenerationMode &&
                       LightProbeUsage == renderer.lightProbeUsage &&
                       ReflectionProbeUsage == renderer.reflectionProbeUsage &&
                       ProbeAnchor == renderer.probeAnchor &&
                       SortingLayerId == renderer.sortingLayerID &&
                       SortingOrder == renderer.sortingOrder &&
                       RenderingLayerMask == renderer.renderingLayerMask &&
                       AllowOcclusionWhenDynamic == renderer.allowOcclusionWhenDynamic &&
                       ForceRenderingOff == renderer.forceRenderingOff &&
                       RendererPriority == renderer.rendererPriority;
            }

            public void Apply(MeshRenderer renderer)
            {
                renderer.gameObject.layer = Layer;
                renderer.shadowCastingMode = ShadowCastingMode;
                renderer.receiveShadows = ReceiveShadows;
                renderer.motionVectorGenerationMode = MotionVectorGenerationMode;
                renderer.lightProbeUsage = LightProbeUsage;
                renderer.reflectionProbeUsage = ReflectionProbeUsage;
                renderer.probeAnchor = ProbeAnchor;
                renderer.sortingLayerID = SortingLayerId;
                renderer.sortingOrder = SortingOrder;
                renderer.renderingLayerMask = RenderingLayerMask;
                renderer.allowOcclusionWhenDynamic = AllowOcclusionWhenDynamic;
                renderer.forceRenderingOff = ForceRenderingOff;
                renderer.rendererPriority = RendererPriority;
            }
        }

        private readonly List<SourceCandidate> candidates = new List<SourceCandidate>();
        private readonly List<bool> originalEnabledStates = new List<bool>();
        private readonly List<MeshRenderer> batchedSources = new List<MeshRenderer>();
        private readonly List<GameObject> generatedPages = new List<GameObject>();
        private bool initialized;
        private bool diagnosticBatchingRequested;
        private bool batchingActive;
        private string blockName;
        private int fallbackCount;
        private int pageCount;
        private string lastFailureReason;

#if UNITY_EDITOR
        private static readonly HashSet<PortableRuntimeV2RdbTapestryBatch> EditorInstances =
            new HashSet<PortableRuntimeV2RdbTapestryBatch>();
#endif

        public int CandidateCount { get { return candidates.Count; } }
        public int BatchedSourceCount { get { return batchedSources.Count; } }
        public int FallbackCount { get { return fallbackCount; } }
        public int PageCount { get { return pageCount; } }
        public bool IsBatchingActive { get { return batchingActive; } }

        public static bool IsEligibleSourceRecord(int modelId, bool hasAction)
        {
            return !hasAction && modelId >= MinModelId && modelId <= MaxModelId;
        }

        public void Initialize(string rdbBlockName, IList<SourceCandidate> sourceCandidates)
        {
            RestoreLegacyAndReleasePages();
            candidates.Clear();
            originalEnabledStates.Clear();
            batchedSources.Clear();
            blockName = rdbBlockName ?? string.Empty;
            initialized = true;
            diagnosticBatchingRequested = false;
            fallbackCount = 0;
            pageCount = 0;
            lastFailureReason = null;

            if (sourceCandidates == null)
                return;

            for (int i = 0; i < sourceCandidates.Count; i++)
            {
                SourceCandidate candidate = sourceCandidates[i];
                candidates.Add(candidate);
                originalEnabledStates.Add(candidate.Renderer != null && candidate.Renderer.enabled);
            }

            if (sourceCandidates.Count > MaxCandidatesPerBlock)
            {
                fallbackCount = sourceCandidates.Count;
                lastFailureReason = "candidate count exceeds the per-block bound";
            }
        }

        public string GetDiagnosticSummary()
        {
            string mode = batchingActive ? "BATCHED" : "LEGACY";
            return string.Format(
                "RDB tapestry {0}: mode={1}, candidates={2}, batchedSources={3}, fallbackSources={4}, pages={5}, reason={6}",
                string.IsNullOrEmpty(blockName) ? "<unknown>" : blockName,
                mode,
                candidates.Count,
                batchedSources.Count,
                fallbackCount,
                pageCount,
                string.IsNullOrEmpty(lastFailureReason) ? "none" : lastFailureReason);
        }

#if UNITY_EDITOR
        public bool SetDiagnosticBatching(bool enabled)
        {
            diagnosticBatchingRequested = enabled;
            if (!enabled)
            {
                RestoreLegacyAndReleasePages();
                fallbackCount = 0;
                pageCount = 0;
                lastFailureReason = null;
                return true;
            }

            if (!initialized)
            {
                lastFailureReason = "block candidates have not been initialized";
                return false;
            }

            RestoreLegacyAndReleasePages();
            bool success = TryBuildBatch();
            if (!success)
                RestoreLegacyAndReleasePages();
            return success;
        }

        public static int SetAllActiveDiagnosticBatching(bool enabled)
        {
            int count = 0;
            List<PortableRuntimeV2RdbTapestryBatch> snapshot =
                new List<PortableRuntimeV2RdbTapestryBatch>(EditorInstances);
            for (int i = 0; i < snapshot.Count; i++)
            {
                PortableRuntimeV2RdbTapestryBatch manager = snapshot[i];
                if (manager == null || !manager.isActiveAndEnabled || !manager.initialized)
                    continue;

                manager.SetDiagnosticBatching(enabled);
                Debug.Log(manager.GetDiagnosticSummary(), manager);
                count++;
            }

            return count;
        }
#endif

        public static void NotifySourceMaterialsChanged(DaggerfallMesh source)
        {
            if (source == null)
                return;

            PortableRuntimeV2RdbTapestryBatch manager =
                source.GetComponentInParent<PortableRuntimeV2RdbTapestryBatch>();
            if (manager == null || !manager.batchingActive)
                return;

#if UNITY_EDITOR
            manager.SetDiagnosticBatching(true);
#endif
        }

        private void OnEnable()
        {
#if UNITY_EDITOR
            EditorInstances.Add(this);
#endif
            if (initialized && diagnosticBatchingRequested)
            {
#if UNITY_EDITOR
                SetDiagnosticBatching(true);
#endif
            }
        }

        private void OnDisable()
        {
#if UNITY_EDITOR
            EditorInstances.Remove(this);
#endif
            RestoreLegacyAndReleasePages();
        }

        private void OnDestroy()
        {
            RestoreLegacyAndReleasePages();
        }

        private bool TryBuildBatch()
        {
            fallbackCount = 0;
            pageCount = 0;
            batchedSources.Clear();
            lastFailureReason = null;

            if (candidates.Count == 0)
            {
                lastFailureReason = "block has no eligible source records";
                return false;
            }

            if (candidates.Count > MaxCandidatesPerBlock)
            {
                fallbackCount = candidates.Count;
                lastFailureReason = "candidate count exceeds the per-block bound";
                return false;
            }

            List<PageGroup> groups = new List<PageGroup>();
            HashSet<int> seenSources = new HashSet<int>();
            Matrix4x4 managerWorldToLocal = transform.worldToLocalMatrix;
            int localFallbackCount = 0;

            for (int i = 0; i < candidates.Count; i++)
            {
                SourceCandidate candidate = candidates[i];
                string reason;
                MeshFilter filter;
                MeshRenderer renderer;
                Mesh mesh;
                Material[] materials;
                string vertexLayout;

                if (!IsEligibleSourceRecord(candidate.ModelId, false))
                {
                    localFallbackCount++;
                    AppendFailure("source record is outside the passive tapestry range");
                    continue;
                }

                if (!TryValidateCandidate(candidate, out filter, out renderer, out mesh, out materials, out vertexLayout, out reason))
                {
                    localFallbackCount++;
                    AppendFailure(reason);
                    continue;
                }

                int sourceId = renderer.GetInstanceID();
                if (!seenSources.Add(sourceId))
                {
                    localFallbackCount++;
                    AppendFailure("duplicate source renderer reference");
                    continue;
                }

                RendererState state = RendererState.Capture(renderer);
                int firstNewGroup = groups.Count;
                List<CombineInstance> candidateInstances = new List<CombineInstance>();
                Dictionary<int, int> pendingVerticesByGroup = new Dictionary<int, int>();
                bool candidateOverflow = false;

                for (int submesh = 0; submesh < mesh.subMeshCount; submesh++)
                {
                    Material material = materials[submesh];
                    int groupIndex = FindGroup(groups, material, state, renderer, vertexLayout);
                    if (groupIndex < 0)
                    {
                        if (groups.Count >= MaxPagesPerBlock)
                        {
                            candidateOverflow = true;
                            break;
                        }

                        PageGroup group = new PageGroup();
                        group.Material = material;
                        group.State = state;
                        group.VertexLayout = vertexLayout;
                        groups.Add(group);
                        groupIndex = groups.Count - 1;
                    }

                    PageGroup target = groups[groupIndex];
                    int pendingVertices;
                    pendingVerticesByGroup.TryGetValue(groupIndex, out pendingVertices);
                    if (target.EstimatedVertexCount + pendingVertices + mesh.vertexCount > MaxVerticesPerPage)
                    {
                        candidateOverflow = true;
                        break;
                    }

                    CombineInstance combine = new CombineInstance();
                    combine.mesh = mesh;
                    combine.subMeshIndex = submesh;
                    combine.transform = managerWorldToLocal * renderer.transform.localToWorldMatrix;
                    candidateInstances.Add(combine);
                    pendingVerticesByGroup[groupIndex] = pendingVertices + mesh.vertexCount;
                }

                if (candidateOverflow)
                {
                    // The whole source is left on its legacy renderer if any submesh
                    // would exceed the bounded page limits.
                    if (groups.Count > firstNewGroup)
                        groups.RemoveRange(firstNewGroup, groups.Count - firstNewGroup);
                    localFallbackCount++;
                    AppendFailure("source exceeds the bounded page or vertex limit");
                    continue;
                }

                for (int instanceIndex = 0; instanceIndex < candidateInstances.Count; instanceIndex++)
                {
                    CombineInstance instance = candidateInstances[instanceIndex];
                    PageGroup target = groups[FindGroup(groups, materials[instance.subMeshIndex], state, renderer, vertexLayout)];
                    target.Instances.Add(instance);
                    target.EstimatedVertexCount += mesh.vertexCount;
                    if (!target.Sources.Contains(renderer))
                        target.Sources.Add(renderer);
                }

                batchedSources.Add(renderer);
            }

            fallbackCount = localFallbackCount;
            if (groups.Count == 0 || batchedSources.Count == 0)
            {
                lastFailureReason = string.IsNullOrEmpty(lastFailureReason)
                    ? "no source passed conservative compatibility checks"
                    : lastFailureReason;
                return false;
            }

            if (groups.Count > MaxPagesPerBlock)
            {
                fallbackCount = candidates.Count;
                lastFailureReason = "page count exceeds the per-block bound";
                return false;
            }

            List<Mesh> ownedMeshes = new List<Mesh>();
            try
            {
                for (int i = 0; i < groups.Count; i++)
                {
                    PageGroup group = groups[i];
                    if (group.Instances.Count == 0)
                        continue;

                    Mesh pageMesh = new Mesh();
                    pageMesh.name = string.Format("RDB Tapestry Page {0} {1}", blockName, i);
                    ownedMeshes.Add(pageMesh);
                    pageMesh.CombineMeshes(group.Instances.ToArray(), true, true, false);
                    if (pageMesh.vertexCount <= 0 || pageMesh.subMeshCount != 1)
                        throw new InvalidOperationException("combined page has invalid geometry");

                    GameObject page = new GameObject(string.Format("Tapestry Batch Page {0}", i));
                    generatedPages.Add(page);
                    page.transform.SetParent(transform, false);
                    MeshFilter pageFilter = page.AddComponent<MeshFilter>();
                    MeshRenderer pageRenderer = page.AddComponent<MeshRenderer>();
                    pageFilter.sharedMesh = pageMesh;
                    pageRenderer.sharedMaterial = group.Material;
                    group.State.Apply(pageRenderer);
                    pageRenderer.enabled = false;
                    pageCount++;
                }

                if (generatedPages.Count == 0)
                    throw new InvalidOperationException("no page meshes were generated");

                // The complete page set now exists. Switch renderers in one synchronous
                // edit so no frame can observe partial geometry.
                for (int i = 0; i < batchedSources.Count; i++)
                    batchedSources[i].enabled = false;

                for (int i = 0; i < generatedPages.Count; i++)
                {
                    MeshRenderer pageRenderer = generatedPages[i].GetComponent<MeshRenderer>();
                    if (pageRenderer != null)
                        pageRenderer.enabled = true;
                }

                batchingActive = true;
                return true;
            }
            catch (Exception exception)
            {
                for (int i = 0; i < generatedPages.Count; i++)
                {
                    GameObject page = generatedPages[i];
                    if (page == null)
                        continue;
                    MeshFilter filter = page.GetComponent<MeshFilter>();
                    if (filter != null)
                        filter.sharedMesh = null;
                }
                for (int i = 0; i < ownedMeshes.Count; i++)
                    DestroyOwned(ownedMeshes[i]);
                RestoreLegacyAndReleasePages();
                pageCount = 0;
                fallbackCount = candidates.Count;
                batchedSources.Clear();
                lastFailureReason = "page combine failed: " + exception.GetType().Name;
                Debug.LogWarning(GetDiagnosticSummary(), this);
                return false;
            }
        }

        private bool TryValidateCandidate(
            SourceCandidate candidate,
            out MeshFilter filter,
            out MeshRenderer renderer,
            out Mesh mesh,
            out Material[] materials,
            out string vertexLayout,
            out string reason)
        {
            filter = null;
            renderer = candidate.Renderer;
            mesh = null;
            materials = null;
            vertexLayout = null;
            reason = null;

            if (renderer == null)
                return Fail("missing source MeshRenderer", out reason);
            if (!renderer.enabled || !renderer.gameObject.activeInHierarchy)
                return Fail("source renderer is disabled or inactive", out reason);
            if (renderer.isPartOfStaticBatch)
                return Fail("source renderer belongs to a Unity static batch", out reason);
            if (renderer.HasPropertyBlock())
                return Fail("source renderer has a MaterialPropertyBlock", out reason);
            if (renderer.lightmapIndex >= 0 || renderer.realtimeLightmapIndex >= 0 ||
                renderer.lightmapScaleOffset != new Vector4(1f, 1f, 0f, 0f) ||
                renderer.realtimeLightmapScaleOffset != new Vector4(1f, 1f, 0f, 0f))
                return Fail("source renderer has baked or realtime lightmap state", out reason);

            Component[] components = renderer.GetComponents<Component>();
            for (int i = 0; i < components.Length; i++)
            {
                Component component = components[i];
                if (component == null)
                    return Fail("source GameObject has a missing component", out reason);
                Type type = component.GetType();
                if (type != typeof(Transform) &&
                    type != typeof(MeshFilter) &&
                    type != typeof(MeshRenderer) &&
                    type != typeof(DaggerfallMesh))
                    return Fail("source GameObject has an additional component", out reason);
            }

            Transform[] descendants = renderer.GetComponentsInChildren<Transform>(true);
            if (descendants.Length != 1)
                return Fail("source GameObject has child transforms", out reason);

            filter = renderer.GetComponent<MeshFilter>();
            if (filter == null || filter.sharedMesh == null)
                return Fail("source MeshFilter or mesh is missing", out reason);

            mesh = filter.sharedMesh;
            if (!mesh.isReadable || mesh.vertexCount <= 0 || mesh.blendShapeCount != 0)
                return Fail("source mesh is unreadable, empty, or animated", out reason);
            if (!mesh.HasVertexAttribute(VertexAttribute.Position) ||
                !mesh.HasVertexAttribute(VertexAttribute.Normal) ||
                !mesh.HasVertexAttribute(VertexAttribute.TexCoord0))
                return Fail("source mesh lacks position, normal, or UV0 data", out reason);

            materials = renderer.sharedMaterials;
            if (mesh.subMeshCount == 0 || materials == null || materials.Length != mesh.subMeshCount)
                return Fail("source submesh and material counts do not match", out reason);

            for (int submesh = 0; submesh < mesh.subMeshCount; submesh++)
            {
                if (mesh.GetTopology(submesh) != MeshTopology.Triangles || mesh.GetIndexCount(submesh) == 0)
                    return Fail("source mesh has empty or non-triangle topology", out reason);

                Material material = materials[submesh];
                if (!IsSupportedMaterial(material))
                    return Fail("source material is missing, transparent, or unsupported", out reason);
            }

            vertexLayout = GetVertexLayout(mesh);
            return true;
        }

        private static bool IsSupportedMaterial(Material material)
        {
            if (material == null || material.shader == null || material.renderQueue > 2500)
                return false;
            string renderType = material.GetTag("RenderType", true, string.Empty);
            if (!string.Equals(renderType, "Opaque", StringComparison.Ordinal))
                return false;
            return !material.IsKeywordEnabled("_ALPHATEST_ON") &&
                   !material.IsKeywordEnabled("_ALPHABLEND_ON") &&
                   !material.IsKeywordEnabled("_ALPHAPREMULTIPLY_ON");
        }

        private static int FindGroup(
            List<PageGroup> groups,
            Material material,
            RendererState state,
            MeshRenderer renderer,
            string vertexLayout)
        {
            for (int i = 0; i < groups.Count; i++)
            {
                PageGroup group = groups[i];
                if (group.Material == material &&
                    group.State.Matches(renderer) &&
                    group.VertexLayout == vertexLayout)
                    return i;
            }

            return -1;
        }

        private static string GetVertexLayout(Mesh mesh)
        {
            VertexAttributeDescriptor[] attributes = mesh.GetVertexAttributes();
            StringBuilder builder = new StringBuilder(attributes.Length * 16);
            for (int i = 0; i < attributes.Length; i++)
            {
                VertexAttributeDescriptor attribute = attributes[i];
                builder.Append((int)attribute.attribute).Append(':')
                    .Append((int)attribute.format).Append(':')
                    .Append(attribute.dimension).Append(':')
                    .Append(attribute.stream).Append(';');
            }

            return builder.ToString();
        }

        private static bool Fail(string message, out string reason)
        {
            reason = message;
            return false;
        }

        private void AppendFailure(string reason)
        {
            if (string.IsNullOrEmpty(lastFailureReason))
                lastFailureReason = reason;
        }

        private void RestoreLegacyAndReleasePages()
        {
            for (int i = 0; i < generatedPages.Count; i++)
            {
                GameObject page = generatedPages[i];
                if (page == null)
                    continue;
                MeshRenderer renderer = page.GetComponent<MeshRenderer>();
                if (renderer != null)
                    renderer.enabled = false;
            }

            for (int i = 0; i < candidates.Count && i < originalEnabledStates.Count; i++)
            {
                MeshRenderer renderer = candidates[i].Renderer;
                if (renderer != null)
                    renderer.enabled = originalEnabledStates[i];
            }

            batchingActive = false;
            batchedSources.Clear();
            pageCount = 0;
            ReleasePages();
        }

        private void ReleasePages()
        {
            for (int i = 0; i < generatedPages.Count; i++)
            {
                GameObject page = generatedPages[i];
                if (page == null)
                    continue;

                MeshFilter filter = page.GetComponent<MeshFilter>();
                if (filter != null && filter.sharedMesh != null)
                {
                    Mesh mesh = filter.sharedMesh;
                    filter.sharedMesh = null;
                    DestroyOwned(mesh);
                }

                DestroyOwned(page);
            }

            generatedPages.Clear();
        }

        private static void DestroyOwned(UnityEngine.Object ownedObject)
        {
            if (ownedObject == null)
                return;

#if UNITY_EDITOR
            if (!Application.isPlaying)
                UnityEngine.Object.DestroyImmediate(ownedObject);
            else
                UnityEngine.Object.Destroy(ownedObject);
#else
            UnityEngine.Object.Destroy(ownedObject);
#endif
        }
    }
}
#endif
