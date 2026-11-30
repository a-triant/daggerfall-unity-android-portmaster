// Project:         Daggerfall Unity
// Copyright:       Copyright (C) 2009-2023 Daggerfall Workshop
// Web Site:        http://www.dfworkshop.net
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
// Source Code:     https://github.com/Interkarma/daggerfall-unity
// Original Author: Gavin Clayton (interkarma@dfworkshop.net)
// Contributors:    Hazelnut
// 
// Notes:
//

using System;
using System.Collections;
using UnityEngine;
using Random = UnityEngine.Random;
using DaggerfallWorkshop.Game;
using DaggerfallConnect.Arena2;
using DaggerfallConnect;
using DaggerfallWorkshop.Utility.AssetInjection;
#if UNITY_EDITOR || DEVELOPMENT_BUILD || PORTABLE_RUNTIME_V2_FRAMEWORK_DIAGNOSTICS || PORTABLE_RUNTIME_V2_SOURCE_TIMINGS
using DaggerfallWorkshop.PortableRuntimeV2;
#endif

namespace DaggerfallWorkshop
{
    /// <summary>
    /// Terrain nature layout interface.
    /// </summary>
    public interface ITerrainNature
    {
        /// <summary>
        /// This should return true if any nature flat is replaced by a 3d model.
        /// 
        /// It's used by DFU streaming world to trigger nature layout for map pixels moving between distance 1 and 2 when
        /// 3d models are used. Distance 1 use models, but map pixels at distance 2+ still use billboards for performance.
        /// </summary>
        bool NatureMeshUsed { get; }

        /// <summary>
        /// Layout nature flats for a map pixel.
        /// </summary>
        /// <param name="dfTerrain">The terrain object for the map pixel</param>
        /// <param name="dfBillboardBatch">Daggerfall billboard batcher object to add flats to</param>
        /// <param name="terrainScale">Terrain scale being used by streaming world</param>
        /// <param name="terrainDist">Distance of this map pixel from the one the player is currently in</param>
        void LayoutNature(DaggerfallTerrain dfTerrain, DaggerfallBillboardBatch dfBillboardBatch, float terrainScale, int terrainDist);
    }

    /// <summary>
    /// Drops nature flats based on random chance scaled by simple rules.
    /// </summary>
    public class DefaultTerrainNature : ITerrainNature
    {
        protected const float maxSteepness = 50f;             // 50
        protected const float slopeSinkRatio = 70f;           // Sink flats slightly into ground as slope increases to prevent floaty trees.
        protected const float baseChanceOnDirt = 0.2f;        // 0.2
        protected const float baseChanceOnGrass = 0.9f;       // 0.4
        protected const float baseChanceOnStone = 0.05f;      // 0.05
        protected const int natureClearance = 4;
        internal const int NatureCandidateCellsPerSlice = 4096;

        /// <summary>
        /// Result shared with StreamingWorld so a stale visual rebuild does not
        /// clear the slot's updateNature flag for its replacement owner.
        /// </summary>
        public sealed class BudgetedLayoutResult
        {
            public bool Completed;
            public bool Cancelled;
        }

        private sealed class NatureLayoutState
        {
            public DefaultTerrainNature owner;
            public DaggerfallTerrain dfTerrain;
            public DaggerfallBillboardBatch billboardBatch;
            public Terrain terrain;
            public TerrainData terrainData;
            public Rect locationRect;
            public float chanceOnDirt;
            public float chanceOnGrass;
            public float chanceOnStone;
            public int terrainDist;
            public int tileDimension;
            public int heightmapDimension;
            public float scale;
            public float maxTerrainHeight;
            public float beachLine;
            public int nextCandidateIndex;
            public int candidateCount;
            public Random.State natureRandomState;
            public bool preserveCallerRandomState;
            public bool enableBulkBillboardSubmission;
            public bool useBulkBillboardSubmission;
        }

        public bool NatureMeshUsed { get; protected set; }

