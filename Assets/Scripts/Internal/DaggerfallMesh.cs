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
using System.IO;
using DaggerfallConnect;
using DaggerfallConnect.Utility;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop.PortableRuntimeV2;

namespace DaggerfallWorkshop
{
    [RequireComponent(typeof(MeshFilter))]
    [RequireComponent(typeof(MeshRenderer))]
    public class DaggerfallMesh : MonoBehaviour
    {
        [SerializeField]
        private List<int> defaultTextures = new List<int>();
        [SerializeField]
        private ClimateBases currentClimate;
        [SerializeField]
        private ClimateSeason currentSeason;
        [SerializeField]
        private WindowStyle currentWindowStyle;
        [NonSerialized]
        private bool hasClimateAssignment;
        // Monotonic diagnostics for the FAR cook: material resolution versus
        // renderer assignment. Never used as a behaviour gate.
        public static long ClimateResolveTicks;
        public static long ClimateApplyTicks;
#if UNITY_EDITOR
        // Test seam for exercising the real SetClimate callback without creating
        // DaggerfallUnity/WorldTime in isolated Editor runtime fixtures.
        internal static Func<int, int, ClimateBases, ClimateSeason, WindowStyle, Material>
            EditorClimateMaterialResolverForTests;
#endif
#if UNITY_EDITOR
        [NonSerialized]
        private bool hasARMRAL00LifecycleBinding;
        [NonSerialized]
        private int armal00LifecycleGeneration;
        [NonSerialized]
        private ARMRAL00RuntimeSourceContext armal00LifecycleSource;
        [NonSerialized]
        private ARMRAL00RuntimeOwnerAdapter armal00LifecycleAdapter;

        internal bool HasARMRAL00LifecycleBinding { get { return hasARMRAL00LifecycleBinding; } }
        internal ARMRAL00RuntimeSourceContext ARMRAL00LifecycleSource { get { return armal00LifecycleSource; } }
        internal ARMRAL00RuntimeOwnerAdapter ARMRAL00LifecycleAdapter { get { return armal00LifecycleAdapter; } }

        internal int NextARMRAL00LifecycleGeneration()
        {
            unchecked
            {
                armal00LifecycleGeneration++;
                if (armal00LifecycleGeneration <= 0)
                    armal00LifecycleGeneration = 1;
            }
            return armal00LifecycleGeneration;
        }

        internal void SetARMRAL00LifecycleBinding(
            ARMRAL00RuntimeSourceContext source,
            ARMRAL00RuntimeOwnerAdapter adapter)
        {
            armal00LifecycleSource = source;
            armal00LifecycleAdapter = adapter;
            hasARMRAL00LifecycleBinding = true;
        }

        internal void UpdateARMRAL00LifecycleSource(ARMRAL00RuntimeSourceContext source)
        {
            if (hasARMRAL00LifecycleBinding)
                armal00LifecycleSource = source;
        }

        internal void SetARMRAL00LifecycleAdapter(ARMRAL00RuntimeOwnerAdapter adapter)
        {
            if (hasARMRAL00LifecycleBinding)
                armal00LifecycleAdapter = adapter;
        }

        internal void ClearARMRAL00LifecycleBinding()
        {
            hasARMRAL00LifecycleBinding = false;
            armal00LifecycleSource = default(ARMRAL00RuntimeSourceContext);
            armal00LifecycleAdapter = null;
        }
#endif

        public ClimateBases Climate
        {
            get { return currentClimate; }
            set { currentClimate = value; }
        }

        public ClimateSeason Season
        {
            get { return currentSeason; }
            set { currentSeason = value; }
        }

        public WindowStyle WindowStyle
        {
            get { return currentWindowStyle; }
            set { currentWindowStyle = value; }
        }

        internal bool HasClimateAssignment
        {
            get { return hasClimateAssignment; }
        }

        /// <summary>
        /// Gets number of default textures on model.
        /// </summary>
        public int DefaultTexturesCount
        {
            get { return defaultTextures.Count; }
        }

