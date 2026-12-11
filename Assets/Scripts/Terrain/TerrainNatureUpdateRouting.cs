// Project:         Daggerfall Unity
// Copyright:       Copyright (C) 2009-2023 Daggerfall Workshop
// Web Site:        http://www.dfworkshop.net
// License:         MIT License (http://opensource.org/licenses/MIT)

namespace DaggerfallWorkshop
{
    /// <summary>
    /// Selects the terrain nature scheduling policy from StreamingWorld's
    /// actual lifecycle markers. Stock nature scans seed Unity's shared Random
    /// stream from the map pixel and publish the post-scan state. Live gameplay
    /// can consume that stream between yielded updates, so those contexts keep
    /// stock synchronous ordering. Budgeting additionally requires an explicit
    /// development opt-in and is limited to isolated contexts.
    /// </summary>
    public static class TerrainNatureUpdateRouting
    {
        public enum Route
        {
            SynchronousStock,
            SynchronousCompatibility,
            Budgeted,
        }

        public static Route Resolve(
            bool initializing,
            bool canBudgetNature,
            StreamingWorld.TerrainDesc[] terrains,
            bool hasActiveSharedRandomStreamConsumer = false,
            bool allowBudgetedNatureExperiment = false)
        {
            if (initializing || !canBudgetNature || !allowBudgetedNatureExperiment)
                return Route.SynchronousStock;

            return hasActiveSharedRandomStreamConsumer || HasPendingLocationRebuild(terrains)
                ? Route.SynchronousCompatibility
                : Route.Budgeted;
        }

        public static bool HasPendingLocationRebuild(StreamingWorld.TerrainDesc[] terrains)
        {
            if (terrains == null)
                return false;

            for (int i = 0; i < terrains.Length; i++)
            {
                StreamingWorld.TerrainDesc terrain = terrains[i];
                if (terrain.active && terrain.hasLocation && terrain.updateLocation)
                    return true;
            }

            return false;
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        public struct DiagnosticSnapshot
        {
            public int SynchronousCompatibilityRuns;
            public int BudgetedRuns;
            public int SynchronousStockFallbackRuns;
            public int StaleCancelledRuns;
        }

        private static int synchronousCompatibilityRuns;
        private static int budgetedRuns;
        private static int synchronousStockFallbackRuns;
        private static int staleCancelledRuns;

        public static DiagnosticSnapshot CaptureDiagnostics()
        {
            return new DiagnosticSnapshot
            {
                SynchronousCompatibilityRuns = synchronousCompatibilityRuns,
                BudgetedRuns = budgetedRuns,
                SynchronousStockFallbackRuns = synchronousStockFallbackRuns,
                StaleCancelledRuns = staleCancelledRuns,
            };
        }

        public static void ResetDiagnostics()
        {
            synchronousCompatibilityRuns = 0;
            budgetedRuns = 0;
            synchronousStockFallbackRuns = 0;
            staleCancelledRuns = 0;
        }

        internal static void RecordSynchronousCompatibilityRun()
        {
            synchronousCompatibilityRuns++;
        }

        internal static void RecordBudgetedRun()
        {
            budgetedRuns++;
        }

        internal static void RecordSynchronousStockFallbackRun()
        {
            synchronousStockFallbackRuns++;
        }

        internal static void RecordStaleCancelledRun()
        {
            staleCancelledRuns++;
        }
#endif
    }
}
