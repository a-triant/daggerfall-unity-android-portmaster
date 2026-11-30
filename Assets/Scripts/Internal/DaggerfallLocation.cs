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
#if UNITY_EDITOR
using UnityEditor;
#endif
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using DaggerfallConnect;
using DaggerfallConnect.Utility;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop.Utility;
#if UNITY_EDITOR || DEVELOPMENT_BUILD || PORTABLE_RUNTIME_V2_FRAMEWORK_DIAGNOSTICS || PORTABLE_RUNTIME_V2_SOURCE_TIMINGS
using DaggerfallWorkshop.PortableRuntimeV2;
#endif

namespace DaggerfallWorkshop
{
    public class DaggerfallLocation : MonoBehaviour
    {
        bool isSet = false;
        DaggerfallUnity dfUnity;
        DaggerfallBillboardBatch streamingNatureBillboardBatch;

        [SerializeField]
        private LocationSummary summary;

        // Climate texture swaps
        public LocationClimateUse ClimateUse = LocationClimateUse.UseLocation;
        public ClimateBases CurrentClimate = ClimateBases.Temperate;
        public ClimateSeason CurrentSeason = ClimateSeason.Summer;
        public ClimateNatureSets CurrentNatureSet = ClimateNatureSets.TemperateWoodland;

        // Window texture swaps
        public WindowStyle WindowTextureStyle = WindowStyle.Day;

        // Internal time and space texture swaps
        DaggerfallDateTime.Seasons lastSeason;
        bool lastCityLightsFlag;

        // Start markers
        [SerializeField]
        List<GameObject> startMarkers = new List<GameObject>();

        // Location area in world units
        int locationWorldRectMinX;
        int locationWorldRectMaxX;
        int locationWorldRectMinZ;
        int locationWorldRectMaxZ;

        public LocationSummary Summary
        {
            get { return summary; }
        }

        public GameObject[] StartMarkers
        {
            get
            {
                if (startMarkers.Count == 0) EnumerateStartMarkers();
                return startMarkers.ToArray();
            }
        }

        public DaggerfallStaticDoors[] StaticDoorCollections
        {
            get { return EnumerateStaticDoorCollections(); }
        }

        public RectOffset LocationRect
        {
            get { return new RectOffset(locationWorldRectMinX, locationWorldRectMaxX, locationWorldRectMinZ, locationWorldRectMaxZ); }
        }

        [Serializable]
        public struct LocationSummary
        {
            public int MapID;
            public int Longitude;
            public int Latitude;
            public int MapPixelX;
            public int MapPixelY;
            public int WorldCoordX;
            public int WorldCoordZ;
            public string RegionName;
            public string LocationName;
            public MapsFile.Climates WorldClimate;
            public DFRegion.LocationTypes LocationType;
            public DFRegion.DungeonTypes DungeonType;
            public bool HasDungeon;
            public ClimateBases Climate;
            public ClimateNatureSets Nature;
            public int SkyBase;
            public DaggerfallBillboardBatch NatureBillboardBatch;
            public int BlockWidth;
            public int BlockHeight;
            public DFLocation LegacyLocation;
        }

        void Start()
        {
        }

        void Update()
        {
#if PORTABLE_RUNTIME_V2_SOURCE_TIMINGS
            using (PortableRuntimeV2SourceTimingScope sourceTiming =
                PortableRuntimeV2SourceTimings.BeginScope(
                    PortableRuntimeV2SourceTimingBucket.TerrainLocation))
            {
#endif
#if UNITY_EDITOR || DEVELOPMENT_BUILD || PORTABLE_RUNTIME_V2_FRAMEWORK_DIAGNOSTICS
            using (PortableRuntimeV2FrameWorkDiagnostics.BeginScope(
                PortableRuntimeV2FrameWorkSubsystem.LocationUpdate))
            {
#endif
            // Do nothing if not ready
            if (!ReadyCheck())
                return;

            // Handle automated texture swaps
            if (dfUnity.Option_AutomateTextureSwaps)
            {
                // Only process if climate, season, day/night, or weather changed
                if (lastSeason != dfUnity.WorldTime.Now.SeasonValue ||
                    lastCityLightsFlag != dfUnity.WorldTime.Now.IsCityLightsOn)
                {
                    ApplyTimeAndSpace();
                    lastSeason = dfUnity.WorldTime.Now.SeasonValue;
                    lastCityLightsFlag = dfUnity.WorldTime.Now.IsCityLightsOn;
                }
            }
#if UNITY_EDITOR || DEVELOPMENT_BUILD || PORTABLE_RUNTIME_V2_FRAMEWORK_DIAGNOSTICS
            }
#endif
#if PORTABLE_RUNTIME_V2_SOURCE_TIMINGS
            }
#endif
        }

