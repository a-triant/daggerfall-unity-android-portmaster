#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Globalization;
using System.Text;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallConnect.Utility;
using UnityEngine;
using Stopwatch = System.Diagnostics.Stopwatch;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    /// <summary>
    /// Bounded development-only recorder for one natural StreamingWorld terrain
    /// transition. It is inert until explicitly armed from the Editor menu and
    /// never changes terrain, gameplay, scheduling, or random state.
    /// </summary>
    public static class PortableRuntimeV2TerrainTransitionDiagnostic
    {
        internal enum TimingStage : byte
        {
            StreamingWorldUpdate = 0,
            UpdateWorld = 1,
            UpdateTerrains = 2,
            UpdateTerrainData = 3,
            UpdateTerrainDataCoroutine = 4,
            BeginMapPixelDataUpdate = 5,
            TerrainGenerationJobScheduling = 6,
            JobHandleComplete = 7,
            CompleteMapPixelDataUpdate = 8,
            PromoteTerrainData = 9,
            TerrainTileMapUpload = 10,
            TerrainMaterialPromotion = 11,
            TerrainColliderPromotion = 12,
            TerrainSetHeights = 13,
            UpdateTerrainNature = 14,
            TerrainNatureLayoutNature = 15,
            BillboardSetMaterial = 16,
            BillboardClear = 17,
            BillboardAddItem = 18,
            BillboardApply = 19,
            BillboardCreateMesh = 20,
            BillboardPushNewMeshData = 21,
            StreamingWorldUpdateNeighbours = 22,
            TerrainUpdateNeighbours = 23,
            TerrainSetNeighbors = 24,
            Count = 25,
        }

        private struct StageFrame
        {
            public TimingStage Stage;
            public long StartTicks;
        }

        // Coroutine lifetimes are not placed on the synchronous LIFO stack.
        // A handle remains paired with one logical IEnumerator invocation even
        // while that invocation is suspended at a yield instruction.
        internal struct CoroutineStageHandle
        {
            internal int Token;
            internal TimingStage Stage;

            internal bool IsValid
            {
                get { return Token != 0; }
            }
        }

        private struct CoroutineStageRecord
        {
            public int Token;
            public TimingStage Stage;
            public long StartTicks;
            public bool Active;
        }

        private struct StageAggregate
        {
            public long TotalTicks;
            public long MaxTicks;
            public int Count;
        }

        private const int MaxStageDepth = 32;
        private const int MaxCoroutineStageRecords = 32;
        private const int MaxCaptureFrames = 4096;
        private const double MaxCaptureSeconds = 90.0;

        private static readonly StageFrame[] stageStack = new StageFrame[MaxStageDepth];
        private static readonly CoroutineStageRecord[] coroutineStageRecords =
            new CoroutineStageRecord[MaxCoroutineStageRecords];
        private static readonly StageAggregate[] stageAggregates =
            new StageAggregate[(int)TimingStage.Count];
        private static readonly bool[] invalidStages = new bool[(int)TimingStage.Count];
        private static readonly FrameTiming[] frameTimingBuffer = new FrameTiming[1];

        private static readonly string[] stageNames =
        {
            "StreamingWorld.Update",
            "UpdateWorld",
            "UpdateTerrains [COROUTINE WALL TIME]",
            "UpdateTerrainData",
            "UpdateTerrainDataCoroutine [COROUTINE WALL TIME]",
            "BeginMapPixelDataUpdate",
            "Terrain generation job scheduling",
            "JobHandle.Complete",
            "CompleteMapPixelDataUpdate",
            "PromoteTerrainData",
            "Terrain tile-map upload",
            "Terrain material promotion",
            "TerrainCollider.terrainData assignment",
            "TerrainData.SetHeights",
            "UpdateTerrainNature",
            "TerrainNature.LayoutNature",
            "DaggerfallBillboardBatch.SetMaterial",
            "DaggerfallBillboardBatch.Clear",
            "DaggerfallBillboardBatch.AddItem",
            "DaggerfallBillboardBatch.Apply",
            "DaggerfallBillboardBatch.CreateMesh",
            "DaggerfallBillboardBatch.PushNewMeshData",
            "StreamingWorld.UpdateNeighbours",
            "DaggerfallTerrain.UpdateNeighbours",
            "Terrain.SetNeighbors",
        };

        private static bool subscribed;
        private static bool armed;
        private static bool recording;
        private static bool finished;
        private static bool streamingSettled;
        private static bool timedOut;
        private static bool frameTimingUnavailable;
        private static bool stageOverflow;
        private static bool coroutineStageOverflow;
        private static bool stageMismatch;
        private static bool stageIntegrityFailure;
        private static bool hasJobSchedule;

        private static DFPosition armedMapPixel;
        private static DFPosition startingMapPixel;
        private static DFPosition destinationMapPixel;
        private static int mapPixelEventCount;
        private static int extraMapPixelEventCount;
        private static int startFrame;
        private static int settleFrame;
        private static int frameCount;
        private static int terrainSlotAssignments;
        private static int terrainSlotCreations;
        private static int terrainSlotReuses;
        private static int terrainSlotRetirements;
        private static int activeTerrainCount;
        private static int activeTerrainDataCount;
        private static int activeTerrainColliderCount;
        private static int pendingBillboardPushes;
        private static int billboardApplyCount;
        private static int billboardItemCountAtApply;
        private static int largestBillboardBatchCount;
        private static int natureLayoutCount;
        private static long natureCandidateCellCount;
        private static int jobScheduleCount;
        private static int jobScheduleWithoutCompletionCount;

        private static long captureStartTicks;
        private static long captureFinishTicks;
        private static long lastJobScheduleTicks;
        private static long managedAllocationStart;
        private static long managedAllocationEnd;
        private static long totalJobScheduleToCompleteTicks;
        private static long maxJobScheduleToCompleteTicks;
        private static long maxFrameDeltaTicks;
        private static long totalFrameDeltaTicks;

        private static double maxCpuFrameMs;
        private static double maxCpuMainThreadFrameMs;
        private static double maxGpuFrameMs;
        private static int frameTimingSampleCount;
        private static int stageDepth;
        private static int nextCoroutineToken;
        private static int stageMismatchCount;
        private static TimingStage mismatchExpectedStage;
        private static TimingStage mismatchActualStage;
        private static int mismatchFrame;
        private static int openSynchronousStagesAtFinish;
        private static int openCoroutineStagesAtFinish;

        internal static bool IsActive
        {
            get { return armed || recording; }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnSubsystemRegistration()
        {
            Unsubscribe();
            ResetMeasurement();
        }

        public static void ArmNextTransition()
        {
            if (!Application.isPlaying)
            {
                Debug.LogWarning("Portable Runtime V2 terrain transition diagnostic was not armed: Play Mode is not running.");
                return;
            }

            if (armed || recording)
            {
                Debug.LogWarning("Portable Runtime V2 terrain transition diagnostic is already armed or recording.");
                return;
            }

            StreamingWorld streamingWorld = UnityEngine.Object.FindObjectOfType<StreamingWorld>();
            if (streamingWorld == null || streamingWorld.LocalPlayerGPS == null)
            {
                Debug.LogWarning("Portable Runtime V2 terrain transition diagnostic was not armed: StreamingWorld or LocalPlayerGPS is unavailable.");
                return;
            }

            ResetMeasurement();
            armedMapPixel = streamingWorld.LocalPlayerGPS.CurrentMapPixel;
            Subscribe();
            armed = true;

            Debug.Log(string.Format(
                CultureInfo.InvariantCulture,
                "Portable Runtime V2 terrain transition diagnostic ARMED for the next natural map-pixel change from ({0},{1}).",
                armedMapPixel.X,
                armedMapPixel.Y));
        }

        internal static void BeginStage(TimingStage stage)
        {
            if (!recording || finished)
                return;

            if (stageDepth >= stageStack.Length)
            {
                stageOverflow = true;
                stageIntegrityFailure = true;
                return;
            }

            stageStack[stageDepth++] = new StageFrame
            {
                Stage = stage,
                StartTicks = Stopwatch.GetTimestamp(),
            };
        }

        internal static void EndStage(TimingStage stage)
        {
            if (!recording || finished)
                return;

            if (stageDepth == 0 || stageStack[stageDepth - 1].Stage != stage)
            {
                TimingStage actualStage = stageDepth == 0 ? TimingStage.Count : stageStack[stageDepth - 1].Stage;
                RecordStageMismatch(stage, actualStage);
                return;
            }

            long elapsedTicks = Math.Max(0L, Stopwatch.GetTimestamp() - stageStack[--stageDepth].StartTicks);
            RecordStageElapsed(stage, elapsedTicks);
        }

        internal static CoroutineStageHandle BeginCoroutineStage(TimingStage stage)
        {
            if (!recording || finished)
                return new CoroutineStageHandle();

            for (int i = 0; i < coroutineStageRecords.Length; i++)
            {
                if (coroutineStageRecords[i].Active)
                    continue;

                int token = ++nextCoroutineToken;
                if (token == 0)
                    token = ++nextCoroutineToken;

                coroutineStageRecords[i] = new CoroutineStageRecord
                {
                    Token = token,
                    Stage = stage,
                    StartTicks = Stopwatch.GetTimestamp(),
                    Active = true,
                };

                return new CoroutineStageHandle
                {
                    Token = token,
                    Stage = stage,
                };
            }

            coroutineStageOverflow = true;
            stageIntegrityFailure = true;
            return new CoroutineStageHandle();
        }

        internal static void EndCoroutineStage(CoroutineStageHandle handle)
        {
            if (!recording || finished || !handle.IsValid)
                return;

            for (int i = 0; i < coroutineStageRecords.Length; i++)
            {
                CoroutineStageRecord record = coroutineStageRecords[i];
                if (!record.Active || record.Token != handle.Token)
                    continue;

                long elapsedTicks = Math.Max(0L, Stopwatch.GetTimestamp() - record.StartTicks);
                record.Active = false;
                coroutineStageRecords[i] = record;
                RecordStageElapsed(record.Stage, elapsedTicks);
                return;
            }

            // A missing coroutine handle is an integrity failure, but it does
            // not touch the synchronous stack or invalidate unrelated stages.
            RecordStageMismatch(handle.Stage, TimingStage.Count);
        }

        internal static void RecordFrame()
        {
            if (!recording || finished)
                return;

            frameCount++;
            float frameDelta = Time.unscaledDeltaTime;
            if (frameDelta >= 0f)
            {
                long frameTicks = (long)(frameDelta * Stopwatch.Frequency);
                totalFrameDeltaTicks += frameTicks;
                maxFrameDeltaTicks = Math.Max(maxFrameDeltaTicks, frameTicks);
            }

            CaptureFrameTiming();

            if (frameCount >= MaxCaptureFrames || ElapsedSeconds(Stopwatch.GetTimestamp()) >= MaxCaptureSeconds)
            {
                timedOut = true;
                FinishCapture();
            }
        }

        internal static void RecordTerrainSlotAssigned(bool created)
        {
            if (!recording || finished)
                return;

            terrainSlotAssignments++;
            if (created)
                terrainSlotCreations++;
            else
                terrainSlotReuses++;
        }

        internal static void RecordTerrainSlotRetired()
        {
            if (!recording || finished)
                return;

            terrainSlotRetirements++;
        }

        internal static void RecordTerrainWindowCounts(int active, int activeData, int activeColliders)
        {
            if (!recording || finished)
                return;

            activeTerrainCount = active;
            activeTerrainDataCount = activeData;
            activeTerrainColliderCount = activeColliders;
        }

        internal static void RecordNatureLayout(int candidateCells)
        {
            if (!recording || finished)
                return;

            natureLayoutCount++;
            natureCandidateCellCount += Math.Max(0, candidateCells);
        }

        internal static void RecordJobScheduled()
        {
            if (!recording || finished)
                return;

            jobScheduleCount++;
            lastJobScheduleTicks = Stopwatch.GetTimestamp();
            hasJobSchedule = true;
        }

        internal static void RecordJobReachedComplete()
        {
            if (!recording || finished)
                return;

            if (!hasJobSchedule)
            {
                jobScheduleWithoutCompletionCount++;
                return;
            }

            long elapsedTicks = Math.Max(0L, Stopwatch.GetTimestamp() - lastJobScheduleTicks);
            totalJobScheduleToCompleteTicks += elapsedTicks;
            maxJobScheduleToCompleteTicks = Math.Max(maxJobScheduleToCompleteTicks, elapsedTicks);
            hasJobSchedule = false;
        }

        internal static void RecordBillboardApplyScheduled(int itemCount)
        {
            if (!recording || finished)
                return;

            billboardApplyCount++;
            billboardItemCountAtApply += Math.Max(0, itemCount);
            largestBillboardBatchCount = Math.Max(largestBillboardBatchCount, itemCount);
            pendingBillboardPushes++;
        }

        internal static void RecordBillboardPushCompleted()
        {
            if (!recording || finished)
                return;

            if (pendingBillboardPushes > 0)
                pendingBillboardPushes--;

            FinishCaptureIfSettled();
        }

        internal static void NotifyTerrainStreamingSettled(int active, int activeData, int activeColliders)
        {
            if (!recording || finished)
                return;

            RecordTerrainWindowCounts(active, activeData, activeColliders);
            streamingSettled = true;
            settleFrame = Time.frameCount;
            FinishCaptureIfSettled();
        }

        private static void OnMapPixelChanged(DFPosition mapPixel)
        {
            if (armed)
            {
                armed = false;
                recording = true;
                finished = false;
                startingMapPixel = armedMapPixel;
                destinationMapPixel = mapPixel;
                mapPixelEventCount = 1;
                extraMapPixelEventCount = 0;
                captureStartTicks = Stopwatch.GetTimestamp();
                startFrame = Time.frameCount;
                managedAllocationStart = GetManagedAllocatedBytes();
                RequestFrameTimingCapture();
                return;
            }

            if (recording && !finished)
            {
                mapPixelEventCount++;
                extraMapPixelEventCount++;
            }
        }

        private static void CaptureFrameTiming()
        {
            try
            {
                RequestFrameTimingCapture();
                uint count = FrameTimingManager.GetLatestTimings(1, frameTimingBuffer);
                if (count == 0)
                    return;

                FrameTiming timing = frameTimingBuffer[0];
                frameTimingSampleCount++;
                maxCpuFrameMs = Math.Max(maxCpuFrameMs, timing.cpuFrameTime);
                maxCpuMainThreadFrameMs = Math.Max(maxCpuMainThreadFrameMs, timing.cpuMainThreadFrameTime);
                maxGpuFrameMs = Math.Max(maxGpuFrameMs, timing.gpuFrameTime);
            }
            catch (Exception)
            {
                frameTimingUnavailable = true;
            }
        }

        private static void RequestFrameTimingCapture()
        {
            try
            {
                FrameTimingManager.CaptureFrameTimings();
            }
            catch (Exception)
            {
                frameTimingUnavailable = true;
            }
        }

        private static void FinishCaptureIfSettled()
        {
            if (streamingSettled && pendingBillboardPushes == 0)
                FinishCapture();
        }

        private static void FinishCapture()
        {
            if (!recording || finished)
                return;

            if (stageDepth != 0)
            {
                stageIntegrityFailure = true;
                openSynchronousStagesAtFinish = stageDepth;
                for (int i = 0; i < stageDepth; i++)
                    MarkStageInvalid(stageStack[i].Stage);
                stageDepth = 0;
                Array.Clear(stageStack, 0, stageStack.Length);
            }

            for (int i = 0; i < coroutineStageRecords.Length; i++)
            {
                if (!coroutineStageRecords[i].Active)
                    continue;

                stageIntegrityFailure = true;
                openCoroutineStagesAtFinish++;
                MarkStageInvalid(coroutineStageRecords[i].Stage);
                coroutineStageRecords[i].Active = false;
            }

            finished = true;
            recording = false;
            armed = false;
            captureFinishTicks = Stopwatch.GetTimestamp();
            managedAllocationEnd = GetManagedAllocatedBytes();
            Unsubscribe();
            Debug.Log(BuildReport());
        }

        private static string BuildReport()
        {
            StringBuilder report = new StringBuilder(4096);
            double transitionMs = TicksToMilliseconds(Math.Max(0L, captureFinishTicks - captureStartTicks));
            double averageFrameMs = frameCount == 0 ? 0.0 : TicksToMilliseconds(totalFrameDeltaTicks) / frameCount;
            long managedAllocationBytes = Math.Max(0L, managedAllocationEnd - managedAllocationStart);

            report.AppendLine("Portable Runtime V2 bounded terrain transition diagnostic COMPLETE");
            report.AppendFormat(
                CultureInfo.InvariantCulture,
                "status={0} timedOut={1} from=({2},{3}) to=({4},{5}) mapPixelEvents={6} extraMapPixelEvents={7} startFrame={8} settleFrame={9}{10}",
                streamingSettled ? "SETTLED" : "TIMEOUT",
                timedOut,
                startingMapPixel.X,
                startingMapPixel.Y,
                destinationMapPixel.X,
                destinationMapPixel.Y,
                mapPixelEventCount,
                extraMapPixelEventCount,
                startFrame,
                settleFrame,
                Environment.NewLine);
            report.AppendFormat(
                CultureInfo.InvariantCulture,
                "transitionDurationMs={0:F3} frameCount={1} averageFrameDeltaMs={2:F3} worstFrameDeltaMs={3:F3} managedAllocationBytes={4}{5}",
                transitionMs,
                frameCount,
                averageFrameMs,
                TicksToMilliseconds(maxFrameDeltaTicks),
                managedAllocationBytes,
                Environment.NewLine);
            report.AppendFormat(
                CultureInfo.InvariantCulture,
                "terrainSlotsAssigned={0} slotCreations={1} slotReuses={2} slotRetirements={3} activeTerrains={4} activeTerrainData={5} activeTerrainColliders={6}{7}",
                terrainSlotAssignments,
                terrainSlotCreations,
                terrainSlotReuses,
                terrainSlotRetirements,
                activeTerrainCount,
                activeTerrainDataCount,
                activeTerrainColliderCount,
                Environment.NewLine);
            report.AppendFormat(
                CultureInfo.InvariantCulture,
                "natureLayoutCount={0} natureCandidateCells={1} billboardApplyCount={2} billboardItemsAtApply={3} largestBillboardBatch={4} pendingBillboardPushes={5}{6}",
                natureLayoutCount,
                natureCandidateCellCount,
                billboardApplyCount,
                billboardItemCountAtApply,
                largestBillboardBatchCount,
                pendingBillboardPushes,
                Environment.NewLine);
            report.AppendFormat(
                CultureInfo.InvariantCulture,
                "jobScheduleCount={0} jobScheduleWithoutCompletion={1} jobScheduleToCompleteTotalMs={2:F3} jobScheduleToCompleteMaxMs={3:F3}{4}",
                jobScheduleCount,
                jobScheduleWithoutCompletionCount,
                TicksToMilliseconds(totalJobScheduleToCompleteTicks),
                TicksToMilliseconds(maxJobScheduleToCompleteTicks),
                Environment.NewLine);

            if (frameTimingSampleCount > 0)
            {
                report.AppendFormat(
                    CultureInfo.InvariantCulture,
                    "frameTimingSamples={0} maxCpuFrameMs={1:F3} maxCpuMainThreadFrameMs={2:F3} maxGpuFrameMs={3:F3}{4}",
                    frameTimingSampleCount,
                    maxCpuFrameMs,
                    maxCpuMainThreadFrameMs,
                    maxGpuFrameMs,
                    Environment.NewLine);
                report.AppendLine("renderCounters=batches:SetPasses:triangles=UNAVAILABLE from bounded FrameTiming API");
            }
            else
            {
                report.AppendLine("frameTimingSamples=UNAVAILABLE gpuCpuCounters=UNAVAILABLE renderCounters=UNAVAILABLE");
            }

            report.AppendFormat(
                CultureInfo.InvariantCulture,
                "diagnosticFlags=frameTimingUnavailable:{0} stageOverflow:{1} coroutineStageOverflow:{2} stageMismatch:{3} stageIntegrityFailure:{4} stageMismatchCount:{5} mismatchExpected:{6} mismatchActual:{7} mismatchFrame:{8} openSynchronousStagesAtFinish:{9} openCoroutineStagesAtFinish:{10}{11}",
                frameTimingUnavailable,
                stageOverflow,
                coroutineStageOverflow,
                stageMismatch,
                stageIntegrityFailure,
                stageMismatchCount,
                GetStageName(mismatchExpectedStage),
                GetStageName(mismatchActualStage),
                mismatchFrame,
                openSynchronousStagesAtFinish,
                openCoroutineStagesAtFinish,
                Environment.NewLine);
            report.AppendLine("synchronous stage timings are paired wall-clock Stopwatch measurements on the Unity main thread; UpdateTerrains and UpdateTerrainDataCoroutine are explicit COROUTINE WALL TIME handles; jobScheduleToComplete includes worker completion time before JobHandle.Complete.");

            for (int i = 0; i < stageAggregates.Length; i++)
            {
                StageAggregate aggregate = stageAggregates[i];
                if (invalidStages[i])
                {
                    report.AppendFormat(
                        CultureInfo.InvariantCulture,
                        "stage.{0}=INVALID recordedCount:{1}{2}",
                        stageNames[i],
                        aggregate.Count,
                        Environment.NewLine);
                    continue;
                }

                if (aggregate.Count == 0)
                {
                    report.AppendFormat(CultureInfo.InvariantCulture, "stage.{0}=UNAVAILABLE{1}", stageNames[i], Environment.NewLine);
                    continue;
                }

                report.AppendFormat(
                    CultureInfo.InvariantCulture,
                    "stage.{0}=count:{1},totalMs:{2:F3},maxMs:{3:F3}{4}",
                    stageNames[i],
                    aggregate.Count,
                    TicksToMilliseconds(aggregate.TotalTicks),
                    TicksToMilliseconds(aggregate.MaxTicks),
                    Environment.NewLine);
            }

            return report.ToString();
        }

        private static void RecordStageElapsed(TimingStage stage, long elapsedTicks)
        {
            int stageIndex = (int)stage;
            StageAggregate aggregate = stageAggregates[stageIndex];
            aggregate.TotalTicks += elapsedTicks;
            aggregate.MaxTicks = Math.Max(aggregate.MaxTicks, elapsedTicks);
            aggregate.Count++;
            stageAggregates[stageIndex] = aggregate;
        }

        private static void RecordStageMismatch(TimingStage expectedStage, TimingStage actualStage)
        {
            stageMismatch = true;
            stageIntegrityFailure = true;
            stageMismatchCount++;
            MarkStageInvalid(expectedStage);

            if (stageMismatchCount == 1)
            {
                mismatchExpectedStage = expectedStage;
                mismatchActualStage = actualStage;
                mismatchFrame = Time.frameCount;
            }
        }

        private static void MarkStageInvalid(TimingStage stage)
        {
            int stageIndex = (int)stage;
            if (stageIndex >= 0 && stageIndex < invalidStages.Length)
                invalidStages[stageIndex] = true;
        }

        private static string GetStageName(TimingStage stage)
        {
            int stageIndex = (int)stage;
            if (stageIndex < 0 || stageIndex >= stageNames.Length)
                return "UNAVAILABLE";

            return stageNames[stageIndex];
        }

        private static void Subscribe()
        {
            if (subscribed)
                return;

            PlayerGPS.OnMapPixelChanged += OnMapPixelChanged;
            subscribed = true;
        }

        private static void Unsubscribe()
        {
            if (!subscribed)
                return;

            PlayerGPS.OnMapPixelChanged -= OnMapPixelChanged;
            subscribed = false;
        }

        private static void ResetMeasurement()
        {
            armed = false;
            recording = false;
            finished = false;
            streamingSettled = false;
            timedOut = false;
            frameTimingUnavailable = false;
            stageOverflow = false;
            coroutineStageOverflow = false;
            stageMismatch = false;
            stageIntegrityFailure = false;
            hasJobSchedule = false;
            stageDepth = 0;
            nextCoroutineToken = 0;
            stageMismatchCount = 0;
            mismatchExpectedStage = TimingStage.Count;
            mismatchActualStage = TimingStage.Count;
            mismatchFrame = 0;
            openSynchronousStagesAtFinish = 0;
            openCoroutineStagesAtFinish = 0;
            mapPixelEventCount = 0;
            extraMapPixelEventCount = 0;
            startFrame = 0;
            settleFrame = 0;
            frameCount = 0;
            terrainSlotAssignments = 0;
            terrainSlotCreations = 0;
            terrainSlotReuses = 0;
            terrainSlotRetirements = 0;
            activeTerrainCount = 0;
            activeTerrainDataCount = 0;
            activeTerrainColliderCount = 0;
            pendingBillboardPushes = 0;
            billboardApplyCount = 0;
            billboardItemCountAtApply = 0;
            largestBillboardBatchCount = 0;
            natureLayoutCount = 0;
            natureCandidateCellCount = 0;
            jobScheduleCount = 0;
            jobScheduleWithoutCompletionCount = 0;
            captureStartTicks = 0;
            captureFinishTicks = 0;
            lastJobScheduleTicks = 0;
            managedAllocationStart = 0;
            managedAllocationEnd = 0;
            totalJobScheduleToCompleteTicks = 0;
            maxJobScheduleToCompleteTicks = 0;
            maxFrameDeltaTicks = 0;
            totalFrameDeltaTicks = 0;
            maxCpuFrameMs = 0.0;
            maxCpuMainThreadFrameMs = 0.0;
            maxGpuFrameMs = 0.0;
            frameTimingSampleCount = 0;
            Array.Clear(stageAggregates, 0, stageAggregates.Length);
            Array.Clear(invalidStages, 0, invalidStages.Length);
            Array.Clear(stageStack, 0, stageStack.Length);
            Array.Clear(coroutineStageRecords, 0, coroutineStageRecords.Length);
        }

        private static long GetManagedAllocatedBytes()
        {
            return GC.GetAllocatedBytesForCurrentThread();
        }

        private static double ElapsedSeconds(long nowTicks)
        {
            return (nowTicks - captureStartTicks) / (double)Stopwatch.Frequency;
        }

        private static double TicksToMilliseconds(long ticks)
        {
            return ticks * 1000.0 / Stopwatch.Frequency;
        }
    }
}
#endif
