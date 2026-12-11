// Project:         Daggerfall Unity
// Copyright:       Copyright (C) 2009-2023 Daggerfall Workshop
// Web Site:        http://www.dfworkshop.net
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
// Source Code:     https://github.com/Interkarma/daggerfall-unity

using DaggerfallWorkshop.Game;
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    /// <summary>
    /// Lab measurement: switches off every Light inside the current dungeon.
    ///
    /// One dungeon hall runs 24-25 fps with 70 live lights while a room with 29
    /// runs 28, at *fewer* visible objects. The existing
    /// DFU_INTERIOR_LIGHTS_OFF flag only covers building interiors, so the cost
    /// of dungeon lights has never actually been measured. This switch exists
    /// only to answer that question; it is not a candidate for production.
    ///
    /// Lab gate: DFU_DUNGEON_LIGHTS_OFF=1.
    /// </summary>
    internal sealed class PortableRuntimeV2DungeonLightsOff : MonoBehaviour
    {
        private const string Variable = "DFU_DUNGEON_LIGHTS_OFF";
        private const float TickSeconds = 1f;

        private static int enabledState = -1;
        private static PortableRuntimeV2DungeonLightsOff instance;

        private DaggerfallDungeon currentDungeon;
        private float nextTick;
        private Light[] disabledLights;
        private int disabledCount;
        private bool reported;

        private static bool Enabled
        {
            get
            {
                if (enabledState < 0)
                    enabledState = System.Environment.GetEnvironmentVariable(Variable) == "1" ? 1 : 0;
                return enabledState == 1;
            }
        }

        internal static void Install(Transform owner)
        {
            if (instance != null || !Enabled)
                return;

            GameObject host = new GameObject("Portable Runtime V2 Dungeon Lights Off");
            host.hideFlags = HideFlags.HideInHierarchy;
            if (owner != null)
                host.transform.SetParent(owner, false);
            else
                DontDestroyOnLoad(host);
            instance = host.AddComponent<PortableRuntimeV2DungeonLightsOff>();
        }

        private void Update()
        {
            if (!Enabled)
                return;
            if (Time.unscaledTime < nextTick)
                return;
            nextTick = Time.unscaledTime + TickSeconds;

            DaggerfallDungeon dungeon = FindDungeon();
            if (dungeon == null)
            {
                Restore();
                return;
            }
            if (dungeon != currentDungeon)
            {
                Restore();
                currentDungeon = dungeon;
                Light[] lights = dungeon.GetComponentsInChildren<Light>(true);
                disabledLights = lights;
                // DungeonLightHandler re-enables every light within one block
                // every 0.4 s, so switching them off once at entry silently
                // undoes itself. Turn the handler off first, then blank the
                // lights again on every tick.
                DungeonLightHandler[] handlers =
                    dungeon.GetComponentsInChildren<DungeonLightHandler>(true);
                for (int i = 0; i < handlers.Length; i++)
                    if (handlers[i] != null)
                        handlers[i].enabled = false;
                if (!reported)
                {
                    reported = true;
                    Debug.Log("[PRV2 DUNLIGHT] off lights=" + lights.Length +
                        " handlers=" + handlers.Length);
                }
            }

            if (disabledLights != null)
            {
                for (int i = 0; i < disabledLights.Length; i++)
                {
                    Light light = disabledLights[i];
                    if (light != null && light.enabled)
                    {
                        light.enabled = false;
                        disabledCount++;
                    }
                }
            }
        }

        private static DaggerfallDungeon FindDungeon()
        {
            try
            {
                // Same rule as the other dungeon modules: don't touch the
                // GameManager player property while no player exists.
                GameObject playerObject = GameObject.FindGameObjectWithTag("Player");
                if (playerObject == null)
                    return null;
                PlayerEnterExit enterExit = playerObject.GetComponent<PlayerEnterExit>();
                if (enterExit == null || !enterExit.IsPlayerInsideDungeon)
                    return null;
                return enterExit.Dungeon;
            }
            catch (System.Exception)
            {
                return null;
            }
        }

        private void Restore()
        {
            if (disabledLights != null)
            {
                for (int i = 0; i < disabledLights.Length; i++)
                    if (disabledLights[i] != null)
                        disabledLights[i].enabled = true;
            }
            if (currentDungeon != null)
            {
                DungeonLightHandler[] handlers =
                    currentDungeon.GetComponentsInChildren<DungeonLightHandler>(true);
                for (int i = 0; i < handlers.Length; i++)
                    if (handlers[i] != null)
                        handlers[i].enabled = true;
            }
            disabledLights = null;
            disabledCount = 0;
            currentDungeon = null;
        }

        private void OnDisable()
        {
            Restore();
        }

        private void OnDestroy()
        {
            Restore();
        }
    }
}