        private void ApplyTimeAndSpace()
        {
            // Get season and weather
            if (dfUnity.WorldTime.Now.SeasonValue == DaggerfallDateTime.Seasons.Winter)
                CurrentSeason = ClimateSeason.Winter;
            else
                CurrentSeason = ClimateSeason.Summer;

            // Set windows
            if (dfUnity.WorldTime.Now.IsCityLightsOn)
                WindowTextureStyle = WindowStyle.Night;
            else
                WindowTextureStyle = WindowStyle.Day;

            // Apply changes
            ApplyClimateSettings();
        }

        public void SetLocation(DFLocation location, bool performLayout = true)
        {
            if (!ReadyCheck())
                return;

            // Validate
            if (this.isSet)
                throw new Exception("This location has already been set.");
            if (!location.Loaded)
                throw new Exception("DFLocation not loaded.");

            // Set summary
            summary = new LocationSummary();
            summary.MapID = location.MapTableData.MapId;
            summary.Longitude = (int)location.MapTableData.Longitude;
            summary.Latitude = (int)location.MapTableData.Latitude;
            DFPosition mapPixel = MapsFile.LongitudeLatitudeToMapPixel(summary.Longitude, summary.Latitude);
            DFPosition worldCoord = MapsFile.MapPixelToWorldCoord(mapPixel.X, mapPixel.Y);
            summary.MapPixelX = mapPixel.X;
            summary.MapPixelY = mapPixel.Y;
            summary.WorldCoordX = worldCoord.X;
            summary.WorldCoordZ = worldCoord.Y;
            summary.RegionName = location.RegionName;
            summary.LocationName = location.Name;
            summary.WorldClimate = (MapsFile.Climates)location.Climate.WorldClimate;
            summary.LocationType = location.MapTableData.LocationType;
            summary.DungeonType = location.MapTableData.DungeonType;
            summary.HasDungeon = location.HasDungeon;
            summary.Climate = ClimateSwaps.FromAPIClimateBase(location.Climate.ClimateType);
            summary.Nature = ClimateSwaps.FromAPITextureSet(location.Climate.NatureSet);
            summary.SkyBase = location.Climate.SkyBase;
            summary.BlockWidth = location.Exterior.ExteriorData.Width;
            summary.BlockHeight = location.Exterior.ExteriorData.Height;
            summary.LegacyLocation = location;

            // Assign starting climate
            CurrentSeason = ClimateSeason.Summer;
            CurrentClimate = summary.Climate;
            CurrentNatureSet = summary.Nature;

            // Perform layout
            if (performLayout)
            {
                LayoutLocation(ref location);
                ApplyClimateSettings();
            }

            // Set location rect
            SetLocationRect();

            // Seal location
            isSet = true;
        }

        public void ApplyClimateSettings()
        {
            TryApplyClimateSettings();
        }

        /// <summary>
        /// Applies a full location climate refresh and reports whether the
        /// location was ready to publish all owned nature batches.
        /// </summary>
        public bool TryApplyClimateSettings()
        {
            return ApplyClimateSettingsInternal(transform, true);
        }

        /// <summary>
        /// Applies the location's current climate to newly-added content only.
        /// Used while an exterior location is growing so already-correct blocks
        /// are not rebuilt after every neighboring RMB is streamed in.
        /// </summary>
        public void ApplyClimateSettingsForNewContent(Transform contentRoot)
        {
            if (contentRoot == null || contentRoot == transform || !contentRoot.IsChildOf(transform))
            {
                // Preserve correctness if a caller cannot prove the new-content scope.
                ApplyClimateSettings();
                return;
            }

            ApplyClimateSettingsInternal(contentRoot, false);
        }

        /// <summary>
        /// Registers the nature batch owned by StreamingWorld for this location.
        /// StreamingWorld builds locations with SetLocation(..., false), so that
        /// batch is separate from LocationSummary.NatureBillboardBatch.
        /// </summary>
        public void RegisterStreamingNatureBillboardBatch(DaggerfallBillboardBatch batch)
        {
            if (batch != null && batch.transform != transform && !batch.transform.IsChildOf(transform))
                throw new ArgumentException("Streaming nature batch must be a child of this location.", nameof(batch));

            streamingNatureBillboardBatch = batch;
        }

