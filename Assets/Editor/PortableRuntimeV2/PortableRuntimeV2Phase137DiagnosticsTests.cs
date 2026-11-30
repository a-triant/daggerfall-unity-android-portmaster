#if UNITY_EDITOR
using System;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using D = DaggerfallWorkshop.PortableRuntimeV2.PortableRuntimeV2FpsBottleneckDiagnostics;
using Object = UnityEngine.Object;
namespace DaggerfallWorkshop.PortableRuntimeV2.Editor
{
    public sealed class PortableRuntimeV2Phase137DiagnosticsTests
    {
        const BindingFlags S = BindingFlags.Static | BindingFlags.NonPublic;
        const BindingFlags I = BindingFlags.Instance | BindingFlags.NonPublic;
        sealed class Target : IPortableRuntimeV2ScreenSpaceTierTarget
        {
            public int Applications;
            public bool IsAlive { get { return true; } }
            public bool TryBeginTierOwnership(out Bounds b) { b = new Bounds(new Vector3(0, 0, 1000), Vector3.one); return true; }
            public bool TryApplyTier(PortableRuntimeV2ScreenSpaceTier tier) { Applications++; return true; }
            public bool TryRestoreTierOwnership() { return true; }
        }
        [TearDown] public void Cleanup() { D.Stop("test-cleanup"); }
        [Test] public void HistogramBoundsP95AndRetainsEverySample()
        {
            var a = new PortableRuntimeV2FpsAggregate();
            Assert.IsTrue(double.IsNaN(a.P95Upper));
            for (int i = 0; i < 95; i++) a.Add(3);
            for (int i = 0; i < 5; i++) a.Add(100);
            a.Add(double.NaN); a.Add(-1); a.Add(double.PositiveInfinity);
            Assert.AreEqual(100, a.Count); Assert.AreEqual(4, a.P95Upper);
            Assert.AreEqual(785, a.Sum); Assert.AreEqual(100, a.Maximum);
        }
        [Test] public void InactiveScopesDoNotInitializeCaptureOrAllocate()
        {
            D.Stop("before-test");
            // Warm the JIT before measuring only the inert scope path.
            using (D.Enter(PortableRuntimeV2FpsStage.Distance)) { }
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 1000; i++) using (D.Enter(PortableRuntimeV2FpsStage.Distance)) { }
            Assert.AreEqual(before, GC.GetAllocatedBytesForCurrentThread()); Assert.IsFalse(D.Active);
        }
        [Test] public void StationaryEvaluationDoesNotReapplyRenderersAndReapplicationInvalidatesSettling()
        {
            var go = new GameObject("Phase137 offscreen camera");
            var c = go.AddComponent<Camera>(); c.enabled = false; c.farClipPlane = 3000;
            var m = new PortableRuntimeV2ScreenSpaceTierManager(PortableRuntimeV2ScreenSpaceTierSettings.Default);
            try
            {
                var t = new Target(); string error; Assert.IsTrue(m.Register(t, out error), error);
                Assert.IsFalse(m.DiagnosticAllSampled); m.Evaluate(c, 1);
                Assert.IsTrue(m.DiagnosticAllSampled); int applications = t.Applications;
                for (int i = 1; i <= 100; i++) m.Evaluate(c, 1 + i * .11f);
                Assert.AreEqual(applications, t.Applications); Assert.AreEqual(101, m.TotalEvaluations);
                int revision = m.DiagnosticRevision; m.RequestCurrentTierReapplication();
                Assert.Greater(m.DiagnosticRevision, revision); Assert.IsFalse(m.DiagnosticAllSampled);
                m.Evaluate(c, 20); Assert.AreEqual(applications + 1, t.Applications); Assert.IsTrue(m.DiagnosticAllSampled);
            }
            finally { m.Dispose(); Object.DestroyImmediate(go); }
        }
        [Test] public void FullRegistryNeedsMultipleSweepsBeforeFreezeEligibility()
        {
            var go = new GameObject("Phase137 offscreen camera"); var c = go.AddComponent<Camera>(); c.enabled = false; c.farClipPlane = 3000;
            var m = new PortableRuntimeV2ScreenSpaceTierManager(PortableRuntimeV2ScreenSpaceTierSettings.Default);
            try
            {
                string error; for (int i = 0; i < 128; i++) Assert.IsTrue(m.Register(new Target(), out error), error);
                Assert.AreEqual(64, m.Evaluate(c, 1)); Assert.IsFalse(m.DiagnosticAllSampled);
                Assert.AreEqual(0, m.Evaluate(c, 1.05f)); Assert.AreEqual(64, m.Evaluate(c, 1.11f));
                Assert.IsTrue(m.DiagnosticAllSampled);
                m.ApplyWorldOffset(Vector3.one); Assert.IsFalse(m.DiagnosticAllSampled);
            }
            finally { m.Dispose(); Object.DestroyImmediate(go); }
        }
        [Test] public void ScopeFromReplacedCaptureCannotContaminateNewCapture()
        {
            D.Start(PortableRuntimeV2FpsMode.Normal); var stale = D.Enter(PortableRuntimeV2FpsStage.Distance);
            D.Start(PortableRuntimeV2FpsMode.Normal); stale.Dispose();
            var all = (PortableRuntimeV2FpsAggregate[,])typeof(D).GetField("stages", S).GetValue(null);
            Assert.AreEqual(0, all[0,(int)PortableRuntimeV2FpsStage.Distance].Count);
            Assert.IsFalse(D.FreezeEvaluation); D.Stop("cancelled"); Assert.IsFalse(D.FreezeEvaluation);
        }
        [Test] public void FrozenFlagExistsOnlyInsideMeasuredWindowAndStopRestoresIt()
        {
            D.Start(PortableRuntimeV2FpsMode.FreezeTiers); Assert.IsFalse(D.FreezeEvaluation);
            typeof(D).GetField("measuring", S).SetValue(null, true); Assert.IsTrue(D.FreezeEvaluation);
            D.Stop("test-invalidation"); Assert.IsFalse(D.FreezeEvaluation);
        }
        [Test] public void SnowRendererIsolationRestoresExactEnabledStates()
        {
            var root = new GameObject("Phase137 snow fixture");
            var a = new GameObject("a"); a.transform.SetParent(root.transform); a.AddComponent<ParticleSystem>();
            var b = new GameObject("b"); b.transform.SetParent(root.transform); b.AddComponent<ParticleSystem>();
            var am = a.GetComponent<ParticleSystem>().main; am.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
            var bm = b.GetComponent<ParticleSystem>().main; bm.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
            var ar = a.GetComponent<ParticleSystemRenderer>(); var br = b.GetComponent<ParticleSystemRenderer>(); br.enabled = false;
            try
            {
                D.Start(PortableRuntimeV2FpsMode.SnowRenderOff);
                typeof(D).GetMethod("ApplySnowRoot", S).Invoke(null, new object[] { root });
                Assert.IsFalse(ar.enabled); Assert.IsFalse(br.enabled);
                D.Stop("restore-test"); Assert.IsTrue(ar.enabled); Assert.IsFalse(br.enabled);
            }
            finally { D.Stop("cleanup"); Object.DestroyImmediate(root); }
        }
        [Test] public void SnowSimulationIsolationPreservesPausedAndStoppedSystems()
        {
            var root = new GameObject("Phase137 snow fixture");
            var a = new GameObject("playing"); a.transform.SetParent(root.transform); var pa = a.AddComponent<ParticleSystem>();
            var b = new GameObject("paused"); b.transform.SetParent(root.transform); var pb = b.AddComponent<ParticleSystem>();
            var c = new GameObject("stopped"); c.transform.SetParent(root.transform); var pc = c.AddComponent<ParticleSystem>();
            pa.Play(false); pb.Play(false); pb.Pause(false); pc.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            try
            {
                D.Start(PortableRuntimeV2FpsMode.SnowPauseSimulation);
                typeof(D).GetMethod("ApplySnowRoot", S).Invoke(null, new object[] { root });
                Assert.IsTrue(pa.isPaused); Assert.IsTrue(pb.isPaused); Assert.IsTrue(pc.isStopped);
                D.Stop("restore-test"); Assert.IsTrue(pa.isPlaying); Assert.IsTrue(pb.isPaused); Assert.IsTrue(pc.isStopped);
            }
            finally { D.Stop("cleanup"); Object.DestroyImmediate(root); }
        }
        [Test] public void DiagnosticMenuUsesExistingModalNavigationAndReturnsToSettings()
        {
            var go = new GameObject("Phase137 diagnostic menu fixture"); go.SetActive(false);
            try
            {
                var manager = go.AddComponent<PortableRuntimeV2OptimizationManager>(); var type = manager.GetType();
                var page = type.GetNestedType("Page",BindingFlags.NonPublic);
                void Set(string name,object value) { type.GetField(name,I).SetValue(manager,value); }
                object Call(string name,params object[] args) { return type.GetMethod(name,I).Invoke(manager,args); }
                Set("page",Enum.Parse(page,"OptimizationSettings")); Set("selectedRow",4); Call("ActivateSelected");
                Assert.AreEqual("FpsDiagnostics",type.GetField("page",I).GetValue(manager).ToString());
                Assert.AreEqual(5,type.GetField("selectedRow",I).GetValue(manager)); Assert.AreEqual(6,Call("GetCurrentRowCount"));
                Call("ApplyNavigationDirection",-1); Assert.AreEqual(4,type.GetField("selectedRow",I).GetValue(manager));
                Call("GoBack"); Assert.AreEqual("OptimizationSettings",type.GetField("page",I).GetValue(manager).ToString());
                Assert.AreEqual(4,type.GetField("selectedRow",I).GetValue(manager)); Assert.AreEqual(6,Call("GetCurrentRowCount"));
            }
            finally { Object.DestroyImmediate(go); }
        }
        // Synthetic mechanism timing only: no scene/save load, gameplay, rendering, or device inference.
        public static object RunLocalBenchmark()
        {
            var rows = new System.Collections.Generic.List<object>();
            foreach (int count in new[] { 20, 64, 512 })
            {
                var go = new GameObject("Phase137 disabled benchmark camera"); var camera = go.AddComponent<Camera>();
                camera.enabled = false; camera.farClipPlane = 3000;
                var manager = new PortableRuntimeV2ScreenSpaceTierManager(PortableRuntimeV2ScreenSpaceTierSettings.Default);
                try
                {
                    string error; for (int i = 0; i < count; i++) if (!manager.Register(new Target(), out error)) throw new Exception(error);
                    float time = 1;
                    for (int i = 0; i < 100; i++) { manager.Evaluate(camera,time); time += .125f; }
                    foreach (string mode in new[] { "disabled-A", "enabled-B", "disabled-A2" })
                    {
                        bool enabled = mode == "enabled-B";
                        if (enabled) D.Start(PortableRuntimeV2FpsMode.Normal);
                        var samples = new double[1000]; long allocationsBefore = GC.GetAllocatedBytesForCurrentThread();
                        int evaluationsBefore = manager.TotalEvaluations; long total = 0;
                        for (int i = 0; i < samples.Length; i++)
                        {
                            long start = System.Diagnostics.Stopwatch.GetTimestamp();
                            manager.Evaluate(camera,time); time += .125f;
                            long ticks = System.Diagnostics.Stopwatch.GetTimestamp()-start; total += ticks;
                            samples[i] = ticks * (1000000d/System.Diagnostics.Stopwatch.Frequency);
                        }
                        long allocated = GC.GetAllocatedBytesForCurrentThread()-allocationsBefore;
                        Array.Sort(samples);
                        rows.Add(new { targets=count, mode, ticks=samples.Length, evaluations=manager.TotalEvaluations-evaluationsBefore,
                            averageUs=total*(1000000d/System.Diagnostics.Stopwatch.Frequency)/samples.Length,
                            p95Us=samples[949], maxUs=samples[999], allocatedBytes=allocated });
                        if (enabled) D.Stop("synthetic-benchmark-only");
                    }
                }
                finally { D.Stop("cleanup"); manager.Dispose(); Object.DestroyImmediate(go); }
            }
            return rows;
        }
        [Test] public void CensusSeparatesProvenanceActivationAndSourceSuppression()
        {
            var root = new GameObject("Phase137 synthetic target"); root.SetActive(false);
            var sourceGo = new GameObject("source"); sourceGo.transform.SetParent(root.transform);
            var proxyGo = new GameObject("proxy"); proxyGo.transform.SetParent(root.transform);
            var mesh = new Mesh();
            try
            {
                var target = root.AddComponent<PortableRuntimeV2StockCombinedModelsTierTarget>();
                var source = sourceGo.AddComponent<MeshRenderer>(); var proxy = proxyGo.AddComponent<MeshRenderer>();
                void Set(string name, object value) { typeof(PortableRuntimeV2StockCombinedModelsTierTarget).GetField(name,I).SetValue(target,value); }
                Set("sourceRenderer", source); Set("farProxyRenderer", proxy); Set("farProxyMesh",mesh);
                Set("requestedTier", PortableRuntimeV2ScreenSpaceTier.Far); Set("farProxyUsesDeviceCache",true); Set("DiagnosticFarCacheKind",1);
                target.enabled = false; root.SetActive(true); source.enabled = false; proxy.enabled = true;
                var method = target.GetType().GetMethod("AppendFpsCensus", I);
                PortableRuntimeV2FpsCensus Read() { var args = new object[] { new System.Text.StringBuilder(), new PortableRuntimeV2FpsCensus() }; method.Invoke(target,args); return (PortableRuntimeV2FpsCensus)args[1]; }
                var a = Read(); Assert.AreEqual(1,a.Shared); Assert.AreEqual(1,a.Suppressed); Assert.AreEqual(0,a.StockSource);
                Set("DiagnosticFarCacheKind",2); var b = Read(); Assert.AreEqual(0,b.Shared); Assert.AreEqual(1,b.Legacy);
                Set("farProxyUsesDeviceCache",false); var c = Read(); Assert.AreEqual(1,c.UnknownOrGeneric); Assert.AreEqual(0,c.Legacy);
                proxy.enabled = false; source.enabled = true; var d = Read(); Assert.AreEqual(0,d.Active); Assert.AreEqual(0,d.Suppressed); Assert.AreEqual(1,d.StockSource);
            }
            finally { Object.DestroyImmediate(root); Object.DestroyImmediate(mesh); }
        }
    }
}
#endif