        /// <summary>
        /// Set default texture keys.
        /// This is used to rebuild materials for texture swaps.
        /// </summary>
        /// <param name="textureKeys">Array of texture keys.</param>
public void SetDefaultTextures(int[] textureKeys)
        {
            PortableRuntimeV2StockCombinedModelsTierTarget tierTarget;
            PortableRuntimeV2StaticGeometryVisibilityTarget visibilityTarget;
            PortableRuntimeV2CombinedModelsAtlasTarget atlasTarget;
            if (!NotifyBeforeSourceMaterialsChange(out tierTarget, out visibilityTarget, out atlasTarget))
                return;

            if (textureKeys == null)
                defaultTextures.Clear();
            else
                defaultTextures.AddRange(textureKeys);

            // This method only updates the key table; a later material rebuild owns
            // atlas recapture after the stock renderer has received matching materials.
            NotifyAfterSourceMaterialsChange(tierTarget, visibilityTarget, atlasTarget, false);
        }

        /// <summary>
        /// Get default texture keys.
        /// </summary>
        /// <returns>Copy of default texture array.</returns>
        public int[] GetDefaultTextures()
        {
            return defaultTextures.ToArray();
        }

        /// <summary>
        /// Rebuild materials back to default with no climate modifier.
        /// </summary>
        /// <param name="dfUnity">DaggerfallUnity singleton. Required for content readers and settings.</param>
        /// <param name="climate">Climate to set.</param>
        /// <param name="season">Season to set.</param>
        /// <param name="windowStyle">Style of window to set.</param>
public void SetClimate(ClimateBases climate, ClimateSeason season, WindowStyle windowStyle)
        {
#if UNITY_EDITOR
            Func<int, int, ClimateBases, ClimateSeason, WindowStyle, Material> climateMaterialResolver =
                EditorClimateMaterialResolverForTests;
            DaggerfallUnity dfUnity = climateMaterialResolver == null
                ? DaggerfallUnity.Instance
                : null;
#else
            DaggerfallUnity dfUnity = DaggerfallUnity.Instance;
#endif

            if (defaultTextures.Count == 0)
                return;

#if UNITY_EDITOR
            // ChangeClimate mutates cached window emission materials, so release
            // any bound hybrid before asking MaterialReader to change them.
            if (!ARMRAL00RuntimeLifecycleBridge.NotifyBeforeSourceMaterialsChange(this))
                return;
#endif
            PortableRuntimeV2UniversalRmbRuntimeTarget universalTarget =
                GetComponent<PortableRuntimeV2UniversalRmbRuntimeTarget>();
            if (universalTarget != null && !universalTarget.BeforeSourceMaterialsChange())
                return;

            Material[] materials = new Material[defaultTextures.Count];
            long climateResolveStarted = System.Diagnostics.Stopwatch.GetTimestamp();
            for (int i = 0; i < defaultTextures.Count; i++)
                #if UNITY_EDITOR
                materials[i] = climateMaterialResolver != null
                    ? climateMaterialResolver(i, defaultTextures[i], climate, season, windowStyle)
                    : dfUnity.MaterialReader.ChangeClimate(defaultTextures[i], climate, season, windowStyle);
#else
                materials[i] = dfUnity.MaterialReader.ChangeClimate(defaultTextures[i], climate, season, windowStyle);
#endif
            ClimateResolveTicks += System.Diagnostics.Stopwatch.GetTimestamp() - climateResolveStarted;

            PortableRuntimeV2StockCombinedModelsTierTarget tierTarget;
            PortableRuntimeV2StaticGeometryVisibilityTarget visibilityTarget;
            PortableRuntimeV2CombinedModelsAtlasTarget atlasTarget;
            long climateApplyStarted = System.Diagnostics.Stopwatch.GetTimestamp();
            if (!NotifyBeforeSourceMaterialsChange(out tierTarget, out visibilityTarget, out atlasTarget))
            {
                ClimateApplyTicks += System.Diagnostics.Stopwatch.GetTimestamp() - climateApplyStarted;
                return;
            }

            GetComponent<MeshRenderer>().sharedMaterials = materials;
            currentClimate = climate;
            currentSeason = season;
            currentWindowStyle = windowStyle;
            hasClimateAssignment = true;
            NotifyAfterSourceMaterialsChange(tierTarget, visibilityTarget, atlasTarget, true);
            ClimateApplyTicks += System.Diagnostics.Stopwatch.GetTimestamp() - climateApplyStarted;
#if UNITY_EDITOR
            PortableRuntimeV2RdbTapestryBatch.NotifySourceMaterialsChanged(this);
#endif
        }

