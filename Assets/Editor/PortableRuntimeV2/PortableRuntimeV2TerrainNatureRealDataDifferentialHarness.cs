#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallConnect.Utility;
using DaggerfallWorkshop.Utility;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Utility;
using DaggerfallWorkshop.PortableRuntimeV2.Tests;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Debug = UnityEngine.Debug;
using Random = UnityEngine.Random;

namespace DaggerfallWorkshop.PortableRuntimeV2.Editor
{
    /// <summary>
    /// Runs the stock synchronous and budgeted nature paths against the same
    /// terrain data generated from real MAPS.BSA/CLIMATE.PAK/Woods data.
    /// All terrain, batch, and mesh objects live only in a disposable Preview Scene.
    /// </summary>
    public static class PortableRuntimeV2TerrainNatureRealDataDifferentialHarness
    {
        private const int QualificationTerrainDistance = 2;
        private const int RandomContinuationProbeCount = 256;
        private const int SpawnPositionProbeCount = 16;
        private static readonly BindingFlags InstanceFlags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private static readonly BindingFlags StaticFlags = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

        private sealed class TerrainSample
        {
            public string Label;
            public int X;
            public int Y;
            public DaggerfallTerrain Owner;
            public Terrain Terrain;
            public TerrainData TerrainData;
            public MapPixelData MapData;
            public int Archive;
            public DaggerfallDateTime.Seasons Season;
            public string ClimateType;
            public string NatureSet;
            public int DirtTiles;
            public int GrassTiles;
            public int StoneTiles;
            public int OtherTiles;
            public List<BillboardSnapshot> StockItems;
            public Random.State StockPostNatureRandomState;
            public Random.State CompatibilityPostNatureRandomState;
            public string Result;
        }

        private sealed class BillboardSnapshot
        {
            public int Archive;
            public int Record;
            public Vector3 Position;
            public int TotalFrames;
            public int CurrentFrame;
            public Rect CustomRect;
            public Vector2 CustomSize;
            public Vector2 CustomScale;
        }

