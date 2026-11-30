#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using DaggerfallWorkshop;

namespace DaggerfallWorkshop.PortableRuntimeV2.Tests
{
    public sealed class PortableRuntimeV2TerrainNatureBudgetContractTests
    {
        [Test]
        public void StockNatureSlicePlanCoversEveryCandidateExactlyOnce()
        {
            const int candidateCount = 128 * 128;
            const int sliceBudget = 4096;
            MethodInfo sliceEndMethod = typeof(DefaultTerrainNature).GetMethod(
                "GetCandidateSliceEnd",
                BindingFlags.Static | BindingFlags.NonPublic);

            Assert.IsNotNull(sliceEndMethod);

            HashSet<int> visited = new HashSet<int>();
            int nextCandidateIndex = 0;
            int sliceCount = 0;
            while (nextCandidateIndex < candidateCount)
            {
                int sliceEnd = (int)sliceEndMethod.Invoke(
                    null,
                    new object[] { nextCandidateIndex, candidateCount, sliceBudget });
                Assert.Greater(sliceEnd, nextCandidateIndex);

                for (int candidateIndex = nextCandidateIndex; candidateIndex < sliceEnd; candidateIndex++)
                    Assert.IsTrue(visited.Add(candidateIndex), "Duplicate candidate index: " + candidateIndex);

                nextCandidateIndex = sliceEnd;
                sliceCount++;
            }

            Assert.AreEqual(4, sliceCount);
            Assert.AreEqual(candidateCount, visited.Count);
            for (int candidateIndex = 0; candidateIndex < candidateCount; candidateIndex++)
                Assert.IsTrue(visited.Contains(candidateIndex), "Missing candidate index: " + candidateIndex);
        }

        [Test]
        public void BudgetedPathSharesStockCandidateAndRandomContinuationContracts()
        {
            string terrainNature = ReadSource("Assets/Scripts/Terrain/TerrainNature.cs");

            StringAssert.Contains("ProcessCandidate(state, candidateIndex);", terrainNature);
            StringAssert.Contains("Random.State callerRandomState = state.preserveCallerRandomState ? Random.state : default(Random.State);", terrainNature);
            StringAssert.Contains("Random.state = state.natureRandomState;", terrainNature);
            StringAssert.Contains("state.natureRandomState = Random.state;", terrainNature);
            StringAssert.Contains("Random.state = callerRandomState;", terrainNature);
            StringAssert.Contains("Random.InitState(TerrainHelper.MakeTerrainKey", terrainNature);
            StringAssert.Contains("dfBillboardBatch.Apply();", terrainNature);
            StringAssert.Contains("dfBillboardBatch.Apply(isCurrent);", terrainNature);
        }

        [Test]
        public void StreamingPathKeepsAuthorityBeforeBudgetedNatureAndBoundsPendingWork()
        {
            string streamingWorld = ReadSource("Assets/Scripts/Terrain/StreamingWorld.cs");
            int routeSelection = streamingWorld.IndexOf(
                "TerrainNatureUpdateRouting.Resolve",
                StringComparison.Ordinal);
            int dataPass = streamingWorld.IndexOf(
                "yield return StartCoroutine(UpdateTerrainDataCoroutine(terrainArray[i]))",
                routeSelection,
                StringComparison.Ordinal);
            int naturePass = streamingWorld.IndexOf(
                "yield return StartCoroutine(UpdateTerrainNatureBudgeted(",
                dataPass,
                StringComparison.Ordinal);

            Assert.GreaterOrEqual(routeSelection, 0);
            Assert.GreaterOrEqual(dataPass, 0);
            Assert.Greater(naturePass, dataPass);
            StringAssert.Contains("yield return StartCoroutine(UpdateTerrainDataCoroutine", streamingWorld);
            StringAssert.Contains("LayoutNatureBudgeted", streamingWorld);
            StringAssert.Contains("bool terrainUpdatePending;", streamingWorld);
            StringAssert.Contains("There is one bounded update coroutine", streamingWorld);
            StringAssert.Contains("expectedGeneration != terrainUpdateGeneration", streamingWorld);
        }