        private bool ApplyClimateSettingsInternal(Transform contentRoot, bool updateSharedNatureBatch)
        {
            // Do nothing if not ready
            if (!ReadyCheck())
                return false;

            // Process all DaggerfallMesh child components
            DaggerfallMesh[] meshArray = contentRoot.GetComponentsInChildren<DaggerfallMesh>();
            foreach (var dm in meshArray)
            {
                switch (ClimateUse)
                {
                    case LocationClimateUse.UseLocation:
                        dm.SetClimate(Summary.Climate, CurrentSeason, WindowTextureStyle);
                        break;
                    case LocationClimateUse.Custom:
                        dm.SetClimate(CurrentClimate, CurrentSeason, WindowTextureStyle);
                        break;
                    case LocationClimateUse.Disabled:
                        dm.DisableClimate(dfUnity);
                        break;
                }
            }

            // Process all DaggerfallGroundMesh child components
            DaggerfallGroundPlane[] groundMeshArray = contentRoot.GetComponentsInChildren<DaggerfallGroundPlane>();
            foreach (var gm in groundMeshArray)
            {
                switch (ClimateUse)
                {
                    case LocationClimateUse.UseLocation:
                        gm.SetClimate(dfUnity, Summary.Climate, CurrentSeason);
                        break;
                    case LocationClimateUse.Custom:
                        gm.SetClimate(dfUnity, CurrentClimate, CurrentSeason);
                        break;
                    case LocationClimateUse.Disabled:
                        gm.SetClimate(dfUnity, ClimateBases.Temperate, ClimateSeason.Summer);
                        break;
                }
            }

            // Determine correct nature archive
            int natureArchive = GetNatureArchive();

            // Process all DaggerfallBillboard child components
            Billboard[] billboardArray = contentRoot.GetComponentsInChildren<Billboard>();
            foreach (var db in billboardArray)
            {
                if (db.Summary.FlatType == FlatTypes.Nature)
                {
                    // Billboard is already aligned to base
                    // But we're potentially changing the archive
                    // Because the summary size can change, we have to cancel
                    // the "base" alignment and reapply it after
                    Vector3 offset = Vector3.zero;
                    offset.y = (db.Summary.Size.y / 2);
                    db.transform.position -= offset;

                    // Apply recalculated nature archive
                    db.SetMaterial(natureArchive, db.Summary.Record);

                    // Re-align to base
                    offset.y = (db.Summary.Size.y / 2);
                    db.transform.position += offset;
                }
                else
                {
                    // All other flats are just reapplied to handle any other changes
                    db.SetMaterial(db.Summary.Archive, db.Summary.Record);
                }
            }

            // Refresh both stock layout batches and the separately-owned
            // StreamingWorld batch. Scoped new-content updates deliberately
            // leave shared batches alone while neighboring RMBs are appended.
            if (updateSharedNatureBatch)
            {
                if (summary.NatureBillboardBatch != null)
                {
                    summary.NatureBillboardBatch.SetMaterial(natureArchive, true);
                    summary.NatureBillboardBatch.Apply();
                }

                if (streamingNatureBillboardBatch != null &&
                    streamingNatureBillboardBatch != summary.NatureBillboardBatch)
                {
                    streamingNatureBillboardBatch.SetMaterial(natureArchive, true);
                    streamingNatureBillboardBatch.Apply();
                }
            }

            return true;
        }

        /// <summary>
        /// Rebuild start markers.
        /// </summary>
        public void EnumerateStartMarkers()
        {
            // Process all DaggerfallBillboard child components
            Billboard[] billboardArray = GetComponentsInChildren<Billboard>();
            startMarkers.Clear();
            foreach (var db in billboardArray)
            {
                if (db.Summary.FlatType == FlatTypes.Editor && db.Summary.EditorFlatType == EditorFlatTypes.Start)
                {
                    startMarkers.Add(db.gameObject);
                }
            }
        }        

        // Enumerates all static doors in child blocks
        DaggerfallStaticDoors[] EnumerateStaticDoorCollections()
        {
            return GetComponentsInChildren<DaggerfallStaticDoors>();
        }

