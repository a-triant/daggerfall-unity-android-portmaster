// Project:         Daggerfall Unity
// Copyright:       Copyright (C) 2009-2023 Daggerfall Workshop
// Web Site:        http://www.dfworkshop.net
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
// Source Code:     https://github.com/Interkarma/daggerfall-unity
// Original Author: Gavin Clayton (interkarma@dfworkshop.net)
// Contributors:    
// 
// Notes:
//

using UnityEngine;
using System;
using System.Collections;
using System.Collections.Generic;
using DaggerfallConnect;
using DaggerfallConnect.Utility;
using DaggerfallConnect.Arena2;

namespace DaggerfallWorkshop
{
    /// <summary>
    /// Attached to point lights to create animated effect.
    /// </summary>
    public class DaggerfallLight : MonoBehaviour
    {
        private const int ExteriorPointLightsSuppressedPolicy = 0;
        private const int ExteriorPointLightsAllPolicy = 1;
        private const int ExteriorPointLightsVisibleFrustumPolicy = 2;
        private const int ExteriorPointLightExactTargetPolicy = 3;
        private const int ExteriorPointLightExplicitTargetSetPolicy = 4;
        private const int ExteriorPointLightsBoundedNearestCapPolicy = 5;
        private const int ExteriorPointLightProductionCap = 12;
        private const int ProductionExteriorPointLightPolicy = ExteriorPointLightsBoundedNearestCapPolicy;
        private const float ExteriorPointLightFrustumMargin = 2f;
        private const int ExteriorPointLightRetirementHysteresisFrames = 12;

        private static readonly Plane[] exteriorPointLightFrustumPlanes = new Plane[6];
        private static readonly List<DaggerfallLight> activeDaggerfallLights = new List<DaggerfallLight>(256);
        private static readonly DaggerfallLight[] exteriorPointLightSelected = new DaggerfallLight[ExteriorPointLightProductionCap];
        private static readonly DaggerfallLight[] exteriorPointLightNearestCandidates = new DaggerfallLight[ExteriorPointLightProductionCap];
        private static readonly float[] exteriorPointLightNearestCandidateDistances = new float[ExteriorPointLightProductionCap];
        private static readonly int exteriorPointLightShaderPositionRangeId = Shader.PropertyToID("_PortableRuntimeV2ExteriorCityPointLightPositionRange");
        private static readonly int exteriorPointLightShaderColorId = Shader.PropertyToID("_PortableRuntimeV2ExteriorCityPointLightColor");
        private static readonly int exteriorPointLightShaderCountId = Shader.PropertyToID("_PortableRuntimeV2ExteriorCityPointLightCount");
        private static readonly Vector4[] exteriorPointLightShaderPositionRanges = new Vector4[ExteriorPointLightProductionCap];
        private static readonly Vector4[] exteriorPointLightShaderColors = new Vector4[ExteriorPointLightProductionCap];
        private static int exteriorPointLightShaderPublishedCount = -1;
        private static bool exteriorPointLightShaderPayloadArraysValid;
        private static Camera exteriorPointLightFrustumCamera;
        private static int exteriorPointLightFrustumFrame = -1;
        private static int exteriorPointLightSelectionFrame = -1;
        private static int exteriorPointLightSelectedCount;
        private static bool exteriorPointLightFrustumValid;
        private static bool exteriorPointLightSelectionFailOpen;

#if UNITY_EDITOR
        public enum ExteriorPointLightQualificationMode
        {
            Production = -1,
            Suppressed = ExteriorPointLightsSuppressedPolicy,
            AllExterior = ExteriorPointLightsAllPolicy,
            ExpandedCameraFrustum = ExteriorPointLightsVisibleFrustumPolicy,
            ExactLightOnly = ExteriorPointLightExactTargetPolicy,
            ExplicitLightSet = ExteriorPointLightExplicitTargetSetPolicy,
            BoundedNearest12 = ExteriorPointLightsBoundedNearestCapPolicy,
        }

        private static int exteriorPointLightQualificationOverride = -1;
        private static Light exteriorPointLightQualificationTarget;
        private static Light[] exteriorPointLightQualificationTargetSet;
        private static int exteriorPointLightStateChangeCount;

        public static int ExteriorPointLightStateChangeCount
        {
            get { return exteriorPointLightStateChangeCount; }
        }

        public static void SetExteriorPointLightQualificationMode(
            ExteriorPointLightQualificationMode mode,
            Light exactLight = null)
        {
            int value = (int)mode;
            if (value < -1 || value > ExteriorPointLightsBoundedNearestCapPolicy)
                throw new ArgumentOutOfRangeException("mode");
            if (mode == ExteriorPointLightQualificationMode.ExactLightOnly && exactLight == null)
                throw new ArgumentNullException("exactLight");

            exteriorPointLightQualificationOverride = value;
            exteriorPointLightQualificationTarget = mode == ExteriorPointLightQualificationMode.ExactLightOnly
                ? exactLight
                : null;
            exteriorPointLightQualificationTargetSet = null;
            exteriorPointLightStateChangeCount = 0;
        }

