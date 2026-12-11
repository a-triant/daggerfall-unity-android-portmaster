using System;
using System.Collections.Generic;
using System.Globalization;
using DaggerfallConnect.Utility;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Serialization;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    /// <summary>
    /// Fixed thresholds for the explicit Editor/development qualification gate.
    /// </summary>
    public static class PortableRuntimeV2ExteriorCombinedModelsDistanceCullingProfile
    {
        public const float QualificationCullDistance = 650f;
        public const float QualificationRestoreDistance = 600f;
        public const float ReferenceMovementRefreshDistance = 16f;
        public const int MaximumTrackedRendererCount = 512;

    }

    public enum PortableRuntimeV2ExteriorRendererAuthorityKind : byte
    {
        None = 0,
        DistanceCulling = 1,
        FullV2 = 2,
        PartialV2 = 3,
        StockTierPresentation = 4,
    }

    /// <summary>
    /// Small explicit renderer-only coexistence seam. It records only which
    /// visual authority is allowed to own Renderer.enabled for a stock
    /// renderer. It never owns meshes, colliders, GameObjects, or gameplay.
    ///
    /// Distance culling and a future V2 authority are mutually exclusive. A
    /// future authority may explicitly take over a distance-culler claim; the
    /// culler then observes that it no longer owns the renderer and will not
    /// restore or re-enable it. This is intentionally separate from the
    /// generation/resource ownership registry.
    /// </summary>
    public static class PortableRuntimeV2ExteriorRendererAuthorityRegistry
    {
        private sealed class Entry
        {
            public MeshRenderer Renderer;
            public int OwnerId;
            public PortableRuntimeV2ExteriorRendererAuthorityKind Kind;
        }

        private const int MaximumEntryCount = 1024;
        private static readonly Dictionary<int, Entry> entries =
            new Dictionary<int, Entry>();
        private static int nextOwnerId = 1;

        /// <summary>
        /// Drops claims whose renderer was destroyed. Unity returns a fake null
        /// for a destroyed object, so the registry would otherwise pin those
        /// entries until it reaches MaximumEntryCount and silently refuses every
        /// new claim for the rest of the session.
        /// </summary>
        private static int SweepDeadEntries()
        {
            if (entries.Count == 0)
                return 0;

            List<int> dead = null;
            foreach (KeyValuePair<int, Entry> pair in entries)
            {
                if (pair.Value == null || pair.Value.Renderer == null)
                {
                    if (dead == null)
                        dead = new List<int>();
                    dead.Add(pair.Key);
                }
            }

            if (dead == null)
                return 0;
            for (int i = 0; i < dead.Count; i++)
                entries.Remove(dead[i]);
            return dead.Count;
        }

        public static int CreateOwnerId()
        {
            if (nextOwnerId <= 0)
                throw new InvalidOperationException("Exterior renderer authority owner ID overflowed.");
            return nextOwnerId++;
        }

        public static bool TryClaimDistanceCulling(MeshRenderer renderer, int ownerId)
        {
            if (renderer == null || ownerId <= 0)
                return false;

            int instanceId = renderer.GetInstanceID();
            Entry entry;
            if (entries.TryGetValue(instanceId, out entry))
            {
                if (entry.Renderer == null)
                {
                    entries.Remove(instanceId);
                }
                else
                {
                    return entry.Kind == PortableRuntimeV2ExteriorRendererAuthorityKind.DistanceCulling &&
                        entry.OwnerId == ownerId;
                }
            }

            if (entries.Count >= MaximumEntryCount)
{
    SweepDeadEntries();
    if (entries.Count >= MaximumEntryCount)
        return false;
}

            entries.Add(instanceId, new Entry
            {
                Renderer = renderer,
                OwnerId = ownerId,
                Kind = PortableRuntimeV2ExteriorRendererAuthorityKind.DistanceCulling,
            });
            return true;
        }

        /// <summary>
        /// Claims a renderer for an explicit V2 visual authority. A V2 owner
        /// may supersede a distance-culler claim, but never another V2 owner.
        /// </summary>
        public static bool TryClaimVisualAuthority(
            MeshRenderer renderer,
            int ownerId,
            PortableRuntimeV2ExteriorRendererAuthorityKind kind)
        {
            if (renderer == null || ownerId <= 0 ||
                (kind != PortableRuntimeV2ExteriorRendererAuthorityKind.FullV2 &&
                 kind != PortableRuntimeV2ExteriorRendererAuthorityKind.PartialV2 &&
                 kind != PortableRuntimeV2ExteriorRendererAuthorityKind.StockTierPresentation))
                return false;

            int instanceId = renderer.GetInstanceID();
            Entry entry;
            if (entries.TryGetValue(instanceId, out entry))
            {
                if (entry.Renderer == null ||
                    entry.Kind == PortableRuntimeV2ExteriorRendererAuthorityKind.DistanceCulling)
                {
                    entries.Remove(instanceId);
                }
                else
                {
                    return entry.Kind == kind && entry.OwnerId == ownerId;
                }
            }

            if (entries.Count >= MaximumEntryCount)
{
    SweepDeadEntries();
    if (entries.Count >= MaximumEntryCount)
        return false;
}

            entries.Add(instanceId, new Entry
            {
                Renderer = renderer,
                OwnerId = ownerId,
                Kind = kind,
            });
            return true;
        }

        public static PortableRuntimeV2ExteriorRendererAuthorityKind GetAuthorityKind(
            MeshRenderer renderer)
        {
            if (renderer == null)
                return PortableRuntimeV2ExteriorRendererAuthorityKind.None;

            int instanceId = renderer.GetInstanceID();
            Entry entry;
            if (!entries.TryGetValue(instanceId, out entry))
                return PortableRuntimeV2ExteriorRendererAuthorityKind.None;
            if (entry.Renderer == null)
            {
                entries.Remove(instanceId);
                return PortableRuntimeV2ExteriorRendererAuthorityKind.None;
            }
            return entry.Kind;
        }

        public static int GetAuthorityOwnerId(MeshRenderer renderer)
        {
            if (renderer == null)
                return 0;

            int rendererInstanceId = renderer.GetInstanceID();
            Entry entry;
            if (!entries.TryGetValue(rendererInstanceId, out entry))
                return 0;
            if (entry.Renderer == null)
            {
                entries.Remove(rendererInstanceId);
                return 0;
            }
            return entry.OwnerId;
        }

        public static bool IsOwner(
            MeshRenderer renderer,
            int ownerId,
            PortableRuntimeV2ExteriorRendererAuthorityKind kind)
        {
            if (renderer == null || ownerId <= 0)
                return false;

            Entry entry;
            if (!entries.TryGetValue(renderer.GetInstanceID(), out entry))
                return false;
            if (entry.Renderer == null)
            {
                entries.Remove(renderer.GetInstanceID());
                return false;
            }
            return entry.OwnerId == ownerId && entry.Kind == kind;
        }

        public static void ReleaseDistanceCulling(MeshRenderer renderer, int ownerId)
        {
            if (renderer == null)
                return;
            Release(renderer.GetInstanceID(), ownerId,
                PortableRuntimeV2ExteriorRendererAuthorityKind.DistanceCulling);
        }

        public static void ReleaseDistanceCulling(int rendererInstanceId, int ownerId)
        {
            Release(rendererInstanceId, ownerId,
                PortableRuntimeV2ExteriorRendererAuthorityKind.DistanceCulling);
        }

        public static void ReleaseVisualAuthority(
            MeshRenderer renderer,
            int ownerId,
            PortableRuntimeV2ExteriorRendererAuthorityKind kind)
        {
            if (renderer == null)
                return;
            Release(renderer.GetInstanceID(), ownerId, kind);
        }

        public static void ReleaseVisualAuthority(
            int rendererInstanceId,
            int ownerId,
            PortableRuntimeV2ExteriorRendererAuthorityKind kind)
        {
            Release(rendererInstanceId, ownerId, kind);
        }

        private static void Release(
            int rendererInstanceId,
            int ownerId,
            PortableRuntimeV2ExteriorRendererAuthorityKind kind)
        {
            Entry entry;
            if (!entries.TryGetValue(rendererInstanceId, out entry))
                return;
            if (entry.OwnerId == ownerId && entry.Kind == kind)
                entries.Remove(rendererInstanceId);
        }

#if UNITY_EDITOR
        public static void ResetForTests()
        {
            entries.Clear();
            nextOwnerId = 1;
        }
#endif

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetForNewRuntime()
        {
            entries.Clear();
            nextOwnerId = 1;
        }
    }

    public struct PortableRuntimeV2ExteriorCombinedModelsDistanceCullingStatus
    {
        public bool FeatureEnabled;
        public float CullThreshold;
        public float RestoreThreshold;
        public bool HasReferencePosition;
        public Vector3 ReferencePosition;
        public int EligibleResidentRendererCount;
        public int CurrentlyCulledCount;
        public int CurrentlyNearNotCulledCount;
        public int ManagerOwnedDisabledCount;
        public int ExternallyDisabledOrIgnoredCount;
        public int ApproximateCulledSubmeshCount;
        public long ApproximateCulledVertexCount;
        public long ApproximateCulledTriangleCount;
        public int RefreshCount;
        public string LastRefreshCause;
        public string RestoreState;
        public string LastError;
    }

    /// <summary>
    /// Centralized, bounded owner for stock exterior CombinedModels visual
    /// distance culling. The class has no per-renderer component and no scene
    /// scan in its steady-state path. Registration is fed by completed stock
    /// location layout events and the current streaming target is scanned only
    /// on explicit enable/lifecycle refreshes.
    /// </summary>
    public sealed class PortableRuntimeV2ExteriorCombinedModelsDistanceCullingManager : IDisposable
    {
        private struct TrackedRenderer
        {
            public MeshRenderer Renderer;
            public int InstanceId;
            public bool ManagerOwnsSuppression;
            public bool ResumeHybridAfterCulling;
        }

        private readonly TrackedRenderer[] trackedRenderers =
            new TrackedRenderer[PortableRuntimeV2ExteriorCombinedModelsDistanceCullingProfile.MaximumTrackedRendererCount];
        private readonly int ownerId;
        private int trackedRendererCount;
        private bool enabled;
        private bool disposed;
        private bool hasReferencePosition;
        private Vector3 referencePosition;
        private int refreshCount;
        private string lastRefreshCause = "Never";
        private string lastRestoreState = "Not required";
        private string lastError;

        public PortableRuntimeV2ExteriorCombinedModelsDistanceCullingManager()
        {
            ownerId = PortableRuntimeV2ExteriorRendererAuthorityRegistry.CreateOwnerId();
        }

        public bool IsEnabled
        {
            get { return enabled && !disposed; }
        }

        public bool IsDisposed
        {
            get { return disposed; }
        }

        public int TrackedRendererCount
        {
            get { return trackedRendererCount; }
        }

        public int RefreshCount
        {
            get { return refreshCount; }
        }

        public string LastRefreshCause
        {
            get { return lastRefreshCause; }
        }

        public string LastError
        {
            get { return lastError; }
        }

        public bool HasReferencePosition
        {
            get { return hasReferencePosition; }
        }

        public Vector3 ReferencePosition
        {
            get { return referencePosition; }
        }

        public void Enable()
        {
            if (disposed)
                return;
            enabled = true;
            lastRestoreState = "Not required";
            lastError = null;
        }

        public bool DisableAndRestore(out string error)
        {
            error = null;
            if (disposed)
                return true;

            enabled = false;
            if (!RestoreManagerOwned(true, out error))
            {
                lastRestoreState = "FAILED";
                lastError = error;
                return false;
            }

            lastRestoreState = "Restored";
            lastError = null;
            return true;
        }

        /// <summary>
        /// Restores owned renderer flags without disabling the feature. This
        /// is used at streaming/scene boundaries before stock hierarchy
        /// retirement or replacement authority changes.
        /// </summary>
        public bool RestoreManagerOwned(out string error)
        {
            // Streaming and scene boundaries retain the stock-first default.
            return RestoreManagerOwned(false, out error);
        }

        private bool RestoreManagerOwned(bool resumeHybridAfterRestore, out string error)
        {
            error = null;
            string firstError = null;
            for (int i = 0; i < trackedRendererCount; i++)
            {
                if (!trackedRenderers[i].ManagerOwnsSuppression)
                    continue;

                string restoreError;
                if (!TryRestoreOwned(
                        ref trackedRenderers[i],
                        out restoreError,
                        resumeHybridAfterRestore) &&
                    firstError == null)
                    firstError = restoreError;
            }

            if (firstError != null)
            {
                error = firstError;
                lastRestoreState = "FAILED";
                lastError = error;
                return false;
            }

            lastRestoreState = "Restored";
            lastError = null;
            return true;
        }

        /// <summary>
        /// Clears tracked references after restoring manager-owned flags. A
        /// live renderer whose restoration cannot be proven is retained so a
        /// later boundary can retry rather than losing ownership silently.
        /// Destroyed renderers are removed without attempting to re-enable
        /// them.
        /// </summary>
        public bool ClearAndRestore(out string error)
        {
            error = null;
            string firstError = null;
            int index = 0;
            while (index < trackedRendererCount)
            {
                TrackedRenderer entry = trackedRenderers[index];
                if (entry.Renderer == null)
                {
                    PortableRuntimeV2ExteriorRendererAuthorityRegistry.ReleaseDistanceCulling(
                        entry.InstanceId,
                        ownerId);
                    RemoveAt(index);
                    continue;
                }

                string restoreError;
                if (entry.ManagerOwnsSuppression &&
                    !TryRestoreOwned(ref entry, out restoreError))
                {
                    if (firstError == null)
                        firstError = restoreError;
                    trackedRenderers[index] = entry;
                    index++;
                    continue;
                }

                PortableRuntimeV2ExteriorRendererAuthorityRegistry.ReleaseDistanceCulling(
                    entry.Renderer,
                    ownerId);
                RemoveAt(index);
            }

            if (firstError != null)
            {
                error = firstError;
                lastRestoreState = "FAILED";
                lastError = error;
                return false;
            }

            lastRestoreState = "Restored";
            lastError = null;
            return true;
        }

        public bool TryRegisterLocation(GameObject locationObject, out string error)
        {
            error = null;
            if (disposed || locationObject == null)
                return false;

            DaggerfallLocation location = locationObject.GetComponent<DaggerfallLocation>();
            if (location == null)
                return false;

            DaggerfallRMBBlock[] blocks =
                locationObject.GetComponentsInChildren<DaggerfallRMBBlock>(true);
            for (int blockIndex = 0; blockIndex < blocks.Length; blockIndex++)
            {
                DaggerfallRMBBlock block = blocks[blockIndex];
                if (block == null)
                    continue;

                DaggerfallMesh[] meshes = block.GetComponentsInChildren<DaggerfallMesh>(true);
                for (int meshIndex = 0; meshIndex < meshes.Length; meshIndex++)
                {
                    DaggerfallMesh mesh = meshes[meshIndex];
                    MeshRenderer renderer = mesh == null
                        ? null
                        : mesh.GetComponent<MeshRenderer>();
                    if (!TryRegisterRenderer(renderer, out error) &&
                        !string.IsNullOrEmpty(error))
                        return false;
                }
            }
            return true;
        }

        public bool TryRegisterCurrentStreamingTarget(out string error)
        {
            error = null;
            if (disposed || !GameManager.HasInstance)
                return false;

            GameObject streamingTarget = GameManager.Instance.StreamingTarget;
            if (streamingTarget == null)
                return false;

            DaggerfallLocation[] locations =
                streamingTarget.GetComponentsInChildren<DaggerfallLocation>(true);
            for (int i = 0; i < locations.Length; i++)
            {
                DaggerfallLocation location = locations[i];
                if (location == null)
                    continue;
                if (!TryRegisterLocation(location.gameObject, out error))
                    return false;
            }
            return true;
        }

        public bool TryRegisterRenderer(MeshRenderer renderer, out string error)
        {
            error = null;
            if (disposed || renderer == null ||
                !IsEligibleNormalExteriorCombinedModels(renderer))
                return false;

            int instanceId = renderer.GetInstanceID();
            for (int i = 0; i < trackedRendererCount; i++)
                if (trackedRenderers[i].InstanceId == instanceId)
                    return true;

            if (trackedRendererCount >= trackedRenderers.Length)
            {
                error = "The bounded exterior CombinedModels culler registry is full; registration failed closed.";
                lastError = error;
                return false;
            }

            trackedRenderers[trackedRendererCount++] = new TrackedRenderer
            {
                Renderer = renderer,
                InstanceId = instanceId,
                ManagerOwnsSuppression = false,
                ResumeHybridAfterCulling = false,
            };
            return true;
        }

        /// <summary>
        /// Re-evaluates only the bounded registered set. The reference is the
        /// main gameplay camera position and distance is renderer-bounds
        /// surface distance. Frustum culling remains Unity's responsibility.
        /// </summary>
        public bool Refresh(Vector3 newReferencePosition, string cause, out string error)
        {
            error = null;
            if (disposed)
                return true;
            if (!IsFinite(newReferencePosition))
            {
                error = "The exterior CombinedModels culler received a non-finite reference position.";
                lastError = error;
                return false;
            }

            referencePosition = newReferencePosition;
            hasReferencePosition = true;
            refreshCount++;
            lastRefreshCause = string.IsNullOrEmpty(cause) ? "Unspecified" : cause;

            string firstError = null;
            int index = 0;
            while (index < trackedRendererCount)
            {
                TrackedRenderer entry = trackedRenderers[index];
                if (entry.Renderer == null)
                {
                    PortableRuntimeV2ExteriorRendererAuthorityRegistry.ReleaseDistanceCulling(
                        entry.InstanceId,
                        ownerId);
                    RemoveAt(index);
                    continue;
                }

                if (!entry.Renderer.gameObject.activeInHierarchy)
                {
                    string restoreError;
                    if (entry.ManagerOwnsSuppression &&
                        !TryRestoreOwned(ref entry, out restoreError))
                    {
                        if (firstError == null)
                            firstError = restoreError;
                        trackedRenderers[index] = entry;
                        index++;
                        continue;
                    }

                    PortableRuntimeV2ExteriorRendererAuthorityRegistry.ReleaseDistanceCulling(
                        entry.Renderer,
                        ownerId);
                    RemoveAt(index);
                    continue;
                }

                if (!IsEligibleNormalExteriorCombinedModels(entry.Renderer))
                {
                    string restoreError;
                    if (entry.ManagerOwnsSuppression &&
                        !TryRestoreOwned(ref entry, out restoreError))
                    {
                        if (firstError == null)
                            firstError = restoreError;
                        trackedRenderers[index] = entry;
                        index++;
                        continue;
                    }

                    PortableRuntimeV2ExteriorRendererAuthorityRegistry.ReleaseDistanceCulling(
                        entry.Renderer,
                        ownerId);
                    RemoveAt(index);
                    continue;
                }

                if (!enabled)
                {
                    index++;
                    continue;
                }

                float distanceSqr;
                if (!TryGetBoundsSurfaceDistanceSqr(
                    entry.Renderer,
                    newReferencePosition,
                    out distanceSqr))
                {
                    if (firstError == null)
                        firstError = "An eligible CombinedModels renderer exposed non-finite bounds; it was left unchanged.";
                    index++;
                    continue;
                }

                PortableRuntimeV2ExteriorRendererAuthorityKind authorityKind =
                    PortableRuntimeV2ExteriorRendererAuthorityRegistry.GetAuthorityKind(entry.Renderer);
                if (entry.ManagerOwnsSuppression &&
                    (authorityKind != PortableRuntimeV2ExteriorRendererAuthorityKind.DistanceCulling ||
                     !PortableRuntimeV2ExteriorRendererAuthorityRegistry.IsOwner(
                         entry.Renderer,
                         ownerId,
                         PortableRuntimeV2ExteriorRendererAuthorityKind.DistanceCulling)))
                {
                    // An explicit visual-authority takeover or an external
                    // registry reset ends our ownership. Never restore here.
                    entry.ManagerOwnsSuppression = false;
                }

                if (entry.ManagerOwnsSuppression && entry.Renderer.enabled)
                {
                    // Another authority re-enabled this renderer. Release our
                    // claim and leave the externally selected state alone for
                    // this refresh; the next refresh may claim it again only
                    // through a new true-to-false write.
                    PortableRuntimeV2ExteriorRendererAuthorityRegistry.ReleaseDistanceCulling(
                        entry.Renderer,
                        ownerId);
                    entry.ManagerOwnsSuppression = false;
                    trackedRenderers[index] = entry;
                    index++;
                    continue;
                }

                if (entry.ManagerOwnsSuppression)
                {
                    if (distanceSqr <
                        GetRestoreDistance() * GetRestoreDistance())
                    {
                        string restoreError;
                        if (!TryRestoreOwned(ref entry, out restoreError, true) && firstError == null)
                            firstError = restoreError;
                    }
                    trackedRenderers[index] = entry;
                    index++;
                    continue;
                }

                if (!entry.Renderer.enabled)
                {
                    trackedRenderers[index] = entry;
                    index++;
                    continue;
                }

                if (distanceSqr >
                    GetCullDistance() * GetCullDistance())
                {
                    string suppressError;
                    if (!TrySuppressAndClaim(ref entry, out suppressError) && firstError == null)
                        firstError = suppressError;
                }

                trackedRenderers[index] = entry;
                index++;
            }

            error = firstError;
            lastError = firstError;
            return firstError == null;
        }

        public PortableRuntimeV2ExteriorCombinedModelsDistanceCullingStatus GetStatus()
        {
            PortableRuntimeV2ExteriorCombinedModelsDistanceCullingStatus status =
                new PortableRuntimeV2ExteriorCombinedModelsDistanceCullingStatus
                {
                    FeatureEnabled = IsEnabled,
                    CullThreshold = GetCullDistance(),
                    RestoreThreshold = GetRestoreDistance(),
                    HasReferencePosition = hasReferencePosition,
                    ReferencePosition = referencePosition,
                    RefreshCount = refreshCount,
                    LastRefreshCause = lastRefreshCause,
                    RestoreState = lastRestoreState,
                    LastError = lastError,
                };

            for (int i = 0; i < trackedRendererCount; i++)
            {
                TrackedRenderer entry = trackedRenderers[i];
                if (entry.Renderer == null || !entry.Renderer.gameObject.activeInHierarchy)
                    continue;

                status.EligibleResidentRendererCount++;
                bool managerOwned = entry.ManagerOwnsSuppression &&
                    PortableRuntimeV2ExteriorRendererAuthorityRegistry.IsOwner(
                        entry.Renderer,
                        ownerId,
                        PortableRuntimeV2ExteriorRendererAuthorityKind.DistanceCulling);
                if (managerOwned && !entry.Renderer.enabled)
                {
                    status.CurrentlyCulledCount++;
                    status.ManagerOwnedDisabledCount++;
                    AddMeshStatistics(
                        entry.Renderer,
                        ref status.ApproximateCulledSubmeshCount,
                        ref status.ApproximateCulledVertexCount,
                        ref status.ApproximateCulledTriangleCount);
                }
                else if (!entry.Renderer.enabled ||
                         PortableRuntimeV2ExteriorRendererAuthorityRegistry.GetAuthorityKind(entry.Renderer) !=
                         PortableRuntimeV2ExteriorRendererAuthorityKind.None)
                {
                    status.ExternallyDisabledOrIgnoredCount++;
                }
                else
                {
                    status.CurrentlyNearNotCulledCount++;
                }
            }
            return status;
        }

        public void Dispose()
        {
            if (disposed)
                return;

            string error;
            if (!ClearAndRestore(out error))
            {
                lastError = error;
                return;
            }
            disposed = true;
        }

        private float GetCullDistance()
        {
            return PortableRuntimeV2ExteriorCombinedModelsDistanceCullingProfile.QualificationCullDistance;
        }

        private float GetRestoreDistance()
        {
            return PortableRuntimeV2ExteriorCombinedModelsDistanceCullingProfile.QualificationRestoreDistance;
        }

        public static bool IsEligibleNormalExteriorCombinedModels(MeshRenderer renderer)
        {
            if (renderer == null || renderer.gameObject == null ||
                !string.Equals(renderer.gameObject.name, "CombinedModels", StringComparison.Ordinal) ||
                renderer.GetComponent<DaggerfallMesh>() == null ||
                renderer.GetComponent<MeshFilter>() == null ||
                renderer.GetComponent<MeshFilter>().sharedMesh == null)
                return false;

            Transform combinedTransform = renderer.transform;
            Transform modelsTransform = combinedTransform == null ? null : combinedTransform.parent;
            if (modelsTransform == null ||
                !string.Equals(modelsTransform.name, "Models", StringComparison.Ordinal))
                return false;

            DaggerfallRMBBlock block = renderer.GetComponentInParent<DaggerfallRMBBlock>();
            DaggerfallLocation location = renderer.GetComponentInParent<DaggerfallLocation>();
            if (block == null || location == null ||
                block.transform == null || location.transform == null ||
                modelsTransform.parent != block.transform ||
                !combinedTransform.IsChildOf(block.transform) ||
                !block.transform.IsChildOf(location.transform) ||
                combinedTransform.IsChildOf(location.transform) == false)
                return false;

            if (renderer.GetComponentInParent<DaggerfallRDBBlock>() != null ||
                renderer.GetComponentInParent<DaggerfallInterior>() != null ||
                renderer.GetComponentInParent<DaggerfallDungeon>() != null)
                return false;

            return true;
        }

        public static bool TryGetBoundsSurfaceDistanceSqr(
            MeshRenderer renderer,
            Vector3 referencePosition,
            out float distanceSqr)
        {
            distanceSqr = 0f;
            if (renderer == null || !IsFinite(referencePosition))
                return false;

            Bounds bounds = renderer.bounds;
            distanceSqr = bounds.SqrDistance(referencePosition);
            return IsFinite(distanceSqr);
        }

        private bool TrySuppressAndClaim(ref TrackedRenderer entry, out string error)
        {
            error = null;
            if (entry.Renderer == null || !entry.Renderer.enabled)
                return false;

            PortableRuntimeV2UniversalRmbRuntimeTarget hybridTarget =
                entry.Renderer.GetComponent<PortableRuntimeV2UniversalRmbRuntimeTarget>();
            bool resumeHybrid = false;
            if (hybridTarget != null &&
                !hybridTarget.TryPrepareForExteriorDistanceCulling(out resumeHybrid, out error))
                return false;

            // A different visual owner keeps its claim. Do not transiently
            // disable its renderer before discovering that the culler cannot
            // claim it.
            if (PortableRuntimeV2ExteriorRendererAuthorityRegistry.GetAuthorityKind(entry.Renderer) !=
                PortableRuntimeV2ExteriorRendererAuthorityKind.None)
            {
                if (hybridTarget != null)
                    hybridTarget.ResumeAfterExteriorDistanceCulling(resumeHybrid);
                return true;
            }

            bool previousEnabled = entry.Renderer.enabled;
            try
            {
                // This is the only culler write that suppresses a stock
                // renderer. No GameObject, mesh, collider, material, or
                // transform property is touched.
                entry.Renderer.enabled = false;
            }
            catch (Exception exception)
            {
                error = "CombinedModels renderer suppression failed: " + exception.Message;
                return false;
            }

            if (!PortableRuntimeV2ExteriorRendererAuthorityRegistry.TryClaimDistanceCulling(
                    entry.Renderer,
                    ownerId))
            {
                // Restore only while no other authority has taken ownership.
                if (entry.Renderer != null &&
                    PortableRuntimeV2ExteriorRendererAuthorityRegistry.GetAuthorityKind(entry.Renderer) ==
                        PortableRuntimeV2ExteriorRendererAuthorityKind.None)
                    entry.Renderer.enabled = previousEnabled;
                if (hybridTarget != null)
                    hybridTarget.ResumeAfterExteriorDistanceCulling(resumeHybrid);
                error = "CombinedModels renderer suppression was not claimed by the culler; the renderer was left unchanged.";
                return false;
            }

            entry.ManagerOwnsSuppression = true;
            entry.ResumeHybridAfterCulling = resumeHybrid;
            return true;
        }

        private bool TryRestoreOwned(
            ref TrackedRenderer entry,
            out string error,
            bool resumeHybridAfterRestore = false)
        {
            error = null;
            if (!entry.ManagerOwnsSuppression)
                return true;

            if (entry.Renderer == null)
            {
                PortableRuntimeV2ExteriorRendererAuthorityRegistry.ReleaseDistanceCulling(
                    entry.InstanceId,
                    ownerId);
                entry.ManagerOwnsSuppression = false;
                entry.ResumeHybridAfterCulling = false;
                return true;
            }

            if (!PortableRuntimeV2ExteriorRendererAuthorityRegistry.IsOwner(
                    entry.Renderer,
                    ownerId,
                    PortableRuntimeV2ExteriorRendererAuthorityKind.DistanceCulling))
            {
                // An explicit visual-authority takeover owns restoration now.
                // Do not touch Renderer.enabled.
                entry.ManagerOwnsSuppression = false;
                entry.ResumeHybridAfterCulling = false;
                return true;
            }

            if (!entry.Renderer.enabled)
            {
                try
                {
                    entry.Renderer.enabled = true;
                }
                catch (Exception exception)
                {
                    error = "Manager-owned CombinedModels renderer restoration failed: " + exception.Message;
                    return false;
                }
            }

            if (!entry.Renderer.enabled)
            {
                error = "Manager-owned CombinedModels renderer restoration could not be proven.";
                return false;
            }

            PortableRuntimeV2ExteriorRendererAuthorityRegistry.ReleaseDistanceCulling(
                entry.Renderer,
                ownerId);
            entry.ManagerOwnsSuppression = false;
            bool resumeHybrid = resumeHybridAfterRestore && entry.ResumeHybridAfterCulling;
            entry.ResumeHybridAfterCulling = false;
            if (resumeHybrid)
            {
                PortableRuntimeV2UniversalRmbRuntimeTarget hybridTarget =
                    entry.Renderer.GetComponent<PortableRuntimeV2UniversalRmbRuntimeTarget>();
                if (hybridTarget != null)
                    hybridTarget.ResumeAfterExteriorDistanceCulling(true);
            }
            return true;
        }

        private void RemoveAt(int index)
        {
            int lastIndex = trackedRendererCount - 1;
            if (index < lastIndex)
                trackedRenderers[index] = trackedRenderers[lastIndex];
            trackedRenderers[lastIndex] = default(TrackedRenderer);
            trackedRendererCount--;
        }

        private static void AddMeshStatistics(
            MeshRenderer renderer,
            ref int submeshCount,
            ref long vertexCount,
            ref long triangleCount)
        {
            MeshFilter filter = renderer == null ? null : renderer.GetComponent<MeshFilter>();
            Mesh mesh = filter == null ? null : filter.sharedMesh;
            if (mesh == null)
                return;

            submeshCount += mesh.subMeshCount;
            vertexCount += mesh.vertexCount;
            for (int i = 0; i < mesh.subMeshCount; i++)
                triangleCount += mesh.GetIndexCount(i) / 3u;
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
    /// One hidden owner observes existing DFU lifecycle events and performs
    /// the centralized culler refreshes. It has one cheap Update check for a
    /// meaningful camera-position movement; it never scans the scene there.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("")]
    internal sealed class PortableRuntimeV2ExteriorCombinedModelsDistanceCullingOwner : MonoBehaviour
    {
        private PortableRuntimeV2ExteriorCombinedModelsDistanceCullingManager manager;
        private bool subscribed;

        public PortableRuntimeV2ExteriorCombinedModelsDistanceCullingManager Manager
        {
            get { return manager; }
        }

        private void Awake()
        {
            manager = new PortableRuntimeV2ExteriorCombinedModelsDistanceCullingManager();
            DontDestroyOnLoad(gameObject);
        }

        private void OnEnable()
        {
            if (subscribed)
                return;

            DaggerfallUnity.OnReady += DaggerfallUnity_OnReady;
            StreamingWorld.OnReady += StreamingWorld_OnReady;
            StreamingWorld.OnUpdateTerrainsStart += StreamingWorld_OnUpdateTerrainsStart;
            StreamingWorld.OnUpdateTerrainsEnd += StreamingWorld_OnUpdateTerrainsEnd;
            StreamingWorld.OnClearStreamingWorld += StreamingWorld_OnClearStreamingWorld;
            StreamingWorld.OnUpdateLocationGameObject += StreamingWorld_OnUpdateLocationGameObject;
            StreamingWorld.OnAvailableLocationGameObject += StreamingWorld_OnAvailableLocationGameObject;
            StreamingWorld.OnTeleportToCoordinates += StreamingWorld_OnTeleportToCoordinates;
            StreamingWorld.OnFloatingOriginChange += StreamingWorld_OnFloatingOriginChange;
            SaveLoadManager.OnStartLoad += SaveLoadManager_OnStartLoad;
            SaveLoadManager.OnLoad += SaveLoadManager_OnLoad;
            SceneManager.sceneUnloaded += SceneManager_sceneUnloaded;
            SceneManager.sceneLoaded += SceneManager_sceneLoaded;
            subscribed = true;
        }

        private void Update()
        {
            if (manager == null || !manager.IsEnabled ||
                !TryGetMainGameplayCameraPosition(out Vector3 position))
                return;

            if (!manager.HasReferencePosition ||
                (position - manager.ReferencePosition).sqrMagnitude >=
                PortableRuntimeV2ExteriorCombinedModelsDistanceCullingProfile.ReferenceMovementRefreshDistance *
                PortableRuntimeV2ExteriorCombinedModelsDistanceCullingProfile.ReferenceMovementRefreshDistance)
            {
                Refresh(position, "MainCameraMoved");
            }
        }

        private void OnDisable()
        {
            Unsubscribe();
            if (manager != null)
            {
                string ignored;
                manager.ClearAndRestore(out ignored);
            }
        }

        private void OnDestroy()
        {
            if (manager != null)
            {
                string ignored;
                manager.ClearAndRestore(out ignored);
                manager.Dispose();
                manager = null;
            }
            PortableRuntimeV2ExteriorCombinedModelsDistanceCulling.ClearOwner(this);
        }

        public bool EnableQualification(out string error)
        {
            error = null;
            if (!Application.isPlaying)
            {
                error = "Exterior CombinedModels distance culling requires Play Mode.";
                return false;
            }

            manager.Enable();
            if (!manager.TryRegisterCurrentStreamingTarget(out error))
                return false;
            if (TryGetMainGameplayCameraPosition(out Vector3 position))
                return Refresh(position, "QualificationEnabled", out error);
            return true;
        }

        public bool DisableAndRestore(out string error)
        {
            return manager.DisableAndRestore(out error);
        }

        public PortableRuntimeV2ExteriorCombinedModelsDistanceCullingStatus GetStatus()
        {
            return manager == null
                ? default(PortableRuntimeV2ExteriorCombinedModelsDistanceCullingStatus)
                : manager.GetStatus();
        }

        private void DaggerfallUnity_OnReady()
        {
            RefreshCurrentScene("DaggerfallUnityReady");
        }

        private void StreamingWorld_OnReady()
        {
            RefreshCurrentScene("StreamingWorldReady");
        }

        private void StreamingWorld_OnUpdateTerrainsStart()
        {
            RestoreOwned("StreamingWorldUpdateStart");
        }

        private void StreamingWorld_OnUpdateTerrainsEnd()
        {
            RefreshCurrentScene("StreamingWorldUpdateEnd");
        }

        private void StreamingWorld_OnClearStreamingWorld()
        {
            ClearAndRestore("StreamingWorldCleared");
        }

        private void StreamingWorld_OnUpdateLocationGameObject(GameObject locationObject, bool allowYield)
        {
            if (manager == null || !manager.IsEnabled)
                return;

            string error;
            if (!manager.TryRegisterLocation(locationObject, out error) &&
                !string.IsNullOrEmpty(error))
                PortableRuntimeV2Diagnostics.RecordObserverError();
            RefreshFromCamera("LocationLayoutCompleted");
        }

        private void StreamingWorld_OnAvailableLocationGameObject()
        {
            RefreshCurrentScene("LocationsAvailable");
        }

        private void StreamingWorld_OnTeleportToCoordinates(DFPosition worldPosition)
        {
            ClearAndRestore("TeleportObserved");
        }

        private void StreamingWorld_OnFloatingOriginChange()
        {
            RefreshFromCamera("FloatingOriginChanged");
        }

        private void SaveLoadManager_OnStartLoad(SaveData_v1 saveData)
        {
            ClearAndRestore("SaveLoadStarted");
        }

        private void SaveLoadManager_OnLoad(SaveData_v1 saveData)
        {
            RefreshCurrentScene("SaveLoadCompleted");
        }

        private void SceneManager_sceneUnloaded(Scene scene)
        {
            ClearAndRestore("SceneUnloaded");
        }

        private void SceneManager_sceneLoaded(Scene scene, LoadSceneMode mode)
        {
            RefreshCurrentScene("SceneLoaded");
        }

        private void RefreshCurrentScene(string cause)
        {
            if (manager == null || !manager.IsEnabled)
                return;

            string error;
            if (!manager.TryRegisterCurrentStreamingTarget(out error) &&
                !string.IsNullOrEmpty(error))
                PortableRuntimeV2Diagnostics.RecordObserverError();
            RefreshFromCamera(cause);
        }

        private void RefreshFromCamera(string cause)
        {
            if (TryGetMainGameplayCameraPosition(out Vector3 position))
                Refresh(position, cause);
        }

        private bool Refresh(Vector3 position, string cause)
        {
            string ignored;
            return Refresh(position, cause, out ignored);
        }

        private bool Refresh(Vector3 position, string cause, out string error)
        {
            error = null;
            if (manager == null || !manager.IsEnabled)
                return true;
            return manager.Refresh(position, cause, out error);
        }

        private void RestoreOwned(string cause)
        {
            if (manager == null)
                return;
            string ignored;
            manager.RestoreManagerOwned(out ignored);
        }

        private void ClearAndRestore(string cause)
        {
            if (manager == null)
                return;
            string ignored;
            manager.ClearAndRestore(out ignored);
        }

        private static bool TryGetMainGameplayCameraPosition(out Vector3 position)
        {
            position = Vector3.zero;
            if (!GameManager.HasInstance || !GameManager.Instance.IsReady)
                return false;

            Camera camera = GameManager.Instance.MainCamera;
            if (camera == null || camera.transform == null)
                return false;

            position = camera.transform.position;
            return IsFinite(position);
        }

        private void Unsubscribe()
        {
            if (!subscribed)
                return;

            DaggerfallUnity.OnReady -= DaggerfallUnity_OnReady;
            StreamingWorld.OnReady -= StreamingWorld_OnReady;
            StreamingWorld.OnUpdateTerrainsStart -= StreamingWorld_OnUpdateTerrainsStart;
            StreamingWorld.OnUpdateTerrainsEnd -= StreamingWorld_OnUpdateTerrainsEnd;
            StreamingWorld.OnClearStreamingWorld -= StreamingWorld_OnClearStreamingWorld;
            StreamingWorld.OnUpdateLocationGameObject -= StreamingWorld_OnUpdateLocationGameObject;
            StreamingWorld.OnAvailableLocationGameObject -= StreamingWorld_OnAvailableLocationGameObject;
            StreamingWorld.OnTeleportToCoordinates -= StreamingWorld_OnTeleportToCoordinates;
            StreamingWorld.OnFloatingOriginChange -= StreamingWorld_OnFloatingOriginChange;
            SaveLoadManager.OnStartLoad -= SaveLoadManager_OnStartLoad;
            SaveLoadManager.OnLoad -= SaveLoadManager_OnLoad;
            SceneManager.sceneUnloaded -= SceneManager_sceneUnloaded;
            SceneManager.sceneLoaded -= SceneManager_sceneLoaded;
            subscribed = false;
        }

        private static bool IsFinite(Vector3 value)
        {
            return !float.IsNaN(value.x) && !float.IsInfinity(value.x) &&
                !float.IsNaN(value.y) && !float.IsInfinity(value.y) &&
                !float.IsNaN(value.z) && !float.IsInfinity(value.z);
        }
    }

    /// <summary>
    /// Runtime façade used by the Editor/development qualification menu. No
    /// user-facing setting or automatic live qualification is exposed.
    /// </summary>
    public static class PortableRuntimeV2ExteriorCombinedModelsDistanceCulling
    {
        public const string OwnerObjectName = "PortableRuntimeV2.ExteriorCombinedModelsDistanceCulling";

        private static PortableRuntimeV2ExteriorCombinedModelsDistanceCullingOwner owner;

        public static bool IsOwnerPresent
        {
            get { return owner != null; }
        }

        public static bool EnableQualification(out string error)
        {
            error = null;
            if (!PortableRuntimeV2Config.InstrumentationEnabled)
            {
                error = "Portable Runtime V2 instrumentation is disabled.";
                return false;
            }

            if (!Application.isPlaying)
            {
                error = "Exterior CombinedModels distance culling requires Play Mode.";
                return false;
            }

            PortableRuntimeV2ExteriorCombinedModelsDistanceCullingOwner current = EnsureOwner();
            return current != null && current.EnableQualification(out error);
        }

        public static bool DisableAndRestore(out string error)
        {
            error = null;
            if (owner == null)
                return true;
            return owner.DisableAndRestore(out error);
        }

        public static PortableRuntimeV2ExteriorCombinedModelsDistanceCullingStatus GetStatus()
        {
            if (owner != null)
                return owner.GetStatus();

            return new PortableRuntimeV2ExteriorCombinedModelsDistanceCullingStatus
            {
                CullThreshold = PortableRuntimeV2ExteriorCombinedModelsDistanceCullingProfile.QualificationCullDistance,
                RestoreThreshold = PortableRuntimeV2ExteriorCombinedModelsDistanceCullingProfile.QualificationRestoreDistance,
                LastRefreshCause = "Never",
                RestoreState = "Not instantiated",
            };
        }

        internal static void ClearOwner(
            PortableRuntimeV2ExteriorCombinedModelsDistanceCullingOwner value)
        {
            if (owner == value)
                owner = null;
        }

        internal static bool EnableForDevice(out string error)
        {
            error = null;
            if (!Application.isPlaying)
            {
                error = "Exterior CombinedModels distance culling requires Play Mode.";
                return false;
            }

            PortableRuntimeV2ExteriorCombinedModelsDistanceCullingOwner current = EnsureOwner();
            if (current == null)
            {
                error = "Exterior CombinedModels distance culling owner is unavailable.";
                return false;
            }
            if (current.EnableQualification(out error))
                return true;

            // The owner subscribes to DaggerfallUnity/StreamingWorld readiness
            // and registers the target there. A missing target during startup
            // is deferred, not a failed enable.
            if (current.GetStatus().FeatureEnabled)
            {
                error = null;
                return true;
            }
            return false;
        }

        private static PortableRuntimeV2ExteriorCombinedModelsDistanceCullingOwner EnsureOwner()
        {
            if (owner != null)
                return owner;

            GameObject gameObject = new GameObject(OwnerObjectName);
            gameObject.hideFlags = HideFlags.HideAndDontSave;
            UnityEngine.Object.DontDestroyOnLoad(gameObject);
            owner = gameObject.AddComponent<PortableRuntimeV2ExteriorCombinedModelsDistanceCullingOwner>();
            return owner;
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Install()
        {
            if (!PortableRuntimeV2Config.InstrumentationEnabled || owner != null)
                return;
            EnsureOwner();
        }
#endif
    }

    /// <summary>
    /// Release-safe opt-in gate for the exterior CombinedModels distance
    /// culler. It is off unless DFU_EXTERIOR_CULLING=1; the default world path
    /// and the user's settings are never changed.
    /// </summary>
    public static class PortableRuntimeV2ExteriorDistanceCullingDevice
    {
        private const string EnableVariable = "DFU_EXTERIOR_CULLING";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            string value = ReadSwitch();
            if (!string.Equals(value, "1", StringComparison.Ordinal))
                return;

            string error;
            if (!PortableRuntimeV2ExteriorCombinedModelsDistanceCulling.EnableForDevice(out error))
            {
                Debug.LogWarning("[PRV2 CULL] enable failed: " + (error ?? "unknown"));
                return;
            }

            PortableRuntimeV2ExteriorCombinedModelsDistanceCullingStatus status =
                PortableRuntimeV2ExteriorCombinedModelsDistanceCulling.GetStatus();
            Debug.Log("[PRV2 CULL] enabled cull=" +
                status.CullThreshold.ToString("F0", CultureInfo.InvariantCulture) +
                " restore=" + status.RestoreThreshold.ToString("F0", CultureInfo.InvariantCulture) +
                " eligible=" + status.EligibleResidentRendererCount.ToString(CultureInfo.InvariantCulture) +
                " culled=" + status.CurrentlyCulledCount.ToString(CultureInfo.InvariantCulture));
        }

        private static string ReadSwitch()
        {
            try
            {
                return Environment.GetEnvironmentVariable(EnableVariable);
            }
            catch
            {
                return null;
            }
        }
    }
}