        public virtual void LayoutNature(DaggerfallTerrain dfTerrain, DaggerfallBillboardBatch dfBillboardBatch, float terrainScale, int terrainDist)
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            PortableRuntimeV2TerrainTransitionDiagnostic.BeginStage(
                PortableRuntimeV2TerrainTransitionDiagnostic.TimingStage.TerrainNatureLayoutNature);
#endif
            NatureLayoutState state;
            if (TryCreateLayoutState(
                dfTerrain,
                dfBillboardBatch,
                terrainScale,
                terrainDist,
                false,
                PortableRuntimeV2RK3326Profile.IsNatureExperimentActive,
                out state))
            {
                ProcessLayoutSlice(state, state.candidateCount);
                dfBillboardBatch.Apply();
            }
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            PortableRuntimeV2TerrainTransitionDiagnostic.EndStage(
                PortableRuntimeV2TerrainTransitionDiagnostic.TimingStage.TerrainNatureLayoutNature);
#endif
        }

        /// <summary>
        /// Runs the nature experiment scan in bounded slices. The candidate
        /// processor and random call order are shared with LayoutNature() so
        /// the completed result remains the stock result. StreamingWorld only
        /// selects this route after explicit development opt-in. The caller
        /// predicate is checked before each slice and delayed publication.
        /// </summary>
        public IEnumerator LayoutNatureBudgeted(
            DaggerfallTerrain dfTerrain,
            DaggerfallBillboardBatch dfBillboardBatch,
            float terrainScale,
            int terrainDist,
            Func<bool> isCurrent,
            BudgetedLayoutResult result)
        {
            if (!PortableRuntimeV2RK3326Profile.IsNatureExperimentActive)
            {
                if (result != null)
                    result.Cancelled = true;
                yield break;
            }

            NatureLayoutState state;
            if (result == null || !TryCreateLayoutState(
                dfTerrain,
                dfBillboardBatch,
                terrainScale,
                terrainDist,
                true,
                true,
                out state))
            {
                if (result != null)
                    result.Cancelled = true;
                yield break;
            }

            while (state.nextCandidateIndex < state.candidateCount)
            {
                if (isCurrent != null && !isCurrent())
                {
                    result.Cancelled = true;
                    yield break;
                }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
                PortableRuntimeV2TerrainTransitionDiagnostic.BeginStage(
                    PortableRuntimeV2TerrainTransitionDiagnostic.TimingStage.TerrainNatureLayoutNature);
#endif
                ProcessLayoutSlice(state, NatureCandidateCellsPerSlice);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                PortableRuntimeV2TerrainTransitionDiagnostic.EndStage(
                    PortableRuntimeV2TerrainTransitionDiagnostic.TimingStage.TerrainNatureLayoutNature);
#endif

                if (state.nextCandidateIndex < state.candidateCount)
                    yield return null;
            }

            if (isCurrent != null && !isCurrent())
            {
                result.Cancelled = true;
                yield break;
            }

            // Match the stock synchronous scan's shared Random continuation
            // before Apply() can yield while publishing the generated mesh.
            if (state.preserveCallerRandomState)
                Random.state = state.natureRandomState;

            int previousMeshDataVersion = dfBillboardBatch.MeshDataVersion;
            dfBillboardBatch.Apply(isCurrent);

            while (dfBillboardBatch.MeshDataVersion == previousMeshDataVersion)
            {
                if (isCurrent != null && !isCurrent())
                {
                    dfBillboardBatch.CancelPendingMeshPublication();
                    result.Cancelled = true;
                    yield break;
                }

                yield return null;
            }

            if (isCurrent != null && !isCurrent())
            {
                result.Cancelled = true;
                yield break;
            }

            result.Completed = true;
        }