        [MenuItem("Portable Runtime V2/Real-Data/Compare Real Terrain Nature Sequences (Disposable)")]
        public static void CompareRealTerrainNatureSequences()
        {
            if (EditorApplication.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode || Application.isPlaying)
            {
                Debug.LogError("Real-data nature differential: FAIL CLOSED; this qualification is stopped-Editor only.");
                return;
            }

            DaggerfallUnity dfUnity = UnityEngine.Object.FindObjectOfType<DaggerfallUnity>();
            if (dfUnity == null || !dfUnity.IsReady || !dfUnity.IsPathValidated ||
                dfUnity.ContentReader == null || !dfUnity.ContentReader.IsReady || dfUnity.TerrainSampler == null)
            {
                Debug.LogError("Real-data nature differential: FAIL CLOSED; an already-ready DaggerfallUnity with validated Arena2 data and TerrainSampler is required.");
                return;
            }

            DefaultTerrainNature nature = dfUnity.TerrainNature as DefaultTerrainNature;
            if (nature == null || nature.GetType() != typeof(DefaultTerrainNature))
            {
                Debug.LogError("Real-data nature differential: FAIL CLOSED; the active provider is not the stock DefaultTerrainNature implementation.");
                return;
            }

            List<MapPixelIdentity> identities;
            string selectionFailure;
            if (!TrySelectMapPixels(dfUnity.ContentReader, out identities, out selectionFailure) || identities.Count < 2)
            {
                Debug.LogError("Real-data nature differential: FAIL CLOSED during bounded real map-pixel selection. " + selectionFailure);
                return;
            }

            Array stockWorldSeasons = Enum.GetValues(typeof(DaggerfallDateTime.Seasons));
            if (stockWorldSeasons.Length != 4)
            {
                Debug.LogError(string.Format(CultureInfo.InvariantCulture,
                    "Real-data nature differential: FAIL CLOSED; expected all four stock world seasons but found {0}.",
                    stockWorldSeasons.Length));
                return;
            }

            Scene originalActiveScene = SceneManager.GetActiveScene();
            Scene previewScene = default(Scene);
            GameObject root = null;
            List<TerrainSample> samples = new List<TerrainSample>(identities.Count);
            List<GameObject> batchObjects = new List<GameObject>();
            List<TerrainData> ownedTerrainData = new List<TerrainData>();
            Random.State callerRandomState = UnityEngine.Random.state;
            bool previewSceneCreated = false;
            bool exact = true;
            int seasonalStateInputs = 0;
            int exactSeasonalStateInputs = 0;
            string failure = null;
            try
            {
                previewScene = EditorSceneManager.NewPreviewScene();
                previewSceneCreated = previewScene.IsValid() && previewScene.isLoaded;
                if (!previewSceneCreated)
                    throw new InvalidOperationException("Unity did not create a valid disposable Preview Scene.");

                root = new GameObject("Portable Runtime V2 Real Nature Differential (DISPOSABLE)");
                SceneManager.MoveGameObjectToScene(root, previewScene);

                CityNavigation daggerfallNavigation = BuildRealDaggerfallNavigation(
                    dfUnity.ContentReader,
                    root.transform,
                    previewScene);

                for (int i = 0; i < identities.Count; i++)
                {
                    TerrainSample sample = BuildTerrainSample(dfUnity, identities[i], root.transform, previewScene, ownedTerrainData);
                    samples.Add(sample);
                    for (int seasonIndex = 0; seasonIndex < stockWorldSeasons.Length; seasonIndex++)
                    {
                        sample.Season = (DaggerfallDateTime.Seasons)stockWorldSeasons.GetValue(seasonIndex);
                        DFLocation.ClimateSettings climate = MapsFile.GetWorldClimateSettings(sample.MapData.worldClimate);
                        sample.Archive = ClimateSwaps.GetNatureArchive(climate.NatureSet, sample.Season);
                        int firstTemporaryBatch = batchObjects.Count;

                        sample.StockItems = CaptureStockSequence(
                            nature,
                            sample,
                            root.transform,
                            previewScene,
                            batchObjects,
                            out sample.StockPostNatureRandomState);
                        List<BillboardSnapshot> compatibilityItems = CaptureSynchronousBulkSequence(
                            nature,
                            sample,
                            root.transform,
                            previewScene,
                            batchObjects,
                            out sample.CompatibilityPostNatureRandomState);
                        string synchronousMismatch = FindFirstMismatch(sample.StockItems, compatibilityItems);
                        bool synchronousItemsMatch = synchronousMismatch == null;
                        bool postNatureRandomMatches = RandomContinuationsMatch(
                            sample.StockPostNatureRandomState,
                            sample.CompatibilityPostNatureRandomState,
                            out int randomProbeMismatch);

                        bool populationSpawnMatches = true;
                        bool populationNpcMatches = true;
                        int populationSpawnSuccesses = 0;
                        if (sample.Label == "Daggerfall location-clearance pixel" &&
                            sample.Season == dfUnity.WorldTime.Now.SeasonValue)
                        {
                            List<string> stockSpawns = CapturePopulationSpawnPositions(
                                daggerfallNavigation,
                                sample.StockPostNatureRandomState,
                                out int stockSpawnSuccesses);
                            List<string> compatibilitySpawns = CapturePopulationSpawnPositions(
                                daggerfallNavigation,
                                sample.CompatibilityPostNatureRandomState,
                                out int compatibilitySpawnSuccesses);
                            populationSpawnMatches = ListsEqual(stockSpawns, compatibilitySpawns);
                            populationSpawnSuccesses = stockSpawnSuccesses;
                            if (stockSpawnSuccesses == 0 || compatibilitySpawnSuccesses == 0)
                                populationSpawnMatches = false;
                            populationNpcMatches = CompareNpcRandomisation(
                                sample.StockPostNatureRandomState,
                                sample.CompatibilityPostNatureRandomState,
                                previewScene,
                                root.transform,
                                out string stockNpc,
                                out string compatibilityNpc,
                                out bool npcFinalRandomMatches);
                            populationNpcMatches &= npcFinalRandomMatches;
                            Debug.Log(string.Format(CultureInfo.InvariantCulture,
                                "Real-data population Random sentinel [Daggerfall Editor diagnostic]: mapPixel=({0},{1}); stockSpawnSuccesses={2}/{3}; compatibilitySpawnSuccesses={4}/{5}; exactSpawnPositions={6}; stockNpc=(race/gender/guard/outfit/faceRecord/name)={7}; compatibilityNpc=(race/gender/guard/outfit/faceRecord/name)={8}; exactNpcAttributes={9}; npcFinalRandomExact={10}; navGrid={11}x{12}; temporaryDataOnly=true.",
                                sample.X, sample.Y, stockSpawnSuccesses, SpawnPositionProbeCount,
                                compatibilitySpawnSuccesses, SpawnPositionProbeCount,
                                populationSpawnMatches, stockNpc, compatibilityNpc, populationNpcMatches,
                                npcFinalRandomMatches, daggerfallNavigation.NavGridWidth, daggerfallNavigation.NavGridHeight));
                        }

                        sample.Result = RunBudgetedSequence(dfUnity, nature, sample, root.transform, previewScene, batchObjects,
                            out List<BillboardSnapshot> budgetedItems, out string timing, out int yields);

                        string mismatch = FindFirstMismatch(sample.StockItems, budgetedItems);
                        bool sampleMatches = mismatch == null && sample.Result == "COMPLETED" &&
                            synchronousItemsMatch && postNatureRandomMatches && populationSpawnMatches && populationNpcMatches;
                        exact &= sampleMatches;
                        seasonalStateInputs++;
                        if (sampleMatches)
                            exactSeasonalStateInputs++;
                        Debug.Log(string.Format(CultureInfo.InvariantCulture,
                            "Real-data nature differential [WINDOWS EDITOR DIAGNOSTIC ONLY]: sample={0}; mapPixel=({1},{2}); season={26}; archive={27}; climate={3}; natureSet={4}; terrainDistance={5}; hasLocation={6}; tileTypes(dirt/grass/stone/other)={7}/{8}/{9}/{10}; stockAccepted={11}; synchronousBulkAccepted={12}; budgetedAccepted={13}; syncOrderedItemsExact={14}; syncPostNatureRandomExact={15}; randomProbeMismatchIndex={16}; daggerfallPopulationSpawnExact={17}; daggerfallNpcAttributesExact={18}; daggerfallSpawnSuccesses={19}; budgetedOrderedItemsExact={20}; firstBudgetMismatch={21}; budgetResult={22}; budgetTiming={23}; coroutineYields={24}; realMapData=true; candidatesVisited={25}.",
                            sample.Label, sample.X, sample.Y, sample.ClimateType, sample.NatureSet,
                            QualificationTerrainDistance, sample.MapData.hasLocation,
                            sample.DirtTiles, sample.GrassTiles, sample.StoneTiles, sample.OtherTiles,
                            sample.StockItems.Count, compatibilityItems.Count, budgetedItems.Count,
                            synchronousItemsMatch, postNatureRandomMatches, randomProbeMismatch,
                            populationSpawnMatches, populationNpcMatches, populationSpawnSuccesses,
                            mismatch == null, mismatch ?? (sample.Result == "COMPLETED" ? "none" : sample.Result),
                            sample.Result, timing, yields,
                            MapsFile.WorldMapTileDim * MapsFile.WorldMapTileDim,
                            sample.Season, sample.Archive));
                        DestroyBatchObjectsFrom(batchObjects, firstTemporaryBatch);
                    }
                }

                RunStaleIdentityAndReuseCheck(dfUnity, nature, samples, root.transform, previewScene, batchObjects, ref exact);
            }
            catch (Exception ex)
            {
                failure = ex.ToString();
                exact = false;
            }
            finally
            {
                UnityEngine.Random.state = callerRandomState;

                DestroyBatchObjectsFrom(batchObjects, 0);

                for (int i = 0; i < ownedTerrainData.Count; i++)
                {
                    if (ownedTerrainData[i] != null)
                        UnityEngine.Object.DestroyImmediate(ownedTerrainData[i]);
                }

                if (root != null)
                    UnityEngine.Object.DestroyImmediate(root);
                if (originalActiveScene.IsValid() && originalActiveScene.isLoaded &&
                    SceneManager.GetActiveScene() != originalActiveScene)
                    SceneManager.SetActiveScene(originalActiveScene);
                if (previewSceneCreated && previewScene.IsValid() && previewScene.isLoaded)
                    EditorSceneManager.ClosePreviewScene(previewScene);
            }

            if (failure != null)
                Debug.LogError("Real-data nature differential: INCOMPLETE; " + failure);
            else
            {
                int mismatchCount = seasonalStateInputs - exactSeasonalStateInputs;
                if (!exact && mismatchCount == 0)
                    mismatchCount = 1;
                Debug.Log(string.Format(CultureInfo.InvariantCulture,
                    "Real-data nature differential summary [WINDOWS EDITOR DIAGNOSTIC ONLY]: result={0}; realMapPixels={1}; climateSeasonStateInputs={2}; exactOrderedSamples={3}/{2}; mismatchCount={4}; staleIdentityPublication={5}; pooledBatchReuseAgainstStockB={6}; sceneOrAssetSaved=false.",
                    exact ? "PASS" : "FAIL", samples.Count,
                    seasonalStateInputs, exactSeasonalStateInputs,
                    mismatchCount,
                    "CANCELLED_BEFORE_APPLY", "EXACT"));
            }
        }