        /// <summary>
        /// Applies current climate settings to model.
        /// </summary>
        public void ApplyCurrentClimate()
        {
            SetClimate(currentClimate, currentSeason, currentWindowStyle);
        }

        /// <summary>
        /// Resolves the climate material set for the private FAR cook block and
        /// updates the climate fields used by validation and colour sampling,
        /// without assigning the array to the renderer. The cook owns an
        /// inactive block and validates the explicit array instead.
        /// </summary>
        public Material[] ResolveClimateForCook(ClimateBases climate, ClimateSeason season, WindowStyle windowStyle)
        {
#if UNITY_EDITOR
            Func<int, int, ClimateBases, ClimateSeason, WindowStyle, Material> climateMaterialResolver =
                EditorClimateMaterialResolverForTests;
            DaggerfallUnity dfUnity = climateMaterialResolver == null
                ? DaggerfallUnity.Instance
                : null;
#else
            DaggerfallUnity dfUnity = DaggerfallUnity.Instance;
#endif
            if (defaultTextures.Count == 0)
                return null;

            Material[] materials = new Material[defaultTextures.Count];
            long climateResolveStarted = System.Diagnostics.Stopwatch.GetTimestamp();
            for (int i = 0; i < defaultTextures.Count; i++)
#if UNITY_EDITOR
                materials[i] = climateMaterialResolver != null
                    ? climateMaterialResolver(i, defaultTextures[i], climate, season, windowStyle)
                    : dfUnity.MaterialReader.ChangeClimate(defaultTextures[i], climate, season, windowStyle);
#else
                materials[i] = dfUnity.MaterialReader.ChangeClimate(defaultTextures[i], climate, season, windowStyle);
#endif
            ClimateResolveTicks += System.Diagnostics.Stopwatch.GetTimestamp() - climateResolveStarted;

            currentClimate = climate;
            currentSeason = season;
            currentWindowStyle = windowStyle;
            hasClimateAssignment = true;
            return materials;
        }

        /// <summary>
        /// Rebuild materials back to default with no climate modifier.
        /// </summary>
        /// <param name="dfUnity">DaggerfallUnity singleton. Required for content readers and settings.</param>
public void DisableClimate(DaggerfallUnity dfUnity)
        {
            if (defaultTextures.Count == 0)
                return;

            int archive, record, frame;
            Material[] materials = new Material[defaultTextures.Count];
            for (int i = 0; i < defaultTextures.Count; i++)
            {
                MaterialReader.ReverseTextureKey(defaultTextures[i], out archive, out record, out frame);
                materials[i] = dfUnity.MaterialReader.GetMaterial(archive, record);
            }

            PortableRuntimeV2StockCombinedModelsTierTarget tierTarget;
            PortableRuntimeV2StaticGeometryVisibilityTarget visibilityTarget;
            PortableRuntimeV2CombinedModelsAtlasTarget atlasTarget;
            if (!NotifyBeforeSourceMaterialsChange(out tierTarget, out visibilityTarget, out atlasTarget))
                return;
            GetComponent<MeshRenderer>().sharedMaterials = materials;
            hasClimateAssignment = false;
            NotifyAfterSourceMaterialsChange(tierTarget, visibilityTarget, atlasTarget, true);
#if UNITY_EDITOR
            PortableRuntimeV2RdbTapestryBatch.NotifySourceMaterialsChanged(this);
#endif
        }

