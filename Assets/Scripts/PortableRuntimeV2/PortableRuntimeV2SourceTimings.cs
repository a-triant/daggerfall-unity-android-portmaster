#if PORTABLE_RUNTIME_V2_SOURCE_TIMINGS || UNITY_EDITOR
using System;
using Stopwatch = System.Diagnostics.Stopwatch;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    /// <summary>
    /// The deliberately small source-side attribution vocabulary. These are
    /// exclusive first-pass source buckets, not Unity PlayerLoop, render-thread,
    /// worker-thread, or GPU categories.
    /// </summary>
    public enum PortableRuntimeV2SourceTimingBucket : byte
    {
        Coordinator = 0,
        InputUi = 1,
        PlayerPhysics = 2,
        EntitiesAiEffects = 3,
        GpsWorld = 4,
        TerrainLocation = 5,
        PresentationRenderSource = 6,
        TimeQuestAudioWeatherResource = 7,
        Count = 8,
    }

    /// <summary>
    /// Fixed cardinality facts needed to interpret broad bucket cost.
    /// </summary>
    public enum PortableRuntimeV2SourceTimingCounter : byte
    {
        PlayerMotorFixedUpdateCalls = 0,
        EntityUpdateDispatchCalls = 1,
        EntityFixedUpdateDispatchCalls = 2,
        EnemySensesCalls = 3,
        EnemyMotorCalls = 4,
        EnemyAttackCalls = 5,
        EnemySoundsCalls = 6,
        MobilePersonMotorCalls = 7,
        EntityEffectManagerCalls = 8,
        PopulationUpdateCalls = 9,
        DaggerfallBillboardUpdateCalls = 10,
        DaggerfallMobileUnitUpdateCalls = 11,
        MobilePersonBillboardUpdateCalls = 12,
        BillboardBatchUpdateCalls = 13,
        BillboardApplyCalls = 14,
        BillboardMeshPublicationCalls = 15,
        PlayerGpsNearbyRefreshCalls = 16,
        StreamingWorldSteadyUpdateCalls = 17,
        TerrainUpdateActivities = 18,
        TerrainLocationUpdateActivities = 19,
        TerrainDataUpdateCalls = 20,
        TerrainNatureUpdateCalls = 21,
        RmbBlockBuildCalls = 22,
        ResourceEdgeCalls = 23,
        ResourceUnloadOperations = 24,
        Count = 25,
    }

    public enum PortableRuntimeV2SourceTimingCaptureState : byte
    {
        Inactive = 0,
        Capturing = 1,
        Complete = 2,
    }

    /// <summary>
    /// A value-type scope. Only one scope is admitted at a time on the source
    /// thread. A nested or invalid scope becomes inert, which makes accidental
    /// overlap safe instead of producing additive double-counted totals.
    /// </summary>
    public struct PortableRuntimeV2SourceTimingScope : IDisposable
    {
        private readonly PortableRuntimeV2SourceTimingBucket bucket;
        private readonly long startTicks;
        private readonly int captureSerial;
        private readonly bool active;

        internal PortableRuntimeV2SourceTimingScope(
            PortableRuntimeV2SourceTimingBucket bucket,
            long startTicks,
            int captureSerial,
            bool active)
        {
            this.bucket = bucket;
            this.startTicks = startTicks;
            this.captureSerial = captureSerial;
            this.active = active;
        }

        public void Dispose()
        {
            PortableRuntimeV2SourceTimings.EndScope(
                bucket,
                startTicks,
                captureSerial,
                active);
        }
    }

    public struct PortableRuntimeV2SourceTimingBucketSnapshot
    {
        public long Calls;
        public long TotalTicks;
        public long MaximumTicks;

        public double TotalMilliseconds
        {
            get { return PortableRuntimeV2SourceTimings.TicksToMilliseconds(TotalTicks); }
        }
    }

    /// <summary>
    /// Lightweight, explicitly-gated source timing store.
    ///
    /// In an ordinary non-Editor build without PORTABLE_RUNTIME_V2_SOURCE_TIMINGS,
    /// source call sites are preprocessor-compiled out and this class has no
    /// aggregate storage. In a source-timing payload the active path is fixed
    /// Stopwatch timestamping plus primitive arrays only. Summary formatting and
    /// logging occur once, after the bounded capture completes.
    /// </summary>
    public static class PortableRuntimeV2SourceTimings
    {
        public const string CompileDefine = "PORTABLE_RUNTIME_V2_SOURCE_TIMINGS";
        public const double DefaultCaptureSeconds = 30.0;
        public const double MaximumCaptureSeconds = 120.0;
        public const int BucketCount = (int)PortableRuntimeV2SourceTimingBucket.Count;
        public const int CounterCount = (int)PortableRuntimeV2SourceTimingCounter.Count;

#if PORTABLE_RUNTIME_V2_SOURCE_TIMINGS
        public const bool CompileGateEnabled = true;
#else
        public const bool CompileGateEnabled = false;
#endif

        private struct BucketAggregate
        {
            internal long Calls;
            internal long TotalTicks;
            internal long MaximumTicks;
        }

#if PORTABLE_RUNTIME_V2_SOURCE_TIMINGS || UNITY_EDITOR
        // Editor storage exists only so EditMode contracts can exercise the
        // fixed aggregate state without enabling the runtime payload symbol.
        private static readonly BucketAggregate[] bucketAggregates =
            new BucketAggregate[BucketCount];
        private static readonly long[] counterCounts = new long[CounterCount];
#endif

        private static PortableRuntimeV2SourceTimingCaptureState state;
        private static long captureStartTicks;
        private static long captureEndTicks;
        private static double captureDurationSeconds;
        private static int captureSerial;
        private static int scopeDepth;
        private static int activeScopeSerial;
        private static bool frameOpen;
        private static long renderedFrameCount;
        private static long fixedStepCount;
        private static long qualificationFrameCount;
        private static long stationaryFrameCount;
        private static long exteriorFrameCount;
        private static long insideFrameCount;
        private static long stationaryExteriorSettledFrameCount;
        private static long movedFrameCount;
        private static long unsettledFrameCount;
        private static long transitionFrameCount;
        private static long unqualifiedFrameCount;
        private static int summaryEmissionCount;
        private static string lastSummary;

        public static PortableRuntimeV2SourceTimingCaptureState State
        {
            get { return state; }
        }

        public static bool IsCapturing
        {
            get { return state == PortableRuntimeV2SourceTimingCaptureState.Capturing; }
        }

        public static string LastSummary
        {
            get { return lastSummary; }
        }

        public static int SummaryEmissionCount
        {
            get { return summaryEmissionCount; }
        }

        public static long RenderedFrameCount
        {
            get { return renderedFrameCount; }
        }

        public static long FixedStepCount
        {
            get { return fixedStepCount; }
        }

        public static long QualificationFrameCount
        {
            get { return qualificationFrameCount; }
        }

        public static long StationaryExteriorSettledFrameCount
        {
            get { return stationaryExteriorSettledFrameCount; }
        }

        public static long InsideFrameCount
        {
            get { return insideFrameCount; }
        }

        public static long MovedFrameCount
        {
            get { return movedFrameCount; }
        }

        public static long UnsettledFrameCount
        {
            get { return unsettledFrameCount; }
        }

        public static long TransitionFrameCount
        {
            get { return transitionFrameCount; }
        }

        public static long UnqualifiedFrameCount
        {
            get { return unqualifiedFrameCount; }
        }

        public static double CaptureDurationSeconds
        {
            get
            {
                if (captureStartTicks == 0)
                    return 0.0;
                long endTicks = captureEndTicks != 0
                    ? captureEndTicks
                    : Stopwatch.GetTimestamp();
                double seconds = (endTicks - captureStartTicks) / (double)Stopwatch.Frequency;
                return seconds > 0.0 ? seconds : 0.0;
            }
        }

        /// <summary>
        /// Arms one bounded capture. Only the explicit source-timing symbol can
        /// make this succeed in a player. The Editor test path uses its own
        /// test-only arm method and cannot accidentally arm runtime capture.
        /// </summary>
        public static bool Arm(double requestedCaptureSeconds = DefaultCaptureSeconds)
        {
#if PORTABLE_RUNTIME_V2_SOURCE_TIMINGS
            return StartCapture(requestedCaptureSeconds);
#else
            return false;
#endif
        }

        /// <summary>
        /// Called by the single diagnostic owner at the beginning of a rendered
        /// frame. It is intentionally inert outside an active capture.
        /// </summary>
        public static void OnFrameStart()
        {
#if PORTABLE_RUNTIME_V2_SOURCE_TIMINGS || UNITY_EDITOR
            if (!IsCapturing)
                return;
            frameOpen = true;
#endif
        }

        /// <summary>
        /// Called by the diagnostic owner at the end of a rendered frame. The
        /// capture completes after the requested wall duration, not a frame
        /// sample array or a fixed frame count.
        /// </summary>
        public static void OnFrameEnd()
        {
#if PORTABLE_RUNTIME_V2_SOURCE_TIMINGS || UNITY_EDITOR
            if (!IsCapturing || !frameOpen)
                return;

            frameOpen = false;
            renderedFrameCount++;
            long nowTicks = Stopwatch.GetTimestamp();
            if ((nowTicks - captureStartTicks) / (double)Stopwatch.Frequency >= captureDurationSeconds)
                CompleteCapture(true);
#endif
        }

        public static PortableRuntimeV2SourceTimingScope BeginScope(
            PortableRuntimeV2SourceTimingBucket bucket)
        {
#if PORTABLE_RUNTIME_V2_SOURCE_TIMINGS || UNITY_EDITOR
            if (!IsCapturing || !IsValidBucket(bucket) || scopeDepth != 0)
                return default(PortableRuntimeV2SourceTimingScope);

            int index = (int)bucket;
            bucketAggregates[index].Calls++;
            scopeDepth = 1;
            activeScopeSerial = captureSerial;
            return new PortableRuntimeV2SourceTimingScope(
                bucket,
                Stopwatch.GetTimestamp(),
                captureSerial,
                true);
#else
            return default(PortableRuntimeV2SourceTimingScope);
#endif
        }

        internal static void EndScope(
            PortableRuntimeV2SourceTimingBucket bucket,
            long startTicks,
            int scopeCaptureSerial,
            bool active)
        {
#if PORTABLE_RUNTIME_V2_SOURCE_TIMINGS || UNITY_EDITOR
            if (!active)
                return;

            // Always release the depth for the matching capture, even if the
            // capture completed before a late callback disposed its scope.
            if (scopeDepth != 0 && activeScopeSerial == scopeCaptureSerial)
                scopeDepth = 0;

            if (!IsCapturing || scopeCaptureSerial != captureSerial ||
                !IsValidBucket(bucket))
                return;

            long elapsedTicks = Stopwatch.GetTimestamp() - startTicks;
            if (elapsedTicks < 0)
                elapsedTicks = 0;

            BucketAggregate aggregate = bucketAggregates[(int)bucket];
            aggregate.TotalTicks += elapsedTicks;
            if (elapsedTicks > aggregate.MaximumTicks)
                aggregate.MaximumTicks = elapsedTicks;
            bucketAggregates[(int)bucket] = aggregate;
#endif
        }

        /// <summary>
        /// Adds a cheap fixed cardinality fact. It never formats or logs.
        /// </summary>
        public static void Count(PortableRuntimeV2SourceTimingCounter counter, long amount = 1)
        {
#if PORTABLE_RUNTIME_V2_SOURCE_TIMINGS || UNITY_EDITOR
            if (!IsCapturing || !IsValidCounter(counter) || amount <= 0)
                return;
            counterCounts[(int)counter] += amount;
#endif
        }

        public static void RecordFixedUpdateStep()
        {
#if PORTABLE_RUNTIME_V2_SOURCE_TIMINGS || UNITY_EDITOR
            if (IsCapturing)
                fixedStepCount++;
#endif
        }

        public static void RecordQualificationState(
            bool stationary,
            bool exterior,
            bool settled)
        {
#if PORTABLE_RUNTIME_V2_SOURCE_TIMINGS || UNITY_EDITOR
            if (!IsCapturing)
                return;

            qualificationFrameCount++;
            if (stationary)
                stationaryFrameCount++;
            else
                movedFrameCount++;
            if (exterior)
                exteriorFrameCount++;
            else
                insideFrameCount++;
            if (!settled)
                unsettledFrameCount++;

            if (stationary && exterior && settled)
                stationaryExteriorSettledFrameCount++;
            else
                unqualifiedFrameCount++;
            if (!settled)
                transitionFrameCount++;
#endif
        }

        public static PortableRuntimeV2SourceTimingBucketSnapshot GetBucketSnapshot(
            PortableRuntimeV2SourceTimingBucket bucket)
        {
#if PORTABLE_RUNTIME_V2_SOURCE_TIMINGS || UNITY_EDITOR
            if (IsValidBucket(bucket))
            {
                BucketAggregate aggregate = bucketAggregates[(int)bucket];
                return new PortableRuntimeV2SourceTimingBucketSnapshot
                {
                    Calls = aggregate.Calls,
                    TotalTicks = aggregate.TotalTicks,
                    MaximumTicks = aggregate.MaximumTicks,
                };
            }
#endif
            return default(PortableRuntimeV2SourceTimingBucketSnapshot);
        }

        public static long GetCounterCount(PortableRuntimeV2SourceTimingCounter counter)
        {
#if PORTABLE_RUNTIME_V2_SOURCE_TIMINGS || UNITY_EDITOR
            return IsValidCounter(counter) ? counterCounts[(int)counter] : 0L;
#else
            return 0L;
#endif
        }

        public static double TicksToMilliseconds(long ticks)
        {
            return ticks > 0 ? ticks * 1000.0 / Stopwatch.Frequency : 0.0;
        }

        public static double ComputeMillisecondsPerSecond(
            long totalTicks,
            double captureSeconds)
        {
            return captureSeconds > 0.0
                ? TicksToMilliseconds(totalTicks) / captureSeconds
                : 0.0;
        }

        public static double ComputeAverageMilliseconds(long totalTicks, long calls)
        {
            return calls > 0 ? TicksToMilliseconds(totalTicks) / calls : 0.0;
        }

        public static double ComputeSharePercent(long bucketTicks, long totalTicks)
        {
            return totalTicks > 0 ? bucketTicks * 100.0 / totalTicks : 0.0;
        }

        /// <summary>
        /// Clears all fixed state. This is also the session boundary used by
        /// the Editor contracts; no previous capture survives a new arm.
        /// </summary>
        public static void ResetForTests()
        {
#if PORTABLE_RUNTIME_V2_SOURCE_TIMINGS || UNITY_EDITOR
            state = PortableRuntimeV2SourceTimingCaptureState.Inactive;
            captureStartTicks = 0;
            captureEndTicks = 0;
            captureDurationSeconds = 0.0;
            captureSerial++;
            scopeDepth = 0;
            activeScopeSerial = 0;
            frameOpen = false;
            renderedFrameCount = 0;
            fixedStepCount = 0;
            qualificationFrameCount = 0;
            stationaryFrameCount = 0;
            exteriorFrameCount = 0;
            insideFrameCount = 0;
            stationaryExteriorSettledFrameCount = 0;
            movedFrameCount = 0;
            unsettledFrameCount = 0;
            transitionFrameCount = 0;
            unqualifiedFrameCount = 0;
            summaryEmissionCount = 0;
            lastSummary = null;
            Array.Clear(bucketAggregates, 0, bucketAggregates.Length);
            Array.Clear(counterCounts, 0, counterCounts.Length);
#else
            state = PortableRuntimeV2SourceTimingCaptureState.Inactive;
            lastSummary = null;
            summaryEmissionCount = 0;
#endif
        }

#if UNITY_EDITOR
        // Test-only controls intentionally do not exist in player builds.
        public static bool BeginCaptureForTests(double requestedCaptureSeconds = DefaultCaptureSeconds)
        {
            return StartCapture(requestedCaptureSeconds);
        }

        public static void RecordElapsedTicksForTests(
            PortableRuntimeV2SourceTimingBucket bucket,
            long elapsedTicks)
        {
            if (!IsCapturing || !IsValidBucket(bucket) || elapsedTicks < 0)
                return;
            BucketAggregate aggregate = bucketAggregates[(int)bucket];
            aggregate.Calls++;
            aggregate.TotalTicks += elapsedTicks;
            if (elapsedTicks > aggregate.MaximumTicks)
                aggregate.MaximumTicks = elapsedTicks;
            bucketAggregates[(int)bucket] = aggregate;
        }

        public static void ForceCompleteForTests()
        {
            CompleteCapture(false);
        }
#endif

        private static bool StartCapture(double requestedCaptureSeconds)
        {
#if PORTABLE_RUNTIME_V2_SOURCE_TIMINGS || UNITY_EDITOR
            if (state != PortableRuntimeV2SourceTimingCaptureState.Inactive)
                return false;

            if (requestedCaptureSeconds <= 0.0 ||
                double.IsNaN(requestedCaptureSeconds) ||
                double.IsInfinity(requestedCaptureSeconds))
            {
                requestedCaptureSeconds = DefaultCaptureSeconds;
            }
            ResetForTests();
            captureDurationSeconds = Math.Min(
                MaximumCaptureSeconds,
                Math.Max(0.001, requestedCaptureSeconds));
            captureStartTicks = Stopwatch.GetTimestamp();
            state = PortableRuntimeV2SourceTimingCaptureState.Capturing;
            return true;
#else
            return false;
#endif
        }

        private static void CompleteCapture(bool emitSummary)
        {
#if PORTABLE_RUNTIME_V2_SOURCE_TIMINGS || UNITY_EDITOR
            if (!IsCapturing)
                return;
            captureEndTicks = Stopwatch.GetTimestamp();
            scopeDepth = 0;
            state = PortableRuntimeV2SourceTimingCaptureState.Complete;
            lastSummary = BuildSummary();
            summaryEmissionCount++;
            if (emitSummary)
                Debug.Log(lastSummary);
#endif
        }

        private static string BuildSummary()
        {
#if PORTABLE_RUNTIME_V2_SOURCE_TIMINGS || UNITY_EDITOR
            long totalSourceTicks = 0;
            for (int i = 0; i < BucketCount; i++)
                totalSourceTicks += bucketAggregates[i].TotalTicks;

            double durationSeconds = CaptureDurationSeconds;
            StringBuilder summary = new StringBuilder(4096);
            summary.AppendLine("PORTABLE_RUNTIME_V2_SOURCE_TIMINGS");
            summary.AppendFormat(
                CultureInfo.InvariantCulture,
                "capture.seconds={0:0.###} renderedFrames={1} fixedSteps={2}{3}",
                durationSeconds,
                renderedFrameCount,
                fixedStepCount,
                Environment.NewLine);
            summary.AppendFormat(
                CultureInfo.InvariantCulture,
                "qualification.frames={0} stationary={1} exterior={2} inside={3} stationaryExteriorSettled={4} moved={5} unsettled={6} transition={7} unqualified={8}{9}",
                qualificationFrameCount,
                stationaryFrameCount,
                exteriorFrameCount,
                insideFrameCount,
                stationaryExteriorSettledFrameCount,
                movedFrameCount,
                unsettledFrameCount,
                transitionFrameCount,
                unqualifiedFrameCount,
                Environment.NewLine);
            summary.AppendFormat(
                CultureInfo.InvariantCulture,
                "sourceBuckets.totalWallMs={0:0.###}{1}",
                TicksToMilliseconds(totalSourceTicks),
                Environment.NewLine);

            for (int i = 0; i < BucketCount; i++)
            {
                BucketAggregate aggregate = bucketAggregates[i];
                summary.AppendFormat(
                    CultureInfo.InvariantCulture,
                    "bucket.{0}=calls:{1} totalMs:{2:0.###} msPerSecond:{3:0.###} averageMsPerCall:{4:0.###} maximumMs:{5:0.###} sourceBucketPercent:{6:0.###}{7}",
                    GetBucketName((PortableRuntimeV2SourceTimingBucket)i),
                    aggregate.Calls,
                    TicksToMilliseconds(aggregate.TotalTicks),
                    ComputeMillisecondsPerSecond(aggregate.TotalTicks, durationSeconds),
                    ComputeAverageMilliseconds(aggregate.TotalTicks, aggregate.Calls),
                    TicksToMilliseconds(aggregate.MaximumTicks),
                    ComputeSharePercent(aggregate.TotalTicks, totalSourceTicks),
                    Environment.NewLine);
            }

            for (int i = 0; i < CounterCount; i++)
            {
                summary.AppendFormat(
                    CultureInfo.InvariantCulture,
                    "counter.{0}={1}{2}",
                    GetCounterName((PortableRuntimeV2SourceTimingCounter)i),
                    counterCounts[i],
                    Environment.NewLine);
            }

            summary.AppendLine(
                "semantics.includes=managed work directly executed in the scope; synchronous Unity/native API time charged to the calling thread");
            summary.AppendLine(
                "semantics.excludes=asynchronous Unity worker jobs; render-thread work; GPU/Mali driver work on another thread; asynchronous resource work after return");
            summary.AppendLine(
                "semantics.bucketPercent=share of measured project-source bucket wall time, not total process CPU");
            return summary.ToString();
#else
            return null;
#endif
        }

        private static bool IsValidBucket(PortableRuntimeV2SourceTimingBucket bucket)
        {
            return (int)bucket >= 0 && (int)bucket < BucketCount;
        }

        private static bool IsValidCounter(PortableRuntimeV2SourceTimingCounter counter)
        {
            return (int)counter >= 0 && (int)counter < CounterCount;
        }

        private static string GetBucketName(PortableRuntimeV2SourceTimingBucket bucket)
        {
            switch (bucket)
            {
                case PortableRuntimeV2SourceTimingBucket.Coordinator: return "COORDINATOR";
                case PortableRuntimeV2SourceTimingBucket.InputUi: return "INPUT_UI";
                case PortableRuntimeV2SourceTimingBucket.PlayerPhysics: return "PLAYER_PHYSICS";
                case PortableRuntimeV2SourceTimingBucket.EntitiesAiEffects: return "ENTITIES_AI_EFFECTS";
                case PortableRuntimeV2SourceTimingBucket.GpsWorld: return "GPS_WORLD";
                case PortableRuntimeV2SourceTimingBucket.TerrainLocation: return "TERRAIN_LOCATION";
                case PortableRuntimeV2SourceTimingBucket.PresentationRenderSource: return "PRESENTATION_RENDER_SOURCE";
                case PortableRuntimeV2SourceTimingBucket.TimeQuestAudioWeatherResource: return "TIME_QUEST_AUDIO_WEATHER_RESOURCE";
                default: return "INVALID";
            }
        }

        private static string GetCounterName(PortableRuntimeV2SourceTimingCounter counter)
        {
            switch (counter)
            {
                case PortableRuntimeV2SourceTimingCounter.PlayerMotorFixedUpdateCalls: return "PlayerMotor.FixedUpdate";
                case PortableRuntimeV2SourceTimingCounter.EntityUpdateDispatchCalls: return "Entity.UpdateDispatch";
                case PortableRuntimeV2SourceTimingCounter.EntityFixedUpdateDispatchCalls: return "Entity.FixedUpdateDispatch";
                case PortableRuntimeV2SourceTimingCounter.EnemySensesCalls: return "EnemySenses.FixedUpdate";
                case PortableRuntimeV2SourceTimingCounter.EnemyMotorCalls: return "EnemyMotor.FixedUpdate";
                case PortableRuntimeV2SourceTimingCounter.EnemyAttackCalls: return "EnemyAttack.FixedUpdate";
                case PortableRuntimeV2SourceTimingCounter.EnemySoundsCalls: return "EnemySounds.FixedUpdate";
                case PortableRuntimeV2SourceTimingCounter.MobilePersonMotorCalls: return "MobilePersonMotor.Update";
                case PortableRuntimeV2SourceTimingCounter.EntityEffectManagerCalls: return "EntityEffectManager.Update";
                case PortableRuntimeV2SourceTimingCounter.PopulationUpdateCalls: return "PopulationManager.Update";
                case PortableRuntimeV2SourceTimingCounter.DaggerfallBillboardUpdateCalls: return "DaggerfallBillboard.Update";
                case PortableRuntimeV2SourceTimingCounter.DaggerfallMobileUnitUpdateCalls: return "DaggerfallMobileUnit.Update";
                case PortableRuntimeV2SourceTimingCounter.MobilePersonBillboardUpdateCalls: return "MobilePersonBillboard.Update";
                case PortableRuntimeV2SourceTimingCounter.BillboardBatchUpdateCalls: return "DaggerfallBillboardBatch.Update";
                case PortableRuntimeV2SourceTimingCounter.BillboardApplyCalls: return "DaggerfallBillboardBatch.Apply";
                case PortableRuntimeV2SourceTimingCounter.BillboardMeshPublicationCalls: return "DaggerfallBillboardBatch.PushMeshData";
                case PortableRuntimeV2SourceTimingCounter.PlayerGpsNearbyRefreshCalls: return "PlayerGPS.UpdateNearbyObjects";
                case PortableRuntimeV2SourceTimingCounter.StreamingWorldSteadyUpdateCalls: return "StreamingWorld.steadyUpdate";
                case PortableRuntimeV2SourceTimingCounter.TerrainUpdateActivities: return "Terrain.updateActivity";
                case PortableRuntimeV2SourceTimingCounter.TerrainLocationUpdateActivities: return "Terrain.locationActivity";
                case PortableRuntimeV2SourceTimingCounter.TerrainDataUpdateCalls: return "StreamingWorld.UpdateTerrainData";
                case PortableRuntimeV2SourceTimingCounter.TerrainNatureUpdateCalls: return "StreamingWorld.UpdateTerrainNature";
                case PortableRuntimeV2SourceTimingCounter.RmbBlockBuildCalls: return "RMB.blockBuild";
                case PortableRuntimeV2SourceTimingCounter.ResourceEdgeCalls: return "DaggerfallGC.resourceEdge";
                case PortableRuntimeV2SourceTimingCounter.ResourceUnloadOperations: return "DaggerfallGC.UnloadUnusedAssets";
                default: return "INVALID";
            }
        }
    }