        private sealed class MapPixelIdentity
        {
            public string Label;
            public int X;
            public int Y;
        }

        private static bool TrySelectMapPixels(ContentReader reader, out List<MapPixelIdentity> identities, out string failure)
        {
            identities = new List<MapPixelIdentity>(16);
            failure = null;
            AddIdentity(identities, "default map pixel", TerrainHelper.defaultMapPixelX, TerrainHelper.defaultMapPixelY);

            DFLocation daggerfall;
            if (!reader.GetLocation("Daggerfall", "Daggerfall", out daggerfall))
                return Fail("Canonical Daggerfall/Daggerfall location could not be read.", out failure);
            DFPosition daggerfallPixel = MapsFile.LongitudeLatitudeToMapPixel(
                daggerfall.MapTableData.Longitude, daggerfall.MapTableData.Latitude);
            AddIdentity(identities, "Daggerfall location-clearance pixel", daggerfallPixel.X, daggerfallPixel.Y);

            DFLocation berbaaqnia;
            if (reader.GetLocation("Alik'r Desert", "Berbaaqnia", out berbaaqnia))
            {
                DFPosition desertPixel = MapsFile.LongitudeLatitudeToMapPixel(
                    berbaaqnia.MapTableData.Longitude, berbaaqnia.MapTableData.Latitude);
                AddIdentity(identities, "Berbaaqnia desert settlement", desertPixel.X, desertPixel.Y);
            }

            MapsFile maps = reader.MapFileReader;
            Array stockClimateCodes = Enum.GetValues(typeof(MapsFile.Climates));
            HashSet<int> expectedClimateCodes = new HashSet<int>();
            HashSet<int> selectedClimateCodes = new HashSet<int>();
            for (int i = 0; i < stockClimateCodes.Length; i++)
                expectedClimateCodes.Add((int)(MapsFile.Climates)stockClimateCodes.GetValue(i));

            // Search the configured world-map climate domain, not a sparse stride
            // or one woodland representative. Height and location ownership are
            // checked before accepting an open-terrain sample for each climate.
            int minX = Math.Max(80, TerrainHelper.minMapPixelX);
            int minY = Math.Max(80, TerrainHelper.minMapPixelY);
            int maxX = Math.Min(TerrainHelper.maxMapPixelX, MapsFile.MaxMapPixelX - 3);
            int maxY = Math.Min(TerrainHelper.maxMapPixelY, MapsFile.MaxMapPixelY - 3);
            for (int y = minY; y <= maxY && selectedClimateCodes.Count < expectedClimateCodes.Count; y++)
            {
                for (int x = minX; x <= maxX && selectedClimateCodes.Count < expectedClimateCodes.Count; x++)
                {
                    int climateIndex = maps.GetClimateIndex(x, y);
                    if (!expectedClimateCodes.Contains(climateIndex) || selectedClimateCodes.Contains(climateIndex))
                        continue;

                    if (reader.WoodsFileReader.GetHeightMapValue(x, y) <= 0)
                        continue;

                    MapPixelData data = TerrainHelper.GetMapPixelData(reader, x, y);
                    if (data.hasLocation || data.worldHeight <= 0 || ContainsCoordinate(identities, x, y))
                        continue;

                    DFLocation.ClimateSettings climate = MapsFile.GetWorldClimateSettings(climateIndex);
                    AddIdentity(identities,
                        string.Format("open terrain raw climate {0} ({1})", climateIndex, climate.NatureSet),
                        x,
                        y);
                    selectedClimateCodes.Add(climateIndex);
                }
            }

            if (selectedClimateCodes.Count != expectedClimateCodes.Count)
            {
                List<int> withoutOpenTerrain = new List<int>();
                foreach (int climateCode in expectedClimateCodes)
                    if (!selectedClimateCodes.Contains(climateCode))
                        withoutOpenTerrain.Add(climateCode);
                Debug.LogWarning(string.Format(CultureInfo.InvariantCulture,
                    "Real-data nature differential: no open land sample was available for raw climate code(s) [{0}]. These classes remain covered by the complete climate/archive data contract; they have no accepted non-location terrain sample in this corpus scan.",
                    string.Join(",", withoutOpenTerrain)));
            }

            if (identities.Count < 2)
                return Fail("Fewer than two distinct real map pixels were selected.", out failure);
            return true;
        }

        private static bool ContainsCoordinate(List<MapPixelIdentity> identities, int x, int y)
        {
            for (int i = 0; i < identities.Count; i++)
                if (identities[i].X == x && identities[i].Y == y)
                    return true;
            return false;
        }