        /// <summary>
        /// Apply dungeon texture table.
        /// </summary>
        /// <param name="dungeonTextureTable">Dungeon texture table changes to apply.</param>
public void SetDungeonTextures(int[] dungeonTextureTable)
        {
            if (defaultTextures.Count == 0)
                return;

            DaggerfallUnity dfUnity = DaggerfallUnity.Instance;
            if (!dfUnity.IsReady)
                return;

            Material[] materials = new Material[defaultTextures.Count];
            DFLocation.ClimateBaseType climateIndex = Game.GameManager.Instance.PlayerGPS.ClimateSettings.ClimateType;
            for (int i = 0; i < defaultTextures.Count; i++)
            {
                MaterialReader.ReverseTextureKey(defaultTextures[i], out int archive, out int record, out _);
                archive = DungeonTextureTables.ApplyTextureTable(archive, dungeonTextureTable, climateIndex);
                materials[i] = dfUnity.MaterialReader.GetMaterial(archive, record);
            }

            PortableRuntimeV2StockCombinedModelsTierTarget tierTarget;
            PortableRuntimeV2StaticGeometryVisibilityTarget visibilityTarget;
            PortableRuntimeV2CombinedModelsAtlasTarget atlasTarget;
            if (!NotifyBeforeSourceMaterialsChange(out tierTarget, out visibilityTarget, out atlasTarget))
                return;
            GetComponent<MeshRenderer>().sharedMaterials = materials;
            hasClimateAssignment = false;
            NotifyAfterSourceMaterialsChange(tierTarget, visibilityTarget, atlasTarget, true);
#if UNITY_EDITOR
            PortableRuntimeV2RdbTapestryBatch.NotifySourceMaterialsChanged(this);
#endif
        }
    

private void NotifyAfterSourceMaterialsChange(
            PortableRuntimeV2StockCombinedModelsTierTarget tierTarget,
            PortableRuntimeV2StaticGeometryVisibilityTarget visibilityTarget,
            PortableRuntimeV2CombinedModelsAtlasTarget atlasTarget,
            bool refreshAtlas)
        {
            if (tierTarget != null)
                tierTarget.AfterSourceMaterialsChange();
            if (visibilityTarget != null)
                visibilityTarget.AfterSourceMaterialsChange();
            if (refreshAtlas && atlasTarget != null)
                atlasTarget.AfterSourceMaterialsChange();
            var actionVisual = GetComponent<PortableRuntimeV2RdbActionModelVisual>();
            if (refreshAtlas && actionVisual != null)
                actionVisual.AfterSourceMaterialsChange();

            PortableRuntimeV2RdbCombinedModelsArrayOwner rdbArrayOwner =
                GetComponentInParent<PortableRuntimeV2RdbCombinedModelsArrayOwner>();
            if (refreshAtlas && rdbArrayOwner != null)
                rdbArrayOwner.AfterSourceMaterialsChange(this);

            PortableRuntimeV2UniversalRmbRuntimeTarget universalTarget =
                GetComponent<PortableRuntimeV2UniversalRmbRuntimeTarget>();
            if (universalTarget != null)
                universalTarget.AfterSourceMaterialsChange(hasClimateAssignment);

#if UNITY_EDITOR
            ARMRAL00RuntimeLifecycleBridge.NotifyAfterSourceMaterialsChange(this);
#endif
        }


        private bool NotifyBeforeSourceMaterialsChange(
            out PortableRuntimeV2StockCombinedModelsTierTarget tierTarget,
            out PortableRuntimeV2StaticGeometryVisibilityTarget visibilityTarget,
            out PortableRuntimeV2CombinedModelsAtlasTarget atlasTarget)
        {
            tierTarget = null;
            visibilityTarget = null;
            atlasTarget = null;
#if UNITY_EDITOR
            if (!ARMRAL00RuntimeLifecycleBridge.NotifyBeforeSourceMaterialsChange(this))
            {
                return false;
            }
#endif
            PortableRuntimeV2UniversalRmbRuntimeTarget universalTarget =
                GetComponent<PortableRuntimeV2UniversalRmbRuntimeTarget>();
            if (universalTarget != null && !universalTarget.BeforeSourceMaterialsChange())
                return false;
            var actionVisual = GetComponent<PortableRuntimeV2RdbActionModelVisual>();
            if (actionVisual != null)
                actionVisual.BeforeSourceMaterialsChange();
            atlasTarget = GetComponent<PortableRuntimeV2CombinedModelsAtlasTarget>();
            tierTarget = GetComponent<PortableRuntimeV2StockCombinedModelsTierTarget>();
            visibilityTarget = GetComponent<PortableRuntimeV2StaticGeometryVisibilityTarget>();
            if (atlasTarget != null)
                atlasTarget.BeforeSourceMaterialsChange();
            if (tierTarget != null)
                tierTarget.BeforeSourceMaterialsChange();
            if (visibilityTarget != null)
                visibilityTarget.BeforeSourceMaterialsChange();

            PortableRuntimeV2RdbCombinedModelsArrayOwner rdbArrayOwner =
                GetComponentInParent<PortableRuntimeV2RdbCombinedModelsArrayOwner>();
            if (rdbArrayOwner != null)
                rdbArrayOwner.BeforeSourceMaterialsChange(this);

            return true;
        }
}
}