        public static void SetExteriorPointLightQualificationTargetSet(Light[] lights)
        {
            if (lights == null)
                throw new ArgumentNullException("lights");

            Light[] copy = new Light[lights.Length];
            for (int i = 0; i < lights.Length; i++)
            {
                if (lights[i] == null)
                    throw new ArgumentException("Exterior point-light qualification target set cannot contain null lights.", "lights");
                copy[i] = lights[i];
            }

            exteriorPointLightQualificationOverride = ExteriorPointLightExplicitTargetSetPolicy;
            exteriorPointLightQualificationTarget = null;
            exteriorPointLightQualificationTargetSet = copy;
            exteriorPointLightStateChangeCount = 0;
        }

        public static void ResetExteriorPointLightQualificationCounters()
        {
            exteriorPointLightStateChangeCount = 0;
        }
#endif

        public bool Animate = false;
        public bool InteriorLight = false;

        DaggerfallUnity dfUnity;
        bool lastCityLightsFlag;
        bool lastRK3326ProfileActive;
        bool isExteriorLocationLight;
        bool exteriorLocationLightCached;
        int exteriorLightOutsideFrustumFrames;

        float Variance = 1.0f;              // Maximum amount radius can vary per cycle
        float Speed = 0.4f;                 // Speed radius will shrink or grow towards varied radius
        float FramesPerSecond = 14f;        // Number of times per second animation will tick

        float startRange;
        float targetRange;
        bool stepping;
        bool restartAnims = true;
        Light myLight;

        private static int ExteriorPointLightSelectionLimit
        {
            get { return ExteriorPointLightProductionCap; }
        }

        private static void RegisterActiveDaggerfallLight(DaggerfallLight daggerfallLight)
        {
            if (daggerfallLight == null || activeDaggerfallLights.Contains(daggerfallLight))
                return;

            activeDaggerfallLights.Add(daggerfallLight);
            exteriorPointLightSelectionFrame = -1;
        }

        private static void UnregisterActiveDaggerfallLight(DaggerfallLight daggerfallLight)
        {
            if (daggerfallLight == null)
                return;

            activeDaggerfallLights.Remove(daggerfallLight);
            bool removedSelectedLight = false;
            for (int i = 0; i < exteriorPointLightSelectedCount; i++)
            {
                if (exteriorPointLightSelected[i] != daggerfallLight)
                    continue;

                for (int j = i + 1; j < exteriorPointLightSelectedCount; j++)
                    exteriorPointLightSelected[j - 1] = exteriorPointLightSelected[j];
                exteriorPointLightSelected[--exteriorPointLightSelectedCount] = null;
                removedSelectedLight = true;
                break;
            }

            exteriorPointLightSelectionFrame = -1;
            if (exteriorPointLightSelectedCount == 0 || activeDaggerfallLights.Count == 0)
                ClearExteriorPointLightShaderSelection();
            else if (removedSelectedLight)
                PublishExteriorPointLightShaderSelection();
        }

        void OnEnable()
        {
            RegisterActiveDaggerfallLight(this);
        }

        void Start()
        {
            myLight = GetComponent<Light>();

            // Disable interior light shadows
            if (InteriorLight && !DaggerfallUnity.Settings.InteriorLightShadows)
                myLight.shadows = LightShadows.None;

            // Lab isolation switch: with interior lights off the dungeon keeps
            // its geometry and shading but no point lights are processed, which
            // separates light cost from fill and vertex cost in one A/B run.
            if (InteriorLight && (InteriorFlags & InteriorFlagLightsOff) != 0)
                myLight.enabled = false;
        }

        // Lab switches for the dungeon FPS isolation, dormant unless the
        // launcher sets them.
        private const int InteriorFlagAnim = 1;
        private const int InteriorFlagLightsOff = 2;
        private static int interiorFlags = -1;

        private static int InteriorFlags
        {
            get
            {
                if (interiorFlags < 0)
                {
                    // Flicker is OFF by default. A dungeon holds ~70 flickering
                    // lights; the authored rate writes the light range hundreds
                    // of times per second, and every write makes Unity re-decide
                    // which renderers that light touches and how they batch. That
                    // is what made the draw count breathe dungeon-wide. The
                    // flicker is barely visible, so stability wins; set
                    // DFU_INTERIOR_LIGHT_ANIM=1 to bring it back, optionally with
                    // a lower DFU_LIGHT_ANIM_HZ.
                    int flags = 0;
                    if (System.Environment.GetEnvironmentVariable("DFU_INTERIOR_LIGHT_ANIM") == "1")
                        flags |= InteriorFlagAnim;
                    if (System.Environment.GetEnvironmentVariable("DFU_INTERIOR_LIGHTS_OFF") == "1")
                        flags |= InteriorFlagLightsOff;
                    interiorFlags = flags;
                }
                return interiorFlags;
            }
        }