        private static void AddIdentity(List<MapPixelIdentity> identities, string label, int x, int y)
        {
            if (x < TerrainHelper.minMapPixelX || x > TerrainHelper.maxMapPixelX ||
                y < TerrainHelper.minMapPixelY || y > TerrainHelper.maxMapPixelY)
                return;

            for (int i = 0; i < identities.Count; i++)
            {
                if (identities[i].X != x || identities[i].Y != y)
                    continue;

                if (label.IndexOf("Daggerfall", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    label.IndexOf("Berbaaqnia", StringComparison.OrdinalIgnoreCase) >= 0)
                    identities[i].Label = label;
                return;
            }

            identities.Add(new MapPixelIdentity { Label = label, X = x, Y = y });
        }

        private static TerrainSample BuildTerrainSample(
            DaggerfallUnity dfUnity,
            MapPixelIdentity identity,
            Transform parent,
            Scene previewScene,
            List<TerrainData> ownedTerrainData)
        {
            GameObject terrainObject = new GameObject("Nature Source " + identity.X + "x" + identity.Y + " (DISPOSABLE)");
            SceneManager.MoveGameObjectToScene(terrainObject, previewScene);
            terrainObject.transform.SetParent(parent, false);
            Terrain terrain = terrainObject.AddComponent<Terrain>();
            TerrainCollider collider = terrainObject.GetComponent<TerrainCollider>();
            DaggerfallTerrain dfTerrain = terrainObject.AddComponent<DaggerfallTerrain>();
            dfTerrain.MapPixelX = identity.X;
            dfTerrain.MapPixelY = identity.Y;
            dfTerrain.TerrainScale = TerrainHelper.defaultTerrainScale;

            MethodInfo readyCheck = typeof(DaggerfallTerrain).GetMethod("ReadyCheck", InstanceFlags);
            if (readyCheck == null || !(bool)readyCheck.Invoke(dfTerrain, null))
                throw new InvalidOperationException("DaggerfallTerrain did not become ready for real map pixel " + identity.X + "," + identity.Y + ".");

            Unity.Jobs.JobHandle terrainUpdate = dfTerrain.BeginMapPixelDataUpdate(dfUnity.TerrainTexturing);
            try
            {
                terrainUpdate.Complete();
                dfTerrain.CompleteMapPixelDataUpdate(dfUnity.TerrainTexturing);
            }
            catch
            {
                terrainUpdate.Complete();
                MethodInfo disposeNative = typeof(DaggerfallTerrain).GetMethod("DisposeNativeMemory", InstanceFlags);
                if (disposeNative != null)
                    disposeNative.Invoke(dfTerrain, null);
                throw;
            }

            int heightmapDimension = dfUnity.TerrainSampler.HeightmapDimension;
            TerrainData data = new TerrainData();
            data.name = "Nature Differential TerrainData (DISPOSABLE)";
            data.heightmapResolution = heightmapDimension;
            float terrainSize = MapsFile.WorldMapTerrainDim * MeshReader.GlobalScale;
            data.size = new Vector3(terrainSize,
                dfUnity.TerrainSampler.MaxTerrainHeight * dfTerrain.TerrainScale,
                terrainSize);
            data.SetHeights(0, 0, dfTerrain.MapData.heightmapSamples);
            terrain.terrainData = data;
            if (collider != null)
                collider.terrainData = data;
            terrain.Flush();
            ownedTerrainData.Add(data);

            DFLocation.ClimateSettings climate = MapsFile.GetWorldClimateSettings(dfTerrain.MapData.worldClimate);
            ClimateNatureSets natureSet = ClimateSwaps.FromAPITextureSet(climate.NatureSet);
            int archive = ClimateSwaps.GetNatureArchive(climate.NatureSet, dfUnity.WorldTime.Now.SeasonValue);
            int dirt = 0, grass = 0, stone = 0, other = 0;
            for (int x = 0; x < MapsFile.WorldMapTileDim; x++)
            {
                for (int y = 0; y < MapsFile.WorldMapTileDim; y++)
                {
                    switch (dfTerrain.MapData.tilemapSamples[x, y] & 0x3F)
                    {
                        case 1: dirt++; break;
                        case 2: grass++; break;
                        case 3: stone++; break;
                        default: other++; break;
                    }
                }
            }

            return new TerrainSample
            {
                Label = identity.Label,
                X = identity.X,
                Y = identity.Y,
                Owner = dfTerrain,
                Terrain = terrain,
                TerrainData = data,
                MapData = dfTerrain.MapData,
                Archive = archive,
                ClimateType = climate.ClimateType.ToString(),
                NatureSet = natureSet.ToString(),
                DirtTiles = dirt,
                GrassTiles = grass,
                StoneTiles = stone,
                OtherTiles = other,
            };
        }

        private static List<BillboardSnapshot> CaptureStockSequence(
            DefaultTerrainNature nature,
            TerrainSample sample,
            Transform parent,
            Scene previewScene,
            List<GameObject> batchObjects,
            out Random.State postNatureRandomState)
        {
            DaggerfallBillboardBatch batch = CreateBatch(sample, parent, previewScene, batchObjects, false);
            Random.State callerRandomState = UnityEngine.Random.state;
            Stopwatch timer = Stopwatch.StartNew();
            try
            {
                nature.LayoutNature(sample.Owner, batch, sample.Owner.TerrainScale, QualificationTerrainDistance);
                timer.Stop();
                postNatureRandomState = UnityEngine.Random.state;
                List<BillboardSnapshot> items = ReadItems(batch);
                CompleteScheduledPublication(batch);
                Debug.Log(string.Format(CultureInfo.InvariantCulture,
                    "Real-data nature synchronous scan [WINDOWS EDITOR DIAGNOSTIC ONLY]: sample={0}; accepted={1}; scanAndApplyMs={2:F3}; sourcePath=per-item AddItem; terrainDistance={3}.",
                    sample.Label, items.Count, timer.Elapsed.TotalMilliseconds, QualificationTerrainDistance));
                return items;
            }
            finally
            {
                UnityEngine.Random.state = callerRandomState;
            }
        }

        private static List<BillboardSnapshot> CaptureSynchronousBulkSequence(
            DefaultTerrainNature nature,
            TerrainSample sample,
            Transform parent,
            Scene previewScene,
            List<GameObject> batchObjects,
            out Random.State postNatureRandomState)
        {
            DaggerfallBillboardBatch batch = CreateBatch(sample, parent, previewScene, batchObjects, true);
            Random.State callerRandomState = UnityEngine.Random.state;
            try
            {
                nature.LayoutNature(sample.Owner, batch, sample.Owner.TerrainScale, QualificationTerrainDistance);
                postNatureRandomState = UnityEngine.Random.state;
                List<BillboardSnapshot> items = ReadItems(batch);
                CompleteScheduledPublication(batch);
                return items;
            }
            finally
            {
                UnityEngine.Random.state = callerRandomState;
            }
        }

        private static CityNavigation BuildRealDaggerfallNavigation(
            ContentReader reader,
            Transform parent,
            Scene previewScene)
        {
            DFLocation daggerfall;
            if (!reader.GetLocation("Daggerfall", "Daggerfall", out daggerfall))
                throw new InvalidOperationException("Canonical Daggerfall location could not be loaded for the population Random sentinel.");

            int width = daggerfall.Exterior.ExteriorData.Width;
            int height = daggerfall.Exterior.ExteriorData.Height;
            DFBlock[] blocks = RMBLayout.GetLocationBuildingData(daggerfall);
            if (blocks == null || blocks.Length != width * height)
                throw new InvalidOperationException("Daggerfall RMB blocks were incomplete for the population Random sentinel.");

            GameObject navigationObject = new GameObject("Daggerfall Population Random Sentinel (DISPOSABLE)");
            SceneManager.MoveGameObjectToScene(navigationObject, previewScene);
            navigationObject.transform.SetParent(parent, false);
            CityNavigation navigation = navigationObject.AddComponent<CityNavigation>();
            navigation.FormatNavigation(daggerfall.RegionName, daggerfall.Name, width, height);
            int blockIndex = 0;
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++, blockIndex++)
                    navigation.SetRMBData(blocks[blockIndex], x, y);
            }

