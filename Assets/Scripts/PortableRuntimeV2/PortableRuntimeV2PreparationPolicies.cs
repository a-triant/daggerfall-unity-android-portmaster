#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_RUNTIME_COOKER_POC || PORTABLE_RUNTIME_V2_DEVICE_GENERATED_RESOURCES
using System;
using System.Collections.Generic;
using System.Collections;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    public sealed partial class PortableRuntimeV2RuntimeCookerPoc
    {
        // One main-thread slice and one existing expensive worker. This is a
        // scheduling budget, never a quality limit or a larger working set.
        // The corrected-30 frame period is 33.3 ms; 10 ms of cook work leaves
        // the rest of the frame to rendering and UI, while a condition that
        // needs ~10-15 ms finishes in one or two frames instead of three or
        // four. Pause/cancel still yields immediately.
        private sealed class CooperativeSliceBudget
        {
            private const int MainSliceMilliseconds = 10;
            private long started = Stopwatch.GetTimestamp();
            public bool ShouldYield(long now, bool urgent)
            { return urgent || now - started >= Math.Max(1L, Stopwatch.Frequency * MainSliceMilliseconds / 1000); }
            public void Resume(long now) { started = now; }
        }

#if UNITY_EDITOR
        // Matched qualification can isolate the old mandatory-frame policy.
        // This switch and field are absent from Android player compilation.
        private static bool editorLegacyCheckpointPacing;
#endif
        private readonly CooperativeSliceBudget checkpointBudget = new CooperativeSliceBudget();
        private long checkpointYieldCount, checkpointYieldWaitTicks;

        // Main-stage memory diagnostics are samples, never safety/quality gates.
        // Querying the managed heap and Unity allocators for every tiny stage
        // repeated hundreds of unmeasured queries per RMB on the prior player.
        private sealed class FarCoroutineStepper : IEnumerator, IDisposable
        {
            private readonly Stack<IEnumerator> frames = new Stack<IEnumerator>();
            public object Current { get; private set; }
            public FarCoroutineStepper(IEnumerator root) { frames.Push(root); }
            public bool MoveNext()
            {
                for (int advances = 0; frames.Count > 0; advances++)
                {
                    // Bound pathological empty-iterator chains as well as depth.
                    // Ordinary work still yields at the existing 4 ms checkpoints.
                    if (advances >= 4096) { Current = null; return true; }
                    IEnumerator frame = frames.Peek();
                    if (!frame.MoveNext())
                    { frames.Pop(); (frame as IDisposable)?.Dispose(); continue; }
                    if (frame.Current is IEnumerator nested)
                    {
                        if (frames.Count >= 64) throw new InvalidOperationException("FAR coroutine nesting exceeds 64");
                        frames.Push(nested); continue;
                    }
                    Current = frame.Current; return true;
                }
                Current = null; return false;
            }
            public void Reset() { throw new NotSupportedException(); }
            public void Dispose()
            {
                Exception first = null;
                while (frames.Count > 0)
                {
                    try { (frames.Pop() as IDisposable)?.Dispose(); }
                    catch (Exception error) { if (first == null) first = error; }
                }
                if (first != null) throw first;
            }
        }

        private sealed class MainMemorySampleClock
        {
            private long next;
            public bool Due(long now)
            {
                if (next != 0 && now < next) return false;
                next = now + Math.Max(1L, Stopwatch.Frequency / 4);
                return true;
            }
        }
#if UNITY_EDITOR
        private static bool editorLegacyMainMemorySampling;
#endif
        private readonly MainMemorySampleClock mainMemoryClock = new MainMemorySampleClock();
        private long mainMemoryManaged, mainMemoryAllocated, mainMemoryReserved;
        private long mainMemorySampleCalls, mainMemorySampleTicks, workerWaitFrames, workerWaitTicks;
        private long durableCheckpointCalls, durableCheckpointTicks, resumeWriteCalls, resumeWriteTicks, journalWriteCalls, journalWriteTicks;
        private long setClimateCalls, setClimateTicks, validateSourceCalls, validateSourceTicks;

        private void SampleMainStageMemory()
        {
            bool throttle = activeJobKind == "far";
#if UNITY_EDITOR
            throttle &= !editorLegacyMainMemorySampling;
#endif
            long started = Stopwatch.GetTimestamp();
            if (throttle && !mainMemoryClock.Due(started)) return;
            mainMemoryManaged = GC.GetTotalMemory(false);
            mainMemoryAllocated = UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong();
            mainMemoryReserved = UnityEngine.Profiling.Profiler.GetTotalReservedMemoryLong();
            mainMemorySampleCalls++;
            mainMemorySampleTicks += Stopwatch.GetTimestamp() - started;
        }

        private sealed class MainStageAggregate
        {
            public long Calls, Ticks, Work, ManagedPeak, AllocatedPeak, ReservedPeak;
        }

        private static void AccumulateMeasuredStage(RunMetrics metrics, StageMeter meter)
        {
            if (!metrics.MainStages.TryGetValue(meter.Name, out MainStageAggregate entry))
            {
                if (metrics.MainStages.Count >= 64) return;
                entry = new MainStageAggregate();
                metrics.MainStages.Add(meter.Name, entry);
            }
            entry.Calls++;
            entry.Ticks += meter.Watch.ElapsedTicks;
            entry.Work += meter.WorkUnits;
            entry.ManagedPeak = Math.Max(entry.ManagedPeak, meter.ManagedPeak);
            entry.AllocatedPeak = Math.Max(entry.AllocatedPeak, meter.UnityAllocatedPeak);
            entry.ReservedPeak = Math.Max(entry.ReservedPeak, meter.UnityReservedPeak);
        }

        private void FlushMeasuredStages(RunMetrics metrics)
        {
            var keys = new List<string>(metrics.MainStages.Keys);
            keys.Sort(StringComparer.Ordinal);
            foreach (string key in keys)
            {
                MainStageAggregate e = metrics.MainStages[key];
                metrics.StageDetails.Add("mainStage=" + key + " calls=" + e.Calls +
                    " activeElapsedMs=" + (e.Ticks * 1000.0 / Stopwatch.Frequency).ToString("F3", CultureInfo.InvariantCulture) +
                    " workUnits=" + e.Work + " managedPeakSampled=" + e.ManagedPeak +
                    " unityAllocatedPeak=" + e.AllocatedPeak + " unityReservedPeak=" + e.ReservedPeak);
            }
            metrics.StageDetails.Add("durableCheckpoint calls=" + (durableCheckpointCalls - metrics.DurableStart) + " wallMs=" +
                ((durableCheckpointTicks - metrics.DurableTicksStart) * 1000.0 / Stopwatch.Frequency).ToString("F3", CultureInfo.InvariantCulture) +
                " resumeWrites=" + (resumeWriteCalls - metrics.ResumeStart) + " resumeWallMs=" +
                ((resumeWriteTicks - metrics.ResumeTicksStart) * 1000.0 / Stopwatch.Frequency).ToString("F3", CultureInfo.InvariantCulture) +
                " journalWrites=" + (journalWriteCalls - metrics.JournalStart) + " journalWallMs=" +
                ((journalWriteTicks - metrics.JournalTicksStart) * 1000.0 / Stopwatch.Frequency).ToString("F3", CultureInfo.InvariantCulture));
            metrics.StageDetails.Add("conditionSource setClimateCalls=" + (setClimateCalls - metrics.SetClimateStart) +
                " setClimateWallMs=" + ((setClimateTicks - metrics.SetClimateTicksStart) * 1000.0 / Stopwatch.Frequency).ToString("F3", CultureInfo.InvariantCulture) +
                " climateResolveWallMs=" + ((DaggerfallMesh.ClimateResolveTicks - metrics.ClimateResolveStart) * 1000.0 / Stopwatch.Frequency).ToString("F3", CultureInfo.InvariantCulture) +
                " climateApplyWallMs=" + ((DaggerfallMesh.ClimateApplyTicks - metrics.ClimateApplyStart) * 1000.0 / Stopwatch.Frequency).ToString("F3", CultureInfo.InvariantCulture) +
                " materialHits=" + (MaterialReader.MaterialCacheHits - metrics.MaterialHitStart) +
                " materialMisses=" + (MaterialReader.MaterialCacheMisses - metrics.MaterialMissStart) +
                " validateCalls=" + (validateSourceCalls - metrics.ValidateStart) +
                " validateWallMs=" + ((validateSourceTicks - metrics.ValidateTicksStart) * 1000.0 / Stopwatch.Frequency).ToString("F3", CultureInfo.InvariantCulture));
            metrics.StageDetails.Add("mainMemoryDiagnostics samples=" + (mainMemorySampleCalls - metrics.MemorySampleStart) +
                " sampleWallMs=" + ((mainMemorySampleTicks - metrics.MemorySampleTicksStart) * 1000.0 / Stopwatch.Frequency).ToString("F3", CultureInfo.InvariantCulture) +
                " intervalMs=250 (sampled peaks; not a complete heap high-water mark)");
            metrics.StageDetails.Add("workerWait frames=" + (workerWaitFrames - metrics.WorkerWaitStart) +
                " wallMs=" + ((workerWaitTicks - metrics.WorkerWaitTicksStart) * 1000.0 / Stopwatch.Frequency).ToString("F3", CultureInfo.InvariantCulture) +
                " (includes worker execution while player yields; not worker CPU time)");
            metrics.StageDetails.Add("cooperativeScheduler maxMainSliceMs=10 workers=1 yields=" +
                (checkpointYieldCount - metrics.YieldStart) + " yieldWaitMs=" +
                ((checkpointYieldWaitTicks - metrics.YieldWaitStart) * 1000.0 / Stopwatch.Frequency).ToString("F3", CultureInfo.InvariantCulture) +
                " (wall waiting for scheduler; acknowledged pause excluded; not CPU time)");
        }

        private sealed class OperationJournal
        {
            private readonly Queue<string> rows = new Queue<string>();
            private string cached;
            public int Version { get; private set; }
            public int Dropped { get; private set; }
            public void Add(string row)
            {
                rows.Enqueue(row.Length <= 1024 ? row : row.Substring(0, 1021) + "...");
                if (rows.Count > 160) { rows.Dequeue(); Dropped++; }
                Version++; cached = null;
            }
            public string Text { get { return cached ?? (cached = string.Join("\n", rows.ToArray())); } }
        }

        public static string OperationJournalKey(string kind, string operation, string scope)
        {
            string k = string.Equals(kind, "far", StringComparison.OrdinalIgnoreCase) ? "far" :
                string.Equals(kind, "array", StringComparison.OrdinalIgnoreCase) ? "array" : "none";
            string op = string.Equals(operation, "Prepare", StringComparison.OrdinalIgnoreCase) ? "Prepare" :
                string.Equals(operation, "Verify", StringComparison.OrdinalIgnoreCase) ? "Verify" :
                string.Equals(operation, "Reload", StringComparison.OrdinalIgnoreCase) ? "Reload" : "none";
            return k + "/" + op + (k == "far" && !string.IsNullOrEmpty(scope) ? "/fresh" : "");
        }

        private OperationJournal GetOperationJournal(string key)
        {
            if (!operationJournals.TryGetValue(key, out OperationJournal journal))
            {
                // There are only three supported operations for each section,
                // plus the three isolated FAR operations and one idle channel.
                if (operationJournals.Count >= 10)
                    throw new InvalidOperationException("Operation journal channel bound exceeded");
                journal = new OperationJournal(); operationJournals.Add(key, journal);
            }
            return journal;
        }

        private void BeginJournalSession()
        {
            journalSession++;
            journalPath = null;
            AddJournal("SESSION BEGIN " + activeOperation + " scope=" + (activeCacheScope ?? "default"));
        }

        private static partial class PocCache
        {
            // Isolated FAR rebuild scopes were removed. Every FAR job, state file
            // and runtime reader now uses the single live shared cache.
            public static string ScopeRoot(string scope)
            { return Root; }

            public static string GetFarSharedRoot(string scope)
            { return Path.Combine(Root, "far-shared-v1"); }
        }
    }
}
#endif
