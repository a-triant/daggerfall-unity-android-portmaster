#if UNITY_EDITOR
using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    public sealed class PortableRuntimeV2FarRasterWorkerContractTests
    {
        private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private const BindingFlags PrivateStatic = BindingFlags.Static | BindingFlags.NonPublic;

        [Test]
        public void FarWorkerUsesDedicatedThreadAndFaultsComplete()
        {
            Task<bool> dedicated = StartDedicated(() => Thread.CurrentThread.IsThreadPoolThread);
            Assert.IsTrue(SpinWait.SpinUntil(() => dedicated.IsCompleted, 3000), "dedicated FAR worker did not complete");
            Assert.IsFalse(dedicated.GetAwaiter().GetResult(), "FAR worker used a shared thread-pool worker");

            Task<int> injectedFailure = StartDedicated<int>(() => { throw new InvalidOperationException("injected worker failure"); });
            Assert.IsTrue(SpinWait.SpinUntil(() => injectedFailure.IsCompleted, 3000), "faulted FAR worker did not signal completion");
            Assert.IsTrue(injectedFailure.IsFaulted);
            Assert.IsFalse(CanPublish(injectedFailure, false, null), "faulted worker output must never be publishable");
            Assert.Throws<InvalidOperationException>(() => injectedFailure.GetAwaiter().GetResult());
        }

        [Test]
        public void CancellationDuringActualRasterizationCompletesWithoutPublishableOutput()
        {
            Type signalType = GetSignalType();
            object signal = Activator.CreateInstance(signalType, true);
            Action checkpoint = BindAction(signalType, signal, "Checkpoint");
            Action markProgress = BindAction(signalType, signal, "MarkProgress");
            Action cancel = BindAction(signalType, signal, "Cancel");
            ManualResetEventSlim callbackEntered = new ManualResetEventSlim(false);
            ManualResetEventSlim releaseCallback = new ManualResetEventSlim(false);
            int callbackCount = 0;
            string rasterStage = null;
            bool rasterStageIdentityStable = true;
            Task<bool> rasterTask = null;
            try
            {
                object data = CreateRasterData();
                MethodInfo rasterize = typeof(PortableRuntimeV2RuntimeCookerPoc).GetMethod(
                    "TryRasterizeSilhouetteData", PrivateStatic);
                Assert.IsNotNull(rasterize);
                Action<string, int, int> progress = (stage, completed, total) =>
                {
                    if (rasterStage == null)
                        rasterStage = stage;
                    else if (!ReferenceEquals(rasterStage, stage))
                        rasterStageIdentityStable = false;
                    checkpoint();
                    if (Interlocked.Increment(ref callbackCount) == 3)
                    {
                        callbackEntered.Set();
                        releaseCallback.Wait(3000);
                    }
                    markProgress();
                };
                rasterTask = StartDedicated(() => (bool)rasterize.Invoke(null, new object[]
                {
                    data, Vector3.forward, "candidate view 1", null, null, progress,
                }));

                Assert.IsTrue(callbackEntered.Wait(3000), "raster worker did not reach candidate-view work");
                cancel();
                releaseCallback.Set();
                Assert.IsTrue(SpinWait.SpinUntil(() => rasterTask.IsCompleted, 3000), "cancelled raster worker did not signal completion");
                Assert.IsTrue(rasterTask.IsFaulted, "cooperative raster cancellation must unwind the work item");
                Assert.IsFalse(CanPublish(rasterTask, false, null), "cancelled raster output must not be published");
                Assert.IsTrue(rasterStageIdentityStable, "per-triangle progress must reuse one stage string");
            }
            finally
            {
                cancel();
                releaseCallback.Set();
                if (rasterTask != null)
                    SpinWait.SpinUntil(() => rasterTask.IsCompleted, 3000);
                callbackEntered.Dispose();
                releaseCallback.Dispose();
                (signal as IDisposable).Dispose();
            }
        }

        [Test]
        public void WatchdogCancellationExitsAtCheckpointAndStallRemainsFailClosed()
        {
            Type signalType = GetSignalType();
            object signal = Activator.CreateInstance(signalType, true);
            try
            {
                MethodInfo tryCancel = signalType.GetMethod("TryCancelIfStalled", PrivateInstance);
                MethodInfo graceExpired = signalType.GetMethod("IsStallCancellationExpired", PrivateInstance);
                Assert.IsNotNull(tryCancel);
                Assert.IsNotNull(graceExpired);
                Thread.Sleep(20);
                Assert.IsTrue((bool)tryCancel.Invoke(signal, new object[] { 1 }), "stalled work was not detected");
                Assert.IsTrue((bool)graceExpired.Invoke(signal, new object[] { 0 }), "bounded cancellation grace was not enforced");
                Action checkpoint = BindAction(signalType, signal, "Checkpoint");
                Assert.Throws<OperationCanceledException>(() => checkpoint());

                TaskCompletionSource<int> pending = new TaskCompletionSource<int>();
                Assert.IsFalse(CanPublish(pending.Task, false, null), "pending task output must not be published");
                Assert.IsFalse(CanPublish(Task.FromResult(1), true, null), "cancelled output must not be published");
                Assert.IsFalse(CanPublish(Task.FromResult(1), false, "strict validation failed"),
                    "strict-validation failure must not be published");
                Assert.IsTrue(CanPublish(Task.FromResult(1), false, null), "completed valid work should remain eligible for later strict gates");
            }
            finally
            {
                (signal as IDisposable).Dispose();
            }
        }

        [Test]
        public void PauseResumeSignalDoesNotLoseWakeup()
        {
            Type signalType = GetSignalType();
            object signal = Activator.CreateInstance(signalType, true);
            try
            {
                Action pause = BindAction(signalType, signal, "RequestPause");
                Action resume = BindAction(signalType, signal, "Resume");
                Action checkpoint = BindAction(signalType, signal, "Checkpoint");
                pause();
                ManualResetEventSlim entered = new ManualResetEventSlim(false);
                Task<bool> pausedTask = StartDedicated(() =>
                {
                    entered.Set();
                    checkpoint();
                    return true;
                });
                Assert.IsTrue(entered.Wait(3000));
                resume();
                Assert.IsTrue(SpinWait.SpinUntil(() => pausedTask.IsCompleted, 3000), "resumed worker did not wake");
                Assert.IsTrue(pausedTask.GetAwaiter().GetResult());
                entered.Dispose();
            }
            finally
            {
                (signal as IDisposable).Dispose();
            }
        }

        [Test]
        public void JobStatusReturnsWhileWorkerStatusGateIsContended()
        {
            GameObject root = new GameObject("FAR worker status gate contract");
            ManualResetEventSlim gateHeld = new ManualResetEventSlim(false);
            ManualResetEventSlim releaseGate = new ManualResetEventSlim(false);
            ManualResetEventSlim workerInvoking = new ManualResetEventSlim(false);
            Task<bool> gateTask = null;
            Task<bool> reportTask = null;
            object worker = null;
            try
            {
                PortableRuntimeV2RuntimeCookerPoc host = root.AddComponent<PortableRuntimeV2RuntimeCookerPoc>();
                object gate = typeof(PortableRuntimeV2RuntimeCookerPoc)
                    .GetField("statusGate", PrivateInstance).GetValue(host);
                Type workerType = typeof(PortableRuntimeV2RuntimeCookerPoc)
                    .GetNestedType("FarWorkerControl", BindingFlags.NonPublic);
                worker = Activator.CreateInstance(workerType, PrivateInstance, null, new object[] { host }, null);
                MethodInfo report = workerType.GetMethod("Report", BindingFlags.Instance | BindingFlags.Public);
                gateTask = StartDedicated(() =>
                {
                    System.Threading.Monitor.Enter(gate);
                    try
                    {
                        gateHeld.Set();
                        releaseGate.Wait(3000);
                    }
                    finally
                    {
                        System.Threading.Monitor.Exit(gate);
                    }
                    return true;
                });
                Assert.IsTrue(gateHeld.Wait(3000), "status gate blocker did not start");

                reportTask = StartDedicated(() =>
                {
                    workerInvoking.Set();
                    report.Invoke(worker, new object[] { "rasterizing candidate view 1", 1, 128 });
                    return true;
                });
                Assert.IsTrue(workerInvoking.Wait(3000), "worker did not reach status publication");
                Stopwatch timer = Stopwatch.StartNew();
                PortableRuntimeV2RuntimeCookerPoc.GetJobStatus();
                timer.Stop();
                Assert.Less(timer.ElapsedMilliseconds, 1000,
                    "main-thread status polling must not block behind the worker status gate");

                releaseGate.Set();
                Assert.IsTrue(SpinWait.SpinUntil(() => reportTask.IsCompleted, 3000),
                    "worker did not resume after status contention cleared");
                Assert.IsFalse(reportTask.IsFaulted, "worker progress publication faulted");
            }
            finally
            {
                releaseGate.Set();
                if (reportTask != null)
                    SpinWait.SpinUntil(() => reportTask.IsCompleted, 3000);
                if (gateTask != null)
                    SpinWait.SpinUntil(() => gateTask.IsCompleted, 3000);
                if (worker != null)
                {
                    MethodInfo dispose = worker.GetType().GetMethod("Dispose", BindingFlags.Instance | BindingFlags.Public);
                    if (dispose != null)
                        dispose.Invoke(worker, null);
                }
                UnityEngine.Object.DestroyImmediate(root);
                gateHeld.Dispose();
                releaseGate.Dispose();
                workerInvoking.Dispose();
            }
        }

        [Test]
        public void WorkerProgressPublicationIsThrottledButBoundaryUpdatesAreImmediate()
        {
            Type signalType = GetSignalType();
            MethodInfo shouldPublish = signalType.GetMethod("ShouldPublishProgress", PrivateStatic);
            Assert.IsNotNull(shouldPublish);
            long now = 1000;
            Assert.IsTrue((bool)shouldPublish.Invoke(null, new object[] { true, false, false, now, now, 200 }));
            Assert.IsFalse((bool)shouldPublish.Invoke(null, new object[] { false, false, false, now + 10, now, 200 }));
            Assert.IsTrue((bool)shouldPublish.Invoke(null, new object[] { false, false, true, now + 10, now, 200 }));
            Assert.IsTrue((bool)shouldPublish.Invoke(null, new object[] { false, true, false, now + 10, now, 200 }));
        }

        [Test]
        public void FailedWorkerResultGatePrecedesAtomicFarCachePublication()
        {
            string sourcePath = Path.Combine(Application.dataPath,
                "Scripts/PortableRuntimeV2/PortableRuntimeV2RuntimeCookerPoc.cs");
            string source = File.ReadAllText(sourcePath);
            int routine = source.IndexOf("private IEnumerator ProcessFarTargetRoutine(", StringComparison.Ordinal);
            Assert.GreaterOrEqual(routine, 0, "FAR coroutine path was not found");
            int gate = source.IndexOf("CanPublishResult(", routine, StringComparison.Ordinal);
            int publication = source.IndexOf("PocCache.TryWrite(\"far\"", routine, StringComparison.Ordinal);
            Assert.Greater(gate, routine, "FAR worker result gate was not found in the active coroutine");
            Assert.Greater(publication, gate, "FAR cache publication must follow the fail-closed worker result gate");
        }

        private static object CreateRasterData()
        {
            Type dataType = typeof(PortableRuntimeV2RuntimeCookerPoc).GetNestedType(
                "MeshCpuData", BindingFlags.NonPublic);
            Assert.IsNotNull(dataType);
            object data = Activator.CreateInstance(dataType, true);
            Vector3[] vertices = new Vector3[3];
            vertices[0] = new Vector3(0.1f, 0.1f, 0f);
            vertices[1] = new Vector3(0.6f, 0.1f, 0f);
            vertices[2] = new Vector3(0.1f, 0.6f, 0f);
            int[] indices = new int[3 * 128];
            for (int i = 0; i < indices.Length; i += 3)
            {
                indices[i] = 0;
                indices[i + 1] = 1;
                indices[i + 2] = 2;
            }
            dataType.GetField("Vertices", PrivateInstance).SetValue(data, vertices);
            dataType.GetField("Indices", PrivateInstance).SetValue(data, indices);
            dataType.GetField("Bounds", PrivateInstance).SetValue(data, new Bounds(new Vector3(0.35f, 0.35f, 0f), new Vector3(0.6f, 0.6f, 0.1f)));
            return data;
        }

        private static Type GetSignalType()
        {
            Type type = typeof(PortableRuntimeV2RuntimeCookerPoc).Assembly.GetType(
                "DaggerfallWorkshop.PortableRuntimeV2.PortableRuntimeV2FarWorkerSignal");
            Assert.IsNotNull(type);
            return type;
        }

        private static Action BindAction(Type signalType, object signal, string methodName)
        {
            MethodInfo method = signalType.GetMethod(methodName, PrivateInstance);
            Assert.IsNotNull(method);
            return (Action)method.CreateDelegate(typeof(Action), signal);
        }

        private static Task<T> StartDedicated<T>(Func<T> work)
        {
            MethodInfo method = GetSignalType().GetMethod("StartDedicated", PrivateStatic);
            Assert.IsNotNull(method);
            return (Task<T>)method.MakeGenericMethod(typeof(T)).Invoke(null, new object[] { work });
        }

        private static bool CanPublish(Task task, bool cancelled, string error)
        {
            MethodInfo method = GetSignalType().GetMethod("CanPublishResult", PrivateStatic);
            Assert.IsNotNull(method);
            return (bool)method.Invoke(null, new object[] { task, cancelled, error });
        }
    }
}
#endif