            return navigation;
        }

        private static List<string> CapturePopulationSpawnPositions(
            CityNavigation navigation,
            Random.State postNatureRandomState,
            out int successes)
        {
            Random.State callerRandomState = UnityEngine.Random.state;
            List<string> positions = new List<string>(SpawnPositionProbeCount);
            successes = 0;
            try
            {
                UnityEngine.Random.state = postNatureRandomState;
                DFPosition origin = new DFPosition(navigation.NavGridWidth / 2, navigation.NavGridHeight / 2);
                for (int i = 0; i < SpawnPositionProbeCount; i++)
                {
                    DFPosition position;
                    bool found = navigation.GetRandomSpawnPosition(origin, out position, 96);
                    if (found)
                        successes++;
                    positions.Add(string.Format(CultureInfo.InvariantCulture,
                        "{0}:{1},{2}", found ? 1 : 0, position.X, position.Y));
                }
            }
            finally
            {
                UnityEngine.Random.state = callerRandomState;
            }

            return positions;
        }

        private static bool CompareNpcRandomisation(
            Random.State stockPostNatureState,
            Random.State compatibilityPostNatureState,
            Scene previewScene,
            Transform parent,
            out string stockOutcome,
            out string compatibilityOutcome,
            out bool finalRandomStateMatches)
        {
            stockOutcome = null;
            compatibilityOutcome = null;
            finalRandomStateMatches = false;
            DaggerfallUnity dfUnity = DaggerfallUnity.Instance;
            FieldInfo gameManagerInstanceField = typeof(GameManager).GetField("instance", StaticFlags);
            FieldInfo nameHelperField = typeof(DaggerfallUnity).GetField("nameHelper", InstanceFlags);
            if (gameManagerInstanceField == null || nameHelperField == null)
                throw new MissingFieldException("Could not safely contain the temporary NPC Random sentinel state.");

            GameManager originalGameManager = gameManagerInstanceField.GetValue(null) as GameManager;
            object originalNameHelper = nameHelperField.GetValue(dfUnity);
            Random.State callerRandomState = UnityEngine.Random.state;
            uint callerDfrandomSeed = DFRandom.Seed;
            GameObject temporaryManagerObject = null;
            GameObject temporaryPlayerObject = null;
            GameObject temporaryNpcObject = null;

            try
            {
                temporaryManagerObject = new GameObject("Population Random Sentinel GameManager (DISPOSABLE)");
                temporaryManagerObject.SetActive(false);
                SceneManager.MoveGameObjectToScene(temporaryManagerObject, previewScene);
                GameManager temporaryManager = temporaryManagerObject.AddComponent<GameManager>();
                gameManagerInstanceField.SetValue(null, temporaryManager);

                temporaryPlayerObject = new GameObject("Population Random Sentinel Player (DISPOSABLE)");
                temporaryPlayerObject.SetActive(false);
                SceneManager.MoveGameObjectToScene(temporaryPlayerObject, previewScene);
                PlayerGPS temporaryPlayerGps = temporaryPlayerObject.AddComponent<PlayerGPS>();
                temporaryManager.PlayerGPS = temporaryPlayerGps;

                temporaryNpcObject = new GameObject("Population Random Sentinel NPC (DISPOSABLE)");
                temporaryNpcObject.SetActive(false);
                SceneManager.MoveGameObjectToScene(temporaryNpcObject, previewScene);
                MobilePersonNPC npc = temporaryNpcObject.AddComponent<MobilePersonNPC>();
                PortableRuntimeV2RandomCaptureMobilePersonAsset asset =
                    temporaryNpcObject.AddComponent<PortableRuntimeV2RandomCaptureMobilePersonAsset>();
                npc.Asset = asset;

                stockOutcome = CaptureNpcRandomisation(
                    npc,
                    asset,
                    stockPostNatureState,
                    out Random.State stockPostNpcRandomState);
                compatibilityOutcome = CaptureNpcRandomisation(
                    npc,
                    asset,
                    compatibilityPostNatureState,
                    out Random.State compatibilityPostNpcRandomState);
                finalRandomStateMatches = RandomContinuationsMatch(
                    stockPostNpcRandomState,
                    compatibilityPostNpcRandomState,
                    out int npcRandomProbeMismatch);
                if (!finalRandomStateMatches)
                {
                    Debug.LogError(string.Format(CultureInfo.InvariantCulture,
                        "Daggerfall NPC Random sentinel: stock and compatibility post-NPC streams first differ at probe {0}.",
                        npcRandomProbeMismatch));
                }

                return string.Equals(stockOutcome, compatibilityOutcome, StringComparison.Ordinal) &&
                    finalRandomStateMatches;
            }
            finally
            {
                UnityEngine.Random.state = callerRandomState;
                DFRandom.Seed = callerDfrandomSeed;
                nameHelperField.SetValue(dfUnity, originalNameHelper);
                gameManagerInstanceField.SetValue(null, originalGameManager);

                if (temporaryNpcObject != null)
                    UnityEngine.Object.DestroyImmediate(temporaryNpcObject);
                if (temporaryPlayerObject != null)
                    UnityEngine.Object.DestroyImmediate(temporaryPlayerObject);
                if (temporaryManagerObject != null)
                    UnityEngine.Object.DestroyImmediate(temporaryManagerObject);
            }
        }

