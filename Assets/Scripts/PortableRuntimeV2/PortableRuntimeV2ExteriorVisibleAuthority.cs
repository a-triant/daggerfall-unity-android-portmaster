using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using UnityEngine;
using UnityEngine.Rendering;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    /// <summary>
    /// Logical ownership state for the bounded Full-RMB visible set. Prepared
    /// is still Legacy visual authority: it means the complete V2 set exists
    /// but every V2 renderer remains disabled.
    /// </summary>
    public enum PortableRuntimeV2ExteriorVisibleAuthorityState : byte
    {
        Legacy = 0,
        Prepared = 1,
        V2 = 2,
    }

    /// <summary>
    /// The Editor resolver is the authority for selecting this exact stock
    /// boundary. Production code accepts only the explicit Full boundary and
    /// never searches the scene for one.
    /// </summary>
    public enum PortableRuntimeV2ExteriorStockVisualBoundary : byte
    {
        Unknown = 0,
        CanonicalFullCombinedModels = 1,
    }

    /// <summary>
    /// Renderer presentation properties relevant to the ordinary opaque
    /// visual envelope. Materials, meshes, colliders, and gameplay state are
    /// intentionally not part of this snapshot.
    /// </summary>
    [Serializable]
    public struct PortableRuntimeV2ExteriorRendererPresentationState
    {
        public int Layer { get; private set; }
        public ShadowCastingMode ShadowCastingMode { get; private set; }
        public bool ReceiveShadows { get; private set; }
        public LightProbeUsage LightProbeUsage { get; private set; }
        public ReflectionProbeUsage ReflectionProbeUsage { get; private set; }
        public MotionVectorGenerationMode MotionVectorGenerationMode { get; private set; }
        public bool AllowOcclusionWhenDynamic { get; private set; }
        public uint RenderingLayerMask { get; private set; }
        public int SortingLayerId { get; private set; }
        public int SortingOrder { get; private set; }
        public Transform ProbeAnchor { get; private set; }
        public bool ForceRenderingOff { get; private set; }
        public int RendererPriority { get; private set; }

        public bool IsValid
        {
            get { return Layer >= 0 && Layer <= 31; }
        }

        /// <summary>
        /// Captures only renderer presentation state. It deliberately does not
        /// read Renderer.material/materials or MeshFilter.mesh.
        /// </summary>
        public static PortableRuntimeV2ExteriorRendererPresentationState Capture(
            MeshRenderer renderer)
        {
            if (renderer == null)
                throw new ArgumentNullException("renderer");

            return new PortableRuntimeV2ExteriorRendererPresentationState
            {
                Layer = renderer.gameObject.layer,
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
            };
        }

        public bool Matches(MeshRenderer renderer)
        {
            if (renderer == null || !IsValid)
                return false;
            return renderer.gameObject.layer == Layer &&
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
                renderer.rendererPriority == RendererPriority;
        }

        public void Apply(MeshRenderer renderer)
        {
            if (renderer == null)
                throw new ArgumentNullException("renderer");
            if (!IsValid)
                throw new InvalidOperationException("The renderer presentation state is invalid.");

            renderer.gameObject.layer = Layer;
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
        }
    }

    /// <summary>
    /// Explicit stock binding produced by a trusted boundary resolver. The
    /// visible authority manager consumes these records and never performs a
    /// scene-wide source scan.
    /// </summary>
    public sealed class PortableRuntimeV2ExteriorStockVisualBinding
    {
        public string RmbIdentity { get; private set; }
        public int LayoutX { get; private set; }
        public int LayoutY { get; private set; }
        public Transform NaturalPlacementOwner { get; private set; }
        public MeshRenderer StockRenderer { get; private set; }
        public Matrix4x4 StockLocalToLocation { get; private set; }
        public PortableRuntimeV2ExteriorRendererPresentationState RendererState { get; private set; }
        public PortableRuntimeV2ExteriorStockVisualBoundary Boundary { get; private set; }

        public bool IsValid
        {
            get
            {
                return !string.IsNullOrEmpty(RmbIdentity) &&
                    LayoutX >= 0 && LayoutY >= 0 &&
                    NaturalPlacementOwner != null &&
                    StockRenderer != null &&
                    StockRenderer.transform != null &&
                    StockRenderer.transform.IsChildOf(NaturalPlacementOwner) &&
                    StockRenderer.transform != NaturalPlacementOwner &&
                    PortableRuntimeV2Bounds.IsFinite(StockLocalToLocation) &&
                    RendererState.IsValid &&
                    RendererState.Matches(StockRenderer) &&
                    Boundary == PortableRuntimeV2ExteriorStockVisualBoundary.CanonicalFullCombinedModels;
            }
        }

        public PortableRuntimeV2ExteriorStockVisualBinding(
            string rmbIdentity,
            int layoutX,
            int layoutY,
            Transform naturalPlacementOwner,
            MeshRenderer stockRenderer,
            Matrix4x4 stockLocalToLocation,
            PortableRuntimeV2ExteriorRendererPresentationState rendererState,
            PortableRuntimeV2ExteriorStockVisualBoundary boundary)
        {
            RmbIdentity = rmbIdentity;
            LayoutX = layoutX;
            LayoutY = layoutY;
            NaturalPlacementOwner = naturalPlacementOwner;
            StockRenderer = stockRenderer;
            StockLocalToLocation = stockLocalToLocation;
            RendererState = rendererState;
            Boundary = boundary;
        }
    }

    /// <summary>
    /// Small seam for deterministic stopped tests and future host-specific
    /// object lifetime policy. The default implementation creates only a
    /// Transform, MeshFilter, and MeshRenderer object.
    /// </summary>
    public interface IPortableRuntimeV2ExteriorVisibleObjectFactory
    {
        GameObject Create(string name, Transform parent);
        void Destroy(GameObject value);
    }

    public sealed class PortableRuntimeV2ExteriorUnityVisibleObjectFactory :
        IPortableRuntimeV2ExteriorVisibleObjectFactory
    {
        public GameObject Create(string name, Transform parent)
        {
            GameObject value = new GameObject(name ?? "PortableRuntimeV2.Full");
            if (parent != null)
                value.transform.SetParent(parent, false);
            return value;
        }

        public void Destroy(GameObject value)
        {
            if (value == null)
                return;
            if (Application.isPlaying)
                UnityEngine.Object.Destroy(value);
            else
                UnityEngine.Object.DestroyImmediate(value);
        }
    }

    /// <summary>
    /// Renderer-enabled seam used only to make the bounded transaction and
    /// rollback behavior directly testable. The production implementation is
    /// the default pass-through to Renderer.enabled.
    /// </summary>
    public interface IPortableRuntimeV2ExteriorVisibleRendererOperations
    {
        bool GetEnabled(MeshRenderer renderer);
        void SetEnabled(MeshRenderer renderer, bool enabled);
    }

    public sealed class PortableRuntimeV2ExteriorUnityVisibleRendererOperations :
        IPortableRuntimeV2ExteriorVisibleRendererOperations
    {
        public bool GetEnabled(MeshRenderer renderer)
        {
            if (renderer == null)
                throw new ArgumentNullException("renderer");
            return renderer.enabled;
        }

        public void SetEnabled(MeshRenderer renderer, bool enabled)
        {
            if (renderer == null)
                throw new ArgumentNullException("renderer");
            renderer.enabled = enabled;
        }
    }

    /// <summary>
    /// One exact packet-to-scene visible submission. It owns the GameObject
    /// lifetime only; packet, Mesh, Texture2D, and Material ownership remains
    /// with the existing D-R4B/D-R3A chain.
    /// </summary>
    public sealed class PortableRuntimeV2ExteriorVisibleSubmission
    {
        public PortableRuntimeV2ExteriorSubmissionPacket Packet { get; private set; }
        public PortableRuntimeV2ExteriorStockVisualBinding StockBinding { get; private set; }
        public GameObject GameObject { get; private set; }
        public MeshFilter MeshFilter { get; private set; }
        public MeshRenderer Renderer { get; private set; }

        internal PortableRuntimeV2ExteriorVisibleSubmission(
            PortableRuntimeV2ExteriorSubmissionPacket packet,
            PortableRuntimeV2ExteriorStockVisualBinding stockBinding,
            GameObject gameObject,
            MeshFilter meshFilter,
            MeshRenderer renderer)
        {
            Packet = packet;
            StockBinding = stockBinding;
            GameObject = gameObject;
            MeshFilter = meshFilter;
            Renderer = renderer;
        }
    }

    /// <summary>
    /// Production-capable Full30 visible submission and visual-authority
    /// owner. It consumes one already-built D-R4B packet set and one explicit
    /// canonical stock binding per packet. It has no Editor dependency, no
    /// source census, and no automatic gameplay lifecycle hook.
    /// </summary>
    public sealed class PortableRuntimeV2ExteriorVisibleAuthorityManager : IDisposable
    {
        public const float PlacementTolerance = 0.01f;
        public const int ExpectedFullRmbCount = PortableRuntimeV2ExteriorH1Contract.FullRmbCount;
        public const int ExpectedBindingCount = PortableRuntimeV2ExteriorH1Contract.FullBindingCount;
        public const int ExpectedAtlasBindingCount = 99;
        public const int ExpectedNativeBindingCount = 24;
        public const int ExpectedMaterialIdentityCount = 15;
        public const int ExpectedAtlasTextureCount = 14;
        public const int ExpectedNativeTextureCount = 1;
        public const int ExpectedCandidateUnitCount = 574;
        public const int ExpectedCandidateBucketCount = 169;
        public const long ExpectedCandidateTriangleCount = 10499L;

        private readonly IPortableRuntimeV2ExteriorVisibleObjectFactory objectFactory;
        private readonly IPortableRuntimeV2ExteriorVisibleRendererOperations rendererOperations;
        private readonly int rendererAuthorityOwnerId;
        private readonly List<PortableRuntimeV2ExteriorVisibleSubmission> submissions =
            new List<PortableRuntimeV2ExteriorVisibleSubmission>();
        private readonly List<PortableRuntimeV2ExteriorStockVisualBinding> stockBindings =
            new List<PortableRuntimeV2ExteriorStockVisualBinding>();

        private PortableRuntimeV2ExteriorSubmissionPacketSet packetSet;
        private PortableRuntimeV2ExteriorVisualContentToken preparedToken;
        private PortableRuntimeV2ExteriorVisibleAuthorityState state =
            PortableRuntimeV2ExteriorVisibleAuthorityState.Legacy;
        private bool disposed;
        private string lastError;

        public PortableRuntimeV2ExteriorVisibleAuthorityManager(
            IPortableRuntimeV2ExteriorVisibleObjectFactory objectFactory = null,
            IPortableRuntimeV2ExteriorVisibleRendererOperations rendererOperations = null)
        {
            this.objectFactory = objectFactory ?? new PortableRuntimeV2ExteriorUnityVisibleObjectFactory();
            this.rendererOperations = rendererOperations ?? new PortableRuntimeV2ExteriorUnityVisibleRendererOperations();
            rendererAuthorityOwnerId = PortableRuntimeV2ExteriorRendererAuthorityRegistry.CreateOwnerId();
        }

        public PortableRuntimeV2ExteriorVisibleAuthorityState State
        {
            get { return state; }
        }

        public PortableRuntimeV2ExteriorVisibleAuthorityState AuthorityState
        {
            get { return state; }
        }

        public PortableRuntimeV2ExteriorVisibleAuthorityState VisualAuthority
        {
            get
            {
                return state == PortableRuntimeV2ExteriorVisibleAuthorityState.V2
                    ? PortableRuntimeV2ExteriorVisibleAuthorityState.V2
                    : PortableRuntimeV2ExteriorVisibleAuthorityState.Legacy;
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

        public PortableRuntimeV2ExteriorSubmissionPacketSet PacketSet
        {
            get { return packetSet; }
        }

        public int VisibleRendererCount
        {
            get { return submissions.Count; }
        }

        public IReadOnlyList<PortableRuntimeV2ExteriorVisibleSubmission> Submissions
        {
            get { return new ReadOnlyCollection<PortableRuntimeV2ExteriorVisibleSubmission>(submissions); }
        }

        public IReadOnlyList<PortableRuntimeV2ExteriorStockVisualBinding> StockBindings
        {
            get { return new ReadOnlyCollection<PortableRuntimeV2ExteriorStockVisualBinding>(stockBindings); }
        }

        /// <summary>
        /// Creates and validates the complete disabled V2 set without changing
        /// any stock renderer. No partial set is retained on failure.
        /// </summary>
        public bool TryPrepare(
            PortableRuntimeV2ExteriorSubmissionPacketSet packets,
            IReadOnlyList<PortableRuntimeV2ExteriorStockVisualBinding> targets,
            PortableRuntimeV2ExteriorVisualContentToken currentToken,
            out string error)
        {
            error = null;
            lastError = null;
            if (disposed)
                return Fail("The visible authority manager has been disposed.", out error);
            if (state != PortableRuntimeV2ExteriorVisibleAuthorityState.Legacy ||
                submissions.Count != 0 || packetSet != null)
                return Fail("The visible authority manager already owns a prepared or transferred set.", out error);
            if (!TryValidateFull30PacketSet(packets, currentToken, out error))
                return false;
            if (!TryValidateTargetSet(packets, targets, currentToken, out error))
                return false;

            List<PortableRuntimeV2ExteriorVisibleSubmission> created =
                new List<PortableRuntimeV2ExteriorVisibleSubmission>(ExpectedFullRmbCount);
            List<PortableRuntimeV2ExteriorStockVisualBinding> orderedTargets =
                new List<PortableRuntimeV2ExteriorStockVisualBinding>(ExpectedFullRmbCount);
            try
            {
                List<PortableRuntimeV2ExteriorSubmissionPacket> orderedPackets =
                    new List<PortableRuntimeV2ExteriorSubmissionPacket>(packets.Packets);
                orderedPackets.Sort(delegate(
                    PortableRuntimeV2ExteriorSubmissionPacket left,
                    PortableRuntimeV2ExteriorSubmissionPacket right)
                {
                    return string.CompareOrdinal(left.RmbIdentity, right.RmbIdentity);
                });

                Dictionary<string, PortableRuntimeV2ExteriorStockVisualBinding> targetsByIdentity =
                    new Dictionary<string, PortableRuntimeV2ExteriorStockVisualBinding>(StringComparer.Ordinal);
                for (int i = 0; i < targets.Count; i++)
                    targetsByIdentity.Add(targets[i].RmbIdentity, targets[i]);

                for (int i = 0; i < orderedPackets.Count; i++)
                {
                    PortableRuntimeV2ExteriorSubmissionPacket packet = orderedPackets[i];
                    PortableRuntimeV2ExteriorStockVisualBinding target = targetsByIdentity[packet.RmbIdentity];
                    GameObject value = objectFactory.Create(
                        "PortableRuntimeV2.Full." + packet.RmbIdentity,
                        target.NaturalPlacementOwner);
                    if (value == null)
                        throw new InvalidOperationException("The visible object factory returned null.");
                    if (value.transform == null)
                        throw new InvalidOperationException("The visible object factory returned an object without a Transform.");

                    value.transform.SetParent(target.NaturalPlacementOwner, false);
                    value.transform.localPosition = Vector3.zero;
                    value.transform.localRotation = Quaternion.identity;
                    value.transform.localScale = Vector3.one;
                    value.hideFlags = HideFlags.DontSave;
                    value.layer = target.RendererState.Layer;

                    Component[] initialComponents = value.GetComponents<Component>();
                    if (initialComponents == null || initialComponents.Length != 1 ||
                        initialComponents[0] as Transform == null)
                        throw new InvalidOperationException("The V2 visible object contains an unexpected pre-existing component.");

                    MeshFilter filter = value.AddComponent<MeshFilter>();
                    MeshRenderer renderer = value.AddComponent<MeshRenderer>();
                    if (filter == null || renderer == null)
                        throw new InvalidOperationException("The V2 visible object could not create its visual components.");

                    filter.sharedMesh = packet.ShadowMesh;
                    Material[] materials = new Material[packet.Bindings.Count];
                    for (int bindingIndex = 0; bindingIndex < packet.Bindings.Count; bindingIndex++)
                    {
                        PortableRuntimeV2ExteriorSubmissionBinding binding = packet.Bindings[bindingIndex];
                        if (binding == null || binding.SubmeshIndex != bindingIndex || binding.Material == null)
                            throw new InvalidOperationException("The V2 visible object received an invalid ordered material binding.");
                        materials[bindingIndex] = binding.Material;
                    }
                    renderer.sharedMaterials = materials;
                    target.RendererState.Apply(renderer);
                    rendererOperations.SetEnabled(renderer, false);

                    if (!IsExactVisibleObject(value, filter, renderer, packet, target, false, out error))
                        throw new InvalidOperationException(error);

                    created.Add(new PortableRuntimeV2ExteriorVisibleSubmission(
                        packet,
                        target,
                        value,
                        filter,
                        renderer));
                    orderedTargets.Add(target);
                }

                if (created.Count != ExpectedFullRmbCount)
                    throw new InvalidOperationException("The V2 visible set did not create exactly 30 submissions.");

                submissions.AddRange(created);
                stockBindings.AddRange(orderedTargets);
                packetSet = packets;
                preparedToken = currentToken;
                state = PortableRuntimeV2ExteriorVisibleAuthorityState.Prepared;
                return true;
            }
            catch (Exception exception)
            {
                DestroyCreated(created, out string cleanupError);
                error = exception.GetType().Name + ": " + exception.Message;
                if (!string.IsNullOrEmpty(cleanupError))
                    error += " cleanup=" + cleanupError;
                lastError = error;
                state = PortableRuntimeV2ExteriorVisibleAuthorityState.Legacy;
                return false;
            }
        }

        /// <summary>
        /// Performs one bounded synchronous Legacy-to-V2 transaction. V2 is
        /// enabled first; only after the complete V2 set is live are the 30
        /// exact stock renderers disabled. No frame-yield occurs here.
        /// </summary>
        public bool TryCommitToV2(
            PortableRuntimeV2ExteriorVisualContentToken currentToken,
            out string error)
        {
            error = null;
            lastError = null;
            if (disposed)
                return Fail("The visible authority manager has been disposed.", out error);
            if (state != PortableRuntimeV2ExteriorVisibleAuthorityState.Prepared)
                return Fail("The visible authority manager requires the Prepared state before V2 commit.", out error);
            if (!preparedToken.IsValid || preparedToken != currentToken)
                return Fail("The V2 authority commit rejected a stale or mismatched content token.", out error);
            if (!TryValidatePreparedSet(currentToken, out error))
                return false;
            if (!TryClaimVisualAuthority(out error))
                return false;

            try
            {
                for (int i = 0; i < submissions.Count; i++)
                    rendererOperations.SetEnabled(submissions[i].Renderer, true);
                for (int i = 0; i < stockBindings.Count; i++)
                    rendererOperations.SetEnabled(stockBindings[i].StockRenderer, false);

                if (!TryVerifyAuthority(
                    PortableRuntimeV2ExteriorVisibleAuthorityState.V2,
                    out error))
                    throw new InvalidOperationException(error);
                state = PortableRuntimeV2ExteriorVisibleAuthorityState.V2;
                return true;
            }
            catch (Exception exception)
            {
                string failure = exception.GetType().Name + ": " + exception.Message;
                string rollbackError;
                bool rolledBack = RollbackToPrepared(out rollbackError);
                if (!rolledBack)
                {
                    error = failure + " rollback=" + rollbackError;
                    lastError = error;
                    return false;
                }
                state = PortableRuntimeV2ExteriorVisibleAuthorityState.Prepared;
                error = failure;
                lastError = error;
                return false;
            }
        }

        /// <summary>
        /// Restores all stock Full renderers before disabling any V2 renderer.
        /// If stock restoration cannot be proven, V2 remains untouched and the
        /// set is retained for diagnosis/retry.
        /// </summary>
        public bool TryRestoreLegacy(out string error)
        {
            error = null;
            lastError = null;
            if (disposed)
                return Fail("The visible authority manager has been disposed.", out error);
            if (state == PortableRuntimeV2ExteriorVisibleAuthorityState.Legacy)
                return true;
            if (!HasCompletePreparedSet())
                return Fail("The visible authority manager has an incomplete set and cannot restore Legacy safely.", out error);

            try
            {
                for (int i = 0; i < stockBindings.Count; i++)
                    rendererOperations.SetEnabled(stockBindings[i].StockRenderer, true);
            }
            catch (Exception exception)
            {
                error = "Stock Full renderer restoration failed before V2 teardown: " +
                    exception.GetType().Name + ": " + exception.Message;
                lastError = error;
                state = PortableRuntimeV2ExteriorVisibleAuthorityState.V2;
                return false;
            }

            string stockError;
            if (!TryVerifyStockEnabled(out stockError))
            {
                error = "Stock Full renderer restoration could not be proven: " + stockError;
                lastError = error;
                state = PortableRuntimeV2ExteriorVisibleAuthorityState.V2;
                return false;
            }

            try
            {
                for (int i = 0; i < submissions.Count; i++)
                    rendererOperations.SetEnabled(submissions[i].Renderer, false);
            }
            catch (Exception exception)
            {
                error = "V2 renderer disable failed after stock restoration: " +
                    exception.GetType().Name + ": " + exception.Message;
                lastError = error;
                state = PortableRuntimeV2ExteriorVisibleAuthorityState.V2;
                return false;
            }

            string v2Error;
            if (!TryVerifyV2Disabled(out v2Error))
            {
                error = "V2 renderer teardown could not be proven: " + v2Error;
                lastError = error;
                state = PortableRuntimeV2ExteriorVisibleAuthorityState.V2;
                return false;
            }

            ReleaseVisualAuthorityClaims();
            state = PortableRuntimeV2ExteriorVisibleAuthorityState.Prepared;
            return true;
        }

        /// <summary>
        /// Retires only the visible scene layer. The caller must dispose the
        /// packet set, material cache, shadow manager, and provider afterwards
        /// in that established order.
        /// </summary>
        public bool TryClear(out string error)
        {
            error = null;
            lastError = null;
            if (disposed)
                return true;
            if (state == PortableRuntimeV2ExteriorVisibleAuthorityState.V2 ||
                state == PortableRuntimeV2ExteriorVisibleAuthorityState.Prepared)
            {
                if (!TryRestoreLegacy(out error))
                    return false;
            }

            string cleanupError;
            if (!DestroyCreated(submissions, out cleanupError))
            {
                error = cleanupError;
                lastError = error;
                return false;
            }
            submissions.Clear();
            stockBindings.Clear();
            packetSet = null;
            preparedToken = default(PortableRuntimeV2ExteriorVisualContentToken);
            state = PortableRuntimeV2ExteriorVisibleAuthorityState.Legacy;
            return true;
        }

        public void Dispose()
        {
            if (disposed)
                return;
            string ignored;
            if (!TryClear(out ignored))
            {
                lastError = ignored;
                return;
            }
            disposed = true;
        }

        public static bool TryValidateFull30PacketSet(
            PortableRuntimeV2ExteriorSubmissionPacketSet packets,
            PortableRuntimeV2ExteriorVisualContentToken currentToken,
            out string error)
        {
            error = null;
            if (packets == null || packets.IsDisposed)
                return Fail("The visible authority manager requires a live packet set.", out error);
            if (!currentToken.IsValid)
                return Fail("The visible authority manager requires a valid current content token.", out error);
            if (packets.PacketCount != ExpectedFullRmbCount || packets.MaterialLeaseCount != ExpectedBindingCount)
                return Fail("The packet set is not the exact Full30/123 set.", out error);

            HashSet<string> packetIdentities = new HashSet<string>(StringComparer.Ordinal);
            HashSet<string> materialIdentities = new HashSet<string>(StringComparer.Ordinal);
            HashSet<string> atlasTextures = new HashSet<string>(StringComparer.Ordinal);
            HashSet<string> nativeTextures = new HashSet<string>(StringComparer.Ordinal);
            int bindingCount = 0;
            int atlasBindingCount = 0;
            int nativeBindingCount = 0;
            int candidateUnitCount = 0;
            int candidateBucketCount = 0;
            long candidateTriangleCount = 0L;
            string expectedH1ShaderName = PortableRuntimeV2RK3326Profile.GetExteriorH1ShaderName();
            string expectedH1ShaderVersion = PortableRuntimeV2RK3326Profile.GetExteriorH1ShaderSemanticVersion();

            for (int p = 0; p < packets.Packets.Count; p++)
            {
                PortableRuntimeV2ExteriorSubmissionPacket packet = packets.Packets[p];
                if (packet == null || !packet.Token.IsValid || packet.Token != currentToken ||
                    !packetIdentities.Add(packet.RmbIdentity) ||
                    packet.WorldGenerationId != currentToken.GenerationToken.WorldGenerationId ||
                    packet.VisibilityRevision != currentToken.GenerationToken.VisibilityRevision ||
                    packet.ExteriorVisualContentRevision != currentToken.ContentRevision ||
                    packet.ShadowMesh == null || packet.ShadowMesh.subMeshCount != packet.Bindings.Count ||
                    packet.Coverage == null || !packet.Coverage.IsValidFullManifest)
                    return Fail("The packet set contains a stale, duplicate, incomplete, or non-Full packet.", out error);

                candidateUnitCount += packet.Coverage.CandidateUnitCount;
                candidateBucketCount += packet.Coverage.StockCandidateBucketCount;
                candidateTriangleCount += packet.Coverage.CandidateTriangleCount;
                for (int b = 0; b < packet.Bindings.Count; b++)
                {
                    PortableRuntimeV2ExteriorSubmissionBinding binding = packet.Bindings[b];
                    if (binding == null || binding.SubmeshIndex != b || binding.Material == null ||
                        !binding.MaterialIdentity.IsValid ||
                        binding.MaterialIdentity.EffectiveSeason != currentToken.EffectiveSeason ||
                        binding.MaterialIdentity.ContentRevision != currentToken.ContentRevision ||
                        !string.Equals(binding.MaterialIdentity.ShaderName, expectedH1ShaderName, StringComparison.Ordinal) ||
                        !string.Equals(binding.MaterialIdentity.ShaderSemanticVersion, expectedH1ShaderVersion, StringComparison.Ordinal) ||
                        binding.Material.shader == null ||
                        !string.Equals(binding.Material.shader.name,
                            expectedH1ShaderName,
                            StringComparison.Ordinal) ||
                        !binding.Material.HasProperty("_UseAtlasAddressing") ||
                        Mathf.Abs(binding.Material.GetFloat("_UseAtlasAddressing") - 1f) > 0.0001f ||
                        binding.Material.mainTexture == null ||
                        packet.ShadowMesh.GetIndexCount(b) != binding.IndexCount)
                        return Fail("The packet set contains an invalid Mesh/material/shader binding.", out error);

                    bindingCount++;
                    materialIdentities.Add(binding.MaterialIdentity.StableIdentity);
                    if (binding.Representation == PortableRuntimeV2H1BindingRepresentation.AtlasPage)
                    {
                        atlasBindingCount++;
                        atlasTextures.Add(binding.TextureStableIdentity);
                    }
                    else if (binding.Representation == PortableRuntimeV2H1BindingRepresentation.NativeNpot)
                    {
                        nativeBindingCount++;
                        nativeTextures.Add(binding.TextureStableIdentity);
                    }
                    else
                        return Fail("The packet set contains an unsupported texture representation.", out error);
                }
            }

            if (bindingCount != ExpectedBindingCount ||
                atlasBindingCount != ExpectedAtlasBindingCount ||
                nativeBindingCount != ExpectedNativeBindingCount ||
                materialIdentities.Count != ExpectedMaterialIdentityCount ||
                atlasTextures.Count != ExpectedAtlasTextureCount ||
                nativeTextures.Count != ExpectedNativeTextureCount ||
                candidateUnitCount != ExpectedCandidateUnitCount ||
                candidateBucketCount != ExpectedCandidateBucketCount ||
                candidateTriangleCount != ExpectedCandidateTriangleCount)
                return Fail("The Full30 packet census does not reconcile to the authoritative D-R4B structural counts.", out error);
            return true;
        }

        private bool TryValidateTargetSet(
            PortableRuntimeV2ExteriorSubmissionPacketSet packets,
            IReadOnlyList<PortableRuntimeV2ExteriorStockVisualBinding> targets,
            PortableRuntimeV2ExteriorVisualContentToken currentToken,
            out string error)
        {
            error = null;
            if (targets == null || targets.Count != ExpectedFullRmbCount)
                return Fail("The visible authority manager requires exactly 30 canonical Full stock targets.", out error);

            Dictionary<string, PortableRuntimeV2ExteriorSubmissionPacket> packetsByIdentity =
                new Dictionary<string, PortableRuntimeV2ExteriorSubmissionPacket>(StringComparer.Ordinal);
            for (int i = 0; i < packets.Packets.Count; i++)
                packetsByIdentity.Add(packets.Packets[i].RmbIdentity, packets.Packets[i]);

            HashSet<string> targetIdentities = new HashSet<string>(StringComparer.Ordinal);
            HashSet<int> rendererIds = new HashSet<int>();
            for (int i = 0; i < targets.Count; i++)
            {
                PortableRuntimeV2ExteriorStockVisualBinding target = targets[i];
                if (target == null || !target.IsValid || !target.StockRenderer.enabled ||
                    !target.NaturalPlacementOwner.gameObject.activeInHierarchy ||
                    !target.StockRenderer.gameObject.activeInHierarchy ||
                    !targetIdentities.Add(target.RmbIdentity) ||
                    !rendererIds.Add(target.StockRenderer.GetInstanceID()))
                    return Fail("The Full stock target set is invalid, disabled, duplicate, or not visible.", out error);

                PortableRuntimeV2ExteriorSubmissionPacket packet;
                if (!packetsByIdentity.TryGetValue(target.RmbIdentity, out packet) ||
                    packet.LayoutX != target.LayoutX || packet.LayoutY != target.LayoutY ||
                    !MatricesNear(packet.RmbLocalToLocationMatrix, target.StockLocalToLocation, PlacementTolerance))
                    return Fail("The Full stock target set does not reconcile to packet identity/placement metadata.", out error);

                if (target.RendererState.Layer != target.StockRenderer.gameObject.layer ||
                    !target.RendererState.Matches(target.StockRenderer))
                    return Fail("The Full stock target renderer presentation state changed before preparation.", out error);
            }
            return true;
        }

        private bool TryValidatePreparedSet(
            PortableRuntimeV2ExteriorVisualContentToken currentToken,
            out string error)
        {
            error = null;
            if (!HasCompletePreparedSet())
                return Fail("The visible authority manager does not hold a complete prepared set.", out error);
            if (!preparedToken.IsValid || preparedToken != currentToken)
                return Fail("The visible authority manager rejected a stale World/Visibility/Content token.", out error);
            if (!TryValidateFull30PacketSet(packetSet, currentToken, out error))
                return false;

            for (int i = 0; i < submissions.Count; i++)
            {
                PortableRuntimeV2ExteriorVisibleSubmission submission = submissions[i];
                bool expectedEnabled = state == PortableRuntimeV2ExteriorVisibleAuthorityState.V2;
                if (!IsExactVisibleObject(
                    submission.GameObject,
                    submission.MeshFilter,
                    submission.Renderer,
                    submission.Packet,
                    submission.StockBinding,
                    expectedEnabled,
                    out error))
                    return false;
                if (submission.StockBinding.StockRenderer.enabled == expectedEnabled)
                {
                    // This branch is intentionally unreachable for the normal
                    // state model, but keeps a mismatched stock/V2 pair fail closed.
                    return Fail("The visible authority manager found an inconsistent stock/V2 renderer pair.", out error);
                }
            }
            return true;
        }

        private bool TryVerifyAuthority(
            PortableRuntimeV2ExteriorVisibleAuthorityState expected,
            out string error)
        {
            error = null;
            if (expected == PortableRuntimeV2ExteriorVisibleAuthorityState.V2)
            {
                if (!TryVerifyStockDisabled(out error))
                    return false;
                for (int i = 0; i < submissions.Count; i++)
                    if (!rendererOperations.GetEnabled(submissions[i].Renderer))
                        return Fail("The complete V2 visible set is not enabled.", out error);
                return true;
            }
            if (!TryVerifyStockEnabled(out error) || !TryVerifyV2Disabled(out error))
                return false;
            return true;
        }

        private bool RollbackToPrepared(out string error)
        {
            error = null;
            string firstError = null;
            try
            {
                for (int i = 0; i < stockBindings.Count; i++)
                    rendererOperations.SetEnabled(stockBindings[i].StockRenderer, true);
            }
            catch (Exception exception)
            {
                firstError = exception.GetType().Name + ": " + exception.Message;
            }
            try
            {
                for (int i = 0; i < submissions.Count; i++)
                    rendererOperations.SetEnabled(submissions[i].Renderer, false);
            }
            catch (Exception exception)
            {
                if (firstError == null)
                    firstError = exception.GetType().Name + ": " + exception.Message;
            }

            string stockError = null;
            string v2Error = null;
            bool complete = firstError == null && TryVerifyStockEnabled(out stockError) && TryVerifyV2Disabled(out v2Error);
            if (!complete)
            {
                error = firstError ?? stockError ?? v2Error ?? "Rollback state could not be proven.";
                return false;
            }
            ReleaseVisualAuthorityClaims();
            return true;
        }

        private bool TryClaimVisualAuthority(out string error)
        {
            error = null;
            int claimedCount = 0;
            for (int i = 0; i < stockBindings.Count; i++)
            {
                MeshRenderer renderer = stockBindings[i].StockRenderer;
                if (!PortableRuntimeV2ExteriorRendererAuthorityRegistry.TryClaimVisualAuthority(
                        renderer,
                        rendererAuthorityOwnerId,
                        PortableRuntimeV2ExteriorRendererAuthorityKind.FullV2))
                {
                    ReleaseVisualAuthorityClaims();
                    return Fail("The Full30 visual authority could not claim a stock renderer ownership seam; transfer failed closed.", out error);
                }
                claimedCount++;
            }
            return claimedCount == stockBindings.Count;
        }

        private void ReleaseVisualAuthorityClaims()
        {
            for (int i = 0; i < stockBindings.Count; i++)
                PortableRuntimeV2ExteriorRendererAuthorityRegistry.ReleaseVisualAuthority(
                    stockBindings[i].StockRenderer,
                    rendererAuthorityOwnerId,
                    PortableRuntimeV2ExteriorRendererAuthorityKind.FullV2);
        }

        private bool TryVerifyStockEnabled(out string error)
        {
            error = null;
            for (int i = 0; i < stockBindings.Count; i++)
                if (!rendererOperations.GetEnabled(stockBindings[i].StockRenderer))
                    return Fail("A canonical stock Full renderer is disabled.", out error);
            return true;
        }

        private bool TryVerifyStockDisabled(out string error)
        {
            error = null;
            for (int i = 0; i < stockBindings.Count; i++)
                if (rendererOperations.GetEnabled(stockBindings[i].StockRenderer))
                    return Fail("A canonical stock Full renderer remains enabled during V2 authority.", out error);
            return true;
        }

        private bool TryVerifyV2Disabled(out string error)
        {
            error = null;
            for (int i = 0; i < submissions.Count; i++)
                if (rendererOperations.GetEnabled(submissions[i].Renderer))
                    return Fail("A V2 renderer remains enabled after Legacy restore.", out error);
            return true;
        }

        private bool HasCompletePreparedSet()
        {
            return packetSet != null && !packetSet.IsDisposed &&
                submissions.Count == ExpectedFullRmbCount &&
                stockBindings.Count == ExpectedFullRmbCount;
        }

        private static bool IsExactVisibleObject(
            GameObject value,
            MeshFilter filter,
            MeshRenderer renderer,
            PortableRuntimeV2ExteriorSubmissionPacket packet,
            PortableRuntimeV2ExteriorStockVisualBinding target,
            bool expectedEnabled,
            out string error)
        {
            error = null;
            if (value == null || filter == null || renderer == null || packet == null || target == null ||
                value.transform == null || value.transform.parent != target.NaturalPlacementOwner ||
                value.transform.localPosition != Vector3.zero ||
                value.transform.localRotation != Quaternion.identity ||
                value.transform.localScale != Vector3.one ||
                filter.sharedMesh != packet.ShadowMesh ||
                renderer.enabled != expectedEnabled ||
                !target.RendererState.Matches(renderer))
                return Fail("A V2 visible submission does not satisfy the P3/object/renderer contract.", out error);

            Component[] components = value.GetComponents<Component>();
            if (components == null || components.Length != 3 ||
                value.GetComponent<MeshFilter>() != filter ||
                value.GetComponent<MeshRenderer>() != renderer ||
                value.GetComponents<Collider>().Length != 0 ||
                value.GetComponents<Rigidbody>().Length != 0)
                return Fail("A V2 visible submission contains an unexpected gameplay or physics component.", out error);

            Material[] materials = renderer.sharedMaterials;
            if (materials == null || materials.Length != packet.Bindings.Count ||
                packet.ShadowMesh.subMeshCount != packet.Bindings.Count)
                return Fail("A V2 visible submission has the wrong material/submesh count.", out error);
            for (int i = 0; i < materials.Length; i++)
                if (materials[i] != packet.Bindings[i].Material)
                    return Fail("A V2 visible submission does not use the exact ordered packet materials.", out error);
            return true;
        }

        private bool DestroyCreated(
            IList<PortableRuntimeV2ExteriorVisibleSubmission> values,
            out string error)
        {
            error = null;
            string firstError = null;
            for (int i = values.Count - 1; i >= 0; i--)
            {
                try
                {
                    objectFactory.Destroy(values[i] == null ? null : values[i].GameObject);
                }
                catch (Exception exception)
                {
                    if (firstError == null)
                        firstError = exception.GetType().Name + ": " + exception.Message;
                }
            }
            if (firstError != null)
            {
                error = "V2 visible object cleanup failed: " + firstError;
                return false;
            }
            return true;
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
