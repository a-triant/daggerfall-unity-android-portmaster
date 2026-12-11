using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallConnect.Utility;
using DaggerfallWorkshop.Game.Utility.ModSupport;
using DaggerfallWorkshop.PortableRuntimeV2;
using DaggerfallWorkshop.Utility;
using DaggerfallWorkshop.Utility.AssetInjection;
using UnityEngine;
using UnityEngine.Rendering;

namespace DaggerfallWorkshop
{
    public enum PortableRuntimeV2StockCombinedModelsFarFailureReason : byte
    {
        None = 0,
        AlreadyOwned = 1,
        EditorQualificationDisabled = 2,
        WrongObjectName = 3,
        MissingRenderer = 4,
        RendererDisabled = 5,
        MaterialPropertyBlock = 6,
        AnimatedObject = 7,
        MissingMeshFilter = 8,
        MissingDaggerfallMesh = 9,
        MissingSourceMesh = 10,
        SourceMeshUnreadable = 11,
        InvalidSourceVertexCount = 12,
        SourceVertexLimitExceeded = 13,
        InvalidSourceSubmeshCount = 14,
        SourceSubmeshLimitExceeded = 15,
        UnsupportedBlendShapes = 16,
        MissingPositions = 17,
        MissingNormals = 18,
        UnsupportedTopology = 19,
        SourceIndexLimitExceeded = 20,
        EmptyOrInvalidTriangles = 21,
        InvalidSourceBounds = 22,
        MaterialSubmeshCountMismatch = 23,
        MaterialSlotLimitExceeded = 24,
        TextureKeyCountMismatch = 25,
        DaggerfallUnityNotReady = 26,
        MissingMaterial = 27,
        MissingShader = 28,
        AnimatedTextureFrame = 29,
        UnsupportedShader = 30,
        UnsupportedRenderType = 31,
        UnsupportedRenderQueue = 32,
        UnsupportedPassCount = 33,
        UnsupportedMaterialKeywords = 34,
        MissingAlbedoTexture = 35,
        UnsupportedAlbedoTextureType = 36,
        TextureTransform = 37,
        TranslucentMaterialTint = 38,
        Emission = 39,
        SpectralArchive = 40,
        DynamicWindow = 41,
        MaterialIdentityMismatch = 42,
        TextureReplacement = 43,
        InvalidWorldBounds = 44,
        QueueCapacityExceeded = 45,
        ProxyBudgetExceeded = 46,
        TextureArchiveLimitExceeded = 47,
        TextureColorCacheLimitExceeded = 48,
        TextureColorLookupFailed = 49,
        TranslucentResolvedColor = 50,
        MeshBuildRejected = 51,
        MissingFarShader = 52,
        ProxyObjectCreationFailed = 53,
        PresentationOwnershipConflict = 54,
        SourceIdentityChanged = 55,
        RendererAuthorityConflict = 56,
        DeviceCacheUnavailable = 57,
    }

    /// <summary>
    /// Allocation-free diagnostic summary. ReasonMask and FailureSlotMask can
    /// contain secondary eligibility failures when explicitly collected. The
    /// high bit of FailureSlotMask represents a source-level or out-of-range
    /// failure that cannot be attributed to a material slot.
    /// </summary>
    public struct PortableRuntimeV2StockCombinedModelsFarFailureReport
    {
        public PortableRuntimeV2StockCombinedModelsFarFailureReason Primary;
        public ulong ReasonMask;
        public ulong FailureSlotMask;
        public int SlotIndex;
        public PortableRuntimeV2ExteriorFarProxyMeshFailure MeshFailure;

        public bool HasReason(PortableRuntimeV2StockCombinedModelsFarFailureReason reason)
        {
            int bit = (int)reason;
            return bit > 0 && bit < 64 && (ReasonMask & (1UL << bit)) != 0;
        }
    }

    internal enum PortableRuntimeV2ExteriorTierRegistrationDiagnosticState : byte
    {
        None = 0,
        EditorQualificationDisabled = 1,
        RegistrationScheduled = 2,
        RegistrationRequested = 3,
        Tracked = 4,
        ConfigurationGateDisabled = 5,
        OwnerActivationFailed = 6,
        Queued = 7,
        QueueCapacityRejected = 8,
        ManagerAttempted = 9,
        ManagerAccepted = 10,
        ManagerRejected = 11,
        RegistryCapacityRejected = 12,
        TargetUnavailable = 13,
    }