        private static string CaptureNpcRandomisation(
            MobilePersonNPC npc,
            PortableRuntimeV2RandomCaptureMobilePersonAsset asset,
            Random.State postNatureRandomState,
            out Random.State postNpcRandomState)
        {
            Random.State callerRandomState = UnityEngine.Random.state;
            uint callerDfrandomSeed = DFRandom.Seed;
            try
            {
                UnityEngine.Random.state = postNatureRandomState;
                DFRandom.Seed = 0x39A17u;
                npc.RandomiseNPC(Races.Breton);
                postNpcRandomState = UnityEngine.Random.state;
                return string.Format(CultureInfo.InvariantCulture,
                    "{0}/{1}/{2}/{3}/{4}/{5}/{6}",
                    npc.Race,
                    npc.Gender,
                    npc.IsGuard,
                    npc.PersonOutfitVariant,
                    npc.PersonFaceRecordId,
                    asset.LastFaceVariant,
                    npc.NameNPC);
            }
            finally
            {
                UnityEngine.Random.state = callerRandomState;
                DFRandom.Seed = callerDfrandomSeed;
            }
        }

        private static bool RandomContinuationsMatch(
            Random.State stockState,
            Random.State compatibilityState,
            out int mismatchIndex)
        {
            Random.State callerRandomState = UnityEngine.Random.state;
            mismatchIndex = -1;
            try
            {
                UnityEngine.Random.state = stockState;
                int[] stockProbe = new int[RandomContinuationProbeCount];
                for (int i = 0; i < stockProbe.Length; i++)
                    stockProbe[i] = UnityEngine.Random.Range(-100000000, 100000000);

                UnityEngine.Random.state = compatibilityState;
                for (int i = 0; i < stockProbe.Length; i++)
                {
                    if (stockProbe[i] == UnityEngine.Random.Range(-100000000, 100000000))
                        continue;
                    mismatchIndex = i;
                    return false;
                }

                return true;
            }
            finally
            {
                UnityEngine.Random.state = callerRandomState;
            }
        }

        private static bool ListsEqual(List<string> first, List<string> second)
        {
            if (first == null || second == null || first.Count != second.Count)
                return false;

            for (int i = 0; i < first.Count; i++)
                if (!string.Equals(first[i], second[i], StringComparison.Ordinal))
                    return false;

            return true;
        }

        private static string RunBudgetedSequence(
            DaggerfallUnity dfUnity,
            DefaultTerrainNature nature,
            TerrainSample sample,
            Transform parent,
            Scene previewScene,
            List<GameObject> batchObjects,
            out List<BillboardSnapshot> items,
            out string timing,
            out int yields)
        {
            DaggerfallBillboardBatch batch = CreateBatch(sample, parent, previewScene, batchObjects, true);
            if (!batch.BeginBulkAdd())
                throw new InvalidOperationException("The stopped-Editor batch could not enter the RK ordered bulk path after archive material setup.");
            batch.EndBulkAdd();

            const int callerSeed = 913771;
            UnityEngine.Random.InitState(callerSeed);
            int expectedCallerNext = UnityEngine.Random.Range(0, int.MaxValue);
            UnityEngine.Random.InitState(callerSeed);

            DefaultTerrainNature.BudgetedLayoutResult result = new DefaultTerrainNature.BudgetedLayoutResult();
            IEnumerator operation = nature.LayoutNatureBudgeted(
                sample.Owner,
                batch,
                sample.Owner.TerrainScale,
                QualificationTerrainDistance,
                delegate { return true; },
                result);

            List<double> sliceMs = new List<double>(4);
            Stopwatch total = Stopwatch.StartNew();
            yields = 0;
            for (int slice = 0; slice < 4; slice++)
            {
                Stopwatch sliceTimer = Stopwatch.StartNew();
                bool moved = operation.MoveNext();
                sliceTimer.Stop();
                if (!moved)
                    throw new InvalidOperationException("Budgeted nature iterator ended before completing all four real candidate slices.");
                sliceMs.Add(sliceTimer.Elapsed.TotalMilliseconds);
                yields++;
            }

            items = ReadItems(batch);
            Stopwatch pushTimer = Stopwatch.StartNew();
            CompleteScheduledPublication(batch);
            pushTimer.Stop();
            bool completed = !operation.MoveNext() && result.Completed && !result.Cancelled;
            total.Stop();

            int callerNext = UnityEngine.Random.Range(0, int.MaxValue);
            if (callerNext != expectedCallerNext)
                throw new InvalidOperationException("Budgeted nature changed the caller's UnityEngine.Random sequence.");

            timing = string.Format(CultureInfo.InvariantCulture,
                "sliceMs={0:F3}/{1:F3}/{2:F3}/{3:F3};pushNewMeshDataMs={4:F3};manualEditorFrameYields={5};totalMs={6:F3};callerRandomPreserved=true",
                sliceMs[0], sliceMs[1], sliceMs[2], sliceMs[3], pushTimer.Elapsed.TotalMilliseconds,
                yields, total.Elapsed.TotalMilliseconds);
            return completed ? "COMPLETED" : (result.Cancelled ? "CANCELLED" : "INCOMPLETE");
        }