        void OnDisable()
        {
            UnregisterActiveDaggerfallLight(this);
            restartAnims = true;
        }

        void Update()
        {
#if PORTABLE_RUNTIME_V2_DIAGNOSTIC_TOOLBOX
            if (DaggerfallWorkshop.PortableRuntimeV2.PortableRuntimeV2DiagnosticToolbox.ShouldSuppress(
                DaggerfallWorkshop.PortableRuntimeV2.PortableRuntimeV2ToolboxFeature.DaggerfallLightUpdates,
                this,
                DaggerfallWorkshop.PortableRuntimeV2.PortableRuntimeV2ToolboxLocality.DungeonLights))
                return;
#endif
            // Restart animation coroutine if not running
            if (restartAnims)
            {
                if (myLight != null && Animate &&
                    (!InteriorLight || (InteriorFlags & InteriorFlagAnim) != 0))
                    StartCoroutine(AnimateLight());
                restartAnims = false;
            }

            // Do nothing if not ready
            if (!ReadyCheck())
                return;

            // Handle automated light enable/disable outside
            if (dfUnity.Option_AutomateCityLights && myLight != null && !InteriorLight)
            {
                bool cityLightsOn = dfUnity.WorldTime.Now.IsCityLightsOn;
                bool rk3326ProfileActive = PortableRuntimeV2RK3326Profile.IsActive;

                // Cache exterior ownership after the world has completed startup
                // and location parenting. Interior, player, spell, and other
                // non-location lights retain their stock behavior.
                if (!exteriorLocationLightCached)
                {
                    isExteriorLocationLight = GetComponentInParent<DaggerfallLocation>() != null;
                    exteriorLocationLightCached = true;
                }

                bool shouldEnable = ShouldEnableAutomatedCityLight(
                    cityLightsOn,
                    isExteriorLocationLight,
                    rk3326ProfileActive);

                if (cityLightsOn && isExteriorLocationLight)
                {
                    bool diagnosticEnable;
                    if (DaggerfallWorkshop.PortableRuntimeV2.PortableRuntimeV2ExteriorStreetLightModes.TryGetLightEnabledState(
                        myLight, out diagnosticEnable))
                        shouldEnable = diagnosticEnable;
                    else if (rk3326ProfileActive)
                        shouldEnable = ShouldEnableRK3326ExteriorPointLight(myLight);
                }
                else
                {
                    exteriorLightOutsideFrustumFrames = 0;
                    if (isExteriorLocationLight)
                        ClearExteriorPointLightShaderSelection();
                }

                // Reconcile on either time-gate or profile changes. Keep the
                // logical DaggerfallLight and its GameObject alive; only the
                // optional exterior point-light renderer is suppressed.
                if (lastCityLightsFlag != cityLightsOn ||
                    lastRK3326ProfileActive != rk3326ProfileActive ||
                    myLight.enabled != shouldEnable)
                {
                    if (myLight.enabled != shouldEnable)
                    {
                        myLight.enabled = shouldEnable;
#if UNITY_EDITOR
                        exteriorPointLightStateChangeCount++;
#endif
                    }
                    lastCityLightsFlag = cityLightsOn;
                    lastRK3326ProfileActive = rk3326ProfileActive;
                }
            }
            else if (!InteriorLight)
            {
                ClearExteriorPointLightShaderSelection();
            }
        }

        internal static bool ShouldEnableAutomatedCityLight(
            bool cityLightsOn,
            bool isExteriorLocationLight,
            bool rk3326ProfileActive)
        {
            return cityLightsOn && !(isExteriorLocationLight && rk3326ProfileActive);
        }

        private static int GetRK3326ExteriorPointLightPolicy()
        {
#if UNITY_EDITOR
            if (exteriorPointLightQualificationOverride >= 0)
                return exteriorPointLightQualificationOverride;
#endif
            return ProductionExteriorPointLightPolicy;
        }

        private bool ShouldEnableRK3326ExteriorPointLight(Light light)
        {
            int policy = GetRK3326ExteriorPointLightPolicy();
            if (policy != ExteriorPointLightsBoundedNearestCapPolicy)
                ClearExteriorPointLightShaderSelection();

            switch (policy)
            {
                case ExteriorPointLightsAllPolicy:
                    exteriorLightOutsideFrustumFrames = 0;
                    return true;

                case ExteriorPointLightsVisibleFrustumPolicy:
                    return IsExteriorPointLightRelevantToCamera(light);

                case ExteriorPointLightsBoundedNearestCapPolicy:
                    return IsExteriorPointLightSelectedForBoundedPolicy(light);

#if UNITY_EDITOR
                case ExteriorPointLightExactTargetPolicy:
                    exteriorLightOutsideFrustumFrames = 0;
                    return light != null && light == exteriorPointLightQualificationTarget;

                case ExteriorPointLightExplicitTargetSetPolicy:
                    exteriorLightOutsideFrustumFrames = 0;
                    return IsExteriorPointLightInQualificationTargetSet(light);
#endif

                default:
                    exteriorLightOutsideFrustumFrames = 0;
                    return false;
            }
        }

