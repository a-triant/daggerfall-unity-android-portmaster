using System.Collections;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Utility;
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    /// <summary>
    /// Renderer-only visibility endpoint for stock CombinedModels groups that
    /// do not use the exterior tier owner, including one dungeon RDB block.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PortableRuntimeV2StaticGeometryVisibilityTarget : MonoBehaviour,
        IPortableRuntimeV2StaticGeometryVisibilityGroup
    {
        private MeshRenderer sourceRenderer;
        private MeshRenderer targetRenderer;
        private MeshFilter sourceFilter;
        private bool suppressed;
        private Coroutine registrationRoutine;

        public bool IsAlive { get { return this != null && isActiveAndEnabled; } }
        public int StaticGeometryVisibilityId { get { return this != null ? GetInstanceID() : 0; } }
        public int VisibilitySuppressedRendererCount { get { return suppressed ? 1 : 0; } }

        private void OnEnable()
        {
            if (registrationRoutine != null)
                StopCoroutine(registrationRoutine);
            registrationRoutine = StartCoroutine(RegisterAfterLayoutFrame());
        }

        private void OnDisable()
        {
            RestoreLocalRenderer();
            if (registrationRoutine != null)
            {
                StopCoroutine(registrationRoutine);
                registrationRoutine = null;
            }
            PortableRuntimeV2RK3326Profile.UnregisterStaticGeometryVisibilityTarget(this);
        }

        private void OnDestroy()
        {
            RestoreLocalRenderer();
            PortableRuntimeV2RK3326Profile.UnregisterStaticGeometryVisibilityTarget(this);
        }

        private IEnumerator RegisterAfterLayoutFrame()
        {
            // Dungeon block callers assign the final transform after layout
            // returns. This one-frame delay captures that exact final position.
            yield return null;
            registrationRoutine = null;
            if (this != null && isActiveAndEnabled)
                PortableRuntimeV2RK3326Profile.RegisterStaticGeometryVisibilityTarget(this);
        }

        public bool TryGetVisibilityBounds(out Bounds bounds)
        {
            bounds = default(Bounds);
            if (!IsAlive || !TryGetSourceComponents(out MeshRenderer renderer, out Mesh mesh) ||
                !HasExpectedRendererState())
                return false;
            bounds = renderer.bounds;
            return IsFinite(bounds);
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
            if (!IsAlive || !TryGetSourceComponents(out renderer, out mesh) ||
                !HasExpectedRendererState())
                return false;

            localToWorld = transform.localToWorldMatrix;
            sourceCurrentlyRendered = renderer.enabled && !suppressed &&
                GetComponent<AnimatedMaterial>() == null;
            return true;
        }

        public bool TrySetVisibilitySuppressed(bool value)
        {
            MeshRenderer renderer;
            Mesh mesh;
            if (this == null || !TryGetSourceComponents(out renderer, out mesh))
                return !value;
            if (suppressed == value)
                return HasExpectedRendererState();
            if (!HasExpectedRendererState())
                return false;

            renderer.enabled = !value;
            suppressed = value;
            if (!HasExpectedRendererState())
                return false;

            PortableRuntimeV2RdbCombinedModelsArrayOwner rdbOwner =
                GetComponentInParent<PortableRuntimeV2RdbCombinedModelsArrayOwner>();
            if (rdbOwner != null)
                rdbOwner.NotifyVisibilitySuppressionChanged(value);

            return true;
        }

        /// <summary>Release proofs around a stock material replacement.</summary>
        public void BeforeSourceMaterialsChange()
        {
            PortableRuntimeV2RK3326Profile.SuspendStaticGeometryVisibilityTarget(this);
        }

        public void AfterSourceMaterialsChange()
        {
            if (!isActiveAndEnabled)
                return;
            if (registrationRoutine != null)
                StopCoroutine(registrationRoutine);
            registrationRoutine = StartCoroutine(RegisterAfterLayoutFrame());
        }

        private bool TryGetSourceComponents(out MeshRenderer renderer, out Mesh mesh)
        {
            renderer = null;
            mesh = null;
            if (sourceRenderer == null)
                sourceRenderer = GetComponent<MeshRenderer>();
            if (sourceFilter == null)
                sourceFilter = GetComponent<MeshFilter>();

            PortableRuntimeV2RdbCombinedModelsArrayOwner rdbOwner =
                GetComponentInParent<PortableRuntimeV2RdbCombinedModelsArrayOwner>();
            if (rdbOwner != null && rdbOwner.TryGetOptimizedPresentation(out renderer, out mesh))
            {
                targetRenderer = renderer;
                return true;
            }

            renderer = targetRenderer = sourceRenderer;
            mesh = sourceFilter != null ? sourceFilter.sharedMesh : null;
            return renderer != null && sourceFilter != null && mesh != null;
        }

        private bool HasExpectedRendererState()
        {
            if (targetRenderer == null)
                return false;
            return targetRenderer.enabled == !suppressed;
        }

        private void RestoreLocalRenderer()
        {
            if (!suppressed)
                return;
            MeshRenderer renderer;
            Mesh mesh;
            TryGetSourceComponents(out renderer, out mesh);
            if (targetRenderer == null)
                return;
            // The component owns this one renderer while suppressed. If an
            // external writer changed it, do not overwrite that writer.
            if (!targetRenderer.enabled)
                targetRenderer.enabled = true;
            suppressed = false;
        }

        private static bool IsFinite(Bounds bounds)
        {
            return IsFinite(bounds.center) && IsFinite(bounds.extents) &&
                bounds.extents.x >= 0f && bounds.extents.y >= 0f && bounds.extents.z >= 0f;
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
