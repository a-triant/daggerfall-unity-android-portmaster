#if UNITY_EDITOR
using System;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using Unity.Profiling;
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    public enum PortableRuntimeV2MobilePersonTiming : byte
    {
        MotorUpdate = 0,
        MotorUpdateGuard = 1,
        MotorUpdateNonGuard = 2,
        NavigationDecision = 3,
        MovementStep = 4,
        DirectionClearCheck = 5,
        ObstacleRaycast = 6,
        NavigationWeightQuery = 7,
        DestinationRefresh = 8,
        NearbyEnemyQuery = 9,
        BillboardUpdate = 10,
        BillboardOrientation = 11,
        BillboardAnimationAdvance = 12,
        BillboardUpdatePerson = 13,
        CivilianEntityUpdate = 14,
        CivilianEntityFixedUpdate = 15,
        PopulationUpdateMobiles = 16,
        BillboardIdleOrientation = 17,
        Count = 18,
    }

    public enum PortableRuntimeV2MobilePersonCounter : byte
    {
        MotorUpdateCalls = 0,
        MotorUpdateGuardCalls = 1,
        MotorUpdateNonGuardCalls = 2,
        NavigationDecisionCalls = 3,
        MovementStepCalls = 4,
        DirectionClearChecks = 5,
        ObstacleRaycasts = 6,
        ObstacleRaycastHits = 7,
        NavigationWeightQueries = 8,
        DestinationRefreshCalls = 9,
        NearbyEnemyQueries = 10,
        BillboardUpdateCalls = 11,
        BillboardOrientationCalls = 12,
        BillboardAnimationAdvanceCalls = 13,
        BillboardAnimationFrameAdvances = 14,
        BillboardUpdatePersonCalls = 15,
        CivilianEntityUpdateCalls = 16,
        CivilianEntityFixedUpdateCalls = 17,
        PopulationUpdateMobilesCalls = 18,
        PopulationPoolEntriesScanned = 19,
        PopulationSpawnSchedules = 20,
        PopulationPoolCreates = 21,
        PopulationEnableEvents = 22,
        PopulationRecycleEvents = 23,
        BillboardIdleOrientationCalls = 24,
        BillboardIdleOrientationFastPathCalls = 25,
        BillboardIdleOrientationForcedRefreshes = 26,
        BillboardIdleOrientationRedundantRefreshes = 27,
        Count = 28,
    }

    /// <summary>
    /// Editor-only mobile-person source attribution. Scopes are inclusive so
    /// callers can measure a full callback and its nested hot paths together;
    /// totals must not be added across timing rows. Collection is aligned to
    /// the measured portion of PortableRuntimeV2FrameWorkDiagnostics captures.
    /// </summary>
    public static class PortableRuntimeV2MobilePersonDiagnostics
    {
        private struct TimingAggregate
        {
            internal long Calls;
            internal long TotalTicks;
            internal long MaximumTicks;
        }

        private static readonly ProfilerMarker[] markers =
        {
            new ProfilerMarker("Daggerfall.MobilePersonMotor.Update"),
            new ProfilerMarker("Daggerfall.MobilePersonMotor.Update.Guard"),
            new ProfilerMarker("Daggerfall.MobilePersonMotor.Update.NonGuard"),
            new ProfilerMarker("Daggerfall.MobilePersonMotor.SeekingTile"),
            new ProfilerMarker("Daggerfall.MobilePersonMotor.MovingForward"),
            new ProfilerMarker("Daggerfall.MobilePersonMotor.IsDirectionClear"),
            new ProfilerMarker("Daggerfall.MobilePersonMotor.ObstacleRaycast"),
            new ProfilerMarker("Daggerfall.MobilePersonMotor.NavigationWeightQuery"),
            new ProfilerMarker("Daggerfall.MobilePersonMotor.SetTargetPosition"),
            new ProfilerMarker("Daggerfall.MobilePersonMotor.AreEnemiesNearby"),
            new ProfilerMarker("Daggerfall.MobilePersonBillboard.Update"),
            new ProfilerMarker("Daggerfall.MobilePersonBillboard.UpdateOrientation"),
            new ProfilerMarker("Daggerfall.MobilePersonBillboard.AnimationAdvance"),
            new ProfilerMarker("Daggerfall.MobilePersonBillboard.UpdatePerson"),
            new ProfilerMarker("Daggerfall.MobilePerson.Entity.Update"),
            new ProfilerMarker("Daggerfall.MobilePerson.Entity.FixedUpdate"),
            new ProfilerMarker("Daggerfall.PopulationManager.UpdateMobiles"),
            new ProfilerMarker("Daggerfall.MobilePersonBillboard.IdleOrientation"),
        };

        private static readonly TimingAggregate[] timings =
            new TimingAggregate[(int)PortableRuntimeV2MobilePersonTiming.Count];
        private static readonly long[] counters =
            new long[(int)PortableRuntimeV2MobilePersonCounter.Count];

        private static bool collectionEnabled;
        private static bool actorLifecycleTrackingEnabled;
        private static int actorLifecycleEventCount;
        private static int minimumActivePopulation = int.MaxValue;
        private static int maximumActivePopulation = int.MinValue;
        private static int minimumPoolSize = int.MaxValue;
        private static int maximumPoolSize = int.MinValue;

        public struct TimingScope : IDisposable
        {
            private readonly PortableRuntimeV2MobilePersonTiming timing;
            private readonly long startTicks;
            private readonly bool active;

            internal TimingScope(
                PortableRuntimeV2MobilePersonTiming timing,
                long startTicks,
                bool active)
            {
                this.timing = timing;
                this.startTicks = startTicks;
                this.active = active;
            }

            public void Dispose()
            {
                if (!active)
                    return;

                int index = (int)timing;
                markers[index].End();
                long elapsed = Stopwatch.GetTimestamp() - startTicks;
                if (elapsed < 0)
                    elapsed = 0;

                TimingAggregate aggregate = timings[index];
                aggregate.Calls++;
                aggregate.TotalTicks += elapsed;
                if (elapsed > aggregate.MaximumTicks)
                    aggregate.MaximumTicks = elapsed;
                timings[index] = aggregate;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetForRuntimeSession()
        {
            collectionEnabled = false;
            actorLifecycleTrackingEnabled = false;
            actorLifecycleEventCount = 0;
            ResetCounters();
        }

        public static bool IsCollectionEnabled
        {
            get { return collectionEnabled; }
        }

        public static int ActorLifecycleEventCount
        {
            get { return actorLifecycleEventCount; }
        }

        public static void BeginActorLifecycleTracking()
        {
            actorLifecycleEventCount = 0;
            actorLifecycleTrackingEnabled = true;
        }

        public static void EndActorLifecycleTracking()
        {
            actorLifecycleTrackingEnabled = false;
        }

        public static void RecordActorLifecycleChange()
        {
            if (actorLifecycleTrackingEnabled)
                actorLifecycleEventCount++;
        }

        public static void BeginCollection()
        {
            ResetCounters();
            collectionEnabled = true;
        }

        public static string EndCollection(string label, int measuredFrames)
        {
            collectionEnabled = false;
            StringBuilder report = new StringBuilder(2048);
            report.AppendFormat(
                CultureInfo.InvariantCulture,
                "[Mobile NPC attribution] sample={0}; measuredFrames={1}; timingScopeSemantics=inclusive-and-overlapping; timingClock=Stopwatch.GetTimestamp; UnityProfilerMarkers=enabled{2}",
                string.IsNullOrEmpty(label) ? "unspecified" : label,
                measuredFrames,
                Environment.NewLine);

            for (int i = 0; i < timings.Length; i++)
            {
                TimingAggregate aggregate = timings[i];
                double totalMs = TicksToMilliseconds(aggregate.TotalTicks);
                double perFrameMs = measuredFrames > 0 ? totalMs / measuredFrames : 0.0;
                double averageUs = aggregate.Calls > 0 ? totalMs * 1000.0 / aggregate.Calls : 0.0;
                double maximumUs = TicksToMilliseconds(aggregate.MaximumTicks) * 1000.0;
                report.AppendFormat(
                    CultureInfo.InvariantCulture,
                    "timing.{0}=calls:{1}; totalMs:{2:0.###}; msPerFrame:{3:0.######}; averageUsPerCall:{4:0.###}; maxUs:{5:0.###}{6}",
                    GetTimingName((PortableRuntimeV2MobilePersonTiming)i),
                    aggregate.Calls,
                    totalMs,
                    perFrameMs,
                    averageUs,
                    maximumUs,
                    Environment.NewLine);
            }

            for (int i = 0; i < counters.Length; i++)
            {
                report.AppendFormat(
                    CultureInfo.InvariantCulture,
                    "count.{0}={1}{2}",
                    GetCounterName((PortableRuntimeV2MobilePersonCounter)i),
                    counters[i],
                    Environment.NewLine);
            }

            report.AppendFormat(
                CultureInfo.InvariantCulture,
                "population.activeGameObjectsRange={0}..{1}; poolSizeRange={2}..{3}{4}",
                minimumActivePopulation == int.MaxValue ? "UNAVAILABLE" : minimumActivePopulation.ToString(CultureInfo.InvariantCulture),
                maximumActivePopulation == int.MinValue ? "UNAVAILABLE" : maximumActivePopulation.ToString(CultureInfo.InvariantCulture),
                minimumPoolSize == int.MaxValue ? "UNAVAILABLE" : minimumPoolSize.ToString(CultureInfo.InvariantCulture),
                maximumPoolSize == int.MinValue ? "UNAVAILABLE" : maximumPoolSize.ToString(CultureInfo.InvariantCulture),
                Environment.NewLine);
            return report.ToString();
        }

        public static double GetTimingMillisecondsPerFrame(
            PortableRuntimeV2MobilePersonTiming timing,
            int measuredFrames)
        {
            int index = (int)timing;
            if (measuredFrames <= 0 || index < 0 || index >= timings.Length)
                return 0.0;

            return TicksToMilliseconds(timings[index].TotalTicks) / measuredFrames;
        }

        public static long GetCounterValue(PortableRuntimeV2MobilePersonCounter counter)
        {
            int index = (int)counter;
            return index >= 0 && index < counters.Length ? counters[index] : 0;
        }

        public static TimingScope BeginScope(PortableRuntimeV2MobilePersonTiming timing)
        {
            int index = (int)timing;
            if (!collectionEnabled ||
                !PortableRuntimeV2FrameWorkDiagnostics.IsMeasuring ||
                index < 0 || index >= markers.Length)
            {
                return default(TimingScope);
            }

            markers[index].Begin();
            return new TimingScope(timing, Stopwatch.GetTimestamp(), true);
        }

        public static void Count(PortableRuntimeV2MobilePersonCounter counter, long amount = 1)
        {
            int index = (int)counter;
            if (!collectionEnabled ||
                !PortableRuntimeV2FrameWorkDiagnostics.IsMeasuring ||
                index < 0 || index >= counters.Length ||
                amount <= 0)
            {
                return;
            }

            counters[index] += amount;
        }

        public static void ObservePopulation(int activeGameObjects, int poolSize)
        {
            if (!collectionEnabled || !PortableRuntimeV2FrameWorkDiagnostics.IsMeasuring)
                return;

            if (activeGameObjects < minimumActivePopulation)
                minimumActivePopulation = activeGameObjects;
            if (activeGameObjects > maximumActivePopulation)
                maximumActivePopulation = activeGameObjects;
            if (poolSize < minimumPoolSize)
                minimumPoolSize = poolSize;
            if (poolSize > maximumPoolSize)
                maximumPoolSize = poolSize;
        }

        private static void ResetCounters()
        {
            Array.Clear(timings, 0, timings.Length);
            Array.Clear(counters, 0, counters.Length);
            minimumActivePopulation = int.MaxValue;
            maximumActivePopulation = int.MinValue;
            minimumPoolSize = int.MaxValue;
            maximumPoolSize = int.MinValue;
        }

        private static double TicksToMilliseconds(long ticks)
        {
            return ticks > 0
                ? (ticks * 1000.0) / Stopwatch.Frequency
                : 0.0;
        }

        private static string GetTimingName(PortableRuntimeV2MobilePersonTiming timing)
        {
            switch (timing)
            {
                case PortableRuntimeV2MobilePersonTiming.MotorUpdate: return "MobilePersonMotor.Update";
                case PortableRuntimeV2MobilePersonTiming.MotorUpdateGuard: return "MobilePersonMotor.Update guard";
                case PortableRuntimeV2MobilePersonTiming.MotorUpdateNonGuard: return "MobilePersonMotor.Update non-guard";
                case PortableRuntimeV2MobilePersonTiming.NavigationDecision: return "MobilePersonMotor.SeekingTile";
                case PortableRuntimeV2MobilePersonTiming.MovementStep: return "MobilePersonMotor.MovingForward";
                case PortableRuntimeV2MobilePersonTiming.DirectionClearCheck: return "MobilePersonMotor.IsDirectionClear";
                case PortableRuntimeV2MobilePersonTiming.ObstacleRaycast: return "MobilePersonMotor.Physics.Raycast";
                case PortableRuntimeV2MobilePersonTiming.NavigationWeightQuery: return "MobilePersonMotor.NavigationWeightQuery";
                case PortableRuntimeV2MobilePersonTiming.DestinationRefresh: return "MobilePersonMotor.SetTargetPosition";
                case PortableRuntimeV2MobilePersonTiming.NearbyEnemyQuery: return "MobilePersonMotor.GameManager.AreEnemiesNearby";
                case PortableRuntimeV2MobilePersonTiming.BillboardUpdate: return "MobilePersonBillboard.Update";
                case PortableRuntimeV2MobilePersonTiming.BillboardOrientation: return "MobilePersonBillboard.UpdateOrientation";
                case PortableRuntimeV2MobilePersonTiming.BillboardAnimationAdvance: return "MobilePersonBillboard.AnimationAdvance";
                case PortableRuntimeV2MobilePersonTiming.BillboardUpdatePerson: return "MobilePersonBillboard.UpdatePerson";
                case PortableRuntimeV2MobilePersonTiming.CivilianEntityUpdate: return "CivilianEntity.Update callback";
                case PortableRuntimeV2MobilePersonTiming.CivilianEntityFixedUpdate: return "CivilianEntity.FixedUpdate callback";
                case PortableRuntimeV2MobilePersonTiming.PopulationUpdateMobiles: return "PopulationManager.UpdateMobiles";
                case PortableRuntimeV2MobilePersonTiming.BillboardIdleOrientation: return "MobilePersonBillboard.IdleOrientation";
                default: return timing.ToString();
            }
        }

        private static string GetCounterName(PortableRuntimeV2MobilePersonCounter counter)
        {
            switch (counter)
            {
                case PortableRuntimeV2MobilePersonCounter.MotorUpdateCalls: return "MobilePersonMotor.Update calls";
                case PortableRuntimeV2MobilePersonCounter.MotorUpdateGuardCalls: return "MobilePersonMotor.Update guard calls";
                case PortableRuntimeV2MobilePersonCounter.MotorUpdateNonGuardCalls: return "MobilePersonMotor.Update non-guard calls";
                case PortableRuntimeV2MobilePersonCounter.NavigationDecisionCalls: return "MobilePersonMotor.SeekingTile calls";
                case PortableRuntimeV2MobilePersonCounter.MovementStepCalls: return "MobilePersonMotor.MovingForward calls";
                case PortableRuntimeV2MobilePersonCounter.DirectionClearChecks: return "MobilePersonMotor.IsDirectionClear calls";
                case PortableRuntimeV2MobilePersonCounter.ObstacleRaycasts: return "MobilePersonMotor obstacle raycasts";
                case PortableRuntimeV2MobilePersonCounter.ObstacleRaycastHits: return "MobilePersonMotor obstacle raycast hits";
                case PortableRuntimeV2MobilePersonCounter.NavigationWeightQueries: return "MobilePersonMotor navigation weight queries";
                case PortableRuntimeV2MobilePersonCounter.DestinationRefreshCalls: return "MobilePersonMotor.SetTargetPosition calls";
                case PortableRuntimeV2MobilePersonCounter.NearbyEnemyQueries: return "MobilePersonMotor nearby-enemy queries";
                case PortableRuntimeV2MobilePersonCounter.BillboardUpdateCalls: return "MobilePersonBillboard.Update calls";
                case PortableRuntimeV2MobilePersonCounter.BillboardOrientationCalls: return "MobilePersonBillboard.UpdateOrientation calls";
                case PortableRuntimeV2MobilePersonCounter.BillboardAnimationAdvanceCalls: return "MobilePersonBillboard animation checks";
                case PortableRuntimeV2MobilePersonCounter.BillboardAnimationFrameAdvances: return "MobilePersonBillboard animation frame advances";
                case PortableRuntimeV2MobilePersonCounter.BillboardUpdatePersonCalls: return "MobilePersonBillboard.UpdatePerson calls";
                case PortableRuntimeV2MobilePersonCounter.CivilianEntityUpdateCalls: return "CivilianEntity.Update callbacks";
                case PortableRuntimeV2MobilePersonCounter.CivilianEntityFixedUpdateCalls: return "CivilianEntity.FixedUpdate callbacks";
                case PortableRuntimeV2MobilePersonCounter.PopulationUpdateMobilesCalls: return "PopulationManager.UpdateMobiles calls";
                case PortableRuntimeV2MobilePersonCounter.PopulationPoolEntriesScanned: return "PopulationManager pool entries scanned";
                case PortableRuntimeV2MobilePersonCounter.PopulationSpawnSchedules: return "PopulationManager spawn schedules";
                case PortableRuntimeV2MobilePersonCounter.PopulationPoolCreates: return "PopulationManager pool creates";
                case PortableRuntimeV2MobilePersonCounter.PopulationEnableEvents: return "PopulationManager enable events";
                case PortableRuntimeV2MobilePersonCounter.PopulationRecycleEvents: return "PopulationManager recycle/deactivate events";
                case PortableRuntimeV2MobilePersonCounter.BillboardIdleOrientationCalls: return "MobilePersonBillboard idle orientation calls";
                case PortableRuntimeV2MobilePersonCounter.BillboardIdleOrientationFastPathCalls: return "MobilePersonBillboard idle orientation fast-path calls";
                case PortableRuntimeV2MobilePersonCounter.BillboardIdleOrientationForcedRefreshes: return "MobilePersonBillboard idle orientation forced refreshes";
                case PortableRuntimeV2MobilePersonCounter.BillboardIdleOrientationRedundantRefreshes: return "MobilePersonBillboard stock idle redundant refreshes";
                default: return counter.ToString();
            }
        }
    }
}
#endif