        #region Private Methods

        /// <summary>
        /// Helper to get location rect in world coordinates.
        /// </summary>
        /// <param name="location">Target location.</param>
        /// <returns>Location rect in world space. xMin,yMin is SW corner. xMax,yMax is NE corner.</returns>
        public static Rect GetLocationRect(DFLocation location)
        {
            // This finds the absolute SW origin of map pixel in world coords
            DFPosition mapPixel = MapsFile.LongitudeLatitudeToMapPixel(location.MapTableData.Longitude, location.MapTableData.Latitude);
            DFPosition worldOrigin = MapsFile.MapPixelToWorldCoord(mapPixel.X, mapPixel.Y);

            // Find tile offset point using same logic as terrain helper
            DFPosition tileOrigin = TerrainHelper.GetLocationTerrainTileOrigin(location);

            // Adjust world origin by tileorigin*2 in world units
            worldOrigin.X += (tileOrigin.X * 2) * MapsFile.WorldMapTileDim;
            worldOrigin.Y += (tileOrigin.Y * 2) * MapsFile.WorldMapTileDim;

            // Get width and height of location in world units
            int width = location.Exterior.ExteriorData.Width * MapsFile.WorldMapRMBDim;
            int height = location.Exterior.ExteriorData.Height * MapsFile.WorldMapRMBDim;

            // Create location rect in world coordinates
            Rect locationRect = new Rect() {
                xMin = worldOrigin.X,
                xMax = worldOrigin.X + width,
                yMin = worldOrigin.Y,
                yMax = worldOrigin.Y + height,
            };

            return locationRect;
        }

        void SetLocationRect()
        {
            // Convert world coords to map pixel coords then back again
            // This finds the absolute SW origin of this map pixel in world coords
            DFPosition mapPixel = new DFPosition(Summary.MapPixelX, Summary.MapPixelY);
            DFPosition worldOrigin = MapsFile.MapPixelToWorldCoord(mapPixel.X, mapPixel.Y);

            // Find tile offset point using same logic as terrain helper
            DFLocation currentLocation = Summary.LegacyLocation;
            DFPosition tileOrigin = TerrainHelper.GetLocationTerrainTileOrigin(currentLocation);

            // Adjust world origin by tileorigin*2 in world units
            worldOrigin.X += (tileOrigin.X * 2) * MapsFile.WorldMapTileDim;
            worldOrigin.Y += (tileOrigin.Y * 2) * MapsFile.WorldMapTileDim;

            // Get width and height of location in world units
            int width = currentLocation.Exterior.ExteriorData.Width * MapsFile.WorldMapRMBDim;
            int height = currentLocation.Exterior.ExteriorData.Height * MapsFile.WorldMapRMBDim;

            // Set location rect in world coordinates
            locationWorldRectMinX = worldOrigin.X;
            locationWorldRectMaxX = worldOrigin.X + width;
            locationWorldRectMinZ = worldOrigin.Y;
            locationWorldRectMaxZ = worldOrigin.Y + height;
        }

        private int GetNatureArchive()
        {
            int natureArchive;
            switch (ClimateUse)
            {
                case LocationClimateUse.UseLocation:
                    natureArchive = ClimateSwaps.GetNatureArchive(summary.Nature, CurrentSeason);
                    break;
                case LocationClimateUse.Custom:
                    natureArchive = ClimateSwaps.GetNatureArchive(CurrentNatureSet, CurrentSeason);
                    break;
                case LocationClimateUse.Disabled:
                default:
                    natureArchive = ClimateSwaps.GetNatureArchive(ClimateNatureSets.TemperateWoodland, ClimateSeason.Summer);
                    break;
            }

            return natureArchive;
        }

