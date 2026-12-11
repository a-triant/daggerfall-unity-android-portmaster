#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    public sealed partial class PortableRuntimeV2RuntimeCookerPoc
    {
        // Editor-only matched experiment. Android keeps the qualified reference path.
        private static int editorFarSilhouetteMode = 4; // 0 reference, 1 masks, 2 mask overlap, 3 attempt pairs, 4 bounded diagnostics, 5 bounded pairs
        private static bool editorFarCpuMeasurementsEnabled;
        private static readonly List<string> editorFarCpuMeasurements = new List<string>();
        private static int editorFarSourceChildren;
        private static void RecordEditorFarCpuMeasurement(string row)
        {
            if (!editorFarCpuMeasurementsEnabled) return;
            lock (editorFarCpuMeasurements)
                if (editorFarCpuMeasurements.Count < 4096) editorFarCpuMeasurements.Add(row);
        }
#if UNITY_EDITOR_WIN
        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GetThreadTimes(IntPtr thread, out long creation, out long exit, out long kernel, out long user);
#endif
        private static double EditorThreadCpuMilliseconds()
        {
            if (!editorFarCpuMeasurementsEnabled) return double.NaN;
#if UNITY_EDITOR_WIN
            long creation, exit, kernel, user;
            return GetThreadTimes(new IntPtr(-2), out creation, out exit, out kernel, out user)
                ? (kernel + user) / 10000.0 : double.NaN;
#else
            return double.NaN;
#endif
        }

        private sealed class FarSourceSilhouettes : IDisposable
        {
            private readonly MeshCpuData source;
            private readonly FarWorkerControl worker;
            private readonly int mode;
            private readonly string name;
            private readonly bool[][] masks = new bool[3][];
            private readonly string[] errors = new string[3];
            private readonly bool[] prepared = new bool[3];
            private Task<bool> task;
            private bool disposed;
            private readonly long started = Stopwatch.GetTimestamp();
            private readonly double cpuStart = EditorThreadCpuMilliseconds();
            private readonly long allocationStart = GC.GetAllocatedBytesForCurrentThread();
            private double childCpuMilliseconds, childWallMilliseconds;
            private long childAllocatedBytes;
            private int sourceRasterizations;
            private long childStarted, childEnded;
            private static Vector3 Axis(int view) { return view == 0 ? Vector3.right : view == 1 ? Vector3.up : Vector3.forward; }
            public FarSourceSilhouettes(MeshCpuData source, FarWorkerControl worker, int mode, string name)
            {
                if (mode < 0 || mode > 2) throw new ArgumentOutOfRangeException("mode");
                this.source = source; this.worker = worker; this.mode = mode; this.name = name;
                if (mode == 2 && IsValidSilhouetteData(source))
                {
                    worker.BeginSourceChild();
                    Interlocked.Increment(ref editorFarSourceChildren);
                    try
                    {
                        task = PortableRuntimeV2FarWorkerSignal.StartDedicated(() =>
                        {
                            childStarted = Stopwatch.GetTimestamp();
                            double cpu = EditorThreadCpuMilliseconds();
                            long allocated = GC.GetAllocatedBytesForCurrentThread();
                            try
                            {
                                for (int view = 0; view < 3; view++) Prepare(view, worker.SourceChildCheckpoint);
                                return true;
                            }
                            finally
                            {
                                childEnded = Stopwatch.GetTimestamp();
                                childWallMilliseconds = (childEnded - childStarted) * 1000.0 / Stopwatch.Frequency;
                                childCpuMilliseconds = EditorThreadCpuMilliseconds() - cpu;
                                childAllocatedBytes = GC.GetAllocatedBytesForCurrentThread() - allocated;
                                worker.EndSourceChild();
                                Interlocked.Decrement(ref editorFarSourceChildren);
                            }
                        });
                    }
                    catch { worker.EndSourceChild(); Interlocked.Decrement(ref editorFarSourceChildren); throw; }
                }
            }
            private void Prepare(int view, Action<string, int, int> checkpoint)
            {
                if (prepared[view]) return;
                sourceRasterizations++;
                TryRasterizeSilhouetteData(source, Axis(view), "source view " + view,
                    out masks[view], out errors[view], checkpoint);
                prepared[view] = true;
            }
            public bool Compare(MeshCpuData candidate, out double minimumIou, out string error,
                Action<string, int, int> checkpoint)
            {
                if (mode == 0)
                    return TryCompareOrthographicSilhouettesData(source, candidate, out minimumIou, out error, checkpoint);
                minimumIou = 1.0; error = null;
                if (!IsValidSilhouetteData(source) || !IsValidSilhouetteData(candidate))
                    return Fail("source/candidate does not meet readable single-submesh silhouette requirements", out error);
                if (task != null) worker.WaitForSourceChild(task); // Task completion publishes immutable masks.
                for (int view = 0; view < 3; view++)
                {
                    if (task == null) Prepare(view, checkpoint);
                    bool[] candidateMask;
                    string rasterError = errors[view];
                    if (rasterError != null || !TryRasterizeSilhouetteData(candidate, Axis(view), "candidate view " + view,
                            out candidateMask, out rasterError, checkpoint))
                        return Fail("orthographic silhouette view " + view + ": " + rasterError, out error);
                    int intersection = 0, union = 0;
                    bool[] sourceMask = masks[view];
                    for (int i = 0; i < sourceMask.Length; i++)
                    {
                        if (sourceMask[i] && candidateMask[i]) intersection++;
                        if (sourceMask[i] || candidateMask[i]) union++;
                        if ((i & 255) == 255 || i + 1 == sourceMask.Length)
                            Report(checkpoint, "comparing silhouette pixels view " + view, i + 1, sourceMask.Length);
                    }
                    if (union == 0) return Fail("orthographic silhouette view " + view + " is empty", out error);
                    double iou = intersection / (double)union;
                    minimumIou = Math.Min(minimumIou, iou);
                    if (iou < MinimumSilhouetteIou)
                        return Fail("view " + view + " IoU=" + iou.ToString("F4", CultureInfo.InvariantCulture) +
                            " is below " + MinimumSilhouetteIou.ToString("F2", CultureInfo.InvariantCulture), out error);
                }
                return true;
            }
            public void Dispose()
            {
                if (disposed) return;
                disposed = true;
                if (task != null)
                {
                    if (!task.IsCompleted) worker.Cancel();
                    try { task.GetAwaiter().GetResult(); }
                    catch (OperationCanceledException) { }
                }
                if (!editorFarCpuMeasurementsEnabled) return;
                var ci = CultureInfo.InvariantCulture;
                string row = string.Join("\t", new[] { name, editorFarSilhouetteMode.ToString(),
                    ((Stopwatch.GetTimestamp()-started)*1000.0/Stopwatch.Frequency).ToString("R",ci),
                    (EditorThreadCpuMilliseconds()-cpuStart).ToString("R",ci),
                    childCpuMilliseconds.ToString("R",ci), childWallMilliseconds.ToString("R",ci),
                    (GC.GetAllocatedBytesForCurrentThread()-allocationStart).ToString(), childAllocatedBytes.ToString(),
                    sourceRasterizations.ToString(), (childStarted==0 ? 0 : (childStarted-started)*1000.0/Stopwatch.Frequency).ToString("R",ci),
                    (childEnded==0 ? 0 : (childEnded-started)*1000.0/Stopwatch.Frequency).ToString("R",ci) });
                RecordEditorFarCpuMeasurement(row);
            }
        }
    }
}
#endif