        private bool IsExteriorPointLightSelectedForBoundedPolicy(Light light)
        {
            if (light == null || !TryGetExteriorPointLightCameraFrustum())
            {
                exteriorLightOutsideFrustumFrames = 0;
                return true;
            }

            PrepareExteriorPointLightSelection();
            if (exteriorPointLightSelectionFailOpen)
            {
                exteriorLightOutsideFrustumFrames = 0;
                return true;
            }

            for (int i = 0; i < exteriorPointLightSelectedCount; i++)
            {
                if (exteriorPointLightSelected[i] == this)
                    return true;
            }

            exteriorLightOutsideFrustumFrames = 0;
            return false;
        }

        private static void PrepareExteriorPointLightSelection()
        {
            int frame = Time.frameCount;
            if (exteriorPointLightSelectionFrame == frame)
                return;

            exteriorPointLightSelectionFrame = frame;
            exteriorPointLightSelectionFailOpen = false;

            if (!TryGetExteriorPointLightCameraFrustum())
            {
                exteriorPointLightSelectionFailOpen = true;
                ClearExteriorPointLightShaderSelection();
                return;
            }

            Camera camera = exteriorPointLightFrustumCamera;
            Vector3 cameraPosition = camera.transform.position;
            int previousSelectedCount = exteriorPointLightSelectedCount;
            int retainedCount = 0;
            for (int i = 0; i < previousSelectedCount; i++)
            {
                DaggerfallLight candidate = exteriorPointLightSelected[i];
                Light candidateLight;
                if (candidate == null || !candidate.TryGetExteriorLocationPointLight(out candidateLight))
                    continue;

                bool intersects = IsSphereWithinExpandedFrustum(
                    exteriorPointLightFrustumPlanes,
                    candidateLight.transform.position,
                    candidateLight.range,
                    ExteriorPointLightFrustumMargin);
                bool retain = ShouldRetainExteriorPointLightAfterFrustumMiss(
                    intersects,
                    true,
                    ref candidate.exteriorLightOutsideFrustumFrames);
                if (!retain)
                    continue;

                exteriorPointLightSelected[retainedCount++] = candidate;
            }

            for (int i = retainedCount; i < previousSelectedCount; i++)
                exteriorPointLightSelected[i] = null;
            exteriorPointLightSelectedCount = retainedCount;

            int remainingSlots = ExteriorPointLightSelectionLimit - retainedCount;
            if (remainingSlots <= 0)
            {
                PublishExteriorPointLightShaderSelection();
                return;
            }

            int nearestCount = 0;
            for (int i = 0; i < activeDaggerfallLights.Count; i++)
            {
                DaggerfallLight candidate = activeDaggerfallLights[i];
                Light candidateLight;
                if (candidate == null || IsExteriorPointLightSelected(candidate) ||
                    !candidate.TryGetExteriorLocationPointLight(out candidateLight))
                    continue;

                Vector3 lightPosition = candidateLight.transform.position;
                if (!IsFiniteVector(lightPosition) || !IsFiniteVector(cameraPosition))
                {
                    exteriorPointLightSelectionFailOpen = true;
                    ClearExteriorPointLightShaderSelection();
                    return;
                }

                if (!IsSphereWithinExpandedFrustum(
                    exteriorPointLightFrustumPlanes,
                    lightPosition,
                    candidateLight.range,
                    ExteriorPointLightFrustumMargin))
                    continue;

                float distanceSquared = (lightPosition - cameraPosition).sqrMagnitude;
                if (float.IsNaN(distanceSquared) || float.IsInfinity(distanceSquared))
                {
                    exteriorPointLightSelectionFailOpen = true;
                    ClearExteriorPointLightShaderSelection();
                    return;
                }

                InsertNearestExteriorPointLightCandidate(
                    candidate,
                    distanceSquared,
                    exteriorPointLightNearestCandidates,
                    exteriorPointLightNearestCandidateDistances,
                    ref nearestCount,
                    remainingSlots);
            }

            for (int i = 0; i < nearestCount; i++)
            {
                exteriorPointLightSelected[exteriorPointLightSelectedCount++] = exteriorPointLightNearestCandidates[i];
                exteriorPointLightNearestCandidates[i] = null;
            }

            PublishExteriorPointLightShaderSelection();
        }

        private static bool PublishExteriorPointLightShaderSelection()
        {
            if (PortableRuntimeV2.PortableRuntimeV2ExteriorStreetLightModes.IsDistanceAnglePayloadOwner)
                return false;

            int count;
            if (IsExteriorPointLightShaderPayloadUnchanged(out count))
            {
                SetExteriorPointLightShaderCount(count);
                return false;
            }

            // The cached arrays are also the last published payload. Mark them
            // invalid before modifying them so any interrupted publication is
            // retried on the next selection pass.
            exteriorPointLightShaderPayloadArraysValid = false;
            count = BuildExteriorPointLightShaderSelectionPayload(
                exteriorPointLightShaderPositionRanges,
                exteriorPointLightShaderColors);

            if (count <= 0)
            {
                SetExteriorPointLightShaderCount(0);
                return false;
            }

            Shader.SetGlobalVectorArray(exteriorPointLightShaderPositionRangeId, exteriorPointLightShaderPositionRanges);
            Shader.SetGlobalVectorArray(exteriorPointLightShaderColorId, exteriorPointLightShaderColors);
            exteriorPointLightShaderPayloadArraysValid = true;
            SetExteriorPointLightShaderCount(count);
            return true;
        }