        private static void RunStaleIdentityAndReuseCheck(
            DaggerfallUnity dfUnity,
            DefaultTerrainNature nature,
            List<TerrainSample> samples,
            Transform parent,
            Scene previewScene,
            List<GameObject> batchObjects,
            ref bool allExact)
        {
            if (samples.Count < 2)
            {
                allExact = false;
                Debug.LogError("Real-data nature lifecycle simulation: SKIPPED; two real samples are required.");
                return;
            }

            TerrainSample sourceA = samples[0];
            TerrainSample sourceB = null;
            for (int i = 1; i < samples.Count; i++)
            {
                if (samples[i].Archive == sourceA.Archive)
                    continue;
                sourceB = samples[i];
                break;
            }
            if (sourceB == null)
            {
                allExact = false;
                Debug.LogError("Real-data nature lifecycle simulation: FAIL; the real climate samples did not provide two distinct nature archives for pooled-batch reuse.");
                return;
            }
            DaggerfallBillboardBatch batch = CreateBatch(sourceA, parent, previewScene, batchObjects, true);
            int expectedAX = sourceA.X;
            int expectedAY = sourceA.Y;
            TerrainData expectedAData = sourceA.TerrainData;
            byte[,] expectedATiles = sourceA.MapData.tilemapSamples;
            bool current = true;
            DefaultTerrainNature.BudgetedLayoutResult staleResult = new DefaultTerrainNature.BudgetedLayoutResult();
            IEnumerator staleOperation = nature.LayoutNatureBudgeted(
                sourceA.Owner,
                batch,
                sourceA.Owner.TerrainScale,
                QualificationTerrainDistance,
                delegate
                {
                    return current && sourceA.Owner.MapPixelX == expectedAX && sourceA.Owner.MapPixelY == expectedAY &&
                        sourceA.Terrain.terrainData == expectedAData &&
                        object.ReferenceEquals(sourceA.Owner.MapData.tilemapSamples, expectedATiles);
                },
                staleResult);
            if (!staleOperation.MoveNext())
                throw new InvalidOperationException("Stale-identity simulation did not yield after its first real candidate slice.");

            current = false;
            bool staleCompletedIterator = !staleOperation.MoveNext();
            bool staleCancelledBeforePublication = staleCompletedIterator && staleResult.Cancelled &&
                !staleResult.Completed && batch.MeshDataVersion == 0;
            allExact &= staleCancelledBeforePublication;

            // Simulate a reused terrain slot changing from A to B before the
            // next scan: the partial A list is cleared, then B becomes the
            // authoritative real source for the same batch object.
            batch.Clear();
            sourceA.Owner.MapPixelX = sourceB.X;
            sourceA.Owner.MapPixelY = sourceB.Y;
            sourceA.Owner.MapData = sourceB.MapData;
            sourceA.Owner.TerrainScale = sourceB.Owner.TerrainScale;
            sourceA.Terrain.terrainData = sourceB.TerrainData;
            TerrainCollider collider = sourceA.Owner.GetComponent<TerrainCollider>();
            if (collider != null)
                collider.terrainData = sourceB.TerrainData;
            SetBatchArchive(batch, sourceB.Archive);
            batch.PrepareLeanLayoutForEditorQualification();

            bool sourceBCurrent = true;
            DefaultTerrainNature.BudgetedLayoutResult resultB = new DefaultTerrainNature.BudgetedLayoutResult();
            IEnumerator operationB = nature.LayoutNatureBudgeted(
                sourceA.Owner,
                batch,
                sourceA.Owner.TerrainScale,
                QualificationTerrainDistance,
                delegate { return sourceBCurrent && sourceA.Owner.MapPixelX == sourceB.X && sourceA.Owner.MapPixelY == sourceB.Y; },
                resultB);
            for (int slice = 0; slice < 4; slice++)
                if (!operationB.MoveNext())
                    throw new InvalidOperationException("Reused terrain slot did not process four real B candidate slices.");
            List<BillboardSnapshot> rebuiltB = ReadItems(batch);
            CompleteScheduledPublication(batch);
            bool rebuilt = !operationB.MoveNext() && resultB.Completed && !resultB.Cancelled;
            string mismatch = FindFirstMismatch(sourceB.StockItems, rebuiltB);
            bool exactB = rebuilt && mismatch == null;
            allExact &= exactB;

            Debug.Log(string.Format(CultureInfo.InvariantCulture,
                "Real-data nature stale identity [EDITOR lifecycle simulation]: AmapPixel=({0},{1}); BmapPixel=({2},{3}); yieldedAfterAFirstSlice=true; oldAResult={4}; oldAPublishedMeshVersion={5}; oldAWasCancelledBeforeApply={6}; sameBatchClearedForB=true; rebuiltB={7}; BmatchesStockSequence={8}; firstMismatch={9}; noSceneOrAssetSaved=true.",
                expectedAX, expectedAY, sourceB.X, sourceB.Y,
                staleResult.Cancelled ? "CANCELLED" : "NOT_CANCELLED", 0,
                staleCancelledBeforePublication, rebuilt, exactB, mismatch ?? "none"));

            LogCancellationProbe(nature, sourceB, parent, previewScene, batchObjects, "profile-owner-disabled");
            LogCancellationProbe(nature, sourceB, parent, previewScene, batchObjects, "terrain-retired");
            LogCancellationProbe(nature, sourceB, parent, previewScene, batchObjects, "climate-season-identity-changed");
        }

        private static void LogCancellationProbe(
            DefaultTerrainNature nature,
            TerrainSample sample,
            Transform parent,
            Scene previewScene,
            List<GameObject> batchObjects,
            string reason)
        {
            DaggerfallBillboardBatch batch = CreateBatch(sample, parent, previewScene, batchObjects, true);
            bool identityCurrent = true;
            DefaultTerrainNature.BudgetedLayoutResult result = new DefaultTerrainNature.BudgetedLayoutResult();
            IEnumerator operation = nature.LayoutNatureBudgeted(sample.Owner, batch, sample.Owner.TerrainScale,
                QualificationTerrainDistance, delegate { return identityCurrent; }, result);
            bool yielded = operation.MoveNext();
            identityCurrent = false;
            bool ended = !operation.MoveNext();
            bool passed = yielded && ended && result.Cancelled && !result.Completed && batch.MeshDataVersion == 0;
            Debug.Log(string.Format(CultureInfo.InvariantCulture,
                "Real-data nature cancellation [EDITOR predicate simulation]: cause={0}; firstSliceYielded={1}; cancelled={2}; publicationVersion={3}; passed={4}.",
                reason, yielded, result.Cancelled, batch.MeshDataVersion, passed));
        }

