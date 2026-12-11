using System;
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    /// <summary>Unknown is always treated as visible.</summary>
    public enum PortableRuntimeV2VisibilityState : byte
    {
        Unknown = 0,
        Visible = 1,
        Occluded = 2,
    }

    /// <summary>
    /// Render-only endpoint for a visibility group. Implementations must keep
    /// gameplay objects, colliders, and GameObject activation untouched.
    /// </summary>
    public interface IPortableRuntimeV2VisibilityGroup
    {
        bool IsAlive { get; }
        bool TryGetVisibilityBounds(out Bounds bounds);
        int VisibilitySuppressedRendererCount { get; }
        bool TrySetVisibilitySuppressed(bool suppressed);
    }

    /// <summary>
    /// A source-derived provider may suppress a group only after proving the
    /// whole group invisible. It must use the group's current world bounds. A
    /// false return or Unknown result means visible. Implementations must be
    /// allocation-free and bounded per call.
    /// </summary>
    public interface IPortableRuntimeV2VisibilityProvider
    {
        bool TryEvaluate(
            IPortableRuntimeV2VisibilityGroup group,
            Bounds worldBounds,
            Camera camera,
            out PortableRuntimeV2VisibilityState state);
    }

    /// <summary>Lifecycle contract for providers that build complete proof epochs.</summary>
    public interface IPortableRuntimeV2VisibilityProviderLifecycle
    {
        bool HasPublishedProof { get; }
        void OnGroupRegistered(IPortableRuntimeV2VisibilityGroup group);
        void OnGroupUnregistered(IPortableRuntimeV2VisibilityGroup group);
        void OnGroupSuspended(IPortableRuntimeV2VisibilityGroup group);
        void OnGroupVisibilityLeaseChanged(IPortableRuntimeV2VisibilityGroup group, bool suppressed);
        void InvalidateProof();
        void AdvanceBuild(Camera camera, int groupBudget, int triangleBudget);
        bool IsProofReady(Camera camera);
    }

    /// <summary>
    /// Marker for a provider whose proof is rebuilt for the current camera
    /// pose every tick. The manager evaluates every registered group in that
    /// tick and accepts one same-pose conservative proof.
    /// </summary>
    public interface IPortableRuntimeV2CurrentCameraVisibilityProvider
    {
    }


    public struct PortableRuntimeV2VisibilityManagerSettings
    {
        public const int MaximumCapacity = 512;
        public const int MaximumEvaluationsPerTick = 32;

        public readonly int Capacity;
        public readonly int EvaluationBudgetPerTick;
        public readonly float EvaluationIntervalSeconds;

        public PortableRuntimeV2VisibilityManagerSettings(
            int capacity,
            int evaluationBudgetPerTick,
            float evaluationIntervalSeconds)
        {
            if (capacity < 1 || capacity > MaximumCapacity)
                throw new ArgumentOutOfRangeException("capacity");
            if (evaluationBudgetPerTick < 1 ||
                evaluationBudgetPerTick > MaximumEvaluationsPerTick ||
                evaluationBudgetPerTick > capacity)
                throw new ArgumentOutOfRangeException("evaluationBudgetPerTick");
            if (!IsFinite(evaluationIntervalSeconds) || evaluationIntervalSeconds <= 0f)
                throw new ArgumentOutOfRangeException("evaluationIntervalSeconds");

            Capacity = capacity;
            EvaluationBudgetPerTick = evaluationBudgetPerTick;
            EvaluationIntervalSeconds = evaluationIntervalSeconds;
        }

        public static PortableRuntimeV2VisibilityManagerSettings Default
        {
            get { return new PortableRuntimeV2VisibilityManagerSettings(512, 8, 0.10f); }
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }
    }

    public struct PortableRuntimeV2VisibilityManagerStatus
    {
        public int RegisteredGroups;
        public int CandidateGroups;
        public int TestedThisTick;
        public int VisibleGroups;
        public int OccludedGroups;
        public int UnknownFailVisible;
        public int SuppressedRenderers;
        public int Invalidations;
        public int ProviderFailures;
        public int OwnershipFailures;
    }

    /// <summary>
    /// Fixed-capacity, lifecycle-fed visibility coordinator. It does not scan
    /// scenes and does not retain Renderer references. With no verified
    /// provider installed every group remains Unknown and visible.
    /// </summary>
    public sealed class PortableRuntimeV2VisibilityManager : IDisposable
    {
        private struct Slot
        {
            public IPortableRuntimeV2VisibilityGroup Group;
            public PortableRuntimeV2VisibilityState State;
            public uint ProofEpoch;
            public byte OcclusionConfirmations;
            public bool Suspended;
            public bool RestorePending;
            public bool VisibilityLeaseHeld;
        }

        private const byte OcclusionConfirmationsRequired = 2;

        private readonly Slot[] slots;
        private readonly int[] visibilityLeaseSlots;
        private readonly PortableRuntimeV2VisibilityManagerSettings settings;
        private IPortableRuntimeV2VisibilityProvider provider;
        private int registeredCount;
        private int visibilityLeaseCount;
        private int nextSlot;
        private int testedThisTick;
        private int invalidations;
        private int providerFailures;
        private int ownershipFailures;
        private float nextEvaluationTime;
        private bool disposed;
        private uint proofEpoch = 1;
        private bool activeLastTick;
        private bool hasCameraSnapshot;
        private int cameraInstanceId;
        private Vector3 cameraPosition;
        private Quaternion cameraRotation;
        private Matrix4x4 cameraView;
        private Matrix4x4 cameraProjection;
        private Rect cameraPixelRect;
        private float cameraNear;
        private float cameraFar;
        private int cameraCullingMask;

        public PortableRuntimeV2VisibilityManager(
            IPortableRuntimeV2VisibilityProvider provider,
            PortableRuntimeV2VisibilityManagerSettings settings)
        {
            if (settings.Capacity < 1 || settings.Capacity > PortableRuntimeV2VisibilityManagerSettings.MaximumCapacity ||
                settings.EvaluationBudgetPerTick < 1 ||
                settings.EvaluationBudgetPerTick > PortableRuntimeV2VisibilityManagerSettings.MaximumEvaluationsPerTick ||
                settings.EvaluationBudgetPerTick > settings.Capacity ||
                float.IsNaN(settings.EvaluationIntervalSeconds) ||
                float.IsInfinity(settings.EvaluationIntervalSeconds) ||
                settings.EvaluationIntervalSeconds <= 0f)
                throw new ArgumentException("Visibility manager settings are invalid.", "settings");

            this.provider = provider;
            this.settings = settings;
            slots = new Slot[settings.Capacity];
            visibilityLeaseSlots = new int[settings.Capacity];
        }

        public bool IsDisposed { get { return disposed; } }
        public int RegisteredGroupCount { get { return registeredCount; } }

        public bool Register(IPortableRuntimeV2VisibilityGroup group)
        {
            if (disposed || ReferenceEquals(group, null) || !IsGroupAlive(group))
                return false;

            int existing = Find(group);
            if (existing >= 0)
            {
                if (!slots[existing].Suspended)
                    return true;
                if (!InvalidateAll())
                    return false;
                slots[existing].Suspended = false;
                IPortableRuntimeV2VisibilityProviderLifecycle existingLifecycle =
                    provider as IPortableRuntimeV2VisibilityProviderLifecycle;
                if (existingLifecycle != null)
                    existingLifecycle.OnGroupRegistered(group);
                return true;
            }
            if (registeredCount >= slots.Length || !InvalidateAll() ||
                !TrySetGroupSuppressed(group, false))
                return false;

            int free = FindFreeSlot();
            if (free < 0)
                return false;
            slots[free].Group = group;
            slots[free].State = PortableRuntimeV2VisibilityState.Unknown;
            slots[free].ProofEpoch = 0;
            slots[free].OcclusionConfirmations = 0;
            slots[free].Suspended = false;
            slots[free].RestorePending = false;
            slots[free].VisibilityLeaseHeld = false;
            registeredCount++;
            IPortableRuntimeV2VisibilityProviderLifecycle lifecycle =
                provider as IPortableRuntimeV2VisibilityProviderLifecycle;
            if (lifecycle != null)
                lifecycle.OnGroupRegistered(group);
            return true;
        }

        public bool Unregister(IPortableRuntimeV2VisibilityGroup group)
        {
            if (ReferenceEquals(group, null))
                return false;
            int index = Find(group);
            if (index < 0)
                return false;

            if (!InvalidateAll())
                return false;

            RemoveAt(index);
            return true;
        }

        public bool Suspend(IPortableRuntimeV2VisibilityGroup group)
        {
            int index = Find(group);
            if (index < 0)
                return false;
            if (!InvalidateAll())
                return false;
            SetState(index, PortableRuntimeV2VisibilityState.Unknown);
            slots[index].OcclusionConfirmations = 0;
            slots[index].Suspended = true;
            slots[index].RestorePending = false;
            IPortableRuntimeV2VisibilityProviderLifecycle lifecycle =
                provider as IPortableRuntimeV2VisibilityProviderLifecycle;
            if (lifecycle != null)
                lifecycle.OnGroupSuspended(group);
            return true;
        }

        public bool Invalidate(IPortableRuntimeV2VisibilityGroup group)
        {
            if (Find(group) < 0)
                return false;
            return InvalidateAll();
        }

        /// <summary>
        /// Clears cached proofs after camera, streaming, or scene changes.
        /// Restoration work is bounded by the fixed registry capacity.
        /// </summary>
        public bool InvalidateAll()
        {
            if (disposed)
                return false;
            invalidations++;
            hasCameraSnapshot = false;
            AdvanceProofEpoch();
            IPortableRuntimeV2VisibilityProviderLifecycle lifecycle =
                provider as IPortableRuntimeV2VisibilityProviderLifecycle;
            if (lifecycle != null)
                lifecycle.InvalidateProof();
            bool restored = true;
            for (int leaseIndex = visibilityLeaseCount - 1; leaseIndex >= 0; leaseIndex--)
            {
                int slotIndex = visibilityLeaseSlots[leaseIndex];
                IPortableRuntimeV2VisibilityGroup group = slots[slotIndex].Group;
                slots[slotIndex].OcclusionConfirmations = 0;
                if (ReferenceEquals(group, null) || !IsGroupAlive(group))
                {
                    slots[slotIndex].VisibilityLeaseHeld = false;
                    slots[slotIndex].RestorePending = false;
                    RemoveLeaseAt(leaseIndex);
                    RemoveAt(slotIndex);
                    continue;
                }
                if (!TrySetGroupSuppressed(group, false))
                {
                    slots[slotIndex].RestorePending = true;
                    restored = false;
                    ownershipFailures++;
                    continue;
                }
                slots[slotIndex].VisibilityLeaseHeld = false;
                slots[slotIndex].RestorePending = false;
                slots[slotIndex].OcclusionConfirmations = 0;
                RemoveLeaseAt(leaseIndex);
            }
            return restored;
        }

        public bool SetProvider(IPortableRuntimeV2VisibilityProvider nextProvider)
        {
            if (disposed)
                return false;
            if (ReferenceEquals(provider, nextProvider))
                return true;
            if (!InvalidateAll())
                return false;
            provider = nextProvider;
            IPortableRuntimeV2VisibilityProviderLifecycle lifecycle =
                provider as IPortableRuntimeV2VisibilityProviderLifecycle;
            if (lifecycle != null)
            {
                for (int i = 0; i < slots.Length; i++)
                {
                    IPortableRuntimeV2VisibilityGroup group = slots[i].Group;
                    if (!ReferenceEquals(group, null) && !slots[i].Suspended)
                        lifecycle.OnGroupRegistered(group);
                }
            }
            nextEvaluationTime = 0f;
            activeLastTick = false;
            return true;
        }

        /// <summary>
        /// Evaluates at most EvaluationBudgetPerTick groups. Any absent camera,
        /// disabled profile, provider failure, invalid enum, or Unknown result
        /// restores the selected representation and remains visible.
        /// </summary>
        public void Tick(Camera camera, float unscaledTime, bool enabled)
        {
            testedThisTick = 0;
            if (disposed)
                return;

            if (provider == null)
            {
                activeLastTick = false;
                hasCameraSnapshot = false;
                return;
            }

            if (!enabled || camera == null ||
                float.IsNaN(unscaledTime) || float.IsInfinity(unscaledTime))
            {
                if (activeLastTick)
                    InvalidateAll();
                activeLastTick = false;
                hasCameraSnapshot = false;
                return;
            }
            activeLastTick = true;

            if (CameraChanged(camera))
            {
                if (!InvalidateAll())
                    return;
                CaptureCamera(camera);
            }

            IPortableRuntimeV2VisibilityProviderLifecycle lifecycle =
                provider as IPortableRuntimeV2VisibilityProviderLifecycle;
            bool currentCameraProvider =
                provider is IPortableRuntimeV2CurrentCameraVisibilityProvider;
            if (lifecycle != null)
            {
                lifecycle.AdvanceBuild(camera, 8, 1024);
                if (!lifecycle.HasPublishedProof)
                    return;
                if (!lifecycle.IsProofReady(camera))
                {
                    InvalidateAll();
                    return;
                }
            }

            if (!currentCameraProvider && unscaledTime < nextEvaluationTime)
                return;
            nextEvaluationTime = currentCameraProvider
                ? unscaledTime
                : unscaledTime + settings.EvaluationIntervalSeconds;

            int evaluationBudget = slots.Length;
            byte confirmationsRequired = currentCameraProvider
                ? (byte)1
                : OcclusionConfirmationsRequired;

            int examined = 0;
            while (examined < slots.Length &&
                (currentCameraProvider
                    ? testedThisTick < evaluationBudget
                    : testedThisTick < settings.EvaluationBudgetPerTick))
            {
                int index = nextSlot;
                nextSlot = (nextSlot + 1) % slots.Length;
                examined++;

                IPortableRuntimeV2VisibilityGroup group = slots[index].Group;
                if (ReferenceEquals(group, null))
                    continue;
                if (!IsGroupAlive(group))
                {
                    if (!InvalidateAll())
                        return;
                    RemoveAt(index);
                    continue;
                }
                if (slots[index].Suspended)
                    continue;
                if (slots[index].RestorePending)
                {
                    if (TryRestoreLease(index))
                    {
                        slots[index].OcclusionConfirmations = 0;
                        SetState(index, PortableRuntimeV2VisibilityState.Unknown);
                    }
                    else
                        ownershipFailures++;
                    continue;
                }

                if (slots[index].ProofEpoch != proofEpoch)
                    slots[index].OcclusionConfirmations = 0;

                testedThisTick++;
                PortableRuntimeV2VisibilityState result = PortableRuntimeV2VisibilityState.Unknown;
                bool evaluated = false;
                try
                {
                    Bounds worldBounds;
                    evaluated = group.TryGetVisibilityBounds(out worldBounds) &&
                        IsFinite(worldBounds) &&
                        provider.TryEvaluate(group, worldBounds, camera, out result);
                }
                catch (Exception)
                {
                    evaluated = false;
                }

                if (!evaluated || !IsValid(result))
                {
                    providerFailures++;
                    result = PortableRuntimeV2VisibilityState.Unknown;
                }

                if (result == PortableRuntimeV2VisibilityState.Occluded)
                {
                    if (slots[index].OcclusionConfirmations < confirmationsRequired)
                        slots[index].OcclusionConfirmations++;
                    if (slots[index].OcclusionConfirmations < confirmationsRequired)
                    {
                        SetState(index, PortableRuntimeV2VisibilityState.Unknown);
                        continue;
                    }

                    if (!slots[index].VisibilityLeaseHeld)
                    {
                        AddLease(index);
                        slots[index].VisibilityLeaseHeld = true;
                        if (!TrySetGroupSuppressed(group, true))
                        {
                            ownershipFailures++;
                            slots[index].RestorePending = true;
                            if (TryRestoreLease(index))
                                slots[index].RestorePending = false;
                            SetState(index, PortableRuntimeV2VisibilityState.Unknown);
                            continue;
                        }
                    }

                    SetState(index, PortableRuntimeV2VisibilityState.Occluded);
                    slots[index].RestorePending = false;
                    continue;
                }

                slots[index].OcclusionConfirmations = 0;
                if (slots[index].VisibilityLeaseHeld && !TryRestoreLease(index))
                {
                    ownershipFailures++;
                    slots[index].RestorePending = true;
                    SetState(index, PortableRuntimeV2VisibilityState.Unknown);
                    continue;
                }
                SetState(index, result);
                slots[index].RestorePending = false;
            }
        }

        public PortableRuntimeV2VisibilityManagerStatus GetStatus()
        {
            PortableRuntimeV2VisibilityManagerStatus status = new PortableRuntimeV2VisibilityManagerStatus();
            status.RegisteredGroups = registeredCount;
            status.CandidateGroups = registeredCount;
            status.TestedThisTick = testedThisTick;
            status.Invalidations = invalidations;
            status.ProviderFailures = providerFailures;
            status.OwnershipFailures = ownershipFailures;

            for (int i = 0; i < slots.Length; i++)
            {
                IPortableRuntimeV2VisibilityGroup group = slots[i].Group;
                if (ReferenceEquals(group, null))
                    continue;
                if (slots[i].ProofEpoch != proofEpoch)
                    status.UnknownFailVisible++;
                else switch (slots[i].State)
                {
                    case PortableRuntimeV2VisibilityState.Visible:
                        status.VisibleGroups++;
                        break;
                    case PortableRuntimeV2VisibilityState.Occluded:
                        status.OccludedGroups++;
                        break;
                    default:
                        status.UnknownFailVisible++;
                        break;
                }
                if (IsGroupAlive(group))
                {
                    try
                    {
                        status.SuppressedRenderers += Mathf.Max(0, group.VisibilitySuppressedRendererCount);
                    }
                    catch (Exception)
                    {
                        status.UnknownFailVisible++;
                    }
                }
            }
            return status;
        }

        /// <summary>
        /// Returns true only when the manager and its lifecycle provider have a
        /// proof captured for this exact camera pose.
        /// </summary>
        public bool IsCurrentCameraReady(Camera camera)
        {
            if (disposed || !activeLastTick || camera == null ||
                CameraChanged(camera))
                return false;
            IPortableRuntimeV2VisibilityProviderLifecycle lifecycle =
                provider as IPortableRuntimeV2VisibilityProviderLifecycle;
            if (lifecycle == null)
                return true;
            if (!lifecycle.HasPublishedProof)
                return false;
            return lifecycle.IsProofReady(camera);
        }

        /// <summary>
        /// Called from Camera.onPreCull so a LateUpdate camera mutation cannot
        /// leave a prior camera's suppression lease active for this render.
        /// </summary>
        public bool ValidateCameraBeforeCull(Camera camera, bool enabled)
        {
            if (disposed)
                return false;
            if (!enabled || camera == null)
            {
                if (activeLastTick || visibilityLeaseCount > 0)
                    InvalidateAll();
                activeLastTick = false;
                hasCameraSnapshot = false;
                return true;
            }
            if (CameraChanged(camera))
            {
                bool restored = InvalidateAll();
                activeLastTick = false;
                return restored;
            }
            IPortableRuntimeV2VisibilityProviderLifecycle lifecycle =
                provider as IPortableRuntimeV2VisibilityProviderLifecycle;
            if (lifecycle != null && lifecycle.HasPublishedProof &&
                !lifecycle.IsProofReady(camera))
                return InvalidateAll();
            return true;
        }

        public bool TryDispose(out string error)
        {
            error = null;
            if (disposed)
                return true;

            if (!InvalidateAll())
            {
                error = "A visibility group refused restoration of its selected presentation.";
                return false;
            }

            for (int i = 0; i < slots.Length; i++)
            {
                IPortableRuntimeV2VisibilityGroup group = slots[i].Group;
                if (ReferenceEquals(group, null))
                    continue;
                if (!TryRestoreLease(i))
                {
                    ownershipFailures++;
                    error = "A visibility group refused restoration of its selected presentation.";
                    return false;
                }
                SetState(i, PortableRuntimeV2VisibilityState.Unknown);
                slots[i].OcclusionConfirmations = 0;
                slots[i].RestorePending = false;
            }

            IPortableRuntimeV2VisibilityProviderLifecycle lifecycle =
                provider as IPortableRuntimeV2VisibilityProviderLifecycle;
            if (lifecycle != null)
            {
                for (int i = 0; i < slots.Length; i++)
                {
                    IPortableRuntimeV2VisibilityGroup group = slots[i].Group;
                    if (!ReferenceEquals(group, null))
                        lifecycle.OnGroupUnregistered(group);
                }
                lifecycle.InvalidateProof();
            }
            Array.Clear(slots, 0, slots.Length);
            registeredCount = 0;
            visibilityLeaseCount = 0;
            provider = null;
            hasCameraSnapshot = false;
            disposed = true;
            return true;
        }

        public void Dispose()
        {
            string ignored;
            TryDispose(out ignored);
        }

        private bool InvalidateAt(int index)
        {
            bool restored = TryRestoreLease(index);
            SetState(index, PortableRuntimeV2VisibilityState.Unknown);
            slots[index].OcclusionConfirmations = 0;
            if (!restored)
                ownershipFailures++;
            return restored;
        }

        private bool CameraChanged(Camera camera)
        {
            Transform cameraTransform = camera.transform;
            if (cameraTransform == null)
                return true;

            int id = camera.GetInstanceID();
            Vector3 position = cameraTransform.position;
            Quaternion rotation = cameraTransform.rotation;
            Matrix4x4 view = camera.worldToCameraMatrix;
            Matrix4x4 projection = camera.projectionMatrix;
            Rect pixelRect = camera.pixelRect;
            float near = camera.nearClipPlane;
            float far = camera.farClipPlane;
            int cullingMask = camera.cullingMask;
            if (!hasCameraSnapshot || id != cameraInstanceId ||
                position.x != cameraPosition.x || position.y != cameraPosition.y ||
                position.z != cameraPosition.z ||
                rotation.x != cameraRotation.x || rotation.y != cameraRotation.y ||
                rotation.z != cameraRotation.z || rotation.w != cameraRotation.w ||
                !ExactlyEqual(view, cameraView) ||
                !ExactlyEqual(projection, cameraProjection) ||
                pixelRect.x != cameraPixelRect.x || pixelRect.y != cameraPixelRect.y ||
                pixelRect.width != cameraPixelRect.width || pixelRect.height != cameraPixelRect.height ||
                near != cameraNear || far != cameraFar || cullingMask != cameraCullingMask)
                return true;
            return false;
        }

        private void CaptureCamera(Camera camera)
        {
            if (camera == null || camera.transform == null)
            {
                hasCameraSnapshot = false;
                return;
            }
            cameraInstanceId = camera.GetInstanceID();
            cameraPosition = camera.transform.position;
            cameraRotation = camera.transform.rotation;
            cameraView = camera.worldToCameraMatrix;
            cameraProjection = camera.projectionMatrix;
            cameraPixelRect = camera.pixelRect;
            cameraNear = camera.nearClipPlane;
            cameraFar = camera.farClipPlane;
            cameraCullingMask = camera.cullingMask;
            hasCameraSnapshot = true;
        }

        private int Find(IPortableRuntimeV2VisibilityGroup group)
        {
            for (int i = 0; i < slots.Length; i++)
            {
                if (ReferenceEquals(slots[i].Group, group))
                    return i;
            }
            return -1;
        }

        private int FindFreeSlot()
        {
            for (int i = 0; i < slots.Length; i++)
            {
                if (ReferenceEquals(slots[i].Group, null))
                    return i;
            }
            return -1;
        }

        private void RemoveAt(int index)
        {
            IPortableRuntimeV2VisibilityGroup group = slots[index].Group;
            IPortableRuntimeV2VisibilityProviderLifecycle lifecycle =
                provider as IPortableRuntimeV2VisibilityProviderLifecycle;
            if (lifecycle != null && !ReferenceEquals(group, null))
                lifecycle.OnGroupUnregistered(group);
            SetState(index, PortableRuntimeV2VisibilityState.Unknown);
            RemoveLease(index);
            slots[index] = default(Slot);
            registeredCount--;
            if (nextSlot >= slots.Length)
                nextSlot = 0;
        }

        private void SetState(int index, PortableRuntimeV2VisibilityState state)
        {
            slots[index].State = state;
            slots[index].ProofEpoch = proofEpoch;
        }

        private bool TryRestoreLease(int index)
        {
            IPortableRuntimeV2VisibilityGroup group = slots[index].Group;
            if (!slots[index].VisibilityLeaseHeld && !slots[index].RestorePending)
                return true;
            if (ReferenceEquals(group, null) || !IsGroupAlive(group))
            {
                slots[index].VisibilityLeaseHeld = false;
                slots[index].RestorePending = false;
                slots[index].OcclusionConfirmations = 0;
                RemoveLease(index);
                return true;
            }
            if (!TrySetGroupSuppressed(group, false))
            {
                slots[index].RestorePending = true;
                return false;
            }
            slots[index].VisibilityLeaseHeld = false;
            slots[index].RestorePending = false;
            slots[index].OcclusionConfirmations = 0;
            RemoveLease(index);
            return true;
        }

        private void AddLease(int index)
        {
            for (int i = 0; i < visibilityLeaseCount; i++)
            {
                if (visibilityLeaseSlots[i] == index)
                    return;
            }
            if (visibilityLeaseCount < visibilityLeaseSlots.Length)
                visibilityLeaseSlots[visibilityLeaseCount++] = index;
        }

        private void RemoveLease(int index)
        {
            for (int i = visibilityLeaseCount - 1; i >= 0; i--)
            {
                if (visibilityLeaseSlots[i] == index)
                {
                    RemoveLeaseAt(i);
                    return;
                }
            }
        }

        private void RemoveLeaseAt(int leaseIndex)
        {
            int last = --visibilityLeaseCount;
            visibilityLeaseSlots[leaseIndex] = visibilityLeaseSlots[last];
            visibilityLeaseSlots[last] = 0;
        }

        private void AdvanceProofEpoch()
        {
            if (proofEpoch == uint.MaxValue)
            {
                proofEpoch = 1;
                for (int i = 0; i < slots.Length; i++)
                {
                    slots[i].ProofEpoch = 0;
                    slots[i].State = PortableRuntimeV2VisibilityState.Unknown;
                    slots[i].OcclusionConfirmations = 0;
                }
            }
            else
                proofEpoch++;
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

private bool TrySetGroupSuppressed(
            IPortableRuntimeV2VisibilityGroup group,
            bool suppressed)
        {
            try
            {
                if (ReferenceEquals(group, null) || !group.TrySetVisibilitySuppressed(suppressed))
                    return false;
                IPortableRuntimeV2VisibilityProviderLifecycle lifecycle =
                    provider as IPortableRuntimeV2VisibilityProviderLifecycle;
                if (lifecycle != null)
                    lifecycle.OnGroupVisibilityLeaseChanged(group, suppressed);
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static bool IsValid(PortableRuntimeV2VisibilityState state)
        {
            return state == PortableRuntimeV2VisibilityState.Unknown ||
                state == PortableRuntimeV2VisibilityState.Visible ||
                state == PortableRuntimeV2VisibilityState.Occluded;
        }

        private static bool ExactlyEqual(Matrix4x4 left, Matrix4x4 right)
        {
            for (int i = 0; i < 16; i++)
            {
                if (left[i] != right[i])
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
}
