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
    /// Cycles a fixed list of measurement stages on a timer, so one long play
    /// session yields paired statistics instead of many short manual runs.
    ///
    /// Each stage is applied for DFU_AB_PERIOD seconds (default 60) and is
    /// announced in the log as "[PRV2 AB] stage=N name=..." at the same clock
    /// the memory census samples use, so average FPS per stage is derived from
    /// the frame counter the census already records.
    ///
    /// Stages alternate with a plain baseline so every experiment is measured
    /// against an immediately neighbouring reference frame of the same scene.
    /// Lab only: DFU_AB_CYCLE=1.
    /// </summary>
    internal sealed class PortableRuntimeV2LabAbScheduler : MonoBehaviour
    {
        private const string EnableVariable = "DFU_AB_CYCLE";
        private const string PeriodVariable = "DFU_AB_PERIOD";

        private static readonly string[] StageNames =
        {
            "baseline",
            "props-off",
            "baseline",
            "billboards-off",
            "baseline",
            "static-facing",
        };

        private static PortableRuntimeV2LabAbScheduler instance;
        private static int enabledState = -1;

        private float period = 60f;
        private float nextSwitch;
        private int stage = -1;
        private readonly List<MeshRenderer> billboardRenderers = new List<MeshRenderer>(512);

        internal static void Install(Transform owner)
        {
            if (instance != null)
                return;
            if (enabledState < 0)
                enabledState = System.Environment.GetEnvironmentVariable(EnableVariable) == "1" ? 1 : 0;
            if (enabledState != 1)
                return;

            GameObject host = new GameObject("Portable Runtime V2 Lab AB Scheduler");
            host.hideFlags = HideFlags.HideInHierarchy;
            if (owner != null)
                host.transform.SetParent(owner, false);
            else
                DontDestroyOnLoad(host);
            instance = host.AddComponent<PortableRuntimeV2LabAbScheduler>();
        }

        private void Start()
        {
            float value;
            string raw = System.Environment.GetEnvironmentVariable(PeriodVariable);
            if (!string.IsNullOrEmpty(raw) &&
                float.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out value) &&
                value >= 10f && value <= 600f)
                period = value;

            nextSwitch = Time.realtimeSinceStartup;
        }

        private void Update()
        {
            if (Time.realtimeSinceStartup < nextSwitch)
                return;

            nextSwitch = Time.realtimeSinceStartup + period;
            stage = (stage + 1) % StageNames.Length;
            Apply(StageNames[stage]);

            Debug.Log("[PRV2 AB] stage=" + stage.ToString(CultureInfo.InvariantCulture) +
                " name=" + StageNames[stage] +
                " t=" + Time.realtimeSinceStartup.ToString("F1", CultureInfo.InvariantCulture));
        }

        private void Apply(string name)
        {
            switch (name)
            {
                case "billboards-off":
                    SetBillboardsHidden(true);
                    SetPropsHidden(false);
                    break;
                case "props-off":
                    SetBillboardsHidden(false);
                    SetPropsHidden(true);
                    break;
                case "static-facing":
                    SetBillboardsHidden(false);
                    SetPropsHidden(false);
                    SetStaticFacing(true);
                    return;
                default:
                    SetBillboardsHidden(false);
                    SetPropsHidden(false);
                    break;
            }
            SetStaticFacing(false);
        }

        private readonly List<MeshRenderer> propRenderers = new List<MeshRenderer>(256);

        /// <summary>
        /// Hides the dungeon props: every DaggerfallMesh object except the
        /// block's combined "Models" node, which the array presentation already
        /// owns. This is the measurement of what merging them would be worth,
        /// not a candidate for production.
        /// </summary>
        private void SetPropsHidden(bool hidden)
        {
            if (hidden)
            {
                propRenderers.Clear();
                DaggerfallMesh[] meshes = Resources.FindObjectsOfTypeAll<DaggerfallMesh>();
                for (int i = 0; i < meshes.Length; i++)
                {
                    DaggerfallMesh mesh = meshes[i];
                    if (mesh == null || mesh.gameObject.name == "Models")
                        continue;
                    MeshRenderer renderer = mesh.GetComponent<MeshRenderer>();
                    if (renderer != null && renderer.enabled)
                        propRenderers.Add(renderer);
                }
                for (int i = 0; i < propRenderers.Count; i++)
                    if (propRenderers[i] != null)
                        propRenderers[i].enabled = false;
                return;
            }

            for (int i = 0; i < propRenderers.Count; i++)
                if (propRenderers[i] != null)
                    propRenderers[i].enabled = true;
            propRenderers.Clear();
        }

        private void SetBillboardsHidden(bool hidden)
        {
            if (hidden)
            {
                billboardRenderers.Clear();
                DaggerfallBillboard[] billboards = Resources.FindObjectsOfTypeAll<DaggerfallBillboard>();
                for (int i = 0; i < billboards.Length; i++)
                {
                    if (billboards[i] == null)
                        continue;
                    MeshRenderer renderer = billboards[i].GetComponent<MeshRenderer>();
                    if (renderer != null)
                        billboardRenderers.Add(renderer);
                }
                for (int i = 0; i < billboardRenderers.Count; i++)
                    if (billboardRenderers[i] != null)
                        billboardRenderers[i].enabled = false;
                return;
            }

            for (int i = 0; i < billboardRenderers.Count; i++)
                if (billboardRenderers[i] != null)
                    billboardRenderers[i].enabled = true;
            billboardRenderers.Clear();
        }

        private static void SetStaticFacing(bool on)
        {
            PortableRuntimeV2BillboardGate.ForcedState = on ? 1 : 0;
        }
    }
}
