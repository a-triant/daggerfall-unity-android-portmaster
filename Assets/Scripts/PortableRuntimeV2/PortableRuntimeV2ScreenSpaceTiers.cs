using System;
using System.Collections.Generic;
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    /// <summary>
    /// Reversible visual-detail states for static presentation targets. Far is
    /// deliberately a valid, visible representation; there is no Disabled tier.
    /// </summary>
    public enum PortableRuntimeV2ScreenSpaceTier : byte
    {
        Near = 0,
        Mid = 1,
        Far = 2,
    }

    /// <summary>
    /// Central, validated thresholds and work limits for low-frequency screen
    /// space tier evaluation. Area thresholds are fractions of the camera view.
    /// </summary>
    public struct PortableRuntimeV2ScreenSpaceTierSettings
    {
        public const int MaximumRegistryCapacity = 512;
        public const int MaximumEvaluationsPerTick = 64;

        public readonly int RegistryCapacity;
        public readonly int EvaluationBudgetPerTick;
        public readonly int FastPriorityBudgetPerTick;
        public readonly float EvaluationIntervalSeconds;
        public readonly float NearEnterAreaFraction;
        public readonly float NearExitAreaFraction;
        public readonly float MidEnterAreaFraction;
        public readonly float MidExitAreaFraction;
        public readonly float NearDistanceMeters;
        public readonly float NearDistanceHysteresisMeters;
        public readonly float FarDistanceMeters;
        public readonly float FarDistanceHysteresisMeters;
        public readonly float FastApproachGrowthFractionPerSecond;
        public readonly float UrgentCameraMoveMeters;

        public PortableRuntimeV2ScreenSpaceTierSettings(
            int registryCapacity,
            int evaluationBudgetPerTick,
            int fastPriorityBudgetPerTick,
            float evaluationIntervalSeconds,
            float nearEnterAreaFraction,
            float nearExitAreaFraction,
            float midEnterAreaFraction,
            float midExitAreaFraction,
            float fastApproachGrowthFractionPerSecond,
            float urgentCameraMoveMeters)
            : this(
                registryCapacity,
                evaluationBudgetPerTick,
                fastPriorityBudgetPerTick,
                evaluationIntervalSeconds,
                nearEnterAreaFraction,
                nearExitAreaFraction,
                midEnterAreaFraction,
                midExitAreaFraction,
                fastApproachGrowthFractionPerSecond,
                urgentCameraMoveMeters,
                50f,
                5f,
                200f,
                10f)
        {
        }

        public PortableRuntimeV2ScreenSpaceTierSettings(
            int registryCapacity,
            int evaluationBudgetPerTick,
            int fastPriorityBudgetPerTick,
            float evaluationIntervalSeconds,
            float nearEnterAreaFraction,
            float nearExitAreaFraction,
            float midEnterAreaFraction,
            float midExitAreaFraction,
            float fastApproachGrowthFractionPerSecond,
            float urgentCameraMoveMeters,
            float nearDistanceMeters,
            float nearDistanceHysteresisMeters,
            float farDistanceMeters,
            float farDistanceHysteresisMeters)
        {
            if (registryCapacity < 1 || registryCapacity > MaximumRegistryCapacity)
                throw new ArgumentOutOfRangeException("registryCapacity");
            if (evaluationBudgetPerTick < 1 ||
                evaluationBudgetPerTick > MaximumEvaluationsPerTick ||
                evaluationBudgetPerTick > registryCapacity)
                throw new ArgumentOutOfRangeException("evaluationBudgetPerTick");
            if (fastPriorityBudgetPerTick < 0 ||
                fastPriorityBudgetPerTick >= evaluationBudgetPerTick)
                throw new ArgumentOutOfRangeException("fastPriorityBudgetPerTick");
            if (!IsFinite(evaluationIntervalSeconds) || evaluationIntervalSeconds <= 0f)
                throw new ArgumentOutOfRangeException("evaluationIntervalSeconds");
            if (!IsFinite(nearEnterAreaFraction) || nearEnterAreaFraction > 1f ||
                nearEnterAreaFraction <= nearExitAreaFraction ||
                !IsFinite(nearExitAreaFraction) || nearExitAreaFraction < midEnterAreaFraction ||
                nearExitAreaFraction < 0f ||
                !IsFinite(midEnterAreaFraction) || midEnterAreaFraction > 1f ||
                midEnterAreaFraction <= midExitAreaFraction ||
                !IsFinite(midExitAreaFraction) || midExitAreaFraction < 0f)
                throw new ArgumentOutOfRangeException("nearEnterAreaFraction",
                    "Tier thresholds must satisfy 1 >= near-enter > near-exit >= mid-enter > mid-exit >= 0.");
            if (!IsFinite(fastApproachGrowthFractionPerSecond) ||
                fastApproachGrowthFractionPerSecond <= 0f)
                throw new ArgumentOutOfRangeException("fastApproachGrowthFractionPerSecond");
            if (!IsFinite(urgentCameraMoveMeters) || urgentCameraMoveMeters <= 0f)
                throw new ArgumentOutOfRangeException("urgentCameraMoveMeters");
            if (!IsFinite(nearDistanceMeters) || nearDistanceMeters < 0f ||
                !IsFinite(nearDistanceHysteresisMeters) || nearDistanceHysteresisMeters < 0f ||
                nearDistanceHysteresisMeters > nearDistanceMeters ||
                !IsFinite(farDistanceMeters) || farDistanceMeters <= nearDistanceMeters ||
                !IsFinite(farDistanceHysteresisMeters) || farDistanceHysteresisMeters < 0f ||
                nearDistanceMeters + nearDistanceHysteresisMeters >=
                    farDistanceMeters - farDistanceHysteresisMeters)
                throw new ArgumentOutOfRangeException("nearDistanceMeters",
                    "Distance bands must satisfy 0 <= near-enter <= near-exit < far-exit <= far-enter.");

            RegistryCapacity = registryCapacity;
            EvaluationBudgetPerTick = evaluationBudgetPerTick;
            FastPriorityBudgetPerTick = fastPriorityBudgetPerTick;
            EvaluationIntervalSeconds = evaluationIntervalSeconds;
            NearEnterAreaFraction = nearEnterAreaFraction;
            NearExitAreaFraction = nearExitAreaFraction;
            MidEnterAreaFraction = midEnterAreaFraction;
            MidExitAreaFraction = midExitAreaFraction;
            NearDistanceMeters = nearDistanceMeters;
            NearDistanceHysteresisMeters = nearDistanceHysteresisMeters;
            FarDistanceMeters = farDistanceMeters;
            FarDistanceHysteresisMeters = farDistanceHysteresisMeters;
            FastApproachGrowthFractionPerSecond = fastApproachGrowthFractionPerSecond;
            UrgentCameraMoveMeters = urgentCameraMoveMeters;
        }

        public static PortableRuntimeV2ScreenSpaceTierSettings Default
        {
            get
            {
                return new PortableRuntimeV2ScreenSpaceTierSettings(
                    512, 64, 48, 0.10f,
                    0.14f, 0.10f, 0.025f, 0.018f, 0.10f, 4f,
                    50f, 5f, 200f, 10f);
            }
        }

        /// <summary>
        /// Owner-selected FAR boundary with the validated default limits. The
        /// 10 m hysteresis band stays attached to the chosen boundary: a
        /// non-Far target enters Far at boundary+10 m and a Far target leaves
        /// it only below boundary-10 m, so walking the edge cannot make the
        /// proxy flicker.
        /// </summary>
        public static PortableRuntimeV2ScreenSpaceTierSettings ForCurrentPreferences()
        {
            return CreateForFarDistanceMeters(
                PortableRuntimeV2DeviceOptimizationSettings.FarStartDistanceMeters);
        }

        public static PortableRuntimeV2ScreenSpaceTierSettings CreateForFarDistanceMeters(
            float farDistanceMeters)
        {
            PortableRuntimeV2ScreenSpaceTierSettings defaults = Default;
            if (!IsFinite(farDistanceMeters))
                farDistanceMeters = defaults.FarDistanceMeters;
            return new PortableRuntimeV2ScreenSpaceTierSettings(
                defaults.RegistryCapacity,
                defaults.EvaluationBudgetPerTick,
                defaults.FastPriorityBudgetPerTick,
                defaults.EvaluationIntervalSeconds,
                defaults.NearEnterAreaFraction,
                defaults.NearExitAreaFraction,
                defaults.MidEnterAreaFraction,
                defaults.MidExitAreaFraction,
                defaults.FastApproachGrowthFractionPerSecond,
                defaults.UrgentCameraMoveMeters,
                defaults.NearDistanceMeters,
                defaults.NearDistanceHysteresisMeters,
                farDistanceMeters,
                defaults.FarDistanceHysteresisMeters);
        }

        public bool IsValid
        {
            get
            {
                return RegistryCapacity >= 1 && RegistryCapacity <= MaximumRegistryCapacity &&
                    EvaluationBudgetPerTick >= 1 &&
                    EvaluationBudgetPerTick <= MaximumEvaluationsPerTick &&
                    EvaluationBudgetPerTick <= RegistryCapacity &&
                    FastPriorityBudgetPerTick >= 0 &&
                    FastPriorityBudgetPerTick < EvaluationBudgetPerTick &&
                    IsFinite(EvaluationIntervalSeconds) && EvaluationIntervalSeconds > 0f &&
                    IsFinite(NearEnterAreaFraction) && NearEnterAreaFraction <= 1f &&
                    IsFinite(NearExitAreaFraction) && NearExitAreaFraction >= 0f &&
                    IsFinite(MidEnterAreaFraction) && MidEnterAreaFraction <= 1f &&
                    IsFinite(MidExitAreaFraction) && MidExitAreaFraction >= 0f &&
                    NearEnterAreaFraction > NearExitAreaFraction &&
                    NearExitAreaFraction >= MidEnterAreaFraction &&
                    MidEnterAreaFraction > MidExitAreaFraction &&
                    IsFinite(NearDistanceMeters) && NearDistanceMeters >= 0f &&
                    IsFinite(NearDistanceHysteresisMeters) &&
                    NearDistanceHysteresisMeters >= 0f &&
                    NearDistanceHysteresisMeters <= NearDistanceMeters &&
                    IsFinite(FarDistanceMeters) && FarDistanceMeters > NearDistanceMeters &&
                    IsFinite(FarDistanceHysteresisMeters) && FarDistanceHysteresisMeters >= 0f &&
                    NearDistanceMeters + NearDistanceHysteresisMeters <
                        FarDistanceMeters - FarDistanceHysteresisMeters &&
                    IsFinite(FastApproachGrowthFractionPerSecond) &&
                    FastApproachGrowthFractionPerSecond > 0f &&
                    IsFinite(UrgentCameraMoveMeters) && UrgentCameraMoveMeters > 0f;
            }
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }
    }

    /// <summary>
    /// Adapter for a static visual target. Bounds are captured exactly once at
    /// registration. Implementations must change only visual detail for Near,
    /// Mid, and Far; they must not disable the target or its gameplay objects.
    /// A false TryBeginTierOwnership result must leave no ownership behind.
    /// TryRestoreTierOwnership must be idempotent and must refuse to overwrite
    /// presentation changed by a different owner; false retains the obligation
    /// so the manager can retry restoration.
    /// </summary>
    public interface IPortableRuntimeV2ScreenSpaceTierTarget
    {
        bool IsAlive { get; }
        bool TryBeginTierOwnership(out Bounds staticWorldBounds);
        bool TryApplyTier(PortableRuntimeV2ScreenSpaceTier tier);
        bool TryRestoreTierOwnership();
    }

    /// <summary>
    /// Safe shared-material adapter for a static MeshRenderer. It never changes
    /// Renderer.enabled. It captures stock shared materials once, validates
    /// material ownership before every tier change, and restores the captured
    /// material sequence only while its own last sequence is still installed.
    /// </summary>
    public sealed class PortableRuntimeV2ScreenSpaceRendererMaterialTarget :
        IPortableRuntimeV2ScreenSpaceTierTarget
    {
        public const int MaximumMaterialSlots = 8;

        private readonly MeshRenderer renderer;
        private readonly Material[] nearMaterials;
        private readonly Material[] midMaterials;
        private readonly Material[] farMaterials;
        private readonly List<Material> materialScratch = new List<Material>(MaximumMaterialSlots);
        private Material[] originalMaterials;
        private Material[] expectedMaterials;
        private bool originalEnabled;
        private bool hasOwnership;

        public PortableRuntimeV2ScreenSpaceRendererMaterialTarget(
            MeshRenderer renderer,
            Material[] nearMaterials,
            Material[] midMaterials,
            Material[] farMaterials)
        {
            if (renderer == null)
                throw new ArgumentNullException("renderer");
            if (nearMaterials == null || midMaterials == null || farMaterials == null)
                throw new ArgumentNullException("tierMaterials");
            if (nearMaterials.Length == 0 || nearMaterials.Length > MaximumMaterialSlots ||
                nearMaterials.Length != midMaterials.Length ||
                nearMaterials.Length != farMaterials.Length)
                throw new ArgumentException("Each tier must provide the same bounded material-slot count.");
            for (int i = 0; i < nearMaterials.Length; i++)
            {
                if (nearMaterials[i] == null || midMaterials[i] == null || farMaterials[i] == null)
                    throw new ArgumentException("Every tier material slot must be assigned.");
            }

            this.renderer = renderer;
            this.nearMaterials = (Material[])nearMaterials.Clone();
            this.midMaterials = (Material[])midMaterials.Clone();
            this.farMaterials = (Material[])farMaterials.Clone();
        }

        public bool IsAlive
        {
            get { return renderer != null; }
        }

        public bool TryBeginTierOwnership(out Bounds staticWorldBounds)
        {
            staticWorldBounds = default(Bounds);
            if (renderer == null || hasOwnership)
                return false;

            materialScratch.Clear();
            renderer.GetSharedMaterials(materialScratch);
            if (materialScratch.Count > MaximumMaterialSlots ||
                materialScratch.Count != nearMaterials.Length)
                return false;

            originalMaterials = new Material[materialScratch.Count];
            for (int i = 0; i < materialScratch.Count; i++)
                originalMaterials[i] = materialScratch[i];
            expectedMaterials = originalMaterials;
            originalEnabled = renderer.enabled;
            staticWorldBounds = renderer.bounds;
            hasOwnership = true;
            return true;
        }

        public bool TryApplyTier(PortableRuntimeV2ScreenSpaceTier tier)
        {
            if (renderer == null || !hasOwnership || renderer.enabled != originalEnabled)
                return false;

            Material[] desired;
            switch (tier)
            {
                case PortableRuntimeV2ScreenSpaceTier.Near:
                    desired = nearMaterials;
                    break;
                case PortableRuntimeV2ScreenSpaceTier.Mid:
                    desired = midMaterials;
                    break;
                case PortableRuntimeV2ScreenSpaceTier.Far:
                    desired = farMaterials;
                    break;
                default:
                    return false;
            }

            if (!CurrentMaterialsMatchExpected())
                return false;
            if (!MaterialSequenceEquals(expectedMaterials, desired))
                renderer.sharedMaterials = desired;
            expectedMaterials = desired;
            return true;
        }

        public bool TryRestoreTierOwnership()
        {
            if (!hasOwnership)
                return true;
            if (renderer == null)
            {
                ClearOwnership();
                return true;
            }
            if (renderer.enabled != originalEnabled)
                return false;
            if (!CurrentMaterialsMatchExpected())
                return false;

            if (!MaterialSequenceEquals(expectedMaterials, originalMaterials))
                renderer.sharedMaterials = originalMaterials;
            // The adapter never writes enabled; a changed state was rejected
            // above rather than silently overwritten.
            ClearOwnership();
            return true;
        }

        private bool CurrentMaterialsMatchExpected()
        {
            materialScratch.Clear();
            renderer.GetSharedMaterials(materialScratch);
            return MaterialSequenceEquals(materialScratch, expectedMaterials);
        }

        private static bool MaterialSequenceEquals(Material[] left, Material[] right)
        {
            if (left == null || right == null || left.Length != right.Length)
                return false;
            for (int i = 0; i < left.Length; i++)
            {
                if (!ReferenceEquals(left[i], right[i]))
                    return false;
            }
            return true;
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

        private void ClearOwnership()
        {
            originalMaterials = null;
            expectedMaterials = null;
            hasOwnership = false;
        }
    }

    /// <summary>
    /// Allocation-free AABB projection metric. The returned fraction is the
    /// clipped projected rectangle area in camera-view coordinates. Bounds
    /// crossing the near plane conservatively occupy the full view; bounds
    /// wholly behind the camera or outside near/far depth return zero.
    /// </summary>
    public static class PortableRuntimeV2ScreenSpaceBoundsMetric
    {
        private const float MinimumClipW = 0.000001f;

        public static bool TryCalculateVisibleAreaFraction(
            Camera camera,
            Bounds worldBounds,
            out float visibleAreaFraction)
        {
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_FPS_BOTTLENECK_DIAGNOSTICS
            using (PortableRuntimeV2FpsBottleneckDiagnostics.Enter(PortableRuntimeV2FpsStage.Projection))
            {
#endif

            visibleAreaFraction = 0f;
            if (camera == null || !IsFinite(worldBounds.center) || !IsFinite(worldBounds.extents))
                return false;

            float near = camera.nearClipPlane;
            float far = camera.farClipPlane;
            if (!IsFinite(near) || !IsFinite(far) || near <= 0f || far <= near)
                return false;

            Matrix4x4 view = camera.worldToCameraMatrix;
            Matrix4x4 projection = camera.projectionMatrix;
            float minDepth = float.PositiveInfinity;
            float maxDepth = float.NegativeInfinity;
            float minX = float.PositiveInfinity;
            float maxX = float.NegativeInfinity;
            float minY = float.PositiveInfinity;
            float maxY = float.NegativeInfinity;
            bool hasUnprojectableFrontCorner = false;
            Vector3 center = worldBounds.center;
            Vector3 extents = worldBounds.extents;

            for (int corner = 0; corner < 8; corner++)
            {
                Vector4 world = new Vector4(
                    center.x + ((corner & 1) == 0 ? -extents.x : extents.x),
                    center.y + ((corner & 2) == 0 ? -extents.y : extents.y),
                    center.z + ((corner & 4) == 0 ? -extents.z : extents.z),
                    1f);
                Vector4 eye = view * world;
                float depth = -eye.z;
                if (!IsFinite(depth))
                    return false;
                if (depth < minDepth) minDepth = depth;
                if (depth > maxDepth) maxDepth = depth;

                Vector4 clip = projection * eye;
                if (!IsFinite(clip.x) || !IsFinite(clip.y) || !IsFinite(clip.w))
                    return false;
                if (clip.w <= MinimumClipW)
                {
                    if (depth >= near)
                        hasUnprojectableFrontCorner = true;
                    continue;
                }

                float ndcX = clip.x / clip.w;
                float ndcY = clip.y / clip.w;
                if (!IsFinite(ndcX) || !IsFinite(ndcY))
                    return false;
                if (ndcX < minX) minX = ndcX;
                if (ndcX > maxX) maxX = ndcX;
                if (ndcY < minY) minY = ndcY;
                if (ndcY > maxY) maxY = ndcY;
            }

            if (maxDepth <= 0f || maxDepth < near || minDepth > far)
            {
                visibleAreaFraction = 0f;
                return true;
            }
            if (minDepth <= 0f || minDepth < near)
            {
                // A near-plane/camera crossing can project to arbitrarily
                // large coordinates. Promote conservatively instead.
                visibleAreaFraction = 1f;
                return true;
            }

            if (hasUnprojectableFrontCorner)
            {
                visibleAreaFraction = 1f;
                return true;
            }

            if (float.IsPositiveInfinity(minX) || float.IsNegativeInfinity(maxX) ||
                float.IsPositiveInfinity(minY) || float.IsNegativeInfinity(maxY))
            {
                visibleAreaFraction = 1f;
                return true;
            }

            float clippedMinX = Clamp01FromNdc(minX);
            float clippedMaxX = Clamp01FromNdc(maxX);
            float clippedMinY = Clamp01FromNdc(minY);
            float clippedMaxY = Clamp01FromNdc(maxY);
            float width = Mathf.Max(0f, clippedMaxX - clippedMinX) * 0.5f;
            float height = Mathf.Max(0f, clippedMaxY - clippedMinY) * 0.5f;
            visibleAreaFraction = Mathf.Clamp01(width * height);
            return true;
        
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_FPS_BOTTLENECK_DIAGNOSTICS
            }
#endif
}

        public static bool TryCalculateVisiblePixelArea(
            Camera camera,
            Bounds worldBounds,
            out float visiblePixelArea)
        {
            visiblePixelArea = 0f;
            float fraction;
            if (!TryCalculateVisibleAreaFraction(camera, worldBounds, out fraction))
                return false;
            if (camera == null)
                return false;

            Rect pixelRect = camera.pixelRect;
            if (!IsFinite(pixelRect.width) || !IsFinite(pixelRect.height) ||
                pixelRect.width < 0f || pixelRect.height < 0f)
                return false;
            visiblePixelArea = fraction * pixelRect.width * pixelRect.height;
            return IsFinite(visiblePixelArea);
        }

        private static float Clamp01FromNdc(float value)
        {
            return Mathf.Clamp(value, -1f, 1f);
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

    public struct PortableRuntimeV2ScreenSpaceTierStatus
    {
        public bool IsDisposed;
        public int RegisteredTargetCount;
        public int NearTargetCount;
        public int MidTargetCount;
        public int FarTargetCount;
        public int FaultedTargetCount;
        public int PendingFastPriorityCount;
        public int TotalEvaluations;
        public int FastPriorityEvaluations;
        public int FailedTierChanges;
        public string LastError;
    }

    /// <summary>
    /// Fixed-capacity, rotating, low-frequency evaluator for static visual
    /// targets. It caches AABBs at registration, applies upgrades immediately
    /// when sampled, and reserves bounded follow-up work for rapidly growing
    /// screen coverage. It never changes target enabled state.
    /// </summary>
    public sealed class PortableRuntimeV2ScreenSpaceTierManager : IDisposable
    {
        private const float UrgentCameraTurnDegrees = 7.5f;

        private struct Slot
        {
            public IPortableRuntimeV2ScreenSpaceTierTarget Target;
            public Bounds CachedBounds;
            public PortableRuntimeV2ScreenSpaceTier Tier;
            public float LastAreaFraction;
            public float LastSampleTime;
            public int RegistrationGeneration;
            public int LastEvaluationSequence;
            public bool HasSample;
            public bool HasFastPriorityQueued;
            public bool Faulted;
            public bool ForceTierReapplication;
        }

        private struct FastPriorityReference
        {
            public int SlotIndex;
            public int RegistrationGeneration;
        }

        private PortableRuntimeV2ScreenSpaceTierSettings settings;
        private readonly Slot[] slots;
        private readonly FastPriorityReference[] fastPriorityQueue;
        private int targetCount;
        private int rotatingCursor;
        private int detailBlockBudget;
        private float detailDistanceMeters = float.PositiveInfinity;
        private bool detailDistanceValid;
        private float[] detailDistanceScratch;
        private int fastPriorityHead;
        private int fastPriorityCount;
        private int nextRegistrationGeneration = 1;
        private float lastEvaluationTime;
        private bool hasEvaluationTime;
        private Vector3 lastUrgentCameraPosition;
        private bool hasUrgentCameraPosition;
        private Quaternion lastUrgentCameraRotation;
        private bool hasUrgentCameraRotation;
        private bool forceUrgentEvaluation;
        private readonly int[] nearestPrioritySlots;
        private readonly float[] nearestPriorityDistances;
        private bool disposed;
        private int totalEvaluations;
        private int fastPriorityEvaluations;
        private int failedTierChanges;
        private int evaluationSequence;
        private string lastError;

        public PortableRuntimeV2ScreenSpaceTierManager(
            PortableRuntimeV2ScreenSpaceTierSettings settings)
        {
            if (!settings.IsValid)
                throw new ArgumentException("Screen-space tier settings are invalid.", "settings");
            this.settings = settings;
            slots = new Slot[settings.RegistryCapacity];
            fastPriorityQueue = new FastPriorityReference[settings.RegistryCapacity];
            nearestPrioritySlots = new int[settings.FastPriorityBudgetPerTick];
            nearestPriorityDistances = new float[settings.FastPriorityBudgetPerTick];
        }

#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_FPS_BOTTLENECK_DIAGNOSTICS
        public int DiagnosticRevision { get; private set; }
        public bool DiagnosticAllSampled
        {
            get
            {
                if (disposed || targetCount == 0 || fastPriorityCount != 0) return false;
                for (int i = 0; i < targetCount; i++)
                    if (slots[i].Faulted || !slots[i].HasSample || slots[i].ForceTierReapplication) return false;
                return true;
            }
        }
#endif
        public bool IsDisposed { get { return disposed; } }
        public int RegisteredTargetCount { get { return targetCount; } }
        public int TotalEvaluations { get { return totalEvaluations; } }

        /// <summary>
        /// Applies a floating-origin translation to all cached static bounds.
        /// This is called only by the stock FloatingOrigin event, never from a
        /// per-frame world scan. The next evaluation also receives urgent
        /// camera-move priority.
        /// </summary>
        public void ApplyWorldOffset(Vector3 worldOffset)
        {
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_FPS_BOTTLENECK_DIAGNOSTICS
            DiagnosticRevision++;
#endif

            if (disposed || !IsFinite(worldOffset))
                return;
            for (int i = 0; i < targetCount; i++)
            {
                Bounds bounds = slots[i].CachedBounds;
                bounds.center += worldOffset;
                Slot slot = slots[i];
                slot.CachedBounds = bounds;
                slot.HasSample = false;
                slot.HasFastPriorityQueued = false;
                slots[i] = slot;
            }
            ClearFastPriorityQueue();
            forceUrgentEvaluation = true;
            hasUrgentCameraPosition = false;
            hasUrgentCameraRotation = false;
        }

        /// <summary>
        /// Chooses how many of the nearest RMB blocks keep full stock detail.
        /// A count is stable: the set changes only when the player moves, not
        /// when the camera turns, so rotating never rebuilds a proxy.
        /// </summary>
        public void UpdateDetailBlockBudget(int blocks)
        {
            if (disposed)
                return;
            if (blocks < 0)
                blocks = 0;
            if (blocks == detailBlockBudget)
                return;
            detailBlockBudget = blocks;
            detailDistanceValid = false;
            detailDistanceMeters = float.PositiveInfinity;
            for (int i = 0; i < targetCount; i++)
            {
                Slot slot = slots[i];
                slot.HasSample = false;
                slot.HasFastPriorityQueued = false;
                slots[i] = slot;
            }
            ClearFastPriorityQueue();
            forceUrgentEvaluation = true;
            RequestCurrentTierReapplication();
        }

        /// <summary>
        /// Distance of the budget-th nearest registered block, with a 10 %
        /// hysteresis band so walking the boundary cannot flap the whole ring.
        /// </summary>
        private void UpdateDetailDistance(Camera camera)
        {
            int budget = detailBlockBudget;
            if (budget <= 0 || camera == null)
                return;
            if (detailDistanceScratch == null || detailDistanceScratch.Length < budget)
                detailDistanceScratch = new float[budget];
            Vector3 position = camera.transform.position;
            int filled = 0;
            for (int i = 0; i < targetCount; i++)
            {
                Slot slot = slots[i];
                if (slot.Faulted || slot.Target == null || !slot.Target.IsAlive)
                    continue;
                float distanceSquared = BoundsDistanceSquared(slot.CachedBounds, position);
                if (distanceSquared < 0f || !IsFinite(distanceSquared))
                    continue;
                float distance = Mathf.Sqrt(distanceSquared);
                if (filled < budget)
                {
                    int at = filled++;
                    while (at > 0 && detailDistanceScratch[at - 1] > distance)
                    {
                        detailDistanceScratch[at] = detailDistanceScratch[at - 1];
                        at--;
                    }
                    detailDistanceScratch[at] = distance;
                }
                else if (distance < detailDistanceScratch[budget - 1])
                {
                    int at = budget - 1;
                    while (at > 0 && detailDistanceScratch[at - 1] > distance)
                    {
                        detailDistanceScratch[at] = detailDistanceScratch[at - 1];
                        at--;
                    }
                    detailDistanceScratch[at] = distance;
                }
            }

            float candidate = filled < budget
                ? float.PositiveInfinity
                : detailDistanceScratch[budget - 1];
            bool candidateInfinite = float.IsPositiveInfinity(candidate);
            bool currentInfinite = float.IsPositiveInfinity(detailDistanceMeters);
            if (!detailDistanceValid || candidateInfinite != currentInfinite ||
                (!candidateInfinite &&
                 (candidate > detailDistanceMeters * 1.10f + 2f ||
                  candidate < detailDistanceMeters * 0.90f - 2f)))
            {
                detailDistanceMeters = candidate;
                detailDistanceValid = true;
            }
        }

        /// <summary>
        /// Applies a new FAR boundary in place. Replacing the whole owner (the
        /// old refresh path) restored every target to the stock mesh and then
        /// rebuilt each proxy at one per 0.2 s, which stalled a city for
        /// minutes after a slider change. Existing tiers stay; the next
        /// bounded evaluation reclassifies against the new boundary.
        /// </summary>
        public void UpdateFarDistanceMeters(float meters)
        {
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_FPS_BOTTLENECK_DIAGNOSTICS
            DiagnosticRevision++;
#endif
            if (disposed)
                return;
            PortableRuntimeV2ScreenSpaceTierSettings updated =
                PortableRuntimeV2ScreenSpaceTierSettings.CreateForFarDistanceMeters(meters);
            if (!updated.IsValid)
                return;
            settings = updated;
            for (int i = 0; i < targetCount; i++)
            {
                Slot slot = slots[i];
                slot.HasSample = false;
                slot.HasFastPriorityQueued = false;
                slots[i] = slot;
            }
            ClearFastPriorityQueue();
            forceUrgentEvaluation = true;
            /* Re-apply every Far target once so blocks that already sit in the
             * Far tier but never got a proxy (load-time denial or failure) get
             * another enqueue.  Without this, only a tier change retries. */
            RequestCurrentTierReapplication();
        }

        /// <summary>
        /// Reapplies each registered target's currently selected tier through
        /// the existing bounded evaluator. Used after a rendering preference
        /// or generated-cache update, when the screen-space tier itself may not
        /// have changed.
        /// </summary>
        public void RequestCurrentTierReapplication()
        {
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_FPS_BOTTLENECK_DIAGNOSTICS
            DiagnosticRevision++;
#endif

            if (disposed)
                return;

            for (int i = 0; i < targetCount; i++)
            {
                Slot slot = slots[i];
                if (slot.Faulted || slot.Target == null || !slot.Target.IsAlive)
                    continue;

                slot.ForceTierReapplication = true;
                slots[i] = slot;
                EnqueueFastPriority(i);
            }

            hasEvaluationTime = false;
            forceUrgentEvaluation = true;
        }

        public bool Register(
            IPortableRuntimeV2ScreenSpaceTierTarget target,
            out string error)
        {
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_FPS_BOTTLENECK_DIAGNOSTICS
            DiagnosticRevision++;
#endif

            error = null;
            if (disposed)
                return Fail("Tier manager has been disposed.", out error);
            if (target == null || !target.IsAlive)
                return Fail("Target is missing or no longer alive.", out error);
            if (FindTarget(target) >= 0)
                return Fail("The exact target instance is already registered.", out error);
            if (targetCount >= slots.Length)
                return Fail("Screen-space tier registry capacity is full.", out error);

            Bounds cachedBounds;
            if (!target.TryBeginTierOwnership(out cachedBounds))
                return Fail("Target refused tier ownership capture.", out error);
            if (!IsFinite(cachedBounds.center) || !IsFinite(cachedBounds.extents))
            {
                if (!target.TryRestoreTierOwnership())
                    AddFaultedTarget(target, cachedBounds);
                return Fail("Target bounds are invalid; capture was rolled back where possible.", out error);
            }
            if (!target.TryApplyTier(PortableRuntimeV2ScreenSpaceTier.Near))
            {
                if (!target.TryRestoreTierOwnership())
                    AddFaultedTarget(target, cachedBounds);
                return Fail("Initial Near tier could not be applied; capture was rolled back where possible.", out error);
            }

            slots[targetCount++] = new Slot
            {
                Target = target,
                CachedBounds = cachedBounds,
                Tier = PortableRuntimeV2ScreenSpaceTier.Near,
                RegistrationGeneration = AllocateRegistrationGeneration(),
            };
            return true;
        }

        public bool Unregister(
            IPortableRuntimeV2ScreenSpaceTierTarget target,
            out string error)
        {
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_FPS_BOTTLENECK_DIAGNOSTICS
            DiagnosticRevision++;
#endif

            error = null;
            int index = FindTarget(target);
            if (index < 0)
                return Fail("The exact target instance is not registered.", out error);

            Slot slot = slots[index];
            if (slot.Target.IsAlive && !slot.Target.TryRestoreTierOwnership())
            {
                slot.Faulted = true;
                slots[index] = slot;
                lastError = "Target presentation changed outside tier ownership; restoration was refused.";
                return Fail(lastError, out error);
            }

            RemoveAt(index);
            return true;
        }

        /// <summary>
        /// Samples no more frequently than the configured cadence and performs
        /// at most the configured number of bounds evaluations. One regular
        /// rotating slot is reserved when work remains so priority items cannot
        /// starve the rest of the registry.
        /// </summary>
        public int Evaluate(Camera camera, float unscaledTimeSeconds)
        {
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_FPS_BOTTLENECK_DIAGNOSTICS
            using (PortableRuntimeV2FpsBottleneckDiagnostics.Enter(PortableRuntimeV2FpsStage.Evaluation))
            {
#endif

            if (disposed || targetCount == 0 || camera == null ||
                !IsFinite(unscaledTimeSeconds))
                return 0;

            if (hasEvaluationTime && unscaledTimeSeconds >= lastEvaluationTime &&
                unscaledTimeSeconds - lastEvaluationTime < settings.EvaluationIntervalSeconds)
                return 0;

            lastEvaluationTime = unscaledTimeSeconds;
            hasEvaluationTime = true;
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_FPS_BOTTLENECK_DIAGNOSTICS
            PortableRuntimeV2FpsBottleneckDiagnostics.Count(PortableRuntimeV2FpsEvent.EvaluationTicks);
#endif
            evaluationSequence++;
            if (evaluationSequence <= 0)
                evaluationSequence = 1;
            UpdateUrgentCameraPriority(camera);
            if (detailBlockBudget > 0)
                UpdateDetailDistance(camera);
            int evaluated = 0;
            int priorityProcessed = 0;
            int maximumPriority = Mathf.Min(
                settings.FastPriorityBudgetPerTick,
                Mathf.Max(0, settings.EvaluationBudgetPerTick - 1));
            // A fast-growth sample can enqueue a one-shot recheck while its
            // current priority item is being evaluated. Preserve that recheck
            // for the next cadence instead of consuming it again in this tick.
            int priorityItemsAtSampleStart = fastPriorityCount;
            while (evaluated < settings.EvaluationBudgetPerTick &&
                priorityProcessed < maximumPriority &&
                priorityProcessed < priorityItemsAtSampleStart)
            {
                int slotIndex;
                if (!TryTakeFastPriority(out slotIndex))
                    break;
                priorityProcessed++;
                if (slotIndex < 0 || slotIndex >= targetCount)
                    continue;
                Slot slot = slots[slotIndex];
                if (slot.Faulted || slot.Target == null || !slot.Target.IsAlive)
                    continue;
                EvaluateSlot(slotIndex, camera, unscaledTimeSeconds, true);
                evaluated++;
            }

            int scans = 0;
            int maximumScans = targetCount;
            while (evaluated < settings.EvaluationBudgetPerTick && scans < maximumScans)
            {
                if (rotatingCursor >= targetCount)
                    rotatingCursor = 0;
                int slotIndex = rotatingCursor;
                rotatingCursor = (rotatingCursor + 1) % targetCount;
                scans++;

                Slot slot = slots[slotIndex];
                if (slot.Faulted || slot.HasFastPriorityQueued ||
                    slot.LastEvaluationSequence == evaluationSequence ||
                    slot.Target == null || !slot.Target.IsAlive)
                    continue;

                EvaluateSlot(slotIndex, camera, unscaledTimeSeconds, false);
                evaluated++;
            }

            if (PortableRuntimeV2FarAudit.Enabled)
            {
                int near = 0, mid = 0, far = 0;
                int nearVisible = 0, midVisible = 0, farVisible = 0;
                for (int i = 0; i < targetCount; i++)
                {
                    float visibleAreaFraction;
                    bool visible = PortableRuntimeV2ScreenSpaceBoundsMetric
                        .TryCalculateVisibleAreaFraction(camera, slots[i].CachedBounds, out visibleAreaFraction)
                        && visibleAreaFraction > 0f;
                    switch (slots[i].Tier)
                    {
                        case PortableRuntimeV2ScreenSpaceTier.Near:
                            near++;
                            if (visible) nearVisible++;
                            break;
                        case PortableRuntimeV2ScreenSpaceTier.Mid:
                            mid++;
                            if (visible) midVisible++;
                            break;
                        default:
                            far++;
                            if (visible) farVisible++;
                            break;
                    }
                }
                PortableRuntimeV2FarAudit.NoteTiers(
                    near, mid, far, nearVisible, midVisible, farVisible);
            }
            return evaluated;
        
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_FPS_BOTTLENECK_DIAGNOSTICS
            }
#endif
}

        /// <summary>
        /// Restores every owned target. Failed restorations remain registered
        /// and faulted so callers can resolve an ownership conflict and retry.
        /// </summary>
        public bool ClearAndRestore(out string error)
        {
            error = null;
            ClearFastPriorityQueue();
            int write = 0;
            bool complete = true;
            for (int read = 0; read < targetCount; read++)
            {
                Slot slot = slots[read];
                bool restored = slot.Target == null || !slot.Target.IsAlive ||
                    slot.Target.TryRestoreTierOwnership();
                if (restored)
                    continue;

                complete = false;
                slot.Faulted = true;
                slots[write++] = slot;
            }
            for (int i = write; i < targetCount; i++)
                slots[i] = default(Slot);
            targetCount = write;
            rotatingCursor = targetCount == 0 ? 0 : rotatingCursor % targetCount;

            if (complete)
            {
                lastError = null;
                error = null;
                return true;
            }

            lastError = "One or more targets refused restoration because their presentation changed outside tier ownership.";
            error = lastError;
            return false;
        }

        public PortableRuntimeV2ScreenSpaceTierStatus GetStatus()
        {
            PortableRuntimeV2ScreenSpaceTierStatus status = new PortableRuntimeV2ScreenSpaceTierStatus
            {
                IsDisposed = disposed,
                RegisteredTargetCount = targetCount,
                PendingFastPriorityCount = fastPriorityCount,
                TotalEvaluations = totalEvaluations,
                FastPriorityEvaluations = fastPriorityEvaluations,
                FailedTierChanges = failedTierChanges,
                LastError = lastError,
            };
            for (int i = 0; i < targetCount; i++)
            {
                if (slots[i].Faulted)
                    status.FaultedTargetCount++;
                switch (slots[i].Tier)
                {
                    case PortableRuntimeV2ScreenSpaceTier.Near: status.NearTargetCount++; break;
                    case PortableRuntimeV2ScreenSpaceTier.Mid: status.MidTargetCount++; break;
                    case PortableRuntimeV2ScreenSpaceTier.Far: status.FarTargetCount++; break;
                }
            }
            return status;
        }

        public void Dispose()
        {
            if (disposed)
                return;
            string error;
            if (!TryDispose(out error))
                throw new InvalidOperationException("Screen-space tier manager could not safely dispose: " + error);
        }

        public bool TryDispose(out string error)
        {
            if (disposed)
            {
                error = null;
                return true;
            }
            if (!ClearAndRestore(out error))
                return false;
            disposed = true;
            return true;
        }

        private void EvaluateSlot(
            int slotIndex,
            Camera camera,
            float now,
            bool fastPriority)
        {
            Slot slot = slots[slotIndex];
            slot.LastEvaluationSequence = evaluationSequence;
            slots[slotIndex] = slot;
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_FPS_BOTTLENECK_DIAGNOSTICS
            PortableRuntimeV2FpsBottleneckDiagnostics.Count(PortableRuntimeV2FpsEvent.TargetEvaluations);
#endif
            totalEvaluations++;
            if (fastPriority)
                fastPriorityEvaluations++;
            float area;
            bool hasArea = PortableRuntimeV2ScreenSpaceBoundsMetric.TryCalculateVisibleAreaFraction(
                camera, slot.CachedBounds, out area);
            PortableRuntimeV2ScreenSpaceTier nextTier = slot.Tier;
            /* Off-screen blocks are classified by distance alone.  Their
             * projected area is zero behind the camera and would flap them
             * between tiers on every camera turn; distance is stable, so an
             * off-screen block beyond the FAR boundary is proxied ahead of
             * time and a turn never has to build a mesh on screen. */
            bool visible = hasArea && area > 0f;
            {
                float distanceSquared = BoundsDistanceSquared(slot.CachedBounds, camera.transform.position);
                float distanceMeters = distanceSquared >= 0f && IsFinite(distanceSquared)
                    ? Mathf.Sqrt(distanceSquared)
                    : float.NaN;
                nextTier = detailBlockBudget > 0 && detailDistanceValid
                    ? (IsFinite(distanceMeters) && distanceMeters <= detailDistanceMeters
                        ? PortableRuntimeV2ScreenSpaceTier.Near
                        : PortableRuntimeV2ScreenSpaceTier.Far)
                    : Classify(visible ? area : 0f, distanceMeters, slot.Tier, settings);
            }
            PortableRuntimeV2ScreenSpaceTier previousTier = slot.Tier;
            if (nextTier != slot.Tier || slot.ForceTierReapplication)
            {
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_FPS_BOTTLENECK_DIAGNOSTICS
                bool applied;
                using (PortableRuntimeV2FpsBottleneckDiagnostics.Enter(PortableRuntimeV2FpsStage.Switch))
                applied = slot.Target.TryApplyTier(nextTier);
                PortableRuntimeV2FpsBottleneckDiagnostics.NoteTierApplication(applied && nextTier != slot.Tier, slot.ForceTierReapplication);
                if (!applied)
#else
                if (!slot.Target.TryApplyTier(nextTier))
#endif
                {
                    slot.Faulted = true;
                    failedTierChanges++;
                    lastError = "A target rejected a tier change; further evaluation stopped for that registration.";
                    slots[slotIndex] = slot;
                    return;
                }
                slot.Tier = nextTier;
                slot.ForceTierReapplication = false;
            }

            if (!visible)
            {
                slots[slotIndex] = slot;
                return;
            }

            bool fastGrowth = false;
            if (slot.HasSample && now > slot.LastSampleTime)
            {
                float growthPerSecond = (area - slot.LastAreaFraction) /
                    (now - slot.LastSampleTime);
                fastGrowth = growthPerSecond >= settings.FastApproachGrowthFractionPerSecond;
            }

            slot.LastAreaFraction = area;
            slot.LastSampleTime = now;
            slot.HasSample = true;
            slots[slotIndex] = slot;

            // A qualifying growth sample already applies any crossed tier
            // immediately, then schedules one bounded early recheck.
            if (fastGrowth && (int)nextTier <= (int)previousTier)
                EnqueueFastPriority(slotIndex);
        }

        private void UpdateUrgentCameraPriority(Camera camera)
        {
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_FPS_BOTTLENECK_DIAGNOSTICS
            using (PortableRuntimeV2FpsBottleneckDiagnostics.Enter(PortableRuntimeV2FpsStage.Scheduler))
            {
#endif

            Vector3 cameraPosition = camera.transform.position;
            Quaternion cameraRotation = camera.transform.rotation;
            float movementSqr = settings.UrgentCameraMoveMeters *
                settings.UrgentCameraMoveMeters;
            bool urgentMove = forceUrgentEvaluation || !hasUrgentCameraPosition ||
                (cameraPosition - lastUrgentCameraPosition).sqrMagnitude >= movementSqr;
            bool urgentTurn = !hasUrgentCameraRotation ||
                Quaternion.Angle(cameraRotation, lastUrgentCameraRotation) >= UrgentCameraTurnDegrees;
            lastUrgentCameraPosition = cameraPosition;
            hasUrgentCameraPosition = true;
            if (urgentMove || urgentTurn)
            {
                lastUrgentCameraRotation = cameraRotation;
                hasUrgentCameraRotation = true;
            }
            forceUrgentEvaluation = false;
            if ((!urgentMove && !urgentTurn) ||
                settings.FastPriorityBudgetPerTick == 0 || targetCount == 0)
                return;

            // Translation or a meaningful turn can make a nearby page fill
            // the viewport before the rotating sweep reaches it. Rank only
            // the fixed-capacity registry by distance to its cached AABB, then
            // send a bounded nearest set through the normal projected-area
            // classifier. Distance chooses scheduling priority; it never
            // decides the target tier.
            ClearFastPriorityQueue();
            int selected = 0;
            int maximum = Mathf.Min(settings.FastPriorityBudgetPerTick, targetCount);
            for (int slotIndex = 0; slotIndex < targetCount; slotIndex++)
            {
                Slot slot = slots[slotIndex];
                if (slot.Faulted || slot.Target == null || !slot.Target.IsAlive)
                    continue;

                float distance = BoundsDistanceSquared(slot.CachedBounds, cameraPosition);
                if (selected == maximum && distance >= nearestPriorityDistances[maximum - 1])
                    continue;
                if (selected < maximum)
                    selected++;

                int insertion = selected - 1;
                while (insertion > 0 && distance < nearestPriorityDistances[insertion - 1])
                {
                    nearestPriorityDistances[insertion] = nearestPriorityDistances[insertion - 1];
                    nearestPrioritySlots[insertion] = nearestPrioritySlots[insertion - 1];
                    insertion--;
                }
                nearestPriorityDistances[insertion] = distance;
                nearestPrioritySlots[insertion] = slotIndex;
            }

            for (int i = 0; i < selected; i++)
                EnqueueFastPriority(nearestPrioritySlots[i]);
        
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_FPS_BOTTLENECK_DIAGNOSTICS
            }
#endif
}

        private static float BoundsDistanceSquared(Bounds bounds, Vector3 point)
        {
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_FPS_BOTTLENECK_DIAGNOSTICS
            using (PortableRuntimeV2FpsBottleneckDiagnostics.Enter(PortableRuntimeV2FpsStage.Distance))
            {
#endif

            Vector3 min = bounds.min;
            Vector3 max = bounds.max;
            float dx = point.x < min.x ? min.x - point.x : point.x > max.x ? point.x - max.x : 0f;
            float dy = point.y < min.y ? min.y - point.y : point.y > max.y ? point.y - max.y : 0f;
            float dz = point.z < min.z ? min.z - point.z : point.z > max.z ? point.z - max.z : 0f;
            return dx * dx + dy * dy + dz * dz;
        
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_FPS_BOTTLENECK_DIAGNOSTICS
            }
#endif
}

        public static PortableRuntimeV2ScreenSpaceTier Classify(
            float visibleAreaFraction,
            PortableRuntimeV2ScreenSpaceTier currentTier,
            PortableRuntimeV2ScreenSpaceTierSettings settings)
        {
            float area = Mathf.Clamp01(visibleAreaFraction);
            if (currentTier == PortableRuntimeV2ScreenSpaceTier.Near)
            {
                if (area >= settings.NearExitAreaFraction)
                    return PortableRuntimeV2ScreenSpaceTier.Near;
                return area < settings.MidExitAreaFraction
                    ? PortableRuntimeV2ScreenSpaceTier.Far
                    : PortableRuntimeV2ScreenSpaceTier.Mid;
            }
            if (currentTier == PortableRuntimeV2ScreenSpaceTier.Mid)
            {
                if (area >= settings.NearEnterAreaFraction)
                    return PortableRuntimeV2ScreenSpaceTier.Near;
                return area < settings.MidExitAreaFraction
                    ? PortableRuntimeV2ScreenSpaceTier.Far
                    : PortableRuntimeV2ScreenSpaceTier.Mid;
            }

            if (area >= settings.NearEnterAreaFraction)
                return PortableRuntimeV2ScreenSpaceTier.Near;
            if (area >= settings.MidEnterAreaFraction)
                return PortableRuntimeV2ScreenSpaceTier.Mid;
            return PortableRuntimeV2ScreenSpaceTier.Far;
        }

        /// <summary>
        /// Uses the distance band as the baseline detail tier, then promotes
        /// targets whose projected footprint still needs more detail. Near
        /// and Mid ranges therefore retain their minimum quality, while large
        /// distant silhouettes can rise above the Far baseline. Both inputs
        /// keep their own hysteresis.
        /// </summary>
        public static PortableRuntimeV2ScreenSpaceTier Classify(
            float visibleAreaFraction,
            float boundsDistanceMeters,
            PortableRuntimeV2ScreenSpaceTier currentTier,
            PortableRuntimeV2ScreenSpaceTierSettings settings)
        {
            if (!IsFinite(boundsDistanceMeters) || boundsDistanceMeters < 0f)
                return currentTier;

            PortableRuntimeV2ScreenSpaceTier projectedTier =
                Classify(visibleAreaFraction, currentTier, settings);
            float nearBoundary = settings.NearDistanceMeters +
                (currentTier == PortableRuntimeV2ScreenSpaceTier.Near
                    ? settings.NearDistanceHysteresisMeters
                    : -settings.NearDistanceHysteresisMeters);
            float farBoundary = settings.FarDistanceMeters +
                (currentTier == PortableRuntimeV2ScreenSpaceTier.Far
                    ? -settings.FarDistanceHysteresisMeters
                    : settings.FarDistanceHysteresisMeters);

            PortableRuntimeV2ScreenSpaceTier distanceTier =
                boundsDistanceMeters <= nearBoundary
                    ? PortableRuntimeV2ScreenSpaceTier.Near
                    : boundsDistanceMeters >= farBoundary
                        ? PortableRuntimeV2ScreenSpaceTier.Far
                        : PortableRuntimeV2ScreenSpaceTier.Mid;

            return (PortableRuntimeV2ScreenSpaceTier)Math.Min(
                (int)projectedTier, (int)distanceTier);
        }

        private int FindTarget(IPortableRuntimeV2ScreenSpaceTierTarget target)
        {
            for (int i = 0; i < targetCount; i++)
            {
                if (ReferenceEquals(slots[i].Target, target))
                    return i;
            }
            return -1;
        }

        private void AddFaultedTarget(
            IPortableRuntimeV2ScreenSpaceTierTarget target,
            Bounds cachedBounds)
        {
            if (targetCount >= slots.Length)
                return;
            slots[targetCount++] = new Slot
            {
                Target = target,
                CachedBounds = cachedBounds,
                Tier = PortableRuntimeV2ScreenSpaceTier.Near,
                RegistrationGeneration = AllocateRegistrationGeneration(),
                Faulted = true,
            };
        }

        private int AllocateRegistrationGeneration()
        {
            int value = nextRegistrationGeneration++;
            if (nextRegistrationGeneration <= 0)
                nextRegistrationGeneration = 1;
            if (value <= 0)
                value = nextRegistrationGeneration++;
            return value;
        }

        private void RemoveAt(int index)
        {
            for (int i = index; i < targetCount - 1; i++)
                slots[i] = slots[i + 1];
            targetCount--;
            slots[targetCount] = default(Slot);
            if (targetCount == 0)
                rotatingCursor = 0;
            else if (rotatingCursor > index)
                rotatingCursor--;
            else if (rotatingCursor >= targetCount)
                rotatingCursor = 0;
            ClearFastPriorityQueue();
        }

        private void EnqueueFastPriority(int slotIndex)
        {
            if (settings.FastPriorityBudgetPerTick == 0 || slotIndex < 0 ||
                slotIndex >= targetCount || fastPriorityCount >= fastPriorityQueue.Length)
                return;
            Slot slot = slots[slotIndex];
            if (slot.HasFastPriorityQueued || slot.Faulted)
                return;
            int tail = (fastPriorityHead + fastPriorityCount) % fastPriorityQueue.Length;
            fastPriorityQueue[tail] = new FastPriorityReference
            {
                SlotIndex = slotIndex,
                RegistrationGeneration = slot.RegistrationGeneration,
            };
            fastPriorityCount++;
            slot.HasFastPriorityQueued = true;
            slots[slotIndex] = slot;
        }

        private bool TryTakeFastPriority(out int slotIndex)
        {
            slotIndex = -1;
            while (fastPriorityCount > 0)
            {
                FastPriorityReference reference = fastPriorityQueue[fastPriorityHead];
                fastPriorityQueue[fastPriorityHead] = default(FastPriorityReference);
                fastPriorityHead = (fastPriorityHead + 1) % fastPriorityQueue.Length;
                fastPriorityCount--;
                if (reference.SlotIndex < 0 || reference.SlotIndex >= targetCount)
                    continue;

                Slot slot = slots[reference.SlotIndex];
                if (slot.RegistrationGeneration != reference.RegistrationGeneration ||
                    !slot.HasFastPriorityQueued)
                    continue;
                slot.HasFastPriorityQueued = false;
                slots[reference.SlotIndex] = slot;
                slotIndex = reference.SlotIndex;
                return true;
            }
            return false;
        }

        private void ClearFastPriorityQueue()
        {
            for (int i = 0; i < targetCount; i++)
            {
                Slot slot = slots[i];
                slot.HasFastPriorityQueued = false;
                slots[i] = slot;
            }
            Array.Clear(fastPriorityQueue, 0, fastPriorityQueue.Length);
            fastPriorityHead = 0;
            fastPriorityCount = 0;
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

        private static bool Fail(string message, out string error)
        {
            error = message;
            return false;
        }
    }
}
