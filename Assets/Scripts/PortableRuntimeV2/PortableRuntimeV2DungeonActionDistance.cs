// Project:         Daggerfall Unity
// Copyright:       Copyright (C) 2009-2023 Daggerfall Workshop
// Web Site:        http://www.dfworkshop.net
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
// Source Code:     https://github.com/Interkarma/daggerfall-unity

using System.Collections.Generic;
using System.Globalization;
using DaggerfallWorkshop.Game;
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    /// <summary>
    /// Hides dungeon action-model props that are further away than a configured
    /// distance.
    ///
    /// After flats and static props are merged, the action models are the largest
    /// remaining group of separate renderers - 43 of 87 visible objects in a
    /// measured dungeon hall. They cannot be merged, because an action can move
    /// or toggle any of them, but most of them are far enough away that they
    /// cannot be made out at 640x480. This switches off only their renderers,
    /// never their colliders, transforms or components, so interaction and
    /// layout are untouched and the change is reversible per prop.
    ///
    /// Lab gate: DFU_ACTION_DISTANCE=<metres>, off when unset.
    ///
    /// DISPROVEN ON THE DEVICE: dungeon action models are not all props. The
    /// node also holds movable architecture (secret doors, platforms, wall
    /// sections), so hiding them by distance punched holes in walls that the
    /// player could see through into other blocks. Measured value of the whole
    /// idea was +0.7 fps. Leave this off; a future attempt needs a size or
    /// component filter that provably excludes structural models.
    /// </summary>
    internal sealed class PortableRuntimeV2DungeonActionDistance : MonoBehaviour
    {
        private const string Variable = "DFU_ACTION_DISTANCE";
        private const float MinimumMeters = 6f;
        private const float MaximumMeters = 60f;
        private const float TickSeconds = 0.5f;
        private const float HysteresisMeters = 2f;

        private static int enabledState = -1;
        private static PortableRuntimeV2DungeonActionDistance instance;
        private static float distanceMeters;

        private DaggerfallDungeon currentDungeon;
        private float nextTick;
        private float restoreSquared;
        private float hideSquared;

        private readonly List<MeshRenderer> hidden = new List<MeshRenderer>(256);
        private readonly HashSet<int> hiddenIds = new HashSet<int>();

        internal static bool Enabled
        {
            get
            {
                if (enabledState < 0)
                    enabledState = ReadDistance() > 0f ? 1 : 0;
                return enabledState == 1;
            }
        }

        private static float ReadDistance()
        {
            if (distanceMeters > 0f)
                return distanceMeters;
            string raw = System.Environment.GetEnvironmentVariable(Variable);
            float value;
            if (string.IsNullOrEmpty(raw) ||
                !float.TryParse(raw, NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out value))
                return 0f;
            if (value < MinimumMeters || value > MaximumMeters)
                return 0f;
            distanceMeters = value;
            return value;
        }

        internal static void Install(Transform owner)
        {
            if (instance != null || !Enabled)
                return;

            GameObject host = new GameObject("Portable Runtime V2 Dungeon Action Distance");
            host.hideFlags = HideFlags.HideInHierarchy;
            if (owner != null)
                host.transform.SetParent(owner, false);
            else
                DontDestroyOnLoad(host);
            instance = host.AddComponent<PortableRuntimeV2DungeonActionDistance>();
        }

        private void Start()
        {
            float meters = ReadDistance();
            if (meters <= 0f)
                return;
            hideSquared = meters * meters;
            float restore = meters - HysteresisMeters;
            if (restore < MinimumMeters)
                restore = MinimumMeters;
            restoreSquared = restore * restore;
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
                if (currentDungeon != null)
                    Restore();
                return;
            }
            if (dungeon != currentDungeon)
            {
                Restore();
                currentDungeon = dungeon;
            }

            Camera camera = Camera.main;
            if (camera == null)
                return;
            Vector3 origin = camera.transform.position;

            DaggerfallRDBBlock[] blocks = dungeon.GetComponentsInChildren<DaggerfallRDBBlock>(true);
            for (int b = 0; b < blocks.Length; b++)
            {
                DaggerfallRDBBlock block = blocks[b];
                if (block == null)
                    continue;
                Transform actionModels = block.transform.Find("Action Models");
                if (actionModels == null)
                    continue;

                DaggerfallMesh[] meshes = actionModels.GetComponentsInChildren<DaggerfallMesh>(true);
                for (int i = 0; i < meshes.Length; i++)
                {
                    DaggerfallMesh mesh = meshes[i];
                    if (mesh == null)
                        continue;
                    MeshRenderer renderer = mesh.GetComponent<MeshRenderer>();
                    if (renderer == null)
                        continue;

                    int id = renderer.GetInstanceID();
                    bool isHidden = hiddenIds.Contains(id);
                    float squared = (renderer.transform.position - origin).sqrMagnitude;

                    if (squared > hideSquared)
                    {
                        if (!isHidden && renderer.enabled)
                        {
                            renderer.enabled = false;
                            hidden.Add(renderer);
                            hiddenIds.Add(id);
                        }
                    }
                    else if (squared <= restoreSquared && isHidden)
                    {
                        renderer.enabled = true;
                        hiddenIds.Remove(id);
                    }
                }
            }

            PruneHidden();
        }

        /// <summary>
        /// Drops entries whose renderer was destroyed or re-enabled by somebody
        /// else, so the list cannot grow for the whole session.
        /// </summary>
        private void PruneHidden()
        {
            if (hidden.Count == 0 || hiddenIds.Count == hidden.Count)
                return;
            for (int i = hidden.Count - 1; i >= 0; i--)
            {
                MeshRenderer renderer = hidden[i];
                if (renderer == null || renderer.enabled)
                {
                    hidden.RemoveAt(i);
                    continue;
                }
                if (!hiddenIds.Contains(renderer.GetInstanceID()))
                    hidden.RemoveAt(i);
            }
        }

        private static DaggerfallDungeon FindDungeon()
        {
            try
            {
                // The GameManager player property throws before the player
                // exists, so the component comes from the tagged object.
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
            for (int i = 0; i < hidden.Count; i++)
                if (hidden[i] != null)
                    hidden[i].enabled = true;
            hidden.Clear();
            hiddenIds.Clear();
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
