#if UNITY_EDITOR || DEVELOPMENT_BUILD || PORTABLE_RUNTIME_V2_ISOLATION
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
    /// Development-only steady-state visual isolation modes. This is a
    /// qualification control surface, not a gameplay or quality setting.
    /// </summary>
    public enum PortableRuntimeV2SteadyStateIsolationMode : byte
    {
        NormalBaseline = 0,
        TerrainVisualOff = 1,
        TerrainNatureVisualOff = 2,
        CombinedModelsVisualOff = 3,
        DistanceCulling650600 = 4,
        TerrainSolidAlbedo = 5,
    }

    public static class PortableRuntimeV2SteadyStateIsolationPolicy
    {
        public static PortableRuntimeV2ExteriorStreetLightMode NextCityLightingMode(
            PortableRuntimeV2ExteriorStreetLightMode mode)
        {
            switch (mode)
            {
                case PortableRuntimeV2ExteriorStreetLightMode.BASELINE:
                    return PortableRuntimeV2ExteriorStreetLightMode.SHADER_ONLY;
                case PortableRuntimeV2ExteriorStreetLightMode.SHADER_ONLY:
                    return PortableRuntimeV2ExteriorStreetLightMode.OFF;
                default:
                    return PortableRuntimeV2ExteriorStreetLightMode.BASELINE;
            }
        }

        public static PortableRuntimeV2SteadyStateIsolationMode NextMode(
            PortableRuntimeV2SteadyStateIsolationMode mode)
        {
            switch (mode)
            {
                case PortableRuntimeV2SteadyStateIsolationMode.NormalBaseline:
                    return PortableRuntimeV2SteadyStateIsolationMode.TerrainVisualOff;
                case PortableRuntimeV2SteadyStateIsolationMode.TerrainVisualOff:
                    return PortableRuntimeV2SteadyStateIsolationMode.TerrainNatureVisualOff;
                case PortableRuntimeV2SteadyStateIsolationMode.TerrainNatureVisualOff:
                    return PortableRuntimeV2SteadyStateIsolationMode.CombinedModelsVisualOff;
                case PortableRuntimeV2SteadyStateIsolationMode.CombinedModelsVisualOff:
                    return PortableRuntimeV2SteadyStateIsolationMode.TerrainSolidAlbedo;
                case PortableRuntimeV2SteadyStateIsolationMode.TerrainSolidAlbedo:
                    return PortableRuntimeV2SteadyStateIsolationMode.DistanceCulling650600;
                default:
                    return PortableRuntimeV2SteadyStateIsolationMode.NormalBaseline;
            }
        }

        public static string GetModeName(
            PortableRuntimeV2SteadyStateIsolationMode mode)
        {
            switch (mode)
            {
                case PortableRuntimeV2SteadyStateIsolationMode.TerrainVisualOff:
                    return "Terrain Visual Off";
                case PortableRuntimeV2SteadyStateIsolationMode.TerrainNatureVisualOff:
                    return "Terrain Nature Visual Off";
                case PortableRuntimeV2SteadyStateIsolationMode.CombinedModelsVisualOff:
                    return "CombinedModels Visual Off";
                case PortableRuntimeV2SteadyStateIsolationMode.DistanceCulling650600:
                    return "Distance Culling 650/600";
                case PortableRuntimeV2SteadyStateIsolationMode.TerrainSolidAlbedo:
                    return "Terrain Solid Albedo";
                default:
                    return "Normal Baseline";
            }
        }
    }

    /// <summary>
    /// Exact managed identity and edge policy for the qualified GO-Super
    /// L1+R1+L3 diagnostic chord. Start+Select remains exclusively owned by
    /// the native double-chord exit recognizer.
    /// </summary>
    public static class PortableRuntimeV2SteadyStateIsolationInputPolicy
    {
        public const KeyCode ControllerLeftShoulderKey = KeyCode.JoystickButton4;
        public const KeyCode ControllerRightShoulderKey = KeyCode.JoystickButton5;
        public const KeyCode ControllerLeftStickKey = KeyCode.JoystickButton8;

        public static bool IsControllerChordHeld(bool leftShoulderHeld,
                                                 bool rightShoulderHeld,
                                                 bool leftStickHeld)
        {
            return leftShoulderHeld && rightShoulderHeld && leftStickHeld;
        }

        public static bool IsNewControllerChord(bool chordHeld,
                                                 bool previousChordHeld)
        {
            return chordHeld && !previousChordHeld;
        }
    }

    /// <summary>
    /// Exact reversible ownership record for Terrain.drawHeightmap. A
    /// pre-existing false value is never claimed or changed.
    /// </summary>
    public sealed class PortableRuntimeV2SteadyStateTerrainVisualState
    {
        public readonly Terrain Target;
        public readonly bool OriginalDrawHeightmap;
        public bool OwnsSuppression { get; private set; }

        public PortableRuntimeV2SteadyStateTerrainVisualState(Terrain target)
        {
            Target = target;
            OriginalDrawHeightmap = target != null && target.drawHeightmap;
        }

        public bool ApplyOff()
        {
            if (Target == null)
                return false;

            if (!OriginalDrawHeightmap)
            {
                OwnsSuppression = false;
                return true;
            }

            // Fail closed if another owner changed the value between capture
            // and application. Do not overwrite an external visual decision.
            if (!Target.drawHeightmap)
                return false;

            Target.drawHeightmap = false;
            OwnsSuppression = true;
            return !Target.drawHeightmap;
        }

        public bool Restore()
        {
            if (!OwnsSuppression)
                return true;

            if (Target == null)
            {
                OwnsSuppression = false;
                return true;
            }

            if (Target.drawHeightmap)
            {
                // An external owner already restored or changed the value.
                OwnsSuppression = false;
                return true;
            }

            Target.drawHeightmap = OriginalDrawHeightmap;
            bool restored = Target.drawHeightmap == OriginalDrawHeightmap;
            if (restored)
                OwnsSuppression = false;
            return restored;
        }
    }

    /// <summary>
    /// Exact reversible ownership record for a MeshRenderer enabled flag.
    /// The optional authority predicate lets the diagnostic release without
    /// touching a renderer that a V2 authority claimed after capture.
    /// </summary>
    public sealed class PortableRuntimeV2SteadyStateRendererVisualState
    {
        private readonly Func<bool> canRestore;

        public readonly MeshRenderer Target;
        public readonly bool OriginalEnabled;
        public bool OwnsSuppression { get; private set; }

        public PortableRuntimeV2SteadyStateRendererVisualState(
            MeshRenderer target,
            Func<bool> canRestore = null)
        {
            Target = target;
            OriginalEnabled = target != null && target.enabled;
            this.canRestore = canRestore;
        }

        public bool ApplyOff()
        {
            if (Target == null)
                return false;

            if (!OriginalEnabled)
            {
                OwnsSuppression = false;
                return true;
            }

            // Never take an already-disabled renderer as our own.
            if (!Target.enabled)
                return false;

            Target.enabled = false;
            OwnsSuppression = true;
            return !Target.enabled;
        }

        public bool Restore()
        {
            if (!OwnsSuppression)
                return true;

            if (Target == null)
            {
                OwnsSuppression = false;
                return true;
            }

            if (canRestore != null && !canRestore())
            {
                // An authority takeover owns the renderer now. Do not enable.
                OwnsSuppression = false;
                return true;
            }

            if (Target.enabled)
            {
                // Another owner already enabled it. Do not fight that owner.
                OwnsSuppression = false;
                return true;
            }

            Target.enabled = OriginalEnabled;
            bool restored = Target.enabled == OriginalEnabled;
            if (restored)
                OwnsSuppression = false;
            return restored;
        }
    }

    /// <summary>
    /// Exact reversible ownership record for a Terrain.materialTemplate
    /// reference. The diagnostic owns only the assignment of its dedicated
    /// Material instance; it never edits the original Material object.
    /// </summary>
    public sealed class PortableRuntimeV2SteadyStateTerrainMaterialState
    {
        public readonly Terrain Target;
        public readonly Material OriginalMaterialTemplate;
        public readonly Material DiagnosticMaterialTemplate;
        public bool OwnsAssignment { get; private set; }
        public bool ExternalAuthorityDetected { get; private set; }

        public PortableRuntimeV2SteadyStateTerrainMaterialState(
            Terrain target,
            Material diagnosticMaterialTemplate)
        {
            Target = target;
            OriginalMaterialTemplate = target == null ? null : target.materialTemplate;
            DiagnosticMaterialTemplate = diagnosticMaterialTemplate;
        }

        public bool Apply()
        {
            if (Target == null || DiagnosticMaterialTemplate == null ||
                ReferenceEquals(OriginalMaterialTemplate, DiagnosticMaterialTemplate))
                return false;

            // Fail closed if another owner changed the reference after capture.
            if (Target.materialTemplate != OriginalMaterialTemplate)
                return false;

            Target.materialTemplate = DiagnosticMaterialTemplate;
            OwnsAssignment = Target.materialTemplate == DiagnosticMaterialTemplate;
            return OwnsAssignment;
        }

        public bool IsCurrentAssignment
        {
            get
            {
                return !OwnsAssignment ||
                    (Target != null && Target.materialTemplate == DiagnosticMaterialTemplate);
            }
        }

        public bool Restore()
        {
            if (!OwnsAssignment)
                return true;

            if (Target == null)
            {
                OwnsAssignment = false;
                return true;
            }

            // An external/runtime owner took the reference. Preserve it and
            // report failure instead of overwriting unrelated state.
            if (Target.materialTemplate != DiagnosticMaterialTemplate)
            {
                ExternalAuthorityDetected = true;
                OwnsAssignment = false;
                return false;
            }

            Target.materialTemplate = OriginalMaterialTemplate;
            bool restored = Target.materialTemplate == OriginalMaterialTemplate;
            if (restored)
                OwnsAssignment = false;
            return restored;
        }
    }

    /// <summary>
    /// Identifies only the active terrain objects currently mapped by the
    /// active exterior StreamingWorld. Pooled, detached, interior, and
    /// unrelated Terrain objects are not valid solid-albedo targets.
    /// </summary>
    public static class PortableRuntimeV2SteadyStateTerrainTargetDiscovery
    {
        public static bool IsOwnedByActiveExteriorWorld(
            StreamingWorld world,
            DaggerfallTerrain daggerfallTerrain,
            Terrain terrain)
        {
            if (world == null || !world.isActiveAndEnabled ||
                daggerfallTerrain == null || !daggerfallTerrain.gameObject.activeInHierarchy ||
                terrain == null || !terrain.isActiveAndEnabled ||
                daggerfallTerrain.GetComponent<Terrain>() != terrain)
                return false;

            GameObject mappedObject = world.GetTerrainFromPixel(
                daggerfallTerrain.MapPixelX,
                daggerfallTerrain.MapPixelY);
            return mappedObject == daggerfallTerrain.gameObject;
        }

        public static void CollectActiveExteriorTerrains(
            StreamingWorld world,
            List<Terrain> results)
        {
            if (results == null)
                throw new ArgumentNullException("results");

            results.Clear();
            if (world == null || !world.isActiveAndEnabled)
                return;

            HashSet<int> terrainIds = new HashSet<int>();
            DaggerfallTerrain[] daggerfallTerrains =
                UnityEngine.Object.FindObjectsOfType<DaggerfallTerrain>(true);
            for (int i = 0; i < daggerfallTerrains.Length; i++)
            {
                DaggerfallTerrain daggerfallTerrain = daggerfallTerrains[i];
                if (daggerfallTerrain == null || !daggerfallTerrain.gameObject.activeInHierarchy)
                    continue;

                Terrain terrain = daggerfallTerrain.GetComponent<Terrain>();
                if (!IsOwnedByActiveExteriorWorld(world, daggerfallTerrain, terrain) ||
                    !terrainIds.Add(terrain.GetInstanceID()))
                    continue;

                results.Add(terrain);
            }

            results.Sort(delegate(Terrain left, Terrain right)
            {
                return left.GetInstanceID().CompareTo(right.GetInstanceID());
            });
        }
    }

    public static class PortableRuntimeV2SteadyStateTerrainSolidAlbedo
    {
        public const string ShaderName =
            "Portable Runtime V2/Diagnostics/TerrainSolidAlbedo";
        public const string MaterialName =
            "PortableRuntimeV2.Dev.TerrainSolidAlbedo";

        public static Material CreateMaterial(out string error)
        {
            error = null;
            Shader shader = Shader.Find(ShaderName);
            if (shader == null)
            {
                error = "Diagnostic Terrain solid-albedo shader was not found: " + ShaderName;
                return null;
            }

            if (!shader.isSupported)
            {
                error = "Diagnostic Terrain solid-albedo shader is not supported by the active graphics API.";
                return null;
            }

            Material material = new Material(shader)
            {
                name = MaterialName,
                hideFlags = HideFlags.HideAndDontSave,
            };
            material.SetColor("_Color", new Color(0.5f, 0.5f, 0.5f, 1f));
            return material;
        }
    }

    public struct PortableRuntimeV2SteadyStateIsolationStatus
    {
        public PortableRuntimeV2SteadyStateIsolationMode Mode;
        public int ActiveTerrainCount;
        public int DrawHeightmapEnabledCount;
        public int TerrainNatureResidentCount;
        public int TerrainNatureEnabledCount;
        public int StockCombinedModelsResidentCount;
        public int StockCombinedModelsEnabledCount;
        public int TerrainSolidAlbedoOwnedCount;
        public int DistanceCullingOwnedCount;
        public int V2ResidentCount;
        public string LastRestore;
        public string LastError;

        public string ModeName
        {
            get { return PortableRuntimeV2SteadyStateIsolationPolicy.GetModeName(Mode); }
        }
    }

    /// <summary>
    /// Hidden owner for the physical development qualification controls.
    /// Scene discovery happens only at mode changes and lifecycle boundaries;
    /// steady-state Update only checks the bounded owned lists for staleness.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("")]
    internal sealed class PortableRuntimeV2SteadyStateIsolationOwner : MonoBehaviour
    {
        private readonly List<PortableRuntimeV2SteadyStateTerrainVisualState> terrainStates =
            new List<PortableRuntimeV2SteadyStateTerrainVisualState>();
        private readonly List<PortableRuntimeV2SteadyStateRendererVisualState> natureStates =
            new List<PortableRuntimeV2SteadyStateRendererVisualState>();
        private readonly List<PortableRuntimeV2SteadyStateRendererVisualState> combinedModelsStates =
            new List<PortableRuntimeV2SteadyStateRendererVisualState>();
        private readonly List<PortableRuntimeV2SteadyStateTerrainMaterialState> terrainSolidAlbedoStates =
            new List<PortableRuntimeV2SteadyStateTerrainMaterialState>();

        private readonly List<Terrain> activeTerrains = new List<Terrain>();
        private readonly List<MeshRenderer> terrainNatureRenderers = new List<MeshRenderer>();
        private readonly List<MeshRenderer> combinedModelsRenderers = new List<MeshRenderer>();
        private readonly List<MeshRenderer> v2Renderers = new List<MeshRenderer>();
        private readonly List<Terrain> terrainSolidAlbedoTerrains = new List<Terrain>();

        private PortableRuntimeV2SteadyStateIsolationMode mode =
            PortableRuntimeV2SteadyStateIsolationMode.NormalBaseline;
        private string lastRestore = "Not required";
        private string lastError;
        private bool subscribed;
        private bool lastControllerChordHeld;
        private bool pendingSceneSummary;
        private Material terrainSolidAlbedoMaterial;
        private static bool diagnosticChordConsumed;

        public PortableRuntimeV2SteadyStateIsolationMode Mode
        {
            get { return mode; }
        }

        private void Awake()
        {
            DontDestroyOnLoad(gameObject);
            RefreshSceneSummary();
#if PORTABLE_RUNTIME_V2_ISOLATION
            Debug.Log("PORTABLE_RUNTIME_V2_ISOLATION controller=installed overlay=DEV mode=NormalBaseline");
#endif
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
            bool chordHeld = IsDiagnosticInputChordHeld;
            if (PortableRuntimeV2SteadyStateIsolationInputPolicy.IsNewControllerChord(
                    chordHeld, lastControllerChordHeld))
            {
                string error;
                if (!PortableRuntimeV2SteadyStateIsolationController.CycleCityLightingMode(
                        out error))
                {
                    Debug.LogWarning(
                        "PORTABLE_RUNTIME_V2_CITY_LIGHTS input=mode-cycle " +
                        "result=failed error=" +
                        (error ?? "unknown"));
                }
            }
            lastControllerChordHeld = chordHeld;

            if (pendingSceneSummary && mode == PortableRuntimeV2SteadyStateIsolationMode.NormalBaseline)
            {
                pendingSceneSummary = false;
                RefreshSceneSummary();
            }

            if (mode != PortableRuntimeV2SteadyStateIsolationMode.NormalBaseline &&
                !OwnedTargetsRemainValid())
            {
                string error;
                if (!RestoreCurrent(out error))
                    lastError = error;
                mode = PortableRuntimeV2SteadyStateIsolationMode.NormalBaseline;
                pendingSceneSummary = true;
            }
        }

        private void OnGUI()
        {
            if (!PortableRuntimeV2Config.IsolationInstrumentationEnabled || !Application.isPlaying)
                return;

            GUI.depth = -500;
            int width = Mathf.Min(Mathf.Max(Screen.width - 16, 280), 520);
            const int height = 132;
            Rect box = new Rect(8, 8, width, height);
            GUI.Box(box, GUIContent.none);

            PortableRuntimeV2SteadyStateIsolationStatus status = GetStatus();
            string culling = status.Mode ==
                PortableRuntimeV2SteadyStateIsolationMode.DistanceCulling650600
                ? status.DistanceCullingOwnedCount.ToString(CultureInfo.InvariantCulture)
                : "-";
            string error = string.IsNullOrEmpty(status.LastError) ? "none" : status.LastError;
            float deltaTime = Time.unscaledDeltaTime;
            float fps = deltaTime > 0f ? 1f / deltaTime : 0f;
            string text = string.Format(
                CultureInfo.InvariantCulture,
                "STEADY ISO [DEV]  City lights: {0}  FPS: {1:0.0}  Isolation: {2}\n" +
                "Terrain {3}/{4}  Nature {5}/{6}  CombinedModels {7}/{8}\n" +
                "Solid-owned {9}  V2 resident {10}  Culling-owned {11}\n" +
                "Restore: {12}\n" +
                "Error: {13}\n" +
                "Cycle: L1+R1+L3 (held chord)  |  Editor: F7+F10",
                PortableRuntimeV2ExteriorStreetLightModes.GetDiagnosticModeLabel(),
                fps,
                status.ModeName,
                status.ActiveTerrainCount,
                status.DrawHeightmapEnabledCount,
                status.TerrainNatureResidentCount,
                status.TerrainNatureEnabledCount,
                status.StockCombinedModelsResidentCount,
                status.StockCombinedModelsEnabledCount,
                status.TerrainSolidAlbedoOwnedCount,
                status.V2ResidentCount,
                culling,
                status.LastRestore,
                error);

            GUIStyle style = new GUIStyle(GUI.skin.label);
            style.fontSize = Mathf.Clamp(Screen.height / 43, 10, 18);
            style.normal.textColor = Color.white;
            GUI.Label(new Rect(box.x + 7, box.y + 5, box.width - 14, box.height - 10), text, style);
        }

        private void OnDisable()
        {
            Unsubscribe();
            string error;
            RestoreCurrent(out error);
        }

        private void OnDestroy()
        {
            string error;
            RestoreCurrent(out error);
            Unsubscribe();
            PortableRuntimeV2SteadyStateIsolationController.ClearOwner(this);
        }

        public bool SetMode(
            PortableRuntimeV2SteadyStateIsolationMode nextMode,
            out string error)
        {
            error = null;
            if (!Application.isPlaying)
            {
                error = "Steady-state physical isolation requires Play Mode.";
                lastError = error;
                return false;
            }

            if (mode == nextMode)
                return true;

            if (!RestoreCurrent(out error))
            {
                lastError = error;
                return false;
            }

            lastError = null;

            // The existing accepted culler is the only implementation of the
            // 650/600 path. Any broad renderer-off mode must first release it.
            if (nextMode != PortableRuntimeV2SteadyStateIsolationMode.DistanceCulling650600)
            {
                if (!PortableRuntimeV2ExteriorCombinedModelsDistanceCulling.DisableAndRestore(out error))
                {
                    lastError = error;
                    return false;
                }
            }

            if (nextMode == PortableRuntimeV2SteadyStateIsolationMode.DistanceCulling650600)
            {
                if (!PortableRuntimeV2ExteriorCombinedModelsDistanceCulling.EnableQualification(out error))
                {
                    string disableError;
                    PortableRuntimeV2ExteriorCombinedModelsDistanceCulling.DisableAndRestore(out disableError);
                    mode = PortableRuntimeV2SteadyStateIsolationMode.NormalBaseline;
                    if (string.IsNullOrEmpty(error))
                        error = "Distance culling requires a ready gameplay streaming target.";
                    if (!string.IsNullOrEmpty(disableError))
                        error += " Restore: " + disableError;
                    lastError = error;
                    RefreshSceneSummary();
                    return false;
                }

                mode = nextMode;
                lastError = null;
                RefreshSceneSummary();
                return true;
            }

            RefreshSceneSummary();
            bool applied = true;
            switch (nextMode)
            {
                case PortableRuntimeV2SteadyStateIsolationMode.TerrainVisualOff:
                    applied = ApplyTerrainVisualOff(out error);
                    break;
                case PortableRuntimeV2SteadyStateIsolationMode.TerrainNatureVisualOff:
                    applied = ApplyTerrainNatureVisualOff(out error);
                    break;
                case PortableRuntimeV2SteadyStateIsolationMode.CombinedModelsVisualOff:
                    applied = ApplyCombinedModelsVisualOff(out error);
                    break;
                case PortableRuntimeV2SteadyStateIsolationMode.TerrainSolidAlbedo:
                    applied = ApplyTerrainSolidAlbedo(out error);
                    break;
                case PortableRuntimeV2SteadyStateIsolationMode.NormalBaseline:
                    applied = true;
                    break;
            }

            if (!applied)
            {
                string restoreError;
                RestoreOwnedVisualStates(out restoreError);
                mode = PortableRuntimeV2SteadyStateIsolationMode.NormalBaseline;
                lastError = string.IsNullOrEmpty(restoreError)
                    ? error
                    : error + " Restore: " + restoreError;
                RefreshSceneSummary();
                return false;
            }

            mode = nextMode;
            RefreshSceneSummary();
            return true;
        }

        public PortableRuntimeV2SteadyStateIsolationStatus GetStatus()
        {
            PortableRuntimeV2SteadyStateIsolationStatus status = new PortableRuntimeV2SteadyStateIsolationStatus
            {
                Mode = mode,
                ActiveTerrainCount = activeTerrains.Count,
                DrawHeightmapEnabledCount = CountEnabledTerrainHeightmaps(),
                TerrainNatureResidentCount = terrainNatureRenderers.Count,
                TerrainNatureEnabledCount = CountEnabled(terrainNatureRenderers),
                StockCombinedModelsResidentCount = combinedModelsRenderers.Count,
                StockCombinedModelsEnabledCount = CountEnabled(combinedModelsRenderers),
                TerrainSolidAlbedoOwnedCount = terrainSolidAlbedoStates.Count,
                DistanceCullingOwnedCount = -1,
                V2ResidentCount = v2Renderers.Count,
                LastRestore = lastRestore,
                LastError = lastError,
            };

            if (mode == PortableRuntimeV2SteadyStateIsolationMode.DistanceCulling650600)
            {
                PortableRuntimeV2ExteriorCombinedModelsDistanceCullingStatus cullingStatus =
                    PortableRuntimeV2ExteriorCombinedModelsDistanceCulling.GetStatus();
                status.DistanceCullingOwnedCount = cullingStatus.ManagerOwnedDisabledCount;
                if (!string.IsNullOrEmpty(cullingStatus.LastError))
                    status.LastError = cullingStatus.LastError;
            }

            return status;
        }

        private bool ApplyTerrainVisualOff(out string error)
        {
            error = null;
            for (int i = 0; i < activeTerrains.Count; i++)
            {
                PortableRuntimeV2SteadyStateTerrainVisualState state =
                    new PortableRuntimeV2SteadyStateTerrainVisualState(activeTerrains[i]);
                terrainStates.Add(state);
                if (!state.ApplyOff())
                {
                    error = "Terrain.drawHeightmap isolation failed closed for " +
                        activeTerrains[i].name + ".";
                    return false;
                }
            }
            return true;
        }

        private bool ApplyTerrainNatureVisualOff(out string error)
        {
            error = null;
            for (int i = 0; i < terrainNatureRenderers.Count; i++)
            {
                MeshRenderer renderer = terrainNatureRenderers[i];
                PortableRuntimeV2SteadyStateRendererVisualState state =
                    new PortableRuntimeV2SteadyStateRendererVisualState(renderer);
                natureStates.Add(state);
                if (!state.ApplyOff())
                {
                    error = "Terrain nature renderer isolation failed closed for " +
                        renderer.name + ".";
                    return false;
                }
            }
            return true;
        }

        private bool ApplyCombinedModelsVisualOff(out string error)
        {
            error = null;
            int skippedAuthorityCount = 0;
            for (int i = 0; i < combinedModelsRenderers.Count; i++)
            {
                MeshRenderer renderer = combinedModelsRenderers[i];
                if (PortableRuntimeV2ExteriorRendererAuthorityRegistry.GetAuthorityKind(renderer) !=
                    PortableRuntimeV2ExteriorRendererAuthorityKind.None)
                {
                    skippedAuthorityCount++;
                    continue;
                }

                int rendererId = renderer.GetInstanceID();
                PortableRuntimeV2SteadyStateRendererVisualState state =
                    new PortableRuntimeV2SteadyStateRendererVisualState(
                        renderer,
                        delegate
                        {
                            return PortableRuntimeV2ExteriorRendererAuthorityRegistry.GetAuthorityKind(renderer) ==
                                PortableRuntimeV2ExteriorRendererAuthorityKind.None &&
                                renderer != null && renderer.GetInstanceID() == rendererId;
                        });
                combinedModelsStates.Add(state);
                if (!state.ApplyOff())
                {
                    error = "CombinedModels renderer isolation failed closed for " +
                        renderer.name + ".";
                    return false;
                }
            }

            if (skippedAuthorityCount > 0)
            {
                error = "CombinedModels isolation skipped " + skippedAuthorityCount.ToString(
                    CultureInfo.InvariantCulture) + " renderer(s) claimed by another authority.";
                // Skipping claimed renderers is a safe, non-fatal result.
                lastError = error;
                error = null;
            }
            return true;
        }

        private bool ApplyTerrainSolidAlbedo(out string error)
        {
            error = null;
            if (terrainSolidAlbedoTerrains.Count == 0)
            {
                error = "No active exterior StreamingWorld Terrain targets were found.";
                return false;
            }

            for (int i = 0; i < terrainSolidAlbedoTerrains.Count; i++)
            {
                Terrain terrain = terrainSolidAlbedoTerrains[i];
                if (terrain == null || !terrain.isActiveAndEnabled ||
                    terrain.terrainData == null || !terrain.drawHeightmap)
                {
                    error = "Terrain solid-albedo isolation requires every owned Terrain " +
                        "to remain active, data-backed, and drawHeightmap=true.";
                    return false;
                }
            }

            terrainSolidAlbedoMaterial =
                PortableRuntimeV2SteadyStateTerrainSolidAlbedo.CreateMaterial(out error);
            if (terrainSolidAlbedoMaterial == null)
                return false;

            for (int i = 0; i < terrainSolidAlbedoTerrains.Count; i++)
            {
                PortableRuntimeV2SteadyStateTerrainMaterialState state =
                    new PortableRuntimeV2SteadyStateTerrainMaterialState(
                        terrainSolidAlbedoTerrains[i],
                        terrainSolidAlbedoMaterial);
                terrainSolidAlbedoStates.Add(state);
                if (!state.Apply())
                {
                    error = "Terrain materialTemplate isolation failed closed for " +
                        terrainSolidAlbedoTerrains[i].name + ".";
                    return false;
                }
            }

            return true;
        }

        private bool RestoreCurrent(out string error)
        {
            error = null;
            bool restored = RestoreOwnedVisualStates(out error);

            if (mode == PortableRuntimeV2SteadyStateIsolationMode.DistanceCulling650600)
            {
                string cullingError;
                if (!PortableRuntimeV2ExteriorCombinedModelsDistanceCulling.DisableAndRestore(out cullingError))
                {
                    restored = false;
                    if (string.IsNullOrEmpty(error))
                        error = cullingError;
                    else
                        error += " " + cullingError;
                }
            }

            if (restored)
            {
                lastRestore = "Restored";
                mode = PortableRuntimeV2SteadyStateIsolationMode.NormalBaseline;
            }
            else
            {
                lastRestore = "FAILED";
            }
            return restored;
        }

        private bool RestoreOwnedVisualStates(out string error)
        {
            error = null;
            bool restored = true;
            for (int i = 0; i < terrainStates.Count; i++)
            {
                if (!terrainStates[i].Restore())
                {
                    restored = false;
                    error = "Terrain.drawHeightmap restoration failed.";
                }
            }
            for (int i = 0; i < natureStates.Count; i++)
            {
                if (!natureStates[i].Restore())
                {
                    restored = false;
                    error = "Terrain nature renderer restoration failed.";
                }
            }
            for (int i = 0; i < combinedModelsStates.Count; i++)
            {
                if (!combinedModelsStates[i].Restore())
                {
                    restored = false;
                    error = "CombinedModels renderer restoration failed.";
                }
            }
            for (int i = 0; i < terrainSolidAlbedoStates.Count; i++)
            {
                if (!terrainSolidAlbedoStates[i].Restore())
                {
                    restored = false;
                    error = "Terrain materialTemplate restoration failed closed; " +
                        "an external authority retained its reference.";
                }
            }

            Material diagnosticMaterial = terrainSolidAlbedoMaterial;

            terrainStates.Clear();
            natureStates.Clear();
            combinedModelsStates.Clear();
            terrainSolidAlbedoStates.Clear();
            terrainSolidAlbedoMaterial = null;

            DestroySolidAlbedoMaterialIfUnreferenced(diagnosticMaterial);
            return restored;
        }

        private bool OwnedTargetsRemainValid()
        {
            for (int i = 0; i < terrainStates.Count; i++)
                if (terrainStates[i].Target == null)
                    return false;
            for (int i = 0; i < natureStates.Count; i++)
                if (natureStates[i].Target == null)
                    return false;
            for (int i = 0; i < combinedModelsStates.Count; i++)
                if (combinedModelsStates[i].Target == null)
                    return false;
            for (int i = 0; i < terrainSolidAlbedoStates.Count; i++)
            {
                if (terrainSolidAlbedoStates[i].Target == null ||
                    !terrainSolidAlbedoStates[i].IsCurrentAssignment)
                    return false;
            }
            return true;
        }

        private void RefreshSceneSummary()
        {
            activeTerrains.Clear();
            terrainNatureRenderers.Clear();
            combinedModelsRenderers.Clear();
            v2Renderers.Clear();
            terrainSolidAlbedoTerrains.Clear();

            try
            {
                Terrain[] terrains = UnityEngine.Object.FindObjectsOfType<Terrain>(true);
                for (int i = 0; i < terrains.Length; i++)
                {
                    Terrain terrain = terrains[i];
                    if (terrain != null && terrain.isActiveAndEnabled)
                        activeTerrains.Add(terrain);
                }

                HashSet<int> natureIds = new HashSet<int>();
                DaggerfallTerrain[] dfTerrains =
                    UnityEngine.Object.FindObjectsOfType<DaggerfallTerrain>(true);
                for (int i = 0; i < dfTerrains.Length; i++)
                {
                    DaggerfallTerrain dfTerrain = dfTerrains[i];
                    if (dfTerrain == null || !dfTerrain.gameObject.activeInHierarchy)
                        continue;

                    DaggerfallBillboardBatch[] batches =
                        dfTerrain.GetComponentsInChildren<DaggerfallBillboardBatch>(true);
                    for (int j = 0; j < batches.Length; j++)
                    {
                        DaggerfallBillboardBatch batch = batches[j];
                        if (batch == null || !batch.gameObject.activeInHierarchy)
                            continue;
                        MeshRenderer renderer = batch.GetComponent<MeshRenderer>();
                        if (renderer != null && natureIds.Add(renderer.GetInstanceID()))
                            terrainNatureRenderers.Add(renderer);
                    }
                }

                HashSet<int> combinedIds = new HashSet<int>();
                MeshRenderer[] meshRenderers =
                    UnityEngine.Object.FindObjectsOfType<MeshRenderer>(true);
                for (int i = 0; i < meshRenderers.Length; i++)
                {
                    MeshRenderer renderer = meshRenderers[i];
                    if (renderer == null || !renderer.gameObject.activeInHierarchy)
                        continue;

                    if (PortableRuntimeV2ExteriorCombinedModelsDistanceCullingManager
                        .IsEligibleNormalExteriorCombinedModels(renderer) &&
                        combinedIds.Add(renderer.GetInstanceID()))
                    {
                        combinedModelsRenderers.Add(renderer);
                    }

                    if (IsV2RendererName(renderer.gameObject.name))
                        v2Renderers.Add(renderer);
                }

                SortByInstanceId(activeTerrains);
                SortByInstanceId(terrainNatureRenderers);
                SortByInstanceId(combinedModelsRenderers);
                SortByInstanceId(v2Renderers);

                StreamingWorld[] worlds =
                    UnityEngine.Object.FindObjectsOfType<StreamingWorld>(true);
                for (int i = 0; i < worlds.Length; i++)
                {
                    StreamingWorld world = worlds[i];
                    if (world == null || !world.isActiveAndEnabled)
                        continue;

                    PortableRuntimeV2SteadyStateTerrainTargetDiscovery
                        .CollectActiveExteriorTerrains(world, terrainSolidAlbedoTerrains);
                    if (terrainSolidAlbedoTerrains.Count > 0)
                        break;
                }
            }
            catch (Exception exception)
            {
                lastError = "Scene summary failed: " + exception.GetType().Name + ": " + exception.Message;
            }
        }

        private int CountEnabledTerrainHeightmaps()
        {
            int count = 0;
            for (int i = 0; i < activeTerrains.Count; i++)
                if (activeTerrains[i] != null && activeTerrains[i].drawHeightmap)
                    count++;
            return count;
        }

        private static int CountEnabled(List<MeshRenderer> renderers)
        {
            int count = 0;
            for (int i = 0; i < renderers.Count; i++)
                if (renderers[i] != null && renderers[i].enabled)
                    count++;
            return count;
        }

        private static bool IsV2RendererName(string name)
        {
            return !string.IsNullOrEmpty(name) &&
                (name.StartsWith("PortableRuntimeV2.", StringComparison.Ordinal) ||
                 name.IndexOf("LegacyFallback", StringComparison.Ordinal) >= 0);
        }

        private static void SortByInstanceId<T>(List<T> objects)
            where T : UnityEngine.Object
        {
            objects.Sort(delegate(T left, T right)
            {
                return left.GetInstanceID().CompareTo(right.GetInstanceID());
            });
        }

        private static void DestroySolidAlbedoMaterialIfUnreferenced(Material material)
        {
            if (material == null)
                return;

            Terrain[] terrains = UnityEngine.Object.FindObjectsOfType<Terrain>(true);
            for (int i = 0; i < terrains.Length; i++)
            {
                if (terrains[i] != null && terrains[i].materialTemplate == material)
                    return;
            }

            if (Application.isPlaying)
                UnityEngine.Object.Destroy(material);
            else
                UnityEngine.Object.DestroyImmediate(material);
        }

        private void ResetForLifecycle(string cause)
        {
            string error;
            bool restored = RestoreCurrent(out error);
            if (!restored)
                lastError = error;
            lastRestore = restored ? "Restored (" + cause + ")" : "FAILED (" + cause + ")";
            mode = PortableRuntimeV2SteadyStateIsolationMode.NormalBaseline;
            pendingSceneSummary = true;
        }

        private void DaggerfallUnity_OnReady()
        {
            ResetForLifecycle("DaggerfallUnityReady");
        }

        private void StreamingWorld_OnReady()
        {
            ResetForLifecycle("StreamingWorldReady");
        }

        private void StreamingWorld_OnUpdateTerrainsStart()
        {
            ResetForLifecycle("StreamingWorldUpdateStart");
        }

        private void StreamingWorld_OnUpdateTerrainsEnd()
        {
            pendingSceneSummary = true;
        }

        private void StreamingWorld_OnClearStreamingWorld()
        {
            ResetForLifecycle("StreamingWorldCleared");
        }

        private void StreamingWorld_OnUpdateLocationGameObject(GameObject locationObject, bool allowYield)
        {
            ResetForLifecycle("LocationLayoutChanged");
        }

        private void StreamingWorld_OnAvailableLocationGameObject()
        {
            pendingSceneSummary = true;
        }

        private void StreamingWorld_OnTeleportToCoordinates(DFPosition worldPosition)
        {
            ResetForLifecycle("TeleportObserved");
        }

        private void StreamingWorld_OnFloatingOriginChange()
        {
            ResetForLifecycle("FloatingOriginChanged");
        }

        private void SaveLoadManager_OnStartLoad(SaveData_v1 saveData)
        {
            ResetForLifecycle("SaveLoadStarted");
        }

        private void SaveLoadManager_OnLoad(SaveData_v1 saveData)
        {
            ResetForLifecycle("SaveLoadCompleted");
        }

        private void SceneManager_sceneUnloaded(Scene scene)
        {
            ResetForLifecycle("SceneUnloaded");
        }

        private void SceneManager_sceneLoaded(Scene scene, LoadSceneMode mode)
        {
            ResetForLifecycle("SceneLoaded");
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

        internal static bool IsDiagnosticInputChordHeld
        {
            get
            {
                if (!PortableRuntimeV2Config.IsolationInstrumentationEnabled)
                    return false;

                bool leftShoulderHeld = Input.GetKey(
                    PortableRuntimeV2SteadyStateIsolationInputPolicy.ControllerLeftShoulderKey);
                bool rightShoulderHeld = Input.GetKey(
                    PortableRuntimeV2SteadyStateIsolationInputPolicy.ControllerRightShoulderKey);
                bool leftStickHeld = Input.GetKey(
                    PortableRuntimeV2SteadyStateIsolationInputPolicy.ControllerLeftStickKey);
                bool f7Held = Input.GetKey(KeyCode.F7);
                bool f10Held = Input.GetKey(KeyCode.F10);
                bool controllerChord =
                    PortableRuntimeV2SteadyStateIsolationInputPolicy.IsControllerChordHeld(
                        leftShoulderHeld, rightShoulderHeld, leftStickHeld);
                bool editorKeyboardChord = f7Held && f10Held;
                bool anyChordButtonHeld = leftShoulderHeld || rightShoulderHeld ||
                    leftStickHeld || f7Held || f10Held;
                bool chordButtonReleased =
                    Input.GetKeyUp(
                        PortableRuntimeV2SteadyStateIsolationInputPolicy.ControllerLeftShoulderKey) ||
                    Input.GetKeyUp(
                        PortableRuntimeV2SteadyStateIsolationInputPolicy.ControllerRightShoulderKey) ||
                    Input.GetKeyUp(
                        PortableRuntimeV2SteadyStateIsolationInputPolicy.ControllerLeftStickKey) ||
                    Input.GetKeyUp(KeyCode.F7) ||
                    Input.GetKeyUp(KeyCode.F10);

                if (controllerChord || editorKeyboardChord)
                    diagnosticChordConsumed = true;

                bool suppress = controllerChord || editorKeyboardChord ||
                    diagnosticChordConsumed;

                // Keep the release frame consumed so GetKeyUp cannot fall
                // through to Pause/Rest or another UI action.
                if (diagnosticChordConsumed && !anyChordButtonHeld && !chordButtonReleased)
                    diagnosticChordConsumed = false;

                return suppress;
            }
        }
    }

    /// <summary>
    /// Static development façade used by the physical chord, Editor tests,
    /// and the existing qualification tooling. Release builds do not contain
    /// this control surface.
    /// </summary>
    public static class PortableRuntimeV2SteadyStateIsolationController
    {
        public const string OwnerObjectName = "PortableRuntimeV2.SteadyStateIsolation";

        private static PortableRuntimeV2SteadyStateIsolationOwner owner;

        public static bool IsControllerChordHeld
        {
            get { return PortableRuntimeV2SteadyStateIsolationOwner.IsDiagnosticInputChordHeld; }
        }

        public static bool SetMode(
            PortableRuntimeV2SteadyStateIsolationMode mode,
            out string error)
        {
            error = null;
            if (!PortableRuntimeV2Config.IsolationInstrumentationEnabled)
            {
                error = "Portable Runtime V2 instrumentation is disabled.";
                return false;
            }

            if (!Application.isPlaying)
            {
                error = "Steady-state physical isolation requires Play Mode.";
                return false;
            }

            PortableRuntimeV2SteadyStateIsolationOwner current = EnsureOwner();
            return current != null && current.SetMode(mode, out error);
        }

        public static bool CycleMode(out string error)
        {
            PortableRuntimeV2SteadyStateIsolationMode current = GetStatus().Mode;
            return SetMode(PortableRuntimeV2SteadyStateIsolationPolicy.NextMode(current), out error);
        }

        public static bool CycleCityLightingMode(out string error)
        {
            error = null;
            if (!PortableRuntimeV2Config.IsolationInstrumentationEnabled)
            {
                error = "Portable Runtime V2 instrumentation is disabled.";
                return false;
            }

            if (!Application.isPlaying)
            {
                error = "City-light diagnostic cycling requires Play Mode.";
                return false;
            }

            return PortableRuntimeV2ExteriorStreetLightModes.CycleDiagnosticMode(out error);
        }

        public static PortableRuntimeV2SteadyStateIsolationStatus GetStatus()
        {
            if (owner != null)
                return owner.GetStatus();

            return new PortableRuntimeV2SteadyStateIsolationStatus
            {
                Mode = PortableRuntimeV2SteadyStateIsolationMode.NormalBaseline,
                DistanceCullingOwnedCount = -1,
                LastRestore = "Not instantiated",
                LastError = null,
            };
        }

        internal static void ClearOwner(PortableRuntimeV2SteadyStateIsolationOwner value)
        {
            if (owner == value)
                owner = null;
        }

        private static PortableRuntimeV2SteadyStateIsolationOwner EnsureOwner()
        {
            if (owner == null)
                owner = FindExistingOwner();

            if (owner != null)
            {
                if (!owner.enabled)
                    owner.enabled = true;
                return owner;
            }

            GameObject gameObject = GameObject.Find(OwnerObjectName);
            if (gameObject == null)
                gameObject = new GameObject(OwnerObjectName);

            gameObject.hideFlags = HideFlags.HideAndDontSave;
            UnityEngine.Object.DontDestroyOnLoad(gameObject);
            owner = gameObject.AddComponent<PortableRuntimeV2SteadyStateIsolationOwner>();
            return owner;
        }

        private static PortableRuntimeV2SteadyStateIsolationOwner FindExistingOwner()
        {
            GameObject existingObject = GameObject.Find(OwnerObjectName);
            return existingObject != null
                ? existingObject.GetComponent<PortableRuntimeV2SteadyStateIsolationOwner>()
                : null;
        }

        private static void RetireOwner()
        {
            if (owner == null)
                owner = FindExistingOwner();

            if (owner == null)
            {
                GameObject orphan = GameObject.Find(OwnerObjectName);
                if (orphan != null)
                {
                    if (Application.isPlaying)
                        UnityEngine.Object.Destroy(orphan);
                    else
                        UnityEngine.Object.DestroyImmediate(orphan);
                }
                return;
            }

            PortableRuntimeV2SteadyStateIsolationOwner existing = owner;
            owner = null;
            existing.enabled = false;
            if (Application.isPlaying)
                UnityEngine.Object.Destroy(existing.gameObject);
            else
                UnityEngine.Object.DestroyImmediate(existing.gameObject);
        }

#if UNITY_EDITOR
        /// <summary>
        /// Applies the explicit Editor diagnostic menu toggle immediately.
        /// Disabling first disables the owner so OnDisable restores its visual
        /// state and removes its event subscriptions before the object retires.
        /// </summary>
        public static void SetEditorDiagnosticsEnabled(bool enabled)
        {
            PortableRuntimeV2Config.IsolationInstrumentationEnabled = enabled;

            if (enabled)
            {
                if (Application.isPlaying && owner == null)
                    EnsureOwner();
                return;
            }

            RetireOwner();
        }
#endif

#if UNITY_EDITOR || DEVELOPMENT_BUILD || PORTABLE_RUNTIME_V2_ISOLATION
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Install()
        {
            if (PortableRuntimeV2Config.IsolationInstrumentationEnabled)
                EnsureOwner();
            else
                RetireOwner();
        }
#endif
    }
}
#endif