        private bool TryCreateLayoutState(
            DaggerfallTerrain dfTerrain,
            DaggerfallBillboardBatch dfBillboardBatch,
            float terrainScale,
            int terrainDist,
            bool preserveCallerRandomState,
            bool enableBulkBillboardSubmission,
            out NatureLayoutState state)
        {
            state = null;

            if (dfTerrain == null || dfBillboardBatch == null)
                return false;

            // Location Rect is expanded slightly to give extra clearance around locations.
            Rect rect = dfTerrain.MapData.locationRect;
            if (rect.x > 0 && rect.y > 0)
            {
                rect.xMin -= natureClearance;
                rect.xMax += natureClearance;
                rect.yMin -= natureClearance;
                rect.yMax += natureClearance;
            }

            // Chance scaled based on map pixel height. This is the stock rule.
            float elevationScale = (dfTerrain.MapData.worldHeight / 128f);
            elevationScale = Mathf.Clamp(elevationScale, 0.4f, 1.0f);

            // Chance scaled by base climate type. This is the stock rule.
            float climateScale = 1.0f;
            DFLocation.ClimateSettings climate = MapsFile.GetWorldClimateSettings(dfTerrain.MapData.worldClimate);
            switch (climate.ClimateType)
            {
                case DFLocation.ClimateBaseType.Desert:
                    climateScale = 0.25f;
                    break;
            }

            Terrain terrain = dfTerrain.gameObject.GetComponent<Terrain>();
            if (!terrain || !terrain.terrainData)
                return false;

#if UNITY_EDITOR || DEVELOPMENT_BUILD
            PortableRuntimeV2TerrainTransitionDiagnostic.RecordNatureLayout(
                MapsFile.WorldMapTileDim * MapsFile.WorldMapTileDim);
#endif

            // Remove existing visual nature before beginning the replacement scan.
            if (preserveCallerRandomState)
                dfBillboardBatch.CancelPendingMeshPublication();
            dfBillboardBatch.Clear();
            MeshReplacement.ClearNatureGameObjects(terrain);

            Random.State callerRandomState = Random.state;
            Random.InitState(TerrainHelper.MakeTerrainKey(dfTerrain.MapPixelX, dfTerrain.MapPixelY));
            Random.State natureRandomState = Random.state;
            if (preserveCallerRandomState)
                Random.state = callerRandomState;

            int tileDimension = MapsFile.WorldMapTileDim;
            int heightmapDimension = DaggerfallUnity.Instance.TerrainSampler.HeightmapDimension;
            state = new NatureLayoutState
            {
                owner = this,
                dfTerrain = dfTerrain,
                billboardBatch = dfBillboardBatch,
                terrain = terrain,
                terrainData = terrain.terrainData,
                locationRect = rect,
                chanceOnDirt = baseChanceOnDirt * elevationScale * climateScale,
                chanceOnGrass = baseChanceOnGrass * elevationScale * climateScale,
                chanceOnStone = baseChanceOnStone * elevationScale * climateScale,
                terrainDist = terrainDist,
                tileDimension = tileDimension,
                heightmapDimension = heightmapDimension,
                scale = terrain.terrainData.heightmapScale.x * (float)heightmapDimension / (float)tileDimension,
                maxTerrainHeight = DaggerfallUnity.Instance.TerrainSampler.MaxTerrainHeight,
                beachLine = DaggerfallUnity.Instance.TerrainSampler.BeachElevation,
                nextCandidateIndex = 0,
                candidateCount = tileDimension * tileDimension,
                natureRandomState = natureRandomState,
                preserveCallerRandomState = preserveCallerRandomState,
                enableBulkBillboardSubmission = enableBulkBillboardSubmission,
            };

            return true;
        }

        private static void ProcessLayoutSlice(NatureLayoutState state, int sliceBudget)
        {
#if PORTABLE_RUNTIME_V2_SOURCE_TIMINGS
            using (PortableRuntimeV2SourceTimingScope sourceTiming =
                PortableRuntimeV2SourceTimings.BeginScope(
                    PortableRuntimeV2SourceTimingBucket.TerrainLocation))
            {
#endif
            int sliceEnd = GetCandidateSliceEnd(
                state.nextCandidateIndex,
                state.candidateCount,
                sliceBudget);
#if UNITY_EDITOR || DEVELOPMENT_BUILD || PORTABLE_RUNTIME_V2_FRAMEWORK_DIAGNOSTICS
            PortableRuntimeV2FrameWorkDiagnostics.RecordOperation(
                PortableRuntimeV2FrameWorkOperation.TerrainNatureSlices);
            PortableRuntimeV2FrameWorkDiagnostics.RecordOperation(
                PortableRuntimeV2FrameWorkOperation.TerrainNatureCandidateCells,
                sliceEnd - state.nextCandidateIndex);
            PortableRuntimeV2FrameWorkDiagnostics.RecordExpensiveOperation(
                PortableRuntimeV2FrameWorkSubsystem.StreamingWorldTerrain,
                sliceEnd - state.nextCandidateIndex);
#endif

            bool bulkSubmissionStarted = state.enableBulkBillboardSubmission &&
                state.billboardBatch.BeginBulkAdd();
            state.useBulkBillboardSubmission = bulkSubmissionStarted;
            try
            {
                Random.State callerRandomState = state.preserveCallerRandomState ? Random.state : default(Random.State);
                if (state.preserveCallerRandomState)
                    Random.state = state.natureRandomState;

                try
                {
                    for (int candidateIndex = state.nextCandidateIndex; candidateIndex < sliceEnd; candidateIndex++)
                    {
                        ProcessCandidate(state, candidateIndex);
                        state.nextCandidateIndex = candidateIndex + 1;
                    }

                    state.natureRandomState = Random.state;
                }
                finally
                {
                    if (state.preserveCallerRandomState)
                        Random.state = callerRandomState;
                }
            }
            finally
            {
                state.useBulkBillboardSubmission = false;
                if (bulkSubmissionStarted)
                    state.billboardBatch.EndBulkAdd();
            }
#if PORTABLE_RUNTIME_V2_SOURCE_TIMINGS
            }
#endif
        }

