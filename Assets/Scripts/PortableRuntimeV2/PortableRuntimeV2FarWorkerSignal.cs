using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    /// <summary>
    /// Bounded pause/cancel and liveness signal shared by FAR CPU workers.
    /// The worker polls at algorithm checkpoints; it never needs Unity's main
    /// thread or a shared thread-pool worker to release a pause.
    /// </summary>
    internal sealed class PortableRuntimeV2FarWorkerSignal : IDisposable
    {
        private readonly ManualResetEventSlim resumeGate = new ManualResetEventSlim(true);
        private int pauseRequested;
        private int cancelRequested;
        private int stallCancellationRequested;
        private long lastCheckpointTicks;
        private long cancellationStartedTicks;

        internal PortableRuntimeV2FarWorkerSignal()
        {
            lastCheckpointTicks = Stopwatch.GetTimestamp();
        }

        internal bool IsPaused
        {
            get { return Volatile.Read(ref pauseRequested) != 0; }
        }

        internal bool IsCancellationRequested
        {
            get { return Volatile.Read(ref cancelRequested) != 0; }
        }

        internal void RequestPause()
        {
            Interlocked.Exchange(ref pauseRequested, 1);
            resumeGate.Reset();
        }

        internal void Resume()
        {
            // Paused time is not a liveness failure. Refresh before publishing
            // the resumed state so the main thread cannot cancel a long pause.
            MarkProgress();
            Interlocked.Exchange(ref pauseRequested, 0);
            resumeGate.Set();
        }

        internal void Cancel()
        {
            Interlocked.Exchange(ref cancelRequested, 1);
            Interlocked.Exchange(ref pauseRequested, 0);
            resumeGate.Set();
        }

        internal void Checkpoint()
        {
            if (IsCancellationRequested)
                throw new OperationCanceledException("FAR worker cancelled at a bounded checkpoint.");

            while (IsPaused)
            {
                resumeGate.Wait();
                if (IsCancellationRequested)
                    throw new OperationCanceledException("FAR worker cancelled while paused at a bounded checkpoint.");
            }
        }

        internal void MarkProgress()
        {
            Interlocked.Exchange(ref lastCheckpointTicks, Stopwatch.GetTimestamp());
        }

        internal bool TryCancelIfStalled(int stallTimeoutMilliseconds)
        {
            if (stallTimeoutMilliseconds <= 0 || IsPaused || IsCancellationRequested)
                return false;

            long now = Stopwatch.GetTimestamp();
            long last = Interlocked.Read(ref lastCheckpointTicks);
            long timeoutTicks = (long)(stallTimeoutMilliseconds * (double)Stopwatch.Frequency / 1000d);
            if (now - last < timeoutTicks ||
                Interlocked.CompareExchange(ref stallCancellationRequested, 1, 0) != 0)
                return false;

            Interlocked.Exchange(ref cancellationStartedTicks, now);
            Cancel();
            return true;
        }

        internal bool IsStallCancellationExpired(int graceMilliseconds)
        {
            if (graceMilliseconds < 0 || Volatile.Read(ref stallCancellationRequested) == 0)
                return false;

            long now = Stopwatch.GetTimestamp();
            long started = Interlocked.Read(ref cancellationStartedTicks);
            long graceTicks = (long)(graceMilliseconds * (double)Stopwatch.Frequency / 1000d);
            return now - started >= graceTicks;
        }

        internal static Task<T> StartDedicated<T>(Func<T> work)
        {
            if (work == null)
                throw new ArgumentNullException("work");

            return Task.Factory.StartNew(
                work,
                CancellationToken.None,
                TaskCreationOptions.LongRunning,
                TaskScheduler.Default);
        }

        internal static bool CanPublishResult(Task task, bool cancelled, string error)
        {
            return task != null && task.Status == TaskStatus.RanToCompletion &&
                !cancelled && string.IsNullOrEmpty(error);
        }

        internal static bool ShouldPublishProgress(
            bool stageChanged,
            bool attemptRestarted,
            bool stageCompleted,
            long nowTicks,
            long lastPublishedTicks,
            int intervalMilliseconds)
        {
            if (stageChanged || attemptRestarted || stageCompleted || intervalMilliseconds <= 0)
                return true;

            long intervalTicks = (long)(intervalMilliseconds * (double)Stopwatch.Frequency / 1000d);
            return nowTicks - lastPublishedTicks >= intervalTicks;
        }

        public void Dispose()
        {
            resumeGate.Dispose();
        }
    }
}
