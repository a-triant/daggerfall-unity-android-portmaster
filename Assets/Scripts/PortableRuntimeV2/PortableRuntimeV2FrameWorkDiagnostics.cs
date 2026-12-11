#if UNITY_EDITOR || DEVELOPMENT_BUILD || PORTABLE_RUNTIME_V2_FRAMEWORK_DIAGNOSTICS
using System;
using Stopwatch = System.Diagnostics.Stopwatch;
using System.Globalization;
using System.Text;
#if !PORTABLE_RUNTIME_V2_FRAMEWORK_NO_PROFILER_RECORDER
using Unity.Profiling;
#endif
#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    /// <summary>
    /// Named recurring managed/native boundary used by the bounded frame-work
    /// profile. This is a measurement vocabulary, not a replacement scheduler.
    /// </summary>
    internal enum PortableRuntimeV2FrameWorkSubsystem : byte
    {
        DaggerfallUnityUpdate = 0,
        InputUpdate = 1,
        GameManagerUpdate = 2,
        GameManagerFixedUpdate = 3,
        StreamingWorldUpdate = 4,
        StreamingWorldTerrain = 5,
        PlayerGpsUpdate = 6,
        PlayerGpsLateUpdate = 7,
        PlayerMotorUpdate = 8,
        PlayerMotorFixedUpdate = 9,
        PlayerEnterExitUpdate = 10,
        EntityUpdate = 11,
        EntityFixedUpdate = 12,
        EntityEffectsUpdate = 13,
        EnemyAiFixedUpdate = 14,
        MobilePersonUpdate = 15,
        BillboardUpdate = 16,
        BillboardBatchUpdate = 17,
        WorldTimeUpdate = 18,
        SkyUpdate = 19,
        WeatherUpdate = 20,
        UiUpdate = 21,
        LocationUpdate = 22,
        QuestUpdate = 23,
        AudioUpdate = 24,
        CameraPresentationUpdate = 25,
        Count = 26,
    }

    /// <summary>
    /// Aggregate operation counters. Individual calls are never logged.
    /// </summary>
    internal enum PortableRuntimeV2FrameWorkOperation : byte
    {
        InputPolls = 0,
        InputActionQueries = 1,
        FixedUpdateSteps = 2,
        StreamingWorldUpdates = 3,
        StreamingTerrainTileIndexChecks = 4,
        TerrainDataUpdates = 5,
        TerrainNatureUpdates = 6,
        TerrainNatureSlices = 7,
        TerrainNatureCandidateCells = 8,
        TerrainLocationUpdates = 9,
        NearbyObjectRefreshes = 10,
        NearbyObjectEntries = 11,
        PlayerLocationRectChecks = 12,
        EntityUpdateCalls = 13,
        EntityFixedUpdateCalls = 14,
        BillboardBatchUpdates = 15,
        BillboardAnimationTicks = 16,
        BillboardApplyCalls = 17,
        BillboardItemsSubmitted = 18,
        PhysicsRaycasts = 19,
        PhysicsSphereCasts = 20,
        PhysicsCapsuleCasts = 21,
        QuestTicks = 22,
        SkyTexturePromotions = 23,
        RendererStateWrites = 24,
        CallbackReturnsEarly = 25,
        Count = 26,
    }

    internal enum PortableRuntimeV2FrameWorkCapturePhase : byte
    {
        Inactive = 0,
        Warmup = 1,
        Measuring = 2,
        Complete = 3,
        Aborted = 4,
    }

    internal enum PortableRuntimeV2FrameWorkMetricUnit : byte
    {
        Nanoseconds = 0,
        Count = 1,
        Bytes = 2,
    }

    /// <summary>
    /// Small value type used by instrumented methods. It does not allocate and
    /// is inert outside an active measured window.
    /// </summary>
    internal struct PortableRuntimeV2FrameWorkTimingScope : IDisposable
    {
        private readonly PortableRuntimeV2FrameWorkSubsystem subsystem;
        private readonly long startTicks;
        private readonly bool active;

        internal PortableRuntimeV2FrameWorkTimingScope(
            PortableRuntimeV2FrameWorkSubsystem subsystem,
            long startTicks,
            bool active)
        {
            this.subsystem = subsystem;
            this.startTicks = startTicks;
            this.active = active;
        }

        public void Dispose()
        {
            if (active)
                PortableRuntimeV2FrameWorkDiagnostics.EndScope(subsystem, startTicks);
        }
    }

#if !PORTABLE_RUNTIME_V2_FRAMEWORK_NO_PROFILER_RECORDER
    internal sealed class PortableRuntimeV2FrameWorkMetricAccumulator
    {
        private readonly string label;
        private readonly PortableRuntimeV2FrameWorkMetricUnit unit;
        private readonly ProfilerCategory[] categories;
        private readonly string[] candidateNames;
        private double[] samples;
        private int sampleCount;
        private double sampleSum;
        private double sampleMaximum;
        private ProfilerRecorder recorder;
        private bool hasRecorder;

        internal string SelectedName { get; private set; }
        internal bool IsSupported { get; private set; }

        internal PortableRuntimeV2FrameWorkMetricAccumulator(
            string label,
            PortableRuntimeV2FrameWorkMetricUnit unit,
            ProfilerCategory[] categories,
            string[] candidateNames)
        {
            this.label = label;
            this.unit = unit;
            this.categories = categories;
            this.candidateNames = candidateNames;
        }

        internal void Start(int capacity)
        {
            Stop();
            if (samples == null || samples.Length != capacity)
                samples = new double[capacity];
            else
                Array.Clear(samples, 0, samples.Length);

            sampleCount = 0;
            sampleSum = 0.0;
            sampleMaximum = 0.0;
            SelectedName = null;
            IsSupported = false;

            for (int categoryIndex = 0; categoryIndex < categories.Length; categoryIndex++)
            {
                for (int nameIndex = 0; nameIndex < candidateNames.Length; nameIndex++)
                {
                    try
                    {
                        ProfilerRecorder candidate = ProfilerRecorder.StartNew(
                            categories[categoryIndex],
                            candidateNames[nameIndex],
                            1,
                            ProfilerRecorderOptions.Default);
                        if (candidate.Valid)
                        {
                            recorder = candidate;
                            hasRecorder = true;
                            IsSupported = true;
                            SelectedName = candidateNames[nameIndex];
                            return;
                        }

                        candidate.Dispose();
                    }
                    catch
                    {
                        // Counter availability is platform/build dependent.
                    }
                }
            }
        }

        internal void Sample()
        {
            if (!hasRecorder)
                return;

            try
            {
                if (recorder.Count <= 0)
                    return;

                double value = recorder.LastValue;
                if (unit == PortableRuntimeV2FrameWorkMetricUnit.Nanoseconds)
                    value /= 1000000.0;

                if (double.IsNaN(value) || double.IsInfinity(value) || value < 0.0)
                    return;

                if (sampleCount < samples.Length)
                    samples[sampleCount++] = value;
                sampleSum += value;
                if (value > sampleMaximum)
                    sampleMaximum = value;
            }
            catch
            {
                IsSupported = false;
            }
        }

        internal void Stop()
        {
            if (hasRecorder)
            {
                try
                {
                    recorder.Dispose();
                }
                catch
                {
                    IsSupported = false;
                }
            }

            hasRecorder = false;
        }

        internal string FormatSummary()
        {
            if (sampleCount == 0)
                return string.Format(
                    CultureInfo.InvariantCulture,
                    "metric.{0}=UNAVAILABLE supported:{1} source:{2}",
                    label,
                    IsSupported,
                    SelectedName ?? "UNAVAILABLE");

            Array.Sort(samples, 0, sampleCount);
            int p95Index = Math.Min(sampleCount - 1, (int)Math.Ceiling(sampleCount * 0.95) - 1);
            string unitText = unit == PortableRuntimeV2FrameWorkMetricUnit.Bytes
                ? "bytes"
                : unit == PortableRuntimeV2FrameWorkMetricUnit.Count
                    ? "count"
                    : "ms";
            return string.Format(
                CultureInfo.InvariantCulture,
                "metric.{0}=samples:{1},mean:{2:0.###}{3},p95:{4:0.###}{3},max:{5:0.###}{3},source:{6}",
                label,
                sampleCount,
                sampleSum / sampleCount,
                unitText,
                samples[p95Index],
                sampleMaximum,
                SelectedName ?? "UNAVAILABLE");
        }
    }
