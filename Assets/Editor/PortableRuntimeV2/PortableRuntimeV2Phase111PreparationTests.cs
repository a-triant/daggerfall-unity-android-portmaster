#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Threading;
using NUnit.Framework;
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2.Tests
{
    public class PortableRuntimeV2Phase111PreparationTests
    {
        private static readonly Type Cooker = typeof(PortableRuntimeV2RuntimeCookerPoc);
        private const BindingFlags Members = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
        private const BindingFlags Statics = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;
        private static object New(string type) => Activator.CreateInstance(Cooker.GetNestedType(type, BindingFlags.NonPublic), true);
        private static void Set(object value, string name, object field) => value.GetType().GetField(name, Members).SetValue(value, field);
        private static object Get(object value, string name) => value.GetType().GetField(name, Members).GetValue(value);
        private static object Call(object value, string name, params object[] args) => value.GetType().GetMethod(name, Members).Invoke(value, args);

        [Test]
        public void ResumingLongPauseStartsFreshWorkerLivenessWindow()
        {
            Type type = Cooker.Assembly.GetType("DaggerfallWorkshop.PortableRuntimeV2.PortableRuntimeV2FarWorkerSignal", true);
            object signal = Activator.CreateInstance(type, true);
            try
            {
                Call(signal, "RequestPause");
                Set(signal, "lastCheckpointTicks", System.Diagnostics.Stopwatch.GetTimestamp() -
                    120L * System.Diagnostics.Stopwatch.Frequency);
                Assert.IsFalse((bool)Call(signal, "TryCancelIfStalled", 30000));
                Call(signal, "Resume");
                Assert.IsFalse((bool)Call(signal, "TryCancelIfStalled", 30000));
                Assert.IsFalse((bool)type.GetProperty("IsCancellationRequested", Members).GetValue(signal));
                Set(signal, "lastCheckpointTicks", System.Diagnostics.Stopwatch.GetTimestamp() -
                    120L * System.Diagnostics.Stopwatch.Frequency);
                Assert.IsTrue((bool)Call(signal, "TryCancelIfStalled", 30000), "Real post-resume stalls must still cancel");
            }
            finally { ((IDisposable)signal).Dispose(); }
        }

        [Test]
        public void TimerExcludesAcknowledgedPauseAndClosedTimeAndRetainsAccumulatedDuration()
        {
            object clock = New("ActiveJobClock");
            Call(clock, "Start", 12d);
            Thread.Sleep(25);
            Call(clock, "Pause");
            double held = (double)clock.GetType().GetProperty("Seconds").GetValue(clock);
            Thread.Sleep(35);
            Assert.AreEqual(held, clock.GetType().GetProperty("Seconds").GetValue(clock));
            Call(clock, "Resume");
            Thread.Sleep(25);
            Call(clock, "Stop");
            double stopped = (double)clock.GetType().GetProperty("Seconds").GetValue(clock);
            Assert.Greater(stopped, held + 0.015);
            Thread.Sleep(25);
            Assert.AreEqual(stopped, clock.GetType().GetProperty("Seconds").GetValue(clock));
            Call(clock, "Start", stopped);
            Assert.GreaterOrEqual((double)clock.GetType().GetProperty("Seconds").GetValue(clock), stopped);
        }

        [Test]
        public void RecoloredPrivateProxyMatchesFreshBuilderAndRejectsSharedVertexConflicts()
        {
            Mesh source = new Mesh { vertices = new[] { Vector3.zero, Vector3.right, Vector3.up, Vector3.one },
                normals = new[] { Vector3.forward, Vector3.forward, Vector3.forward, Vector3.forward } };
            source.subMeshCount = 2;
            source.SetTriangles(new[] { 0, 1, 2 }, 0);
            source.SetTriangles(new[] { 1, 3, 2 }, 1);
            var a = new Color32(40, 60, 80, 255);
            var b = new Color32(80, 90, 100, 255);
            var built = PortableRuntimeV2ExteriorFarProxyMeshBuilder.Build(source, new[] { a, a });
            object prepared = New("FarPreparationContext");
            Mesh fresh = null;
            try
            {
                Assert.IsTrue(built.Succeeded, built.FailureDetail);
                Call(prepared, "KeepProxy", source, built.Mesh);
                object[] args = { source, new[] { b, b }, null, null };
                Assert.IsTrue((bool)Call(prepared, "TryRecolor", args));
                fresh = PortableRuntimeV2ExteriorFarProxyMeshBuilder.Build(source, new[] { b, b }).Mesh;
                CollectionAssert.AreEqual(fresh.colors32, ((Mesh)args[2]).colors32);
                CollectionAssert.AreEqual(fresh.vertices, ((Mesh)args[2]).vertices);
                args = new object[] { source, new[] { a, b }, null, null };
                Assert.IsFalse((bool)Call(prepared, "TryRecolor", args));
                StringAssert.Contains("conflicting", (string)args[3]);
            }
            finally
            {
                ((IDisposable)prepared).Dispose();
                UnityEngine.Object.DestroyImmediate(source);
                if (fresh != null) UnityEngine.Object.DestroyImmediate(fresh);
            }
        }

        [TestCase(1, 0, 96, 96, true)]
        [TestCase(2, 0, 96, 96, false)]
        [TestCase(2, 36, 1, 96, true)]
        [TestCase(2, 0, 2, 120, true)]
        public void TraversalSchemaNeverReinterpretsLegacyCursor(int schema, int condition, int rmb, int complete, bool expected)
        {
            object state = New("FarPrepareAllCheckpointState");
            Set(state, "Schema", schema); Set(state, "PlanHash", "plan"); Set(state, "InventoryHash", "inventory");
            Set(state, "InventoryCount", 876); Set(state, "BatchSize", schema == 1 ? 16 : 1);
            Set(state, "ConditionIndex", condition); Set(state, "BatchStart", rmb);
            Set(state, "Completed", complete); Set(state, "Succeeded", complete);
            object[] args = { state, "plan", "inventory", 876, 60, null };
            Assert.AreEqual(expected, Cooker.GetMethod("ValidateFarPrepareAllCheckpoint", Statics).Invoke(null, args), Convert.ToString(args[5]));
        }

        [Test]
        public void JournalIsBoundedAndBottomToleranceSurvivesResize()
        {
            Type manager = typeof(PortableRuntimeV2OptimizationManager);
            var bottom = manager.GetMethod("IsJournalAtBottom", Statics);
            Assert.IsTrue((bool)bottom.Invoke(null, new object[] { 998.5f, 1000f }));
            Assert.IsFalse((bool)bottom.Invoke(null, new object[] { 900f, 1000f }));
            Assert.IsTrue((bool)bottom.Invoke(null, new object[] { 900f, 800f }));
        }

        [Test]
        public void PreparedIdentityStillDependsOnEligibilityMaskAndPolicyClass()
        {
            Mesh source = new Mesh { vertices = new[] { Vector3.zero, Vector3.right, Vector3.up },
                normals = new[] { Vector3.forward, Vector3.forward, Vector3.forward }, triangles = new[] { 0, 1, 2 } };
            var color = new Color32(20, 40, 60, 255);
            Mesh proxy = PortableRuntimeV2ExteriorFarProxyMeshBuilder.Build(source, new[] { color }).Mesh;
            var host = new GameObject("Phase111 identity dependencies");
            object prepared = New("FarPreparationContext");
            try
            {
                var mesh = host.AddComponent<DaggerfallMesh>();
                Call(prepared, "KeepProxy", source, proxy);
                foreach (bool cap in new[] { false, true })
                foreach (ulong mask in new[] { 0UL, 1UL })
                foreach (int archives in new[] { 1, 9 })
                {
                    object[] args = { "BOOKAL02", source, new Material[] { null }, new[] { 1 }, archives, cap,
                        mask, mesh, proxy, new[] { 0.85f }, 17UL, null, null };
                    Assert.IsTrue((bool)Cooker.GetMethod("TryCreateFarSharedContext", Statics).Invoke(null, args), Convert.ToString(args[12]));
                    object[] warmArgs = new object[14];
                    Array.Copy(args, warmArgs, args.Length); warmArgs[13] = prepared;
                    Assert.IsTrue((bool)Cooker.GetMethod("TryCreateFarSharedContextCore", Statics).Invoke(null, warmArgs), Convert.ToString(warmArgs[12]));
                    foreach (string field in new[] { "GeometryIdentity", "SourceFingerprint", "MappingId", "PolicyFingerprint" })
                        Assert.AreEqual(Get(args[11], field), Get(warmArgs[11], field), field + " cap=" + cap + " mask=" + mask + " archives=" + archives);
                }
            }
            finally
            {
                ((IDisposable)prepared).Dispose();
                UnityEngine.Object.DestroyImmediate(source);
                UnityEngine.Object.DestroyImmediate(host);
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void InterruptedCoordinatorFreezesActiveTime(bool completedCurrentUnit)
        {
            Type cache = Cooker.GetNestedType("PocCache", BindingFlags.NonPublic);
            MethodInfo exchange = cache.GetMethod("ExchangeEditorRootForContractTesting", Statics);
            string folder = Path.Combine(Path.GetTempPath(), "PRV2_Phase111_Clock_" + Guid.NewGuid().ToString("N"));
            string prior = (string)exchange.Invoke(null, new object[] { folder });
            GameObject host = new GameObject("Phase111 stopped coordinator clock");
            host.SetActive(false);
            try
            {
                var driver = host.AddComponent<PortableRuntimeV2RuntimeCookerPoc>();
                Set(driver, "farPrepareAllActive", true);
                Set(driver, "farPrepareAllTracked", true);
                Set(driver, "farPrepareAllPlanHash", "0000000000000000");
                Set(driver, "farPrepareAllInventoryHash", "0000000000000000");
                Set(driver, "totalItems", 1);
                Set(driver, "completedItems", completedCurrentUnit ? 1 : 0);
                object clock = Get(driver, "activeClock");
                Call(clock, "Start", 5d);
                Call(driver, "FinishFarPrepareAllBatch");
                Assert.IsFalse((bool)Get(driver, "farPrepareAllActive"));
                double stopped = (double)clock.GetType().GetProperty("Seconds").GetValue(clock);
                Thread.Sleep(30);
                Assert.AreEqual(stopped, clock.GetType().GetProperty("Seconds").GetValue(clock),
                    "Neither interrupted unit nor next-unit failure may continue accumulating active time.");
            }
            finally
            {
                exchange.Invoke(null, new object[] { prior });
                UnityEngine.Object.DestroyImmediate(host);
                string temporary = Path.GetFullPath(Path.GetTempPath()).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
                Assert.IsTrue(Path.GetFullPath(folder).StartsWith(temporary, StringComparison.OrdinalIgnoreCase));
                if (Directory.Exists(folder)) Directory.Delete(folder, true);
            }
        }

        [Test]
        public void SourceInventoryRefusesTheNextEntryAtItsMemoryBound()
        {
            var files = new List<string>();
            MethodInfo add = Cooker.GetMethod("AddFarPreparationSource", Statics);
            for (int i = 0; i < 10000; i++) add.Invoke(null, new object[] { files, "source-" + i });
            var failure = Assert.Throws<TargetInvocationException>(() => add.Invoke(null, new object[] { files, "one-too-many" }));
            Assert.IsInstanceOf<InvalidOperationException>(failure.InnerException);
            Assert.AreEqual(10000, files.Count);
        }
    }
}
#endif