    /// <summary>
    /// Reversible tier owner for one stock exterior RMB CombinedModels renderer.
    /// Its only FAR alternative is a bounded child MeshRenderer; the stock mesh,
    /// MeshFilter, MeshCollider, block, door metadata, and gameplay children stay
    /// owned by DFU.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PortableRuntimeV2StockCombinedModelsTierTarget : MonoBehaviour,
        IPortableRuntimeV2ScreenSpaceTierTarget,
        IPortableRuntimeV2StaticGeometryVisibilityGroup
    {
        public const int MaximumTrackedTargets = 512;
        public const int MaximumFarProxyObjects = 128;
        public const long MaximumFarProxyBytes = 8L * 1024L * 1024L;
        public const int MaximumCachedTextureColors = 256;
        public const string FarShaderName = "Portable Runtime V2/RK3326/ExteriorFarProxy";

        private const int MaximumProxyVertices = 65535;
        private const int MaximumProxySubmeshes = 128;
        private const int MaximumProxyIndices = 196608;
        private const int MaximumSampleDimension = 1024;
        private const int ColorSampleAxis = 16;
        private const int MaximumProxyTextureArchivesPerBuild = 8;

        private static readonly PortableRuntimeV2ExteriorFarProxyMeshLimits ProxyLimits =
            new PortableRuntimeV2ExteriorFarProxyMeshLimits(
                MaximumProxyVertices,
                MaximumProxySubmeshes,
                MaximumProxyIndices);
        private static readonly Dictionary<long, Color32> AverageColorCache =
            new Dictionary<long, Color32>(MaximumCachedTextureColors);

        // Material property queries are native calls. During a FAR cook the same
        // shared material can be validated for many conditions, so cache the
        // immutable facts and re-read only the mutable tint/emission colours.
        private const int MaximumCachedMaterialFacts = 1024;
        private sealed class MaterialValidationFacts
        {
            public Material Material;
            public Shader Shader;
            public string ShaderName;
            public string RenderType;
            public int RenderQueue;
            public int PassCount;
            public int KeywordCount;
            public bool HasMainTex, HasColor, HasEmission;
            public Texture MainTexture;
            public bool MainTextureIsTexture2D;
            public Vector2 MainTexScale, MainTexOffset;
            public string Name;
        }
        private static readonly Dictionary<int, MaterialValidationFacts> MaterialFactsCache =
            new Dictionary<int, MaterialValidationFacts>(MaximumCachedMaterialFacts);
        private static readonly PortableRuntimeV2StockCombinedModelsTierTarget[] PendingFarBuilds =
            new PortableRuntimeV2StockCombinedModelsTierTarget[MaximumTrackedTargets];
        private static readonly List<Material> MaterialScratch = new List<Material>(MaximumProxySubmeshes);
        private static PortableRuntimeV2ExteriorFarLodCatalog offlineFarLodCatalog;
        private static bool offlineFarLodCatalogResolved;
        private static PortableRuntimeV2ExteriorFarPartialLodCatalog offlineFarPartialLodCatalog;
        private static bool offlineFarPartialLodCatalogResolved;

        private static int pendingFarBuildCount;
        private static int totalFarBuildEnqueues;
        private static int farTraceEnabled = -1;
        private static int farTraceCount;

        /* Bounded, opt-in breakdown of one FAR build: the device-cache read and
         * the mesh construction are the two halves that decide the hitch.
         * Dormant unless DFU_FAR_TRACE=1, at most 200 lines per process. */
        private static bool FarTrace
        {
            get
            {
                if (farTraceEnabled < 0)
                    farTraceEnabled =
                        System.Environment.GetEnvironmentVariable("DFU_FAR_TRACE") == "1"
                            ? 1
                            : 0;
                return farTraceEnabled == 1 && farTraceCount < 200;
            }
        }

        private static int liveFarProxyCount;
        private static long reservedFarProxyBytes;
        private static Material sharedFarMaterial;
        private static int successfulFarProxyBuilds;
        private static int failedFarProxyBuilds;
        private static int deniedFarProxyBuilds;
        private static uint farDeviceCacheRevision;

        private MeshRenderer sourceRenderer;
        private MeshFilter sourceFilter;
        
        private PortableRuntimeV2CombinedModelsAtlasTarget atlasTarget;
private DaggerfallMesh daggerfallMesh;
        private Mesh sourceMesh;
        private Material[] originalMaterials;
        private GameObject farProxyObject;
        private MeshRenderer farProxyRenderer;
        private Mesh farProxyMesh;
        private PortableRuntimeV2ScreenSpaceTier requestedTier;
        private bool hasOwnership;
        private bool visibilitySuppressed;
        private bool spatialHlodOverrideActive;
        private bool spatialHlodPageSelected;
        private bool expectedSourceEnabled;
        private bool expectedFarEnabled;
        private bool ownsRendererAuthority;
        private int rendererAuthorityOwnerId;
        private int sourceRendererInstanceId;
        private bool pendingFarBuild;
        private bool farBuildUnavailable;
        private uint farBuildUnavailableCacheRevision;
        private float farBuildUnavailableSince;
        private bool hasFarReservation;
        private bool farProxyCounted;
        private bool farHealthEntered;
        private bool farHealthFailed;
        private int farSourceTriangles;
        private int farProxyTriangles;
        private const int RetainedFarProxyLimit = 96;
        private bool farProxyMeshOwned;
        private bool farProxyUsesOfflineLod;
        private bool farProxyUsesDeviceCache;

#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_FPS_BOTTLENECK_DIAGNOSTICS
        // Accepted candidate provenance, independent of renderer activation.
        internal int DiagnosticFarCacheKind; // 0 unknown/generic, 1 exact shared, 2 compatible legacy
        internal void AppendFpsCensus(System.Text.StringBuilder rows, ref PortableRuntimeV2FpsCensus c)
        {
            c.Loaded++;
            bool requested = requestedTier == PortableRuntimeV2ScreenSpaceTier.Far;
            bool proxy = farProxyRenderer != null && farProxyRenderer.enabled && farProxyRenderer.gameObject.activeInHierarchy;
            bool source = sourceRenderer != null && sourceRenderer.enabled && sourceRenderer.gameObject.activeInHierarchy;
            bool array = atlasTarget != null && atlasTarget.IsAtlasPresentationActive;
            bool suppressed = requested && farProxyMesh != null && sourceRenderer != null && !sourceRenderer.enabled && !visibilitySuppressed;
            if (requested) c.Requested++;
            if (proxy) { c.Active++; if (farProxyUsesDeviceCache && DiagnosticFarCacheKind == 1) c.Shared++; else if (farProxyUsesDeviceCache && DiagnosticFarCacheKind == 2) c.Legacy++; else c.UnknownOrGeneric++; }
            if (suppressed) { c.Suppressed++; if (array) c.ArraySuppressed++; }
            if (source) { if (array) c.ArraySource++; else c.StockSource++; }
            if (visibilitySuppressed) c.VisibilitySuppressed++;
            if (pendingFarBuild) c.Pending++;
            if (farBuildUnavailable) c.Unavailable++;
            rows.Append("id=").Append(GetInstanceID()).Append(" rmb=").Append(GetOwningRmbBlockName())
                .Append(" tier=").Append(requestedTier).Append(" source=").Append(source)
                .Append(" array=").Append(array).Append(" proxy=").Append(proxy)
                .Append(" provenance=").Append(DiagnosticFarCacheKind).Append(" deviceCache=").Append(farProxyUsesDeviceCache)
                .Append(" visibilityCulled=").Append(visibilitySuppressed).Append(" pending=").Append(pendingFarBuild)
                .Append(" failure=").Append(lastFarFailure.Primary).Append('\n');
        }
#endif
        private long farReservationBytes;
        private Coroutine registrationRoutine;
        private PortableRuntimeV2StockCombinedModelsFarFailureReport lastFarFailure;
        private int tierRegistrationRequestCount;
        private int tierManagerRegistrationAttemptCount;
        private PortableRuntimeV2ExteriorTierRegistrationDiagnosticState tierRegistrationDiagnosticState;
        private string tierManagerRegistrationError;
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_VISIBILITY_SNAPSHOT_ONLY_DIAGNOSTICS
        private string farPartialCatalogProbeForDiagnostics;
#endif

        public static int PendingFarBuildCount { get { return pendingFarBuildCount; } }
        public static int LiveFarProxyCount { get { return liveFarProxyCount; } }
        public static long ReservedFarProxyBytes { get { return reservedFarProxyBytes; } }
        public static int AverageColorCacheCount { get { return AverageColorCache.Count; } }
        public static int SuccessfulFarProxyBuilds { get { return successfulFarProxyBuilds; } }
        public static int FailedFarProxyBuilds { get { return failedFarProxyBuilds; } }
        public static int DeniedFarProxyBuilds { get { return deniedFarProxyBuilds; } }
        public static int SuccessfulOfflineFarLodSelections { get; private set; }
        public static int SuccessfulOfflineFarPartialLodSelections { get; private set; }
        public PortableRuntimeV2StockCombinedModelsFarFailureReport LastFarFailure { get { return lastFarFailure; } }

        internal static void NotifyFarDeviceCacheMayHaveChanged()
        {
            unchecked { farDeviceCacheRevision++; }
        }
        internal bool HasTierOwnership { get { return hasOwnership; } }
        internal bool HasSpatialHlodOverride { get { return spatialHlodOverrideActive; } }
        internal PortableRuntimeV2ScreenSpaceTier RequestedTier { get { return requestedTier; } }
        internal bool UsesOfflineFarLod { get { return farProxyUsesOfflineLod; } }
        internal int TierRegistrationRequestCountForDiagnostics { get { return tierRegistrationRequestCount; } }
        internal int TierManagerRegistrationAttemptCountForDiagnostics { get { return tierManagerRegistrationAttemptCount; } }
        internal PortableRuntimeV2ExteriorTierRegistrationDiagnosticState TierRegistrationStateForDiagnostics
        {
            get { return tierRegistrationDiagnosticState; }
        }
        internal string TierManagerRegistrationErrorForDiagnostics { get { return tierManagerRegistrationError; } }
        internal string OwningRmbBlockNameForDiagnostics { get { return GetOwningRmbBlockName(); } }
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_RUNTIME_COOKER_POC || PORTABLE_RUNTIME_V2_DEVICE_GENERATED_RESOURCES
        // Experimental runtime cooker input probe. It evaluates the same FAR
        // safety checks as production but never claims renderer ownership or
        // changes the target's requested tier. The POC may process a source
        // that fails only the cumulative archive-count cap because it decodes
        // and releases one archive at a time; every other production gate stays
        // mandatory.
        internal bool TryGetRuntimeCookerPocSource(
            out Mesh mesh,
            out Material[] materials,
            out int[] textureKeys,
            out string blockName,
            out Mesh acceptedPartialMesh,
            out bool archiveCapOnlyFailure,
            out ulong genericWindowEmissionSlotMask,
            out string reason)
        {
            return TryGetFarCacheSource(
                true, null, false, default(ClimateBases), default(ClimateSeason), out mesh, out materials, out textureKeys, out blockName,
                out acceptedPartialMesh, out archiveCapOnlyFailure,
                out genericWindowEmissionSlotMask, out reason);
        }

        internal bool TryGetDeviceCacheFarSource(
            out Mesh mesh,
            out Material[] materials,
            out int[] textureKeys,
            out string blockName,
            out bool archiveCapOnlyFailure,
            out ulong genericWindowEmissionSlotMask,
            out string reason)
        {
            Mesh ignoredPartialMesh;
            return TryGetFarCacheSource(
                false, null, false, default(ClimateBases), default(ClimateSeason), out mesh, out materials, out textureKeys, out blockName,
                out ignoredPartialMesh, out archiveCapOnlyFailure,
                out genericWindowEmissionSlotMask, out reason);
        }

        /// <summary>
        /// Cook-only overload: validates an explicit climate material array
        /// without reading it back from the renderer, and uses the condition's
        /// climate/season directly instead of the component's current fields.
        /// The private inactive cook block never needs the renderer assignment.
        /// </summary>
        internal bool TryGetDeviceCacheFarSource(
            Material[] explicitMaterials,
            ClimateBases climate,
            ClimateSeason season,
            out Mesh mesh,
            out Material[] materials,
            out int[] textureKeys,
            out string blockName,
            out bool archiveCapOnlyFailure,
            out ulong genericWindowEmissionSlotMask,
            out string reason)
        {
            Mesh ignoredPartialMesh;
            return TryGetFarCacheSource(
                false, explicitMaterials, true, climate, season, out mesh, out materials, out textureKeys, out blockName,
                out ignoredPartialMesh, out archiveCapOnlyFailure,
                out genericWindowEmissionSlotMask, out reason);
        }

        private bool TryGetFarCacheSource(
            bool allowPartialCatalog,
            Material[] explicitMaterials,
            bool hasExplicitClimate,
            ClimateBases explicitClimate,
            ClimateSeason explicitSeason,
            out Mesh mesh,
            out Material[] materials,
            out int[] textureKeys,
            out string blockName,
            out Mesh acceptedPartialMesh,
            out bool archiveCapOnlyFailure,
            out ulong genericWindowEmissionSlotMask,
            out string reason)
        {
            mesh = null;
            materials = null;
            textureKeys = null;
            blockName = null;
            acceptedPartialMesh = null;
            archiveCapOnlyFailure = false;
            genericWindowEmissionSlotMask = 0;
            reason = null;

            PortableRuntimeV2StockCombinedModelsFarFailureReport report =
                default(PortableRuntimeV2StockCombinedModelsFarFailureReport);
            report.SlotIndex = -1;
            PortableRuntimeV2ExteriorFarPartialLodCatalog.Entry partialEntry = null;
            bool eligible = allowPartialCatalog
                ? TryCaptureEligibleStockOrPartial(
                    true, ref report, false, out partialEntry, explicitMaterials,
                    hasExplicitClimate, explicitClimate, explicitSeason)
                : TryCaptureEligibleStockState(true, ref report, false, explicitMaterials,
                    hasExplicitClimate, explicitClimate, explicitSeason);
            // Match the production FAR builder's exact generic window-emission
            // approximation. This accepts only its fully classified exterior
            // window slots; every other failed source gate remains rejected.
            bool genericWindowEmissionFallback = !eligible && partialEntry == null &&
                IsSafeGenericFarWindowEmissionFallback(report);
            if (genericWindowEmissionFallback)
                genericWindowEmissionSlotMask = report.FailureSlotMask;
            archiveCapOnlyFailure = !eligible && !genericWindowEmissionFallback &&
                report.Primary == PortableRuntimeV2StockCombinedModelsFarFailureReason.TextureArchiveLimitExceeded &&
                report.ReasonMask == FailureBit(PortableRuntimeV2StockCombinedModelsFarFailureReason.TextureArchiveLimitExceeded);
            if (!eligible && !genericWindowEmissionFallback && !archiveCapOnlyFailure)
            {
                reason = "Production FAR eligibility rejected the source: " + report.Primary;
                return false;
            }
            if (sourceMesh == null || !sourceMesh.isReadable || sourceRenderer == null ||
                sourceFilter == null || daggerfallMesh == null)
            {
                reason = "The validated FAR source references are incomplete or unreadable.";
                return false;
            }

            mesh = sourceMesh;
            if (atlasTarget != null && atlasTarget.IsExteriorSource)
            {
                Mesh stockPresentationMesh;
                if (!atlasTarget.TryGetStockPresentation(out stockPresentationMesh, out materials) ||
                    !ReferenceEquals(stockPresentationMesh, sourceMesh))
                {
                    reason = "The validated stock atlas source presentation changed during POC capture.";
                    return false;
                }
                mesh = stockPresentationMesh;
            }
            else
                materials = explicitMaterials ?? sourceRenderer.sharedMaterials;
            textureKeys = daggerfallMesh.GetDefaultTextures();
            blockName = GetOwningRmbBlockName();
            acceptedPartialMesh = partialEntry == null ? null : partialEntry.FarLodMesh;
            if (materials == null || materials.Length != mesh.subMeshCount ||
                textureKeys == null || textureKeys.Length != mesh.subMeshCount)
            {
                mesh = null;
                reason = "The source material/texture slots do not match its submeshes.";
                return false;
            }
            return true;
        }
#endif
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_VISIBILITY_SNAPSHOT_ONLY_DIAGNOSTICS
        internal bool HasPendingTierRegistrationCoroutineForDiagnostics
        {
            get { return registrationRoutine != null; }
        }
        internal string FarPartialCatalogProbeForDiagnostics
        {
            get { return farPartialCatalogProbeForDiagnostics; }
        }

        private void RecordTierRegistrationTrace(string eventName)
        {
            PortableRuntimeV2ExteriorTierRegistrationTrace.Record(
                this, eventName, registrationRoutine != null);
        }
#endif

        internal void RecordTierRegistrationRequestForDiagnostics()
        {
            tierRegistrationRequestCount++;
            tierRegistrationDiagnosticState =
                PortableRuntimeV2ExteriorTierRegistrationDiagnosticState.RegistrationRequested;
            tierManagerRegistrationError = null;
        }

        internal void RecordTierRegistrationStateForDiagnostics(
            PortableRuntimeV2ExteriorTierRegistrationDiagnosticState state,
            string managerError = null)
        {
            tierRegistrationDiagnosticState = state;
            tierManagerRegistrationError = managerError;
        }

        internal void RecordTierManagerRegistrationAttemptForDiagnostics()
        {
            tierManagerRegistrationAttemptCount++;
            tierRegistrationDiagnosticState =
                PortableRuntimeV2ExteriorTierRegistrationDiagnosticState.ManagerAttempted;
            tierManagerRegistrationError = null;
        }


#if UNITY_EDITOR || DEVELOPMENT_BUILD || PORTABLE_RUNTIME_V2_FRAMEWORK_DIAGNOSTICS || PORTABLE_RUNTIME_V2_VISIBILITY_SNAPSHOT_ONLY_DIAGNOSTICS
        // Read-only visibility diagnostics. These values expose the target's
        // current presentation without changing its tier or renderer state.
        internal void GetVisibilityDiagnosticState(
            out MeshRenderer stockRenderer,
            out MeshRenderer proxyRenderer,
            out PortableRuntimeV2ScreenSpaceTier tier,
            out bool ownsPresentation,
            out bool isFarBuildPending,
            out PortableRuntimeV2StockCombinedModelsFarFailureReason farFailure,
            out int sourceSubmeshCount)
        {
            stockRenderer = sourceRenderer;
            proxyRenderer = farProxyRenderer;
            tier = requestedTier;
            ownsPresentation = hasOwnership;
            isFarBuildPending = pendingFarBuild;
            farFailure = lastFarFailure.Primary;
            sourceSubmeshCount = sourceFilter != null && sourceFilter.sharedMesh != null
                ? sourceFilter.sharedMesh.subMeshCount
                : 0;
        }
#endif

        public bool IsAlive { get { return this != null && isActiveAndEnabled; } }
        public int StaticGeometryVisibilityId { get { return this != null ? GetInstanceID() : 0; } }
        public int VisibilitySuppressedRendererCount
        {
            get
            {

                if (!visibilitySuppressed || !hasOwnership)
                    return 0;
                if (requestedTier == PortableRuntimeV2ScreenSpaceTier.Far &&
                    farProxyRenderer != null && farProxyMesh != null)
                    return 1;
                return sourceRenderer != null ? 1 : 0;
            }
        }

        public bool TryGetVisibilityBounds(out Bounds bounds)
        {
            bounds = default(Bounds);
            if (!IsAlive)
                return false;
            if (!hasOwnership || sourceRenderer == null ||
                !HasExpectedPresentationOwnership())
                return false;

            bounds = sourceRenderer.bounds;
            if (requestedTier == PortableRuntimeV2ScreenSpaceTier.Far &&
                farProxyRenderer != null && farProxyMesh != null)
                bounds.Encapsulate(farProxyRenderer.bounds);
            return IsFinite(bounds.center) && IsFinite(bounds.extents);
        }

        public bool TryGetStaticOccluderSource(
            out MeshRenderer renderer,
            out Mesh mesh,
            out Matrix4x4 localToWorld,
            out bool sourceCurrentlyRendered)
        {
            renderer = null;
            mesh = null;
            localToWorld = Matrix4x4.identity;
            sourceCurrentlyRendered = false;
            if (!IsAlive)
                return false;
            if (!hasOwnership || sourceRenderer == null || sourceFilter == null ||
                !HasExpectedPresentationOwnership())
                return false;

            renderer = sourceRenderer;
            mesh = sourceMesh;
            localToWorld = sourceRenderer.transform.localToWorldMatrix;
            bool stockIsSelected = requestedTier != PortableRuntimeV2ScreenSpaceTier.Far ||
                farProxyRenderer == null || farProxyMesh == null;
            sourceCurrentlyRendered = stockIsSelected && !visibilitySuppressed && sourceRenderer.enabled;
            return mesh != null;
        }

        private void OnEnable()
        {
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_VISIBILITY_SNAPSHOT_ONLY_DIAGNOSTICS
            if (Application.isPlaying)
                RecordTierRegistrationTrace("target-enable");
#endif
            if (Application.isPlaying ||
                PortableRuntimeV2StockCombinedModelsTierEditorQualification.IsEnabled)
                ScheduleRegistrationAfterLayoutFrame();
        }

        private void OnDisable()
        {
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_VISIBILITY_SNAPSHOT_ONLY_DIAGNOSTICS
            RecordTierRegistrationTrace("target-disable");
#endif
            if (registrationRoutine != null)
            {
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_VISIBILITY_SNAPSHOT_ONLY_DIAGNOSTICS
                RecordTierRegistrationTrace("coroutine-cancel-disable");
#endif
                StopCoroutine(registrationRoutine);
                registrationRoutine = null;
            }
            PortableRuntimeV2RK3326Profile.UnregisterCombinedModelsTierTarget(this, false);
            TryRestoreTierOwnership();
        }

        private void OnDestroy()
        {
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_VISIBILITY_SNAPSHOT_ONLY_DIAGNOSTICS
            RecordTierRegistrationTrace("target-destroy");
#endif
            if (registrationRoutine != null)
            {
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_VISIBILITY_SNAPSHOT_ONLY_DIAGNOSTICS
                RecordTierRegistrationTrace("coroutine-cancel-destroy");
#endif
                StopCoroutine(registrationRoutine);
                registrationRoutine = null;
            }
            PortableRuntimeV2RK3326Profile.UnregisterCombinedModelsTierTarget(this, true);
            TryRestoreTierOwnership();
        }

        private IEnumerator RegisterAfterLayoutFrame()
        {
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_VISIBILITY_SNAPSHOT_ONLY_DIAGNOSTICS
            RecordTierRegistrationTrace("coroutine-start");
#endif
            // RMBLayout callers assign the pooled block's final parent and
            // position after constructing CombinedModels. First-frame capture
            // also observes the initial climate material pass.
            yield return null;
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_VISIBILITY_SNAPSHOT_ONLY_DIAGNOSTICS
            RecordTierRegistrationTrace("coroutine-resume");
#endif
            registrationRoutine = null;
            if (this != null && isActiveAndEnabled)
            {
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_VISIBILITY_SNAPSHOT_ONLY_DIAGNOSTICS
                RecordTierRegistrationTrace("profile-request-call");
#endif
                PortableRuntimeV2RK3326Profile.RegisterCombinedModelsTierTarget(this);
            }
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_VISIBILITY_SNAPSHOT_ONLY_DIAGNOSTICS
            else
                RecordTierRegistrationTrace("coroutine-abort-inactive");
#endif
        }

        /// <summary>
        /// Called by DaggerfallMesh before stock climate/dungeon material swaps.
        /// Unregistration restores the stock renderer and releases its proxy.
        /// </summary>
        public void BeforeSourceMaterialsChange()
        {
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_VISIBILITY_SNAPSHOT_ONLY_DIAGNOSTICS
            RecordTierRegistrationTrace("materials-before");
#endif
            PortableRuntimeV2RK3326Profile.SuspendCombinedModelsTierTarget(this);
            if (TryRestoreTierOwnership())
                return;

            // A climate/dungeon material swap is authoritative stock work. If
            // another system changed presentation state while a proxy was
            // active, fail closed before DaggerfallMesh applies its new mats.
            // Releasing ownership makes a second manager unregister safe.
            CancelPendingFarBuild();
            if (farProxyRenderer != null)
                farProxyRenderer.enabled = false;
            if (sourceRenderer != null)
                sourceRenderer.enabled = true;
            ReleaseFarProxy();
            ClearCapturedState();
            PortableRuntimeV2RK3326Profile.SuspendCombinedModelsTierTarget(this);
        }

        /// <summary>Rechecks the new stock material identity after a swap.</summary>
        public void AfterSourceMaterialsChange()
        {
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_VISIBILITY_SNAPSHOT_ONLY_DIAGNOSTICS
            RecordTierRegistrationTrace("materials-after");
#endif
            ScheduleRegistrationAfterLayoutFrame();
        }

        /// <summary>
        /// Enables the otherwise inactive ownership gate for a disposable
        /// Editor PreviewScene qualification. Call EndEditorQualification()
        /// in a finally block after restoring all captured targets.
        /// </summary>
        public static void BeginEditorQualification()
        {
            PortableRuntimeV2StockCombinedModelsTierEditorQualification.IsEnabled = true;
        }

        public static void EndEditorQualification()
        {
            PortableRuntimeV2StockCombinedModelsTierEditorQualification.IsEnabled = false;
        }

        private void ScheduleRegistrationAfterLayoutFrame()
        {
            if (!isActiveAndEnabled)
            {
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_VISIBILITY_SNAPSHOT_ONLY_DIAGNOSTICS
                RecordTierRegistrationTrace("schedule-rejected-inactive");
#endif
                RecordTierRegistrationStateForDiagnostics(
                    PortableRuntimeV2ExteriorTierRegistrationDiagnosticState.TargetUnavailable);
                return;
            }

            if (!Application.isPlaying &&
                !PortableRuntimeV2StockCombinedModelsTierEditorQualification.IsEnabled)
            {
                RecordTierRegistrationStateForDiagnostics(
                    PortableRuntimeV2ExteriorTierRegistrationDiagnosticState.EditorQualificationDisabled);
                return;
            }

            if (Application.isPlaying)
            {
                RecordTierRegistrationStateForDiagnostics(
                    PortableRuntimeV2ExteriorTierRegistrationDiagnosticState.RegistrationScheduled);
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_VISIBILITY_SNAPSHOT_ONLY_DIAGNOSTICS
                RecordTierRegistrationTrace("registration-scheduled");
#endif
                // Material refreshes can call AfterSourceMaterialsChange repeatedly
                // before the next frame. Keep the already-pending callback so this
                // target still reaches the manager after the final swap settles.
                if (registrationRoutine != null)
                {
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_VISIBILITY_SNAPSHOT_ONLY_DIAGNOSTICS
                    RecordTierRegistrationTrace("registration-schedule-coalesced");
#endif
                    return;
                }
                registrationRoutine = StartCoroutine(RegisterAfterLayoutFrame());
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_VISIBILITY_SNAPSHOT_ONLY_DIAGNOSTICS
                RecordTierRegistrationTrace("coroutine-handle-assigned");
#endif
            }
            else
                PortableRuntimeV2RK3326Profile.RegisterCombinedModelsTierTarget(this);
        }

        public bool TryBeginTierOwnership(out Bounds staticWorldBounds)
        {
            PortableRuntimeV2StockCombinedModelsFarFailureReport ignored;
            return TryBeginTierOwnership(out staticWorldBounds, out ignored, false);
        }

        /// <summary>
        /// Explicit qualification entry point. It uses the same eligibility
        /// gate as production and can collect secondary reasons without adding
        /// logging or per-target allocations to the runtime path.
        /// </summary>
        public bool TryBeginTierOwnershipForDiagnostics(
            out Bounds staticWorldBounds,
            out PortableRuntimeV2StockCombinedModelsFarFailureReport report)
        {
            return TryBeginTierOwnership(out staticWorldBounds, out report, true);
        }

        /// <summary>
        /// Inspects the unchanged FAR eligibility gate without claiming
        /// renderer ownership. The Universal RMB runtime uses this only after
        /// natural Tier registration fails, to prove that every failure is
        /// confined to catalog-pinned stock dynamic-window slots.
        /// </summary>
        internal bool TryInspectTierEligibilityForHybridFallback(
            out PortableRuntimeV2StockCombinedModelsFarFailureReport report)
        {
            report = default(PortableRuntimeV2StockCombinedModelsFarFailureReport);
            report.SlotIndex = -1;
            if (hasOwnership)
            {
                RecordFailure(ref report, PortableRuntimeV2StockCombinedModelsFarFailureReason.AlreadyOwned, -1);
                return false;
            }

            return TryCaptureEligibleStockState(true, ref report);
        }

        /// <summary>
        /// Adds a second presentation lease for the experimental spatial page.
        /// Existing tier and FarProxy ownership remain authoritative; this
        /// lease only selects stock or hides both per-block renderers together.
        /// </summary>
        internal bool TrySetSpatialHlodOverride(
            bool enabled,
            bool pageSelected,
            bool allowEditorStockShader,
            out bool ownershipAcquired)
        {
            ownershipAcquired = false;
            if (!enabled)
            {
                if (!hasOwnership)
                {
                    spatialHlodOverrideActive = false;
                    spatialHlodPageSelected = false;
                    return true;
                }

                if (!ReassertCurrentPresentationWhenStillOwned())
                    return false;

                spatialHlodOverrideActive = false;
                spatialHlodPageSelected = false;
                ApplyCurrentTierRepresentation();
                return HasExpectedPresentationOwnership();
            }

            if (!hasOwnership)
            {
                Bounds ignoredBounds;
                PortableRuntimeV2StockCombinedModelsFarFailureReport ignoredReport;
                if (!TryBeginTierOwnership(
                    out ignoredBounds,
                    out ignoredReport,
                    false,
                    allowEditorStockShader))
                    return false;
                ownershipAcquired = true;
            }

            if (!ReassertCurrentPresentationWhenStillOwned())
                return false;

            spatialHlodOverrideActive = true;
            spatialHlodPageSelected = pageSelected;
            ApplySpatialHlodRepresentation();
            return HasExpectedPresentationOwnership();
        }

        /// <summary>
        /// Exposes the precise stock source retained by this target without
        /// allocating. Atlas targets return their guarded stock mesh reference.
        /// </summary>
        internal bool TryGetSpatialHlodSource(
            out MeshRenderer stockRenderer,
            out Mesh stockMesh,
            out MeshRenderer proxyRenderer)
        {
            stockRenderer = null;
            stockMesh = null;
            proxyRenderer = null;

            if (!IsAlive)
                return false;

            if (sourceRenderer == null)
                sourceRenderer = GetComponent<MeshRenderer>();
            if (sourceFilter == null)
                sourceFilter = GetComponent<MeshFilter>();
            if (atlasTarget == null)
                atlasTarget = GetComponent<PortableRuntimeV2CombinedModelsAtlasTarget>();

            if (sourceRenderer == null || sourceFilter == null)
                return false;

            stockRenderer = sourceRenderer;
            proxyRenderer = farProxyRenderer;
            if (hasOwnership)
                stockMesh = sourceMesh;
            else if (atlasTarget != null && atlasTarget.IsExteriorSource)
            {
                Material[] ignoredMaterials;
                if (!atlasTarget.TryGetStockPresentation(out stockMesh, out ignoredMaterials))
                    return false;
            }
            else
                stockMesh = sourceFilter.sharedMesh;

            return stockMesh != null;
        }

        /// <summary>Used by teardown owners to end the page lease synchronously.</summary>
        internal bool ClearSpatialHlodOverrideForExternalRestore()
        {
            if (!spatialHlodOverrideActive)
                return true;

            if (!ReassertCurrentPresentationWhenStillOwned())
            {
                spatialHlodOverrideActive = false;
                spatialHlodPageSelected = false;
                return false;
            }

            spatialHlodOverrideActive = false;
            spatialHlodPageSelected = false;
            ApplyCurrentTierRepresentation();
            return HasExpectedPresentationOwnership();
        }

        private bool TryBeginTierOwnership(
            out Bounds staticWorldBounds,
            out PortableRuntimeV2StockCombinedModelsFarFailureReport report,
            bool collectSecondary,
            bool allowEditorStockShader = false)
        {
            staticWorldBounds = default(Bounds);
            report = default(PortableRuntimeV2StockCombinedModelsFarFailureReport);
            report.SlotIndex = -1;
            if (hasOwnership)
            {
                RecordFailure(ref report, PortableRuntimeV2StockCombinedModelsFarFailureReason.AlreadyOwned, -1);
                lastFarFailure = report;
                return false;
            }
            PortableRuntimeV2ExteriorFarPartialLodCatalog.Entry partialFarEntry;
            bool sourceEligibleForFar = TryCaptureEligibleStockOrPartial(
                collectSecondary, ref report, allowEditorStockShader, out partialFarEntry);
            if (!sourceEligibleForFar && partialFarEntry == null &&
                IsSafeGenericFarWindowEmissionFallback(report))
                sourceEligibleForFar = true;
            if (!sourceEligibleForFar)
            {
                lastFarFailure = report;
                if (!IsWindowEmissionOnlyFarFailure(report))
                    return false;

                PortableRuntimeV2UniversalRmbRuntimeTarget handoffHybridTarget =
                    GetComponent<PortableRuntimeV2UniversalRmbRuntimeTarget>();
                bool hybridOwnsPresentation = handoffHybridTarget != null &&
                    handoffHybridTarget.IsHybridActive;
                if (PortableRuntimeV2UniversalRmbRuntimePackage.RuntimeOptInEnabled ||
                    hybridOwnsPresentation)
                {
                    // An opted-in Hybrid can retain these exact window slots
                    // only through its existing validated handoff. FAR-only
                    // with Hybrid disabled has no such lease to yield and may
                    // own distance selection while keeping the Array renderer
                    // as its exact visible fallback.
                    if (!HasWindowCompatiblePrimaryFailure(report))
                        return false;

                    PortableRuntimeV2StockCombinedModelsFarFailureReport validatedWindowRejection;
                    string handoffError;
                    if (handoffHybridTarget == null ||
                        !handoffHybridTarget.TryYieldWindowOnlyFallbackToStockTierOwnership(
                            out validatedWindowRejection, out handoffError))
                        return false;

                    PortableRuntimeV2StockCombinedModelsFarFailureReport afterYield =
                        default(PortableRuntimeV2StockCombinedModelsFarFailureReport);
                    afterYield.SlotIndex = -1;
                    PortableRuntimeV2ExteriorFarPartialLodCatalog.Entry partialFarEntryAfterYield;
                    bool eligibleAfterYield = TryCaptureEligibleStockOrPartial(
                        collectSecondary, ref afterYield, allowEditorStockShader, out partialFarEntryAfterYield);
                    if (!eligibleAfterYield && !WindowRejectionMatchesAfterYield(
                        validatedWindowRejection, afterYield, collectSecondary))
                    {
                        report = afterYield;
                        lastFarFailure = report;
                        return false;
                    }

                    if (eligibleAfterYield)
                    {
                        report = default(PortableRuntimeV2StockCombinedModelsFarFailureReport);
                        partialFarEntry = partialFarEntryAfterYield;
                    }
                    else
                        report = validatedWindowRejection;
                }
            }

            // If the accepted Hybrid lease currently owns this renderer, ask
            // its existing window-only handoff contract to restore Stock
            // before the partial FAR owner claims it. Never bypass an active
            // Hybrid renderer authority lease.
            if (partialFarEntry != null)
            {
                PortableRuntimeV2UniversalRmbRuntimeTarget activeHybridTarget =
                    GetComponent<PortableRuntimeV2UniversalRmbRuntimeTarget>();
                if (activeHybridTarget != null && activeHybridTarget.IsHybridActive)
                {
                    PortableRuntimeV2StockCombinedModelsFarFailureReport hybridWindowRejection;
                    string handoffError;
                    if (!activeHybridTarget.TryYieldCataloguedPartialFarFallbackToStockTierOwnership(
                            report, partialFarEntry, out hybridWindowRejection, out handoffError))
                    {
                        lastFarFailure = report;
                        return false;
                    }

                    PortableRuntimeV2StockCombinedModelsFarFailureReport afterHybridYield =
                        default(PortableRuntimeV2StockCombinedModelsFarFailureReport);
                    afterHybridYield.SlotIndex = -1;
                    PortableRuntimeV2ExteriorFarPartialLodCatalog.Entry partialAfterYield;
                    if (!TryCaptureEligibleStockOrPartial(
                            true, ref afterHybridYield, allowEditorStockShader, out partialAfterYield) ||
                        partialAfterYield == null ||
                        !ReferenceEquals(partialAfterYield, partialFarEntry) ||
                        !FarFailureReportsMatch(report, afterHybridYield))
                    {
                        report = afterHybridYield;
                        lastFarFailure = report;
                        return false;
                    }
                    partialFarEntry = partialAfterYield;
                    report = default(PortableRuntimeV2StockCombinedModelsFarFailureReport);
                    report.SlotIndex = -1;
                }
            }

            staticWorldBounds = sourceRenderer.bounds;
            if (!IsFinite(staticWorldBounds.center) || !IsFinite(staticWorldBounds.extents))
            {
                RecordFailure(ref report, PortableRuntimeV2StockCombinedModelsFarFailureReason.InvalidWorldBounds, -1);
                lastFarFailure = report;
                ClearUnownedSourceReferences();
                return false;
            }

            originalMaterials = new Material[MaterialScratch.Count];
            MaterialScratch.CopyTo(originalMaterials);
            sourceMesh = atlasTarget != null && atlasTarget.IsExteriorSource
                ? atlasTarget.StockMesh
                : sourceFilter.sharedMesh;
            expectedSourceEnabled = sourceRenderer.enabled;
            expectedFarEnabled = false;
            requestedTier = PortableRuntimeV2ScreenSpaceTier.Near;
            visibilitySuppressed = false;
            spatialHlodOverrideActive = false;
            spatialHlodPageSelected = false;

            rendererAuthorityOwnerId = PortableRuntimeV2ExteriorRendererAuthorityRegistry.CreateOwnerId();
            sourceRendererInstanceId = sourceRenderer.GetInstanceID();
            if (!PortableRuntimeV2ExteriorRendererAuthorityRegistry.TryClaimVisualAuthority(
                    sourceRenderer,
                    rendererAuthorityOwnerId,
                    PortableRuntimeV2ExteriorRendererAuthorityKind.StockTierPresentation))
            {
                RecordFailure(ref report,
                    PortableRuntimeV2StockCombinedModelsFarFailureReason.RendererAuthorityConflict, -1);
                lastFarFailure = report;
                ClearUnownedSourceReferences();
                return false;
            }
            ownsRendererAuthority = true;
            hasOwnership = true;
            farBuildUnavailable = false;
            lastFarFailure = default(PortableRuntimeV2StockCombinedModelsFarFailureReport);
            report = lastFarFailure;

            PortableRuntimeV2UniversalRmbRuntimeTarget hybridTarget =
                GetComponent<PortableRuntimeV2UniversalRmbRuntimeTarget>();
            if (hybridTarget != null)
                hybridTarget.OnStockTierOwnershipReady();

            return true;
        }

        private static bool HasWindowCompatiblePrimaryFailure(
            PortableRuntimeV2StockCombinedModelsFarFailureReport report)
        {
            bool compatiblePrimary =
                report.Primary == PortableRuntimeV2StockCombinedModelsFarFailureReason.DynamicWindow ||
                report.Primary == PortableRuntimeV2StockCombinedModelsFarFailureReason.Emission;
            if (!compatiblePrimary || report.SlotIndex < 0 || report.SlotIndex >= 63)
                return false;

            ulong primaryBit = 1UL << report.SlotIndex;
            return report.FailureSlotMask != 0 && (report.FailureSlotMask & primaryBit) != 0;
        }

        private static bool IsWindowEmissionOnlyFarFailure(
            PortableRuntimeV2StockCombinedModelsFarFailureReport report)
        {
            ulong allowedReasons =
                FailureBit(PortableRuntimeV2StockCombinedModelsFarFailureReason.UnsupportedMaterialKeywords) |
                FailureBit(PortableRuntimeV2StockCombinedModelsFarFailureReason.Emission) |
                FailureBit(PortableRuntimeV2StockCombinedModelsFarFailureReason.DynamicWindow);
            const ulong sourceFailureBit = 1UL << 63;
            if (report.Primary == PortableRuntimeV2StockCombinedModelsFarFailureReason.None ||
                report.SlotIndex < 0 || report.SlotIndex >= 63 ||
                !report.HasReason(report.Primary) || report.ReasonMask == 0 ||
                (report.ReasonMask & ~allowedReasons) != 0 ||
                (report.FailureSlotMask & sourceFailureBit) != 0 || report.FailureSlotMask == 0)
                return false;

            bool hasWindowOrEmission =
                report.HasReason(PortableRuntimeV2StockCombinedModelsFarFailureReason.DynamicWindow) ||
                report.HasReason(PortableRuntimeV2StockCombinedModelsFarFailureReason.Emission);
            ulong primarySlotBit = 1UL << report.SlotIndex;
            return hasWindowOrEmission && (report.FailureSlotMask & primarySlotBit) != 0;
        }

        private static bool WindowRejectionMatchesAfterYield(
            PortableRuntimeV2StockCombinedModelsFarFailureReport validated,
            PortableRuntimeV2StockCombinedModelsFarFailureReport observed,
            bool collectedAllFailures)
        {
            if (validated.Primary != observed.Primary || validated.SlotIndex != observed.SlotIndex ||
                !HasWindowCompatiblePrimaryFailure(observed))
                return false;

            if (!collectedAllFailures)
                return true;

            return validated.ReasonMask == observed.ReasonMask &&
                   validated.FailureSlotMask == observed.FailureSlotMask &&
                   validated.MeshFailure == observed.MeshFailure;
        }

        /// <summary>
        /// Tests the narrow per-slot exception contract used by the partial FAR
        /// catalog. Source-level failures and every unapproved material reason
        /// remain hard Stock fallbacks.
        /// </summary>
        public static bool IsPartialFarFailureSetAllowed(
            PortableRuntimeV2StockCombinedModelsFarFailureReport report,
            ulong exactWindowOrEmissionSlotMask)
        {
            ulong allowedReasons =
                FailureBit(PortableRuntimeV2StockCombinedModelsFarFailureReason.UnsupportedMaterialKeywords) |
                FailureBit(PortableRuntimeV2StockCombinedModelsFarFailureReason.Emission) |
                FailureBit(PortableRuntimeV2StockCombinedModelsFarFailureReason.DynamicWindow);
            ulong sourceFailureBit = 1UL << 63;
            if (report.Primary == PortableRuntimeV2StockCombinedModelsFarFailureReason.None ||
                report.SlotIndex < 0 || report.SlotIndex >= 63 ||
                !report.HasReason(report.Primary) || report.ReasonMask == 0 ||
                (report.ReasonMask & ~allowedReasons) != 0 ||
                (report.FailureSlotMask & sourceFailureBit) != 0 ||
                report.FailureSlotMask == 0 || exactWindowOrEmissionSlotMask == 0 ||
                (report.FailureSlotMask & ~exactWindowOrEmissionSlotMask) != 0)
                return false;

            ulong primarySlotBit = 1UL << report.SlotIndex;
            return (report.FailureSlotMask & primarySlotBit) != 0;
        }

        /// <summary>
        /// Accepts the generic FAR approximation only when every failed slot
        /// is an exact, classified _EMISSION window material. The generated
        /// proxy keeps source geometry and bounds while intentionally dropping
        /// distant window glow; all other eligibility failures remain Stock.
        /// </summary>
        private static bool IsSafeGenericFarWindowEmissionFailureSet(
            PortableRuntimeV2StockCombinedModelsFarFailureReport report,
            IList<Material> materials,
            int[] textureKeys,
            ClimateBases climate,
            ClimateSeason season)
        {
            ulong allowedReasons =
                FailureBit(PortableRuntimeV2StockCombinedModelsFarFailureReason.UnsupportedMaterialKeywords) |
                FailureBit(PortableRuntimeV2StockCombinedModelsFarFailureReason.Emission) |
                FailureBit(PortableRuntimeV2StockCombinedModelsFarFailureReason.DynamicWindow);
            const ulong sourceFailureBit = 1UL << 63;
            if (report.Primary == PortableRuntimeV2StockCombinedModelsFarFailureReason.None ||
                report.SlotIndex < 0 || report.SlotIndex >= 63 ||
                !report.HasReason(report.Primary) || report.ReasonMask == 0 ||
                (report.ReasonMask & ~allowedReasons) != 0 ||
                !report.HasReason(PortableRuntimeV2StockCombinedModelsFarFailureReason.UnsupportedMaterialKeywords) ||
                (report.FailureSlotMask & sourceFailureBit) != 0 || report.FailureSlotMask == 0 ||
                materials == null || textureKeys == null || materials.Count == 0 ||
                materials.Count > 63 || materials.Count != textureKeys.Length ||
                report.SlotIndex >= materials.Count)
                return false;

            ulong validSlotMask = (1UL << materials.Count) - 1UL;
            if ((report.FailureSlotMask & ~validSlotMask) != 0 ||
                (report.FailureSlotMask & (1UL << report.SlotIndex)) == 0)
                return false;

            for (int slot = 0; slot < materials.Count; slot++)
            {
                if ((report.FailureSlotMask & (1UL << slot)) == 0)
                    continue;

                Material material = materials[slot];
                if (material == null)
                    return false;
                string[] keywords = material.shaderKeywords;
                if (keywords == null || keywords.Length != 1 ||
                    !string.Equals(keywords[0], "_EMISSION", StringComparison.Ordinal) ||
                    !material.HasProperty("_EmissionColor") ||
                    !material.HasProperty("_MainTex") || !(material.mainTexture is Texture2D))
                    return false;

                // Disabled windows retain the stock _EMISSION keyword with a
                // black color. FAR drops window emission for every style, so
                // zero intensity is valid after the same exact classification.
                Color emission = material.GetColor("_EmissionColor");
                if (!IsFinite(emission.r) || !IsFinite(emission.g) ||
                    !IsFinite(emission.b) || !IsFinite(emission.a))
                    return false;

                int archive, record, frame;
                MaterialReader.ReverseTextureKey(textureKeys[slot], out archive, out record, out frame);
                int effectiveArchive = ClimateSwaps.ApplyClimate(archive, record, climate, season);
                if (frame != 0 || !ClimateSwaps.IsExteriorWindow(effectiveArchive, record))
                    return false;

                string expectedMaterialName = string.Format(
                    "TEXTURE.{0:000} [Index={1}]", effectiveArchive, record);
                if (!MaterialIdentityMatches(material.name, effectiveArchive, record))
                    return false;
            }

            return true;
        }

        private bool IsSafeGenericFarWindowEmissionFallback(
            PortableRuntimeV2StockCombinedModelsFarFailureReport report)
        {
            if (sourceRenderer == null || sourceFilter == null || sourceMesh == null || daggerfallMesh == null ||
                PortableRuntimeV2UniversalRmbRuntimePackage.RuntimeOptInEnabled)
                return false;

            PortableRuntimeV2UniversalRmbRuntimeTarget hybridTarget =
                GetComponent<PortableRuntimeV2UniversalRmbRuntimeTarget>();
            if (hybridTarget != null && hybridTarget.IsHybridActive)
                return false;

            return IsSafeGenericFarWindowEmissionFailureSet(
                report, MaterialScratch, daggerfallMesh.GetDefaultTextures(),
                daggerfallMesh.Climate, daggerfallMesh.Season);
        }

        private static bool FarFailureReportsMatch(
            PortableRuntimeV2StockCombinedModelsFarFailureReport expected,
            PortableRuntimeV2StockCombinedModelsFarFailureReport observed)
        {
            return expected.Primary == observed.Primary &&
                expected.ReasonMask == observed.ReasonMask &&
                expected.FailureSlotMask == observed.FailureSlotMask &&
                expected.SlotIndex == observed.SlotIndex &&
                expected.MeshFailure == observed.MeshFailure;
        }

        /// <summary>
        /// Independent visibility lease composed by the tier owner. The
        /// selected tier remains intact while the currently selected renderer
        /// representation is suppressed or restored.
        /// </summary>
        public bool TrySetVisibilitySuppressed(bool suppressed)
        {

            if (!hasOwnership)
            {
                visibilitySuppressed = false;
                return !suppressed;
            }
            if (sourceRenderer == null)
            {
                if (!suppressed)
                    visibilitySuppressed = false;
                return !suppressed;
            }
            if (!HasExpectedPresentationOwnership())
                return false;

            PortableRuntimeV2UniversalRmbRuntimeTarget hybridTarget =
                GetComponent<PortableRuntimeV2UniversalRmbRuntimeTarget>();
            if (suppressed && hybridTarget != null &&
                !hybridTarget.BeforeStockTierVisibilitySuppression(true))
                return false;

            if (visibilitySuppressed == suppressed)
                return true;

            visibilitySuppressed = suppressed;
            ApplyCurrentTierRepresentation();
            if (!suppressed && hybridTarget != null)
                return hybridTarget.AfterStockTierPresentationChange(requestedTier, false) &&
                    HasExpectedPresentationOwnership();
            return HasExpectedPresentationOwnership();
        }

        public bool TryApplyTier(PortableRuntimeV2ScreenSpaceTier tier)
        {
            if (!hasOwnership || !HasExpectedPresentationOwnership())
            {
                lastFarFailure.Primary = PortableRuntimeV2StockCombinedModelsFarFailureReason.PresentationOwnershipConflict;
                lastFarFailure.ReasonMask = FailureBit(lastFarFailure.Primary);
                return false;
            }

            if (tier == PortableRuntimeV2ScreenSpaceTier.Far && farBuildUnavailable &&
                lastFarFailure.Primary == PortableRuntimeV2StockCombinedModelsFarFailureReason.DeviceCacheUnavailable &&
                (farBuildUnavailableCacheRevision != farDeviceCacheRevision ||
                 Time.realtimeSinceStartup - farBuildUnavailableSince > 10f))
                farBuildUnavailable = false;

            if (spatialHlodOverrideActive)
            {
                if (spatialHlodPageSelected && tier != PortableRuntimeV2ScreenSpaceTier.Far &&
                    !PortableRuntimeV2SpatialHlodController.BeforeTargetLeavesFar(this))
                    return false;

                if (spatialHlodOverrideActive)
                {
                    PortableRuntimeV2UniversalRmbRuntimeTarget pageHybridTarget =
                        GetComponent<PortableRuntimeV2UniversalRmbRuntimeTarget>();
                    if (tier == PortableRuntimeV2ScreenSpaceTier.Far && pageHybridTarget != null &&
                        !pageHybridTarget.BeforeStockTierPresentationChange(tier))
                        return false;
                    if (requestedTier != tier)
                        PortableRuntimeV2RK3326Profile.InvalidateVisibility();
                    requestedTier = tier;
                    ApplySpatialHlodRepresentation();
                    if ((tier == PortableRuntimeV2ScreenSpaceTier.Near ||
                        tier == PortableRuntimeV2ScreenSpaceTier.Mid) && pageHybridTarget != null &&
                        !pageHybridTarget.AfterStockTierPresentationChange(tier, visibilitySuppressed))
                        return false;
                    if (tier == PortableRuntimeV2ScreenSpaceTier.Far &&
                        (farProxyRenderer == null || farProxyMesh == null) && !farBuildUnavailable)
                        EnqueueFarBuild();
                    return HasExpectedPresentationOwnership();
                }
            }

            PortableRuntimeV2UniversalRmbRuntimeTarget hybridTarget =
                GetComponent<PortableRuntimeV2UniversalRmbRuntimeTarget>();
            if (tier == PortableRuntimeV2ScreenSpaceTier.Far && hybridTarget != null &&
                !hybridTarget.BeforeStockTierPresentationChange(tier))
                return false;
            if (!HasExpectedPresentationOwnership())
                return false;
            if (requestedTier != tier)
                PortableRuntimeV2RK3326Profile.InvalidateVisibility();
            requestedTier = tier;

            switch (tier)
            {
                case PortableRuntimeV2ScreenSpaceTier.Near:
                case PortableRuntimeV2ScreenSpaceTier.Mid:
                    /* Restore the stock renderer first: if that throws, the
                     * block still has a representation.  The proxy mesh is
                     * deliberately kept resident and only hidden: a camera
                     * turn or a slider move must never have to rebuild it.
                     * Memory stays bounded by the proxy budget, and the world
                     * drain releases it when the block is retired. */
                    ApplyStockRepresentation();
                    /* Bounded retention: keep the proxy resident while the
                     * working set is small enough, and fall back to the old
                     * release-on-stock behaviour before the budget can fill
                     * with proxies nobody can see. */
                    if (!PortableRuntimeV2DeviceOptimizationSettings.RmbFarLodEnabled ||
                        liveFarProxyCount > RetainedFarProxyLimit)
                        ReleaseFarProxy();
                    if (hybridTarget != null &&
                        !hybridTarget.AfterStockTierPresentationChange(tier, visibilitySuppressed))
                        return false;
                    return HasExpectedPresentationOwnership();

                case PortableRuntimeV2ScreenSpaceTier.Far:
                    if (!PortableRuntimeV2DeviceOptimizationSettings.RmbFarLodEnabled)
                    {
                        ApplyStockRepresentation();
                        // Re-enable must go through the device-cache reader
                        // again. A retained in-memory proxy could outlive a
                        // removed or invalidated SD-cache record.
                        if (farProxyUsesDeviceCache)
                            ReleaseFarProxy();
                        if (hybridTarget != null &&
                            !hybridTarget.AfterStockTierPresentationChange(tier, visibilitySuppressed))
                            return false;
                        return HasExpectedPresentationOwnership();
                    }

                    if (farProxyRenderer != null && farProxyMesh != null)
                    {
                        if (farProxyUsesDeviceCache)
                        {
                            ApplyFarRepresentation();
                            return true;
                        }

                        // An OFF-to-ON transition may find a proxy that was
                        // created by an older/Editor-only path. Do not reuse a
                        // PC-cooked or generic proxy as a device-cache hit.
                        ApplyStockRepresentation();
                        ReleaseFarProxy();
                        farBuildUnavailable = false;
                    }

                    // Keep the stock renderer visible while a single bounded
                    // build queue prepares an alternate. A rejected or over-
                    // budget build also fails to the visible stock renderer.
                    if (!farBuildUnavailable)
                        EnqueueFarBuild();
                    return true;

                default:
                    return false;
            }
        }

        public bool TryRestoreTierOwnership()
        {

            PortableRuntimeV2UniversalRmbRuntimeTarget hybridTarget =
                GetComponent<PortableRuntimeV2UniversalRmbRuntimeTarget>();
            if (hybridTarget != null && !hybridTarget.BeforeStockTierOwnershipRelease())
                return false;

            if (spatialHlodOverrideActive)
                PortableRuntimeV2SpatialHlodController.BeforeTargetTierOwnershipRelease(this);

            if (!hasOwnership)
            {
                CancelPendingFarBuild();
                ReleaseFarProxy();
                return true;
            }
            if (sourceRenderer == null)
            {
                ClearCapturedState();
                ReleaseFarProxy();
                return true;
            }
            if (!HasExpectedPresentationOwnership())
                return false;

            CancelPendingFarBuild();
            visibilitySuppressed = false;
            ApplyStockRepresentation();
            ReleaseFarProxy();
            ClearCapturedState();
            return true;
        }

        /// <summary>
        /// The coordinator drains at most one expensive FAR mesh build per
        /// update. Newly requested FAR content stays stock-visible until this
        /// owner has a complete validated proxy ready to publish.
        /// </summary>
        public static bool ProcessOnePendingFarBuild()
        {
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_FPS_BOTTLENECK_DIAGNOSTICS
            using (PortableRuntimeV2FpsBottleneckDiagnostics.Enter(PortableRuntimeV2FpsStage.BuildQueue))
            {
#endif

            if (pendingFarBuildCount == 0)
                return false;

            PortableRuntimeV2StockCombinedModelsTierTarget target = PendingFarBuilds[0];
            for (int i = 1; i < pendingFarBuildCount; i++)
                PendingFarBuilds[i - 1] = PendingFarBuilds[i];
            pendingFarBuildCount--;
            PendingFarBuilds[pendingFarBuildCount] = null;
            if (target == null)
            {
                ReleaseSharedCachesIfIdle();
                return true;
            }

            target.pendingFarBuild = false;
            PortableRuntimeV2FarAudit.NoteQueue(pendingFarBuildCount,
                                               totalFarBuildEnqueues);
            if (!target.hasOwnership || target.requestedTier != PortableRuntimeV2ScreenSpaceTier.Far ||
                !target.HasExpectedPresentationOwnership())
            {
                ReleaseSharedCachesIfIdle();
                return true;
            }

            long buildStarted = System.Diagnostics.Stopwatch.GetTimestamp();
            target.TryBuildFarProxy();
            double buildMs = (System.Diagnostics.Stopwatch.GetTimestamp() - buildStarted) *
                1000.0 / System.Diagnostics.Stopwatch.Frequency;
            if (buildMs >= 25.0)
            {
                UnityEngine.Debug.Log("[PRV2 LOAD] far-proxy target=" +
                    (target.transform.root != null ? target.transform.root.name : target.name) +
                    " ms=" + buildMs.ToString("F1", System.Globalization.CultureInfo.InvariantCulture) +
                    " pending=" + pendingFarBuildCount.ToString(System.Globalization.CultureInfo.InvariantCulture));
            }
            if (target.farProxyRenderer != null &&
                target.requestedTier == PortableRuntimeV2ScreenSpaceTier.Far &&
                target.HasExpectedPresentationOwnership())
            {
                // The exact visible renderer just changed from stock source
                // mesh to an approximation. Invalidate all source-geometry
                // proofs before that proxy can be culled with the old epoch.
                PortableRuntimeV2RK3326Profile.InvalidateVisibility();
                if (target.spatialHlodOverrideActive)
                    target.ApplySpatialHlodRepresentation();
                else
                    target.ApplyFarRepresentation();
            }
            ReleaseSharedCachesIfIdle();
            return true;
        
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_FPS_BOTTLENECK_DIAGNOSTICS
            }
#endif
}

        private bool TryCaptureEligibleStockState(
            bool collectSecondary,
            ref PortableRuntimeV2StockCombinedModelsFarFailureReport report,
            bool allowEditorStockShader = false,
            Material[] explicitMaterials = null,
            bool hasExplicitClimate = false,
            ClimateBases explicitClimate = default(ClimateBases),
            ClimateSeason explicitSeason = default(ClimateSeason))
        {
            if (!Application.isPlaying && !PortableRuntimeV2StockCombinedModelsTierEditorQualification.IsEnabled)
            {
                RecordFailure(ref report, PortableRuntimeV2StockCombinedModelsFarFailureReason.EditorQualificationDisabled, -1);
                if (!collectSecondary) return false;
            }
            if (!string.Equals(gameObject.name, "CombinedModels", StringComparison.Ordinal))
            {
                RecordFailure(ref report, PortableRuntimeV2StockCombinedModelsFarFailureReason.WrongObjectName, -1);
                if (!collectSecondary) return false;
            }

            sourceRenderer = GetComponent<MeshRenderer>();
            sourceFilter = GetComponent<MeshFilter>();
            
            atlasTarget = GetComponent<PortableRuntimeV2CombinedModelsAtlasTarget>();
daggerfallMesh = GetComponent<DaggerfallMesh>();
            if (sourceRenderer == null)
            {
                RecordFailure(ref report, PortableRuntimeV2StockCombinedModelsFarFailureReason.MissingRenderer, -1);
                if (!collectSecondary) return false;
            }
            else
            {
                if (!sourceRenderer.enabled)
                {
                    RecordFailure(ref report, PortableRuntimeV2StockCombinedModelsFarFailureReason.RendererDisabled, -1);
                    if (!collectSecondary) return false;
                }
                if (sourceRenderer.HasPropertyBlock())
                {
                    RecordFailure(ref report, PortableRuntimeV2StockCombinedModelsFarFailureReason.MaterialPropertyBlock, -1);
                    if (!collectSecondary) return false;
                }
            }
            if (sourceFilter == null)
            {
                RecordFailure(ref report, PortableRuntimeV2StockCombinedModelsFarFailureReason.MissingMeshFilter, -1);
                if (!collectSecondary) return false;
            }
            if (daggerfallMesh == null)
            {
                RecordFailure(ref report, PortableRuntimeV2StockCombinedModelsFarFailureReason.MissingDaggerfallMesh, -1);
                if (!collectSecondary) return false;
            }
            if (GetComponent<Animator>() != null || GetComponent<Animation>() != null)
            {
                RecordFailure(ref report, PortableRuntimeV2StockCombinedModelsFarFailureReason.AnimatedObject, -1);
                if (!collectSecondary) return false;
            }

            Material[] atlasStockMaterials = null;
            if (atlasTarget != null && atlasTarget.IsExteriorSource)
            {
                if (!atlasTarget.TryGetStockPresentation(out sourceMesh, out atlasStockMaterials))
                {
                    RecordFailure(ref report, PortableRuntimeV2StockCombinedModelsFarFailureReason.SourceIdentityChanged, -1);
                    if (!collectSecondary) return false;
                }
            }
            else
            {
                sourceMesh = sourceFilter == null ? null : sourceFilter.sharedMesh;
            }
            CollectSourceMeshFailures(sourceMesh, collectSecondary, ref report);
            if (!collectSecondary && report.Primary != PortableRuntimeV2StockCombinedModelsFarFailureReason.None)
                return false;

            MaterialScratch.Clear();
            if (atlasTarget != null && atlasTarget.IsExteriorSource && atlasStockMaterials != null)
                MaterialScratch.AddRange(atlasStockMaterials);
            else if (explicitMaterials != null)
                MaterialScratch.AddRange(explicitMaterials);
            else if (sourceRenderer != null)
                sourceRenderer.GetSharedMaterials(MaterialScratch);
            int sourceSubmeshCount = sourceMesh == null ? 0 : sourceMesh.subMeshCount;
            if (MaterialScratch.Count == 0 || MaterialScratch.Count != sourceSubmeshCount)
            {
                RecordFailure(ref report, PortableRuntimeV2StockCombinedModelsFarFailureReason.MaterialSubmeshCountMismatch, -1);
                if (!collectSecondary) return false;
            }
            if (MaterialScratch.Count > MaximumProxySubmeshes)
            {
                RecordFailure(ref report, PortableRuntimeV2StockCombinedModelsFarFailureReason.MaterialSlotLimitExceeded, -1);
                if (!collectSecondary) return false;
            }

            int[] textureKeys = daggerfallMesh == null ? null : daggerfallMesh.GetDefaultTextures();
            if (textureKeys == null || textureKeys.Length != MaterialScratch.Count)
            {
                RecordFailure(ref report, PortableRuntimeV2StockCombinedModelsFarFailureReason.TextureKeyCountMismatch, -1);
                if (!collectSecondary) return false;
            }

            DaggerfallUnity dfUnity = DaggerfallUnity.Instance;
            if (dfUnity == null || !dfUnity.IsReady || dfUnity.MaterialReader == null)
            {
                RecordFailure(ref report, PortableRuntimeV2StockCombinedModelsFarFailureReason.DaggerfallUnityNotReady, -1);
                return false;
            }

            if (textureKeys != null)
            {
                int materialCount = Math.Min(MaterialScratch.Count, textureKeys.Length);
                for (int i = 0; i < materialCount; i++)
                {
                    int archive, record, frame;
                    MaterialReader.ReverseTextureKey(textureKeys[i], out archive, out record, out frame);
                    ClimateBases effectiveClimate = hasExplicitClimate ? explicitClimate : daggerfallMesh.Climate;
                    ClimateSeason effectiveSeason = hasExplicitClimate ? explicitSeason : daggerfallMesh.Season;
                    int effectiveArchive = ClimateSwaps.ApplyClimate(
                        archive, record, effectiveClimate, effectiveSeason);
                    CollectMaterialFailures(MaterialScratch[i], effectiveArchive, record, frame, i,
                        collectSecondary, ref report, allowEditorStockShader,
                        effectiveClimate, effectiveSeason);
                    if (!collectSecondary && report.Primary != PortableRuntimeV2StockCombinedModelsFarFailureReason.None)
                        return false;
                }
            }
            return report.Primary == PortableRuntimeV2StockCombinedModelsFarFailureReason.None;
        }

        private bool TryCaptureEligibleStockOrPartial(
            bool collectSecondary,
            ref PortableRuntimeV2StockCombinedModelsFarFailureReport report,
            bool allowEditorStockShader,
            out PortableRuntimeV2ExteriorFarPartialLodCatalog.Entry partialEntry,
            Material[] explicitMaterials = null,
            bool hasExplicitClimate = false,
            ClimateBases explicitClimate = default(ClimateBases),
            ClimateSeason explicitSeason = default(ClimateSeason))
        {
            partialEntry = null;
            if (TryCaptureEligibleStockState(collectSecondary, ref report, allowEditorStockShader,
                    explicitMaterials, hasExplicitClimate, explicitClimate, explicitSeason))
                return true;

            // A production eligibility probe normally exits on its first
            // failure. Re-run the same gates once with secondary collection so
            // a partial catalog can attribute every failed slot before it is
            // allowed to own the renderer.
            if (!collectSecondary)
            {
                report = default(PortableRuntimeV2StockCombinedModelsFarFailureReport);
                report.SlotIndex = -1;
                if (TryCaptureEligibleStockState(true, ref report, allowEditorStockShader,
                        explicitMaterials, hasExplicitClimate, explicitClimate, explicitSeason))
                {
                    report = default(PortableRuntimeV2StockCombinedModelsFarFailureReport);
                    report.SlotIndex = -1;
                    return true;
                }
            }

#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_VISIBILITY_SNAPSHOT_ONLY_DIAGNOSTICS
            return TryResolvePartialFarLodEntry(report, out partialEntry);
#else
            // Runtime Android FAR ownership is cache-first. A source that fails
            // the strict stock eligibility gates remains stock-rendered; do
            // not load a PC-cooked partial FAR catalog to admit it.
            return false;
#endif
        }

        private bool TryResolvePartialFarLodEntry(
            PortableRuntimeV2StockCombinedModelsFarFailureReport report,
            out PortableRuntimeV2ExteriorFarPartialLodCatalog.Entry partialEntry)
        {
            partialEntry = null;
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_VISIBILITY_SNAPSHOT_ONLY_DIAGNOSTICS
            farPartialCatalogProbeForDiagnostics = null;
#endif
            if (sourceMesh == null || daggerfallMesh == null || sourceRenderer == null || sourceFilter == null)
                return false;

            if (!offlineFarPartialLodCatalogResolved)
            {
                offlineFarPartialLodCatalog = Resources.Load<PortableRuntimeV2ExteriorFarPartialLodCatalog>(
                    PortableRuntimeV2ExteriorFarPartialLodCatalog.ResourcesPath);
                offlineFarPartialLodCatalogResolved = true;
            }
            if (offlineFarPartialLodCatalog == null)
            {
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_VISIBILITY_SNAPSHOT_ONLY_DIAGNOSTICS
                farPartialCatalogProbeForDiagnostics = "catalog-resource-missing";
                RecordTierRegistrationTrace("partial-catalog-resource-missing");
#endif
                return false;
            }

            string blockName = GetOwningRmbBlockName();
            DFBlock block;
            if (string.IsNullOrEmpty(blockName) ||
                !RMBLayout.GetBlockData(blockName, out block) || block.Name != blockName)
            {
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_VISIBILITY_SNAPSHOT_ONLY_DIAGNOSTICS
                farPartialCatalogProbeForDiagnostics = "block-data-unavailable block=" + blockName;
                RecordTierRegistrationTrace("partial-catalog-block-data-unavailable");
#endif
                return false;
            }

            PortableRuntimeV2ExteriorFarPartialLodCatalog.Entry candidate;
            string fallbackReason;
            int[] textureKeys = daggerfallMesh.GetDefaultTextures();
            bool resolved = offlineFarPartialLodCatalog.TryResolve(
                blockName,
                block.Index,
                block.Position,
                daggerfallMesh,
                sourceMesh,
                MaterialScratch,
                textureKeys,
                QualitySettings.activeColorSpace,
                out candidate,
                out fallbackReason);
            bool failureSetAllowed = resolved && candidate != null &&
                IsPartialFarFailureSetAllowed(report, candidate.PartialSlotMask);
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_VISIBILITY_SNAPSHOT_ONLY_DIAGNOSTICS
            string partialMask = candidate != null
                ? "0x" + candidate.PartialSlotMask.ToString("X16", CultureInfo.InvariantCulture)
                : "unavailable";
            farPartialCatalogProbeForDiagnostics =
                "key=" + blockName + "/" + block.Index.ToString(CultureInfo.InvariantCulture) + "/" +
                block.Position.ToString(CultureInfo.InvariantCulture) + "/" + daggerfallMesh.Climate + "/" +
                daggerfallMesh.Season + "/" + daggerfallMesh.WindowStyle + "/" + QualitySettings.activeColorSpace +
                " resolver=" + (fallbackReason ?? "matched") +
                " candidate=" + (candidate != null) +
                " partialMask=" + partialMask +
                " failureSetAllowed=" + failureSetAllowed;
            RecordTierRegistrationTrace(failureSetAllowed
                ? "partial-catalog-match"
                : candidate != null ? "partial-catalog-failure-set-rejected" : "partial-catalog-miss");
#endif
            if (!failureSetAllowed)
                return false;

            partialEntry = candidate;
            return true;
        }

        private static MaterialValidationFacts GetMaterialValidationFacts(Material material)
        {
            int id = material.GetInstanceID();
            MaterialValidationFacts facts;
            if (MaterialFactsCache.TryGetValue(id, out facts) &&
                ReferenceEquals(facts.Material, material) &&
                ReferenceEquals(facts.Shader, material.shader))
                return facts;
            if (MaterialFactsCache.Count >= MaximumCachedMaterialFacts)
                MaterialFactsCache.Clear();
            facts = BuildMaterialValidationFacts(material);
            MaterialFactsCache[id] = facts;
            return facts;
        }

        private static MaterialValidationFacts BuildMaterialValidationFacts(Material material)
        {
            MaterialValidationFacts facts = new MaterialValidationFacts
            {
                Material = material,
                Shader = material.shader,
                RenderType = material.GetTag("RenderType", true, string.Empty),
                RenderQueue = material.renderQueue,
                PassCount = material.passCount,
                KeywordCount = material.shaderKeywords.Length,
                HasMainTex = material.HasProperty("_MainTex"),
                HasColor = material.HasProperty("_Color"),
                HasEmission = material.HasProperty("_EmissionColor"),
                Name = material.name,
            };
            facts.ShaderName = facts.Shader != null ? facts.Shader.name : null;
            facts.MainTexture = facts.HasMainTex ? material.mainTexture : null;
            facts.MainTextureIsTexture2D = facts.MainTexture is Texture2D;
            if (facts.HasMainTex)
            {
                facts.MainTexScale = material.GetTextureScale("_MainTex");
                facts.MainTexOffset = material.GetTextureOffset("_MainTex");
            }
            return facts;
        }

        private static void CollectMaterialFailures(
            Material material,
            int archive,
            int record,
            int frame,
            int slot,
            bool collectSecondary,
            ref PortableRuntimeV2StockCombinedModelsFarFailureReport report,
            bool allowEditorStockShader = false,
            ClimateBases climateForLog = default(ClimateBases),
            ClimateSeason seasonForLog = default(ClimateSeason))
        {
            if (material == null)
            {
                RecordFailure(ref report, PortableRuntimeV2StockCombinedModelsFarFailureReason.MissingMaterial, slot);
                return;
            }
            MaterialValidationFacts facts = GetMaterialValidationFacts(material);
            if (facts.Shader == null)
            {
                RecordFailure(ref report, PortableRuntimeV2StockCombinedModelsFarFailureReason.MissingShader, slot);
                if (!collectSecondary) return;
            }
            if (frame != 0)
            {
                RecordFailure(ref report, PortableRuntimeV2StockCombinedModelsFarFailureReason.AnimatedTextureFrame, slot);
                if (!collectSecondary) return;
            }
            bool expectedShader = facts.Shader != null &&
                facts.ShaderName == PortableRuntimeV2RK3326Profile.StaticShaderName;
#if UNITY_EDITOR
            expectedShader |= allowEditorStockShader && Application.isPlaying &&
                PortableRuntimeV2SpatialHlodController.IsEditorExperimentEnabled &&
                facts.Shader != null && facts.ShaderName == "Daggerfall/Default";
#endif
            if (facts.Shader != null && !expectedShader)
            {
                RecordFailure(ref report, PortableRuntimeV2StockCombinedModelsFarFailureReason.UnsupportedShader, slot);
                if (!collectSecondary) return;
            }
            if (facts.RenderType != "Opaque")
            {
                RecordFailure(ref report, PortableRuntimeV2StockCombinedModelsFarFailureReason.UnsupportedRenderType, slot);
                if (!collectSecondary) return;
            }
            if (facts.RenderQueue >= 0 && facts.RenderQueue != (int)RenderQueue.Geometry)
            {
                RecordFailure(ref report, PortableRuntimeV2StockCombinedModelsFarFailureReason.UnsupportedRenderQueue, slot);
                if (!collectSecondary) return;
            }
            if (facts.PassCount != 1)
            {
                RecordFailure(ref report, PortableRuntimeV2StockCombinedModelsFarFailureReason.UnsupportedPassCount, slot);
                if (!collectSecondary) return;
            }
            if (facts.KeywordCount != 0)
            {
                RecordFailure(ref report, PortableRuntimeV2StockCombinedModelsFarFailureReason.UnsupportedMaterialKeywords, slot);
                if (!collectSecondary) return;
            }
            if (!facts.HasMainTex || facts.MainTexture == null)
            {
                RecordFailure(ref report, PortableRuntimeV2StockCombinedModelsFarFailureReason.MissingAlbedoTexture, slot);
                if (!collectSecondary) return;
            }
            else if (!facts.MainTextureIsTexture2D)
            {
                RecordFailure(ref report, PortableRuntimeV2StockCombinedModelsFarFailureReason.UnsupportedAlbedoTextureType, slot);
                if (!collectSecondary) return;
            }

            if (facts.HasMainTex)
            {
                if (facts.MainTexScale != Vector2.one || facts.MainTexOffset != Vector2.zero)
                {
                    RecordFailure(ref report, PortableRuntimeV2StockCombinedModelsFarFailureReason.TextureTransform, slot);
                    if (!collectSecondary) return;
                }
            }
            if (facts.HasColor && material.GetColor("_Color").a < 0.999f)
            {
                RecordFailure(ref report, PortableRuntimeV2StockCombinedModelsFarFailureReason.TranslucentMaterialTint, slot);
                if (!collectSecondary) return;
            }
            if (facts.HasEmission &&
                material.GetColor("_EmissionColor").maxColorComponent > 0.0001f)
            {
                RecordFailure(ref report, PortableRuntimeV2StockCombinedModelsFarFailureReason.Emission, slot);
                if (!collectSecondary) return;
            }
            if (TextureFile.IsSpectralArchive(archive))
            {
                RecordFailure(ref report, PortableRuntimeV2StockCombinedModelsFarFailureReason.SpectralArchive, slot);
                if (!collectSecondary) return;
            }
            if (ClimateSwaps.IsExteriorWindow(archive, record))
            {
                RecordFailure(ref report, PortableRuntimeV2StockCombinedModelsFarFailureReason.DynamicWindow, slot);
                if (!collectSecondary) return;
            }

            string expectedMaterialName = string.Format(
                "TEXTURE.{0:000} [Index={1}]", archive, record);
            string actualMaterialName = material.name;
            if (!MaterialIdentityMatches(actualMaterialName, archive, record))
            {
                Debug.LogWarning("[PRV2 FAR IDENTITY] slot=" + slot +
                    " archive=" + archive + " record=" + record +
                    " expected=" + expectedMaterialName +
                    " actual=" + (actualMaterialName ?? "<null>") +
                    " cachedName=" + (facts.Name ?? "<null>") +
                    " climate=" + climateForLog + " season=" + seasonForLog +
                    " shader=" + (facts.ShaderName ?? "<null>"));
                RecordFailure(ref report, PortableRuntimeV2StockCombinedModelsFarFailureReason.MaterialIdentityMismatch, slot);
                if (!collectSecondary) return;
            }

            if (HasInjectedTextureOrMaterial(archive, record, frame))
                RecordFailure(ref report, PortableRuntimeV2StockCombinedModelsFarFailureReason.TextureReplacement, slot);
        }

        // The owner names a material after the archive and record it was built
        // from: "TEXTURE.069 [Index=3]".  A climate or season variant uses the
        // same texture set in a different archive block, and those blocks differ
        // by a multiple of 100 (69 -> 169, 269 for winter), while the set itself
        // is archive % 100.  Comparing the bare archive therefore rejected every
        // climate-swapped exterior material and FAR never kept a proxy: the log
        // showed expected TEXTURE.069 against the real TEXTURE.169 and the audit
        // showed built=56 released=56 far=0.  Comparing the set and the record
        // accepts those variants and still rejects a material from another set
        // or another record.
        private static bool MaterialIdentityMatches(
            string materialName, int archive, int record)
        {
            if (string.IsNullOrEmpty(materialName) || archive < 0 || record < 0)
                return false;

            const string prefix = "TEXTURE.";
            const string indexTag = " [Index=";
            if (!materialName.StartsWith(prefix, StringComparison.Ordinal))
                return false;

            int close = materialName.IndexOf(indexTag, StringComparison.Ordinal);
            if (close <= prefix.Length)
                return false;

            int actualArchive;
            if (!int.TryParse(
                    materialName.Substring(prefix.Length, close - prefix.Length),
                    out actualArchive))
                return false;

            int valueStart = close + indexTag.Length;
            int valueEnd = materialName.IndexOf(']', valueStart);
            if (valueEnd <= valueStart)
                return false;

            int actualRecord;
            if (!int.TryParse(
                    materialName.Substring(valueStart, valueEnd - valueStart),
                    out actualRecord))
                return false;

            return actualRecord == record &&
                   (actualArchive % 100) == (archive % 100);
        }

        private static bool HasInjectedTextureOrMaterial(int archive, int record, int frame)
        {
            if (!DaggerfallUnity.Settings.AssetInjection)
                return false;

            string materialName = string.Format(
                "TEXTURE.{0:000} [Index={1}]", archive, record);
            ModManager modManager = ModManager.Instance;
            if (modManager != null)
            {
                foreach (Mod mod in modManager.Mods)
                {
                    if (mod == null || !mod.Enabled)
                        continue;
                    if (mod.HasAsset(materialName))
                        return true;
                    if (mod.HasAsset(TextureReplacement.GetName(archive, record, frame)))
                        return true;
                    if (mod.HasAsset(TextureReplacement.GetName(archive, record, frame, TextureMap.Normal)) ||
                        mod.HasAsset(TextureReplacement.GetName(archive, record, frame, TextureMap.Height)) ||
                        mod.HasAsset(TextureReplacement.GetName(archive, record, frame, TextureMap.Emission)) ||
                        mod.HasAsset(TextureReplacement.GetName(archive, record, frame, TextureMap.MetallicGloss)) ||
                        mod.HasAsset(TextureReplacement.GetName(archive, record, frame, TextureMap.Mask)))
                        return true;
                }
            }

            if (TextureReplacement.TextureExistsAmongLooseFiles(archive, record, frame, TextureMap.Albedo) ||
                TextureReplacement.TextureExistsAmongLooseFiles(archive, record, frame, TextureMap.Normal) ||
                TextureReplacement.TextureExistsAmongLooseFiles(archive, record, frame, TextureMap.Height) ||
                TextureReplacement.TextureExistsAmongLooseFiles(archive, record, frame, TextureMap.Emission) ||
                TextureReplacement.TextureExistsAmongLooseFiles(archive, record, frame, TextureMap.MetallicGloss) ||
                TextureReplacement.TextureExistsAmongLooseFiles(archive, record, frame, TextureMap.Mask))
                return true;

            string xmlBasePath = Path.Combine(
                TextureReplacement.TexturesPath,
                TextureReplacement.GetName(archive, record, frame));
            return XMLManager.XmlFileExists(xmlBasePath);
        }

        private static void CollectSourceMeshFailures(
            Mesh mesh,
            bool collectSecondary,
            ref PortableRuntimeV2StockCombinedModelsFarFailureReport report)
        {
            if (mesh == null)
            {
                RecordFailure(ref report, PortableRuntimeV2StockCombinedModelsFarFailureReason.MissingSourceMesh, -1);
                return;
            }
            if (!mesh.isReadable)
            {
                RecordFailure(ref report, PortableRuntimeV2StockCombinedModelsFarFailureReason.SourceMeshUnreadable, -1);
                if (!collectSecondary) return;
            }
            if (mesh.vertexCount <= 0)
            {
                RecordFailure(ref report, PortableRuntimeV2StockCombinedModelsFarFailureReason.InvalidSourceVertexCount, -1);
                if (!collectSecondary) return;
            }
            if (mesh.vertexCount > MaximumProxyVertices)
            {
                RecordFailure(ref report, PortableRuntimeV2StockCombinedModelsFarFailureReason.SourceVertexLimitExceeded, -1);
                if (!collectSecondary) return;
            }
            if (mesh.subMeshCount <= 0)
            {
                RecordFailure(ref report, PortableRuntimeV2StockCombinedModelsFarFailureReason.InvalidSourceSubmeshCount, -1);
                if (!collectSecondary) return;
            }
            if (mesh.subMeshCount > MaximumProxySubmeshes)
            {
                RecordFailure(ref report, PortableRuntimeV2StockCombinedModelsFarFailureReason.SourceSubmeshLimitExceeded, -1);
                if (!collectSecondary) return;
            }
            if (mesh.blendShapeCount != 0)
            {
                RecordFailure(ref report, PortableRuntimeV2StockCombinedModelsFarFailureReason.UnsupportedBlendShapes, -1);
                if (!collectSecondary) return;
            }
            if (!mesh.HasVertexAttribute(VertexAttribute.Position))
            {
                RecordFailure(ref report, PortableRuntimeV2StockCombinedModelsFarFailureReason.MissingPositions, -1);
                if (!collectSecondary) return;
            }
            if (!mesh.HasVertexAttribute(VertexAttribute.Normal))
            {
                RecordFailure(ref report, PortableRuntimeV2StockCombinedModelsFarFailureReason.MissingNormals, -1);
                if (!collectSecondary) return;
            }

            long indexCount = 0;
            for (int submesh = 0; submesh < mesh.subMeshCount; submesh++)
            {
                if (mesh.GetTopology(submesh) != MeshTopology.Triangles)
                {
                    RecordFailure(ref report, PortableRuntimeV2StockCombinedModelsFarFailureReason.UnsupportedTopology, submesh);
                    if (!collectSecondary) return;
                }
                indexCount += mesh.GetIndexCount(submesh);
                if (indexCount > MaximumProxyIndices)
                {
                    RecordFailure(ref report, PortableRuntimeV2StockCombinedModelsFarFailureReason.SourceIndexLimitExceeded, submesh);
                    if (!collectSecondary) return;
                }
            }
            Bounds bounds = mesh.bounds;
            if (indexCount <= 0 || indexCount % 3 != 0)
            {
                RecordFailure(ref report, PortableRuntimeV2StockCombinedModelsFarFailureReason.EmptyOrInvalidTriangles, -1);
                if (!collectSecondary) return;
            }
            if (!IsFinite(bounds.center) || !IsFinite(bounds.extents))
                RecordFailure(ref report, PortableRuntimeV2StockCombinedModelsFarFailureReason.InvalidSourceBounds, -1);
        }

        private static ulong FailureBit(PortableRuntimeV2StockCombinedModelsFarFailureReason reason)
        {
            int bit = (int)reason;
            return bit > 0 && bit < 64 ? 1UL << bit : 0UL;
        }

        private static void RecordFailure(
            ref PortableRuntimeV2StockCombinedModelsFarFailureReport report,
            PortableRuntimeV2StockCombinedModelsFarFailureReason reason,
            int slot)
        {
            if (reason == PortableRuntimeV2StockCombinedModelsFarFailureReason.None)
                return;
            if (slot < 0 || slot >= 63)
                report.FailureSlotMask |= 1UL << 63;
            else
                report.FailureSlotMask |= 1UL << slot;
            if (report.Primary == PortableRuntimeV2StockCombinedModelsFarFailureReason.None)
            {
                report.Primary = reason;
                report.SlotIndex = slot;
            }
            report.ReasonMask |= FailureBit(reason);
        }
        private bool HasExpectedPresentationOwnership()
        {
            if (sourceRenderer == null || sourceFilter == null ||
                sourceRenderer.enabled != expectedSourceEnabled)
                return false;

            if (atlasTarget != null && atlasTarget.IsExteriorSource)
            {
                if (!atlasTarget.OwnsExpectedPresentation(sourceMesh, originalMaterials))
                    return false;
            }
            else
            {
                if (!ReferenceEquals(sourceFilter.sharedMesh, sourceMesh))
                    return false;
                MaterialScratch.Clear();
                sourceRenderer.GetSharedMaterials(MaterialScratch);
                if (!MaterialSequenceEquals(MaterialScratch, originalMaterials))
                    return false;
            }

            return farProxyRenderer == null || farProxyRenderer.enabled == expectedFarEnabled;
        }

        /// <summary>
        /// Repairs only renderer enable-state drift while this tier target
        /// still owns the exact stock renderer, mesh, and materials. This is
        /// needed when a stock tier callback races the experimental page
        /// lease: the target may reassert its selected representation, but it
        /// must not overwrite changed stock assets or another visual owner.
        /// </summary>
        private bool ReassertCurrentPresentationWhenStillOwned()
        {
            if (HasExpectedPresentationOwnership())
                return true;

            if (!HasExpectedSpatialHlodAssetsAndAuthority())
                return false;

            ApplyCurrentTierRepresentation();
            return HasExpectedPresentationOwnership();
        }

        private bool HasExpectedSpatialHlodAssetsAndAuthority()
        {
            if (!hasOwnership || !ownsRendererAuthority || sourceRenderer == null ||
                sourceFilter == null || sourceRenderer != GetComponent<MeshRenderer>() ||
                sourceFilter != GetComponent<MeshFilter>() ||
                sourceRenderer.GetInstanceID() != sourceRendererInstanceId ||
                !PortableRuntimeV2ExteriorRendererAuthorityRegistry.IsOwner(
                    sourceRenderer,
                    rendererAuthorityOwnerId,
                    PortableRuntimeV2ExteriorRendererAuthorityKind.StockTierPresentation))
                return false;

            if (atlasTarget != null && atlasTarget.IsExteriorSource)
            {
                if (!atlasTarget.OwnsExpectedPresentation(sourceMesh, originalMaterials))
                    return false;
            }
            else
            {
                if (!ReferenceEquals(sourceFilter.sharedMesh, sourceMesh))
                    return false;

                MaterialScratch.Clear();
                sourceRenderer.GetSharedMaterials(MaterialScratch);
                if (!MaterialSequenceEquals(MaterialScratch, originalMaterials))
                    return false;
            }

            if (farProxyRenderer != null)
            {
                if (farProxyObject == null || farProxyMesh == null ||
                    farProxyObject.GetComponent<MeshRenderer>() != farProxyRenderer)
                    return false;

                MeshFilter proxyFilter = farProxyObject.GetComponent<MeshFilter>();
                if (proxyFilter == null || !ReferenceEquals(proxyFilter.sharedMesh, farProxyMesh))
                    return false;
            }

            return true;
        }

        internal bool HasExpectedSpatialHlodPresentationOwnership()
        {
            return hasOwnership && HasExpectedPresentationOwnership();
        }

        internal string GetSpatialHlodOwnershipDiagnostic()
        {
            bool rendererMatches = sourceRenderer != null &&
                sourceRenderer.enabled == expectedSourceEnabled;
            bool meshMatches = sourceFilter != null &&
                ReferenceEquals(sourceFilter.sharedMesh, sourceMesh);
            bool proxyMatches = farProxyRenderer == null ||
                farProxyRenderer.enabled == expectedFarEnabled;
            bool materialsMatch = false;

            if (hasOwnership && sourceRenderer != null && originalMaterials != null)
            {
                if (atlasTarget != null && atlasTarget.IsExteriorSource)
                    materialsMatch = atlasTarget.OwnsExpectedPresentation(sourceMesh, originalMaterials);
                else
                {
                    MaterialScratch.Clear();
                    sourceRenderer.GetSharedMaterials(MaterialScratch);
                    materialsMatch = MaterialSequenceEquals(MaterialScratch, originalMaterials);
                }
            }

            return string.Format(
                "owner={0},stock={1}/{2},mesh={3},materials={4},proxy={5}/{6},suppressed={7},tier={8},hlod={9}/{10},authority={11}",
                hasOwnership,
                sourceRenderer != null && sourceRenderer.enabled,
                expectedSourceEnabled,
                meshMatches,
                materialsMatch,
                farProxyRenderer != null && farProxyRenderer.enabled,
                expectedFarEnabled,
                visibilitySuppressed,
                requestedTier,
                spatialHlodOverrideActive,
                spatialHlodPageSelected,
                ownsRendererAuthority);
        }

        private void ApplyStockRepresentation()
        {
            if (farProxyRenderer != null)
                farProxyRenderer.enabled = false;
            expectedFarEnabled = false;
            sourceRenderer.enabled = !visibilitySuppressed;
            expectedSourceEnabled = !visibilitySuppressed;
        }

        private void ApplyFarRepresentation()
        {
            if (farProxyRenderer == null || farProxyMesh == null)
                return;
            farProxyRenderer.enabled = !visibilitySuppressed;
            sourceRenderer.enabled = false;
            expectedFarEnabled = !visibilitySuppressed;
            expectedSourceEnabled = false;
        }

        private void ApplyCurrentTierRepresentation()
        {
            if (spatialHlodOverrideActive)
            {
                ApplySpatialHlodRepresentation();
                return;
            }

            if (requestedTier == PortableRuntimeV2ScreenSpaceTier.Far &&
                farProxyRenderer != null && farProxyMesh != null)
                ApplyFarRepresentation();
            else
                ApplyStockRepresentation();
        }

        private void ApplySpatialHlodRepresentation()
        {
            if (!hasOwnership || sourceRenderer == null)
                return;

            if (spatialHlodPageSelected)
            {
                if (farProxyRenderer != null)
                    farProxyRenderer.enabled = false;
                expectedFarEnabled = false;
                sourceRenderer.enabled = false;
                expectedSourceEnabled = false;
                return;
            }

            ApplyUnderlyingTierRepresentation();
        }

        private void ApplyUnderlyingTierRepresentation()
        {
            if (requestedTier == PortableRuntimeV2ScreenSpaceTier.Far &&
                farProxyRenderer != null && farProxyMesh != null)
                ApplyFarRepresentation();
            else
                ApplyStockRepresentation();
        }

        private static int farFailureReports;
        private static int farFailureLatchReports;

        /* Bounded diagnostic: the device-cache candidate detail was previously
         * discarded, so every rejection looked identical.  Print the first few
         * with the block name, then stop. */
        private void ReportFarBuildFailure(string blockName, string detail)
        {
            farHealthFailed = true;
            PortableRuntimeV2FarHealth.NoteFailure(detail, true);
            if (farFailureReports >= 24)
                return;
            farFailureReports++;
            UnityEngine.Debug.Log(
                "[PRV2 FARFAIL] block=" + (blockName ?? "<none>") +
                " reason=" + (detail ?? "<none>"));
        }

        private void ReportFarLatch(string reason)
        {
            if (farFailureLatchReports >= 8)
                return;
            farFailureLatchReports++;
            UnityEngine.Debug.Log(
                "[PRV2 FARLATCH] block=" + (GetOwningRmbBlockName() ?? "<none>") +
                " reason=" + reason);
        }

        private void EnqueueFarBuild()
        {
            if (pendingFarBuild)
                return; /* Already queued.  This used to count as a denial and
                         * latched the target as unavailable forever. */
            if (pendingFarBuildCount >= PendingFarBuilds.Length)
            {
                farBuildUnavailable = true;
                deniedFarProxyBuilds++;
                PortableRuntimeV2FarAudit.NoteDenied();
                SetFarFailure(PortableRuntimeV2StockCombinedModelsFarFailureReason.QueueCapacityExceeded);
                return;
            }
            PendingFarBuilds[pendingFarBuildCount++] = this;
            pendingFarBuild = true;
            if (!farHealthEntered)
            {
                farHealthEntered = true;
                PortableRuntimeV2FarHealth.NoteEnter();
            }
            PortableRuntimeV2FarAudit.NoteQueue(pendingFarBuildCount,
                                               ++totalFarBuildEnqueues);
        }

        private void CancelPendingFarBuild()
        {
            if (!pendingFarBuild)
                return;
            for (int i = 0; i < pendingFarBuildCount; i++)
            {
                if (!ReferenceEquals(PendingFarBuilds[i], this))
                    continue;
                for (int j = i + 1; j < pendingFarBuildCount; j++)
                    PendingFarBuilds[j - 1] = PendingFarBuilds[j];
                pendingFarBuildCount--;
                PendingFarBuilds[pendingFarBuildCount] = null;
                pendingFarBuild = false;
                PortableRuntimeV2FarAudit.NoteQueue(pendingFarBuildCount,
                                                   totalFarBuildEnqueues);
                break;
            }
            pendingFarBuild = false;
        }

        private void TryBuildFarProxy()
        {
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_FPS_BOTTLENECK_DIAGNOSTICS
            DiagnosticFarCacheKind = 0;
#endif

#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_FPS_BOTTLENECK_DIAGNOSTICS
            using (PortableRuntimeV2FpsBottleneckDiagnostics.Enter(PortableRuntimeV2FpsStage.ProxyBuild))
            {
#endif

            if (!PortableRuntimeV2DeviceOptimizationSettings.RmbFarLodEnabled)
            {
                ApplyStockRepresentation();
                farBuildUnavailable = true;
                return;
            }

#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_RUNTIME_COOKER_POC || PORTABLE_RUNTIME_V2_DEVICE_GENERATED_RESOURCES
            Mesh deviceCachedCandidate;
            long cacheStarted = System.Diagnostics.Stopwatch.GetTimestamp();
            string candidateDetail = null;
            bool cacheCreated =
                PortableRuntimeV2RuntimeCookerPoc.TryCreateDeviceCacheFarCandidate(
                    this, out deviceCachedCandidate, out candidateDetail);
            double cacheMs =
                (System.Diagnostics.Stopwatch.GetTimestamp() - cacheStarted) *
                1000.0 / System.Diagnostics.Stopwatch.Frequency;
            if (!cacheCreated || deviceCachedCandidate == null)
            {
                if (deviceCachedCandidate != null)
                    DestroyOwnedObject(deviceCachedCandidate);
                ReportFarBuildFailure(GetOwningRmbBlockName(), candidateDetail);
                SetFarFailure(PortableRuntimeV2StockCombinedModelsFarFailureReason.DeviceCacheUnavailable);
                farBuildUnavailable = true;
                ApplyStockRepresentation();
                return;
            }

            long deviceCacheEstimate = EstimateProxyBytes(deviceCachedCandidate);
            bool sharedFarCandidate = PortableRuntimeV2RuntimeCookerPoc.IsSharedFarMesh(deviceCachedCandidate);
            if (deviceCacheEstimate <= 0 || !TryReserveFarProxy(deviceCacheEstimate))
            {
                if (!sharedFarCandidate)
                    DestroyOwnedObject(deviceCachedCandidate);
                SetFarFailure(PortableRuntimeV2StockCombinedModelsFarFailureReason.ProxyBudgetExceeded);
                farBuildUnavailable = true;
                deniedFarProxyBuilds++;
                PortableRuntimeV2FarAudit.NoteDenied();
                ApplyStockRepresentation();
                return;
            }

            hasFarReservation = true;
            farReservationBytes = deviceCacheEstimate;
            Material deviceFarMaterial = GetSharedFarMaterial();
            if (deviceFarMaterial == null)
            {
                if (!sharedFarCandidate)
                    DestroyOwnedObject(deviceCachedCandidate);
                ReleaseFarReservation();
                SetFarFailure(PortableRuntimeV2StockCombinedModelsFarFailureReason.MissingFarShader);
                farBuildUnavailable = true;
                failedFarProxyBuilds++;
                ApplyStockRepresentation();
                return;
            }

            int candidateVertices = deviceCachedCandidate.vertexCount;
            long proxyStarted = System.Diagnostics.Stopwatch.GetTimestamp();
            bool proxyCreated = TryCreateFarProxyObject(
                deviceCachedCandidate, deviceFarMaterial, !sharedFarCandidate);
            if (FarTrace)
            {
                double proxyMs =
                    (System.Diagnostics.Stopwatch.GetTimestamp() - proxyStarted) *
                    1000.0 / System.Diagnostics.Stopwatch.Frequency;

                farTraceCount++;
                UnityEngine.Debug.Log(
                    "[PRV2 FARTRACE] target=" +
                    (transform.root != null ? transform.root.name : name) +
                    " cacheMs=" + cacheMs.ToString("F1",
                        System.Globalization.CultureInfo.InvariantCulture) +
                    " proxyMs=" + proxyMs.ToString("F1",
                        System.Globalization.CultureInfo.InvariantCulture) +
                    " verts=" + candidateVertices.ToString(
                        System.Globalization.CultureInfo.InvariantCulture) +
                    " pending=" + pendingFarBuildCount.ToString(
                        System.Globalization.CultureInfo.InvariantCulture));
            }
            if (proxyCreated)
            {
                farProxyUsesDeviceCache = true;
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_FPS_BOTTLENECK_DIAGNOSTICS
                PortableRuntimeV2FpsBottleneckDiagnostics.Count(PortableRuntimeV2FpsEvent.ProxyInstalled);
#endif
                successfulFarProxyBuilds++;
            }
            else
            {
                failedFarProxyBuilds++;
                ApplyStockRepresentation();
            }
            return;
#else
            SetFarFailure(PortableRuntimeV2StockCombinedModelsFarFailureReason.DeviceCacheUnavailable);
            farBuildUnavailable = true;
            ApplyStockRepresentation();
            return;
#endif

        
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_FPS_BOTTLENECK_DIAGNOSTICS
            }
#endif
}

        private void TryBuildOfflineFarPartialLodProxy(
            PortableRuntimeV2ExteriorFarPartialLodCatalog.Entry entry)
        {
            Mesh lodMesh = entry == null ? null : entry.FarLodMesh;
            long estimate = EstimateProxyBytes(lodMesh);
            if (estimate <= 0 || !TryReserveFarProxy(estimate))
            {
                SetFarFailure(PortableRuntimeV2StockCombinedModelsFarFailureReason.ProxyBudgetExceeded);
                farBuildUnavailable = true;
                deniedFarProxyBuilds++;
                PortableRuntimeV2FarAudit.NoteDenied();
                return;
            }
            hasFarReservation = true;
            farReservationBytes = estimate;

            Material farMaterial = GetSharedFarMaterial();
            if (farMaterial == null)
            {
                ReleaseFarReservation();
                SetFarFailure(PortableRuntimeV2StockCombinedModelsFarFailureReason.MissingFarShader);
                farBuildUnavailable = true;
                failedFarProxyBuilds++;
                return;
            }

            if (!TryCreateFarProxyObject(lodMesh, farMaterial, false))
            {
                failedFarProxyBuilds++;
                return;
            }

            SuccessfulOfflineFarPartialLodSelections++;
        }

        private bool TryBuildOfflineFarLodProxy()
        {
            if (sourceMesh == null || daggerfallMesh == null || sourceRenderer == null)
                return false;

            if (!offlineFarLodCatalogResolved)
            {
                offlineFarLodCatalog = Resources.Load<PortableRuntimeV2ExteriorFarLodCatalog>(
                    PortableRuntimeV2ExteriorFarLodCatalog.ResourcesPath);
                offlineFarLodCatalogResolved = true;
            }
            if (offlineFarLodCatalog == null)
                return false;

            string blockName = GetOwningRmbBlockName();
            if (string.IsNullOrEmpty(blockName))
                return false;
            DFBlock block;
            if (!RMBLayout.GetBlockData(blockName, out block) || block.Name != blockName)
                return false;

            int[] textureKeys = daggerfallMesh.GetDefaultTextures();
            PortableRuntimeV2ExteriorFarLodCatalog.Entry entry;
            string fallbackReason;
            if (!offlineFarLodCatalog.TryResolve(
                blockName,
                block.Index,
                block.Position,
                daggerfallMesh,
                sourceMesh,
                MaterialScratch,
                textureKeys,
                QualitySettings.activeColorSpace,
                out entry,
                out fallbackReason))
                return false;

            long estimate = EstimateProxyBytes(entry.FarLodMesh);
            if (estimate <= 0 || !TryReserveFarProxy(estimate))
            {
                SetFarFailure(PortableRuntimeV2StockCombinedModelsFarFailureReason.ProxyBudgetExceeded);
                deniedFarProxyBuilds++;
                PortableRuntimeV2FarAudit.NoteDenied();
                return false;
            }
            hasFarReservation = true;
            farReservationBytes = estimate;

            Material farMaterial = GetSharedFarMaterial();
            if (farMaterial == null)
            {
                ReleaseFarReservation();
                SetFarFailure(PortableRuntimeV2StockCombinedModelsFarFailureReason.MissingFarShader);
                failedFarProxyBuilds++;
                return false;
            }

            if (!TryCreateFarProxyObject(entry.FarLodMesh, farMaterial, false))
            {
                failedFarProxyBuilds++;
                return false;
            }

            SuccessfulOfflineFarLodSelections++;
            return true;
        }

        private string GetOwningRmbBlockName()
        {
            const string prefix = "DaggerfallBlock [";
            Transform current = transform;
            while (current != null)
            {
                string objectName = current.name;
                if (objectName.StartsWith(prefix, StringComparison.Ordinal) &&
                    objectName.EndsWith("]", StringComparison.Ordinal) &&
                    objectName.Length > prefix.Length + 1)
                    return objectName.Substring(prefix.Length, objectName.Length - prefix.Length - 1);
                current = current.parent;
            }
            return null;
        }

        private bool TryCreateFarProxyObject(Mesh proxyMesh, Material farMaterial, bool ownsMesh)
        {
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_FPS_BOTTLENECK_DIAGNOSTICS
            using (PortableRuntimeV2FpsBottleneckDiagnostics.Enter(PortableRuntimeV2FpsStage.ProxyInstall))
            {
#endif

            if (proxyMesh == null || farMaterial == null)
            {
                if (ownsMesh && proxyMesh != null)
                    DestroyOwnedObject(proxyMesh);
                ReleaseFarReservation();
                SetFarFailure(PortableRuntimeV2StockCombinedModelsFarFailureReason.ProxyObjectCreationFailed);
                farBuildUnavailable = true;
                return false;
            }

            GameObject proxyObject = null;
            try
            {
                proxyObject = new GameObject("PortableRuntimeV2 FAR CombinedModels");
                proxyObject.transform.SetParent(transform, false);
                proxyObject.transform.localPosition = Vector3.zero;
                proxyObject.transform.localRotation = Quaternion.identity;
                proxyObject.transform.localScale = Vector3.one;
                proxyObject.layer = gameObject.layer;
                MeshFilter proxyFilter = proxyObject.AddComponent<MeshFilter>();
                MeshRenderer proxyRenderer = proxyObject.AddComponent<MeshRenderer>();
                proxyRenderer.enabled = false;
                proxyRenderer.sharedMaterial = farMaterial;
                proxyRenderer.receiveShadows = false;
                proxyRenderer.shadowCastingMode = ShadowCastingMode.Off;
                proxyRenderer.lightProbeUsage = sourceRenderer.lightProbeUsage;
                proxyFilter.sharedMesh = proxyMesh;

                farProxyObject = proxyObject;
                farProxyRenderer = proxyRenderer;
                farProxyMesh = proxyMesh;
                farProxyMeshOwned = ownsMesh;
                farProxyUsesOfflineLod = !ownsMesh;
                farProxyUsesDeviceCache = false;
                farBuildUnavailable = false;
                expectedFarEnabled = false;
                liveFarProxyCount++;
                farProxyCounted = true;
                farHealthFailed = false;
                farSourceTriangles = CountMeshTriangles(
                    sourceFilter != null ? sourceFilter.sharedMesh : null);
                farProxyTriangles = CountMeshTriangles(proxyMesh);
                PortableRuntimeV2FarHealth.NoteReady();
                PortableRuntimeV2FarAudit.NoteProxied(proxyMesh.vertexCount,
                                                      farSourceTriangles, farProxyTriangles);
                return true;
            }
            catch (Exception)
            {
                if (proxyObject != null)
                {
                    MeshFilter proxyFilter = proxyObject.GetComponent<MeshFilter>();
                    if (proxyFilter != null && ReferenceEquals(proxyFilter.sharedMesh, proxyMesh))
                        proxyFilter.sharedMesh = null;
                    DestroyOwnedObject(proxyObject);
                }
                if (ownsMesh)
                    DestroyOwnedObject(proxyMesh);
                ReleaseFarReservation();
                SetFarFailure(PortableRuntimeV2StockCombinedModelsFarFailureReason.ProxyObjectCreationFailed);
                farBuildUnavailable = true;
                return false;
            }
        
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_FPS_BOTTLENECK_DIAGNOSTICS
            }
#endif
}

        private bool TryGetSubmeshAverageTextureColors(
            int[] textureKeys,
            Color32[] colors,
            out PortableRuntimeV2StockCombinedModelsFarFailureReason failure)
        {
            failure = PortableRuntimeV2StockCombinedModelsFarFailureReason.None;
            int count = MaterialScratch.Count;
            if (textureKeys == null || textureKeys.Length != count || colors == null ||
                colors.Length != count)
            {
                failure = PortableRuntimeV2StockCombinedModelsFarFailureReason.TextureKeyCountMismatch;
                return false;
            }

            DaggerfallUnity dfUnity = DaggerfallUnity.Instance;
            if (dfUnity == null || string.IsNullOrWhiteSpace(dfUnity.Arena2Path))
            {
                failure = PortableRuntimeV2StockCombinedModelsFarFailureReason.TextureColorLookupFailed;
                return false;
            }

            int[] archives = new int[count];
            int[] records = new int[count];
            int[] distinctArchives = new int[count];
            int distinctArchiveCount = 0;
            for (int i = 0; i < count; i++)
            {
                int archive, record, frame;
                MaterialReader.ReverseTextureKey(textureKeys[i], out archive, out record, out frame);
                archive = ClimateSwaps.ApplyClimate(
                    archive, record, daggerfallMesh.Climate, daggerfallMesh.Season);
                archives[i] = archive;
                records[i] = record;

                bool alreadyListed = false;
                for (int archiveIndex = 0; archiveIndex < distinctArchiveCount; archiveIndex++)
                    alreadyListed |= distinctArchives[archiveIndex] == archive;
                if (alreadyListed)
                    continue;
                if (distinctArchiveCount >= MaximumProxyTextureArchivesPerBuild)
                {
                    failure = PortableRuntimeV2StockCombinedModelsFarFailureReason.TextureArchiveLimitExceeded;
                    return false;
                }
                distinctArchives[distinctArchiveCount++] = archive;
            }

            for (int archiveIndex = 0; archiveIndex < distinctArchiveCount; archiveIndex++)
            {
                int archive = distinctArchives[archiveIndex];
                bool needsArchiveLoad = false;
                for (int i = 0; i < count; i++)
                {
                    if (archives[i] != archive)
                        continue;
                    long key = MakeTextureColorKey(archive, records[i]);
                    if (AverageColorCache.TryGetValue(key, out colors[i]))
                        continue;
                    needsArchiveLoad = true;
                }
                if (!needsArchiveLoad)
                    continue;
                if (AverageColorCache.Count >= MaximumCachedTextureColors)
                {
                    failure = PortableRuntimeV2StockCombinedModelsFarFailureReason.TextureColorCacheLimitExceeded;
                    return false;
                }

                TextureFile textureFile = new TextureFile();
                bool loaded = false;
                try
                {
                    string texturePath = Path.Combine(
                        dfUnity.Arena2Path,
                        TextureFile.IndexToFileName(archive));
                    loaded = textureFile.Load(texturePath, FileUsage.UseMemory, true);
                    if (!loaded)
                    {
                        failure = PortableRuntimeV2StockCombinedModelsFarFailureReason.TextureColorLookupFailed;
                        return false;
                    }

                    for (int i = 0; i < count; i++)
                    {
                        if (archives[i] != archive)
                            continue;
                        if (!TryGetAverageTextureColor(
                            textureFile, archive, records[i], out colors[i]))
                        {
                            failure = AverageColorCache.Count >= MaximumCachedTextureColors
                                ? PortableRuntimeV2StockCombinedModelsFarFailureReason.TextureColorCacheLimitExceeded
                                : PortableRuntimeV2StockCombinedModelsFarFailureReason.TextureColorLookupFailed;
                            return false;
                        }
                    }
                }
                catch (Exception)
                {
                    failure = PortableRuntimeV2StockCombinedModelsFarFailureReason.TextureColorLookupFailed;
                    return false;
                }
                finally
                {
                    if (textureFile.managedFile != null)
                        textureFile.managedFile.Close();
                }
            }

            return true;
        }

        private void SetFarFailure(
            PortableRuntimeV2StockCombinedModelsFarFailureReason reason,
            int slot = -1)
        {
            lastFarFailure = new PortableRuntimeV2StockCombinedModelsFarFailureReport
            {
                Primary = reason,
                ReasonMask = FailureBit(reason),
                SlotIndex = slot,
            };
            if (reason == PortableRuntimeV2StockCombinedModelsFarFailureReason.DeviceCacheUnavailable)
            {
                farBuildUnavailableCacheRevision = farDeviceCacheRevision;
                farBuildUnavailableSince = Time.realtimeSinceStartup;
            }
            PortableRuntimeV2FarAudit.NoteUnavailable();
            ReportFarLatch(reason.ToString());
            if (reason != PortableRuntimeV2StockCombinedModelsFarFailureReason.DeviceCacheUnavailable)
            {
                farHealthFailed = true;
                PortableRuntimeV2FarHealth.NoteFailure(reason.ToString(), false);
            }
        }

        private static bool TryGetAverageTextureColor(
            TextureFile textureFile,
            int archive,
            int record,
            out Color32 color)
        {
            long key = MakeTextureColorKey(archive, record);
            if (AverageColorCache.TryGetValue(key, out color))
                return true;
            color = new Color32(255, 255, 255, 255);
            if (textureFile == null || AverageColorCache.Count >= MaximumCachedTextureColors ||
                record < 0 || record >= textureFile.RecordCount ||
                textureFile.GetFrameCount(record) != 1)
                return false;

            DFSize size = textureFile.GetSize(record);
            if (size.Width <= 0 || size.Height <= 0 ||
                size.Width > MaximumSampleDimension || size.Height > MaximumSampleDimension)
                return false;

            DFBitmap bitmap = textureFile.GetDFBitmap(record, 0);
            if (bitmap == null || bitmap.Data == null || bitmap.Palette == null ||
                bitmap.Width != size.Width || bitmap.Height != size.Height)
                return false;

            byte[] palette = bitmap.Palette.PaletteBuffer;
            int paletteStart = bitmap.Palette.HeaderLength;
            PortableRuntimeV2ExteriorFarProxyColor.AverageAccumulator average =
                new PortableRuntimeV2ExteriorFarProxyColor.AverageAccumulator(
                    QualitySettings.activeColorSpace);
            int samples = 0;
            int sampleWidth = Mathf.Min(ColorSampleAxis, bitmap.Width);
            int sampleHeight = Mathf.Min(ColorSampleAxis, bitmap.Height);
            for (int yIndex = 0; yIndex < sampleHeight; yIndex++)
            {
                int y = Mathf.Min(bitmap.Height - 1,
                    ((2 * yIndex + 1) * bitmap.Height) / (2 * sampleHeight));
                for (int xIndex = 0; xIndex < sampleWidth; xIndex++)
                {
                    int x = Mathf.Min(bitmap.Width - 1,
                        ((2 * xIndex + 1) * bitmap.Width) / (2 * sampleWidth));
                    int sourceIndex = y * bitmap.Width + x;
                    if (sourceIndex < 0 || sourceIndex >= bitmap.Data.Length)
                        return false;
                    int paletteOffset = paletteStart + bitmap.Data[sourceIndex] * 3;
                    if (paletteOffset < paletteStart || paletteOffset + 2 >= palette.Length)
                        return false;
                    average.Add(
                        palette[paletteOffset],
                        palette[paletteOffset + 1],
                        palette[paletteOffset + 2]);
                    samples++;
                }
            }
            if (samples == 0)
                return false;

            if (!average.TryGetAverage(out color))
                return false;
            AverageColorCache.Add(key, color);
            return true;
        }

        private static long MakeTextureColorKey(int archive, int record)
        {
            return ((long)archive << 32) | (uint)record;
        }

        private static long EstimateProxyBytes(Mesh mesh)
        {
            if (mesh == null)
                return 0;
            long indices = 0;
            for (int i = 0; i < mesh.subMeshCount; i++)
                indices += mesh.GetIndexCount(i);
            return (long)mesh.vertexCount * 28L + indices *
                (mesh.indexFormat == IndexFormat.UInt32 ? 4L : 2L);
        }

        private static bool TryReserveFarProxy(long bytes)
        {
            if (bytes <= 0 || liveFarProxyCount >= MaximumFarProxyObjects ||
                reservedFarProxyBytes + bytes > MaximumFarProxyBytes)
                return false;
            reservedFarProxyBytes += bytes;
            return true;
        }

        private static void ReleaseFarReservation(long bytes)
        {
            reservedFarProxyBytes = Math.Max(0L, reservedFarProxyBytes - bytes);
        }

        private void ReleaseFarReservation()
        {
            if (!hasFarReservation)
                return;
            ReleaseFarReservation(farReservationBytes);
            hasFarReservation = false;
            farReservationBytes = 0;
        }

        private static Material GetSharedFarMaterial()
        {
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_FPS_BOTTLENECK_DIAGNOSTICS
            using (PortableRuntimeV2FpsBottleneckDiagnostics.Enter(PortableRuntimeV2FpsStage.Material))
            {
#endif

            if (sharedFarMaterial != null)
                return sharedFarMaterial;
            Shader shader = Shader.Find(FarShaderName);
            if (shader == null || !shader.isSupported)
                return null;
            sharedFarMaterial = new Material(shader);
            sharedFarMaterial.name = "PortableRuntimeV2 Shared FAR Exterior Proxy";
            sharedFarMaterial.hideFlags = HideFlags.DontSave;
            sharedFarMaterial.SetColor("_Color", Color.white);
            return sharedFarMaterial;
        
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_FPS_BOTTLENECK_DIAGNOSTICS
            }
#endif
}

        private static int CountMeshTriangles(Mesh mesh)
        {
            if (mesh == null)
                return 0;
            long total = 0;
            for (int i = 0; i < mesh.subMeshCount; i++)
                total += mesh.GetIndexCount(i) / 3L;
            return total > int.MaxValue ? int.MaxValue : (int)total;
        }

        private void ReleaseFarProxy()
        {
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_FPS_BOTTLENECK_DIAGNOSTICS
            using (PortableRuntimeV2FpsBottleneckDiagnostics.Enter(PortableRuntimeV2FpsStage.ProxyRelease))
            {
#endif

            CancelPendingFarBuild();
            Mesh ownedMesh = farProxyMesh;
            int ownedVertices = ownedMesh != null ? ownedMesh.vertexCount : 0;
            if (farProxyObject != null)
            {
                MeshFilter proxyFilter = farProxyObject.GetComponent<MeshFilter>();
                if (proxyFilter != null && ReferenceEquals(proxyFilter.sharedMesh, ownedMesh))
                    proxyFilter.sharedMesh = null;
            }
            if (farProxyMeshOwned && ownedMesh != null)
                DestroyOwnedObject(ownedMesh);
            if (farProxyObject != null)
                DestroyOwnedObject(farProxyObject);
            farProxyObject = null;
            farProxyRenderer = null;
            farProxyMesh = null;
            farProxyMeshOwned = false;
            farProxyUsesOfflineLod = false;
            farProxyUsesDeviceCache = false;
            if (farProxyCounted && liveFarProxyCount > 0)
                liveFarProxyCount--;
            if (farProxyCounted)
                PortableRuntimeV2FarAudit.NoteReleased(ownedVertices, farSourceTriangles, farProxyTriangles);
            if (farHealthEntered)
            {
                farHealthEntered = false;
                PortableRuntimeV2FarHealth.NoteLeave(farProxyCounted, farHealthFailed);
                farHealthFailed = false;
            }
            farProxyCounted = false;
            ReleaseFarReservation();

            ReleaseSharedCachesIfIdle();
        
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_FPS_BOTTLENECK_DIAGNOSTICS
            }
#endif
}

        private static bool HasOutstandingProxyReservations()
        {
            // Proxy builds are serialized on the Unity main thread. A queued
            // build is the only possible future owner while no proxy is live.
            return pendingFarBuildCount != 0;
        }

        /// <summary>
        /// Drops cached per-material validation facts. Each entry holds a direct
        /// Material reference, so the cache pins the materials (and their
        /// textures) of a location after that location has been retired.  This
        /// runs from the covered world-scope drain and from the memory governor
        /// under pressure; an ordinary idle proxy release keeps the facts so a
        /// look-away/look-back cycle does not revalidate every material.
        /// </summary>
        public static void DropCachedMaterialFacts()
        {
            MaterialFactsCache.Clear();
            AverageColorCache.Clear();
        }

        private static void ReleaseSharedCachesIfIdle()
        {
            if (liveFarProxyCount != 0 || HasOutstandingProxyReservations())
                return;
            if (sharedFarMaterial != null)
                DestroyOwnedObject(sharedFarMaterial);
            sharedFarMaterial = null;
            // P187-137: do not clear the per-material facts or the average
            // colour cache here.  They are bounded (1024/256) and are released
            // by the world scope on a covered location change and by the
            // memory governor under pressure; clearing on every idle made a
            // look-away/look-back cycle rebuild every material fact and sample
            // every texture colour again.
        }

        private static void DestroyOwnedObject(UnityEngine.Object value)
        {
            if (value == null)
                return;
            if (Application.isPlaying)
                UnityEngine.Object.Destroy(value);
            else
                UnityEngine.Object.DestroyImmediate(value);
        }
        private void ClearCapturedState()
        {
            ReleaseRendererAuthorityClaim();
            originalMaterials = null;
            sourceMesh = null;
            hasOwnership = false;
            visibilitySuppressed = false;
            spatialHlodOverrideActive = false;
            spatialHlodPageSelected = false;
            expectedSourceEnabled = false;
            expectedFarEnabled = false;
            requestedTier = PortableRuntimeV2ScreenSpaceTier.Near;
            farBuildUnavailable = false;
        }

        private void ClearUnownedSourceReferences()
        {
            sourceRenderer = null;
            sourceFilter = null;
            daggerfallMesh = null;
            originalMaterials = null;
            sourceMesh = null;
            ownsRendererAuthority = false;
            rendererAuthorityOwnerId = 0;
            sourceRendererInstanceId = 0;
        }
        private void ReleaseRendererAuthorityClaim()
        {
            if (ownsRendererAuthority)
            {
                PortableRuntimeV2ExteriorRendererAuthorityRegistry.ReleaseVisualAuthority(
                    sourceRendererInstanceId,
                    rendererAuthorityOwnerId,
                    PortableRuntimeV2ExteriorRendererAuthorityKind.StockTierPresentation);
            }
            ownsRendererAuthority = false;
            rendererAuthorityOwnerId = 0;
            sourceRendererInstanceId = 0;
        }

        private static bool MaterialSequenceEquals(List<Material> left, Material[] right)
        {
            if (right == null || left.Count != right.Length)
                return false;
            for (int i = 0; i < left.Count; i++)
            {
                if (!ReferenceEquals(left[i], right[i]))
                    return false;
            }
            return true;
        }

        private static bool IsFinite(Bounds bounds)
        {
            return IsFinite(bounds.center) && IsFinite(bounds.extents);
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
    /// Editor qualification may temporarily install cloned RK materials on
    /// disposable PreviewScene stock CombinedModels. This gate has no normal
    /// Editor UI or PlayerPrefs state and is internal to the qualification
    /// harness assembly.
    /// </summary>
    public static class PortableRuntimeV2StockCombinedModelsTierEditorQualification
    {
        public static bool IsEnabled { get; internal set; }
    }
}