#if PORTABLE_RUNTIME_V2_SOURCE_TIMINGS
    /// <summary>
    /// One hidden owner drives the bounded capture. It uses the existing
    /// stationary/exterior predicate and never introduces a gameplay chord.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("")]
    internal sealed class PortableRuntimeV2SourceTimingOwner : MonoBehaviour
    {
        private const float QualificationSeconds = 8.0f;
        private const float StationaryDistanceSquared = 0.0001f;

        private float stationarySeconds;
        private Vector3 lastObservedPosition;
        private int lastObservedMapPixelX;
        private int lastObservedMapPixelY;
        private bool hasObservedPosition;
        private bool captureAttempted;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Install()
        {
            GameObject ownerObject = new GameObject("PortableRuntimeV2.SourceTimings");
            ownerObject.hideFlags = HideFlags.HideAndDontSave;
            UnityEngine.Object.DontDestroyOnLoad(ownerObject);
            ownerObject.AddComponent<PortableRuntimeV2SourceTimingOwner>();
        }

        private void Update()
        {
            PortableRuntimeV2SourceTimings.OnFrameStart();

            if (captureAttempted || PortableRuntimeV2SourceTimings.IsCapturing)
                return;

            Vector3 position;
            int mapPixelX;
            int mapPixelY;
            bool settled;
            bool exterior;
            if (!PortableRuntimeV2SourceTimingQualification.TryGetState(
                    out position,
                    out mapPixelX,
                    out mapPixelY,
                    out settled,
                    out exterior))
            {
                stationarySeconds = 0.0f;
                hasObservedPosition = false;
                return;
            }

            bool stationary = hasObservedPosition &&
                (position - lastObservedPosition).sqrMagnitude <= StationaryDistanceSquared &&
                mapPixelX == lastObservedMapPixelX &&
                mapPixelY == lastObservedMapPixelY;
            if (stationary && settled && exterior)
                stationarySeconds += Time.unscaledDeltaTime;
            else
                stationarySeconds = 0.0f;

            lastObservedPosition = position;
            lastObservedMapPixelX = mapPixelX;
            lastObservedMapPixelY = mapPixelY;
            hasObservedPosition = true;

            if (stationarySeconds >= QualificationSeconds)
            {
                captureAttempted = true;
                PortableRuntimeV2SourceTimings.Arm();
            }
        }

        private void LateUpdate()
        {
            if (PortableRuntimeV2SourceTimings.IsCapturing)
            {
                Vector3 position;
                int mapPixelX;
                int mapPixelY;
                bool settled;
                bool exterior;
                if (PortableRuntimeV2SourceTimingQualification.TryGetState(
                        out position,
                        out mapPixelX,
                        out mapPixelY,
                        out settled,
                        out exterior))
                {
                    bool stationary = hasObservedPosition &&
                        (position - lastObservedPosition).sqrMagnitude <= StationaryDistanceSquared &&
                        mapPixelX == lastObservedMapPixelX &&
                        mapPixelY == lastObservedMapPixelY;
                    PortableRuntimeV2SourceTimings.RecordQualificationState(
                        stationary,
                        exterior,
                        settled);
                    lastObservedPosition = position;
                    lastObservedMapPixelX = mapPixelX;
                    lastObservedMapPixelY = mapPixelY;
                    hasObservedPosition = true;
                }
            }

            PortableRuntimeV2SourceTimings.OnFrameEnd();
        }
    }
#endif
}
#endif