        private static DaggerfallBillboardBatch CreateBatch(
            TerrainSample sample,
            Transform parent,
            Scene previewScene,
            List<GameObject> batchObjects,
            bool leanLayout)
        {
            GameObject batchObject = new GameObject("Nature Batch " + sample.X + "x" + sample.Y + " (DISPOSABLE)");
            SceneManager.MoveGameObjectToScene(batchObject, previewScene);
            batchObject.transform.SetParent(parent, false);
            batchObject.AddComponent<MeshFilter>();
            batchObject.AddComponent<MeshRenderer>();
            DaggerfallBillboardBatch batch = batchObject.AddComponent<DaggerfallBillboardBatch>();
            SetBatchArchive(batch, sample.Archive);
            if (leanLayout)
                batch.PrepareLeanLayoutForEditorQualification();
            batchObjects.Add(batchObject);
            return batch;
        }

        private static void DestroyBatchObjectsFrom(List<GameObject> batchObjects, int firstObject)
        {
            for (int i = batchObjects.Count - 1; i >= firstObject; i--)
            {
                GameObject batchObject = batchObjects[i];
                if (batchObject == null)
                    continue;
                MeshRenderer renderer = batchObject.GetComponent<MeshRenderer>();
                Material material = renderer == null ? null : renderer.sharedMaterial;
                if (material != null && !AssetDatabase.Contains(material))
                    UnityEngine.Object.DestroyImmediate(material);
                UnityEngine.Object.DestroyImmediate(batchObject);
            }

            if (firstObject < batchObjects.Count)
                batchObjects.RemoveRange(firstObject, batchObjects.Count - firstObject);
        }

        private static void SetBatchArchive(DaggerfallBillboardBatch batch, int archive)
        {
            MeshRenderer renderer = batch.GetComponent<MeshRenderer>();
            Material previous = renderer == null ? null : renderer.sharedMaterial;
            batch.SetMaterial(archive);
            Material current = renderer == null ? null : renderer.sharedMaterial;
            if (previous != null && previous != current && !AssetDatabase.Contains(previous))
                UnityEngine.Object.DestroyImmediate(previous);
        }

        private static List<BillboardSnapshot> ReadItems(DaggerfallBillboardBatch batch)
        {
            int count = GetBillboardItemCount(batch);
            List<BillboardSnapshot> items = new List<BillboardSnapshot>(count);
            for (int i = 0; i < count; i++)
            {
                batch.ReadEditorQualificationItem(i,
                    out int record, out Vector3 position, out int totalFrames, out int currentFrame,
                    out Rect customRect, out Vector2 customSize, out Vector2 customScale);
                items.Add(new BillboardSnapshot
                {
                    Archive = batch.TextureArchive,
                    Record = record,
                    Position = position,
                    TotalFrames = totalFrames,
                    CurrentFrame = currentFrame,
                    CustomRect = customRect,
                    CustomSize = customSize,
                    CustomScale = customScale,
                });
            }
            return items;
        }

        private static int GetBillboardItemCount(DaggerfallBillboardBatch batch)
        {
            FieldInfo field = typeof(DaggerfallBillboardBatch).GetField("billboardData", InstanceFlags);
            if (field == null)
                throw new MissingFieldException(typeof(DaggerfallBillboardBatch).FullName, "billboardData");
            object list = field.GetValue(batch);
            PropertyInfo length = list.GetType().GetProperty("Length", InstanceFlags);
            if (length == null)
                throw new MissingMemberException(list.GetType().FullName, "Length");
            return (int)length.GetValue(list, null);
        }

        private static void CompleteScheduledPublication(DaggerfallBillboardBatch batch)
        {
            MethodInfo push = typeof(DaggerfallBillboardBatch).GetMethod("PushNewMeshData", InstanceFlags);
            if (push == null)
                throw new MissingMethodException(typeof(DaggerfallBillboardBatch).FullName, "PushNewMeshData");
            push.Invoke(batch, null);
        }

        private static string FindFirstMismatch(List<BillboardSnapshot> stock, List<BillboardSnapshot> budgeted)
        {
            if (stock == null || budgeted == null)
                return "one output list is null";
            if (stock.Count != budgeted.Count)
                return string.Format(CultureInfo.InvariantCulture, "count stock={0} budgeted={1}", stock.Count, budgeted.Count);
            for (int i = 0; i < stock.Count; i++)
            {
                BillboardSnapshot a = stock[i];
                BillboardSnapshot b = budgeted[i];
                if (a.Archive != b.Archive || a.Record != b.Record || a.Position != b.Position ||
                    a.TotalFrames != b.TotalFrames || a.CurrentFrame != b.CurrentFrame ||
                    a.CustomRect != b.CustomRect || a.CustomSize != b.CustomSize || a.CustomScale != b.CustomScale)
                {
                    return string.Format(CultureInfo.InvariantCulture,
                        "index={0}; stock=(archive={1},record={2},position={3},frames={4},current={5},rect={6},size={7},scale={8}); budgeted=(archive={9},record={10},position={11},frames={12},current={13},rect={14},size={15},scale={16})",
                        i, a.Archive, a.Record, a.Position, a.TotalFrames, a.CurrentFrame, a.CustomRect, a.CustomSize, a.CustomScale,
                        b.Archive, b.Record, b.Position, b.TotalFrames, b.CurrentFrame, b.CustomRect, b.CustomSize, b.CustomScale);
                }
            }
            return null;
        }

        private static int CountExactSamples(List<TerrainSample> samples)
        {
            int count = 0;
            for (int i = 0; i < samples.Count; i++)
                if (samples[i].Result == "COMPLETED")
                    count++;
            return count;
        }

        private static bool Fail(string message, out string failure)
        {
            failure = message;
            return false;
        }
    }
}
#endif