        internal static bool PublishExteriorPointLightShaderPayloadIfChanged(
            Vector4[] positionRanges,
            Vector4[] colors,
            int count)
        {
            if (positionRanges == null || colors == null ||
                positionRanges.Length < ExteriorPointLightProductionCap ||
                colors.Length < ExteriorPointLightProductionCap)
                return false;

            count = Mathf.Clamp(count, 0, ExteriorPointLightProductionCap);
            if (count == 0)
            {
                SetExteriorPointLightShaderCount(0);
                return false;
            }

            bool unchanged = exteriorPointLightShaderPayloadArraysValid;
            for (int i = 0; i < ExteriorPointLightProductionCap; i++)
            {
                Vector4 positionRange = i < count ? positionRanges[i] : Vector4.zero;
                Vector4 color = i < count ? colors[i] : Vector4.zero;
                if (unchanged &&
                    (!AreExteriorPointLightShaderVectorsEqual(
                         exteriorPointLightShaderPositionRanges[i], positionRange) ||
                     !AreExteriorPointLightShaderVectorsEqual(
                         exteriorPointLightShaderColors[i], color)))
                    unchanged = false;
            }

            if (unchanged)
            {
                SetExteriorPointLightShaderCount(count);
                return false;
            }

            exteriorPointLightShaderPayloadArraysValid = false;
            for (int i = 0; i < ExteriorPointLightProductionCap; i++)
            {
                exteriorPointLightShaderPositionRanges[i] =
                    i < count ? positionRanges[i] : Vector4.zero;
                exteriorPointLightShaderColors[i] =
                    i < count ? colors[i] : Vector4.zero;
            }

            Shader.SetGlobalVectorArray(
                exteriorPointLightShaderPositionRangeId,
                exteriorPointLightShaderPositionRanges);
            Shader.SetGlobalVectorArray(
                exteriorPointLightShaderColorId,
                exteriorPointLightShaderColors);
            exteriorPointLightShaderPayloadArraysValid = true;
            SetExteriorPointLightShaderCount(count);
            return true;
        }

        private static bool IsExteriorPointLightShaderPayloadUnchanged(out int count)
        {
            count = 0;
            bool unchanged = exteriorPointLightShaderPayloadArraysValid;
            int selectedCount = Mathf.Min(exteriorPointLightSelectedCount, ExteriorPointLightProductionCap);

            for (int i = 0; i < selectedCount; i++)
            {
                DaggerfallLight selected = exteriorPointLightSelected[i];
                Light light = selected != null ? selected.myLight : null;
                Vector4 positionRange;
                Vector4 color;
                if (!TryBuildExteriorPointLightShaderPayloadEntry(
                    light, selected, out positionRange, out color))
                    continue;

                if (unchanged &&
                    (count >= ExteriorPointLightProductionCap ||
                     !AreExteriorPointLightShaderVectorsEqual(
                         exteriorPointLightShaderPositionRanges[count], positionRange) ||
                     !AreExteriorPointLightShaderVectorsEqual(
                         exteriorPointLightShaderColors[count], color)))
                    unchanged = false;

                count++;
            }

            // A zero count makes all array entries unreachable in the shader.
            // Keep the known global arrays intact; the next positive payload
            // compares against them or republishes if invalidated.
            if (count == 0)
                return true;

            if (unchanged)
            {
                for (int i = count; i < ExteriorPointLightProductionCap; i++)
                {
                    if (!AreExteriorPointLightShaderVectorsEqual(
                            exteriorPointLightShaderPositionRanges[i], Vector4.zero) ||
                        !AreExteriorPointLightShaderVectorsEqual(
                            exteriorPointLightShaderColors[i], Vector4.zero))
                    {
                        unchanged = false;
                        break;
                    }
                }
            }

            return unchanged;
        }

        private static int BuildExteriorPointLightShaderSelectionPayload(
            Vector4[] positionRanges,
            Vector4[] colors)
        {
            for (int i = 0; i < ExteriorPointLightProductionCap; i++)
            {
                positionRanges[i] = Vector4.zero;
                colors[i] = Vector4.zero;
            }

            int selectedCount = Mathf.Min(exteriorPointLightSelectedCount, ExteriorPointLightProductionCap);
            int written = 0;
            for (int i = 0; i < selectedCount; i++)
            {
                DaggerfallLight selected = exteriorPointLightSelected[i];
                Light light = selected != null ? selected.myLight : null;
                Vector4 positionRange;
                Vector4 color;
                if (!TryBuildExteriorPointLightShaderPayloadEntry(
                    light, selected, out positionRange, out color))
                    continue;

                positionRanges[written] = positionRange;
                colors[written] = color;
                written++;
            }

            return written;
        }

