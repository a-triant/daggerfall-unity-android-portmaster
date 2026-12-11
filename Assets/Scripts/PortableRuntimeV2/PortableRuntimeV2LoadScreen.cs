// Project:         Daggerfall Unity
// Copyright:       Copyright (C) 2009-2023 Daggerfall Workshop
// Web Site:        http://www.dfworkshop.net
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
// Source Code:     https://github.com/Interkarma/daggerfall-unity

using System;
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    /// <summary>
    /// Full-screen black cover with a LOADING label, shown while the game builds
    /// a world: save loads and every door transition.
    ///
    /// A camera mask was tried first and did not hide the world, and a UI canvas
    /// can never cover the game's IMGUI layer (the crosshair is drawn there and
    /// composites over every canvas).  IMGUI is exactly what does draw on top, so
    /// this cover is an OnGUI quad with a very low GUI.depth: lower depth draws
    /// last, i.e. above the HUD, the crosshair and the controller cursor.
    ///
    /// Show()/Hide() are counted, because one save load can contain a door
    /// transition inside it; the cover must survive until the outermost scope ends.
    /// </summary>
    public sealed class PortableRuntimeV2LoadScreen : MonoBehaviour
    {
        // The whole save load tail on a dungeon (build, automap rebuild, release
        // barrier, asset unload) was measured at 66 s; 45 s lifted the cover in
        // the middle of it and exposed two freezes of 13.8 s and 24.1 s.
        private const float MaxSeconds = 300f;
        private static PortableRuntimeV2LoadScreen instance;
        private static int depth;
        private static float shownAt;
        private static float hiddenAt = -1f;
        private static GUIStyle labelStyle;
        private static bool drawnLogged;
        private static readonly string[] DotsText =
        {
            "LOADING", "LOADING.", "LOADING..", "LOADING...",
        };

        // Bounded frame-gap trace, enabled with DFU_GAP_LOG=1.  It keeps running
        // after the cover lifts, because a freeze there would still be visible.
        private static bool gapLogInit;
        private static bool gapLogEnabled;
        private float lastTickAt;
        private int gapLogs;

        // With domain reload disabled, statics survive a play session. A cover
        // left up by a failed load must not paint over the next session.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            instance = null;
            depth = 0;
            shownAt = 0f;
            hiddenAt = -1f;
            drawnLogged = false;
            gapLogInit = false;
            gapLogEnabled = false;
        }

        public static void Show()
        {
            if (instance == null)
            {
                GameObject host = new GameObject("PortableRuntimeV2LoadScreen");
                DontDestroyOnLoad(host);
                instance = host.AddComponent<PortableRuntimeV2LoadScreen>();
            }
            ++depth;
            if (depth == 1)
            {
                shownAt = Time.realtimeSinceStartup;
                Debug.Log("[PRV2 LOAD] screen on frame=" + Time.frameCount);
            }
        }

        public static void Hide()
        {
            if (depth <= 0)
                return;
            --depth;
            if (depth == 0)
            {
                hiddenAt = Time.realtimeSinceStartup;
                Debug.Log("[PRV2 LOAD] screen off ms=" +
                          (int)((hiddenAt - shownAt) * 1000f) +
                          " frame=" + Time.frameCount);
            }
        }

        private static bool GapLogEnabled
        {
            get
            {
                if (!gapLogInit)
                {
                    gapLogInit = true;
                    gapLogEnabled = System.Environment.GetEnvironmentVariable(
                        "DFU_GAP_LOG") == "1";
                }
                return gapLogEnabled;
            }
        }

        private void Update()
        {
            if (depth > 0 && Time.realtimeSinceStartup - shownAt > MaxSeconds)
            {
                Debug.Log("[PRV2 LOAD] screen watchdog off");
                depth = 0;
                hiddenAt = Time.realtimeSinceStartup;
            }

            float now = Time.realtimeSinceStartup;
            float gap = lastTickAt > 0f ? now - lastTickAt : 0f;
            lastTickAt = now;
            if (!GapLogEnabled || gap < 0.5f || gapLogs >= 200)
                return;
            ++gapLogs;
            Debug.Log("[PRV2 GAP] ms=" + (int)(gap * 1000f) +
                      " frame=" + Time.frameCount +
                      " cover=" + (depth > 0 ? 1 : 0) +
                      " sinceoff=" + (hiddenAt > 0f
                          ? (now - hiddenAt).ToString("F1")
                          : "-"));
        }

        private static GUIStyle LabelStyle
        {
            get
            {
                if (labelStyle == null)
                {
                    labelStyle = new GUIStyle(GUI.skin.label);
                    labelStyle.alignment = TextAnchor.MiddleCenter;
                    labelStyle.fontSize = 26;
                    labelStyle.fontStyle = FontStyle.Bold;
                }
                return labelStyle;
            }
        }

        private void OnGUI()
        {
            if (depth <= 0)
                return;
            // Lower depth draws on top of every other IMGUI element, including
            // InputManager's controller cursor (which sets depth 0). The value
            // is intentionally left at -1000: restoring it at the end of this
            // call let the cursor and other handlers draw over the cover.
            GUI.depth = -1000;
            Rect full = new Rect(0f, 0f, Screen.width, Screen.height);

            Color previous = GUI.color;
            GUI.color = Color.black;
            GUI.DrawTexture(full, Texture2D.whiteTexture);
            if (!drawnLogged)
            {
                drawnLogged = true;
                Debug.Log("[PRV2 LOAD] cover drawn " + Screen.width + "x" + Screen.height);
            }

            // The backdrop is already on screen; a failure while drawing the label
            // must never abort the frame and take the cover with it.
            try
            {
                // GUI.color multiplies the text colour, so it must be reset before
                // the label is drawn or the word is painted black on black.
                GUI.color = Color.white;
                GUIStyle style = LabelStyle;
                if (style != null)
                {
                    int dots = (int)((Time.realtimeSinceStartup - shownAt) / 0.35f) % 4;
                    style.normal.textColor = new Color(0.92f, 0.92f, 0.92f, 1f);
                    GUI.Label(new Rect(0f, Screen.height * 0.5f - 20f, Screen.width, 40f),
                              DotsText[dots], style);
                }
            }
            catch (Exception) { }
            GUI.color = previous;
        }
    }
}
