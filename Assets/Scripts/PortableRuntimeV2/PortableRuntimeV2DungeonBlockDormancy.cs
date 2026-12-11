using System;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Utility;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    /// <summary>
    /// Renderer-only dormancy for dungeon blocks.
    ///
    /// Every far block keeps its colliders, doors, action links, teleports,
    /// quest objects and enemies alive; only its renderers are switched off.
    /// That removes the block from per-frame culling and drawing work without
    /// touching a single dungeon mechanic, which is exactly the property the
    /// block-shedding probe could not offer.
    ///
    /// The A/B mode flips the feature on and off on a fixed period so a plain
    /// play session yields paired frame statistics without staging a scene.
    /// </summary>
    public static class PortableRuntimeV2DungeonBlockDormancy
    {
        private const string LogPrefix = "[PRV2 DORM] ";
        private const string EnableVariable = "DFU_BLOCK_DORMANCY";
        private const string AbVariable = "DFU_BLOCK_DORMANCY_AB";
        private const float RadiusBlocks = 2f;
        private const float HysteresisBlocks = 0.5f;
        private const float AbPeriodSeconds = 40f;
        private const float TickSeconds = 0.5f;

        private sealed class BlockState
        {
            public DaggerfallRDBBlock Block;
            public Renderer[] Renderers;
            public bool[] OriginallyEnabled;
            public bool[] DisabledByUs;
            public Light[] Lights;
            public bool[] LightOriginallyEnabled;
            public bool[] LightDisabledByUs;
            public bool Dormant;
        }

        private static bool configured;
        private static bool featureEnabled;
        private static bool abEnabled;
        private static bool abOn;
        private static float nextTick;
        private static float nextToggle;
        private static DaggerfallDungeon cachedDungeon;
        private static readonly List<BlockState> states = new List<BlockState>(32);
        private static int dormantBlocks;

        /// <summary>A/B phase tag for the frame meter, or "na" outside the feature.</summary>
        public static string PhaseTag
        {
            get
            {
                if (!featureEnabled || states.Count == 0)
                    return "na";
                return abEnabled ? (abOn ? "on" : "off") : "on";
            }
        }

        public static int DormantBlockCount { get { return dormantBlocks; } }

        public static int TrackedBlockCount { get { return states.Count; } }

        /// <summary>Called from the governor every frame; does real work on a slow tick.</summary>
        public static void Tick()
        {
            Configure();
            if (!featureEnabled)
                return;

            float now = Time.realtimeSinceStartup;
            if (now < nextTick)
                return;
            nextTick = now + TickSeconds;

            GameManager gameManager = GameManager.Instance;
            if (gameManager == null)
                return;

            // GameManager.PlayerObject resolves through GetGameObjectWithTag,
            // which logs an error and throws when the tag is absent.  Menus and
            // load screens have no player, and Tick runs on a timer, so every
            // tick there raised an exception and spammed the log.  Unity's own
            // lookup returns null instead, which keeps the dormancy work (and
            // the +4 FPS it buys in dungeons) untouched whenever a player does
            // exist.
            GameObject playerObject = GameObject.FindGameObjectWithTag("Player");
            if (playerObject == null)
                return;

            // PlayerEnterExit is reached through the same throwing tag lookup,
            // so it has to come from the player object we already resolved.
            PlayerEnterExit enterExit = playerObject.GetComponent<PlayerEnterExit>();
            DaggerfallDungeon dungeon = enterExit != null ? enterExit.Dungeon : null;
            if (dungeon == null)
            {
                if (states.Count > 0)
                    Clear("left-dungeon");
                return;
            }

            if (cachedDungeon != dungeon)
            {
                if (states.Count > 0)
                    Clear("new-dungeon");
                cachedDungeon = dungeon;
                BuildStates(dungeon);
                nextToggle = now + AbPeriodSeconds;
                // Dormancy applies continuously. The A/B switch is a lab tool
                // that has to alternate the feature, not a gate that starts it
                // disabled: with abOn = abEnabled an ordinary production run
                // (A/B off) never put a single block to rest, which is why the
                // first measurement of this feature showed no effect at all.
                abOn = true;
                Log("armed", 0f);
            }

            if (abEnabled && now >= nextToggle)
            {
                nextToggle = now + AbPeriodSeconds;
                abOn = !abOn;
                Log("phase", 0f);
            }

            Vector3 player = playerObject.transform.position;
            int dormant = 0;
            for (int i = 0; i < states.Count; i++)
            {
                BlockState state = states[i];
                if (state.Block == null)
                    continue;

                bool shouldRest = false;
                if (abOn)
                {
                    Vector3 blockPosition = state.Block.transform.position;
                    float dx = blockPosition.x - player.x;
                    float dz = blockPosition.z - player.z;
                    float distance = Mathf.Sqrt(dx * dx + dz * dz) / RDBLayout.RDBSide;
                    float limit = state.Dormant ? RadiusBlocks - HysteresisBlocks : RadiusBlocks + HysteresisBlocks;
                    shouldRest = distance > limit;
                }

                if (shouldRest != state.Dormant)
                    Apply(state, shouldRest);

                if (state.Dormant)
                    dormant++;
            }

            dormantBlocks = dormant;
        }

        private static void Configure()
        {
            if (configured)
                return;
            configured = true;
            featureEnabled = ReadFlag(EnableVariable);
            abEnabled = featureEnabled && ReadFlag(AbVariable);
            abOn = featureEnabled;
            Debug.Log(LogPrefix + "configured enabled=" + (featureEnabled ? "1" : "0") +
                " ab=" + (abEnabled ? "1" : "0") +
                " radius=" + RadiusBlocks.ToString("F1", System.Globalization.CultureInfo.InvariantCulture));
        }

        private static bool ReadFlag(string name)
        {
            string value = Environment.GetEnvironmentVariable(name);
            if (string.IsNullOrEmpty(value))
                return false;
            value = value.Trim();
            return value == "1" ||
                string.Equals(value, "true", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(value, "yes", StringComparison.OrdinalIgnoreCase);
        }

        private static void BuildStates(DaggerfallDungeon dungeon)
        {
            DaggerfallRDBBlock[] blocks =
                dungeon.GetComponentsInChildren<DaggerfallRDBBlock>(true);
            for (int i = 0; i < blocks.Length; i++)
            {
                DaggerfallRDBBlock block = blocks[i];
                if (block == null)
                    continue;
                Renderer[] renderers = block.GetComponentsInChildren<Renderer>(true);
                // Lights are not renderers, so the geometry pass above never
                // touched them: a dormant block kept lighting the room and
                // paying shader work for geometry that was not drawn. A dungeon
                // hall with 67 live lights ran 3-4 fps slower than the same
                // dungeon with 27.
                Light[] lights = block.GetComponentsInChildren<Light>(true);
                BlockState state = new BlockState
                {
                    Block = block,
                    Renderers = renderers,
                    OriginallyEnabled = new bool[renderers.Length],
                    DisabledByUs = new bool[renderers.Length],
                    Lights = lights,
                    LightOriginallyEnabled = new bool[lights.Length],
                    LightDisabledByUs = new bool[lights.Length],
                };
                for (int r = 0; r < renderers.Length; r++)
                    state.OriginallyEnabled[r] = renderers[r] != null && renderers[r].enabled;
                for (int l = 0; l < lights.Length; l++)
                    state.LightOriginallyEnabled[l] = lights[l] != null && lights[l].enabled;
                states.Add(state);
            }
        }

        private static void Apply(BlockState state, bool dormant)
        {
            for (int i = 0; i < state.Renderers.Length; i++)
            {
                Renderer renderer = state.Renderers[i];
                if (renderer == null)
                    continue;

                if (dormant)
                {
                    // Never fight gameplay: only switch off what this feature
                    // found enabled, and remember exactly that.
                    if (renderer.enabled && state.OriginallyEnabled[i])
                    {
                        renderer.enabled = false;
                        state.DisabledByUs[i] = true;
                    }
                }
                else if (state.DisabledByUs[i])
                {
                    renderer.enabled = true;
                    state.DisabledByUs[i] = false;
                }
            }

            for (int i = 0; i < state.Lights.Length; i++)
            {
                Light light = state.Lights[i];
                if (light == null)
                    continue;

                if (dormant)
                {
                    if (light.enabled && state.LightOriginallyEnabled[i])
                    {
                        light.enabled = false;
                        state.LightDisabledByUs[i] = true;
                    }
                }
                else if (state.LightDisabledByUs[i])
                {
                    light.enabled = true;
                    state.LightDisabledByUs[i] = false;
                }
            }
            state.Dormant = dormant;
        }

        private static void Clear(string reason)
        {
            for (int i = 0; i < states.Count; i++)
                Apply(states[i], false);
            states.Clear();
            cachedDungeon = null;
            dormantBlocks = 0;
            Log("cleared-" + reason, 0f);
        }

        private static void Log(string what, float extra)
        {
            Debug.Log(LogPrefix + what +
                " blocks=" + states.Count.ToString(System.Globalization.CultureInfo.InvariantCulture) +
                " dormant=" + dormantBlocks.ToString(System.Globalization.CultureInfo.InvariantCulture) +
                " phase=" + PhaseTag +
                " radius=" + RadiusBlocks.ToString("F1", System.Globalization.CultureInfo.InvariantCulture));
        }
    }
}