        internal static int BuildExteriorPointLightShaderPayload(
            Light[] lights,
            int lightCount,
            Vector4[] positionRanges,
            Vector4[] colors)
        {
            if (positionRanges == null || colors == null ||
                positionRanges.Length < ExteriorPointLightProductionCap ||
                colors.Length < ExteriorPointLightProductionCap)
                throw new ArgumentException("Exterior point-light shader buffers must hold the production cap.");

            for (int i = 0; i < ExteriorPointLightProductionCap; i++)
            {
                positionRanges[i] = Vector4.zero;
                colors[i] = Vector4.zero;
            }

            if (lights == null || lightCount <= 0)
                return 0;

            int count = Mathf.Min(lightCount, Mathf.Min(lights.Length, ExteriorPointLightProductionCap));
            int written = 0;
            for (int i = 0; i < count; i++)
            {
                Light light = lights[i];
                DaggerfallLight daggerfallLight = light != null ? light.GetComponent<DaggerfallLight>() : null;
                Vector4 positionRange;
                Vector4 color;
                if (!TryBuildExteriorPointLightShaderPayloadEntry(
                    light, daggerfallLight, out positionRange, out color))
                    continue;

                positionRanges[written] = positionRange;
                colors[written] = color;
                written++;
            }

            return written;
        }

        private static bool TryBuildExteriorPointLightShaderPayloadEntry(
            Light light,
            DaggerfallLight daggerfallLight,
            out Vector4 positionRange,
            out Vector4 colorRange)
        {
            positionRange = Vector4.zero;
            colorRange = Vector4.zero;
            if (light == null || light.type != LightType.Point)
                return false;

            Vector3 position = light.transform.position;
            float range = light.range;
            if (!IsFiniteVector(position) || float.IsNaN(range) || float.IsInfinity(range) || range <= 0f)
                return false;

            float rangeSquared = range * range;
            if (float.IsNaN(rangeSquared) || float.IsInfinity(rangeSquared))
                return false;

            Color color = light.color * light.intensity;
            // Keep the spatial cutoff at the stable maximum range while the
            // live animated range continues to control Unity's attenuation.
            // A per-vertex cutoff at the animated range makes coarse terrain
            // and combined-model triangles pop as the lamp flickers.
            float spatialRange = range;
            if (daggerfallLight != null && daggerfallLight.Animate &&
                daggerfallLight.startRange > 0f &&
                !float.IsNaN(daggerfallLight.startRange) &&
                !float.IsInfinity(daggerfallLight.startRange))
                spatialRange = Mathf.Max(range, daggerfallLight.startRange);

            positionRange = new Vector4(position.x, position.y, position.z, spatialRange);
            // Alpha carries the animated range used for quadratic attenuation.
            colorRange = new Vector4(color.r, color.g, color.b, range);
            return true;
        }

        private static bool AreExteriorPointLightShaderVectorsEqual(Vector4 left, Vector4 right)
        {
            return left.x.Equals(right.x) && left.y.Equals(right.y) &&
                left.z.Equals(right.z) && left.w.Equals(right.w);
        }

        private static void SetExteriorPointLightShaderCount(int count)
        {
            count = Mathf.Clamp(count, 0, ExteriorPointLightProductionCap);
            if (exteriorPointLightShaderPublishedCount == count)
                return;

            Shader.SetGlobalInt(exteriorPointLightShaderCountId, count);
            exteriorPointLightShaderPublishedCount = count;
        }

        private static void ClearExteriorPointLightShaderSelection()
        {
            if (PortableRuntimeV2.PortableRuntimeV2ExteriorStreetLightModes.IsDistanceAnglePayloadOwner)
                return;

            SetExteriorPointLightShaderCount(0);
        }

        // Runtime city-light diagnostics publish their own payload while their
        // opt-in mode is active. Force the stock selector to republish when it
        // is restored, even when the previous and next payload counts match.
        internal static void InvalidateExteriorPointLightShaderPublication()
        {
            exteriorPointLightShaderPublishedCount = -1;
            exteriorPointLightShaderPayloadArraysValid = false;
            exteriorPointLightSelectionFrame = -1;
            exteriorPointLightFrustumFrame = -1;
        }

        private bool TryGetExteriorLocationPointLight(out Light light)
        {
            if (myLight == null)
                myLight = GetComponent<Light>();

            light = myLight;
            if (light == null || InteriorLight || !isActiveAndEnabled || !gameObject.activeInHierarchy)
                return false;

            if (!exteriorLocationLightCached)
            {
                isExteriorLocationLight = GetComponentInParent<DaggerfallLocation>() != null;
                exteriorLocationLightCached = true;
            }

            return isExteriorLocationLight && light.type == LightType.Point;
        }

