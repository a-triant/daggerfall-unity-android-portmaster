#if PORTABLE_RUNTIME_V2_DIAGNOSTIC_TOOLBOX
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Utility;
using UnityEngine;
using UnityEngine.SceneManagement;
using Wenzil.Console;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    public enum PortableRuntimeV2ToolboxFeature : byte
    {
        MobileMotor,
        MobileBillboardUpdate,
        MobileBillboardAnimation,
        Population,
        EnemyAI,
        EnemyMotor,
        EnemySenses,
        EnemyAttack,
        EnemySounds,
        MobileUnitUpdate,
        MobileUnitAnimation,
        EntityBackground,
        EntityEffects,
        AudioUpdate,
        AudioFull,
        AudioOutputMute,
        BillboardAnimation,
        BillboardUpdate,
        BillboardBatchAnimation,
        AnimatedMaterial,
        DaggerfallLightUpdates,
        DungeonLightHandler,
        DynamicPointLights,
        ActionCollision,
        NearbyObjects,
        WorldTime,
        GameManagerUpdate,
        NativePhysicsOff,
        WorldRenderOff,
        DynamicRenderOff,
        NonPlayerPhysicsQueries,
        NonPlayerCharacterController,
        Count,
    }

    public enum PortableRuntimeV2ToolboxLocality : byte
    {
        Mobiles,
        Enemies,
        EntityBackground,
        Audio,
        Billboards,
        Actions,
        DungeonLights,
        Count,
    }

    /// <summary>
    /// Release-style, diagnostic-only runtime switchboard. It has no save or
    /// PlayerPrefs state and is not compiled into production Players.
    /// </summary>
    [DefaultExecutionOrder(-32000)]
    public sealed class PortableRuntimeV2DiagnosticToolbox : MonoBehaviour
    {
        private enum Preset : byte
        {
            Stock,
            TimeScaleZero,
            Fixed40,
            Fixed30,
            AudioOff,
            MobilePeopleOff,
            EnemyAiOff,
            EnemyAllOff,
            EntityEffectsOff,
            AnimationsOff,
            PopulationWorldOff,
            DungeonLightsOff,
            ActionProximityOff,
            PhysicsOff,
            ActorsAllOff,
            BackgroundSimulationOff,
            SimulationAllOff,
            Near100,
            Near50,
            Near25,
            Near10,
            WorldRenderOff,
            DynamicRenderOff,
            Count,
        }

        private enum MenuItem : byte
        {
            Preset = 0,
            TimeScale = 1,
            FixedHz = 2,
            LocalitySystem = 3,
            LocalityRadius = 4,
            FeatureFirst = 5,
            FeatureLast = FeatureFirst + 31,
            Sample,
            Counts,
            ResetStock,
            Close,
        }

        private const string CommandName = "prv2diag";
        private const float StockFixedDeltaTime = 0.020000f;
        private const int SampleArrayCapacity = 16384;
        private const double OverlayChordHoldSeconds = 1.0;
        private const double OracleRefreshSeconds = 0.5;
        // The current GO-Super mapping routes Start to button 10 and Select to
        // button 11. Keep the port-owned Start+Select quit chord untouched.
        private const int SelectButton = 11;
        private const int StartButton = 10;
        private const int ButtonA = 0;
        private const int ButtonB = 1;
        private const int ButtonX = 2;
        private const int ButtonY = 3;
        private const int LeftTriggerPositiveKeyCode = 5012;
        private const int RightTriggerPositiveKeyCode = 5014;
        private const int DpadUp = 12;
        private const int DpadDown = 14;
        private const int DpadLeft = 15;
        private const int DpadRight = 13;

        private static readonly string[] PresetNames =
        {
            "STOCK", "TIMESCALE 0", "FIXED 40 HZ", "FIXED 30 HZ", "AUDIO OFF",
            "MOBILE PEOPLE OFF", "ENEMY AI OFF", "ENEMY ALL OFF", "ENTITY/EFFECTS OFF",
            "ANIMATIONS OFF", "POPULATION/WORLD OFF", "DUNGEON LIGHT UPDATES OFF",
            "ACTION/PROXIMITY OFF", "PHYSICS OFF (ORACLE)", "ACTORS ALL OFF",
            "BACKGROUND SIM OFF", "SIMULATION ALL OFF", "NEAR ONLY 100", "NEAR ONLY 50",
            "NEAR ONLY 25", "NEAR ONLY 10", "WORLD RENDER OFF", "DYNAMIC RENDER OFF",
        };

        private static readonly string[] FeatureNames =
        {
            "MobilePersonMotor", "MobilePersonBillboard", "MobilePerson animation", "PopulationManager",
            "GameManager DisableAI", "EnemyMotor", "EnemySenses", "EnemyAttack", "EnemySounds",
            "DaggerfallMobileUnit update", "DaggerfallMobileUnit animation", "Entity background updates",
            "Entity effects", "Audio source update", "Audio source full recurring", "Audio output mute",
            "Billboard animation", "DaggerfallBillboard update", "BillboardBatch animation",
            "AnimatedMaterial swaps", "DaggerfallLight updates", "DungeonLightHandler checks",
            "Dynamic point lights", "ActionCollision checks", "Nearby object scans", "WorldTime progression",
            "GameManager update ORACLE", "Native physics off ORACLE", "World render off ORACLE",
            "Dynamic render off ORACLE", "Non-player physics queries ORACLE", "Non-player CharacterController.Move ORACLE",
        };

        private static readonly string[] LocalityNames =
        {
            "Mobile people", "Enemies", "Entity background", "Audio", "Billboard animation",
            "Action/proximity", "Dungeon lights",
        };

        private static readonly float[] LocalityValues = { 0f, 100f, 50f, 25f, 10f, -1f };
        private static readonly string[] CountNames =
        {
            "MobilePersonNPC", "MobilePersonMotor", "MobilePersonBillboard", "EnemyMotor", "EnemySenses",
            "EnemyAttack", "EnemySounds", "DaggerfallMobileUnit", "DaggerfallEntityBehaviour",
            "EntityEffectManager", "DaggerfallAudioSource", "DaggerfallBillboard", "DaggerfallBillboardBatch",
            "DaggerfallActionCollision", "DaggerfallLight", "DungeonLightHandler", "Light",
            "PopulationManager", "DaggerfallRDBBlock", "DaggerfallLocation", "DaggerfallMesh",
        };

        private static PortableRuntimeV2DiagnosticToolbox owner;
        private static ulong featureMask;
        private static readonly float[] localityRadii = new float[(int)PortableRuntimeV2ToolboxLocality.Count];
        private static readonly long[] processedCounts = new long[(int)PortableRuntimeV2ToolboxFeature.Count];
        private static readonly long[] skippedCounts = new long[(int)PortableRuntimeV2ToolboxFeature.Count];
        private static readonly Dictionary<Renderer, bool> rendererStates = new Dictionary<Renderer, bool>();
        private static readonly Dictionary<Light, bool> lightStates = new Dictionary<Light, bool>();

        private static bool overlayOpen;
        private static bool chordLatched;
        private static bool countersEnabled;
        private static bool countPageOpen;
        private static bool sampleActive;
        private static bool hasOriginalPhysicsMode;
        private static bool hasOriginalAudioVolume;
        private static bool hasOriginalAiValue;
        private static bool worldCameraCaptured;
        private static int cachedInputFrame = -1;
        private static bool cachedChordCanToggle;
        private static int selectedItem;
        private static int selectedPreset;
        private static int selectedLocality;
        private static int selectedRadius;
        private static string currentPreset = "STOCK";
        private static string latestSample = "No sample yet";
        private static string countPageText = string.Empty;
        private static string latestCountText = "not captured";
        private static string sampleStateAtStart = string.Empty;
        private static string sampleCountsAtStart = string.Empty;
        private static string sampleContextAtStart = string.Empty;
        private static double chordStartTime;
        private static double sampleStartTime;
        private static double nextOracleRefresh;
        private static float sampleDuration;
        private static float sampleTimeSum;
        private static float sampleMaxFrameTime;
        private static int sampleFrameCount;
        private static int sampleStoredFrameCount;
        private static int fixedStepCount;
        private static int sampleFixedStepsAtStart;
        private static int sampleOverflowFrames;
        private static readonly float[] sampleFrameTimes = new float[SampleArrayCapacity];
        private static SimulationMode originalPhysicsMode;
        private static float originalAudioVolume;
        private static GameManager aiOverrideManager;
        private static bool originalDisableAI;
        private static Camera worldRenderCamera;
        private static int originalWorldCullingMask;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSessionState()
        {
            featureMask = 0;
            Array.Clear(localityRadii, 0, localityRadii.Length);
            Array.Clear(processedCounts, 0, processedCounts.Length);
            Array.Clear(skippedCounts, 0, skippedCounts.Length);
            rendererStates.Clear();
            lightStates.Clear();
            owner = null;
            overlayOpen = false;
            chordLatched = false;
            countersEnabled = false;
            countPageOpen = false;
            sampleActive = false;
            hasOriginalPhysicsMode = false;
            hasOriginalAudioVolume = false;
            hasOriginalAiValue = false;
            worldCameraCaptured = false;
            cachedInputFrame = -1;
            selectedItem = 0;
            selectedPreset = 0;
            selectedLocality = 0;
            selectedRadius = 0;
            currentPreset = "STOCK";
            latestSample = "No sample yet";
            latestCountText = "not captured";
            countPageText = string.Empty;
            sampleFrameCount = 0;
            sampleStoredFrameCount = 0;
            fixedStepCount = 0;
            aiOverrideManager = null;
            chordStartTime = 0;
            nextOracleRefresh = 0;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Install()
        {
            if (owner != null)
                return;

            GameObject host = new GameObject("PortableRuntimeV2.DiagnosticToolbox");
            DontDestroyOnLoad(host);
            owner = host.AddComponent<PortableRuntimeV2DiagnosticToolbox>();
        }

        private void Awake()
        {
            if (owner != null && owner != this)
            {
                Destroy(gameObject);
                return;
            }

            owner = this;
            SceneManager.sceneLoaded += OnSceneLoaded;
            RegisterConsoleCommand();
            Debug.Log("[PRV2 DIAGNOSTICS] ready; hold L2+R2+SELECT for 1 second to open/close; fresh session is STOCK.");
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            if (owner == this)
            {
                ResetToStock();
                owner = null;
            }
        }

        private void OnApplicationQuit()
        {
            ResetToStock();
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            nextOracleRefresh = 0;
        }

        private void Update()
        {
            UpdateOverlayChord();
            if (overlayOpen)
                ReadOverlayControls();

            try
            {
                ReconcileAiOverride();
            }
            catch (Exception exception)
            {
                Debug.LogError("[PRV2 DIAGNOSTICS] AI oracle failed; restoring stock state: " + exception);
                featureMask &= ~(1UL << (int)PortableRuntimeV2ToolboxFeature.EnemyAI);
                RestoreSafely("AI flag", RestoreAiValue);
            }

            try
            {
                ReconcileWorldCamera();
            }
            catch (Exception exception)
            {
                Debug.LogError("[PRV2 DIAGNOSTICS] world-render oracle failed; restoring stock state: " + exception);
                featureMask &= ~(1UL << (int)PortableRuntimeV2ToolboxFeature.WorldRenderOff);
                RestoreSafely("world camera", RestoreWorldCamera);
            }
            if (sampleActive)
                CaptureFrameSample();
        }

        private void FixedUpdate()
        {
            fixedStepCount++;
        }

        private void LateUpdate()
        {
            double now = Time.realtimeSinceStartupAsDouble;
            if (now < nextOracleRefresh)
                return;

            nextOracleRefresh = now + OracleRefreshSeconds;
            try
            {
                if (IsEnabled(PortableRuntimeV2ToolboxFeature.DynamicRenderOff))
                    SuppressDynamicRenderers();
                if (IsEnabled(PortableRuntimeV2ToolboxFeature.DynamicPointLights))
                    SuppressPointLights();
            }
            catch (Exception exception)
            {
                Debug.LogError("[PRV2 DIAGNOSTICS] visual oracle failed; restoring stock state: " + exception);
                SetFeature(PortableRuntimeV2ToolboxFeature.DynamicRenderOff, false, false);
                SetFeature(PortableRuntimeV2ToolboxFeature.DynamicPointLights, false, false);
                RestoreRendererStates();
                RestoreLightStates();
            }
        }

        private void OnGUI()
        {
            if (!overlayOpen)
                return;

            int fontSize = Mathf.Clamp(Screen.width / 48, 12, 16);
            GUIStyle title = new GUIStyle(GUI.skin.label) { fontSize = fontSize + 2, fontStyle = FontStyle.Bold };
            GUIStyle label = new GUIStyle(GUI.skin.label) { fontSize = fontSize, wordWrap = true };
            float panelWidth = Mathf.Min(Screen.width - 16f, 900f);
            float panelHeight = countPageOpen ? Screen.height - 16f : 232f;
            GUI.Box(new Rect(8f, 8f, panelWidth, panelHeight), GUIContent.none);
            float x = 20f;
            float y = 16f;
            float width = panelWidth - 24f;
            float line = fontSize + 5f;
            GUI.Label(new Rect(x, y, width, line + 4f), "PORTABLE RUNTIME V2 DIAGNOSTICS", title);
            y += line + 8f;
            GUI.Label(new Rect(x, y, width, line),
                "Preset: " + currentPreset + "    TimeScale: " + Time.timeScale.ToString("0.##", CultureInfo.InvariantCulture) +
                "    Fixed Hz: " + (1f / Time.fixedDeltaTime).ToString("0", CultureInfo.InvariantCulture) +
                "    Physics: " + (IsEnabled(PortableRuntimeV2ToolboxFeature.NativePhysicsOff) ? "OFF ORACLE" : "STOCK"), label);
            y += line;
            GUI.Label(new Rect(x, y, width, line),
                "Mobile NPC: " + GetGroupStatus(MobileGroupFeatures) + "    Enemy AI: " + GetEnemyStatus() +
                "    Entity/effects: " + GetGroupStatus(EntityGroupFeatures), label);
            y += line;
            GUI.Label(new Rect(x, y, width, line),
                "Audio Updates: " + (IsEnabled(PortableRuntimeV2ToolboxFeature.AudioUpdate) || IsEnabled(PortableRuntimeV2ToolboxFeature.AudioFull) ? "OFF" : "STOCK") +
                "    Billboard anim: " + GetGroupStatus(AnimationGroupFeatures), label);
            y += line;
            GUI.Label(new Rect(x, y, width, line),
                "Population/World: " + GetGroupStatus(WorldGroupFeatures) +
                "    Dungeon lights: " + GetGroupStatus(LightGroupFeatures) +
                "    Locality: " + FormatLocalityRadius(localityRadii[selectedLocality]), label);
            y += line;

            GUI.Label(new Rect(x, y, width, line), "10s: " + latestSample, label);
            y += line + 3f;
            GUI.Label(new Rect(x, y, width, line + 2f),
                "> " + (selectedItem == 0 ? "Preset" : DescribeSelectedItem()) +
                "  [" + GetSelectedValue() + "]   (" + (selectedItem + 1) + "/" + GetMenuItemCount() + ")", label);
            y += line + 4f;

            if (countPageOpen && !string.IsNullOrEmpty(countPageText))
            {
                float remainingHeight = Mathf.Max(24f, panelHeight - y - 72f);
                GUI.Box(new Rect(x - 4f, y, width + 8f, remainingHeight), "LIVE COUNTS");
                GUI.Label(new Rect(x + 4f, y + 20f, width - 8f, remainingHeight - 24f), countPageText, label);
            }

            GUI.Label(new Rect(x, panelHeight - 58f, width, 20f),
                "D-pad Up/Down: select   Left/Right: change   A: apply   X: sample 10s   Y: RESET STOCK   B: close", label);
            GUI.Label(new Rect(x, panelHeight - 36f, width, 20f),
                "L2+R2+SELECT: toggle overlay   SELECT+START quit remains on the existing port path", label);
        }

        private static void UpdateOverlayChord()
        {
            bool chord = IsDiagnosticChordHeld();
            double now = Time.realtimeSinceStartupAsDouble;
            if (!chord)
            {
                chordLatched = false;
                chordStartTime = 0;
                return;
            }

            if (chordStartTime == 0)
                chordStartTime = now;
            if (chordLatched || now - chordStartTime < OverlayChordHoldSeconds)
                return;

            chordLatched = true;
            overlayOpen = !overlayOpen;
            countPageOpen = false;
        }

        private void ReadOverlayControls()
        {
            if (Pressed(KeyCode.JoystickButton1, KeyCode.B))
            {
                overlayOpen = false;
                countPageOpen = false;
                return;
            }

            if (Pressed(KeyCode.JoystickButton3, KeyCode.Y))
            {
                ResetToStock();
                return;
            }

            if (Pressed(KeyCode.JoystickButton2, KeyCode.X))
            {
                StartSample(10f);
                return;
            }

            if (Pressed((KeyCode)(330 + DpadUp), KeyCode.UpArrow))
                selectedItem = (selectedItem + GetMenuItemCount() - 1) % GetMenuItemCount();
            if (Pressed((KeyCode)(330 + DpadDown), KeyCode.DownArrow))
                selectedItem = (selectedItem + 1) % GetMenuItemCount();
            if (Pressed((KeyCode)(330 + DpadLeft), KeyCode.LeftArrow))
                ChangeSelectedValue(-1);
            if (Pressed((KeyCode)(330 + DpadRight), KeyCode.RightArrow))
                ChangeSelectedValue(1);
            if (Pressed(KeyCode.JoystickButton0, KeyCode.A, KeyCode.Return, KeyCode.Space))
                ActivateSelected();
        }

        private static bool Pressed(params KeyCode[] keys)
        {
            for (int i = 0; i < keys.Length; i++)
                if (Input.GetKeyDown(keys[i]))
                    return true;
            return false;
        }

        private static bool IsDiagnosticChordHeld()
        {
            CacheChordState();
            return cachedChordCanToggle;
        }

        private static void CacheChordState()
        {
            if (cachedInputFrame == Time.frameCount)
                return;

            cachedInputFrame = Time.frameCount;
            bool select = Input.GetKey((KeyCode)(330 + SelectButton));
            bool start = Input.GetKey((KeyCode)(330 + StartButton));
            bool l2 = Input.GetAxisRaw("Axis7") > 0.65f;
            bool r2 = Input.GetAxisRaw("Axis8") > 0.65f;
            bool chord = select && l2 && r2;
            // If Start+Select is held, leave that combination wholly to the
            // existing port quit behavior, even when both triggers are held.
            cachedChordCanToggle = chord && !start;
        }

        /// <summary>Called by InputManager only in the diagnostic Player.</summary>
        public static bool IsInputConsumed(KeyCode key)
        {
            CacheChordState();
            if (cachedChordCanToggle &&
                ((int)key == LeftTriggerPositiveKeyCode || (int)key == RightTriggerPositiveKeyCode))
                return true;
            if (key == (KeyCode)(330 + SelectButton) && cachedChordCanToggle)
                return true;
            if (!overlayOpen)
                return false;

            return key == KeyCode.JoystickButton0 || key == KeyCode.JoystickButton1 ||
                   key == KeyCode.JoystickButton2 || key == KeyCode.JoystickButton3 ||
                   key == (KeyCode)(330 + DpadUp) || key == (KeyCode)(330 + DpadDown) ||
                   key == (KeyCode)(330 + DpadLeft) || key == (KeyCode)(330 + DpadRight) ||
                   key == KeyCode.UpArrow || key == KeyCode.DownArrow ||
                   key == KeyCode.LeftArrow || key == KeyCode.RightArrow ||
                   key == KeyCode.Return || key == KeyCode.Space ||
                   key == KeyCode.A || key == KeyCode.B || key == KeyCode.X || key == KeyCode.Y;
        }

        public static bool ShouldSuppress(
            PortableRuntimeV2ToolboxFeature feature,
            Component ownerComponent,
            PortableRuntimeV2ToolboxLocality locality)
        {
            bool suppressed = IsEnabled(feature);
            if (!suppressed && locality != PortableRuntimeV2ToolboxLocality.Count && ownerComponent != null)
            {
                float radius = localityRadii[(int)locality];
                if (radius < 0f)
                    suppressed = true;
                else if (radius > 0f)
                {
                    Transform player = GetPlayerTransform();
                    suppressed = player != null &&
                        (ownerComponent.transform.position - player.position).sqrMagnitude > radius * radius;
                }
            }

            if ((feature == PortableRuntimeV2ToolboxFeature.EntityBackground ||
                 feature == PortableRuntimeV2ToolboxFeature.EntityEffects) && IsPlayerOwner(ownerComponent))
                suppressed = false;

            if (countersEnabled)
            {
                int index = (int)feature;
                if (suppressed)
                    skippedCounts[index]++;
                else
                    processedCounts[index]++;
            }
            return suppressed;
        }

        public static bool IsGameAiSuppressed
        {
            get { return IsEnabled(PortableRuntimeV2ToolboxFeature.EnemyAI); }
        }

        public static bool IsInputPollingSuppressed
        {
            get { return false; } // Kept false so SELECT+START and ordinary reset/close access are never gated.
        }

        public static bool IsEnabled(PortableRuntimeV2ToolboxFeature feature)
        {
            return (featureMask & (1UL << (int)feature)) != 0;
        }

        public static bool IsPlayerOwner(Component candidate)
        {
            GameManager manager = GameManager.Instance;
            if (candidate == null || manager == null || manager.PlayerObject == null)
                return false;
            Transform player = manager.PlayerObject.transform;
            return candidate.transform == player || candidate.transform.IsChildOf(player);
        }

        public static void SetFeature(
            PortableRuntimeV2ToolboxFeature feature,
            bool enabled,
            bool markCustom = true)
        {
            ulong bit = 1UL << (int)feature;
            if (enabled)
                featureMask |= bit;
            else
                featureMask &= ~bit;

            if (markCustom)
                currentPreset = "CUSTOM / MANUAL";
            try
            {
                if (feature == PortableRuntimeV2ToolboxFeature.AudioOutputMute)
                    ApplyAudioMute(enabled);
                else if (feature == PortableRuntimeV2ToolboxFeature.NativePhysicsOff)
                    ApplyPhysicsOff(enabled);
                else if (feature == PortableRuntimeV2ToolboxFeature.WorldRenderOff)
                    ApplyWorldRenderOff(enabled);
                else if (feature == PortableRuntimeV2ToolboxFeature.DynamicRenderOff && !enabled)
                    RestoreRendererStates();
                else if (feature == PortableRuntimeV2ToolboxFeature.DynamicPointLights && !enabled)
                    RestoreLightStates();
            }
            catch (Exception exception)
            {
                featureMask &= ~bit;
                Debug.LogError("[PRV2 DIAGNOSTICS] switch " + feature + " failed; disabling it and restoring its state: " + exception);
                RestoreFeatureStateSafely(feature);
            }
            nextOracleRefresh = 0;
        }

        public static void SetLocalityRadius(PortableRuntimeV2ToolboxLocality locality, float radius, bool markCustom = true)
        {
            if (locality == PortableRuntimeV2ToolboxLocality.Count)
                return;
            localityRadii[(int)locality] = radius;
            if (markCustom)
                currentPreset = "CUSTOM / MANUAL";
        }

        public static void SetAllLocalityRadii(float radius, bool markCustom = true)
        {
            for (int i = 0; i < localityRadii.Length; i++)
                localityRadii[i] = radius;
            if (markCustom)
                currentPreset = "CUSTOM / MANUAL";
        }

        public static void ResetToStock()
        {
            // Clear gates first so a failed restoration cannot leave managed
            // callback suppression active.
            featureMask = 0;
            Array.Clear(localityRadii, 0, localityRadii.Length);
            sampleActive = false;
            countersEnabled = false;
            Array.Clear(processedCounts, 0, processedCounts.Length);
            Array.Clear(skippedCounts, 0, skippedCounts.Length);
            currentPreset = "STOCK";
            selectedPreset = 0;
            countPageOpen = false;
            Time.timeScale = 1f;
            Time.fixedDeltaTime = StockFixedDeltaTime;

            RestoreSafely("native physics", RestorePhysicsMode);
            RestoreSafely("audio output", RestoreAudioMute);
            RestoreSafely("AI flag", RestoreAiValue);
            RestoreSafely("world camera", RestoreWorldCamera);
            RestoreSafely("dynamic renderers", RestoreRendererStates);
            RestoreSafely("point lights", RestoreLightStates);
            nextOracleRefresh = 0;
        }

        public static void ApplyPreset(string name)
        {
            Preset parsed;
            if (!TryParsePreset(name, out parsed))
                throw new ArgumentException("Unknown preset: " + name);
            ApplyPreset(parsed);
        }

        private static void ApplyPreset(Preset preset)
        {
            ResetToStock();
            switch (preset)
            {
                case Preset.TimeScaleZero:
                    Time.timeScale = 0f;
                    break;
                case Preset.Fixed40:
                    Time.fixedDeltaTime = 0.025000f;
                    break;
                case Preset.Fixed30:
                    Time.fixedDeltaTime = 0.033333333f;
                    break;
                case Preset.AudioOff:
                    SetFeature(PortableRuntimeV2ToolboxFeature.AudioUpdate, true, false);
                    SetFeature(PortableRuntimeV2ToolboxFeature.AudioFull, true, false);
                    break;
                case Preset.MobilePeopleOff:
                    SetMobilePeople(true);
                    break;
                case Preset.EnemyAiOff:
                    SetFeature(PortableRuntimeV2ToolboxFeature.EnemyAI, true, false);
                    break;
                case Preset.EnemyAllOff:
                    SetEnemyAll(true);
                    break;
                case Preset.EntityEffectsOff:
                    SetFeature(PortableRuntimeV2ToolboxFeature.EntityBackground, true, false);
                    SetFeature(PortableRuntimeV2ToolboxFeature.EntityEffects, true, false);
                    break;
                case Preset.AnimationsOff:
                    SetAnimations(true);
                    break;
                case Preset.PopulationWorldOff:
                    SetFeature(PortableRuntimeV2ToolboxFeature.Population, true, false);
                    SetFeature(PortableRuntimeV2ToolboxFeature.WorldTime, true, false);
                    break;
                case Preset.DungeonLightsOff:
                    SetFeature(PortableRuntimeV2ToolboxFeature.DaggerfallLightUpdates, true, false);
                    SetFeature(PortableRuntimeV2ToolboxFeature.DungeonLightHandler, true, false);
                    break;
                case Preset.ActionProximityOff:
                    SetFeature(PortableRuntimeV2ToolboxFeature.ActionCollision, true, false);
                    SetFeature(PortableRuntimeV2ToolboxFeature.NearbyObjects, true, false);
                    break;
                case Preset.PhysicsOff:
                    SetFeature(PortableRuntimeV2ToolboxFeature.NativePhysicsOff, true, false);
                    SetFeature(PortableRuntimeV2ToolboxFeature.NonPlayerPhysicsQueries, true, false);
                    SetFeature(PortableRuntimeV2ToolboxFeature.NonPlayerCharacterController, true, false);
                    break;
                case Preset.ActorsAllOff:
                    SetMobilePeople(true);
                    SetEnemyAll(true);
                    SetFeature(PortableRuntimeV2ToolboxFeature.EntityBackground, true, false);
                    SetFeature(PortableRuntimeV2ToolboxFeature.EntityEffects, true, false);
                    break;
                case Preset.BackgroundSimulationOff:
                    SetBackgroundSimulation(true);
                    break;
                case Preset.SimulationAllOff:
                    SetBackgroundSimulation(true);
                    SetFeature(PortableRuntimeV2ToolboxFeature.GameManagerUpdate, true, false);
                    SetFeature(PortableRuntimeV2ToolboxFeature.NativePhysicsOff, true, false);
                    Time.timeScale = 0f;
                    break;
                case Preset.Near100:
                    SetAllLocalityRadii(100f, false);
                    break;
                case Preset.Near50:
                    SetAllLocalityRadii(50f, false);
                    break;
                case Preset.Near25:
                    SetAllLocalityRadii(25f, false);
                    break;
                case Preset.Near10:
                    SetAllLocalityRadii(10f, false);
                    break;
                case Preset.WorldRenderOff:
                    SetFeature(PortableRuntimeV2ToolboxFeature.WorldRenderOff, true, false);
                    break;
                case Preset.DynamicRenderOff:
                    SetFeature(PortableRuntimeV2ToolboxFeature.DynamicRenderOff, true, false);
                    break;
            }

            currentPreset = PresetNames[(int)preset];
            selectedPreset = (int)preset;
        }

        private static void SetMobilePeople(bool value)
        {
            SetFeature(PortableRuntimeV2ToolboxFeature.MobileMotor, value, false);
            SetFeature(PortableRuntimeV2ToolboxFeature.MobileBillboardUpdate, value, false);
            SetFeature(PortableRuntimeV2ToolboxFeature.MobileBillboardAnimation, value, false);
            SetFeature(PortableRuntimeV2ToolboxFeature.Population, value, false);
        }

        private static void SetEnemyAll(bool value)
        {
            SetFeature(PortableRuntimeV2ToolboxFeature.EnemyAI, value, false);
            SetFeature(PortableRuntimeV2ToolboxFeature.EnemyMotor, value, false);
            SetFeature(PortableRuntimeV2ToolboxFeature.EnemySenses, value, false);
            SetFeature(PortableRuntimeV2ToolboxFeature.EnemyAttack, value, false);
            SetFeature(PortableRuntimeV2ToolboxFeature.EnemySounds, value, false);
            SetFeature(PortableRuntimeV2ToolboxFeature.MobileUnitUpdate, value, false);
            SetFeature(PortableRuntimeV2ToolboxFeature.MobileUnitAnimation, value, false);
            SetFeature(PortableRuntimeV2ToolboxFeature.NonPlayerPhysicsQueries, value, false);
            SetFeature(PortableRuntimeV2ToolboxFeature.NonPlayerCharacterController, value, false);
        }

        private static void SetAnimations(bool value)
        {
            SetFeature(PortableRuntimeV2ToolboxFeature.MobileBillboardAnimation, value, false);
            SetFeature(PortableRuntimeV2ToolboxFeature.MobileUnitAnimation, value, false);
            SetFeature(PortableRuntimeV2ToolboxFeature.BillboardAnimation, value, false);
            SetFeature(PortableRuntimeV2ToolboxFeature.BillboardBatchAnimation, value, false);
            SetFeature(PortableRuntimeV2ToolboxFeature.AnimatedMaterial, value, false);
            SetFeature(PortableRuntimeV2ToolboxFeature.DaggerfallLightUpdates, value, false);
        }

        private static void SetBackgroundSimulation(bool value)
        {
            SetMobilePeople(value);
            SetEnemyAll(value);
            SetFeature(PortableRuntimeV2ToolboxFeature.EntityBackground, value, false);
            SetFeature(PortableRuntimeV2ToolboxFeature.EntityEffects, value, false);
            SetFeature(PortableRuntimeV2ToolboxFeature.AudioUpdate, value, false);
            SetFeature(PortableRuntimeV2ToolboxFeature.AudioFull, value, false);
            SetFeature(PortableRuntimeV2ToolboxFeature.BillboardAnimation, value, false);
            SetFeature(PortableRuntimeV2ToolboxFeature.BillboardUpdate, value, false);
            SetFeature(PortableRuntimeV2ToolboxFeature.BillboardBatchAnimation, value, false);
            SetFeature(PortableRuntimeV2ToolboxFeature.AnimatedMaterial, value, false);
            SetFeature(PortableRuntimeV2ToolboxFeature.DaggerfallLightUpdates, value, false);
            SetFeature(PortableRuntimeV2ToolboxFeature.DungeonLightHandler, value, false);
            SetFeature(PortableRuntimeV2ToolboxFeature.ActionCollision, value, false);
            SetFeature(PortableRuntimeV2ToolboxFeature.NearbyObjects, value, false);
            SetFeature(PortableRuntimeV2ToolboxFeature.WorldTime, value, false);
            SetFeature(PortableRuntimeV2ToolboxFeature.NonPlayerPhysicsQueries, value, false);
            SetFeature(PortableRuntimeV2ToolboxFeature.NonPlayerCharacterController, value, false);
        }

        private void ChangeSelectedValue(int direction)
        {
            int featureFirst = (int)MenuItem.FeatureFirst;
            int featureLast = (int)MenuItem.FeatureLast;
            if (selectedItem == (int)MenuItem.Preset)
            {
                selectedPreset = Wrap(selectedPreset + direction, (int)Preset.Count);
                return;
            }
            if (selectedItem == (int)MenuItem.TimeScale)
            {
                Time.timeScale = Time.timeScale > 0.5f ? 0f : 1f;
                currentPreset = "CUSTOM / MANUAL";
                return;
            }
            if (selectedItem == (int)MenuItem.FixedHz)
            {
                float[] values = { 0.020000f, 0.025000f, 0.033333333f };
                int current = Mathf.Abs(Time.fixedDeltaTime - values[0]) < 0.0001f ? 0 :
                    Mathf.Abs(Time.fixedDeltaTime - values[1]) < 0.0001f ? 1 : 2;
                Time.fixedDeltaTime = values[Wrap(current + direction, values.Length)];
                currentPreset = "CUSTOM / MANUAL";
                return;
            }
            if (selectedItem == (int)MenuItem.LocalitySystem)
            {
                selectedLocality = Wrap(selectedLocality + direction, (int)PortableRuntimeV2ToolboxLocality.Count);
                return;
            }
            if (selectedItem == (int)MenuItem.LocalityRadius)
            {
                selectedRadius = Wrap(selectedRadius + direction, LocalityValues.Length);
                SetLocalityRadius((PortableRuntimeV2ToolboxLocality)selectedLocality, LocalityValues[selectedRadius]);
                return;
            }
            if (selectedItem >= featureFirst && selectedItem <= featureLast)
            {
                PortableRuntimeV2ToolboxFeature feature =
                    (PortableRuntimeV2ToolboxFeature)(selectedItem - featureFirst);
                SetFeature(feature, !IsEnabled(feature));
            }
        }

        private void ActivateSelected()
        {
            if (selectedItem == (int)MenuItem.Preset)
            {
                ApplyPreset((Preset)selectedPreset);
                return;
            }
            if (selectedItem == (int)MenuItem.Sample)
            {
                StartSample(10f);
                return;
            }
            if (selectedItem == (int)MenuItem.Counts)
            {
                countPageText = CaptureCounts();
                countPageOpen = true;
                latestCountText = "updated; see counts page/log";
                Debug.Log("[PRV2 COUNTS]\n" + countPageText);
                return;
            }
            if (selectedItem == (int)MenuItem.ResetStock)
            {
                ResetToStock();
                return;
            }
            if (selectedItem == (int)MenuItem.Close)
            {
                overlayOpen = false;
                countPageOpen = false;
                return;
            }
            ChangeSelectedValue(1);
        }

        private static int GetMenuItemCount()
        {
            return (int)MenuItem.Close + 1;
        }

        private string DescribeSelectedItem()
        {
            if (selectedItem == (int)MenuItem.TimeScale) return "TimeScale";
            if (selectedItem == (int)MenuItem.FixedHz) return "Fixed Hz";
            if (selectedItem == (int)MenuItem.LocalitySystem) return "Locality system";
            if (selectedItem == (int)MenuItem.LocalityRadius) return "Locality radius";
            if (selectedItem == (int)MenuItem.Sample) return "Sample 10 seconds";
            if (selectedItem == (int)MenuItem.Counts) return "Live counts";
            if (selectedItem == (int)MenuItem.ResetStock) return "RESET ALL TO STOCK";
            if (selectedItem == (int)MenuItem.Close) return "Close overlay";
            int featureIndex = selectedItem - (int)MenuItem.FeatureFirst;
            return featureIndex >= 0 && featureIndex < FeatureNames.Length ? FeatureNames[featureIndex] : "Preset";
        }

        private string GetSelectedValue()
        {
            if (selectedItem == (int)MenuItem.Preset) return PresetNames[selectedPreset] + " (A apply)";
            if (selectedItem == (int)MenuItem.TimeScale) return Time.timeScale.ToString("0.##", CultureInfo.InvariantCulture);
            if (selectedItem == (int)MenuItem.FixedHz) return (1f / Time.fixedDeltaTime).ToString("0", CultureInfo.InvariantCulture) + " Hz";
            if (selectedItem == (int)MenuItem.LocalitySystem) return LocalityNames[selectedLocality];
            if (selectedItem == (int)MenuItem.LocalityRadius) return FormatLocalityRadius(localityRadii[selectedLocality]);
            if (selectedItem >= (int)MenuItem.FeatureFirst && selectedItem <= (int)MenuItem.FeatureLast)
            {
                PortableRuntimeV2ToolboxFeature feature =
                    (PortableRuntimeV2ToolboxFeature)(selectedItem - (int)MenuItem.FeatureFirst);
                return IsEnabled(feature) ? "OFF" : "STOCK";
            }
            if (selectedItem == (int)MenuItem.Counts) return latestCountText;
            return string.Empty;
        }

        private static string GetGroupStatus(PortableRuntimeV2ToolboxFeature[] group)
        {
            int enabled = 0;
            for (int i = 0; i < group.Length; i++)
                if (IsEnabled(group[i])) enabled++;
            return enabled == 0 ? "STOCK" : enabled == group.Length ? "OFF" : "CUSTOM";
        }

        private static string GetEnemyStatus()
        {
            if (!IsEnabled(PortableRuntimeV2ToolboxFeature.EnemyAI) &&
                !IsEnabled(PortableRuntimeV2ToolboxFeature.EnemyMotor) &&
                !IsEnabled(PortableRuntimeV2ToolboxFeature.EnemySenses) &&
                !IsEnabled(PortableRuntimeV2ToolboxFeature.EnemyAttack) &&
                !IsEnabled(PortableRuntimeV2ToolboxFeature.EnemySounds) &&
                !IsEnabled(PortableRuntimeV2ToolboxFeature.MobileUnitUpdate) &&
                !IsEnabled(PortableRuntimeV2ToolboxFeature.MobileUnitAnimation)) return "STOCK";
            if (IsEnabled(PortableRuntimeV2ToolboxFeature.EnemyAI) &&
                IsEnabled(PortableRuntimeV2ToolboxFeature.EnemyMotor) &&
                IsEnabled(PortableRuntimeV2ToolboxFeature.EnemySenses) &&
                IsEnabled(PortableRuntimeV2ToolboxFeature.EnemyAttack) &&
                IsEnabled(PortableRuntimeV2ToolboxFeature.EnemySounds)) return "OFF";
            return "CUSTOM";
        }

        private static readonly PortableRuntimeV2ToolboxFeature[] MobileGroupFeatures =
        {
            PortableRuntimeV2ToolboxFeature.MobileMotor,
            PortableRuntimeV2ToolboxFeature.MobileBillboardUpdate,
            PortableRuntimeV2ToolboxFeature.MobileBillboardAnimation,
            PortableRuntimeV2ToolboxFeature.Population,
        };

        private static readonly PortableRuntimeV2ToolboxFeature[] EntityGroupFeatures =
        {
            PortableRuntimeV2ToolboxFeature.EntityBackground,
            PortableRuntimeV2ToolboxFeature.EntityEffects,
        };

        private static readonly PortableRuntimeV2ToolboxFeature[] AnimationGroupFeatures =
        {
            PortableRuntimeV2ToolboxFeature.MobileBillboardAnimation,
            PortableRuntimeV2ToolboxFeature.MobileUnitAnimation,
            PortableRuntimeV2ToolboxFeature.BillboardAnimation,
            PortableRuntimeV2ToolboxFeature.BillboardBatchAnimation,
            PortableRuntimeV2ToolboxFeature.AnimatedMaterial,
        };

        private static readonly PortableRuntimeV2ToolboxFeature[] WorldGroupFeatures =
        {
            PortableRuntimeV2ToolboxFeature.Population,
            PortableRuntimeV2ToolboxFeature.WorldTime,
        };

        private static readonly PortableRuntimeV2ToolboxFeature[] LightGroupFeatures =
        {
            PortableRuntimeV2ToolboxFeature.DaggerfallLightUpdates,
            PortableRuntimeV2ToolboxFeature.DungeonLightHandler,
        };

        private static string FormatLocalityRadius(float radius)
        {
            if (radius < 0f) return "OFF";
            if (radius == 0f) return "UNLIMITED";
            return radius.ToString("0", CultureInfo.InvariantCulture) + " units";
        }

        private static void ReconcileAiOverride()
        {
            bool wantOverride = IsEnabled(PortableRuntimeV2ToolboxFeature.EnemyAI);
            GameManager manager = GameManager.Instance;
            if (!wantOverride)
            {
                RestoreAiValue();
                return;
            }
            if (manager == null)
                return;
            if (aiOverrideManager != manager)
            {
                RestoreAiValue();
                aiOverrideManager = manager;
                originalDisableAI = manager.DisableAI;
                hasOriginalAiValue = true;
            }
            manager.DisableAI = true;
        }

        private static void RestoreFeatureStateSafely(PortableRuntimeV2ToolboxFeature feature)
        {
            if (feature == PortableRuntimeV2ToolboxFeature.AudioOutputMute)
                RestoreSafely("audio output", RestoreAudioMute);
            else if (feature == PortableRuntimeV2ToolboxFeature.NativePhysicsOff)
                RestoreSafely("native physics", RestorePhysicsMode);
            else if (feature == PortableRuntimeV2ToolboxFeature.WorldRenderOff)
                RestoreSafely("world camera", RestoreWorldCamera);
            else if (feature == PortableRuntimeV2ToolboxFeature.DynamicRenderOff)
                RestoreSafely("dynamic renderers", RestoreRendererStates);
            else if (feature == PortableRuntimeV2ToolboxFeature.DynamicPointLights)
                RestoreSafely("point lights", RestoreLightStates);
        }

        private static void RestoreSafely(string label, Action restore)
        {
            try
            {
                restore();
            }
            catch (Exception exception)
            {
                Debug.LogError("[PRV2 DIAGNOSTICS] failed to restore " + label + ": " + exception);
            }
        }

        private static void RestoreAiValue()
        {
            if (hasOriginalAiValue && aiOverrideManager != null)
                aiOverrideManager.DisableAI = originalDisableAI;
            aiOverrideManager = null;
            hasOriginalAiValue = false;
        }

        private static void ApplyPhysicsOff(bool enabled)
        {
            if (enabled)
            {
                if (!hasOriginalPhysicsMode)
                {
                    originalPhysicsMode = Physics.simulationMode;
                    hasOriginalPhysicsMode = true;
                }
                Physics.simulationMode = SimulationMode.Script;
            }
            else
                RestorePhysicsMode();
        }

        private static void RestorePhysicsMode()
        {
            if (!hasOriginalPhysicsMode)
                return;
            Physics.simulationMode = originalPhysicsMode;
            hasOriginalPhysicsMode = false;
        }

        private static void ApplyAudioMute(bool enabled)
        {
            if (enabled)
            {
                if (!hasOriginalAudioVolume)
                {
                    originalAudioVolume = AudioListener.volume;
                    hasOriginalAudioVolume = true;
                }
                AudioListener.volume = 0f;
            }
            else
                RestoreAudioMute();
        }

        private static void RestoreAudioMute()
        {
            if (!hasOriginalAudioVolume)
                return;
            AudioListener.volume = originalAudioVolume;
            hasOriginalAudioVolume = false;
        }

        private static void ReconcileWorldCamera()
        {
            bool wantWorldRenderOff = IsEnabled(PortableRuntimeV2ToolboxFeature.WorldRenderOff);
            GameManager manager = GameManager.Instance;
            Camera camera = manager == null ? null : manager.MainCamera;
            if (!wantWorldRenderOff || camera == null)
            {
                RestoreWorldCamera();
                return;
            }
            if (worldRenderCamera != camera)
            {
                RestoreWorldCamera();
                worldRenderCamera = camera;
                originalWorldCullingMask = camera.cullingMask;
                worldCameraCaptured = true;
            }
            int uiLayer = LayerMask.NameToLayer("UI");
            camera.cullingMask = uiLayer < 0 ? 0 : 1 << uiLayer;
        }

        private static void ApplyWorldRenderOff(bool enabled)
        {
            if (!enabled)
                RestoreWorldCamera();
        }

        private static void RestoreWorldCamera()
        {
            if (worldCameraCaptured && worldRenderCamera != null)
                worldRenderCamera.cullingMask = originalWorldCullingMask;
            worldRenderCamera = null;
            worldCameraCaptured = false;
        }

        private static void SuppressDynamicRenderers()
        {
            Scene activeScene = SceneManager.GetActiveScene();
            Renderer[] renderers = Resources.FindObjectsOfTypeAll<Renderer>();
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer renderer = renderers[i];
                if (renderer == null || renderer.gameObject.scene != activeScene || !IsDynamicPresentation(renderer.transform))
                    continue;
                if (!rendererStates.ContainsKey(renderer))
                    rendererStates.Add(renderer, renderer.enabled);
                renderer.enabled = false;
            }
        }

        private static bool IsDynamicPresentation(Transform target)
        {
            for (Transform cursor = target; cursor != null; cursor = cursor.parent)
            {
                Component[] components = cursor.GetComponents<Component>();
                for (int i = 0; i < components.Length; i++)
                {
                    Component component = components[i];
                    if (component == null)
                        continue;
                    string typeName = component.GetType().Name;
                    if (typeName == "MobilePersonNPC" || typeName == "MobilePersonBillboard" ||
                        typeName == "EnemyMotor" || typeName == "EnemySenses" ||
                        typeName == "DaggerfallMobileUnit" || typeName == "DaggerfallEntityBehaviour" ||
                        typeName == "DaggerfallBillboard" || typeName == "DaggerfallBillboardBatch")
                        return true;
                }
            }
            return false;
        }

        private static void RestoreRendererStates()
        {
            foreach (KeyValuePair<Renderer, bool> entry in rendererStates)
                if (entry.Key != null)
                    entry.Key.enabled = entry.Value;
            rendererStates.Clear();
        }

        private static void SuppressPointLights()
        {
            Scene activeScene = SceneManager.GetActiveScene();
            Light[] lights = Resources.FindObjectsOfTypeAll<Light>();
            for (int i = 0; i < lights.Length; i++)
            {
                Light light = lights[i];
                if (light == null || light.gameObject.scene != activeScene || light.type != LightType.Point)
                    continue;
                if (!lightStates.ContainsKey(light))
                    lightStates.Add(light, light.enabled);
                light.enabled = false;
            }
        }

        private static void RestoreLightStates()
        {
            foreach (KeyValuePair<Light, bool> entry in lightStates)
                if (entry.Key != null)
                    entry.Key.enabled = entry.Value;
            lightStates.Clear();
        }

        private void StartSample(float seconds)
        {
            if (sampleActive)
                return;
            sampleDuration = Mathf.Clamp(seconds, 1f, 300f);
            sampleStartTime = Time.realtimeSinceStartupAsDouble;
            sampleFrameCount = 0;
            sampleStoredFrameCount = 0;
            sampleOverflowFrames = 0;
            sampleTimeSum = 0f;
            sampleMaxFrameTime = 0f;
            sampleFixedStepsAtStart = fixedStepCount;
            sampleStateAtStart = GetSwitchSummary();
            sampleContextAtStart = GetContextName();
            sampleCountsAtStart = CaptureCounts();
            sampleActive = true;
            overlayOpen = false;
            countPageOpen = false;
        }

        private void CaptureFrameSample()
        {
            float frameTime = Time.unscaledDeltaTime;
            if (frameTime > 0f)
            {
                sampleFrameCount++;
                sampleTimeSum += frameTime;
                sampleMaxFrameTime = Mathf.Max(sampleMaxFrameTime, frameTime);
                if (sampleStoredFrameCount < sampleFrameTimes.Length)
                    sampleFrameTimes[sampleStoredFrameCount++] = frameTime;
                else
                    sampleOverflowFrames++;
            }

            double elapsed = Time.realtimeSinceStartupAsDouble - sampleStartTime;
            if (elapsed >= sampleDuration)
                FinishSample(elapsed);
        }

        private void FinishSample(double elapsed)
        {
            sampleActive = false;
            float[] sorted = new float[sampleStoredFrameCount];
            Array.Copy(sampleFrameTimes, sorted, sampleStoredFrameCount);
            Array.Sort(sorted);
            float p95 = sorted.Length == 0 ? 0f : sorted[Mathf.Clamp(Mathf.CeilToInt(sorted.Length * 0.95f) - 1, 0, sorted.Length - 1)];
            float averageMs = sampleFrameCount == 0 ? 0f : sampleTimeSum * 1000f / sampleFrameCount;
            float averageFps = elapsed <= 0d ? 0f : (float)(sampleFrameCount / elapsed);
            int steps = fixedStepCount - sampleFixedStepsAtStart;
            latestSample = averageFps.ToString("0.0", CultureInfo.InvariantCulture) + " FPS | " +
                averageMs.ToString("0.0", CultureInfo.InvariantCulture) + " ms | P95 " +
                (p95 * 1000f).ToString("0.0", CultureInfo.InvariantCulture) + " ms";

            StringBuilder block = new StringBuilder(3072);
            block.AppendLine("PRV2 SAMPLE");
            block.AppendLine("Context: " + sampleContextAtStart);
            block.AppendLine("Preset: " + currentPreset);
            block.AppendLine("Switches: " + sampleStateAtStart);
            block.AppendLine("Time: " + elapsed.ToString("0.00", CultureInfo.InvariantCulture) + "s");
            block.AppendLine("Frames: " + sampleFrameCount.ToString(CultureInfo.InvariantCulture));
            block.AppendLine("Avg FPS: " + averageFps.ToString("0.0", CultureInfo.InvariantCulture));
            block.AppendLine("Avg: " + averageMs.ToString("0.0", CultureInfo.InvariantCulture) + " ms");
            block.AppendLine("P95: " + (p95 * 1000f).ToString("0.0", CultureInfo.InvariantCulture) + " ms");
            block.AppendLine("Max: " + (sampleMaxFrameTime * 1000f).ToString("0.0", CultureInfo.InvariantCulture) + " ms");
            block.AppendLine("FixedSteps: " + steps.ToString(CultureInfo.InvariantCulture));
            if (sampleOverflowFrames > 0)
                block.AppendLine("FrameSamplesOverflow: " + sampleOverflowFrames.ToString(CultureInfo.InvariantCulture));
            block.AppendLine("Major counts at sample start:");
            block.Append(sampleCountsAtStart);
            Debug.Log("[PRV2 SAMPLE]\n" + block);
        }

        private static string GetSwitchSummary()
        {
            StringBuilder builder = new StringBuilder(512);
            bool any = false;
            for (int i = 0; i < (int)PortableRuntimeV2ToolboxFeature.Count; i++)
            {
                PortableRuntimeV2ToolboxFeature feature = (PortableRuntimeV2ToolboxFeature)i;
                if (!IsEnabled(feature))
                    continue;
                if (any) builder.Append(", ");
                builder.Append(feature.ToString());
                any = true;
            }
            for (int i = 0; i < localityRadii.Length; i++)
            {
                float radius = localityRadii[i];
                if (radius == 0f) continue;
                if (any) builder.Append(", ");
                builder.Append(LocalityNames[i]).Append(" radius=").Append(FormatLocalityRadius(radius));
                any = true;
            }
            if (Time.timeScale == 0f) { if (any) builder.Append(", "); builder.Append("TimeScale=0"); any = true; }
            if (Mathf.Abs(Time.fixedDeltaTime - StockFixedDeltaTime) > 0.0001f) { if (any) builder.Append(", "); builder.Append("FixedHz=").Append((1f / Time.fixedDeltaTime).ToString("0", CultureInfo.InvariantCulture)); any = true; }
            return any ? builder.ToString() : "none (STOCK)";
        }

        private static string GetContextName()
        {
            GameManager manager = GameManager.Instance;
            if (manager == null || !manager.IsReady || manager.PlayerMotor == null)
                return "not in gameplay";
            if (manager.IsPlayerInsideDungeon)
                return "Dungeon";
            if (manager.IsPlayerInsideBuilding)
                return "Building interior";
            return "Exterior";
        }

        private static string CaptureCounts()
        {
            Scene scene = SceneManager.GetActiveScene();
            Dictionary<string, int> totals = new Dictionary<string, int>(StringComparer.Ordinal);
            Dictionary<string, int> active = new Dictionary<string, int>(StringComparer.Ordinal);
            HashSet<int> enemyRoots = new HashSet<int>();
            int poolCount = 0;
            int poolActive = 0;
            int poolScheduled = 0;
            GameObject[] roots = scene.IsValid() && scene.isLoaded ? scene.GetRootGameObjects() : new GameObject[0];
            for (int i = 0; i < roots.Length; i++)
            {
                Component[] components = roots[i].GetComponentsInChildren<Component>(true);
                for (int j = 0; j < components.Length; j++)
                {
                    Component component = components[j];
                    if (component == null)
                        continue;
                    string name = component.GetType().Name;
                    if (!ContainsCountName(name))
                        continue;
                    Increment(totals, name);
                    bool isActive = component.gameObject.activeInHierarchy;
                    Behaviour behaviour = component as Behaviour;
                    if (behaviour != null)
                        isActive &= behaviour.enabled;
                    if (isActive)
                        Increment(active, name);

                    if (name == "EnemyMotor")
                        enemyRoots.Add(component.transform.root.gameObject.GetInstanceID());
                    PopulationManager population = component as PopulationManager;
                    if (population != null && population.PopulationPool != null)
                    {
                        poolCount += population.PopulationPool.Count;
                        for (int p = 0; p < population.PopulationPool.Count; p++)
                        {
                            PopulationManager.PoolItem item = population.PopulationPool[p];
                            if (item.active) poolActive++;
                            if (item.scheduleEnable || item.scheduleRecycle) poolScheduled++;
                        }
                    }
                }
            }

            StringBuilder builder = new StringBuilder(2048);
            builder.AppendLine("Scene: " + (scene.IsValid() ? scene.name : "<none>") + " | Context: " + GetContextName());
            builder.AppendLine("Enemy roots: " + enemyRoots.Count.ToString(CultureInfo.InvariantCulture));
            for (int i = 0; i < CountNames.Length; i++)
            {
                string name = CountNames[i];
                int total;
                int enabled;
                totals.TryGetValue(name, out total);
                active.TryGetValue(name, out enabled);
                builder.Append(name).Append(": ").Append(total).Append(" total / ").Append(enabled).AppendLine(" active");
            }
            builder.AppendLine("PopulationManager pool: " + poolCount + " total / " + poolActive + " active / " + poolScheduled + " scheduled");
            GameManager manager = GameManager.Instance;
            if (manager != null && manager.StreamingWorld != null && manager.StreamingWorld.CurrentPlayerLocationObject != null)
            {
                DaggerfallLocation.LocationSummary summary = manager.StreamingWorld.CurrentPlayerLocationObject.Summary;
                builder.AppendLine("Location: " + summary.RegionName + " / " + summary.LocationName +
                    " (" + summary.BlockWidth + "x" + summary.BlockHeight + " blocks)");
            }
            latestCountText = totals.ContainsKey("DaggerfallRDBBlock")
                ? totals["DaggerfallRDBBlock"].ToString(CultureInfo.InvariantCulture) + " RDB blocks"
                : "scene census complete";
            return builder.ToString();
        }

        private static bool ContainsCountName(string name)
        {
            for (int i = 0; i < CountNames.Length; i++)
                if (string.Equals(CountNames[i], name, StringComparison.Ordinal))
                    return true;
            return false;
        }

        private static void Increment(Dictionary<string, int> counts, string name)
        {
            int value;
            counts.TryGetValue(name, out value);
            counts[name] = value + 1;
        }

        private static void RegisterConsoleCommand()
        {
            ConsoleCommandsDatabase.RegisterCommand(
                CommandName,
                "Portable Runtime V2 in-memory diagnostics",
                "status | reset | preset <name> | set <feature> <value> | radius <system> <value> | sample <seconds> | counts | counters <on|off|reset>",
                ExecuteConsoleCommand);
        }

        private static string ExecuteConsoleCommand(params string[] args)
        {
            if (args == null || args.Length == 0)
                return GetStatusText();
            string operation = args[0].ToLowerInvariant();
            try
            {
                if (operation == "status") return GetStatusText();
                if (operation == "reset") { ResetToStock(); return GetStatusText(); }
                if (operation == "counts") return CaptureCounts();
                if (operation == "preset" && args.Length >= 2)
                {
                    ApplyPreset(string.Join(" ", args, 1, args.Length - 1));
                    return GetStatusText();
                }
                if (operation == "sample")
                {
                    float seconds = args.Length >= 2 ? float.Parse(args[1], CultureInfo.InvariantCulture) : 10f;
                    if (owner == null)
                        return "Diagnostic controller is not ready.";
                    owner.StartSample(seconds);
                    return "PRV2 sample started for " + Mathf.Clamp(seconds, 1f, 300f).ToString("0.##", CultureInfo.InvariantCulture) + " unscaled seconds.";
                }
                if (operation == "set" && args.Length >= 3)
                {
                    string key = args[1].ToLowerInvariant();
                    string value = args[2].ToLowerInvariant();
                    if (key == "timescale") { Time.timeScale = float.Parse(value, CultureInfo.InvariantCulture); currentPreset = "CUSTOM / MANUAL"; return GetStatusText(); }
                    if (key == "fixed" || key == "fixedhz") { SetFixedRate(value); return GetStatusText(); }
                    if (key == "feature") return "Use: prv2diag set <feature-name> <on|off>.";
                    PortableRuntimeV2ToolboxFeature feature;
                    if (!TryParseFeature(key, out feature)) return "Unknown feature: " + key;
                    bool enabled = ParseOnOff(value);
                    SetFeature(feature, enabled);
                    return GetStatusText();
                }
                if (operation == "radius" && args.Length >= 3)
                {
                    float radius = ParseRadius(args[2]);
                    string key = args[1].ToLowerInvariant();
                    if (key == "all") SetAllLocalityRadii(radius);
                    else
                    {
                        PortableRuntimeV2ToolboxLocality locality;
                        if (!TryParseLocality(key, out locality)) return "Unknown locality system: " + key;
                        SetLocalityRadius(locality, radius);
                    }
                    return GetStatusText();
                }
                if (operation == "counters" && args.Length >= 2)
                {
                    string value = args[1].ToLowerInvariant();
                    if (value == "reset")
                    {
                        Array.Clear(processedCounts, 0, processedCounts.Length);
                        Array.Clear(skippedCounts, 0, skippedCounts.Length);
                        return "PRV2 group counters reset.";
                    }
                    countersEnabled = ParseOnOff(value);
                    return "PRV2 group counters " + (countersEnabled ? "ON" : "OFF") + ".";
                }
            }
            catch (Exception exception)
            {
                Debug.LogError("[PRV2 DIAGNOSTICS] command failed; state reset to stock: " + exception);
                ResetToStock();
                return "Diagnostic command failed; reset to STOCK. " + exception.Message;
            }
            return "Usage: prv2diag status|reset|preset <name>|set <feature> <value>|radius <system> <value>|sample <seconds>|counts|counters <on|off|reset>";
        }

        private static string GetStatusText()
        {
            StringBuilder builder = new StringBuilder(2048);
            builder.AppendLine("PRV2 DIAGNOSTICS — DIAGNOSTIC ONLY");
            builder.AppendLine("Preset: " + currentPreset + " | TimeScale: " + Time.timeScale.ToString("0.##", CultureInfo.InvariantCulture) +
                " | Fixed Hz: " + (1f / Time.fixedDeltaTime).ToString("0.##", CultureInfo.InvariantCulture));
            builder.AppendLine("Context: " + GetContextName() + " | Switches: " + GetSwitchSummary());
            for (int i = 0; i < localityRadii.Length; i++)
                builder.AppendLine("Radius " + LocalityNames[i] + ": " + FormatLocalityRadius(localityRadii[i]));
            if (countersEnabled)
                builder.AppendLine(GetCounterText());
            return builder.ToString();
        }

        private static string GetCounterText()
        {
            StringBuilder builder = new StringBuilder(512);
            builder.AppendLine("Group counters (processed/skipped):");
            for (int i = 0; i < processedCounts.Length; i++)
                if (processedCounts[i] != 0 || skippedCounts[i] != 0)
                    builder.AppendLine(((PortableRuntimeV2ToolboxFeature)i).ToString() + ": " + processedCounts[i] + "/" + skippedCounts[i]);
            return builder.ToString();
        }

        private static void SetFixedRate(string value)
        {
            if (value == "50") Time.fixedDeltaTime = 0.020000f;
            else if (value == "40") Time.fixedDeltaTime = 0.025000f;
            else if (value == "30") Time.fixedDeltaTime = 0.033333333f;
            else throw new ArgumentException("Fixed rate must be 50, 40, or 30 Hz.");
            currentPreset = "CUSTOM / MANUAL";
        }

        private static bool ParseOnOff(string value)
        {
            if (value == "on" || value == "true" || value == "1" || value == "off")
                return value != "off";
            if (value == "false" || value == "0")
                return false;
            throw new ArgumentException("Use on/off.");
        }

        private static float ParseRadius(string value)
        {
            if (value == "stock" || value == "unlimited" || value == "0") return 0f;
            if (value == "off") return -1f;
            float radius = float.Parse(value, CultureInfo.InvariantCulture);
            if (radius != 10f && radius != 25f && radius != 50f && radius != 100f)
                throw new ArgumentException("Radius must be unlimited, 100, 50, 25, 10, or off.");
            return radius;
        }

        private static bool TryParseFeature(string value, out PortableRuntimeV2ToolboxFeature feature)
        {
            string normalized = value.Replace("-", string.Empty).Replace("_", string.Empty);
            for (int i = 0; i < (int)PortableRuntimeV2ToolboxFeature.Count; i++)
            {
                feature = (PortableRuntimeV2ToolboxFeature)i;
                if (string.Equals(feature.ToString().Replace("_", string.Empty), normalized, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            string[,] aliases =
            {
                { "mobile", "MobileMotor" }, { "mobilepeople", "MobileMotor" },
                { "mobilebillboard", "MobileBillboardUpdate" }, { "mobileanimation", "MobileBillboardAnimation" },
                { "population", "Population" }, { "enemyai", "EnemyAI" }, { "entity", "EntityBackground" },
                { "effects", "EntityEffects" }, { "audio", "AudioUpdate" }, { "audiofull", "AudioFull" },
                { "audiomute", "AudioOutputMute" }, { "billboards", "BillboardAnimation" },
                { "billboardupdate", "BillboardUpdate" }, { "batch", "BillboardBatchAnimation" },
                { "animatedmaterial", "AnimatedMaterial" }, { "lights", "DaggerfallLightUpdates" },
                { "dungeonlights", "DungeonLightHandler" }, { "actions", "ActionCollision" },
                { "proximity", "NearbyObjects" }, { "worldtime", "WorldTime" }, { "physics", "NativePhysicsOff" },
                { "worldrender", "WorldRenderOff" }, { "dynamicrender", "DynamicRenderOff" },
                { "pointlights", "DynamicPointLights" }, { "gameupdate", "GameManagerUpdate" },
                { "queries", "NonPlayerPhysicsQueries" }, { "nonplayerqueries", "NonPlayerPhysicsQueries" },
                { "charactermove", "NonPlayerCharacterController" }, { "ccmove", "NonPlayerCharacterController" },
            };
            for (int i = 0; i < aliases.GetLength(0); i++)
            {
                if (!string.Equals(aliases[i, 0], normalized, StringComparison.OrdinalIgnoreCase))
                    continue;
                Enum.TryParse(aliases[i, 1], true, out feature);
                return true;
            }
            feature = default(PortableRuntimeV2ToolboxFeature);
            return false;
        }

        private static bool TryParseLocality(string value, out PortableRuntimeV2ToolboxLocality locality)
        {
            string normalized = value.Replace("-", string.Empty).Replace("_", string.Empty);
            for (int i = 0; i < (int)PortableRuntimeV2ToolboxLocality.Count; i++)
            {
                locality = (PortableRuntimeV2ToolboxLocality)i;
                if (string.Equals(locality.ToString(), normalized, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            if (normalized == "mobilepeople" || normalized == "mobile") { locality = PortableRuntimeV2ToolboxLocality.Mobiles; return true; }
            if (normalized == "entities") { locality = PortableRuntimeV2ToolboxLocality.EntityBackground; return true; }
            if (normalized == "billboardanimation") { locality = PortableRuntimeV2ToolboxLocality.Billboards; return true; }
            if (normalized == "actionproximity") { locality = PortableRuntimeV2ToolboxLocality.Actions; return true; }
            if (normalized == "lights") { locality = PortableRuntimeV2ToolboxLocality.DungeonLights; return true; }
            locality = default(PortableRuntimeV2ToolboxLocality);
            return false;
        }

        private static bool TryParsePreset(string name, out Preset preset)
        {
            string normalized = NormalizeToken(name);
            for (int i = 0; i < PresetNames.Length; i++)
            {
                string candidate = NormalizeToken(PresetNames[i]);
                if (string.Equals(candidate, normalized, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(NormalizeToken(((Preset)i).ToString()), normalized, StringComparison.OrdinalIgnoreCase))
                {
                    preset = (Preset)i;
                    return true;
                }
            }
            preset = Preset.Stock;
            return false;
        }

        private static string NormalizeToken(string value)
        {
            return value.Replace("-", string.Empty).Replace("_", string.Empty)
                .Replace(" ", string.Empty).Replace("/", string.Empty)
                .Replace("(", string.Empty).Replace(")", string.Empty);
        }

        private static Transform GetPlayerTransform()
        {
            GameManager manager = GameManager.Instance;
            return manager == null || manager.PlayerObject == null ? null : manager.PlayerObject.transform;
        }

        private static int Wrap(int index, int count)
        {
            return (index % count + count) % count;
        }
    }
}
#endif