#endif

    /// <summary>
    /// Bounded frame-work recorder. It is explicitly armed for one
    /// warmup-plus-measurement window, stores no unbounded trace, and emits
    /// one compact summary at completion. A non-Development player must opt
    /// in at compile time with PORTABLE_RUNTIME_V2_FRAMEWORK_DIAGNOSTICS.
    /// </summary>
    public static class PortableRuntimeV2FrameWorkDiagnostics
    {
        public const string ReleaseEquivalentCompileDefine =
            "PORTABLE_RUNTIME_V2_FRAMEWORK_DIAGNOSTICS";

        public const string NoProfilerRecorderCompileDefine =
            "PORTABLE_RUNTIME_V2_FRAMEWORK_NO_PROFILER_RECORDER";

        public const string OverlayOnlyCompileDefine =
            "PORTABLE_RUNTIME_V2_FRAMEWORK_OVERLAY_ONLY";

        public const bool SourceOwnedDiagnosticsCompiled = true;

#if PORTABLE_RUNTIME_V2_FRAMEWORK_NO_PROFILER_RECORDER
        public const bool ProfilerRecorderMetricLayerCompiled = false;
        public const string ProfilerRecorderMetricLayerState = "DISABLED";
#else
        public const bool ProfilerRecorderMetricLayerCompiled = true;
        public const string ProfilerRecorderMetricLayerState = "ENABLED";
#endif

#if PORTABLE_RUNTIME_V2_FRAMEWORK_DIAGNOSTICS
        public const bool ReleaseEquivalentDiagnosticsCompiled = true;
#else
        public const bool ReleaseEquivalentDiagnosticsCompiled = false;
#endif

        public const int DefaultWarmupFrames = 180;
        public const int DefaultMeasuredFrames = 600;
        public const int MaximumWarmupFrames = 600;
        public const int MaximumMeasuredFrames = 1800;
        public const double MaximumCaptureSeconds = 180.0;

#if UNITY_EDITOR
        private const string RenderPerformanceOverlayMenuPath =
            "Daggerfall Tools/Portable Runtime V2/Diagnostics/Toggle Render Performance Overlay";
        private static bool renderPerformanceOverlayVisible = false;
#endif

        public static bool IsRenderPerformanceOverlayVisible
        {
            get
            {
#if UNITY_EDITOR
                return renderPerformanceOverlayVisible;
#else
                return true;
#endif
            }
        }

        /// <summary>
        /// Latest compact overlay text, backed by the same read-only samples
        /// shown in the Game View. Returns an unavailable message before the
        /// hidden diagnostic owner has initialized.
        /// </summary>
        public static string GetLiveRenderPerformanceSnapshot()
        {
            return PortableRuntimeV2FrameWorkDiagnosticsController.GetLiveRenderPerformanceSnapshot();
        }

        /// <summary>
        /// Selected ProfilerRecorder counter names/categories for the latest
        /// render-stat overlay session. Unsupported counters are reported as such.
        /// </summary>
        public static string GetLiveRenderPerformanceCounterSources()
        {
            return PortableRuntimeV2FrameWorkDiagnosticsController.GetLiveRenderPerformanceCounterSources();
        }

#if UNITY_EDITOR
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetRenderPerformanceOverlayVisibility()
        {
            renderPerformanceOverlayVisible = false;
        }

        public static void SetRenderPerformanceOverlayVisible(bool visible)
        {
            renderPerformanceOverlayVisible = visible;
        }

        [MenuItem(RenderPerformanceOverlayMenuPath)]
        private static void ToggleRenderPerformanceOverlay()
        {
            renderPerformanceOverlayVisible = !renderPerformanceOverlayVisible;
        }

        [MenuItem(RenderPerformanceOverlayMenuPath, true)]
        private static bool ValidateToggleRenderPerformanceOverlay()
        {
            Menu.SetChecked(RenderPerformanceOverlayMenuPath, renderPerformanceOverlayVisible);
            return Application.isPlaying;
        }
#endif

        private struct SubsystemAggregate
        {
            internal long Calls;
            internal long TimedCalls;
            internal long TotalTicks;
            internal long MaximumTicks;
            internal long EarlyReturnCalls;
            internal long MeaningfulWorkCalls;
            internal long ExpensiveOperationCalls;
        }

        private static readonly string[] subsystemNames =
        {
            "DaggerfallUnity.Update",
            "Input.Update",
            "GameManager.Update",
            "GameManager.FixedUpdate",
            "StreamingWorld.Update",
            "StreamingWorld.Terrain",
            "PlayerGPS.Update",
            "PlayerGPS.LateUpdate",
            "PlayerMotor.Update",
            "PlayerMotor.FixedUpdate",
            "PlayerEnterExit.Update",
            "Entity.Update",
            "Entity.FixedUpdate",
            "EntityEffects.Update",
            "EnemyAI.FixedUpdate",
            "MobilePerson.Update",
            "Billboard.Update",
            "BillboardBatch.Update",
            "WorldTime.Update",
            "Sky.Update",
            "Weather.Update",
            "UI.Update",
            "Location.Update",
            "Quest.Update",
            "Audio.Update",
            "CameraPresentation.Update",
        };

        private static readonly string[] operationNames =
        {
            "InputPolls",
            "InputActionQueries",
            "FixedUpdateSteps",
            "StreamingWorldUpdates",
            "StreamingTerrainTileIndexChecks",
            "TerrainDataUpdates",
            "TerrainNatureUpdates",
            "TerrainNatureSlices",
            "TerrainNatureCandidateCells",
            "TerrainLocationUpdates",
            "NearbyObjectRefreshes",
            "NearbyObjectEntries",
            "PlayerLocationRectChecks",
            "EntityUpdateCalls",
            "EntityFixedUpdateCalls",
            "BillboardBatchUpdates",
            "BillboardAnimationTicks",
            "BillboardApplyCalls",
            "BillboardItemsSubmitted",
            "PhysicsRaycasts",
            "PhysicsSphereCasts",
            "PhysicsCapsuleCasts",
            "QuestTicks",
            "SkyTexturePromotions",
            "RendererStateWrites",
            "CallbackReturnsEarly",
        };

        private static readonly SubsystemAggregate[] subsystemAggregates =
            new SubsystemAggregate[(int)PortableRuntimeV2FrameWorkSubsystem.Count];
        private static readonly long[] operationCounts =
            new long[(int)PortableRuntimeV2FrameWorkOperation.Count];
        private static readonly double[] frameSamples = new double[MaximumMeasuredFrames];
#if !PORTABLE_RUNTIME_V2_FRAMEWORK_NO_PROFILER_RECORDER
        private static readonly PortableRuntimeV2FrameWorkMetricAccumulator[] metrics =
            CreateMetrics();
#endif

        private static readonly string[] profilerRecorderMetricLabels =
        {
            "cpu.frame",
            "cpu.main",
            "cpu.render",
            "playerloop",
            "behaviour.update",
            "behaviour.fixed",
            "camera.render",
            "culling",
            "geometry.job",
            "batches",
            "setpass",
            "drawcalls",
            "triangles",
            "vertices",
            "gc.alloc",
        };

        private static PortableRuntimeV2FrameWorkCapturePhase phase;
        private static int warmupFrames;
        private static int measuredFrames;
        private static int warmupFrameCount;
        private static int measuredFrameCount;
        private static int frameSampleCount;
        private static long armTicks;
        private static long measurementStartTicks;
        private static long frameStartTicks;
        private static long managedAllocationStart;
        private static bool frameOpen;
        private static bool timedOut;
        private static string armReason;
        private static string lastReport;
#if UNITY_EDITOR
        private static bool automaticCaptureSuppressed;
#endif
        private static int fixedStepsThisFrame;
        private static long fixedStepTotal;
        private static int framesWithFixedSteps;
        private static int framesWithMultipleFixedSteps;
        private static int maximumFixedStepsPerFrame;
        private static long totalManagedAllocationBytes;
        private static long maximumManagedAllocationBytes;
        private static int stationaryFrames;
        private static int exteriorFrames;
        private static int unsettledFrames;
        private static int insideFrames;
        private static int movedFrames;

        internal static PortableRuntimeV2FrameWorkCapturePhase Phase
        {
            get { return phase; }
        }

        public static bool IsCapturing
        {
            get
            {
                return phase == PortableRuntimeV2FrameWorkCapturePhase.Warmup ||
                    phase == PortableRuntimeV2FrameWorkCapturePhase.Measuring;
            }
        }

        public static bool IsInactive
        {
            get { return phase == PortableRuntimeV2FrameWorkCapturePhase.Inactive; }
        }

        public static bool IsMeasuring
        {
            get { return phase == PortableRuntimeV2FrameWorkCapturePhase.Measuring; }
        }

#if UNITY_EDITOR
        public static bool AutomaticCaptureSuppressed
        {
            get { return automaticCaptureSuppressed; }
            set { automaticCaptureSuppressed = value; }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetAutomaticCaptureSuppression()
        {
            automaticCaptureSuppressed = false;
        }
#endif

        public static string LastReport
        {
            get { return lastReport; }
        }

        public static bool Arm(
            int requestedWarmupFrames = DefaultWarmupFrames,
            int requestedMeasuredFrames = DefaultMeasuredFrames,
            string reason = "manual")
        {
            return ArmCapture(
                requestedWarmupFrames,
                requestedMeasuredFrames,
                reason,
                false);
        }

        /// <summary>
        /// Starts a capture owned by the guarded Editor-only RMB A/B/A
        /// controller while automatic and unrelated capture arms are held.
        /// </summary>
#if UNITY_EDITOR
        public static bool ArmGuardedAbaCapture(
            int requestedWarmupFrames = DefaultWarmupFrames,
            int requestedMeasuredFrames = DefaultMeasuredFrames,
            string reason = "guarded-rmb-aba")
        {
            return ArmCapture(
                requestedWarmupFrames,
                requestedMeasuredFrames,
                reason,
                true);
        }
#endif

        internal static bool IsCaptureArmAllowed(
            bool captureSuppressionActive,
            bool guardedAbaOwner)
        {
            return !captureSuppressionActive || guardedAbaOwner;
        }

        private static bool ArmCapture(
            int requestedWarmupFrames,
            int requestedMeasuredFrames,
            string reason,
            bool guardedAbaOwner)
        {
            if (!PortableRuntimeV2Config.FrameWorkInstrumentationEnabled || IsCapturing)
                return false;

#if UNITY_EDITOR
            if (!IsCaptureArmAllowed(
                    AutomaticCaptureSuppressed,
                    guardedAbaOwner))
            {
                return false;
            }
#endif

            warmupFrames = ClampWarmupFrames(requestedWarmupFrames);
            measuredFrames = ClampMeasuredFrames(requestedMeasuredFrames);
            ResetMeasurementState();
            phase = PortableRuntimeV2FrameWorkCapturePhase.Warmup;
            armTicks = Stopwatch.GetTimestamp();
            armReason = reason ?? "unspecified";
#if !PORTABLE_RUNTIME_V2_FRAMEWORK_NO_PROFILER_RECORDER
            for (int i = 0; i < metrics.Length; i++)
                metrics[i].Start(measuredFrames);
#endif
            return true;
        }

        public static void Cancel(string reason)
        {
            if (!IsCapturing)
                return;

            phase = PortableRuntimeV2FrameWorkCapturePhase.Aborted;
            armReason = reason ?? "cancelled";
#if !PORTABLE_RUNTIME_V2_FRAMEWORK_NO_PROFILER_RECORDER
            for (int i = 0; i < metrics.Length; i++)
                metrics[i].Stop();
#endif
            lastReport = BuildReport();
            Debug.Log(lastReport);
        }

        internal static void OnFrameStart()
        {
            if (!IsCapturing)
                return;

            frameOpen = true;
            frameStartTicks = Stopwatch.GetTimestamp();
            managedAllocationStart = GC.GetAllocatedBytesForCurrentThread();
        }

        internal static void OnFrameEnd()
        {
            if (!IsCapturing || !frameOpen)
                return;

            long nowTicks = Stopwatch.GetTimestamp();
            if (phase == PortableRuntimeV2FrameWorkCapturePhase.Warmup)
            {
                warmupFrameCount++;
                if (warmupFrameCount >= warmupFrames)
                {
                    phase = PortableRuntimeV2FrameWorkCapturePhase.Measuring;
                    measurementStartTicks = nowTicks;
                    measuredFrameCount = 0;
                    frameSampleCount = 0;
                    fixedStepTotal = 0;
                    framesWithFixedSteps = 0;
                    framesWithMultipleFixedSteps = 0;
                    maximumFixedStepsPerFrame = 0;
                    totalManagedAllocationBytes = 0;
                    maximumManagedAllocationBytes = 0;
                    stationaryFrames = 0;
                    exteriorFrames = 0;
                    unsettledFrames = 0;
                    insideFrames = 0;
                    movedFrames = 0;
                }

                frameOpen = false;
                fixedStepsThisFrame = 0;
                return;
            }

            double frameMilliseconds = Time.unscaledDeltaTime * 1000.0;
            if (double.IsNaN(frameMilliseconds) ||
                double.IsInfinity(frameMilliseconds) ||
                frameMilliseconds <= 0.0)
            {
                frameMilliseconds = TicksToMilliseconds(nowTicks - frameStartTicks);
            }

            if (frameSampleCount < frameSamples.Length)
                frameSamples[frameSampleCount++] = frameMilliseconds;
            measuredFrameCount++;

            long managedAllocationEnd = GC.GetAllocatedBytesForCurrentThread();
            long managedAllocationDelta = Math.Max(0L, managedAllocationEnd - managedAllocationStart);
            totalManagedAllocationBytes += managedAllocationDelta;
            maximumManagedAllocationBytes = Math.Max(
                maximumManagedAllocationBytes,
                managedAllocationDelta);

            if (fixedStepsThisFrame > 0)
                framesWithFixedSteps++;
            if (fixedStepsThisFrame > 1)
                framesWithMultipleFixedSteps++;
            maximumFixedStepsPerFrame = Math.Max(
                maximumFixedStepsPerFrame,
                fixedStepsThisFrame);
            fixedStepTotal += fixedStepsThisFrame;

#if !PORTABLE_RUNTIME_V2_FRAMEWORK_NO_PROFILER_RECORDER
            for (int i = 0; i < metrics.Length; i++)
                metrics[i].Sample();
#endif

            frameOpen = false;
            fixedStepsThisFrame = 0;
            if (measuredFrameCount >= measuredFrames ||
                TicksToSeconds(nowTicks - measurementStartTicks) >= MaximumCaptureSeconds)
            {
                timedOut = measuredFrameCount < measuredFrames;
                phase = PortableRuntimeV2FrameWorkCapturePhase.Complete;
#if !PORTABLE_RUNTIME_V2_FRAMEWORK_NO_PROFILER_RECORDER
                for (int i = 0; i < metrics.Length; i++)
                    metrics[i].Stop();
#endif
                lastReport = BuildReport();
                Debug.Log(lastReport);
            }
        }

        internal static PortableRuntimeV2FrameWorkTimingScope BeginScope(
            PortableRuntimeV2FrameWorkSubsystem subsystem)
        {
            if (!IsCapturing || phase != PortableRuntimeV2FrameWorkCapturePhase.Measuring)
            {
                return new PortableRuntimeV2FrameWorkTimingScope(
                    subsystem,
                    0,
                    false);
            }

            ValidateSubsystem(subsystem);
            SubsystemAggregate aggregate = subsystemAggregates[(int)subsystem];
            aggregate.Calls++;
            aggregate.TimedCalls++;
            subsystemAggregates[(int)subsystem] = aggregate;
            return new PortableRuntimeV2FrameWorkTimingScope(
                subsystem,
                Stopwatch.GetTimestamp(),
                true);
        }

        internal static void RecordCallback(PortableRuntimeV2FrameWorkSubsystem subsystem)
        {
            if (!IsCapturing || phase != PortableRuntimeV2FrameWorkCapturePhase.Measuring)
                return;

            ValidateSubsystem(subsystem);
            SubsystemAggregate aggregate = subsystemAggregates[(int)subsystem];
            aggregate.Calls++;
            subsystemAggregates[(int)subsystem] = aggregate;
        }

        internal static void RecordCallbackEarlyReturn(
            PortableRuntimeV2FrameWorkSubsystem subsystem)
        {
            if (!IsCapturing || phase != PortableRuntimeV2FrameWorkCapturePhase.Measuring)
                return;

            ValidateSubsystem(subsystem);
            SubsystemAggregate aggregate = subsystemAggregates[(int)subsystem];
            aggregate.EarlyReturnCalls++;
            subsystemAggregates[(int)subsystem] = aggregate;
            operationCounts[(int)PortableRuntimeV2FrameWorkOperation.CallbackReturnsEarly]++;
        }

        internal static void RecordMeaningfulWork(
            PortableRuntimeV2FrameWorkSubsystem subsystem)
        {
            if (!IsCapturing || phase != PortableRuntimeV2FrameWorkCapturePhase.Measuring)
                return;

            ValidateSubsystem(subsystem);
            SubsystemAggregate aggregate = subsystemAggregates[(int)subsystem];
            aggregate.MeaningfulWorkCalls++;
            subsystemAggregates[(int)subsystem] = aggregate;
        }

        internal static void RecordExpensiveOperation(
            PortableRuntimeV2FrameWorkSubsystem subsystem,
            long amount = 1)
        {
            if (!IsCapturing || phase != PortableRuntimeV2FrameWorkCapturePhase.Measuring || amount <= 0)
                return;

            ValidateSubsystem(subsystem);
            SubsystemAggregate aggregate = subsystemAggregates[(int)subsystem];
            aggregate.ExpensiveOperationCalls += amount;
            subsystemAggregates[(int)subsystem] = aggregate;
        }

        internal static void RecordScopeEarlyReturn()
        {
            RecordOperation(PortableRuntimeV2FrameWorkOperation.CallbackReturnsEarly);
        }

        internal static void RecordOperation(
            PortableRuntimeV2FrameWorkOperation operation,
            long amount = 1)
        {
            if (!IsCapturing || phase != PortableRuntimeV2FrameWorkCapturePhase.Measuring || amount <= 0)
                return;

            ValidateOperation(operation);
            operationCounts[(int)operation] += amount;
        }

        internal static void RecordFixedUpdateStep()
        {
            if (!IsCapturing)
                return;

            fixedStepsThisFrame++;
            if (phase == PortableRuntimeV2FrameWorkCapturePhase.Measuring)
                RecordOperation(PortableRuntimeV2FrameWorkOperation.FixedUpdateSteps);
        }

        internal static void RecordQualificationState(
            bool stationary,
            bool exterior,
            bool settled)
        {
            if (!IsCapturing || phase != PortableRuntimeV2FrameWorkCapturePhase.Measuring)
                return;

            if (stationary)
                stationaryFrames++;
            else
                movedFrames++;
            if (exterior)
                exteriorFrames++;
            else
                insideFrames++;
            if (!settled)
                unsettledFrames++;
        }

        public static int ClampWarmupFrames(int value)
        {
            return Math.Max(1, Math.Min(MaximumWarmupFrames, value));
        }

        public static int ClampMeasuredFrames(int value)
        {
            return Math.Max(1, Math.Min(MaximumMeasuredFrames, value));
        }

        public static double ComputePerSecond(long count, double elapsedSeconds)
        {
            return elapsedSeconds > 0.0 ? count / elapsedSeconds : 0.0;
        }

        public static void ResetForTests()
        {
#if !PORTABLE_RUNTIME_V2_FRAMEWORK_NO_PROFILER_RECORDER
            for (int i = 0; i < metrics.Length; i++)
                metrics[i].Stop();
#endif
            phase = PortableRuntimeV2FrameWorkCapturePhase.Inactive;
            lastReport = null;
            ResetMeasurementState();
        }

#if !PORTABLE_RUNTIME_V2_FRAMEWORK_NO_PROFILER_RECORDER
        private static PortableRuntimeV2FrameWorkMetricAccumulator[] CreateMetrics()
        {
            ProfilerCategory[] internalCategory = { ProfilerCategory.Internal };
            ProfilerCategory[] renderCategories =
                { ProfilerCategory.Render, ProfilerCategory.Internal };
            ProfilerCategory[] memoryCategories =
                { ProfilerCategory.Memory, ProfilerCategory.Internal };
            return new[]
            {
                new PortableRuntimeV2FrameWorkMetricAccumulator(
                    "cpu.frame", PortableRuntimeV2FrameWorkMetricUnit.Nanoseconds,
                    internalCategory, new[] { "CPU Frame Time", "CPU Total Frame Time" }),
                new PortableRuntimeV2FrameWorkMetricAccumulator(
                    "cpu.main", PortableRuntimeV2FrameWorkMetricUnit.Nanoseconds,
                    internalCategory, new[] { "CPU Main Thread Frame Time", "Main Thread" }),
                new PortableRuntimeV2FrameWorkMetricAccumulator(
                    "cpu.render", PortableRuntimeV2FrameWorkMetricUnit.Nanoseconds,
                    internalCategory, new[] { "CPU Render Thread Frame Time", "Render Thread" }),
                new PortableRuntimeV2FrameWorkMetricAccumulator(
                    "playerloop", PortableRuntimeV2FrameWorkMetricUnit.Nanoseconds,
                    internalCategory, new[] { "PlayerLoop" }),
                new PortableRuntimeV2FrameWorkMetricAccumulator(
                    "behaviour.update", PortableRuntimeV2FrameWorkMetricUnit.Nanoseconds,
                    internalCategory, new[] { "BehaviourUpdate" }),
                new PortableRuntimeV2FrameWorkMetricAccumulator(
                    "behaviour.fixed", PortableRuntimeV2FrameWorkMetricUnit.Nanoseconds,
                    internalCategory, new[] { "BehaviourFixedUpdate" }),
                new PortableRuntimeV2FrameWorkMetricAccumulator(
                    "camera.render", PortableRuntimeV2FrameWorkMetricUnit.Nanoseconds,
                    internalCategory, new[] { "Camera.Render" }),
                new PortableRuntimeV2FrameWorkMetricAccumulator(
                    "culling", PortableRuntimeV2FrameWorkMetricUnit.Nanoseconds,
                    internalCategory, new[] { "Culling" }),
                new PortableRuntimeV2FrameWorkMetricAccumulator(
                    "geometry.job", PortableRuntimeV2FrameWorkMetricUnit.Nanoseconds,
                    internalCategory, new[] { "Batch.ProcessGeometryJob" }),
                new PortableRuntimeV2FrameWorkMetricAccumulator(
                    "batches", PortableRuntimeV2FrameWorkMetricUnit.Count,
                    renderCategories, new[] { "Batches Count", "Batches" }),
                new PortableRuntimeV2FrameWorkMetricAccumulator(
                    "setpass", PortableRuntimeV2FrameWorkMetricUnit.Count,
                    renderCategories, new[] { "SetPass Calls", "SetPass Calls Count" }),
                new PortableRuntimeV2FrameWorkMetricAccumulator(
                    "drawcalls", PortableRuntimeV2FrameWorkMetricUnit.Count,
                    renderCategories, new[] { "Draw Calls", "Draw Calls Count" }),
                new PortableRuntimeV2FrameWorkMetricAccumulator(
                    "triangles", PortableRuntimeV2FrameWorkMetricUnit.Count,
                    renderCategories, new[] { "Triangles", "Triangles Count" }),
                new PortableRuntimeV2FrameWorkMetricAccumulator(
                    "vertices", PortableRuntimeV2FrameWorkMetricUnit.Count,
                    renderCategories, new[] { "Vertices", "Vertices Count" }),
                new PortableRuntimeV2FrameWorkMetricAccumulator(
                    "gc.alloc", PortableRuntimeV2FrameWorkMetricUnit.Bytes,
                    memoryCategories, new[] { "GC Allocated In Frame" }),
            };
        }
#endif

        private static void AppendProfilerRecorderMetricSummary(StringBuilder report)
        {
#if PORTABLE_RUNTIME_V2_FRAMEWORK_NO_PROFILER_RECORDER
            report.AppendFormat(
                CultureInfo.InvariantCulture,
                "metrics.profilerRecorderLayer=state:{0},source:{1}{2}",
                ProfilerRecorderMetricLayerState,
                NoProfilerRecorderCompileDefine,
                Environment.NewLine);
            for (int i = 0; i < profilerRecorderMetricLabels.Length; i++)
            {
                report.AppendFormat(
                    CultureInfo.InvariantCulture,
                    "metric.{0}=UNAVAILABLE state:DISABLED source:{1}{2}",
                    profilerRecorderMetricLabels[i],
                    NoProfilerRecorderCompileDefine,
                    Environment.NewLine);
            }
#else
            for (int i = 0; i < metrics.Length; i++)
                report.AppendLine(metrics[i].FormatSummary());
#endif
        }

        private static string BuildReport()
        {
            long reportTicks = Stopwatch.GetTimestamp();
            long elapsedStartTicks = measurementStartTicks != 0
                ? measurementStartTicks
                : armTicks;
            double elapsedSeconds = TicksToSeconds(reportTicks - elapsedStartTicks);
            if (elapsedSeconds <= 0.0)
                elapsedSeconds = measuredFrameCount > 0
                    ? SumFrameMilliseconds() / 1000.0
                    : 0.0;

            Array.Sort(frameSamples, 0, frameSampleCount);
            double p95Frame = frameSampleCount > 0
                ? frameSamples[Math.Min(
                    frameSampleCount - 1,
                    (int)Math.Ceiling(frameSampleCount * 0.95) - 1)]
                : 0.0;
            double meanFrame = frameSampleCount > 0
                ? SumFrameMilliseconds() / frameSampleCount
                : 0.0;

            StringBuilder report = new StringBuilder(8192);
            report.AppendLine("PORTABLE_RUNTIME_V2_FRAME_WORK_PROFILE");
            report.AppendFormat(
                CultureInfo.InvariantCulture,
                "phase={0} reason={1} timedOut={2}{3}",
                phase,
                armReason ?? "none",
                timedOut,
                Environment.NewLine);
            report.AppendFormat(
                CultureInfo.InvariantCulture,
                "frames.warmup={0}/{1} measured={2}/{3} elapsedSeconds={4:0.###}{5}",
                warmupFrameCount,
                warmupFrames,
                measuredFrameCount,
                measuredFrames,
                elapsedSeconds,
                Environment.NewLine);
            report.AppendFormat(
                CultureInfo.InvariantCulture,
                "frame.meanMs={0:0.###} p95Ms={1:0.###} maxMs={2:0.###} derivedFps={3:0.###}{4}",
                meanFrame,
                p95Frame,
                frameSampleCount > 0 ? frameSamples[frameSampleCount - 1] : 0.0,
                meanFrame > 0.0 ? 1000.0 / meanFrame : 0.0,
                Environment.NewLine);
            report.AppendFormat(
                CultureInfo.InvariantCulture,
                "fixed.stepsTotal={0} meanPerFrame={1:0.###} framesWithZero={2} framesWithOne={3} framesWithTwoOrMore={4} framesWithFixed={5} framesWithMultiple={6} maxPerFrame={7}{8}",
                fixedStepTotal,
                measuredFrameCount > 0 ? (double)fixedStepTotal / measuredFrameCount : 0.0,
                Math.Max(0, measuredFrameCount - framesWithFixedSteps),
                Math.Max(0, framesWithFixedSteps - framesWithMultipleFixedSteps),
                framesWithMultipleFixedSteps,
                framesWithFixedSteps,
                framesWithMultipleFixedSteps,
                maximumFixedStepsPerFrame,
                Environment.NewLine);
            report.AppendFormat(
                CultureInfo.InvariantCulture,
                "managed.allocCurrentThread.meanBytes={0:0.###} maxBytes={1}{2}",
                measuredFrameCount > 0 ? (double)totalManagedAllocationBytes / measuredFrameCount : 0.0,
                maximumManagedAllocationBytes,
                Environment.NewLine);
            report.AppendFormat(
                CultureInfo.InvariantCulture,
                "qualification.stationary={0} exterior={1} inside={2} unsettled={3} moved={4}{5}",
                stationaryFrames,
                exteriorFrames,
                insideFrames,
                unsettledFrames,
                movedFrames,
                Environment.NewLine);

            for (int i = 0; i < subsystemAggregates.Length; i++)
            {
                SubsystemAggregate aggregate = subsystemAggregates[i];
                if (aggregate.Calls == 0)
                    continue;
                report.AppendFormat(
                    CultureInfo.InvariantCulture,
                    "subsystem.{0}=calls:{1},timedCalls:{2},earlyReturns:{3},meaningfulWork:{4},expensiveOperations:{5},meanMs:{6},maxMs:{7},callsPerSecond:{8:0.###}{9}",
                    subsystemNames[i],
                    aggregate.Calls,
                    aggregate.TimedCalls,
                    aggregate.EarlyReturnCalls,
                    aggregate.MeaningfulWorkCalls,
                    aggregate.ExpensiveOperationCalls,
                    aggregate.TimedCalls > 0
                        ? (aggregate.TotalTicks * 1000.0 / Stopwatch.Frequency / aggregate.TimedCalls).ToString("0.###", CultureInfo.InvariantCulture)
                        : "UNAVAILABLE",
                    aggregate.TimedCalls > 0
                        ? (aggregate.MaximumTicks * 1000.0 / Stopwatch.Frequency).ToString("0.###", CultureInfo.InvariantCulture)
                        : "UNAVAILABLE",
                    ComputePerSecond(aggregate.Calls, elapsedSeconds),
                    Environment.NewLine);
            }

            for (int i = 0; i < operationCounts.Length; i++)
            {
                long count = operationCounts[i];
                report.AppendFormat(
                    CultureInfo.InvariantCulture,
                    "operation.{0}=count:{1},perFrame:{2:0.###},perSecond:{3:0.###}{4}",
                    operationNames[i],
                    count,
                    measuredFrameCount > 0 ? (double)count / measuredFrameCount : 0.0,
                    ComputePerSecond(count, elapsedSeconds),
                    Environment.NewLine);
            }

            AppendProfilerRecorderMetricSummary(report);

            return report.ToString();
        }

        internal static void EndScope(
            PortableRuntimeV2FrameWorkSubsystem subsystem,
            long startTicks)
        {
            if (!IsCapturing || phase != PortableRuntimeV2FrameWorkCapturePhase.Measuring)
                return;

            long elapsedTicks = Math.Max(0L, Stopwatch.GetTimestamp() - startTicks);
            SubsystemAggregate aggregate = subsystemAggregates[(int)subsystem];
            aggregate.TotalTicks += elapsedTicks;
            aggregate.MaximumTicks = Math.Max(aggregate.MaximumTicks, elapsedTicks);
            subsystemAggregates[(int)subsystem] = aggregate;
        }

        private static void ResetMeasurementState()
        {
            warmupFrameCount = 0;
            measuredFrameCount = 0;
            frameSampleCount = 0;
            armTicks = 0;
            measurementStartTicks = 0;
            frameStartTicks = 0;
            managedAllocationStart = 0;
            frameOpen = false;
            timedOut = false;
            fixedStepsThisFrame = 0;
            fixedStepTotal = 0;
            framesWithFixedSteps = 0;
            framesWithMultipleFixedSteps = 0;
            maximumFixedStepsPerFrame = 0;
            totalManagedAllocationBytes = 0;
            maximumManagedAllocationBytes = 0;
            stationaryFrames = 0;
            exteriorFrames = 0;
            unsettledFrames = 0;
            insideFrames = 0;
            movedFrames = 0;
            Array.Clear(subsystemAggregates, 0, subsystemAggregates.Length);
            Array.Clear(operationCounts, 0, operationCounts.Length);
            Array.Clear(frameSamples, 0, frameSamples.Length);
        }

        private static double SumFrameMilliseconds()
        {
            double sum = 0.0;
            for (int i = 0; i < frameSampleCount; i++)
                sum += frameSamples[i];
            return sum;
        }

        private static double TicksToMilliseconds(long ticks)
        {
            return ticks * 1000.0 / Stopwatch.Frequency;
        }

        private static double TicksToSeconds(long ticks)
        {
            return ticks / (double)Stopwatch.Frequency;
        }

        private static void ValidateSubsystem(PortableRuntimeV2FrameWorkSubsystem subsystem)
        {
            if ((int)subsystem < 0 || (int)subsystem >= subsystemAggregates.Length)
                throw new ArgumentOutOfRangeException("subsystem");
        }

        private static void ValidateOperation(PortableRuntimeV2FrameWorkOperation operation)
        {
            if ((int)operation < 0 || (int)operation >= operationCounts.Length)
                throw new ArgumentOutOfRangeException("operation");
        }
    }

    [DisallowMultipleComponent]
    [AddComponentMenu("")]
    internal sealed class PortableRuntimeV2FrameWorkDiagnosticsOwner : MonoBehaviour
    {
        private const float AutoArmStationarySeconds = 8.0f;
        private const float StationaryDistanceSquared = 0.0001f;
        private const int FrameTimeWindowCapacity = 30;
        private const float OverlayRefreshSeconds = 1.0f;

#if !PORTABLE_RUNTIME_V2_FRAMEWORK_NO_PROFILER_RECORDER
        private struct LiveRenderCounter
        {
            private ProfilerRecorder recorder;
            private bool hasRecorder;

            internal string SelectedCategory { get; private set; }
            internal string SelectedName { get; private set; }

            internal void Start(string[] candidateNames)
            {
                Dispose();
                SelectedCategory = null;
                SelectedName = null;

                ProfilerCategory[] categories =
                    { ProfilerCategory.Render, ProfilerCategory.Internal };
                for (int categoryIndex = 0; categoryIndex < categories.Length; categoryIndex++)
                {
                    for (int nameIndex = 0; nameIndex < candidateNames.Length; nameIndex++)
                    {
                        try
                        {
                            ProfilerRecorder candidate = ProfilerRecorder.StartNew(
                                categories[categoryIndex],
                                candidateNames[nameIndex],
                                1,
                                ProfilerRecorderOptions.Default);
                            if (candidate.Valid)
                            {
                                recorder = candidate;
                                hasRecorder = true;
                                SelectedCategory = categoryIndex == 0 ? "Render" : "Internal";
                                SelectedName = candidateNames[nameIndex];
                                return;
                            }

                            candidate.Dispose();
                        }
                        catch
                        {
                            // Counter availability varies by Unity version and build target.
                        }
                    }
                }
            }

            internal bool TryGetLastValue(out long value)
            {
                value = 0;
                if (!hasRecorder)
                    return false;

                try
                {
                    if (!recorder.Valid || recorder.Count <= 0)
                        return false;

                    value = recorder.LastValue;
                    return value >= 0;
                }
                catch
                {
                    return false;
                }
            }

            internal void Dispose()
            {
                if (!hasRecorder)
                    return;

                try
                {
                    recorder.Dispose();
                }
                catch
                {
                    // Disposal must not interfere with Editor Play Mode teardown.
                }

                hasRecorder = false;
            }

            internal string SourceText
            {
                get
                {
                    return hasRecorder
                        ? SelectedCategory + "/" + SelectedName
                        : "UNAVAILABLE";
                }
            }
        }
#endif

        private float stationarySeconds;
        private Vector3 lastObservedPosition;
        private int lastObservedMapPixelX;
        private int lastObservedMapPixelY;
        private bool hasObservedPosition;
        private bool autoArmAttempted;
        private bool terminalRearmPrepared;
        private readonly float[] frameTimeWindow = new float[FrameTimeWindowCapacity];
        private readonly StringBuilder overlayBuilder = new StringBuilder(320);
        private readonly GUIContent overlayContent = new GUIContent();
        private GUIStyle overlayStyle;
        private GUIStyle overlayShadowStyle;
        private string liveRenderPerformanceSnapshot = "Render counters pending";
        private string liveRenderPerformanceCounterSources = "UNAVAILABLE";
        private float frameTimeWindowSum;
        private int frameTimeWindowCount;
        private int frameTimeWindowIndex;
        private float nextOverlayRefreshTime;
        private bool hasFpsSample;
        private double framesPerSecond;
        private double frameMilliseconds;
        private bool enableTextureArraysAvailable;
        private bool enableTextureArrays;
        private bool supports2DArrayTextures;
        private int residentExteriorTargets;
        private int arrayAppliedTargets;
        private int stockOrFallbackTargets;
        private bool drawCallsAvailable;
        private bool batchesAvailable;
        private bool setPassAvailable;
        private bool trianglesAvailable;
        private bool verticesAvailable;
        private long drawCalls;
        private long batches;
        private long setPassCalls;
        private long triangles;
        private long vertices;
        private static int perfLogState = -1;
        private float nextPerfLogTime;
        private const float PerfLogSeconds = 5f;

        private static bool PerfLogEnabled
        {
            get
            {
                if (perfLogState < 0)
                    perfLogState = System.Environment.GetEnvironmentVariable("DFU_PERF_LOG") == "1" ? 1 : 0;
                return perfLogState == 1;
            }
        }
#if !PORTABLE_RUNTIME_V2_FRAMEWORK_NO_PROFILER_RECORDER
        private LiveRenderCounter drawCallsCounter;
        private LiveRenderCounter batchesCounter;
        private LiveRenderCounter setPassCounter;
        private LiveRenderCounter trianglesCounter;
        private LiveRenderCounter verticesCounter;
#endif

        private void Awake()
        {
            DontDestroyOnLoad(gameObject);
        }

        private void OnEnable()
        {
#if !PORTABLE_RUNTIME_V2_FRAMEWORK_NO_PROFILER_RECORDER
            drawCallsCounter.Start(new[] { "Draw Calls", "Draw Calls Count" });
            batchesCounter.Start(new[] { "Batches Count", "Batches" });
            setPassCounter.Start(new[] { "SetPass Calls", "SetPass Calls Count" });
            trianglesCounter.Start(new[] { "Triangles", "Triangles Count" });
            verticesCounter.Start(new[] { "Vertices", "Vertices Count" });
#endif
            UpdateCounterSources();
            RefreshArrayPresentationState();
            RebuildRenderPerformanceSnapshot();
        }

        private void OnDisable()
        {
#if !PORTABLE_RUNTIME_V2_FRAMEWORK_NO_PROFILER_RECORDER
            drawCallsCounter.Dispose();
            batchesCounter.Dispose();
            setPassCounter.Dispose();
            trianglesCounter.Dispose();
            verticesCounter.Dispose();
#endif
        }

        private void OnDestroy()
        {
            PortableRuntimeV2FrameWorkDiagnosticsController.ClearOwner(this);
        }

        private void Update()
        {
#if !PORTABLE_RUNTIME_V2_FRAMEWORK_OVERLAY_ONLY
            PortableRuntimeV2FrameWorkDiagnostics.OnFrameStart();
#endif
            SampleFrameTime();
#if !PORTABLE_RUNTIME_V2_FRAMEWORK_NO_PROFILER_RECORDER
            SampleRenderCounters();
#endif
            if (Time.unscaledTime >= nextOverlayRefreshTime)
            {
                nextOverlayRefreshTime = Time.unscaledTime + OverlayRefreshSeconds;
                RefreshArrayPresentationState();
                RebuildRenderPerformanceSnapshot();
            }

            // Lab only: the same counters the overlay draws, written to the log
            // so a long session can be analysed without a person reading pixels.
            if (PerfLogEnabled && Time.unscaledTime >= nextPerfLogTime)
            {
                nextPerfLogTime = Time.unscaledTime + PerfLogSeconds;
                Debug.Log("[PRV2 PERF] t=" +
                    Time.realtimeSinceStartup.ToString("F1", CultureInfo.InvariantCulture) +
                    " frame=" + Time.frameCount.ToString(CultureInfo.InvariantCulture) +
                    " draw=" + drawCalls.ToString(CultureInfo.InvariantCulture) +
                    " batches=" + batches.ToString(CultureInfo.InvariantCulture) +
                    " setPass=" + setPassCalls.ToString(CultureInfo.InvariantCulture) +
                    " tris=" + triangles.ToString(CultureInfo.InvariantCulture) +
                    " verts=" + vertices.ToString(CultureInfo.InvariantCulture) +
                    " owners=" + PortableRuntimeV2RdbArrayPageResourceCache.ActiveOwnerCount
                        .ToString(CultureInfo.InvariantCulture) +
                    " fps=" + framesPerSecond.ToString("F1", CultureInfo.InvariantCulture));
            }

#if !PORTABLE_RUNTIME_V2_FRAMEWORK_OVERLAY_ONLY
            PortableRuntimeV2FrameWorkCapturePhase currentPhase =
                PortableRuntimeV2FrameWorkDiagnostics.Phase;
            bool terminalPhase =
                currentPhase == PortableRuntimeV2FrameWorkCapturePhase.Complete ||
                currentPhase == PortableRuntimeV2FrameWorkCapturePhase.Aborted;
            if (terminalPhase)
            {
                if (!terminalRearmPrepared)
                {
                    terminalRearmPrepared = true;
                    stationarySeconds = 0.0f;
                    hasObservedPosition = false;
                    autoArmAttempted = false;
                }
            }
            else
                terminalRearmPrepared = false;

            if (PortableRuntimeV2FrameWorkDiagnostics.IsCapturing || autoArmAttempted)
                return;

            if (!terminalPhase && !PortableRuntimeV2FrameWorkDiagnostics.IsInactive)
                return;

#if UNITY_EDITOR
            if (PortableRuntimeV2FrameWorkDiagnostics.AutomaticCaptureSuppressed)
            {
                stationarySeconds = 0.0f;
                hasObservedPosition = false;
                return;
            }
#endif

            if (Input.GetKeyDown(KeyCode.F6))
            {
                autoArmAttempted = true;
                if (PortableRuntimeV2FrameWorkDiagnostics.Arm(
                        reason: "F6-manual"))
                {
                    PortableRuntimeV2VisibilityDiagnosticSnapshot.CaptureAndLog(
                        "F6-manual");
                    terminalRearmPrepared = false;
                }
                return;
            }

            Vector3 position;
            int mapPixelX;
            int mapPixelY;
            bool settled;
            bool exterior;
            if (!TryGetProfileState(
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

            if (stationarySeconds >= AutoArmStationarySeconds)
            {
                autoArmAttempted = true;
                if (PortableRuntimeV2FrameWorkDiagnostics.Arm(
                        reason: "auto-stationary-exterior"))
                {
                    PortableRuntimeV2VisibilityDiagnosticSnapshot.CaptureAndLog(
                        "auto-stationary-exterior");
                    terminalRearmPrepared = false;
                }
            }
#endif
        }

#if !PORTABLE_RUNTIME_V2_FRAMEWORK_OVERLAY_ONLY
        private void LateUpdate()
        {
            if (PortableRuntimeV2FrameWorkDiagnostics.IsCapturing)
            {
                Vector3 position;
                int mapPixelX;
                int mapPixelY;
                bool settled;
                bool exterior;
                if (TryGetProfileState(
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
                    PortableRuntimeV2FrameWorkDiagnostics.RecordQualificationState(
                        stationary,
                        exterior,
                        settled);
                    lastObservedPosition = position;
                    lastObservedMapPixelX = mapPixelX;
                    lastObservedMapPixelY = mapPixelY;
                    hasObservedPosition = true;
                }
            }

            PortableRuntimeV2FrameWorkDiagnostics.OnFrameEnd();
        }
#endif

        private void OnGUI()
        {
            if (!Application.isPlaying ||
                !PortableRuntimeV2FrameWorkDiagnostics.IsRenderPerformanceOverlayVisible)
            {
                return;
            }

            GUI.depth = -490;
            if (overlayStyle == null)
            {
                overlayStyle = new GUIStyle(GUI.skin.label);
                overlayStyle.fontSize = 14;
                overlayStyle.fontStyle = FontStyle.Bold;
                overlayStyle.alignment = TextAnchor.UpperLeft;
                overlayStyle.wordWrap = false;
                overlayStyle.normal.textColor = Color.white;
                overlayShadowStyle = new GUIStyle(overlayStyle);
                overlayShadowStyle.normal.textColor = Color.black;
            }

            overlayContent.text = liveRenderPerformanceSnapshot;
            Rect panelRect = new Rect(8f, 8f, Mathf.Max(1f, Screen.width - 16f), 164f);
            Rect textRect = new Rect(
                panelRect.x + 10f,
                panelRect.y + 7f,
                Mathf.Max(1f, panelRect.width - 20f),
                panelRect.height - 14f);
            Color previousColor = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.72f);
            GUI.DrawTexture(panelRect, Texture2D.whiteTexture);
            GUI.color = Color.black;
            GUI.Label(
                new Rect(textRect.x + 1f, textRect.y + 1f, textRect.width, textRect.height),
                overlayContent,
                overlayShadowStyle);
            GUI.color = Color.white;
            GUI.Label(textRect, overlayContent, overlayStyle);
            GUI.color = previousColor;
        }

        internal string GetLiveRenderPerformanceSnapshot()
        {
            return liveRenderPerformanceSnapshot;
        }

        internal string GetLiveRenderPerformanceCounterSources()
        {
            return liveRenderPerformanceCounterSources;
        }

        private void SampleFrameTime()
        {
            float sample = Time.unscaledDeltaTime;
            if (sample <= 0f || float.IsNaN(sample) || float.IsInfinity(sample))
                return;

            if (frameTimeWindowCount == FrameTimeWindowCapacity)
                frameTimeWindowSum -= frameTimeWindow[frameTimeWindowIndex];
            else
                frameTimeWindowCount++;

            frameTimeWindow[frameTimeWindowIndex] = sample;
            frameTimeWindowSum += sample;
            frameTimeWindowIndex = (frameTimeWindowIndex + 1) % FrameTimeWindowCapacity;

            double average = frameTimeWindowSum / frameTimeWindowCount;
            frameMilliseconds = average * 1000.0;
            framesPerSecond = average > 0.0 ? 1.0 / average : 0.0;
            hasFpsSample = average > 0.0;
        }

#if !PORTABLE_RUNTIME_V2_FRAMEWORK_NO_PROFILER_RECORDER
        private void SampleRenderCounters()
        {
            drawCallsAvailable = drawCallsCounter.TryGetLastValue(out drawCalls);
            batchesAvailable = batchesCounter.TryGetLastValue(out batches);
            setPassAvailable = setPassCounter.TryGetLastValue(out setPassCalls);
            trianglesAvailable = trianglesCounter.TryGetLastValue(out triangles);
            verticesAvailable = verticesCounter.TryGetLastValue(out vertices);
        }

        private void UpdateCounterSources()
        {
            liveRenderPerformanceCounterSources = string.Format(
                CultureInfo.InvariantCulture,
                "drawCalls={0}; batches={1}; setPass={2}; triangles={3}; vertices={4}; source=ProfilerRecorder.LastValue",
                drawCallsCounter.SourceText,
                batchesCounter.SourceText,
                setPassCounter.SourceText,
                trianglesCounter.SourceText,
                verticesCounter.SourceText);
        }
#else
        private void UpdateCounterSources()
        {
            liveRenderPerformanceCounterSources =
                "drawCalls=UNAVAILABLE; batches=UNAVAILABLE; setPass=UNAVAILABLE; " +
                "triangles=UNAVAILABLE; vertices=UNAVAILABLE; source=ProfilerRecorder disabled by compile define";
        }
#endif

        private void RefreshArrayPresentationState()
        {
            supports2DArrayTextures = SystemInfo.supports2DArrayTextures;
            DaggerfallUnity daggerfallUnity = UnityEngine.Object.FindObjectOfType<DaggerfallUnity>();
            enableTextureArraysAvailable = daggerfallUnity != null;
            if (enableTextureArraysAvailable)
                enableTextureArrays = DaggerfallUnity.Settings.EnableTextureArrays;

            PortableRuntimeV2CombinedModelsAtlasTarget.GetCurrentPresentationCounts(
                out residentExteriorTargets,
                out arrayAppliedTargets,
                out stockOrFallbackTargets);
        }

        private void RebuildRenderPerformanceSnapshot()
        {
            overlayBuilder.Length = 0;
            overlayBuilder.AppendLine("PERF");
            overlayBuilder.Append("FPS ");
            if (hasFpsSample)
                overlayBuilder.AppendFormat(CultureInfo.InvariantCulture, "{0:0.0}", framesPerSecond);
            else
                overlayBuilder.Append("N/A");
            overlayBuilder.Append(" | Frame ");
            if (hasFpsSample)
                overlayBuilder.AppendFormat(CultureInfo.InvariantCulture, "{0:0.0} ms", frameMilliseconds);
            else
                overlayBuilder.Append("N/A");
            overlayBuilder.AppendLine(" (30-frame avg)");

            overlayBuilder.AppendLine("ARRAY");
            overlayBuilder.Append("Enabled ");
            overlayBuilder.Append(enableTextureArraysAvailable
                ? enableTextureArrays.ToString()
                : "N/A");
            overlayBuilder.Append(" | 2D arrays ");
            overlayBuilder.AppendLine(supports2DArrayTextures.ToString());
            overlayBuilder.Append("Resident ");
            overlayBuilder.Append(residentExteriorTargets);
            overlayBuilder.Append(" | Applied ");
            overlayBuilder.Append(arrayAppliedTargets);
            overlayBuilder.Append(" | Fallback ");
            overlayBuilder.Append(stockOrFallbackTargets);
            overlayBuilder.AppendLine();
            overlayBuilder.Append(
                PortableRuntimeV2CombinedModelsAtlasTarget.GetFreezeIsolationOverlaySummary());

            liveRenderPerformanceSnapshot = overlayBuilder.ToString();
        }

        private static void AppendCounterValue(StringBuilder builder, bool available, long value)
        {
            if (available)
                builder.Append(value);
            else
                builder.Append("N/A");
        }

        private static bool TryGetProfileState(
            out Vector3 position,
            out int mapPixelX,
            out int mapPixelY,
            out bool settled,
            out bool exterior)
        {
            return PortableRuntimeV2SourceTimingQualification.TryGetState(
                out position,
                out mapPixelX,
                out mapPixelY,
                out settled,
                out exterior);
        }
    }

    /// <summary>
    /// Installs the hidden owner in editor/development players and in a
    /// release-equivalent player only when the dedicated diagnostics define
    /// is explicitly supplied. Ordinary release builds do not contain this
    /// recorder or its control surface.
    /// </summary>
    internal static class PortableRuntimeV2FrameWorkDiagnosticsController
    {
        internal const string OwnerObjectName = "PortableRuntimeV2.FrameWorkDiagnostics";
        private static PortableRuntimeV2FrameWorkDiagnosticsOwner owner;

        internal static void ClearOwner(PortableRuntimeV2FrameWorkDiagnosticsOwner value)
        {
            if (owner == value)
                owner = null;
        }

        internal static string GetLiveRenderPerformanceSnapshot()
        {
            PortableRuntimeV2FrameWorkDiagnosticsOwner currentOwner = ResolveOwner();
            return currentOwner != null
                ? currentOwner.GetLiveRenderPerformanceSnapshot()
                : "UNAVAILABLE: render-performance diagnostics owner has not initialized";
        }

        internal static string GetLiveRenderPerformanceCounterSources()
        {
            PortableRuntimeV2FrameWorkDiagnosticsOwner currentOwner = ResolveOwner();
            return currentOwner != null
                ? currentOwner.GetLiveRenderPerformanceCounterSources()
                : "UNAVAILABLE: render-performance diagnostics owner has not initialized";
        }

        private static PortableRuntimeV2FrameWorkDiagnosticsOwner ResolveOwner()
        {
            if (owner == null)
                owner = UnityEngine.Object.FindObjectOfType<PortableRuntimeV2FrameWorkDiagnosticsOwner>();
            return owner;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Install()
        {
            if (!PortableRuntimeV2Config.FrameWorkInstrumentationEnabled || owner != null)
                return;

            owner = UnityEngine.Object.FindObjectOfType<PortableRuntimeV2FrameWorkDiagnosticsOwner>();
            if (owner != null)
                return;

            GameObject gameObject = new GameObject(OwnerObjectName);
            gameObject.hideFlags = HideFlags.HideAndDontSave;
            DontDestroyOnLoad(gameObject);
            owner = gameObject.AddComponent<PortableRuntimeV2FrameWorkDiagnosticsOwner>();
        }

        private static void DontDestroyOnLoad(GameObject gameObject)
        {
            UnityEngine.Object.DontDestroyOnLoad(gameObject);
        }
    }
}
#endif