        private static bool IsExteriorPointLightSelected(DaggerfallLight candidate)
        {
            for (int i = 0; i < exteriorPointLightSelectedCount; i++)
            {
                if (exteriorPointLightSelected[i] == candidate)
                    return true;
            }

            return false;
        }

        internal static void InsertNearestExteriorPointLightCandidate(
            DaggerfallLight candidate,
            float distanceSquared,
            DaggerfallLight[] candidates,
            float[] distancesSquared,
            ref int candidateCount,
            int limit)
        {
            if (candidate == null || candidates == null || distancesSquared == null ||
                limit <= 0 || candidates.Length < limit || distancesSquared.Length < limit ||
                float.IsNaN(distanceSquared) || float.IsInfinity(distanceSquared))
                return;

            for (int i = 0; i < candidateCount; i++)
            {
                if (candidates[i] == candidate)
                    return;
            }

            int insertAt;
            if (candidateCount < limit)
                insertAt = candidateCount++;
            else
            {
                if (distanceSquared >= distancesSquared[candidateCount - 1])
                    return;
                insertAt = candidateCount - 1;
            }

            while (insertAt > 0 && distanceSquared < distancesSquared[insertAt - 1])
            {
                candidates[insertAt] = candidates[insertAt - 1];
                distancesSquared[insertAt] = distancesSquared[insertAt - 1];
                insertAt--;
            }

            candidates[insertAt] = candidate;
            distancesSquared[insertAt] = distanceSquared;
        }

        private static bool IsFiniteVector(Vector3 value)
        {
            return !float.IsNaN(value.x) && !float.IsInfinity(value.x) &&
                !float.IsNaN(value.y) && !float.IsInfinity(value.y) &&
                !float.IsNaN(value.z) && !float.IsInfinity(value.z);
        }

#if UNITY_EDITOR
        private static bool IsExteriorPointLightInQualificationTargetSet(Light light)
        {
            if (light == null || exteriorPointLightQualificationTargetSet == null)
                return false;

            for (int i = 0; i < exteriorPointLightQualificationTargetSet.Length; i++)
            {
                if (exteriorPointLightQualificationTargetSet[i] == light)
                    return true;
            }

            return false;
        }
#endif

        private bool IsExteriorPointLightRelevantToCamera(Light light)
        {
            if (light == null)
            {
                exteriorLightOutsideFrustumFrames = 0;
                return true;
            }

            if (!TryGetExteriorPointLightCameraFrustum())
            {
                exteriorLightOutsideFrustumFrames = 0;
                return true;
            }

            bool intersects = IsSphereWithinExpandedFrustum(
                exteriorPointLightFrustumPlanes,
                light.transform.position,
                light.range,
                ExteriorPointLightFrustumMargin);

            return ShouldRetainExteriorPointLightAfterFrustumMiss(
                intersects,
                light.enabled,
                ref exteriorLightOutsideFrustumFrames);
        }

        private static bool TryGetExteriorPointLightCameraFrustum()
        {
            int frame = Time.frameCount;
            if (exteriorPointLightFrustumFrame != frame)
            {
                exteriorPointLightFrustumFrame = frame;
                exteriorPointLightFrustumCamera = Camera.main;
                exteriorPointLightFrustumValid = false;

                Camera camera = exteriorPointLightFrustumCamera;
                if (camera != null && camera.isActiveAndEnabled && camera.gameObject.activeInHierarchy)
                {
                    try
                    {
                        GeometryUtility.CalculateFrustumPlanes(camera, exteriorPointLightFrustumPlanes);
                        exteriorPointLightFrustumValid = AreExteriorPointLightFrustumPlanesFinite(
                            exteriorPointLightFrustumPlanes);
                    }
                    catch
                    {
                        // An uncertain camera/frustum state must keep the stock light enabled.
                        exteriorPointLightFrustumValid = false;
                    }
                }
            }

            return exteriorPointLightFrustumValid &&
                exteriorPointLightFrustumCamera != null &&
                exteriorPointLightFrustumCamera.isActiveAndEnabled;
        }

        private static bool AreExteriorPointLightFrustumPlanesFinite(Plane[] planes)
        {
            if (planes == null || planes.Length < 6)
                return false;

            for (int i = 0; i < 6; i++)
            {
                Vector3 normal = planes[i].normal;
                float distance = planes[i].distance;
                if (normal.sqrMagnitude < 0.5f ||
                    float.IsNaN(normal.x) || float.IsInfinity(normal.x) ||
                    float.IsNaN(normal.y) || float.IsInfinity(normal.y) ||
                    float.IsNaN(normal.z) || float.IsInfinity(normal.z) ||
                    float.IsNaN(distance) || float.IsInfinity(distance))
                    return false;
            }

            return true;
        }

