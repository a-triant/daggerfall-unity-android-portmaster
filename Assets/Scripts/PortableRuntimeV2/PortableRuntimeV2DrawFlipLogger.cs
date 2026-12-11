// Project:         Daggerfall Unity
// Copyright:       Copyright (C) 2009-2023 Daggerfall Workshop
// Web Site:        http://www.dfworkshop.net
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
// Source Code:     https://github.com/Interkarma/daggerfall-unity

using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    /// <summary>
    /// Names the objects behind a flapping draw-call count.
    ///
    /// In a dungeon the reported draw/batch count moves by tens per frame while
    /// the player stands still, which nothing else in the game does. Counting
    /// cannot explain it, so this compares the set of drawing renderers on a
    /// slow tick and, when the set changes, logs how many flipped and the names
    /// of the first few. That points straight at the code that toggles them.
    ///
    /// Lab only: DFU_DRAW_LOG=1, bounded to forty reports, and it costs a full
    /// renderer scan per tick, so it must never be left on.
    /// </summary>
    internal sealed class PortableRuntimeV2DrawFlipLogger : MonoBehaviour
    {
        private const string Variable = "DFU_DRAW_LOG";
        private const float TickSeconds = 0.25f;
        private const int MaxReports = 40;
        private const int MaxNames = 6;

        private static PortableRuntimeV2DrawFlipLogger instance;
        private static int enabledState = -1;

        private readonly HashSet<int> current = new HashSet<int>();
        private readonly HashSet<int> previous = new HashSet<int>();
        private readonly List<string> names = new List<string>(MaxNames);

        private float nextTick;
        private int reports;
        private int baseline;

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

            GameObject host = new GameObject("Portable Runtime V2 Draw Flip Logger");
            host.hideFlags = HideFlags.HideInHierarchy;
            if (owner != null)
                host.transform.SetParent(owner, false);
            else
                DontDestroyOnLoad(host);
            instance = host.AddComponent<PortableRuntimeV2DrawFlipLogger>();
        }

        private void Update()
        {
            float now = Time.unscaledTime;
            if (now < nextTick || reports >= MaxReports)
                return;
            nextTick = now + TickSeconds;

            current.Clear();
            names.Clear();
            Renderer[] renderers = Resources.FindObjectsOfTypeAll<Renderer>();
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer renderer = renderers[i];
                if (renderer == null || !renderer.enabled)
                    continue;
                GameObject owner = renderer.gameObject;
                if (owner == null || !owner.activeInHierarchy)
                    continue;
                // forceRenderingOff is the other way this port hides a renderer:
                // enabled stays true, submission is skipped. Ignoring it hid
                // every flip made by the visibility/atlas layers.
                if (renderer.forceRenderingOff)
                    continue;
                current.Add(renderer.GetInstanceID());
            }

            if (baseline == 0)
            {
                baseline = current.Count;
                previous.Clear();
                foreach (int id in current)
                    previous.Add(id);
                Debug.Log("[PRV2 DRAW] baseline renderers=" + baseline.ToString(CultureInfo.InvariantCulture));
                return;
            }

            int added = 0;
            foreach (int id in current)
                if (!previous.Contains(id))
                    ++added;
            int removed = 0;
            foreach (int id in previous)
                if (!current.Contains(id))
                    ++removed;

            if (added != 0 || removed != 0)
            {
                ++reports;

                // Name the first few that appeared, then the first few that went
                // away; the name is what identifies the owner of the toggle.
                for (int i = 0; i < renderers.Length && names.Count < MaxNames; i++)
                {
                    Renderer renderer = renderers[i];
                    if (renderer == null)
                        continue;
                    int id = renderer.GetInstanceID();
                    if (current.Contains(id) && !previous.Contains(id))
                        names.Add("+" + Describe(renderer));
                }
                for (int i = 0; i < renderers.Length && names.Count < MaxNames; i++)
                {
                    Renderer renderer = renderers[i];
                    if (renderer == null)
                        continue;
                    int id = renderer.GetInstanceID();
                    if (!current.Contains(id) && previous.Contains(id))
                        names.Add("-" + Describe(renderer));
                }

                string list = string.Empty;
                for (int i = 0; i < names.Count; i++)
                {
                    if (i > 0)
                        list += ";";
                    list += names[i];
                }
                Debug.Log("[PRV2 DRAW] t=" + Time.realtimeSinceStartup.ToString("F1", CultureInfo.InvariantCulture) +
                    " frame=" + Time.frameCount.ToString(CultureInfo.InvariantCulture) +
                    " added=" + added.ToString(CultureInfo.InvariantCulture) +
                    " removed=" + removed.ToString(CultureInfo.InvariantCulture) +
                    " total=" + current.Count.ToString(CultureInfo.InvariantCulture) +
                    " | " + list);
            }

            previous.Clear();
            foreach (int id in current)
                previous.Add(id);
        }

        private static string Describe(Renderer renderer)
        {
            string objectName = renderer.gameObject != null ? renderer.gameObject.name : "?";
            string parent = renderer.transform.parent != null ? renderer.transform.parent.name : "-";
            string material = renderer.sharedMaterial != null ? renderer.sharedMaterial.name : "-";
            string mesh = "-";
            MeshFilter filter = renderer.GetComponent<MeshFilter>();
            if (filter != null && filter.sharedMesh != null)
                mesh = filter.sharedMesh.name;
            // Why the renderer left the drawing set: disabled, forceRenderingOff,
            // or an inactive ancestor. Three different subsystems do this, and
            // the field that flipped is what names the one responsible.
            return renderer.GetType().Name + ":" + objectName + "<" + parent + ">" +
                " mat=" + material + " mesh=" + mesh +
                " en=" + (renderer.enabled ? 1 : 0) +
                " act=" + (renderer.gameObject != null && renderer.gameObject.activeInHierarchy ? 1 : 0) +
                " off=" + (renderer.forceRenderingOff ? 1 : 0) +
                " anc=" + InactiveAncestorName(renderer.transform);
        }

        /// <summary>
        /// Name of the highest GameObject in the chain that is switched off, or
        /// "-" when every ancestor is active. A block being deactivated and a
        /// single object being disabled look identical in a count, but only one
        /// of them shows up here.
        /// </summary>
        private static string InactiveAncestorName(Transform transform)
        {
            string name = "-";
            for (Transform current = transform; current != null; current = current.parent)
                if (!current.gameObject.activeSelf)
                    name = current.gameObject.name;
            return name;
        }
    }
}
