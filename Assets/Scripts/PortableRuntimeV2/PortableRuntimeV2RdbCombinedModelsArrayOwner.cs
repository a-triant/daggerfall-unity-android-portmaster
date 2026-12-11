using System;
using System.Collections.Generic;
using System.Text;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Utility.ModSupport;
using DaggerfallWorkshop.Utility;
using DaggerfallWorkshop.Utility.AssetInjection;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    /// <summary>
    /// Owns a detached ordinary-RDB CombinedModels visual candidate. The
    /// RDBLayout-created source object remains the placement, collision, and
    /// gameplay authority; only its MeshRenderer is suppressed after commit.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PortableRuntimeV2RdbCombinedModelsArrayOwner : MonoBehaviour
    {
        // Promotion is a source change and is allowed only after the complete
        // production qualification gate. The Editor A/B override below is
        // deliberately independent of user-facing quality settings.
        private const bool ProductionEnabledForRk3326Profile = true;

        private const string GameSceneName = "DaggerfallUnityGame";
        private const string ModelsNodeName = "Models";
        private const string CombinedModelsName = "CombinedModels";
        private const int MaximumReadinessRetryAttempts = 3;

        private static readonly List<PortableRuntimeV2RdbCombinedModelsArrayOwner> LiveOwners =
            new List<PortableRuntimeV2RdbCombinedModelsArrayOwner>(32);
        private static readonly List<Material> MaterialScratch = new List<Material>(16);
        private readonly List<Collider> colliderScratch = new List<Collider>(4);
        private readonly List<MeshCollider> meshColliderScratch = new List<MeshCollider>(4);

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        private static bool hasQualificationOverride;
        private static bool qualificationOverrideEnabled;
#endif

        private struct RendererState
        {
            public ShadowCastingMode ShadowCastingMode;
            public bool ReceiveShadows;
            public LightProbeUsage LightProbeUsage;
            public ReflectionProbeUsage ReflectionProbeUsage;
            public MotionVectorGenerationMode MotionVectorGenerationMode;
            public bool AllowOcclusionWhenDynamic;
            public uint RenderingLayerMask;
            public int SortingLayerId;
            public int SortingOrder;
            public Transform ProbeAnchor;
            public bool ForceRenderingOff;
            public int RendererPriority;
            public int LightmapIndex;
            public int RealtimeLightmapIndex;
            public Vector4 LightmapScaleOffset;
            public Vector4 RealtimeLightmapScaleOffset;

            public static RendererState Capture(Renderer renderer)
            {
                return new RendererState
                {
                    ShadowCastingMode = renderer.shadowCastingMode,
                    ReceiveShadows = renderer.receiveShadows,
                    LightProbeUsage = renderer.lightProbeUsage,
                    ReflectionProbeUsage = renderer.reflectionProbeUsage,
                    MotionVectorGenerationMode = renderer.motionVectorGenerationMode,
                    AllowOcclusionWhenDynamic = renderer.allowOcclusionWhenDynamic,
                    RenderingLayerMask = renderer.renderingLayerMask,
                    SortingLayerId = renderer.sortingLayerID,
                    SortingOrder = renderer.sortingOrder,
                    ProbeAnchor = renderer.probeAnchor,
                    ForceRenderingOff = renderer.forceRenderingOff,
                    RendererPriority = renderer.rendererPriority,
                    LightmapIndex = renderer.lightmapIndex,
                    RealtimeLightmapIndex = renderer.realtimeLightmapIndex,
                    LightmapScaleOffset = renderer.lightmapScaleOffset,
                    RealtimeLightmapScaleOffset = renderer.realtimeLightmapScaleOffset,
                };
            }

            public void Apply(Renderer renderer)
            {
                renderer.shadowCastingMode = ShadowCastingMode;
                renderer.receiveShadows = ReceiveShadows;
                renderer.lightProbeUsage = LightProbeUsage;
                renderer.reflectionProbeUsage = ReflectionProbeUsage;
                renderer.motionVectorGenerationMode = MotionVectorGenerationMode;
                renderer.allowOcclusionWhenDynamic = AllowOcclusionWhenDynamic;
                renderer.renderingLayerMask = RenderingLayerMask;
                renderer.sortingLayerID = SortingLayerId;
                renderer.sortingOrder = SortingOrder;
                renderer.probeAnchor = ProbeAnchor;
                renderer.forceRenderingOff = ForceRenderingOff;
                renderer.rendererPriority = RendererPriority;
                renderer.lightmapIndex = LightmapIndex;
                renderer.realtimeLightmapIndex = RealtimeLightmapIndex;
                renderer.lightmapScaleOffset = LightmapScaleOffset;
                renderer.realtimeLightmapScaleOffset = RealtimeLightmapScaleOffset;
            }

            public bool Matches(Renderer renderer)
            {
                return renderer != null &&
                    renderer.shadowCastingMode == ShadowCastingMode &&
                    renderer.receiveShadows == ReceiveShadows &&
                    renderer.lightProbeUsage == LightProbeUsage &&
                    renderer.reflectionProbeUsage == ReflectionProbeUsage &&
                    renderer.motionVectorGenerationMode == MotionVectorGenerationMode &&
                    renderer.allowOcclusionWhenDynamic == AllowOcclusionWhenDynamic &&
                    renderer.renderingLayerMask == RenderingLayerMask &&
                    renderer.sortingLayerID == SortingLayerId &&
                    renderer.sortingOrder == SortingOrder &&
                    renderer.probeAnchor == ProbeAnchor &&
                    renderer.forceRenderingOff == ForceRenderingOff &&
                    renderer.rendererPriority == RendererPriority &&
                    renderer.lightmapIndex == LightmapIndex &&
                    renderer.realtimeLightmapIndex == RealtimeLightmapIndex &&
                    renderer.lightmapScaleOffset == LightmapScaleOffset &&
                    renderer.realtimeLightmapScaleOffset == RealtimeLightmapScaleOffset;
            }
        }

        private sealed class AnimationState
        {
            public AnimatedMaterial Component;
            public Material Target;
            public CachedMaterial[] Frames;
            public bool Enabled;
        }

        private string canonicalBlockName;
        private int[] initialDungeonTextureTable;
        private GameObject sourceGameObject;
        private DaggerfallMesh sourceDaggerfallMesh;
        private MeshFilter sourceMeshFilter;
        private MeshRenderer sourceMeshRenderer;
        private DaggerfallRDBBlock sourceBlock;
        private DaggerfallDungeon sourceDungeon;
        private Mesh sourceMesh;
        private Material[] sourceMaterials;
        private MeshCollider sourceMeshCollider;
        private Mesh colliderMesh;
        private bool colliderWasEnabled;
        private bool sourceRendererWasEnabled;
        private Collider[] sourceColliders;
        private bool[] colliderEnabledStates;
        private MeshCollider[] sourceMeshColliders;
        private Mesh[] colliderMeshes;
        private RendererState sourceRendererState;
        private Vector3 sourceLocalPosition;
        private Quaternion sourceLocalRotation;
        private Vector3 sourceLocalScale;
        private AnimationState[] animationStates;

        private GameObject targetGameObject;
        private MeshFilter targetMeshFilter;
        private MeshRenderer targetMeshRenderer;
        private Mesh targetMesh;
        private Material[] targetMaterials;
        private PortableRuntimeV2RdbArrayPageResourceCache.Lease[] targetPageResourceLeases;
        private bool initialized;
        private bool applied;
        private bool ownsSourceSuppression;
        private bool visibilityRetryPending;
        private int readinessRetryAttempts;
        private int sourceSlotCount;
        private int arrayBackedSlotCount;
        private int explicitFallbackSlotCount;
        private string explicitFallbackIdentities = "none";
        private int outputSlotCount;
        private string lastRejectReasonValue = "not-initialized";

        private string lastRejectReason
        {
            get { return lastRejectReasonValue; }
            set
            {
                lastRejectReasonValue = value;
                PortableRuntimeV2RdbArrayDiagnostics.Note(canonicalBlockName, value);
            }
        }

        public bool IsInitialized { get { return initialized; } }
        public bool IsApplied { get { return applied; } }
        public string CanonicalBlockName { get { return canonicalBlockName ?? string.Empty; } }
        public int SourceSlotCount { get { return sourceSlotCount; } }
        public int ArrayBackedSlotCount { get { return arrayBackedSlotCount; } }
        public int ExplicitFallbackSlotCount { get { return explicitFallbackSlotCount; } }
        public int OutputSlotCount { get { return outputSlotCount; } }
        public string ExplicitFallbackIdentities { get { return explicitFallbackIdentities; } }
        public string LastRejectReason { get { return lastRejectReason; } }
        public Mesh OriginalSourceMesh { get { return sourceMesh; } }
        public Mesh OriginalColliderMesh { get { return colliderMesh; } }
        public MeshRenderer SourceRenderer { get { return sourceMeshRenderer; } }
        public MeshRenderer OptimizedRenderer { get { return targetMeshRenderer; } }
        public Mesh OptimizedMesh { get { return targetMesh; } }

        public bool TryGetOptimizedPresentation(out MeshRenderer renderer, out Mesh mesh)
        {
            renderer = null;
            mesh = null;
            if (!applied || targetMeshRenderer == null || targetMeshFilter == null ||
                targetMeshFilter.sharedMesh == null)
                return false;

            renderer = targetMeshRenderer;
            mesh = targetMeshFilter.sharedMesh;
            return true;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetRuntimeState()
        {
            LiveOwners.Clear();
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            hasQualificationOverride = false;
            qualificationOverrideEnabled = false;
#endif
        }

        /// <summary>
        /// Adds one owner to the RDB-created Models container. Automap callers
        /// do not use this entry point, and a duplicate owner is rejected.
        /// </summary>
        public static PortableRuntimeV2RdbCombinedModelsArrayOwner Attach(
            Transform modelsNode,
            string blockName,
            GameObject combinedModels,
            int[] dungeonTextureTable)
        {
            if (modelsNode == null || modelsNode.name != ModelsNodeName ||
                string.IsNullOrEmpty(blockName) || combinedModels == null ||
                combinedModels.GetComponent<AutomapModel>() != null ||
                combinedModels.transform.parent != modelsNode)
                return null;

            PortableRuntimeV2RdbCombinedModelsArrayOwner owner =
                modelsNode.GetComponent<PortableRuntimeV2RdbCombinedModelsArrayOwner>();
            if (owner == null)
                owner = modelsNode.gameObject.AddComponent<PortableRuntimeV2RdbCombinedModelsArrayOwner>();

            if (!owner.Initialize(blockName, combinedModels, dungeonTextureTable))
                return null;

            return owner;
        }

        private bool Initialize(string blockName, GameObject combinedModels, int[] dungeonTextureTable)
        {
            if (initialized)
                return sourceGameObject == combinedModels &&
                    string.Equals(canonicalBlockName, blockName, StringComparison.Ordinal);

            if (combinedModels == null || combinedModels.transform.parent != transform ||
                dungeonTextureTable == null || dungeonTextureTable.Length != DungeonTextureTables.TableLength)
                return false;

            canonicalBlockName = blockName;
            initialDungeonTextureTable = (int[])dungeonTextureTable.Clone();
            sourceGameObject = combinedModels;
            cachedBlock = transform.parent != null
                ? transform.parent.GetComponent<DaggerfallRDBBlock>()
                : null;
            sourceDaggerfallMesh = combinedModels.GetComponent<DaggerfallMesh>();
            sourceMeshFilter = combinedModels.GetComponent<MeshFilter>();
            sourceMeshRenderer = combinedModels.GetComponent<MeshRenderer>();
            initialized = sourceDaggerfallMesh != null && sourceMeshFilter != null &&
                sourceMeshRenderer != null;
            if (initialized)
            {
                sourceSlotCount = sourceMeshFilter.sharedMesh != null
                    ? sourceMeshFilter.sharedMesh.subMeshCount
                    : sourceDaggerfallMesh.DefaultTexturesCount;
                outputSlotCount = sourceSlotCount;
            }
            lastRejectReason = initialized ? "awaiting-gameplay-start" : "source-components";
            RegisterOwner(this);
            return initialized;
        }

        private static void ReportArrayState()
        {
            int appliedCount = 0;
            for (int i = 0; i < LiveOwners.Count; i++)
            {
                PortableRuntimeV2RdbCombinedModelsArrayOwner owner = LiveOwners[i];
                if (owner != null && owner.applied)
                    appliedCount++;
            }
            PortableRuntimeV2RdbArrayDiagnostics.Tick(appliedCount, LiveOwners.Count);
        }

        private void OnEnable()
        {
            RegisterOwner(this);
            if (initialized && Application.isPlaying)
                ApplyRequestedMode();
        }

        private void Start()
        {
            if (initialized)
                ApplyRequestedMode();
        }

        private void LateUpdate()
        {
            ReportArrayState();
            if (applied)
            {
                visibilityRetryPending = false;
                if (!ValidateAppliedOwnership())
                {
                    lastRejectReason = "runtime-ownership-changed";
                    LogOwnershipRejectionOnce();
                    ownershipRejections++;
                    RetireCandidate(true);
                    // Retiring and re-applying forever is what made the draw
                    // count jump between two levels for the whole session. After
                    // a few rejects the owner stays on the stock presentation
                    // instead of fighting the layer that keeps changing it.
                    if (ownershipRejections >= MaximumOwnershipRejections)
                        suppressReapply = true;
                }
                return;
            }

            if (suppressReapply)
                return;

            // While the legacy culler owns this block it has disabled the stock
            // renderer, so no apply can succeed and every attempt would spend the
            // small readiness budget. The block would then stay on stock meshes
            // for the rest of the session even after it comes back into range.
            if (IsOwnBlockCulled())
                return;

            if (visibilityRetryPending)
            {
                visibilityRetryPending = false;
                if (ShouldUseArrays())
                    TryApplyPresentation();
                return;
            }

            if (ShouldUseArrays() &&
                readinessRetryAttempts < MaximumReadinessRetryAttempts)
            {
                // Any failure is retried a bounded number of times. The old
                // filter only retried reasons classified as transient, so a
                // presentation retired at runtime (settings toggle, lab stage)
                // that then hit a build-time failure stayed off for the rest of
                // the session - the dungeon ran on stock renderers at two
                // thirds of the frame rate with nothing in the log saying why.
                readinessRetryAttempts++;
                TryApplyPresentation();
            }
        }

        private void OnDisable()
        {
            RetireCandidate(true, false, false);
            UnregisterOwner(this);
        }

        private void OnDestroy()
        {
            RetireCandidate(true, false, false);
            UnregisterOwner(this);
        }

        internal void NotifyVisibilitySuppressionChanged(bool suppressed)
        {
            if (suppressed)
            {
                visibilityRetryPending = false;
                return;
            }

            if (initialized && isActiveAndEnabled && !applied)
                visibilityRetryPending = true;
        }

        public void BeforeSourceMaterialsChange(DaggerfallMesh changedSource)
        {
            if (!initialized || changedSource != sourceDaggerfallMesh)
                return;

            RetireCandidate(true);
        }

        public void AfterSourceMaterialsChange(DaggerfallMesh changedSource)
        {
            if (!initialized || changedSource != sourceDaggerfallMesh)
                return;

            // An owner latched off by the whole-dungeon page budget must not
            // re-arm through a material change.
            if (suppressReapply)
                return;

            DaggerfallDungeon dungeon = GetComponentInParent<DaggerfallDungeon>();
            if (dungeon != null && dungeon.DungeonTextureTable != null &&
                dungeon.DungeonTextureTable.Length == DungeonTextureTables.TableLength)
                initialDungeonTextureTable = (int[])dungeon.DungeonTextureTable.Clone();

            readinessRetryAttempts = 0;
            if (ShouldUseArrays())
                TryApplyPresentation();
        }

        public static bool IsExplicitLegacyFallbackIdentity(int archive, int record, int frame)
        {
            return frame == 0 &&
                ((archive == 87 && record == 0) ||
                 (archive == 356 && (record == 0 || record == 2)));
        }

        public static bool IsCanonicalStockTemplateName(string blockName)
        {
            if (string.IsNullOrEmpty(blockName) || blockName.Length != 12 ||
                !blockName.EndsWith(".RDB", StringComparison.OrdinalIgnoreCase))
                return false;

            char prefix = char.ToUpperInvariant(blockName[0]);
            if (prefix < 'A' || prefix > 'Z')
                return false;

            for (int i = 1; i <= 7; i++)
                if (blockName[i] < '0' || blockName[i] > '9')
                    return false;

            return true;
        }

        public static bool IsCertifiedRuntimeModState(bool assetInjectionEnabled, bool modManagerKnown,
            bool modManagerInitialized, int loadedModCount, bool modSystemEnabled)
        {
            if (assetInjectionEnabled || loadedModCount != 0)
                return false;
            // With the mod system disabled there is no manager instance and no
            // way for a mod to replace models or textures, so the runtime is
            // certified by construction. The port ships with mods disabled.
            if (!modSystemEnabled)
                return true;
            if (!modManagerKnown)
                return false;
            return modManagerInitialized;
        }

        /// <summary>
        /// The handoff enables the complete candidate before suppressing only
        /// the source renderer. It leaves the source MeshFilter and colliders
        /// untouched and fails before suppression if the candidate is invalid.
        /// </summary>
        public static bool TryCommitRendererHandoff(
            MeshRenderer sourceRenderer,
            bool sourceWasEnabled,
            MeshRenderer optimizedRenderer)
        {
            if (sourceRenderer == null || optimizedRenderer == null || !sourceWasEnabled ||
                !sourceRenderer.enabled || !optimizedRenderer.gameObject.activeInHierarchy ||
                optimizedRenderer.sharedMaterials == null ||
                optimizedRenderer.GetComponent<MeshFilter>() == null ||
                optimizedRenderer.GetComponent<MeshFilter>().sharedMesh == null)
                return false;

            optimizedRenderer.enabled = true;
            if (!optimizedRenderer.enabled)
                return false;

            sourceRenderer.enabled = false;
            if (!sourceRenderer.enabled && optimizedRenderer.enabled)
                return true;

            sourceRenderer.enabled = sourceWasEnabled;
            optimizedRenderer.enabled = false;
            return false;
        }

        /// <summary>Restores stock submission before retiring an owned target.</summary>
        public static void RestoreRendererHandoff(
            MeshRenderer sourceRenderer,
            bool sourceWasEnabled,
            MeshRenderer optimizedRenderer)
        {
            if (sourceRenderer != null)
                sourceRenderer.enabled = sourceWasEnabled;
            if (optimizedRenderer != null)
                optimizedRenderer.enabled = false;
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        public static bool IsQualificationOverrideEnabled
        {
            get { return hasQualificationOverride && qualificationOverrideEnabled; }
        }

        public static bool ToggleQualificationOverride()
        {
            bool nextState = !GetRequestedMode();
            SetQualificationOverride(nextState);
            return nextState;
        }

        public static void SetQualificationOverride(bool enabled)
        {
            hasQualificationOverride = true;
            qualificationOverrideEnabled = enabled;
            RefreshAllOwners(enabled);
        }
#endif

#if UNITY_EDITOR
        /// <summary>
        /// Flushes Play Mode targets before Unity unloads managed assemblies.
        /// Runtime-created renderer state cannot survive a domain reload because
        /// the stock source must be restored before the owner fields are reset.
        /// </summary>
        public static void RestoreAllForEditorDomainReload()
        {
            PortableRuntimeV2RdbCombinedModelsArrayOwner[] owners = FindObjectsOfType<
                PortableRuntimeV2RdbCombinedModelsArrayOwner>();
            for (int i = 0; i < owners.Length; i++)
            {
                PortableRuntimeV2RdbCombinedModelsArrayOwner owner = owners[i];
                if (owner != null)
                    owner.RetireCandidate(true, true, false);
            }
            hasQualificationOverride = false;
            qualificationOverrideEnabled = false;
        }
#endif

        public static string BuildDiagnosticsSummary()
        {
            PortableRuntimeV2RdbCombinedModelsArrayOwner[] owners = FindObjectsOfType<
                PortableRuntimeV2RdbCombinedModelsArrayOwner>();
            int eligible = 0;
            int appliedCount = 0;
            int sourceSlots = 0;
            int mappedSlots = 0;
            int fallbackSlots = 0;
            int outputSlots = 0;
            int suppressedSources = 0;
            int retainedSources = 0;
            int targetCount = 0;
            int sourceColliderCount = 0;
            int sourceMeshColliderCount = 0;
            int ownedMeshCount = 0;
            int targetMaterialReferences = 0;
            HashSet<Material> distinctTargetMaterials = new HashSet<Material>();
            StringBuilder fallbackDetails = new StringBuilder(128);

            for (int i = 0; i < owners.Length; i++)
            {
                PortableRuntimeV2RdbCombinedModelsArrayOwner owner = owners[i];
                if (owner == null || !owner.isActiveAndEnabled || !owner.initialized)
                    continue;

                eligible++;
                sourceSlots += owner.sourceSlotCount;
                mappedSlots += owner.arrayBackedSlotCount;
                fallbackSlots += owner.explicitFallbackSlotCount;
                outputSlots += owner.outputSlotCount;
                if (owner.sourceColliders != null)
                    sourceColliderCount += owner.sourceColliders.Length;
                if (owner.sourceMeshColliders != null)
                    sourceMeshColliderCount += owner.sourceMeshColliders.Length;
                if (owner.applied)
                {
                    appliedCount++;
                    targetCount++;
                    if (owner.targetMesh != null)
                        ownedMeshCount++;
                    if (owner.targetMaterials != null)
                    {
                        targetMaterialReferences += owner.targetMaterials.Length;
                        for (int materialIndex = 0; materialIndex < owner.targetMaterials.Length; materialIndex++)
                            if (owner.targetMaterials[materialIndex] != null)
                                distinctTargetMaterials.Add(owner.targetMaterials[materialIndex]);
                    }
                    if (owner.sourceMeshRenderer != null && !owner.sourceMeshRenderer.enabled)
                        suppressedSources++;
                }
                else if (owner.sourceMeshRenderer != null && owner.sourceMeshRenderer.enabled)
                {
                    retainedSources++;
                }

                if (owner.explicitFallbackSlotCount > 0)
                {
                    if (fallbackDetails.Length > 0)
                        fallbackDetails.Append(';');
                    fallbackDetails.Append(owner.canonicalBlockName)
                        .Append(':').Append(owner.explicitFallbackIdentities);
                }
            }

            return "RDB_ARRAY mode=" + (GetRequestedMode() ? "ON" : "OFF") +
                " owners=" + eligible +
                " applied=" + appliedCount +
                " targets=" + targetCount +
                " source=" + sourceSlots +
                " array=" + mappedSlots +
                " explicitFallback=" + fallbackSlots +
                " output=" + outputSlots +
                " suppressed=" + suppressedSources +
                " retained=" + retainedSources +
                " colliders=" + sourceColliderCount +
                " meshColliders=" + sourceMeshColliderCount +
                " ownedMeshes=" + ownedMeshCount +
                " ownedMaterials=0" +
                " targetMaterialRefs=" + targetMaterialReferences +
                " uniqueSharedMaterials=" + distinctTargetMaterials.Count +
                " fallbackIds=" + (fallbackDetails.Length == 0 ? "none" : fallbackDetails.ToString());
        }

        public static string BuildColliderFingerprints()
        {
            PortableRuntimeV2RdbCombinedModelsArrayOwner[] owners = FindObjectsOfType<
                PortableRuntimeV2RdbCombinedModelsArrayOwner>();
            StringBuilder output = new StringBuilder(256);
            for (int i = 0; i < owners.Length; i++)
            {
                PortableRuntimeV2RdbCombinedModelsArrayOwner owner = owners[i];
                if (owner == null || !owner.initialized || owner.sourceColliders == null)
                    continue;

                for (int colliderIndex = 0; colliderIndex < owner.sourceColliders.Length; colliderIndex++)
                {
                    Collider collider = owner.sourceColliders[colliderIndex];
                    if (collider == null)
                        continue;
                    if (output.Length > 0)
                        output.Append(';');
                    output.Append(owner.canonicalBlockName).Append('#')
                        .Append(collider.GetInstanceID()).Append('#')
                        .Append(collider.GetType().Name).Append('#')
                        .Append(owner.colliderEnabledStates[colliderIndex] ? "on" : "off");
                    MeshCollider meshCollider = collider as MeshCollider;
                    Mesh mesh = meshCollider != null ? meshCollider.sharedMesh : null;
                    output.Append('#').Append(mesh == null ? "none" : mesh.name)
                        .Append('#').Append(mesh == null ? "0" : mesh.vertexCount.ToString())
                        .Append('#').Append(mesh == null ? "0" : mesh.subMeshCount.ToString())
                        .Append('#').Append(mesh == null ? "0" : FingerprintMesh(mesh).ToString("X16"));
                }
            }
            return output.ToString();
        }

        /// <summary>
        /// Called by the legacy culler after it restores a block, so an owner
        /// that spent its retry budget while the block was out of range gets one
        /// more chance to take the block over.
        /// </summary>
        internal static void NotifyBlockUnculled(Transform blockTransform)
        {
            if (blockTransform == null)
                return;
            PortableRuntimeV2RdbCombinedModelsArrayOwner[] owners =
                blockTransform.GetComponentsInChildren<PortableRuntimeV2RdbCombinedModelsArrayOwner>(true);
            for (int i = 0; i < owners.Length; i++)
                if (owners[i] != null)
                    owners[i].OnBlockUnculled();
        }

        private void OnBlockUnculled()
        {
            if (!initialized || sourceMeshRenderer == null)
                return;
            if (!isActiveAndEnabled)
                return;

            // A retire that happened while this block was culled could not put
            // the stock renderer back without drawing a hidden block. Do it now,
            // before any new apply, or the block would have no renderer at all.
            if (!applied && sourceRestoreDeferredUntilUncull)
            {
                sourceRestoreDeferredUntilUncull = false;
                PortableRuntimeV2StaticGeometryVisibilityTarget visibilityTarget =
                    sourceGameObject != null
                        ? sourceGameObject.GetComponent<PortableRuntimeV2StaticGeometryVisibilityTarget>()
                        : null;
                if (visibilityTarget == null ||
                    visibilityTarget.VisibilitySuppressedRendererCount == 0)
                    sourceMeshRenderer.enabled = true;
            }

            readinessRetryAttempts = 0;
            if (applied)
                return;
            if (ShouldUseArrays() && !suppressReapply)
                visibilityRetryPending = true;
        }

        private static void RefreshAllOwners(bool enabled)
        {            for (int i = LiveOwners.Count - 1; i >= 0; i--)
            {
                PortableRuntimeV2RdbCombinedModelsArrayOwner owner = LiveOwners[i];
                if (owner == null)
                {
                    LiveOwners.RemoveAt(i);
                    continue;
                }
                if (!owner.isActiveAndEnabled || !owner.initialized)
                    continue;
                owner.readinessRetryAttempts = 0;
                if (enabled)
                {
                    // A culled block cannot apply: the culler holds its stock
                    // renderer off, which is the renderer the gate requires. The
                    // uncull notification re-arms it.
                    if (owner.IsOwnBlockCulled())
                        continue;
                    owner.TryApplyPresentation();
                }
                else
                    owner.RetireCandidate(true);
            }
        }

        /// <summary>Restores loaded dungeon CombinedModels before the device cache is replaced.</summary>
        internal static void RestoreAllForDeviceArrayCacheRefresh()
        {
            RefreshAllOwners(false);
        }

        /// <summary>Retries loaded dungeon CombinedModels after a validated cache refresh.</summary>
        internal static void RefreshForDeviceArrayCacheChange()
        {
            RefreshAllOwners(PortableRuntimeV2DeviceOptimizationSettings.CombinedModelsArrayEnabled);
        }

        private static bool GetRequestedMode()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (hasQualificationOverride)
                return qualificationOverrideEnabled;
#endif
            return ProductionEnabledForRk3326Profile && PortableRuntimeV2RK3326Profile.IsActive;
        }

        private bool ShouldUseArrays()
        {
            // Lab override: the A/B scheduler needs to compare the array
            // presentation against the stock renderers in one session. -1
            // follows production.
            if (forcedArrayState >= 0)
                return forcedArrayState == 1;
            return PortableRuntimeV2DeviceOptimizationSettings.CombinedModelsArrayEnabled &&
                GetRequestedMode();
        }

        private static int forcedArrayState = -1;

        /// <summary>
        /// Lab-only runtime override for the array presentation: -1 production,
        /// 0 stock renderers, 1 forced arrays. Retires or re-applies on every
        /// live owner immediately, which is the same path the settings toggle
        /// uses.
        /// </summary>
        internal static void SetForcedArrayStateForLab(int state)
        {
            if (state < -1 || state > 1 || forcedArrayState == state)
                return;
            forcedArrayState = state;
            // Only an explicit "off" retires; production (-1) and "on" both
            // restore the presentation. Passing "enabled" for the -1 case is
            // what left the lab run on stock renderers for the rest of the
            // session after the first array-off stage.
            RefreshAllOwners(state != 0);
            Debug.Log("[PRV2 RDB] lab-array-state=" + state);
        }

        private static bool IsTransientReadinessFailure(string reason)
        {
            return reason == "awaiting-gameplay-start" ||
                reason == "gameplay-scene-not-ready" ||
                reason == "dungeon-block-ownership" ||
                reason == "mod-manager-not-ready";
        }

        private void ApplyRequestedMode()
        {
            if (IsOwnBlockCulled())
                return;
            if (ShouldUseArrays())
                TryApplyPresentation();
            else
                RetireCandidate(true);
        }

        private bool TryApplyPresentation()
        {
            if (applied)
            {
                if (!ShouldUseArrays())
                {
                    RetireCandidate(true);
                    return false;
                }
                if (ValidateAppliedOwnership())
                    return true;

                lastRejectReason = "runtime-ownership-changed";
                RetireCandidate(true);
                return false;
            }

            if (!isActiveAndEnabled || !ShouldUseArrays())
            {
                lastRejectReason = "feature-off";
                return false;
            }

            PortableRuntimeV2StaticGeometryVisibilityTarget visibilityTarget =
                sourceGameObject != null
                    ? sourceGameObject.GetComponent<PortableRuntimeV2StaticGeometryVisibilityTarget>()
                    : null;
            if (visibilityTarget != null)
                visibilityTarget.BeforeSourceMaterialsChange();

            bool appliedCandidate = TryBuildAndCommitPresentation();
            if (visibilityTarget != null && isActiveAndEnabled)
                visibilityTarget.AfterSourceMaterialsChange();
            return appliedCandidate;
        }

        private bool TryBuildAndCommitPresentation()
        {
            DaggerfallDungeon dungeon;
            if (!TryValidateStockSource(out dungeon))
                return false;

            PortableRuntimeV2RdbRuntimeArrayProvider.EnsurePrepared(dungeon);
            if (PortableRuntimeV2RdbRuntimeArrayProvider.IsArrayUnavailableFor(dungeon))
            {
                // The whole-dungeon page budget refused this dungeon. Latch
                // the stock presentation; a rebuild attempt would allocate
                // the page set again and is exactly the OOM path.
                lastRejectReason = "array-page-budget-unavailable";
                suppressReapply = true;
                return false;
            }

            Mesh sourceMeshCandidate = sourceMeshFilter.sharedMesh;
            MaterialScratch.Clear();
            sourceMeshRenderer.GetSharedMaterials(MaterialScratch);
            Material[] sourceMaterialsCandidate = MaterialScratch.ToArray();
            if (sourceMeshCandidate == null || sourceMeshCandidate.subMeshCount <= 1 ||
                sourceMaterialsCandidate.Length != sourceMeshCandidate.subMeshCount ||
                sourceMaterialsCandidate.Length != sourceDaggerfallMesh.GetDefaultTextures().Length)
            {
                lastRejectReason = "source-material-submesh-alignment";
                return false;
            }

            CaptureSourceAuthorityState(sourceMeshCandidate, sourceMaterialsCandidate);
            if (animationStates == null)
                return false;

            int[] effectiveTable = (int[])initialDungeonTextureTable.Clone();
            Mesh candidateMesh;
            Material[] candidateMaterials;
            int mappedSlots;
            int sourceSlots;
            PortableRuntimeV2RdbArrayPageResourceCache.Lease[] candidatePageResourceLeases;
            bool built = PortableRuntimeV2CombinedModelsAtlasTarget.TryBuildDetachedRdbPresentation(
                sourceDaggerfallMesh,
                sourceMeshFilter,
                sourceMeshRenderer,
                effectiveTable,
                out candidateMesh,
                out candidateMaterials,
                out mappedSlots,
                out sourceSlots,
                out candidatePageResourceLeases);

            if (!built || candidateMesh == null || candidateMaterials == null ||
                sourceMeshFilter.sharedMesh != sourceMesh ||
                !CurrentSourceMaterialsMatch(sourceMaterials) ||
                !SourceCollisionStateMatches() || !SourceTransformMatches())
            {
                DestroyMesh(candidateMesh);
                ReleasePageResourceLeases(candidatePageResourceLeases);
                lastRejectReason = "candidate-build-or-source-changed";
                return false;
            }

            GameObject targetObject = null;
            bool targetInstalledInOwner = false;
            try
            {
                targetObject = new GameObject(CombinedModelsName + ".Array");
                targetObject.layer = sourceGameObject.layer;
                targetObject.transform.SetParent(transform, false);
                targetObject.transform.localPosition = sourceLocalPosition;
                targetObject.transform.localRotation = sourceLocalRotation;
                targetObject.transform.localScale = sourceLocalScale;

                MeshFilter candidateFilter = targetObject.AddComponent<MeshFilter>();
                MeshRenderer candidateRenderer = targetObject.AddComponent<MeshRenderer>();
                candidateFilter.sharedMesh = candidateMesh;
                candidateRenderer.sharedMaterials = candidateMaterials;
                sourceRendererState.Apply(candidateRenderer);
                candidateRenderer.enabled = false;

                if (!CandidateMatchesSource(candidateMesh, candidateMaterials, candidateRenderer) ||
                    !sourceRendererState.Matches(sourceMeshRenderer) ||
                    !SourceCollisionStateMatches() || !SourceTransformMatches() ||
                    !TargetTransformMatches(targetObject))
                {
                    candidateRenderer.enabled = false;
                    candidateRenderer.sharedMaterials = Array.Empty<Material>();
                    candidateFilter.sharedMesh = null;
                    DestroyOwnedObject(targetObject);
                    DestroyMesh(candidateMesh);
                    ReleasePageResourceLeases(candidatePageResourceLeases);
                    lastRejectReason = "candidate-validation";
                    return false;
                }

                targetGameObject = targetObject;
                targetMeshFilter = candidateFilter;
                targetMeshRenderer = candidateRenderer;
                targetMesh = candidateMesh;
                targetMaterials = candidateMaterials;
                targetPageResourceLeases = candidatePageResourceLeases;
                candidatePageResourceLeases = null;
                targetInstalledInOwner = true;
                sourceSlotCount = sourceSlots;
                arrayBackedSlotCount = mappedSlots;
                outputSlotCount = candidateMesh.subMeshCount;
                CaptureExplicitFallbackSummary(effectiveTable, dungeon);

                if (!TryCommitRendererHandoff(
                        sourceMeshRenderer,
                        sourceRendererWasEnabled,
                        targetMeshRenderer))
                {
                    RetireCandidate(false);
                    lastRejectReason = "atomic-handoff-failed";
                    return false;
                }

                ownsSourceSuppression = true;
                applied = true;
                lastRejectReason = "none";
                return true;
            }
            catch (Exception)
            {
                if (sourceMeshRenderer != null)
                    sourceMeshRenderer.enabled = sourceRendererWasEnabled;
                if (targetInstalledInOwner)
                    RetireCandidate(false);
                else
                {
                    MeshRenderer unownedRenderer = targetObject == null
                        ? null
                        : targetObject.GetComponent<MeshRenderer>();
                    if (unownedRenderer != null)
                    {
                        unownedRenderer.enabled = false;
                        unownedRenderer.sharedMaterials = Array.Empty<Material>();
                    }
                    MeshFilter unownedFilter = targetObject == null
                        ? null
                        : targetObject.GetComponent<MeshFilter>();
                    if (unownedFilter != null)
                        unownedFilter.sharedMesh = null;
                    DestroyOwnedObject(targetObject);
                    DestroyMesh(candidateMesh);
                    ReleasePageResourceLeases(candidatePageResourceLeases);
                }
                lastRejectReason = "candidate-install-exception";
                return false;
            }
        }

        private static void ReleasePageResourceLeases(
            PortableRuntimeV2RdbArrayPageResourceCache.Lease[] leases)
        {
            if (leases == null)
                return;
            for (int i = 0; i < leases.Length; i++)
                if (leases[i] != null)
                    leases[i].Dispose();
        }

        private bool TryValidateStockSource(out DaggerfallDungeon dungeon)
        {
            dungeon = null;
            DaggerfallUnity dfUnity = DaggerfallUnity.Instance;
            if (!initialized || sourceGameObject == null || sourceDaggerfallMesh == null ||
                sourceMeshFilter == null || sourceMeshRenderer == null || transform.name != ModelsNodeName ||
                !IsCanonicalStockTemplateName(canonicalBlockName))
            {
                lastRejectReason = "owner-or-template-identity";
                return false;
            }

            if (!Application.isPlaying || !isActiveAndEnabled || !gameObject.activeInHierarchy ||
                dfUnity == null || !dfUnity.IsReady ||
                !dfUnity.IsPathValidated ||
                GameManager.Instance == null || GameManager.Instance.PlayerEntity == null ||
                SceneManager.GetActiveScene().name != GameSceneName ||
                sourceGameObject.scene != SceneManager.GetActiveScene())
            {
                lastRejectReason = "gameplay-scene-not-ready";
                return false;
            }

            if (sourceGameObject.name != CombinedModelsName || sourceGameObject.transform.parent != transform ||
                sourceGameObject.GetComponent<AutomapModel>() != null ||
                sourceDaggerfallMesh.GetType() != typeof(DaggerfallMesh) ||
                sourceMeshRenderer.GetType() != typeof(MeshRenderer) ||
                sourceDaggerfallMesh.GetComponent<MeshFilter>() != sourceMeshFilter ||
                sourceDaggerfallMesh.GetComponent<MeshRenderer>() != sourceMeshRenderer ||
                sourceMeshRenderer.HasPropertyBlock() || sourceMeshRenderer.isPartOfStaticBatch ||
                sourceMeshRenderer.enabled == false)
            {
                lastRejectReason = "source-identity-or-renderer-state";
                return false;
            }

            sourceBlock = sourceGameObject.GetComponentInParent<DaggerfallRDBBlock>();
            dungeon = sourceGameObject.GetComponentInParent<DaggerfallDungeon>();
            if (sourceBlock == null || !sourceBlock.isActiveAndEnabled || dungeon == null ||
                !dungeon.isActiveAndEnabled || !dungeon.gameObject.activeInHierarchy ||
                sourceBlock.transform.parent != dungeon.transform ||
                transform.parent != sourceBlock.transform ||
                sourceBlock.gameObject.name != "DaggerfallBlock [" + canonicalBlockName + "]")
            {
                lastRejectReason = "dungeon-block-ownership";
                return false;
            }

            DaggerfallDungeon[] activeDungeons = FindObjectsOfType<DaggerfallDungeon>();
            int activeDungeonCount = 0;
            for (int i = 0; i < activeDungeons.Length; i++)
            {
                DaggerfallDungeon candidate = activeDungeons[i];
                if (candidate != null && candidate.isActiveAndEnabled &&
                    candidate.gameObject.activeInHierarchy && candidate.gameObject.scene == SceneManager.GetActiveScene())
                    activeDungeonCount++;
            }
            if (activeDungeonCount != 1)
            {
                lastRejectReason = "ambiguous-gameplay-dungeon";
                return false;
            }

            bool assetInjection = DaggerfallUnity.Settings.AssetInjection;
            ModManager modManager = ModManager.Instance;
            bool modManagerKnown = modManager != null;
            bool modManagerInitialized = modManagerKnown && modManager.Initialized;
            int loadedModCount = modManagerKnown ? modManager.LoadedModCount : 0;
            if (!IsCertifiedRuntimeModState(
                    assetInjection,
                    modManagerKnown,
                    modManagerInitialized,
                    loadedModCount,
                    DaggerfallUnity.Settings.LypyL_ModSystem))
            {
                lastRejectReason = assetInjection
                    ? "asset-injection-enabled"
                    : !modManagerKnown || !modManagerInitialized
                        ? "mod-manager-not-ready"
                        : "loaded-mods-not-certified";
                return false;
            }

            if (!PortableRuntimeV2RK3326Profile.IsActive)
            {
                lastRejectReason = "rk3326-profile-inactive";
                return false;
            }

            if (dungeon.DungeonTextureTable == null ||
                dungeon.DungeonTextureTable.Length != DungeonTextureTables.TableLength ||
                initialDungeonTextureTable == null || initialDungeonTextureTable.Length != dungeon.DungeonTextureTable.Length ||
                !IntArraysMatch(dungeon.DungeonTextureTable, initialDungeonTextureTable))
            {
                lastRejectReason = "dungeon-texture-table-invalid";
                return false;
            }

            if (dfUnity.ContentReader == null || dfUnity.ContentReader.BlockFileReader == null)
            {
                lastRejectReason = "stock-rdb-reader-unavailable";
                return false;
            }

            int stockBlockIndex = dfUnity.ContentReader.BlockFileReader.GetBlockIndex(canonicalBlockName);
            if (stockBlockIndex < 0 || !string.Equals(
                    dfUnity.ContentReader.BlockFileReader.GetBlockName(stockBlockIndex),
                    canonicalBlockName,
                    StringComparison.Ordinal))
            {
                lastRejectReason = "block-not-in-stock-rdb-corpus";
                return false;
            }

            lastRejectReason = "none";
            sourceDungeon = dungeon;
            return true;
        }

        private void CaptureSourceAuthorityState(Mesh mesh, Material[] materials)
        {
            sourceMesh = mesh;
            sourceMaterials = materials;
            sourceRendererWasEnabled = sourceMeshRenderer.enabled;
            sourceRendererState = RendererState.Capture(sourceMeshRenderer);
            sourceLocalPosition = sourceGameObject.transform.localPosition;
            sourceLocalRotation = sourceGameObject.transform.localRotation;
            sourceLocalScale = sourceGameObject.transform.localScale;
            sourceMeshCollider = sourceGameObject.GetComponent<MeshCollider>();
            colliderMesh = sourceMeshCollider != null ? sourceMeshCollider.sharedMesh : null;
            colliderWasEnabled = sourceMeshCollider != null && sourceMeshCollider.enabled;
            colliderScratch.Clear();
            sourceGameObject.GetComponents(colliderScratch);
            sourceColliders = colliderScratch.ToArray();
            colliderEnabledStates = new bool[sourceColliders.Length];
            meshColliderScratch.Clear();
            sourceGameObject.GetComponents(meshColliderScratch);
            sourceMeshColliders = meshColliderScratch.ToArray();
            colliderMeshes = new Mesh[sourceMeshColliders.Length];
            for (int i = 0; i < sourceColliders.Length; i++)
                colliderEnabledStates[i] = sourceColliders[i] != null && sourceColliders[i].enabled;
            for (int i = 0; i < sourceMeshColliders.Length; i++)
                colliderMeshes[i] = sourceMeshColliders[i] != null ? sourceMeshColliders[i].sharedMesh : null;

            AnimatedMaterial[] animations = sourceGameObject.GetComponents<AnimatedMaterial>();
            animationStates = new AnimationState[animations.Length];
            int[] textureKeys = sourceDaggerfallMesh.GetDefaultTextures();
            MaterialScratch.Clear();
            sourceMeshRenderer.GetSharedMaterials(MaterialScratch);

            for (int i = 0; i < animations.Length; i++)
            {
                AnimatedMaterial animation = animations[i];
                bool fallbackTarget = false;
                for (int slot = 0; slot < MaterialScratch.Count && slot < textureKeys.Length; slot++)
                {
                    if (MaterialScratch[slot] != animation.TargetMaterial)
                        continue;

                    int archive, record, frame;
                    MaterialReader.ReverseTextureKey(textureKeys[slot], out archive, out record, out frame);
                    int effectiveArchive = DungeonTextureTables.ApplyTextureTable(
                        archive,
                        initialDungeonTextureTable,
                        GameManager.Instance.PlayerGPS.ClimateSettings.ClimateType);
                    if (IsExplicitLegacyFallbackIdentity(effectiveArchive, record, frame))
                        fallbackTarget = true;
                }

                if (!fallbackTarget)
                {
                    animationStates = null;
                    lastRejectReason = "animated-material-not-explicit-fallback";
                    return;
                }

                animationStates[i] = new AnimationState
                {
                    Component = animation,
                    Target = animation.TargetMaterial,
                    Frames = animation.AnimationFrames,
                    Enabled = animation.enabled,
                };
            }
        }

        private bool CandidateMatchesSource(Mesh mesh, Material[] materials, MeshRenderer renderer)
        {
            if (mesh == null || renderer == null || sourceMesh == null || sourceMaterials == null ||
                materials == null || materials.Length != mesh.subMeshCount ||
                mesh.subMeshCount >= sourceMesh.subMeshCount || mesh.vertexCount == 0 ||
                mesh.bounds != sourceMesh.bounds || renderer.HasPropertyBlock() ||
                targetGameObject != null || sourceMeshFilter.sharedMesh != sourceMesh ||
                !CurrentSourceMaterialsMatch(sourceMaterials))
                return false;

            ulong sourceIndices = CountIndices(sourceMesh);
            ulong targetIndices = CountIndices(mesh);
            if (sourceIndices == 0 || sourceIndices != targetIndices)
                return false;

            return true;
        }

        private bool ValidateAppliedOwnership()
        {
            if (!applied || targetGameObject == null || targetMeshFilter == null ||
                targetMeshRenderer == null || targetMesh == null || sourceMeshRenderer == null ||
                sourceMeshFilter == null || sourceMeshFilter.sharedMesh != sourceMesh ||
                sourceMeshRenderer.enabled || !targetGameObject.activeInHierarchy ||
                !TargetRendererEnableStateIsOwned() || targetMeshFilter.sharedMesh != targetMesh ||
                !MaterialArraysMatch(targetMeshRenderer, targetMaterials) ||
                !CurrentSourceMaterialsMatch(sourceMaterials) ||
                !SourceCollisionStateMatches() || !SourceTransformMatches() ||
                !TargetTransformMatches(targetGameObject) ||
                !sourceRendererState.Matches(sourceMeshRenderer) ||
                !sourceRendererState.Matches(targetMeshRenderer))
                return false;

            if (sourceDungeon == null || sourceGameObject.GetComponentInParent<DaggerfallDungeon>() != sourceDungeon ||
                sourceDungeon.DungeonTextureTable == null ||
                !IntArraysMatch(sourceDungeon.DungeonTextureTable, initialDungeonTextureTable))
                return false;

            if (animationStates != null)
            {
                for (int i = 0; i < animationStates.Length; i++)
                {
                    AnimationState state = animationStates[i];
                    if (state == null || state.Component == null ||
                        state.Component.TargetMaterial != state.Target ||
                        state.Component.AnimationFrames != state.Frames ||
                        state.Component.enabled != state.Enabled)
                        return false;
                }
            }

            return true;
        }

        /// <summary>
        /// One bounded line naming which ownership check failed, so the loop can
        /// be attributed instead of guessed at.
        /// </summary>
        private void LogOwnershipRejectionOnce()
        {
            if (ownershipRejections >= MaximumOwnershipRejections)
                return;

            bool sourceMatch = CurrentSourceMaterialsMatch(sourceMaterials);
            bool targetMatch = targetMeshRenderer != null &&
                MaterialArraysMatch(targetMeshRenderer, targetMaterials);
            bool enableOwned = TargetRendererEnableStateIsOwned();
            bool collision = SourceCollisionStateMatches();
            bool transform = SourceTransformMatches();
            Debug.Log("[PRV2 RDB] reject block=" + (canonicalBlockName ?? "<unknown>") +
                " sourceMaterials=" + (sourceMatch ? 1 : 0) +
                " targetMaterials=" + (targetMatch ? 1 : 0) +
                " enableOwned=" + (enableOwned ? 1 : 0) +
                " collision=" + (collision ? 1 : 0) +
                " transform=" + (transform ? 1 : 0));
        }

        private bool TargetRendererEnableStateIsOwned()
        {
            if (targetMeshRenderer == null)
                return false;
            if (targetMeshRenderer.enabled)
                return true;

            CulledGameObjectManager culler = CulledGameObjectManager.Instance;
            if (sourceBlock != null && culler != null && culler.IsObjectCulled(sourceBlock.gameObject))
                return true;

            PortableRuntimeV2StaticGeometryVisibilityTarget visibilityTarget =
                sourceGameObject != null
                    ? sourceGameObject.GetComponent<PortableRuntimeV2StaticGeometryVisibilityTarget>()
                    : null;
            return visibilityTarget != null && visibilityTarget.VisibilitySuppressedRendererCount > 0;
        }

        private bool SourceCollisionStateMatches()
        {
            if (sourceMeshFilter == null || sourceMeshFilter.sharedMesh != sourceMesh ||
                sourceColliders == null || colliderEnabledStates == null ||
                sourceMeshColliders == null || colliderMeshes == null ||
                sourceGameObject == null)
                return false;

            colliderScratch.Clear();
            sourceGameObject.GetComponents(colliderScratch);
            if (colliderScratch.Count != sourceColliders.Length)
                return false;

            for (int i = 0; i < sourceColliders.Length; i++)
            {
                Collider collider = sourceColliders[i];
                if (collider == null || colliderScratch[i] != collider || collider.gameObject != sourceGameObject ||
                    collider.enabled != colliderEnabledStates[i])
                    return false;
            }

            meshColliderScratch.Clear();
            sourceGameObject.GetComponents(meshColliderScratch);
            if (meshColliderScratch.Count != sourceMeshColliders.Length)
                return false;
            for (int i = 0; i < sourceMeshColliders.Length; i++)
            {
                MeshCollider meshCollider = sourceMeshColliders[i];
                if (meshCollider == null || meshColliderScratch[i] != meshCollider ||
                    meshCollider.sharedMesh != colliderMeshes[i])
                    return false;
            }

            return true;
        }

        private bool SourceTransformMatches()
        {
            return sourceGameObject != null &&
                sourceGameObject.transform.localPosition == sourceLocalPosition &&
                sourceGameObject.transform.localRotation == sourceLocalRotation &&
                sourceGameObject.transform.localScale == sourceLocalScale;
        }

        private bool TargetTransformMatches(GameObject candidate)
        {
            return candidate != null &&
                candidate.transform.parent == transform &&
                candidate.transform.localPosition == sourceLocalPosition &&
                candidate.transform.localRotation == sourceLocalRotation &&
                candidate.transform.localScale == sourceLocalScale;
        }

        private bool CurrentSourceMaterialsMatch(Material[] expected)
        {
            if (sourceMeshRenderer == null || expected == null)
                return false;

            MaterialScratch.Clear();
            sourceMeshRenderer.GetSharedMaterials(MaterialScratch);
            if (MaterialScratch.Count != expected.Length)
                return false;

            for (int i = 0; i < expected.Length; i++)
                if (!ReferenceEquals(MaterialScratch[i], expected[i]))
                    return false;
            return true;
        }

        private static bool MaterialArraysMatch(Renderer renderer, Material[] expected)
        {
            if (renderer == null || expected == null)
                return false;

            MaterialScratch.Clear();
            renderer.GetSharedMaterials(MaterialScratch);
            if (MaterialScratch.Count != expected.Length)
                return false;
            for (int i = 0; i < expected.Length; i++)
                if (!ReferenceEquals(MaterialScratch[i], expected[i]))
                    return false;
            return true;
        }

        private void CaptureExplicitFallbackSummary(int[] effectiveTable, DaggerfallDungeon dungeon)
        {
            explicitFallbackSlotCount = 0;
            explicitFallbackIdentities = "none";
            if (sourceDaggerfallMesh == null || dungeon == null)
                return;

            int[] textureKeys = sourceDaggerfallMesh.GetDefaultTextures();
            Dictionary<string, int> counts = new Dictionary<string, int>();
            for (int i = 0; i < textureKeys.Length; i++)
            {
                int archive, record, frame;
                MaterialReader.ReverseTextureKey(textureKeys[i], out archive, out record, out frame);
                int effectiveArchive = DungeonTextureTables.ApplyTextureTable(
                    archive,
                    effectiveTable,
                    GameManager.Instance.PlayerGPS.ClimateSettings.ClimateType);
                if (!IsExplicitLegacyFallbackIdentity(effectiveArchive, record, frame))
                    continue;

                explicitFallbackSlotCount++;
                string identity = effectiveArchive + ":" + record + ":" + frame;
                int count;
                counts.TryGetValue(identity, out count);
                counts[identity] = count + 1;
            }

            if (counts.Count == 0)
                return;

            StringBuilder result = new StringBuilder(48);
            foreach (KeyValuePair<string, int> pair in counts)
            {
                if (result.Length > 0)
                    result.Append('|');
                result.Append(pair.Key).Append('x').Append(pair.Value);
            }
            explicitFallbackIdentities = result.ToString();
        }

        private DaggerfallRDBBlock cachedBlock;

        /// <summary>
        /// True while the legacy distance culler owns this block. Its blanket
        /// walk disables the stock renderer, which is exactly the one the apply
        /// gate requires, so an apply attempt made now can only fail - and burn a
        /// retry that the block needs after it comes back into range.
        /// </summary>
        private bool sourceRestoreDeferredUntilUncull;

        private bool IsOwnBlockCulled()
        {
            if (cachedBlock == null)
                return false;
            CulledGameObjectManager culler = CulledGameObjectManager.Instance;
            return culler != null && culler.IsObjectCulled(cachedBlock.gameObject);
        }

        private static int retireTraceCount;

        // Bounded anti-flap for the ownership loop: a reject retires the array
        // presentation and the next frame re-applies it, which is what made the
        // dungeon draw count jump between two levels for a whole session.
        private const int MaximumOwnershipRejections = 3;
        private int ownershipRejections;
        private bool suppressReapply;

        private void RetireCandidate(
            bool restoreSource,
            bool destroyImmediately = false,
            bool refreshVisibilityAfter = true)
        {
            bool ownedPresentationExists = targetGameObject != null || applied || ownsSourceSuppression;
            if (ownedPresentationExists && retireTraceCount < 3)
            {
                retireTraceCount++;
                Debug.Log("[PRV2 RDB] retire block=" + (canonicalBlockName ?? "<unknown>") +
                    " applied=" + applied + "\n" + Environment.StackTrace);
            }
            PortableRuntimeV2StaticGeometryVisibilityTarget visibilityTarget =
                sourceGameObject != null
                    ? sourceGameObject.GetComponent<PortableRuntimeV2StaticGeometryVisibilityTarget>()
                    : null;
            if (ownedPresentationExists && visibilityTarget != null)
                visibilityTarget.BeforeSourceMaterialsChange();

            if (restoreSource && (ownsSourceSuppression || applied))
            {
                // A retire must not punch a hole in a culled block: the culler
                // keeps the stock renderer off while the block is out of range,
                // and re-enabling it here would draw a distant block the culler
                // deliberately hid. The restore is deferred, not dropped: the
                // uncull notification puts the stock renderer back, otherwise the
                // snapshot taken while this block was applied would leave it with
                // no renderer at all.
                bool culled = IsOwnBlockCulled();
                sourceRestoreDeferredUntilUncull = sourceRendererWasEnabled && culled;
                bool restoreSourceEnabled = sourceRendererWasEnabled && !culled;
                RestoreRendererHandoff(sourceMeshRenderer, restoreSourceEnabled, targetMeshRenderer);
            }
            else if (targetMeshRenderer != null)
                targetMeshRenderer.enabled = false;

            if (targetMeshRenderer != null)
            {
                targetMeshRenderer.enabled = false;
                targetMeshRenderer.sharedMaterials = Array.Empty<Material>();
            }
            if (targetMeshFilter != null)
                targetMeshFilter.sharedMesh = null;

            ownsSourceSuppression = false;
            applied = false;
            visibilityRetryPending = false;

            if (targetGameObject != null)
                DestroyOwnedObject(targetGameObject, destroyImmediately);
            if (targetMesh != null)
                DestroyMesh(targetMesh, destroyImmediately);

            targetGameObject = null;
            targetMeshFilter = null;
            targetMeshRenderer = null;
            targetMesh = null;
            targetMaterials = null;
            animationStates = null;
            ReleasePageResourceLeases(targetPageResourceLeases);
            targetPageResourceLeases = null;
            arrayBackedSlotCount = 0;
            explicitFallbackSlotCount = 0;
            explicitFallbackIdentities = "none";
            outputSlotCount = sourceSlotCount;

            if (refreshVisibilityAfter && ownedPresentationExists &&
                visibilityTarget != null && isActiveAndEnabled)
                visibilityTarget.AfterSourceMaterialsChange();
        }

        private static void DestroyOwnedObject(GameObject target, bool destroyImmediately = false)
        {
            if (target == null)
                return;
            if (Application.isPlaying && !destroyImmediately)
                Destroy(target);
            else
                DestroyImmediate(target);
        }

        private static void DestroyMesh(Mesh mesh, bool destroyImmediately = false)
        {
            if (mesh == null)
                return;
            if (Application.isPlaying && !destroyImmediately)
                Destroy(mesh);
            else
                DestroyImmediate(mesh);
        }

        private static void RegisterOwner(PortableRuntimeV2RdbCombinedModelsArrayOwner owner)
        {
            if (owner == null || LiveOwners.Contains(owner))
                return;
            LiveOwners.Add(owner);
        }

        private static void UnregisterOwner(PortableRuntimeV2RdbCombinedModelsArrayOwner owner)
        {
            if (owner == null)
                return;
            LiveOwners.Remove(owner);
        }

        private static bool IntArraysMatch(int[] first, int[] second)
        {
            if (first == null || second == null || first.Length != second.Length)
                return false;
            for (int i = 0; i < first.Length; i++)
                if (first[i] != second[i])
                    return false;
            return true;
        }

        private static ulong CountIndices(Mesh mesh)
        {
            if (mesh == null)
                return 0;
            ulong result = 0;
            for (int i = 0; i < mesh.subMeshCount; i++)
                result += mesh.GetIndexCount(i);
            return result;
        }

        private static ulong FingerprintMesh(Mesh mesh)
        {
            if (mesh == null)
                return 0;

            unchecked
            {
                const ulong offset = 14695981039346656037UL;
                const ulong prime = 1099511628211UL;
                ulong hash = offset;
                hash = (hash ^ (uint)mesh.vertexCount) * prime;
                hash = (hash ^ (uint)mesh.subMeshCount) * prime;
                List<Vector3> vertices = new List<Vector3>(mesh.vertexCount);
                mesh.GetVertices(vertices);
                for (int i = 0; i < vertices.Count; i++)
                    hash = (hash ^ (uint)vertices[i].GetHashCode()) * prime;
                for (int subMesh = 0; subMesh < mesh.subMeshCount; subMesh++)
                {
                    int[] indices = mesh.GetIndices(subMesh);
                    hash = (hash ^ (uint)indices.Length) * prime;
                    for (int i = 0; i < indices.Length; i++)
                        hash = (hash ^ (uint)indices[i]) * prime;
                }
                return hash;
            }
        }
    }
}