        [Test]
        public void StaleNaturePublicationIsGuardedAndCompletedApplyIsSinglePath()
        {
            string terrainNature = ReadSource("Assets/Scripts/Terrain/TerrainNature.cs");
            string billboardBatch = ReadSource("Assets/Scripts/Internal/DaggerfallBillboardBatch.cs");
            string streamingWorld = ReadSource("Assets/Scripts/Terrain/StreamingWorld.cs");

            StringAssert.Contains("dfBillboardBatch.Apply(isCurrent);", terrainNature);
            StringAssert.Contains("dfBillboardBatch.CancelPendingMeshPublication();", terrainNature);
            StringAssert.Contains("if (result.Completed)", streamingWorld);
            StringAssert.Contains("publicationGuard != null && !publicationGuard()", billboardBatch);
            StringAssert.Contains("meshDataVersion++;", billboardBatch);
            StringAssert.Contains("A null guard preserves the existing behavior for non-terrain", billboardBatch);
        }

        [Test]
        public void RealDataDifferentialHarnessUsesAllMapCellsAndComparesOrderedBillboardFields()
        {
            string harness = ReadSource(
                "Assets/Editor/PortableRuntimeV2/PortableRuntimeV2TerrainNatureRealDataDifferentialHarness.cs");

            StringAssert.Contains("TerrainHelper.GetMapPixelData(reader, x, y)", harness);
            StringAssert.Contains("dfTerrain.BeginMapPixelDataUpdate(dfUnity.TerrainTexturing)", harness);
            StringAssert.Contains("dfTerrain.CompleteMapPixelDataUpdate(dfUnity.TerrainTexturing)", harness);
            StringAssert.Contains("MapsFile.WorldMapTileDim * MapsFile.WorldMapTileDim", harness);
            StringAssert.Contains("FindFirstMismatch(sample.StockItems, budgetedItems)", harness);
            StringAssert.Contains("a.Archive != b.Archive || a.Record != b.Record || a.Position != b.Position", harness);
            StringAssert.Contains("a.TotalFrames != b.TotalFrames || a.CurrentFrame != b.CurrentFrame", harness);
            StringAssert.Contains("a.CustomRect != b.CustomRect || a.CustomSize != b.CustomSize || a.CustomScale != b.CustomScale", harness);
            StringAssert.Contains("CaptureSynchronousBulkSequence", harness);
            StringAssert.Contains("Array stockWorldSeasons = Enum.GetValues(typeof(DaggerfallDateTime.Seasons));", harness);
            StringAssert.Contains("for (int seasonIndex = 0; seasonIndex < stockWorldSeasons.Length; seasonIndex++)", harness);
            StringAssert.Contains("sample.Archive = ClimateSwaps.GetNatureArchive(climate.NatureSet, sample.Season);", harness);
            StringAssert.Contains("climateSeasonStateInputs={2}", harness);
            StringAssert.Contains("sample.Season, sample.Archive", harness);
            StringAssert.Contains("DestroyBatchObjectsFrom(batchObjects, firstTemporaryBatch);", harness);
            StringAssert.Contains("RandomContinuationsMatch", harness);
            StringAssert.Contains("RandomContinuationProbeCount = 256", harness);
            StringAssert.Contains("CapturePopulationSpawnPositions", harness);
            StringAssert.Contains("GetRandomSpawnPosition(origin, out position, 96)", harness);
            StringAssert.Contains("BuildRealDaggerfallNavigation", harness);
            StringAssert.Contains("CaptureNpcRandomisation", harness);
            StringAssert.Contains("npc.RandomiseNPC(Races.Breton)", harness);
            StringAssert.Contains("DFRandom.Seed = callerDfrandomSeed", harness);
            StringAssert.Contains("callerRandomState = UnityEngine.Random.state", harness);
            StringAssert.Contains("RunStaleIdentityAndReuseCheck", harness);
            StringAssert.Contains("oldAWasCancelledBeforeApply", harness);
        }

        private static string ReadSource(string relativePath)
        {
            string projectRoot = Directory.GetParent(UnityEngine.Application.dataPath).FullName;
            return File.ReadAllText(Path.Combine(
                projectRoot,
                relativePath.Replace('/', Path.DirectorySeparatorChar)));
        }
    }
}
#endif