        internal static int GetCandidateSliceEnd(int nextCandidateIndex, int candidateCount, int sliceBudget)
        {
            return Mathf.Min(
                candidateCount,
                nextCandidateIndex + Mathf.Max(1, sliceBudget));
        }

        private static void ProcessCandidate(NatureLayoutState state, int candidateIndex)
        {
            int x = candidateIndex % state.tileDimension;
            int y = candidateIndex / state.tileDimension;

            // Reject location clearance before sampling terrain steepness. Both
            // checks are deterministic and neither consumes the nature RNG.
            Vector2 tilePos = new Vector2(x, y);
            if (state.locationRect.x > 0 && state.locationRect.y > 0 && state.locationRect.Contains(tilePos))
                return;

            // Reject based on steepness.
            float steepness = state.terrainData.GetSteepness(
                (float)x / state.tileDimension,
                (float)y / state.tileDimension);
            if (steepness > maxSteepness)
                return;

            // Chance also determined by tile type.
            int tile = state.dfTerrain.MapData.tilemapSamples[x, y] & 0x3F;
            if (tile == 1)
            {
                if (Random.Range(0f, 1f) > state.chanceOnDirt)
                    return;
            }
            else if (tile == 2)
            {
                if (Random.Range(0f, 1f) > state.chanceOnGrass)
                    return;
            }
            else if (tile == 3)
            {
                if (Random.Range(0f, 1f) > state.chanceOnStone)
                    return;
            }
            else
            {
                return;
            }

            int hx = (int)Mathf.Clamp(
                state.heightmapDimension * ((float)x / (float)state.tileDimension),
                0,
                state.heightmapDimension - 1);
            int hy = (int)Mathf.Clamp(
                state.heightmapDimension * ((float)y / (float)state.tileDimension),
                0,
                state.heightmapDimension - 1);
            float height = state.dfTerrain.MapData.heightmapSamples[hy, hx] * state.maxTerrainHeight;

            // Reject if too close to water.
            if (height < state.beachLine)
                return;

            // Sample height and position billboard.
            Vector3 pos = new Vector3(x * state.scale, 0, y * state.scale);
            float height2 = state.terrain.SampleHeight(pos + state.terrain.transform.position);
            pos.y = height2 - (steepness / slopeSinkRatio);

            // Preserve stock random order and replacement behavior.
            int record = Random.Range(1, 32);
            bool replacedWithModel = state.terrainDist <= 1 && MeshReplacement.ImportNatureGameObject(
                state.billboardBatch.TextureArchive,
                record,
                state.terrain,
                x,
                y);
            if (!replacedWithModel)
            {
                // Preserve every stock-accepted nature billboard. RK3326
                // changes its shader, not the population produced by DFU.
                if (!state.useBulkBillboardSubmission ||
                    !state.billboardBatch.AddItemBulk(record, pos))
                {
#pragma warning disable 618 // Keep the stock synchronous path when RK bulk setup is unavailable.
                    state.billboardBatch.AddItem(record, pos);
#pragma warning restore 618
                }
            }
            else if (!state.owner.NatureMeshUsed)
            {
                state.owner.NatureMeshUsed = true;
            }
        }

    }

}
