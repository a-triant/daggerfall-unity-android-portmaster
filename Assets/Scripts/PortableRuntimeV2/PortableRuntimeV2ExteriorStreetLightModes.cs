using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System.Text;
using DaggerfallWorkshop.Game;
using UnityEngine;
using UnityEngine.SceneManagement;
using Wenzil.Console;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    /// <summary>
    /// Session-only street-light variants for one-build device qualification.
    /// BASELINE is the shipping default. The command does not write settings or saves.
    /// </summary>
    public enum PortableRuntimeV2ExteriorStreetLightMode
    {
        BASELINE,
        DISTANT,
        OPTIMIZED,
        LIGHTS_ONLY,
        SHADER_ONLY,
        OFF,
    }

    [DefaultExecutionOrder(-100)]
    internal sealed class PortableRuntimeV2ExteriorStreetLightModes : MonoBehaviour
    {
        private const int LightCap = 12;
        private const float FrustumMargin = 2f;
        private const float CameraSettleSeconds = 0.30f;
        private const float CameraAnchorMoveMeters = 1.5f;
        private const float CameraAnchorTurnDegrees = 12f;
        private const float CameraPositionMotionMeters = 0.02f;
        private const float CameraRotationMotionDegrees = 0.15f;
        private const float ProbeIntervalSeconds = 0.12f;
        private const float FadeSeconds = 0.24f;
        private const float TerrainSeparationMargin = 1.5f;
        private const int ExitFrustumHysteresisFrames = 12;
        private const int SphereProbeCount = 5;
        private const float DistanceAngleNearInfluenceMeters = 20f;
        private const float DistanceAngleEnterInfluenceMeters = 60f;
        private const float DistanceAngleExitInfluenceMeters = 70f;
        private const float DistanceAngleEnterHalfSectorDegrees = 60f;
        private const float DistanceAngleExitHalfSectorDegrees = 75f;
        private const float DistanceAngleRefreshSeconds = 0.10f;
        private const float DistanceAnglePositionThresholdMeters = 0.15f;
        private const float DistanceAngleRotationThresholdDegrees = 2f;

        private static readonly int PositionRangeId = Shader.PropertyToID(
            "_PortableRuntimeV2ExteriorCityPointLightPositionRange");
        private static readonly int ColorId = Shader.PropertyToID(
            "_PortableRuntimeV2ExteriorCityPointLightColor");
        private static readonly int CountId = Shader.PropertyToID(
            "_PortableRuntimeV2ExteriorCityPointLightCount");
        private static readonly int UseLocalPayloadId = Shader.PropertyToID(
            "_PortableRuntimeV2ExteriorCityPointLightUseLocalPayload");
        private static readonly int LocalPayloadCountId = Shader.PropertyToID(
            "_PortableRuntimeV2ExteriorCityPointLightLocalCount");
        private static readonly int LocalPayloadIndicesId = Shader.PropertyToID(
            "_PortableRuntimeV2ExteriorCityPointLightLocalIndices");
        private static readonly int SkipDuplicateNativeCityLightWorkId = Shader.PropertyToID(
            "_PortableRuntimeV2SkipDuplicateNativeCityLightWork");
        private static readonly int CityLightEvalCapId = Shader.PropertyToID(
            "_PortableRuntimeV2CityLightEvalCap");
        private static readonly int TerrainCityLightEvalCapId = Shader.PropertyToID(
            "_PortableRuntimeV2TerrainCityLightEvalCap");
        private static readonly Plane[] FrustumPlanes = new Plane[6];
        private static readonly RaycastHit[] RayHits = new RaycastHit[16];
        private static readonly Vector4[] PositionRanges = new Vector4[LightCap];
        private static readonly Vector4[] Colors = new Vector4[LightCap];
        private static readonly FieldInfo StartRangeField = typeof(DaggerfallLight).GetField(
            "startRange", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly HashSet<string> CityLightShaderNames = new HashSet<string>(StringComparer.Ordinal)
        {
            "Portable Runtime V2/RK3326/CombinedModels Array",
            "Portable Runtime V2/RK3326/RDB Action Array",
            "Portable Runtime V2/RK3326/Billboard",
            "Portable Runtime V2/RK3326/Default",
            "Portable Runtime V2/RK3326/ExteriorH1Opaque",
            "Portable Runtime V2/RK3326/SimpleBillboard",
            "Portable Runtime V2/RK3326/StageDAtlas",
            "Portable Runtime V2/RK3326/TerrainAlbedo",
        };

        private static PortableRuntimeV2ExteriorStreetLightModes instance;
        private static PortableRuntimeV2ExteriorStreetLightMode currentMode =
            PortableRuntimeV2ExteriorStreetLightMode.BASELINE;
        private static bool skipDuplicateNativeCityLightWork;
        private static bool productionDefaultResolved;
        private static bool diagnosticModeForced;

#if UNITY_EDITOR || DEVELOPMENT_BUILD || PORTABLE_RUNTIME_V2_ISOLATION
        internal static string GetDiagnosticModeLabel()
        {
            switch (currentMode)
            {
                case PortableRuntimeV2ExteriorStreetLightMode.BASELINE:
                    return "A NORMAL";
                case PortableRuntimeV2ExteriorStreetLightMode.SHADER_ONLY:
                    return "B V2 ONLY";
                case PortableRuntimeV2ExteriorStreetLightMode.OFF:
                    return "C CITY LIGHTS OFF";
                default:
                    return currentMode.ToString();
            }
        }

        internal static bool CycleDiagnosticMode(out string error)
        {
            error = null;
            if (!Application.isPlaying)
            {
                error = "City-light diagnostic cycling requires Play Mode.";
                return false;
            }

            EnsureInstance();
            if (instance == null)
            {
                error = "City-light diagnostic owner is unavailable.";
                return false;
            }

            PortableRuntimeV2ExteriorStreetLightMode next =
                PortableRuntimeV2SteadyStateIsolationPolicy.NextCityLightingMode(currentMode);
            instance.SetMode(next);
            return currentMode == next;
        }
#endif

        internal static PortableRuntimeV2ExteriorStreetLightMode GetProductionDefaultMode(
            bool rk3326ProfileActive)
        {
            return rk3326ProfileActive
                ? PortableRuntimeV2ExteriorStreetLightMode.DISTANT
                : PortableRuntimeV2ExteriorStreetLightMode.BASELINE;
        }

        internal static bool IsDistanceAnglePayloadOwner
        {
            get
            {
                return currentMode == PortableRuntimeV2ExteriorStreetLightMode.DISTANT &&
                    instance != null && instance.isActiveAndEnabled;
            }
        }

        private readonly List<StreetLightCandidate> candidates = new List<StreetLightCandidate>(256);
        private readonly Dictionary<int, StreetLightCandidate> candidatesById =
            new Dictionary<int, StreetLightCandidate>(256);
        private readonly List<LocalizedShaderTarget> localizedTargets =
            new List<LocalizedShaderTarget>(128);
        private readonly Dictionary<int, LocalizedShaderTarget> localizedTargetsById =
            new Dictionary<int, LocalizedShaderTarget>(128);
        private readonly Slot[] slots = new Slot[LightCap];
        private readonly List<StreetLightCandidate> desired = new List<StreetLightCandidate>(LightCap);
        private readonly HashSet<int> seenCandidateIds = new HashSet<int>();
        private readonly HashSet<int> seenLocalizedTargetIds = new HashSet<int>();

        private Camera mainCamera;
        private GameManager gameManager;
        private bool initialCameraSample;
        private Vector3 lastObservedCameraPosition;
        private Quaternion lastObservedCameraRotation;
        private Vector3 viewAnchorPosition;
        private Quaternion viewAnchorRotation;
        private float lastCameraMotionTime;
        private float nextProbeTime;
        private float nextRegistryRefreshTime;
        private float nextLocalizedTargetRefreshTime;
        private float nextDistanceAngleSelectionTime;
        private Vector3 lastDistanceAnglePlayerPosition;
        private Vector3 lastDistanceAngleCameraPosition;
        private Quaternion lastDistanceAngleCameraRotation;
        private bool distanceAnglePoseInitialized;
        private bool distanceAngleSelectionDirty = true;
        private int viewGeneration = 1;
        private int payloadCount;
        private int probeCount;
        private int raycastCount;
        private double probeElapsedMilliseconds;
        private string lastProbeSummary = "none";
        private int distanceAngleSelectionRefreshes;
        private int distanceAngleCandidateEvaluations;
        private int distanceAngleNearEligible;
        private int distanceAngleExtendedEligible;
        private int distanceAngleDistanceRejected;
        private int distanceAngleAngleRejected;
        private double distanceAngleSelectionElapsedMilliseconds;
        private bool onPreCullRegistered;
        private bool localizedAssignmentsDirty = true;
        private int localPayloadTargetCount;
        private int localPayloadEntryCount;
        private int localPayloadMaximumPerTarget;
        private int localPayloadZeroTargetCount;
        private int localPayloadFallbackCount;
        private int localizedTargetCount;
        private string localizedPayloadError = string.Empty;

        private void Awake()
        {
            if (instance != null && instance != this)
            {
                Destroy(gameObject);
                return;
            }

            instance = this;
            Shader.SetGlobalInt(
                SkipDuplicateNativeCityLightWorkId,
                skipDuplicateNativeCityLightWork ? 1 : 0);
            ApplyNativeLightPolicy();
            ApplyCityLightEvalCap();
            DontDestroyOnLoad(gameObject);
        }

        private static bool modeOverrideApplied;

        /// <summary>
        /// Bounded A/B hook: DFU_CITY_LIGHT_MODE selects the production mode for
        /// one launch without a diagnostic build. Unknown values keep the default.
        /// </summary>
        private static PortableRuntimeV2ExteriorStreetLightMode ReadModeOverride(
            PortableRuntimeV2ExteriorStreetLightMode fallback)
        {
            modeOverrideApplied = false;
            string raw = Environment.GetEnvironmentVariable("DFU_CITY_LIGHT_MODE");
            if (string.IsNullOrEmpty(raw))
                return fallback;

            PortableRuntimeV2ExteriorStreetLightMode parsed;
            switch (raw.Trim().ToLowerInvariant())
            {
                case "distant":
                    parsed = PortableRuntimeV2ExteriorStreetLightMode.DISTANT;
                    break;
                case "shaderonly":
                    parsed = PortableRuntimeV2ExteriorStreetLightMode.SHADER_ONLY;
                    break;
                case "lightsonly":
                    parsed = PortableRuntimeV2ExteriorStreetLightMode.LIGHTS_ONLY;
                    break;
                case "off":
                    parsed = PortableRuntimeV2ExteriorStreetLightMode.OFF;
                    break;
                case "baseline":
                    parsed = PortableRuntimeV2ExteriorStreetLightMode.BASELINE;
                    break;
                default:
                    return fallback;
            }

            modeOverrideApplied = true;
            return parsed;
        }

        /// <summary>
        /// Compact state for the periodic FPS log: exact payload lamp count,
        /// night gate, applied evaluation cap and selector cost.
        /// </summary>
        internal static string DiagnosticSummary
        {
            get
            {
                int lamps = 0;
                double selectionMs = 0.0;
                string mode = "none";
                if (instance != null)
                {
                    lamps = instance.payloadCount;
                    selectionMs = instance.distanceAngleSelectionElapsedMilliseconds;
                    mode = currentMode.ToString();
                }

                int night = 0;
                if (DaggerfallUnity.Instance != null && DaggerfallUnity.Instance.IsReady &&
                    DaggerfallUnity.Instance.WorldTime.Now.IsCityLightsOn)
                    night = 1;

                int cap = Shader.GetGlobalInt(CityLightEvalCapId);
                return "lamps=" + lamps.ToString(CultureInfo.InvariantCulture) +
                       " night=" + night.ToString(CultureInfo.InvariantCulture) +
                       " cap=" + cap.ToString(CultureInfo.InvariantCulture) +
                       " lm=" + mode +
                       " selMs=" + selectionMs.ToString("F1", CultureInfo.InvariantCulture);
            }
        }

        private static bool nativeCityLightsDisabled;

        /// <summary>
        /// DFU_CITY_LIGHT_NATIVE=0 keeps the city-light payload but disables the
        /// redundant Unity Light components, so renderers stop binding the
        /// VERTEXLIGHT_ON variant that evaluates four native lights per vertex.
        /// </summary>
        private static void ApplyNativeLightPolicy()
        {
            string raw = Environment.GetEnvironmentVariable("DFU_CITY_LIGHT_NATIVE");
            string value = string.IsNullOrEmpty(raw) ? string.Empty : raw.Trim().ToLowerInvariant();
            // Production default: the city-light payload is authoritative, so the
            // redundant Unity Light components stay disabled. That removes the
            // VERTEXLIGHT_ON variant (four native lights and the payload dedupe
            // scans per vertex) and measured 48.8 -> 45.0 ms at the Wayrest pose
            // with an identical payload of eight lamps.
            nativeCityLightsDisabled = value != "1" && value != "on" && value != "true";
            UnityEngine.Debug.Log("[PRV2 LIGHTS] native=" +
                (nativeCityLightsDisabled ? "off" : "on") +
                " source=" + (string.IsNullOrEmpty(raw) ? "default" : "env"));
        }

        private static void ApplyCityLightEvalCap()
        {
            int cap = 12;
            string raw = Environment.GetEnvironmentVariable("DFU_CITY_LIGHT_EVAL_CAP");
            int parsed;
            if (!string.IsNullOrEmpty(raw) && int.TryParse(raw, out parsed))
                cap = Mathf.Clamp(parsed, 0, 12);
            Shader.SetGlobalInt(CityLightEvalCapId, cap);

            int terrainCap = 12;
            string terrainRaw = Environment.GetEnvironmentVariable("DFU_CITY_LIGHT_TERRAIN_CAP");
            if (!string.IsNullOrEmpty(terrainRaw) && int.TryParse(terrainRaw, out parsed))
                terrainCap = Mathf.Clamp(parsed, 0, 12);
            Shader.SetGlobalInt(TerrainCityLightEvalCapId, terrainCap);

            UnityEngine.Debug.Log("[PRV2 LIGHTS] eval cap=" + cap.ToString(CultureInfo.InvariantCulture) +
                " terrain=" + terrainCap.ToString(CultureInfo.InvariantCulture) +
                " native=" + (nativeCityLightsDisabled ? "off" : "on") +
                " source=" + (string.IsNullOrEmpty(raw) ? "default" : "env"));
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD || PORTABLE_RUNTIME_V2_SESSION_AUTOMATION
        private static float nextDiagnosticFilePoll;
        private static int appliedCap = -1;
        private static int appliedTerrainCap = -1;
        private static bool appliedDedupe;
        private static string appliedModeName = string.Empty;

        private static void PollDiagnosticFiles()
        {
            if (Time.unscaledTime < nextDiagnosticFilePoll)
                return;
            nextDiagnosticFilePoll = Time.unscaledTime + 5f;

            const string Dir = "/roms/ports/daggerfallunity_memcounters/diag";
            ApplyIntFile(Dir + "/cap", CityLightEvalCapId, ref appliedCap, "cap");
            ApplyIntFile(Dir + "/terrain-cap", TerrainCityLightEvalCapId,
                ref appliedTerrainCap, "terrain-cap");
            ApplyModeFile(Dir + "/mode");
            ApplyDedupeFile(Dir + "/dedupe");
        }

        private static bool TryReadInt(string path, out int value)
        {
            value = 0;
            try
            {
                if (!System.IO.File.Exists(path))
                    return false;
                string raw = System.IO.File.ReadAllText(path).Trim();
                return int.TryParse(raw, out value);
            }
            catch
            {
                return false;
            }
        }

        private static bool TryReadText(string path, out string value)
        {
            value = string.Empty;
            try
            {
                if (!System.IO.File.Exists(path))
                    return false;
                value = System.IO.File.ReadAllText(path).Trim();
                return value.Length > 0;
            }
            catch
            {
                return false;
            }
        }

        private static void ApplyIntFile(string path, int propertyId, ref int applied,
                                         string label)
        {
            int value;
            if (!TryReadInt(path, out value))
                return;
            value = Mathf.Clamp(value, 0, 12);
            if (value == applied)
                return;
            applied = value;
            Shader.SetGlobalInt(propertyId, value);
            UnityEngine.Debug.Log("[PRV2 LIGHTS] file " + label + "=" + value);
        }

        private static void ApplyModeFile(string path)
        {
            string value;
            if (!TryReadText(path, out value))
                return;
            string normalized = value.ToLowerInvariant();
            if (normalized == appliedModeName)
                return;
            appliedModeName = normalized;
            UnityEngine.Debug.Log("[PRV2 LIGHTS] file mode=" + normalized);
            ApplyDiagnosticModeName(normalized);
        }

        private static void ApplyDedupeFile(string path)
        {
            int value;
            if (!TryReadInt(path, out value))
                return;
            bool enabled = value != 0;
            if (enabled == appliedDedupe)
                return;
            appliedDedupe = enabled;
            EnsureInstance();
            if (instance != null)
                instance.SetSkipDuplicateNativeCityLightWork(enabled);
            UnityEngine.Debug.Log("[PRV2 LIGHTS] file dedupe=" + enabled);
        }
#endif

        internal static void ApplyDiagnosticModeName(string raw)
        {
            if (string.IsNullOrEmpty(raw))
                return;

            PortableRuntimeV2ExteriorStreetLightMode mode;
            if (!TryParseModeName(raw, out mode))
            {
                UnityEngine.Debug.Log("[PRV2 LIGHTS] mode=unknown value=" + raw);
                return;
            }

            EnsureInstance();
            if (instance == null)
            {
                UnityEngine.Debug.Log("[PRV2 LIGHTS] mode=no-manager value=" + raw);
                return;
            }

            instance.SetMode(mode);
            diagnosticModeForced = true;
            UnityEngine.Debug.Log("[PRV2 LIGHTS] mode=" + mode.ToString() +
                " source=env");
        }

        private static bool TryParseModeName(string raw,
                                             out PortableRuntimeV2ExteriorStreetLightMode mode)
        {
            switch (raw.Trim().ToLowerInvariant())
            {
                case "baseline": mode = PortableRuntimeV2ExteriorStreetLightMode.BASELINE; return true;
                case "distant": mode = PortableRuntimeV2ExteriorStreetLightMode.DISTANT; return true;
                case "optimized": mode = PortableRuntimeV2ExteriorStreetLightMode.OPTIMIZED; return true;
                case "lightsonly": mode = PortableRuntimeV2ExteriorStreetLightMode.LIGHTS_ONLY; return true;
                case "shaderonly": mode = PortableRuntimeV2ExteriorStreetLightMode.SHADER_ONLY; return true;
                case "off": mode = PortableRuntimeV2ExteriorStreetLightMode.OFF; return true;
                default: mode = PortableRuntimeV2ExteriorStreetLightMode.BASELINE; return false;
            }
        }

        private void OnEnable()
        {
            Camera.onPreCull += OnCameraPreCull;
            onPreCullRegistered = true;
        }

        private void OnDisable()
        {
            if (onPreCullRegistered)
                Camera.onPreCull -= OnCameraPreCull;
            onPreCullRegistered = false;
            SetSkipDuplicateNativeCityLightWork(false);
            if (currentMode != PortableRuntimeV2ExteriorStreetLightMode.BASELINE)
                RestoreBaselineState();
            currentMode = PortableRuntimeV2ExteriorStreetLightMode.BASELINE;
            productionDefaultResolved = false;
            if (instance == this)
                instance = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Bootstrap()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD || PORTABLE_RUNTIME_V2_ISOLATION
            if (!ConsoleCommandsDatabase.HasCommand("citylights"))
            {
                ConsoleCommandsDatabase.RegisterCommand(
                    "citylights",
                    "Switch the session exterior street-light diagnostic variant.",
                    "citylights <baseline|distant|optimized|lightsonly|shaderonly|off|dedupe|dedupeoff|status>",
                    ExecuteConsoleCommand);
            }
            EnsureInstance();
#else
            if (Application.platform == RuntimePlatform.Android)
                EnsureInstance();
#endif
        }

        private static void EnsureInstance()
        {
            if (instance != null)
                return;

            GameObject owner = new GameObject("Portable Runtime V2 Exterior Street-Light Modes");
            owner.hideFlags = HideFlags.DontSave;
            DontDestroyOnLoad(owner);
            instance = owner.AddComponent<PortableRuntimeV2ExteriorStreetLightModes>();
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD || PORTABLE_RUNTIME_V2_ISOLATION
        private static string ExecuteConsoleCommand(params string[] args)
        {
            EnsureInstance();
            if (args == null || args.Length == 0 ||
                string.Equals(args[0], "status", StringComparison.OrdinalIgnoreCase))
                return instance.GetStatus();

            if (string.Equals(args[0], "dedupe", StringComparison.OrdinalIgnoreCase))
            {
                instance.SetSkipDuplicateNativeCityLightWork(true);
                return instance.GetStatus();
            }

            if (string.Equals(args[0], "dedupeoff", StringComparison.OrdinalIgnoreCase))
            {
                instance.SetSkipDuplicateNativeCityLightWork(false);
                return instance.GetStatus();
            }

            PortableRuntimeV2ExteriorStreetLightMode requested;
            string requestedName = args[0].Trim().Replace('-', '_').Replace(' ', '_');
            if (string.Equals(requestedName, "lightsonly", StringComparison.OrdinalIgnoreCase))
                requestedName = "LIGHTS_ONLY";
            else if (string.Equals(requestedName, "shaderonly", StringComparison.OrdinalIgnoreCase))
                requestedName = "SHADER_ONLY";
            if (!Enum.TryParse(requestedName, true, out requested))
                return "Usage: citylights <baseline|distant|optimized|lightsonly|shaderonly|off|dedupe|dedupeoff|status>";

            instance.SetMode(requested);
            return instance.GetStatus();
        }
#endif

        private void SetMode(PortableRuntimeV2ExteriorStreetLightMode requested)
        {
            if (requested == PortableRuntimeV2ExteriorStreetLightMode.BASELINE || requested != currentMode)
                SetSkipDuplicateNativeCityLightWork(false);

            if (requested == currentMode)
                return;

            PortableRuntimeV2ExteriorStreetLightMode previous = currentMode;
            if (requested == PortableRuntimeV2ExteriorStreetLightMode.BASELINE)
            {
                RestoreBaselineState();
                currentMode = requested;
                DaggerfallLight.InvalidateExteriorPointLightShaderPublication();
                UnityEngine.Debug.Log("PORTABLE_RUNTIME_V2_CITY_LIGHTS transition from=" + previous +
                          " to=" + requested);
                return;
            }

            if (previous == PortableRuntimeV2ExteriorStreetLightMode.OPTIMIZED)
                RestoreLocalizedTargets();

            if (previous == PortableRuntimeV2ExteriorStreetLightMode.BASELINE ||
                previous == PortableRuntimeV2ExteriorStreetLightMode.OFF)
            {
                RefreshCandidateRegistry(true);
                ClearSlots();
                if (previous == PortableRuntimeV2ExteriorStreetLightMode.BASELINE)
                    SeedCurrentProductionSelection();
            }

            currentMode = requested;
            lastCameraMotionTime = Time.unscaledTime - CameraSettleSeconds;
            nextProbeTime = Time.unscaledTime;
            distanceAngleSelectionDirty = true;
            distanceAnglePoseInitialized = false;
            nextDistanceAngleSelectionTime = Time.unscaledTime;
            if (requested == PortableRuntimeV2ExteriorStreetLightMode.DISTANT)
            {
                distanceAngleSelectionRefreshes = 0;
                distanceAngleCandidateEvaluations = 0;
                distanceAngleNearEligible = 0;
                distanceAngleExtendedEligible = 0;
                distanceAngleDistanceRejected = 0;
                distanceAngleAngleRejected = 0;
                distanceAngleSelectionElapsedMilliseconds = 0.0;
                probeCount = 0;
                raycastCount = 0;
                probeElapsedMilliseconds = 0.0;
                lastProbeSummary = "not-used-by-distance-angle";
            }
            if (requested == PortableRuntimeV2ExteriorStreetLightMode.OFF)
                ClearSlots();
            if (requested == PortableRuntimeV2ExteriorStreetLightMode.OPTIMIZED)
            {
                RefreshLocalizedTargets(true);
                localizedAssignmentsDirty = true;
            }

            DaggerfallLight.InvalidateExteriorPointLightShaderPublication();
            UnityEngine.Debug.Log("PORTABLE_RUNTIME_V2_CITY_LIGHTS transition from=" + previous +
                      " to=" + requested);
        }

        private void SetSkipDuplicateNativeCityLightWork(bool enabled)
        {
            skipDuplicateNativeCityLightWork = enabled;
            Shader.SetGlobalInt(SkipDuplicateNativeCityLightWorkId, enabled ? 1 : 0);
        }

        private void RestoreBaselineState()
        {
            RestoreLocalizedTargets();
            RestoreOriginalIntensities();
            ClearSlots();
            ClearPayload();
        }

        private void Update()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD || PORTABLE_RUNTIME_V2_SESSION_AUTOMATION
            PollDiagnosticFiles();
#endif
#if !UNITY_EDITOR && !DEVELOPMENT_BUILD && !PORTABLE_RUNTIME_V2_ISOLATION
            if (!productionDefaultResolved && !diagnosticModeForced)
            {
                DaggerfallUnity productionDefaultDfu = DaggerfallUnity.Instance;
                if (productionDefaultDfu == null || !productionDefaultDfu.IsReady)
                    return;

                productionDefaultResolved = true;
                if (PortableRuntimeV2RK3326Profile.IsActive)
                {
                    PortableRuntimeV2ExteriorStreetLightMode selected =
                        ReadModeOverride(GetProductionDefaultMode(true));
                    SetMode(selected);
                    UnityEngine.Debug.Log("[PRV2 LIGHTS] mode=" + selected +
                        " source=" + (modeOverrideApplied ? "env" : "default"));
                }
            }
#endif

            if (currentMode == PortableRuntimeV2ExteriorStreetLightMode.BASELINE)
                return;

            if (Time.unscaledTime >= nextRegistryRefreshTime)
                RefreshCandidateRegistry(false);

            ResolveGameplayServices();
            if (currentMode == PortableRuntimeV2ExteriorStreetLightMode.OFF)
            {
                DisableAllCandidates();
                ClearPayload();
                return;
            }

            if (gameManager == null || mainCamera == null || DaggerfallUnity.Instance == null ||
                DaggerfallUnity.Instance.WorldTime == null)
            {
                ClearPayload();
                return;
            }

            DaggerfallUnity dfu = DaggerfallUnity.Instance;
            if (!dfu.Option_AutomateCityLights || !dfu.WorldTime.Now.IsCityLightsOn)
            {
                if (currentMode == PortableRuntimeV2ExteriorStreetLightMode.DISTANT)
                    distanceAngleSelectionDirty = true;
                FadeAllOut();
                AdvanceTransitions(Time.unscaledDeltaTime);
                ApplyModeLightIntensities();
                ClearPayload();
                return;
            }

            if (currentMode == PortableRuntimeV2ExteriorStreetLightMode.DISTANT)
            {
                UpdateDistanceAngleSelectionIfNeeded(mainCamera, gameManager);
            }
            else
            {
                UpdateCameraMotion(mainCamera);
                RefreshSelection(mainCamera, gameManager);
                if (currentMode == PortableRuntimeV2ExteriorStreetLightMode.OPTIMIZED &&
                    IsCameraSettled() && Time.unscaledTime >= nextProbeTime)
                {
                    ProbeOneUnknownCandidate(mainCamera);
                    nextProbeTime = Time.unscaledTime + ProbeIntervalSeconds;
                }
            }

            AdvanceTransitions(Time.unscaledDeltaTime);
            ApplyModeLightIntensities();
            if (currentMode == PortableRuntimeV2ExteriorStreetLightMode.LIGHTS_ONLY)
                ClearPayload();
            else if (currentMode == PortableRuntimeV2ExteriorStreetLightMode.OPTIMIZED)
                PublishOptimizedPayload();
            else
                PublishPayload();

        }

        private void ResolveGameplayServices()
        {
            gameManager = GameManager.Instance;
            mainCamera = gameManager == null ? null : gameManager.MainCamera;
        }

        private void OnCameraPreCull(Camera camera)
        {
            if (currentMode == PortableRuntimeV2ExteriorStreetLightMode.BASELINE ||
                camera == null || camera != mainCamera)
                return;

            if (currentMode == PortableRuntimeV2ExteriorStreetLightMode.OFF ||
                currentMode == PortableRuntimeV2ExteriorStreetLightMode.LIGHTS_ONLY)
                ClearPayload();
            else if (currentMode == PortableRuntimeV2ExteriorStreetLightMode.OPTIMIZED)
                PublishOptimizedPayload();
            else
                PublishPayload();
        }

        internal static bool TryGetLightEnabledState(Light light, out bool enabled)
        {
            enabled = false;
            if (currentMode == PortableRuntimeV2ExteriorStreetLightMode.BASELINE)
                return false;
            if (instance == null || light == null || light.type != LightType.Point)
                return false;

            if (!instance.candidatesById.ContainsKey(light.GetInstanceID()))
            {
                if (currentMode != PortableRuntimeV2ExteriorStreetLightMode.DISTANT)
                    return false;

                // Keep a newly streamed exterior light on its native state for
                // this frame, suppress nearest-selector fallback, and schedule
                // one prompt registry scan before the next frame's light updates.
                enabled = light.enabled;
                instance.nextRegistryRefreshTime = Time.unscaledTime;
                instance.distanceAngleSelectionDirty = true;
                return true;
            }

            if (currentMode == PortableRuntimeV2ExteriorStreetLightMode.OFF ||
                currentMode == PortableRuntimeV2ExteriorStreetLightMode.SHADER_ONLY)
                return true;

            // LIGHTS_ONLY is the native-lights control arm: it clears the payload,
            // so the Unity components must stay on regardless of the production
            // native-light policy.
            enabled = (currentMode == PortableRuntimeV2ExteriorStreetLightMode.LIGHTS_ONLY ||
                       !nativeCityLightsDisabled) &&
                      instance.GetSlotWeight(light) > 0.001f;
            return true;
        }

        private string GetStatus()
        {
            int selected = 0;
            int positiveWeight = 0;
            int liveEnabledExterior = 0;
            for (int i = 0; i < slots.Length; i++)
            {
                if (slots[i].Candidate == null)
                    continue;
                selected++;
                if (slots[i].Weight > 0.001f)
                    positiveWeight++;
            }
            for (int i = 0; i < candidates.Count; i++)
                if (candidates[i].Light != null && candidates[i].Light.enabled)
                    liveEnabledExterior++;

            int globalPayloadCount = Shader.GetGlobalInt(CountId);

            string status = string.Format(CultureInfo.InvariantCulture,
                "citylights mode={0}; scene={1}; enabledExterior={2}; slots={3}/12; enabledSelected={4}; shaderPayload={5}; localTargets={6}; localEntries={7}; localAvg={8:0.##}; localMax={9}; localZeroTargets={10}; localFallback={11}; terrainProbes={12}; rays={13}; probeCpuMs={14:0.###}; lastProbe={15}; localError={16}; duplicateNativeCityVertexWorkSkipped={17}",
                currentMode,
                SceneManager.GetActiveScene().name,
                liveEnabledExterior,
                selected,
                positiveWeight,
                currentMode == PortableRuntimeV2ExteriorStreetLightMode.OPTIMIZED
                    ? "slot-table/" + globalPayloadCount
                    : globalPayloadCount.ToString(CultureInfo.InvariantCulture),
                localPayloadTargetCount,
                localPayloadEntryCount,
                localPayloadTargetCount > 0 ? (double)localPayloadEntryCount / localPayloadTargetCount : 0.0,
                localPayloadMaximumPerTarget,
                localPayloadZeroTargetCount,
                localPayloadFallbackCount,
                probeCount,
                raycastCount,
                probeElapsedMilliseconds,
                lastProbeSummary,
                localizedPayloadError.Length == 0 ? "none" : localizedPayloadError,
                skipDuplicateNativeCityLightWork);

            if (currentMode != PortableRuntimeV2ExteriorStreetLightMode.DISTANT)
                return status;

            StringBuilder selectedSummary = new StringBuilder(256);
            bool first = true;
            for (int i = 0; i < slots.Length; i++)
            {
                StreetLightCandidate candidate = slots[i].Candidate;
                if (candidate == null)
                    continue;
                if (!first)
                    selectedSummary.Append('|');
                first = false;
                selectedSummary.Append(candidate.Light != null ? candidate.Light.name : "destroyed")
                    .Append(" dPlayer=").Append(candidate.PlayerDistance.ToString("0.0", CultureInfo.InvariantCulture))
                    .Append("m range=").Append(candidate.StableRange.ToString("0.0", CultureInfo.InvariantCulture))
                    .Append("m dot=").Append(candidate.DistanceAngleForwardDot.ToString("0.000", CultureInfo.InvariantCulture))
                    .Append(" zone=").Append(candidate.DistanceAngleNearZone ? "near" : "extended")
                    .Append(" weight=").Append(slots[i].Weight.ToString("0.00", CultureInfo.InvariantCulture))
                    .Append(" target=").Append(slots[i].Target.ToString("0", CultureInfo.InvariantCulture));
            }

            status += string.Format(CultureInfo.InvariantCulture,
                "; selector=range-envelope-near{0:0}-enter{1:0}-exit{2:0}m/{3:0}deg-entry/{4:0}deg-exit+range-angular-overlap; cadence<=100ms; evaluations={5}; candidateChecks={6}; near={7}; extended={8}; distanceReject={9}; angleReject={10}; selectorCpuMs={11:0.###}; rays=0; selected=[{12}]",
                DistanceAngleNearInfluenceMeters,
                DistanceAngleEnterInfluenceMeters,
                DistanceAngleExitInfluenceMeters,
                DistanceAngleEnterHalfSectorDegrees * 2f,
                DistanceAngleExitHalfSectorDegrees * 2f,
                distanceAngleSelectionRefreshes,
                distanceAngleCandidateEvaluations,
                distanceAngleNearEligible,
                distanceAngleExtendedEligible,
                distanceAngleDistanceRejected,
                distanceAngleAngleRejected,
                distanceAngleSelectionElapsedMilliseconds,
                selectedSummary);
            return status;
        }

        private void RefreshCandidateRegistry(bool force)
        {
            if (!force && Time.unscaledTime < nextRegistryRefreshTime)
                return;

            nextRegistryRefreshTime = Time.unscaledTime + 0.50f;
            bool registryChanged = false;
            seenCandidateIds.Clear();
            DaggerfallLight[] wrappers = FindObjectsOfType<DaggerfallLight>(true);
            for (int i = 0; i < wrappers.Length; i++)
            {
                DaggerfallLight wrapper = wrappers[i];
                if (wrapper == null || wrapper.InteriorLight || !wrapper.isActiveAndEnabled ||
                    wrapper.GetComponentInParent<DaggerfallLocation>() == null)
                    continue;

                Light light = wrapper.GetComponent<Light>();
                if (light == null || light.type != LightType.Point)
                    continue;

                int id = light.GetInstanceID();
                seenCandidateIds.Add(id);
                StreetLightCandidate candidate;
                if (!candidatesById.TryGetValue(id, out candidate))
                {
                    candidate = new StreetLightCandidate(wrapper, light);
                    candidatesById.Add(id, candidate);
                    candidates.Add(candidate);
                    localizedAssignmentsDirty = true;
                    registryChanged = true;
                }
                else
                {
                    float previousStableRange = candidate.StableRange;
                    candidate.RefreshStableRange();
                    if (candidate.StableRange > previousStableRange)
                        localizedAssignmentsDirty = true;
                }

            }

            for (int i = candidates.Count - 1; i >= 0; i--)
            {
                StreetLightCandidate candidate = candidates[i];
                if (candidate.Light != null && seenCandidateIds.Contains(candidate.Light.GetInstanceID()))
                    continue;

                int id = candidate.Light == null ? 0 : candidate.Light.GetInstanceID();
                candidates.RemoveAt(i);
                if (id != 0)
                    candidatesById.Remove(id);
                int slot = FindSlot(candidate.Light);
                if (slot >= 0)
                    slots[slot] = default(Slot);
                localizedAssignmentsDirty = true;
                registryChanged = true;
            }

            if (registryChanged)
                distanceAngleSelectionDirty = true;

            if (currentMode == PortableRuntimeV2ExteriorStreetLightMode.OPTIMIZED)
                RefreshLocalizedTargets(false);
        }

        private void RefreshLocalizedTargets(bool force)
        {
            if (!force && Time.unscaledTime < nextLocalizedTargetRefreshTime)
                return;

            nextLocalizedTargetRefreshTime = Time.unscaledTime + 0.50f;
            seenLocalizedTargetIds.Clear();
            Renderer[] renderers = FindObjectsOfType<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer renderer = renderers[i];
                if (renderer == null || !renderer.gameObject.activeInHierarchy ||
                    !UsesExteriorCityLightShader(renderer.sharedMaterials))
                    continue;

                RegisterLocalizedTarget(renderer);
            }

            Terrain[] terrains = FindObjectsOfType<Terrain>(true);
            for (int i = 0; i < terrains.Length; i++)
            {
                Terrain terrain = terrains[i];
                if (terrain == null || !terrain.gameObject.activeInHierarchy ||
                    terrain.terrainData == null || terrain.materialTemplate == null ||
                    !UsesExteriorCityLightShader(terrain.materialTemplate.shader))
                    continue;

                RegisterLocalizedTarget(terrain);
            }

            for (int i = localizedTargets.Count - 1; i >= 0; i--)
            {
                LocalizedShaderTarget target = localizedTargets[i];
                if (target.IsAlive && seenLocalizedTargetIds.Contains(target.InstanceId))
                    continue;

                target.Restore();
                localizedTargets.RemoveAt(i);
                localizedTargetsById.Remove(target.InstanceId);
                localizedAssignmentsDirty = true;
            }
        }

        private void RegisterLocalizedTarget(Renderer renderer)
        {
            int id = renderer.GetInstanceID();
            seenLocalizedTargetIds.Add(id);
            if (localizedTargetsById.ContainsKey(id))
                return;

            LocalizedShaderTarget target = new LocalizedShaderTarget(
                renderer,
                null,
                UseLocalPayloadId,
                LocalPayloadCountId,
                LocalPayloadIndicesId);
            localizedTargetsById.Add(id, target);
            localizedTargets.Add(target);
            localizedAssignmentsDirty = true;
        }

        private void RegisterLocalizedTarget(Terrain terrain)
        {
            int id = terrain.GetInstanceID();
            seenLocalizedTargetIds.Add(id);
            if (localizedTargetsById.ContainsKey(id))
                return;

            LocalizedShaderTarget target = new LocalizedShaderTarget(
                null,
                terrain,
                UseLocalPayloadId,
                LocalPayloadCountId,
                LocalPayloadIndicesId);
            localizedTargetsById.Add(id, target);
            localizedTargets.Add(target);
            localizedAssignmentsDirty = true;
        }

        private static bool UsesExteriorCityLightShader(Material[] materials)
        {
            if (materials == null)
                return false;

            for (int i = 0; i < materials.Length; i++)
                if (materials[i] != null && UsesExteriorCityLightShader(materials[i].shader))
                    return true;

            return false;
        }

        private static bool UsesExteriorCityLightShader(Shader shader)
        {
            return shader != null && CityLightShaderNames.Contains(shader.name);
        }

        private void RefreshLocalizedAssignments()
        {
            localPayloadTargetCount = 0;
            localPayloadEntryCount = 0;
            localPayloadMaximumPerTarget = 0;
            localPayloadZeroTargetCount = 0;
            localPayloadFallbackCount = 0;
            localizedPayloadError = string.Empty;

            for (int targetIndex = 0; targetIndex < localizedTargets.Count; targetIndex++)
            {
                LocalizedShaderTarget target = localizedTargets[targetIndex];
                if (!target.IsAlive)
                    continue;
                if (target.IsFallbackToGlobal)
                {
                    localPayloadFallbackCount++;
                    continue;
                }

                int count = 0;
                float[] indices = target.Indices;
                for (int index = 0; index < indices.Length; index++)
                    indices[index] = -1f;
                Bounds bounds;
                bool hasBounds = target.TryGetWorldBounds(out bounds);
                for (int slotIndex = 0; slotIndex < slots.Length; slotIndex++)
                {
                    Slot slot = slots[slotIndex];
                    StreetLightCandidate candidate = slot.Candidate;
                    if (candidate == null || candidate.Light == null ||
                        (slot.Weight <= 0.001f && slot.Target <= 0f) ||
                        !candidate.Light.gameObject.activeInHierarchy)
                        continue;

                    if (hasBounds)
                    {
                        Vector3 lightPosition = candidate.Light.transform.position;
                        float range = candidate.StableRange;
                        float distanceSquared = bounds.SqrDistance(lightPosition);
                        if (float.IsNaN(distanceSquared) || float.IsInfinity(distanceSquared) ||
                            distanceSquared > range * range)
                            continue;
                    }
                    else
                        localizedPayloadError = "invalid-bounds-fail-open";

                    indices[count++] = slotIndex;
                }

                if (!target.TrySetLocalIndices(count))
                {
                    target.Restore();
                    target.IsFallbackToGlobal = true;
                    localizedPayloadError = "property-block-fail-open";
                    continue;
                }

                localPayloadTargetCount++;
                localPayloadEntryCount += count;
                localPayloadMaximumPerTarget = Mathf.Max(localPayloadMaximumPerTarget, count);
                if (count == 0)
                    localPayloadZeroTargetCount++;
            }

            localizedAssignmentsDirty = false;
        }

        private void SeedCurrentProductionSelection()
        {
            int count = 0;
            for (int i = 0; i < candidates.Count && count < LightCap; i++)
            {
                StreetLightCandidate candidate = candidates[i];
                if (candidate.Light == null || !candidate.Light.enabled)
                    continue;

                candidate.WasProductionSelected = true;
                slots[count].Candidate = candidate;
                slots[count].Weight = 1f;
                slots[count].Target = 1f;
                count++;
            }
        }

        private void UpdateCameraMotion(Camera camera)
        {
            Vector3 position = camera.transform.position;
            Quaternion rotation = camera.transform.rotation;
            if (!initialCameraSample)
            {
                initialCameraSample = true;
                lastObservedCameraPosition = position;
                lastObservedCameraRotation = rotation;
                viewAnchorPosition = position;
                viewAnchorRotation = rotation;
                lastCameraMotionTime = Time.unscaledTime - CameraSettleSeconds;
                return;
            }

            if (Vector3.Distance(position, lastObservedCameraPosition) > CameraPositionMotionMeters ||
                Quaternion.Angle(rotation, lastObservedCameraRotation) > CameraRotationMotionDegrees)
                lastCameraMotionTime = Time.unscaledTime;

            if (IsCameraSettled() &&
                (Vector3.Distance(position, viewAnchorPosition) > CameraAnchorMoveMeters ||
                 Quaternion.Angle(rotation, viewAnchorRotation) > CameraAnchorTurnDegrees))
            {
                viewGeneration++;
                viewAnchorPosition = position;
                viewAnchorRotation = rotation;
                nextProbeTime = Time.unscaledTime;
                for (int i = 0; i < candidates.Count; i++)
                    candidates[i].ProbeGeneration = -1;
            }

            lastObservedCameraPosition = position;
            lastObservedCameraRotation = rotation;
        }

        private bool IsCameraSettled()
        {
            return Time.unscaledTime - lastCameraMotionTime >= CameraSettleSeconds;
        }

        private void UpdateDistanceAngleSelectionIfNeeded(Camera camera, GameManager manager)
        {
            Vector3 playerPosition = manager.PlayerObject.transform.position;
            Vector3 cameraPosition = camera.transform.position;
            Quaternion cameraRotation = camera.transform.rotation;
            if (!distanceAnglePoseInitialized)
                distanceAngleSelectionDirty = true;
            else if ((playerPosition - lastDistanceAnglePlayerPosition).sqrMagnitude >=
                         DistanceAnglePositionThresholdMeters * DistanceAnglePositionThresholdMeters ||
                     (cameraPosition - lastDistanceAngleCameraPosition).sqrMagnitude >=
                         DistanceAnglePositionThresholdMeters * DistanceAnglePositionThresholdMeters ||
                     Quaternion.Angle(cameraRotation, lastDistanceAngleCameraRotation) >=
                         DistanceAngleRotationThresholdDegrees)
                distanceAngleSelectionDirty = true;

            if (!distanceAngleSelectionDirty || Time.unscaledTime < nextDistanceAngleSelectionTime)
                return;

            long started = Stopwatch.GetTimestamp();
            RefreshDistanceAngleSelection(camera, playerPosition, cameraPosition);
            distanceAngleSelectionElapsedMilliseconds +=
                (Stopwatch.GetTimestamp() - started) * 1000.0 / Stopwatch.Frequency;
            distanceAngleSelectionRefreshes++;
            lastDistanceAnglePlayerPosition = playerPosition;
            lastDistanceAngleCameraPosition = cameraPosition;
            lastDistanceAngleCameraRotation = cameraRotation;
            distanceAnglePoseInitialized = true;
            distanceAngleSelectionDirty = false;
            nextDistanceAngleSelectionTime = Time.unscaledTime + DistanceAngleRefreshSeconds;
        }

        private void RefreshDistanceAngleSelection(
            Camera camera,
            Vector3 playerPosition,
            Vector3 cameraPosition)
        {
            Vector3 cameraForward = camera.transform.forward;
            cameraForward.y = 0f;
            if (cameraForward.sqrMagnitude <= 0.000001f && gameManager != null &&
                gameManager.PlayerObject != null)
            {
                cameraForward = gameManager.PlayerObject.transform.forward;
                cameraForward.y = 0f;
            }
            if (cameraForward.sqrMagnitude <= 0.000001f)
                cameraForward = Vector3.forward;
            cameraForward.Normalize();

            distanceAngleNearEligible = 0;
            distanceAngleExtendedEligible = 0;
            distanceAngleDistanceRejected = 0;
            distanceAngleAngleRejected = 0;
            distanceAngleCandidateEvaluations += candidates.Count;

            for (int i = 0; i < candidates.Count; i++)
            {
                StreetLightCandidate candidate = candidates[i];
                if (!IsCandidateAlive(candidate))
                {
                    candidate.IsUseful = false;
                    candidate.DistanceAngleNearZone = false;
                    continue;
                }

                candidate.RefreshStableRange();
                Vector3 lightPosition = candidate.Light.transform.position;
                Vector3 toPlayer = lightPosition - playerPosition;
                Vector3 toCamera = lightPosition - cameraPosition;
                float playerDistanceSquared = toPlayer.sqrMagnitude;
                float cameraDistanceSquared = toCamera.sqrMagnitude;
                candidate.PlayerDistance = Mathf.Sqrt(playerDistanceSquared);
                candidate.CameraDistance = Mathf.Sqrt(cameraDistanceSquared);
                candidate.DistanceAngleCenterDistanceSquared =
                    Mathf.Min(playerDistanceSquared, cameraDistanceSquared);

                Vector3 horizontalToLight = toCamera;
                horizontalToLight.y = 0f;
                float horizontalDistanceSquared = horizontalToLight.sqrMagnitude;
                float horizontalDistance = Mathf.Sqrt(horizontalDistanceSquared);
                candidate.DistanceAngleForwardDot = horizontalDistanceSquared <= 0.000001f
                    ? 1f
                    : Vector3.Dot(cameraForward, horizontalToLight) /
                      horizontalDistance;

                bool rejectedForDistance;
                bool rejectedForAngle;
                bool wasSelected = FindSlot(candidate.Light) >= 0;
                candidate.IsUseful = IsDistanceAngleCandidateEligible(
                    candidate.DistanceAngleCenterDistanceSquared,
                    candidate.StableRange,
                    horizontalDistance,
                    candidate.DistanceAngleForwardDot,
                    wasSelected,
                    out candidate.DistanceAngleNearZone,
                    out rejectedForDistance,
                    out rejectedForAngle);
                if (candidate.IsUseful)
                {
                    if (candidate.DistanceAngleNearZone)
                        distanceAngleNearEligible++;
                    else
                        distanceAngleExtendedEligible++;
                    candidate.WasEverUseful = true;
                }
                else if (rejectedForDistance)
                    distanceAngleDistanceRejected++;
                else if (rejectedForAngle)
                    distanceAngleAngleRejected++;
            }

            desired.Clear();
            for (int i = 0; i < candidates.Count && desired.Count < LightCap; i++)
                if (candidates[i].IsUseful)
                    InsertDesiredByDistanceAngle(candidates[i]);

            for (int i = 0; i < slots.Length; i++)
            {
                Slot slot = slots[i];
                if (slot.Candidate == null)
                    continue;
                slot.Target = desired.Contains(slot.Candidate) ? 1f : 0f;
                slots[i] = slot;
            }

            for (int i = 0; i < desired.Count; i++)
            {
                StreetLightCandidate candidate = desired[i];
                if (FindSlot(candidate.Light) >= 0)
                    continue;
                int free = FindReusableSlot();
                if (free < 0)
                    continue;
                slots[free].Candidate = candidate;
                slots[free].Weight = 0f;
                slots[free].Target = 1f;
                localizedAssignmentsDirty = true;
            }
        }

        internal static bool IsDistanceAngleCandidateEligible(
            float centerDistanceSquared,
            float stableRange,
            float horizontalDistance,
            float forwardDot,
            bool wasSelected,
            out bool nearZone,
            out bool rejectedForDistance,
            out bool rejectedForAngle)
        {
            nearZone = false;
            rejectedForDistance = false;
            rejectedForAngle = false;
            if (float.IsNaN(centerDistanceSquared) || float.IsInfinity(centerDistanceSquared) ||
                centerDistanceSquared < 0f || float.IsNaN(stableRange) || float.IsInfinity(stableRange) ||
                float.IsNaN(horizontalDistance) || float.IsInfinity(horizontalDistance) || horizontalDistance < 0f ||
                float.IsNaN(forwardDot) || float.IsInfinity(forwardDot))
            {
                rejectedForDistance = true;
                return false;
            }

            stableRange = Mathf.Max(0f, stableRange);
            float nearEnvelope = DistanceAngleNearInfluenceMeters + stableRange;
            if (centerDistanceSquared <= nearEnvelope * nearEnvelope)
            {
                nearZone = true;
                return true;
            }

            float distanceLimit = (wasSelected
                ? DistanceAngleExitInfluenceMeters
                : DistanceAngleEnterInfluenceMeters) + stableRange;
            if (centerDistanceSquared > distanceLimit * distanceLimit)
            {
                rejectedForDistance = true;
                return false;
            }

            float sectorHalfAngle = wasSelected
                ? DistanceAngleExitHalfSectorDegrees
                : DistanceAngleEnterHalfSectorDegrees;
            float influenceHalfAngle;
            if (stableRange > 0f && horizontalDistance <= stableRange)
                influenceHalfAngle = 180f;
            else if (stableRange > 0f)
                influenceHalfAngle = Mathf.Asin(Mathf.Clamp01(stableRange / horizontalDistance)) * Mathf.Rad2Deg;
            else
                influenceHalfAngle = 0f;

            // Eligibility is based on overlap between the fixed forward sector and
            // the light's horizontal influence footprint, not its center alone.
            float maximumCenterAngle = Mathf.Min(180f, sectorHalfAngle + influenceHalfAngle);
            float directionLimit = Mathf.Cos(maximumCenterAngle * Mathf.Deg2Rad);
            if (forwardDot < directionLimit)
            {
                rejectedForAngle = true;
                return false;
            }

            return true;
        }

        private void InsertDesiredByDistanceAngle(StreetLightCandidate candidate)
        {
            if (candidate == null || !candidate.IsUseful || desired.Count >= LightCap ||
                desired.Contains(candidate))
                return;

            int index = desired.Count;
            while (index > 0 && HasHigherDistanceAnglePriority(candidate, desired[index - 1]))
                index--;
            desired.Insert(index, candidate);
        }

        private bool HasHigherDistanceAnglePriority(
            StreetLightCandidate candidate,
            StreetLightCandidate other)
        {
            if (candidate.DistanceAngleNearZone != other.DistanceAngleNearZone)
                return candidate.DistanceAngleNearZone;

            if (!candidate.DistanceAngleNearZone)
            {
                if (candidate.DistanceAngleForwardDot > other.DistanceAngleForwardDot + 0.0001f)
                    return true;
                if (candidate.DistanceAngleForwardDot < other.DistanceAngleForwardDot - 0.0001f)
                    return false;
            }

            if (candidate.DistanceAngleCenterDistanceSquared <
                other.DistanceAngleCenterDistanceSquared - 0.01f)
                return true;
            if (candidate.DistanceAngleCenterDistanceSquared >
                other.DistanceAngleCenterDistanceSquared + 0.01f)
                return false;

            return FindSlot(candidate.Light) >= 0 && FindSlot(other.Light) < 0;
        }

        private void RefreshSelection(Camera camera, GameManager manager)
        {
            GeometryUtility.CalculateFrustumPlanes(camera, FrustumPlanes);
            Vector3 cameraPosition = camera.transform.position;
            Vector3 playerPosition = manager.PlayerObject.transform.position;
            bool useTerrainScreening = currentMode == PortableRuntimeV2ExteriorStreetLightMode.DISTANT ||
                currentMode == PortableRuntimeV2ExteriorStreetLightMode.OPTIMIZED;

            for (int i = 0; i < candidates.Count; i++)
            {
                StreetLightCandidate candidate = candidates[i];
                if (!IsCandidateAlive(candidate))
                {
                    candidate.InExpandedFrustum = false;
                    candidate.IsUseful = false;
                    continue;
                }

                candidate.RefreshStableRange();
                candidate.CameraDistance = Vector3.Distance(cameraPosition, candidate.Light.transform.position);
                candidate.PlayerDistance = Vector3.Distance(playerPosition, candidate.Light.transform.position);
                candidate.InExpandedFrustum = DaggerfallLight.IsSphereWithinExpandedFrustum(
                    FrustumPlanes, candidate.Light.transform.position, candidate.StableRange, FrustumMargin);
                candidate.IsInsideStableRange = candidate.CameraDistance <= candidate.StableRange ||
                    candidate.PlayerDistance <= candidate.StableRange;

                bool probeReady = candidate.ProbeGeneration == viewGeneration;
                bool terrainVisible = !useTerrainScreening || candidate.IsInsideStableRange ||
                    (probeReady && !candidate.TerrainOccluded);
                candidate.IsUseful = candidate.InExpandedFrustum && terrainVisible;
            }

            desired.Clear();
            // Retain useful incumbents. A probe miss remains pending until the
            // scheduled terrain test completes, so camera motion does not flap
            // the global light set while the view is changing.
            for (int i = 0; i < slots.Length; i++)
            {
                StreetLightCandidate candidate = slots[i].Candidate;
                if (candidate != null && candidate.IsUseful)
                    AddDesired(candidate);
            }

            for (int i = 0; i < candidates.Count && desired.Count < LightCap; i++)
            {
                StreetLightCandidate candidate = candidates[i];
                if (candidate.WasProductionSelected && candidate.IsUseful)
                    AddDesired(candidate);
            }

            for (int i = 0; i < candidates.Count && desired.Count < LightCap; i++)
            {
                StreetLightCandidate candidate = candidates[i];
                if (candidate.IsUseful)
                    InsertDesiredByDistance(candidate);
            }

            for (int i = 0; i < slots.Length; i++)
            {
                Slot slot = slots[i];
                if (slot.Candidate == null)
                    continue;
                StreetLightCandidate slotCandidate = slot.Candidate;
                bool awaitingCurrentViewProbe = useTerrainScreening &&
                    slotCandidate.InExpandedFrustum && !slotCandidate.IsInsideStableRange &&
                    slotCandidate.ProbeGeneration != viewGeneration;
                slot.Target = desired.Contains(slotCandidate) || awaitingCurrentViewProbe ? 1f : 0f;
                if (!slot.Candidate.InExpandedFrustum && slot.Candidate.OutsideFrustumFrames < ExitFrustumHysteresisFrames)
                {
                    slot.Candidate.OutsideFrustumFrames++;
                    slot.Target = 1f;
                }
                else if (slot.Candidate.InExpandedFrustum)
                    slot.Candidate.OutsideFrustumFrames = 0;
                slots[i] = slot;
            }

            for (int i = 0; i < desired.Count; i++)
            {
                StreetLightCandidate candidate = desired[i];
                if (FindSlot(candidate.Light) >= 0)
                    continue;
                int free = FindReusableSlot();
                if (free < 0)
                    continue;
                slots[free].Candidate = candidate;
                slots[free].Weight = 0f;
                slots[free].Target = 1f;
                localizedAssignmentsDirty = true;
            }

            for (int i = 0; i < candidates.Count; i++)
                if (candidates[i].IsUseful)
                    candidates[i].WasEverUseful = true;
        }

        private void ProbeOneUnknownCandidate(Camera camera)
        {
            StreetLightCandidate chosen = null;
            for (int pass = 0; pass < 2 && chosen == null; pass++)
            {
                float bestDistance = float.PositiveInfinity;
                for (int i = 0; i < candidates.Count; i++)
                {
                    StreetLightCandidate candidate = candidates[i];
                    if (!IsCandidateAlive(candidate) || !candidate.InExpandedFrustum ||
                        candidate.IsInsideStableRange || candidate.ProbeGeneration == viewGeneration)
                        continue;
                    if (pass == 0 && !candidate.WasProductionSelected)
                        continue;
                    if (pass == 1 && candidate.WasProductionSelected)
                        continue;
                    if (candidate.CameraDistance >= bestDistance)
                        continue;
                    chosen = candidate;
                    bestDistance = candidate.CameraDistance;
                }
            }

            if (chosen == null)
                return;

            long started = Stopwatch.GetTimestamp();
            bool blocksAllSamples;
            bool conclusive;
            int terrainHits;
            int raysCast;
            TerrainBlocksInfluenceFootprint(
                camera, chosen, out blocksAllSamples, out conclusive, out terrainHits, out raysCast);
            probeElapsedMilliseconds += (Stopwatch.GetTimestamp() - started) * 1000.0 / Stopwatch.Frequency;
            probeCount++;
            raycastCount += raysCast;
            chosen.ProbeGeneration = viewGeneration;
            chosen.TerrainOccluded = conclusive && blocksAllSamples;
            chosen.ProbeConclusive = conclusive;
            chosen.TerrainHitCount = terrainHits;
            lastProbeSummary = string.Format(CultureInfo.InvariantCulture,
                "{0}; dCam={1:0.0}m; range={2:0.0}m; terrain={3}/{4}; result={5}; view={6}",
                chosen.Light.name, chosen.CameraDistance, chosen.StableRange, terrainHits, raysCast,
                chosen.TerrainOccluded ? "screened" : conclusive ? "visible" : "ambiguous/fail-open",
                viewGeneration);
        }

        private static void TerrainBlocksInfluenceFootprint(
            Camera camera,
            StreetLightCandidate candidate,
            out bool blocksAllSamples,
            out bool conclusive,
            out int terrainHitCount,
            out int raysCast)
        {
            blocksAllSamples = true;
            conclusive = true;
            terrainHitCount = 0;
            raysCast = 0;
            Vector3 origin = camera.transform.position;
            Vector3 center = candidate.Light.transform.position;
            float range = candidate.StableRange;
            Vector3 right = camera.transform.right * range;
            Vector3 up = camera.transform.up * range;
            Vector3[] offsets = { Vector3.zero, right, -right, up, -up };

            for (int sample = 0; sample < offsets.Length; sample++)
            {
                Vector3 delta = center + offsets[sample] - origin;
                float distance = delta.magnitude;
                if (distance <= 0.01f)
                {
                    blocksAllSamples = false;
                    conclusive = false;
                    return;
                }

                raysCast++;
                int hitCount = Physics.RaycastNonAlloc(
                    origin, delta / distance, RayHits, distance,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                if (hitCount >= RayHits.Length)
                {
                    blocksAllSamples = false;
                    conclusive = false;
                    return;
                }

                int closestIndex = -1;
                float closestDistance = float.PositiveInfinity;
                for (int hit = 0; hit < hitCount; hit++)
                {
                    if (RayHits[hit].collider == null || RayHits[hit].distance >= closestDistance)
                        continue;
                    closestIndex = hit;
                    closestDistance = RayHits[hit].distance;
                }

                if (closestIndex < 0)
                {
                    blocksAllSamples = false;
                    return;
                }

                RaycastHit closest = RayHits[closestIndex];
                if (!(closest.collider is TerrainCollider))
                {
                    blocksAllSamples = false;
                    conclusive = false;
                    return;
                }

                terrainHitCount++;
                if (Vector3.Distance(center, closest.point) <= range + TerrainSeparationMargin)
                {
                    blocksAllSamples = false;
                    return;
                }
            }
        }

        private void AddDesired(StreetLightCandidate candidate)
        {
            if (candidate == null || !candidate.IsUseful || desired.Count >= LightCap || desired.Contains(candidate))
                return;
            desired.Add(candidate);
        }

        private void InsertDesiredByDistance(StreetLightCandidate candidate)
        {
            if (candidate == null || !candidate.IsUseful || desired.Contains(candidate) || desired.Count >= LightCap)
                return;
            int index = desired.Count;
            while (index > 0 && desired[index - 1].CameraDistance > candidate.CameraDistance)
                index--;
            desired.Insert(index, candidate);
        }

        private int FindSlot(Light light)
        {
            if (light == null)
                return -1;
            for (int i = 0; i < slots.Length; i++)
                if (slots[i].Candidate != null && slots[i].Candidate.Light == light)
                    return i;
            return -1;
        }

        private int FindReusableSlot()
        {
            for (int i = 0; i < slots.Length; i++)
                if (slots[i].Candidate == null)
                    return i;
            return -1;
        }

        private float GetSlotWeight(Light light)
        {
            int index = FindSlot(light);
            return index < 0 ? 0f : slots[index].Weight;
        }

        private void AdvanceTransitions(float deltaTime)
        {
            float step = FadeSeconds > 0f ? Mathf.Clamp01(deltaTime / FadeSeconds) : 1f;
            for (int i = 0; i < slots.Length; i++)
            {
                Slot slot = slots[i];
                if (slot.Candidate == null)
                    continue;
                slot.Weight = Mathf.MoveTowards(slot.Weight, slot.Target, step);
                if (slot.Weight <= 0.0001f && slot.Target <= 0f)
                {
                    if (slot.Candidate.Light != null)
                        slot.Candidate.Light.intensity = 0f;
                    slot = default(Slot);
                    localizedAssignmentsDirty = true;
                    if (currentMode == PortableRuntimeV2ExteriorStreetLightMode.DISTANT)
                        distanceAngleSelectionDirty = true;
                }
                slots[i] = slot;
            }
        }

        private void ApplyModeLightIntensities()
        {
            if (currentMode != PortableRuntimeV2ExteriorStreetLightMode.DISTANT)
            {
                ApplyLightIntensities();
                return;
            }

            for (int i = 0; i < slots.Length; i++)
            {
                StreetLightCandidate candidate = slots[i].Candidate;
                if (candidate != null && candidate.Light != null)
                    candidate.Light.intensity = candidate.OriginalIntensity * slots[i].Weight;
            }
        }

        private void ApplyLightIntensities()
        {
            for (int i = 0; i < candidates.Count; i++)
            {
                StreetLightCandidate candidate = candidates[i];
                if (candidate.Light == null)
                    continue;
                float weight = GetSlotWeight(candidate.Light);
                candidate.Light.intensity = candidate.OriginalIntensity * weight;
            }
        }

        private void RestoreOriginalIntensities()
        {
            for (int i = 0; i < candidates.Count; i++)
            {
                StreetLightCandidate candidate = candidates[i];
                if (candidate.Light != null)
                    candidate.Light.intensity = candidate.OriginalIntensity;
            }
        }

        private void DisableAllCandidates()
        {
            for (int i = 0; i < candidates.Count; i++)
            {
                StreetLightCandidate candidate = candidates[i];
                if (candidate.Light == null)
                    continue;
                candidate.Light.intensity = candidate.OriginalIntensity;
                if (candidate.Light.enabled)
                    candidate.Light.enabled = false;
            }
        }

        private void FadeAllOut()
        {
            for (int i = 0; i < slots.Length; i++)
            {
                Slot slot = slots[i];
                if (slot.Candidate == null)
                    continue;
                slot.Target = 0f;
                slots[i] = slot;
            }
        }

        private void PublishPayload()
        {
            Array.Clear(PositionRanges, 0, PositionRanges.Length);
            Array.Clear(Colors, 0, Colors.Length);
            payloadCount = 0;

            for (int i = 0; i < slots.Length && payloadCount < LightCap; i++)
            {
                Slot slot = slots[i];
                StreetLightCandidate candidate = slot.Candidate;
                if (candidate == null || candidate.Light == null || slot.Weight <= 0.001f ||
                    !candidate.Light.gameObject.activeInHierarchy)
                    continue;

                Light light = candidate.Light;
                Vector3 position = light.transform.position;
                float liveRange = Mathf.Max(0.01f, light.range);
                float stableRange = candidate.RefreshStableRange();
                Color color = light.color * light.intensity;
                int output = payloadCount++;
                PositionRanges[output] = new Vector4(position.x, position.y, position.z, stableRange);
                Colors[output] = new Vector4(color.r, color.g, color.b, liveRange);
            }

            DaggerfallLight.PublishExteriorPointLightShaderPayloadIfChanged(
                PositionRanges,
                Colors,
                payloadCount);
        }

        private void PublishOptimizedPayload()
        {
            Array.Clear(PositionRanges, 0, PositionRanges.Length);
            Array.Clear(Colors, 0, Colors.Length);
            payloadCount = 0;

            for (int slotIndex = 0; slotIndex < slots.Length; slotIndex++)
            {
                Slot slot = slots[slotIndex];
                StreetLightCandidate candidate = slot.Candidate;
                if (candidate == null || candidate.Light == null ||
                    (slot.Weight <= 0.001f && slot.Target <= 0f) ||
                    !candidate.Light.gameObject.activeInHierarchy)
                    continue;

                Light light = candidate.Light;
                Vector3 position = light.transform.position;
                float liveRange = Mathf.Max(0.01f, light.range);
                float stableRange = candidate.RefreshStableRange();
                Color color = light.color * light.intensity;
                PositionRanges[slotIndex] = new Vector4(
                    position.x, position.y, position.z, stableRange);
                Colors[slotIndex] = new Vector4(
                    color.r, color.g, color.b, liveRange);
                payloadCount = slotIndex + 1;
            }

            Shader.SetGlobalVectorArray(PositionRangeId, PositionRanges);
            Shader.SetGlobalVectorArray(ColorId, Colors);
            // Optimized renderers address the fixed 12-slot table through a
            // small per-renderer index list. Empty table slots are zeroed.
            Shader.SetGlobalInt(CountId, payloadCount);
            Shader.SetGlobalInt(UseLocalPayloadId, 0);

            if (localizedAssignmentsDirty)
                RefreshLocalizedAssignments();
        }

        private void ClearPayload()
        {
            Array.Clear(PositionRanges, 0, PositionRanges.Length);
            Array.Clear(Colors, 0, Colors.Length);
            payloadCount = 0;
            DaggerfallLight.PublishExteriorPointLightShaderPayloadIfChanged(
                PositionRanges,
                Colors,
                payloadCount);
        }

        private void RestoreLocalizedTargets()
        {
            for (int i = localizedTargets.Count - 1; i >= 0; i--)
                localizedTargets[i].Restore();

            localizedTargets.Clear();
            localizedTargetsById.Clear();
            seenLocalizedTargetIds.Clear();
            localizedAssignmentsDirty = true;
            localPayloadTargetCount = 0;
            localPayloadEntryCount = 0;
            localPayloadMaximumPerTarget = 0;
            localPayloadZeroTargetCount = 0;
            localPayloadFallbackCount = 0;
            localizedPayloadError = string.Empty;
            Shader.SetGlobalInt(UseLocalPayloadId, 0);
            Shader.SetGlobalInt(LocalPayloadCountId, 0);
        }

        private void ClearSlots()
        {
            for (int i = 0; i < slots.Length; i++)
                slots[i] = default(Slot);
        }

        private bool IsCandidateAlive(StreetLightCandidate candidate)
        {
            return candidate != null && candidate.Wrapper != null && candidate.Light != null &&
                candidate.Wrapper.isActiveAndEnabled && candidate.Light.gameObject.activeInHierarchy &&
                candidate.Light.type == LightType.Point;
        }

        private static string GetStatusStatic()
        {
            return instance == null ? "citylights mode=" + currentMode + "; manager=not-ready" : instance.GetStatus();
        }

        private sealed class LocalizedShaderTarget
        {
            private readonly Renderer renderer;
            private readonly Terrain terrain;
            private readonly int useLocalPayloadId;
            private readonly int localPayloadCountId;
            private readonly int localPayloadIndicesId;
            private readonly MaterialPropertyBlock originalBlock;
            private readonly MaterialPropertyBlock workingBlock;
            private readonly bool hadOriginalRendererBlock;
            private bool hasAppliedLocalPayload;
            private int lastCount = -1;
            private readonly float[] lastIndices = new float[LightCap];

            internal readonly int InstanceId;
            internal readonly float[] Indices = new float[LightCap];
            internal bool IsFallbackToGlobal;

            internal bool IsAlive
            {
                get
                {
                    return renderer != null
                        ? renderer.gameObject.activeInHierarchy
                        : terrain != null && terrain.gameObject.activeInHierarchy;
                }
            }

            internal LocalizedShaderTarget(
                Renderer renderer,
                Terrain terrain,
                int useLocalPayloadId,
                int localPayloadCountId,
                int localPayloadIndicesId)
            {
                this.renderer = renderer;
                this.terrain = terrain;
                this.useLocalPayloadId = useLocalPayloadId;
                this.localPayloadCountId = localPayloadCountId;
                this.localPayloadIndicesId = localPayloadIndicesId;
                InstanceId = renderer != null ? renderer.GetInstanceID() : terrain.GetInstanceID();
                originalBlock = new MaterialPropertyBlock();
                workingBlock = new MaterialPropertyBlock();
                hadOriginalRendererBlock = renderer != null && renderer.HasPropertyBlock();
                if (renderer != null)
                    renderer.GetPropertyBlock(originalBlock);
                else
                    terrain.GetSplatMaterialPropertyBlock(originalBlock);
                for (int i = 0; i < Indices.Length; i++)
                {
                    Indices[i] = -1f;
                    lastIndices[i] = float.NaN;
                }
            }

            internal bool TryGetWorldBounds(out Bounds bounds)
            {
                if (renderer != null)
                {
                    bounds = renderer.bounds;
                    return IsFinite(bounds.center) && IsFinite(bounds.extents);
                }

                if (terrain == null || terrain.terrainData == null)
                {
                    bounds = default(Bounds);
                    return false;
                }

                Vector3 size = terrain.terrainData.size;
                Matrix4x4 localToWorld = terrain.transform.localToWorldMatrix;
                Vector3 first = localToWorld.MultiplyPoint3x4(Vector3.zero);
                bounds = new Bounds(first, Vector3.zero);
                for (int corner = 1; corner < 8; corner++)
                {
                    Vector3 local = new Vector3(
                        (corner & 1) == 0 ? 0f : size.x,
                        (corner & 2) == 0 ? 0f : size.y,
                        (corner & 4) == 0 ? 0f : size.z);
                    bounds.Encapsulate(localToWorld.MultiplyPoint3x4(local));
                }

                return IsFinite(bounds.center) && IsFinite(bounds.extents);
            }

            internal bool TrySetLocalIndices(int count)
            {
                bool changed = !hasAppliedLocalPayload || count != lastCount;
                for (int i = 0; !changed && i < Indices.Length; i++)
                    changed = Indices[i] != lastIndices[i];
                if (!changed)
                    return true;

                try
                {
                    if (renderer != null)
                        renderer.GetPropertyBlock(workingBlock);
                    else if (terrain != null)
                        terrain.GetSplatMaterialPropertyBlock(workingBlock);
                    else
                        return false;

                    workingBlock.SetInt(useLocalPayloadId, 1);
                    workingBlock.SetInt(localPayloadCountId, count);
                    workingBlock.SetFloatArray(localPayloadIndicesId, Indices);
                    if (renderer != null)
                        renderer.SetPropertyBlock(workingBlock);
                    else
                        terrain.SetSplatMaterialPropertyBlock(workingBlock);

                    lastCount = count;
                    Array.Copy(Indices, lastIndices, Indices.Length);
                    hasAppliedLocalPayload = true;
                    return true;
                }
                catch
                {
                    return false;
                }
            }

            internal void Restore()
            {
                if (!hasAppliedLocalPayload)
                    return;

                if (renderer != null)
                {
                    if (hadOriginalRendererBlock)
                        renderer.SetPropertyBlock(originalBlock);
                    else
                        renderer.SetPropertyBlock(null);
                }
                else if (terrain != null)
                    terrain.SetSplatMaterialPropertyBlock(originalBlock);

                hasAppliedLocalPayload = false;
                lastCount = -1;
            }

            private static bool IsFinite(Vector3 value)
            {
                return !float.IsNaN(value.x) && !float.IsInfinity(value.x) &&
                    !float.IsNaN(value.y) && !float.IsInfinity(value.y) &&
                    !float.IsNaN(value.z) && !float.IsInfinity(value.z);
            }
        }

        private sealed class StreetLightCandidate
        {
            internal readonly DaggerfallLight Wrapper;
            internal readonly Light Light;
            internal readonly float OriginalIntensity;
            internal bool WasProductionSelected;
            internal bool WasEverUseful;
            internal bool InExpandedFrustum;
            internal bool IsInsideStableRange;
            internal bool IsUseful;
            internal bool TerrainOccluded;
            internal bool ProbeConclusive;
            internal int ProbeGeneration = -1;
            internal int TerrainHitCount;
            internal int OutsideFrustumFrames;
            internal float CameraDistance;
            internal float PlayerDistance;
            internal float StableRange;
            internal float DistanceAngleCenterDistanceSquared;
            internal float DistanceAngleForwardDot;
            internal bool DistanceAngleNearZone;

            internal StreetLightCandidate(DaggerfallLight wrapper, Light light)
            {
                Wrapper = wrapper;
                Light = light;
                OriginalIntensity = light.intensity;
                StableRange = ReadStableRange(wrapper, light);
            }

            internal float RefreshStableRange()
            {
                if (Light == null)
                    return StableRange;
                float liveRange = Light.range;
                if (liveRange > StableRange)
                    StableRange = liveRange;
                return StableRange;
            }
        }

        private struct Slot
        {
            internal StreetLightCandidate Candidate;
            internal float Weight;
            internal float Target;
        }

        private static float ReadStableRange(DaggerfallLight wrapper, Light light)
        {
            float range = light == null ? 0f : light.range;
            if (wrapper != null && wrapper.Animate && StartRangeField != null)
            {
                object value = StartRangeField.GetValue(wrapper);
                if (value is float)
                    range = Mathf.Max(range, (float)value);
            }
            return range;
        }

        private void OnApplicationQuit()
        {
            if (currentMode != PortableRuntimeV2ExteriorStreetLightMode.BASELINE)
                RestoreBaselineState();
        }
    }

}
