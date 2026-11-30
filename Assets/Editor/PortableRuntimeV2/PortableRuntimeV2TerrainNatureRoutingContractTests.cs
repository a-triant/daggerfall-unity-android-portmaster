#if UNITY_EDITOR
using System;
using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2.Tests
{
    public sealed class PortableRuntimeV2TerrainNatureRoutingContractTests
    {
        [Test]
        public void PendingActiveLocationRebuildSelectsSynchronousCompatibility()
        {
            StreamingWorld.TerrainDesc[] terrains =
            {
                new StreamingWorld.TerrainDesc { active = true, hasLocation = true, updateLocation = true, updateNature = true },
            };

            Assert.AreEqual(
                TerrainNatureUpdateRouting.Route.SynchronousCompatibility,
                TerrainNatureUpdateRouting.Resolve(
                    false, true, terrains, allowBudgetedNatureExperiment: true));
        }

        [Test]
        public void UnsharedWildernessWithoutPendingLocationKeepsFourSliceBudgeting()
        {
            StreamingWorld.TerrainDesc[] terrains =
            {
                new StreamingWorld.TerrainDesc { active = true, hasLocation = false, updateNature = true },
                new StreamingWorld.TerrainDesc { active = true, hasLocation = false, updateNature = true },
            };

            Assert.AreEqual(
                TerrainNatureUpdateRouting.Route.Budgeted,
                TerrainNatureUpdateRouting.Resolve(
                    false, true, terrains, allowBudgetedNatureExperiment: true));
        }

        [Test]
        public void ActivePopulationRandomConsumerSelectsSynchronousCompatibility()
        {
            StreamingWorld.TerrainDesc[] wilderness =
            {
                new StreamingWorld.TerrainDesc { active = true, hasLocation = false, updateNature = true },
            };

            Assert.AreEqual(
                TerrainNatureUpdateRouting.Route.SynchronousCompatibility,
                TerrainNatureUpdateRouting.Resolve(
                    false, true, wilderness, true, allowBudgetedNatureExperiment: true));
        }

        [Test]
        public void LiveGameplaySharedRandomStreamSelectsSynchronousCompatibility()
        {
            StreamingWorld.TerrainDesc[] wilderness =
            {
                new StreamingWorld.TerrainDesc { active = true, hasLocation = false, updateNature = true },
            };

            Assert.AreEqual(
                TerrainNatureUpdateRouting.Route.SynchronousCompatibility,
                TerrainNatureUpdateRouting.Resolve(
                    false,
                    true,
                    wilderness,
                    hasActiveSharedRandomStreamConsumer: true,
                    allowBudgetedNatureExperiment: true));
        }

        [Test]
        public void LocationPresenceAloneDoesNotForceSynchronousCompatibility()
        {
            StreamingWorld.TerrainDesc[] notPending =
            {
                new StreamingWorld.TerrainDesc { active = true, hasLocation = true, updateLocation = false, updateNature = true },
            };
            StreamingWorld.TerrainDesc[] inactive =
            {
                new StreamingWorld.TerrainDesc { active = false, hasLocation = true, updateLocation = true, updateNature = true },
            };
            StreamingWorld.TerrainDesc[] noLocation =
            {
                new StreamingWorld.TerrainDesc { active = true, hasLocation = false, updateLocation = true, updateNature = true },
            };

            Assert.AreEqual(TerrainNatureUpdateRouting.Route.Budgeted,
                TerrainNatureUpdateRouting.Resolve(false, true, notPending, allowBudgetedNatureExperiment: true));
            Assert.AreEqual(TerrainNatureUpdateRouting.Route.Budgeted,
                TerrainNatureUpdateRouting.Resolve(false, true, inactive, allowBudgetedNatureExperiment: true));
            Assert.AreEqual(TerrainNatureUpdateRouting.Route.Budgeted,
                TerrainNatureUpdateRouting.Resolve(false, true, noLocation, allowBudgetedNatureExperiment: true));
        }

        [Test]
        public void AnyPendingLocationRebuildMakesTheWholeNatureWaveSynchronous()
        {
            StreamingWorld.TerrainDesc[] terrains =
            {
                new StreamingWorld.TerrainDesc { active = true, hasLocation = false, updateNature = true },
                new StreamingWorld.TerrainDesc { active = true, hasLocation = true, updateLocation = true, updateNature = true },
                new StreamingWorld.TerrainDesc { active = true, hasLocation = false, updateNature = true },
            };

            Assert.AreEqual(
                TerrainNatureUpdateRouting.Route.SynchronousCompatibility,
                TerrainNatureUpdateRouting.Resolve(
                    false, true, terrains, allowBudgetedNatureExperiment: true));
        }

        [Test]
        public void InitializationAndUnsupportedNatureProvidersKeepStockSynchronousRoute()
        {
            StreamingWorld.TerrainDesc[] terrains =
            {
                new StreamingWorld.TerrainDesc { active = true, hasLocation = true, updateLocation = true },
            };

            Assert.AreEqual(
                TerrainNatureUpdateRouting.Route.SynchronousStock,
                TerrainNatureUpdateRouting.Resolve(true, true, terrains));
            Assert.AreEqual(
                TerrainNatureUpdateRouting.Route.SynchronousStock,
                TerrainNatureUpdateRouting.Resolve(false, false, terrains));
        }

        [Test]
        public void NullOrEmptyTerrainWindowIsSafeAndBudgetable()
        {
            Assert.AreEqual(TerrainNatureUpdateRouting.Route.Budgeted,
                TerrainNatureUpdateRouting.Resolve(false, true, null, allowBudgetedNatureExperiment: true));
            Assert.AreEqual(TerrainNatureUpdateRouting.Route.Budgeted,
                TerrainNatureUpdateRouting.Resolve(
                    false, true, Array.Empty<StreamingWorld.TerrainDesc>(), allowBudgetedNatureExperiment: true));
        }

        [Test]
        public void RK3326ProductionDefaultsToStockNatureSchedulingAndDevelopmentOptInResumesBudgetedRoute()
        {
            StreamingWorld.TerrainDesc[] wilderness =
            {
                new StreamingWorld.TerrainDesc { active = true, hasLocation = false, updateNature = true },
            };

            Assert.AreEqual(
                TerrainNatureUpdateRouting.Route.SynchronousStock,
                TerrainNatureUpdateRouting.Resolve(false, true, wilderness),
                "Default production must keep each nature scan synchronous.");
            Assert.AreEqual(
                TerrainNatureUpdateRouting.Route.Budgeted,
                TerrainNatureUpdateRouting.Resolve(
                    false, true, wilderness, allowBudgetedNatureExperiment: true),
                "The deferred development experiment must remain explicitly selectable.");
        }

        [Test]
        public void RouteSelectionIsIndependentOfTerrainArrayOrder()
        {
            StreamingWorld.TerrainDesc pending =
                new StreamingWorld.TerrainDesc { active = true, hasLocation = true, updateLocation = true };
            StreamingWorld.TerrainDesc wilderness =
                new StreamingWorld.TerrainDesc { active = true, hasLocation = false, updateNature = true };
            StreamingWorld.TerrainDesc[] first = { pending, wilderness };
            StreamingWorld.TerrainDesc[] second = { wilderness, pending };

            Assert.AreEqual(
                TerrainNatureUpdateRouting.Resolve(false, true, first, allowBudgetedNatureExperiment: true),
                TerrainNatureUpdateRouting.Resolve(false, true, second, allowBudgetedNatureExperiment: true));
        }

        [Test]
        public void NatureRoutePrecedesDataAndSynchronousCompatibilityKeepsStockFrameBoundaries()
        {
            string streamingWorld = ReadSource("Assets/Scripts/Terrain/StreamingWorld.cs");
            int route = streamingWorld.IndexOf("TerrainNatureUpdateRouting.Resolve", StringComparison.Ordinal);
            int dataPass = streamingWorld.IndexOf("UpdateTerrainDataCoroutine(terrainArray[i])", route, StringComparison.Ordinal);
            int syncComment = streamingWorld.IndexOf("Stock scheduling keeps each tile's data before its", route, StringComparison.Ordinal);
            int syncData = streamingWorld.IndexOf("UpdateTerrainDataCoroutine(terrainArray[i])", syncComment, StringComparison.Ordinal);
            int syncNature = streamingWorld.IndexOf("UpdateTerrainNature(terrainArray[i]);", syncData, StringComparison.Ordinal);
            int frameBoundary = streamingWorld.IndexOf("yield return new WaitForEndOfFrame();", syncNature, StringComparison.Ordinal);

            Assert.GreaterOrEqual(route, 0);
            Assert.Greater(dataPass, route);
            Assert.GreaterOrEqual(syncComment, route);
            Assert.Greater(syncData, syncComment);
            Assert.Greater(syncNature, syncData);
            Assert.Greater(frameBoundary, syncNature);
            StringAssert.Contains("natureRoute == TerrainNatureUpdateRouting.Route.Budgeted", streamingWorld);
            StringAssert.Contains("HasActiveSharedRandomStreamConsumer()", streamingWorld);
            StringAssert.Contains("PortableRuntimeV2RK3326Profile.IsNatureExperimentActive", streamingWorld);
        }

        [Test]
        public void ExistingGameplayAndLocationRNGOwnersRemainOutsideTheRepair()
        {
            string streamingWorld = ReadSource("Assets/Scripts/Terrain/StreamingWorld.cs");
            string population = ReadSource("Assets/Scripts/Game/Utility/PopulationManager.cs");
            string navigation = ReadSource("Assets/Scripts/Game/Utility/CityNavigation.cs");
            string npc = ReadSource("Assets/Scripts/Game/MobilePersonNPC.cs");
            string routing = ReadSource("Assets/Scripts/Terrain/TerrainNatureUpdateRouting.cs");
            int sharedConsumerStart = streamingWorld.IndexOf(
                "private bool HasActiveSharedRandomStreamConsumer()", StringComparison.Ordinal);
            int populationCheckStart = streamingWorld.IndexOf(
                "private bool HasActivePopulationManager()", sharedConsumerStart, StringComparison.Ordinal);
            Assert.GreaterOrEqual(sharedConsumerStart, 0);
            Assert.Greater(populationCheckStart, sharedConsumerStart);
            string sharedConsumerCheck = streamingWorld.Substring(
                sharedConsumerStart,
                populationCheckStart - sharedConsumerStart);

            StringAssert.Contains("GetRandomSpawnPosition", population);
            StringAssert.Contains("UnityEngine.Random.Range", navigation);
            StringAssert.Contains("RandomiseNPC(GetEntityRace())", population);
            StringAssert.Contains("Random.Range(0, 32)", npc);
            StringAssert.Contains("TerrainNatureUpdateRouting.Resolve", streamingWorld);
            StringAssert.Contains("GameManager.Instance != null", sharedConsumerCheck);
            StringAssert.Contains("HasActivePopulationManager()", sharedConsumerCheck);
            StringAssert.DoesNotContain("UnityEngine.Random", routing);
            StringAssert.DoesNotContain("Random.state", routing);
            StringAssert.DoesNotContain("Random.InitState", routing);

            int managerCheckStart = streamingWorld.IndexOf("private bool HasActivePopulationManager()", StringComparison.Ordinal);
            int managerCheckEnd = streamingWorld.IndexOf("private IEnumerator UpdateTerrainNatureBudgeted", managerCheckStart, StringComparison.Ordinal);
            Assert.GreaterOrEqual(managerCheckStart, 0);
            Assert.Greater(managerCheckEnd, managerCheckStart);
            string managerCheck = streamingWorld.Substring(managerCheckStart, managerCheckEnd - managerCheckStart);
            StringAssert.Contains("FindObjectsOfType<PopulationManager>()", managerCheck);
            StringAssert.Contains("isActiveAndEnabled", managerCheck);
            StringAssert.Contains("activeInHierarchy", managerCheck);
            StringAssert.DoesNotContain("Random.", managerCheck);
            StringAssert.DoesNotContain("CanConsumeUnityRandomDuringUpdate", population);
        }

        [Test]
        public void BudgetedPathRestoresCallerBetweenSlicesAndPublishesStockRandomContinuationBeforeApply()
        {
            string nature = ReadSource("Assets/Scripts/Terrain/TerrainNature.cs");
            string streamingWorld = ReadSource("Assets/Scripts/Terrain/StreamingWorld.cs");
            int apply = nature.IndexOf("dfBillboardBatch.Apply(isCurrent);", StringComparison.Ordinal);
            int finalContinuation = apply >= 0
                ? nature.LastIndexOf("Random.state = state.natureRandomState;", apply, StringComparison.Ordinal)
                : -1;

            StringAssert.Contains("Random.State callerRandomState = state.preserveCallerRandomState ? Random.state : default(Random.State);", nature);
            StringAssert.Contains("Random.state = callerRandomState;", nature);
            StringAssert.Contains("state.natureRandomState = Random.state;", nature);
            StringAssert.Contains("yield return null;", nature);
            StringAssert.Contains("LayoutNatureBudgeted", streamingWorld);
            Assert.GreaterOrEqual(apply, 0);
            Assert.GreaterOrEqual(finalContinuation, 0,
                "The complete scan must publish the stock map-pixel Random continuation.");
            Assert.Less(finalContinuation, apply,
                "The stock Random continuation must be visible before mesh publication can yield.");
        }

        [Test]
        public void BudgetedWaveReroutesWhenGameplayRandomConsumersAppearDuringYield()
        {
            string streamingWorld = ReadSource("Assets/Scripts/Terrain/StreamingWorld.cs");

            StringAssert.Contains("if (HasActiveSharedRandomStreamConsumer())", streamingWorld);
            StringAssert.Contains("terrainUpdatePending = true;", streamingWorld);
            StringAssert.Contains("!HasActiveSharedRandomStreamConsumer()", streamingWorld);
            StringAssert.Contains("if (result.Cancelled && HasActiveSharedRandomStreamConsumer())", streamingWorld);
        }

        [Test]
        public void EditorRouteCountersAreExplicitAndDoNotEmitRuntimeLogs()
        {
            string routing = ReadSource("Assets/Scripts/Terrain/TerrainNatureUpdateRouting.cs");

            StringAssert.Contains("#if UNITY_EDITOR || DEVELOPMENT_BUILD", routing);
            StringAssert.Contains("SynchronousCompatibilityRuns", routing);
            StringAssert.Contains("BudgetedRuns", routing);
            StringAssert.Contains("SynchronousStockFallbackRuns", routing);
            StringAssert.Contains("StaleCancelledRuns", routing);
            StringAssert.DoesNotContain("Debug.Log", routing);
        }

        private static string ReadSource(string relativePath)
        {
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            return File.ReadAllText(Path.Combine(
                projectRoot,
                relativePath.Replace('/', Path.DirectorySeparatorChar)));
        }
    }
}
#endif