        internal static bool IsSphereWithinExpandedFrustum(
            Plane[] planes,
            Vector3 center,
            float radius,
            float margin)
        {
            if (planes == null || planes.Length < 6 ||
                float.IsNaN(center.x) || float.IsInfinity(center.x) ||
                float.IsNaN(center.y) || float.IsInfinity(center.y) ||
                float.IsNaN(center.z) || float.IsInfinity(center.z) ||
                float.IsNaN(radius) || float.IsInfinity(radius) ||
                float.IsNaN(margin) || float.IsInfinity(margin))
                return true;

            float expandedRadius = Mathf.Max(0f, radius) + Mathf.Max(0f, margin);
            for (int i = 0; i < 6; i++)
            {
                float distance = planes[i].GetDistanceToPoint(center);
                if (float.IsNaN(distance) || float.IsInfinity(distance))
                    return true;
                if (distance < -expandedRadius)
                    return false;
            }

            return true;
        }

        internal static bool ShouldRetainExteriorPointLightAfterFrustumMiss(
            bool intersectsFrustum,
            bool lightCurrentlyEnabled,
            ref int consecutiveOutsideFrames)
        {
            if (intersectsFrustum)
            {
                consecutiveOutsideFrames = 0;
                return true;
            }

            if (!lightCurrentlyEnabled)
            {
                consecutiveOutsideFrames = 0;
                return false;
            }

            if (consecutiveOutsideFrames < ExteriorPointLightRetirementHysteresisFrames)
            {
                consecutiveOutsideFrames++;
                return true;
            }

            consecutiveOutsideFrames = 0;
            return false;
        }

        #region Private Methods

        private static int animationCapState = -1;
        private static float animationCap = 4f;

        /// <summary>
        /// Update rate for the flicker, capped by DFU_LIGHT_ANIM_HZ (4 Hz by
        /// default). The authored rate is per-light and usually 12 Hz; the cap
        /// exists because the writes, not the flicker, are what cost frames.
        /// </summary>
        private static float AnimationRate(float authored)
        {
            if (animationCapState < 0)
            {
                animationCapState = 1;
                float value;
                string raw = System.Environment.GetEnvironmentVariable("DFU_LIGHT_ANIM_HZ");
                if (!string.IsNullOrEmpty(raw) &&
                    float.TryParse(raw, System.Globalization.NumberStyles.Float,
                        System.Globalization.CultureInfo.InvariantCulture, out value) &&
                    value >= 1f && value <= 60f)
                    animationCap = value;
            }
            if (authored <= 0f)
                return animationCap;
            return authored < animationCap ? authored : animationCap;
        }

        IEnumerator AnimateLight()
        {            startRange = myLight.range;

            while (Animate)
            {
#if PORTABLE_RUNTIME_V2_DIAGNOSTIC_TOOLBOX
                bool suppressAnimation = DaggerfallWorkshop.PortableRuntimeV2.PortableRuntimeV2DiagnosticToolbox.ShouldSuppress(
                    DaggerfallWorkshop.PortableRuntimeV2.PortableRuntimeV2ToolboxFeature.DaggerfallLightUpdates,
                    this,
                    DaggerfallWorkshop.PortableRuntimeV2.PortableRuntimeV2ToolboxLocality.DungeonLights);
                if (!suppressAnimation)
                {
#endif
                if (stepping)
                {
                    if (targetRange <= myLight.range)
                    {
                        myLight.range -= Speed;
                        if (myLight.range <= targetRange)
                            stepping = false;
                    }
                    else
                    {
                        myLight.range += Speed;
                        if (myLight.range >= targetRange)
                            stepping = false;
                    }
                }
                else
                {
                    // Start a new cycle
                    targetRange = UnityEngine.Random.Range(startRange - Variance, startRange);
                    stepping = true;
                }
#if PORTABLE_RUNTIME_V2_DIAGNOSTIC_TOOLBOX
                }
#endif

                // A dungeon holds ~70 flickering lights; at the authored 12 Hz
                // that is hundreds of range writes per second, and every write
                // makes Unity re-evaluate which renderers that light touches and
                // therefore how they batch - the draw count breathes dungeon-wide
                // because of it. Capping the rate keeps the flicker (it is slow
                // anyway) and cuts the churn by the same factor.
                yield return new WaitForSeconds(1f / AnimationRate(FramesPerSecond));
            }

            myLight.range = startRange;
        }

        private bool ReadyCheck()
        {
            // Ensure we have a DaggerfallUnity reference
            if (dfUnity == null)
            {
                dfUnity = DaggerfallUnity.Instance;

                // Force first update to set lights
                lastCityLightsFlag = !dfUnity.WorldTime.Now.IsCityLightsOn;
                lastRK3326ProfileActive = !PortableRuntimeV2RK3326Profile.IsActive;
            }

            // Do nothing if DaggerfallUnity not ready
            if (!dfUnity.IsReady)
            {
                DaggerfallUnity.LogMessage("DaggerfallLight: DaggerfallUnity component is not ready. Have you set your Arena2 path?");
                return false;
            }

            // Must have a light component added
            if (!myLight)
                return false;

            return true;
        }

        #endregion
    }
}