        /// <summary>
        /// Performs a fully standalone in-place location layout.
        /// This method is used only by editor layouts, not by streaming world.
        /// </summary>
        private void LayoutLocation(ref DFLocation location)
        {
#if SHOW_LAYOUT_TIMES
            // Start timing
            System.Diagnostics.Stopwatch stopwatch = System.Diagnostics.Stopwatch.StartNew();
            long startTime = stopwatch.ElapsedMilliseconds;
#endif

            // Get city dimensions
            int width = location.Exterior.ExteriorData.Width;
            int height = location.Exterior.ExteriorData.Height;

            // Create billboard batch game objects for this location
            //TextureAtlasBuilder miscBillboardAtlas = null;
            summary.NatureBillboardBatch = null;
            DaggerfallBillboardBatch lightsBillboardBatch = null;
            DaggerfallBillboardBatch animalsBillboardBatch = null;
            //DaggerfallBillboardBatch miscBillboardBatch = null;
            if (dfUnity.Option_BatchBillboards)
            {
                //miscBillboardAtlas = dfUnity.MaterialReader.MiscBillboardAtlas;
                int natureArchive = ClimateSwaps.GetNatureArchive(CurrentNatureSet, CurrentSeason);
                summary.NatureBillboardBatch = GameObjectHelper.CreateBillboardBatchGameObject(natureArchive, transform);
                lightsBillboardBatch = GameObjectHelper.CreateBillboardBatchGameObject(TextureReader.LightsTextureArchive, transform);
                animalsBillboardBatch = GameObjectHelper.CreateBillboardBatchGameObject(TextureReader.AnimalsTextureArchive, transform);
                //miscBillboardBatch = GameObjectHelper.CreateBillboardBatchGameObject(miscBillboardAtlas.AtlasMaterial, transform);
            }

            // Import blocks
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    if (dfUnity.Option_BatchBillboards)
                    {
                        // Set block origin for billboard batches
                        // This causes next additions to be offset by this position
                        Vector3 blockOrigin = new Vector3((x * RMBLayout.RMBSide), 0, (y * RMBLayout.RMBSide));
                        summary.NatureBillboardBatch.BlockOrigin = blockOrigin;
                        lightsBillboardBatch.BlockOrigin = blockOrigin;
                        animalsBillboardBatch.BlockOrigin = blockOrigin;
                        //miscBillboardBatch.BlockOrigin = blockOrigin;
                    }

                    string blockName = dfUnity.ContentReader.BlockFileReader.CheckName(dfUnity.ContentReader.MapFileReader.GetRmbBlockName(location, x, y));
                    GameObject go;
#if PORTABLE_RUNTIME_V2_SOURCE_TIMINGS
                    using (PortableRuntimeV2SourceTimingScope sourceTiming =
                        PortableRuntimeV2SourceTimings.BeginScope(
                            PortableRuntimeV2SourceTimingBucket.TerrainLocation))
                    {
                        PortableRuntimeV2SourceTimings.Count(
                            PortableRuntimeV2SourceTimingCounter.RmbBlockBuildCalls);
#endif
                    go = GameObjectHelper.CreateRMBBlockGameObject(
                        blockName,
                        x,
                        y,
                        location.MapTableData.MapId,
                        location.LocationIndex,
                        dfUnity.Option_RMBGroundPlane,
                        dfUnity.Option_CityBlockPrefab,
                        summary.NatureBillboardBatch,
                        lightsBillboardBatch,
                        animalsBillboardBatch,
                        null, //miscBillboardAtlas,
                        null, //miscBillboardBatch,
                        CurrentNatureSet,
                        CurrentSeason);
#if PORTABLE_RUNTIME_V2_SOURCE_TIMINGS
                    }
#endif
                    go.transform.parent = this.transform;
                    go.transform.position = new Vector3((x * RMBLayout.RMBSide), 0, (y * RMBLayout.RMBSide));
                }
            }

            // Apply batches
            if (summary.NatureBillboardBatch) summary.NatureBillboardBatch.Apply();
            if (lightsBillboardBatch) lightsBillboardBatch.Apply();
            if (animalsBillboardBatch) animalsBillboardBatch.Apply();
            //if (miscBillboardBatch) miscBillboardBatch.Apply();

            // Enumerate start marker game objects
            EnumerateStartMarkers();

#if SHOW_LAYOUT_TIMES
            // Show timer
            long totalTime = stopwatch.ElapsedMilliseconds - startTime;
            DaggerfallUnity.LogMessage(string.Format("Time to layout location: {0}ms", totalTime), true);
#endif
        }

        private bool ReadyCheck()
        {
            // Ensure we have a DaggerfallUnity reference
            if (dfUnity == null)
            {
                dfUnity = DaggerfallUnity.Instance;
            }

            // Do nothing if DaggerfallUnity not ready
            if (!dfUnity.IsReady)
            {
                DaggerfallUnity.LogMessage("DaggerfallLocation: DaggerfallUnity component is not ready. Have you set your Arena2 path?");
                return false;
            }

            return true;
        }

        #endregion
    }
}
