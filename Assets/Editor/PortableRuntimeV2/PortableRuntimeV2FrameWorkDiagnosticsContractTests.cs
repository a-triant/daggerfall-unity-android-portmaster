#if UNITY_EDITOR
using System;
using System.Text.RegularExpressions;
using System.Reflection;
using UnityEditor;
using UnityEditorInternal;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;
using UnityEngine.TestTools;

using DaggerfallWorkshop.PortableRuntimeV2;

namespace DaggerfallWorkshop.PortableRuntimeV2.Editor
{
    public sealed class PortableRuntimeV2FrameWorkDiagnosticsContractTests
    {
        [SetUp]
        public void SetUp()
        {
            PortableRuntimeV2FrameWorkDiagnostics.ResetForTests();
        }

        [TearDown]
        public void TearDown()
        {
            PortableRuntimeV2FrameWorkDiagnostics.ResetForTests();
        }

        [Test]
        public void CaptureBoundsClampToPositiveFiniteWindows()
        {
            Assert.AreEqual(1, PortableRuntimeV2FrameWorkDiagnostics.ClampWarmupFrames(0));
            Assert.AreEqual(
                PortableRuntimeV2FrameWorkDiagnostics.MaximumWarmupFrames,
                PortableRuntimeV2FrameWorkDiagnostics.ClampWarmupFrames(int.MaxValue));
            Assert.AreEqual(1, PortableRuntimeV2FrameWorkDiagnostics.ClampMeasuredFrames(-1));
            Assert.AreEqual(
                PortableRuntimeV2FrameWorkDiagnostics.MaximumMeasuredFrames,
                PortableRuntimeV2FrameWorkDiagnostics.ClampMeasuredFrames(int.MaxValue));
        }

        [Test]
        public void PerSecondRateIsZeroForNonPositiveElapsedTime()
        {
            Assert.AreEqual(
                0.0,
                PortableRuntimeV2FrameWorkDiagnostics.ComputePerSecond(100, 0.0));
            Assert.AreEqual(
                0.0,
                PortableRuntimeV2FrameWorkDiagnostics.ComputePerSecond(100, -1.0));
            Assert.AreEqual(
                20.0,
                PortableRuntimeV2FrameWorkDiagnostics.ComputePerSecond(100, 5.0));
        }

        [Test]
        public void ReleaseEquivalentDiagnosticsRequireTheDedicatedCompileDefine()
        {
            Assert.AreEqual(
                "PORTABLE_RUNTIME_V2_FRAMEWORK_DIAGNOSTICS",
                PortableRuntimeV2FrameWorkDiagnostics.ReleaseEquivalentCompileDefine);
#if PORTABLE_RUNTIME_V2_FRAMEWORK_DIAGNOSTICS
            Assert.IsTrue(
                PortableRuntimeV2FrameWorkDiagnostics.ReleaseEquivalentDiagnosticsCompiled);
#else
            Assert.IsFalse(
                PortableRuntimeV2FrameWorkDiagnostics.ReleaseEquivalentDiagnosticsCompiled);
#endif
        }

        [Test]
        public void ProfilerRecorderControlIsNarrowAndPreservesSourceDiagnostics()
        {
            Assert.AreEqual(
                "PORTABLE_RUNTIME_V2_FRAMEWORK_NO_PROFILER_RECORDER",
                PortableRuntimeV2FrameWorkDiagnostics.NoProfilerRecorderCompileDefine);
            Assert.IsTrue(
                PortableRuntimeV2FrameWorkDiagnostics.SourceOwnedDiagnosticsCompiled);
#if PORTABLE_RUNTIME_V2_FRAMEWORK_NO_PROFILER_RECORDER
            Assert.IsFalse(
                PortableRuntimeV2FrameWorkDiagnostics.ProfilerRecorderMetricLayerCompiled);
            Assert.AreEqual(
                "DISABLED",
                PortableRuntimeV2FrameWorkDiagnostics.ProfilerRecorderMetricLayerState);
#else
            Assert.IsTrue(
                PortableRuntimeV2FrameWorkDiagnostics.ProfilerRecorderMetricLayerCompiled);
            Assert.AreEqual(
                "ENABLED",
                PortableRuntimeV2FrameWorkDiagnostics.ProfilerRecorderMetricLayerState);
#endif
        }

        [Test]
        public void AutomaticCaptureSuppressionAllowsOnlyGuardedAbaRecorderArm()
        {
            bool previousSuppression =
                PortableRuntimeV2FrameWorkDiagnostics.AutomaticCaptureSuppressed;
            PortableRuntimeV2FrameWorkDiagnostics.AutomaticCaptureSuppressed = true;
            try
            {
                Assert.IsFalse(
                    PortableRuntimeV2FrameWorkDiagnostics.Arm(1, 1, "suppressed-manual-contract"),
                    "An unrelated manual capture must not take the guarded A/B/A recorder window.");
                Assert.IsTrue(
                    PortableRuntimeV2FrameWorkDiagnostics.ArmGuardedAbaCapture(
                        1,
                        1,
                        "RMB-ABA-contract"),
                    "The guarded A/B/A owner must remain able to arm its intended recorder window.");
                PortableRuntimeV2FrameWorkDiagnostics.Cancel("guarded-arm-contract-cleanup");
            }
            finally
            {
                if (PortableRuntimeV2FrameWorkDiagnostics.IsCapturing)
                    PortableRuntimeV2FrameWorkDiagnostics.Cancel("guarded-arm-contract-finally");
                PortableRuntimeV2FrameWorkDiagnostics.AutomaticCaptureSuppressed =
                    previousSuppression;
            }
        }

        [Test]
        public void VisibilitySnapshotDoesNotChangeRendererState()
        {
            GameObject cameraObject = new GameObject("Visibility Snapshot Test Camera");
            GameObject renderObject = GameObject.CreatePrimitive(PrimitiveType.Cube);
            try
            {
                cameraObject.tag = "MainCamera";
                Camera camera = cameraObject.AddComponent<Camera>();
                camera.nearClipPlane = 0.1f;
                camera.farClipPlane = 100.0f;
                renderObject.transform.position = new Vector3(0.0f, 0.0f, 10.0f);
                MeshRenderer renderer = renderObject.GetComponent<MeshRenderer>();
                renderer.enabled = true;
                renderer.forceRenderingOff = false;

                LogAssert.Expect(
                    LogType.Log,
                    new Regex("visibility\\.snapshot label=contract .*boundsCandidatesOnly=true"));
                PortableRuntimeV2VisibilityDiagnosticSnapshot.CaptureAndLog("contract");

                Assert.IsTrue(renderer.enabled);
                Assert.IsFalse(renderer.forceRenderingOff);
                Assert.IsTrue(camera.enabled);
            }
            finally
            {
                Object.DestroyImmediate(renderObject);
                Object.DestroyImmediate(cameraObject);
            }
        }

        [Test]
        public void EmptyManualCaptureCanBeCancelledWithoutLeavingRecorderActive()
        {
            Assert.IsTrue(
                PortableRuntimeV2FrameWorkDiagnostics.Arm(0, 0, "contract-test"));
            Assert.IsTrue(PortableRuntimeV2FrameWorkDiagnostics.IsCapturing);

            PortableRuntimeV2FrameWorkDiagnostics.Cancel("contract-test");

            Assert.IsFalse(PortableRuntimeV2FrameWorkDiagnostics.IsCapturing);
        }

[Test]
        public void Phase4CaptureLifecycleHookIsInitializedAndOwnershipScoped()
        {
            Type inspectorType = typeof(global::PortableRuntimeV2ProfilerRawInspector);
            MethodInfo initializeHook = inspectorType.GetMethod(
                "ResumeLiveTraceInspectorAfterDomainReload",
                BindingFlags.Static | BindingFlags.NonPublic);
            Assert.IsNotNull(initializeHook);
            Assert.IsNotNull(System.Attribute.GetCustomAttribute(
                initializeHook,
                typeof(InitializeOnLoadMethodAttribute)));

            MethodInfo armMenu = inspectorType.GetMethod(
                "ArmFrameWorkCaptureBeforePlay",
                BindingFlags.Static | BindingFlags.NonPublic);
            Assert.IsNotNull(armMenu);
            Assert.IsNotNull(System.Attribute.GetCustomAttribute(
                armMenu,
                typeof(MenuItem)));

            FieldInfo activeKeyField = inspectorType.GetField(
                "FrameWorkArmActiveKey",
                BindingFlags.Static | BindingFlags.NonPublic);
            Assert.IsNotNull(activeKeyField);
            string activeKey = (string)activeKeyField.GetRawConstantValue();

            MethodInfo stateChanged = inspectorType.GetMethod(
                "HandleFrameWorkCapturePlayModeStateChanged",
                BindingFlags.Static | BindingFlags.NonPublic);
            Assert.IsNotNull(stateChanged);

            SessionState.SetBool(activeKey, false);
            try
            {
                Assert.IsTrue(PortableRuntimeV2FrameWorkDiagnostics.Arm(
                    1, 1, "phase4-unowned-contract"));
                LogAssert.Expect(
                    LogType.Warning,
                    new Regex("Unowned capture remained active at EnteredEditMode"));
                stateChanged.Invoke(null, new object[] { PlayModeStateChange.EnteredEditMode });
                Assert.IsTrue(PortableRuntimeV2FrameWorkDiagnostics.IsCapturing);
                PortableRuntimeV2FrameWorkDiagnostics.Cancel("phase4-unowned-contract-cleanup");

                Assert.IsTrue(PortableRuntimeV2FrameWorkDiagnostics.Arm(
                    1, 1, "phase4-owned-contract"));
                SessionState.SetBool(activeKey, true);
                stateChanged.Invoke(null, new object[] { PlayModeStateChange.EnteredEditMode });
                Assert.IsFalse(PortableRuntimeV2FrameWorkDiagnostics.IsCapturing);
                Assert.IsFalse(SessionState.GetBool(activeKey, false));
            }
            finally
            {
                if (PortableRuntimeV2FrameWorkDiagnostics.IsCapturing)
                    PortableRuntimeV2FrameWorkDiagnostics.Cancel("phase4-contract-finally");
                SessionState.SetBool(activeKey, false);
            }
        }

        [Test]
        public void Phase4CpuHierarchyCaptureStartsOnlyOnQualifiedPassAndRestoresProfiler()
        {
            Type inspectorType = typeof(global::PortableRuntimeV2ProfilerRawInspector);
            MethodInfo passLogHandler = inspectorType.GetMethod(
                "HandleQualifiedLoaderPassLog",
                BindingFlags.Static | BindingFlags.NonPublic);
            MethodInfo restore = inspectorType.GetMethod(
                "RestoreLiveCpuProfilerCapture",
                BindingFlags.Static | BindingFlags.NonPublic);
            MethodInfo disarm = inspectorType.GetMethod(
                "DisarmLiveTraceWatch",
                BindingFlags.Static | BindingFlags.NonPublic);
            Assert.IsNotNull(passLogHandler);
            Assert.IsNotNull(restore);
            Assert.IsNotNull(disarm);

            string pendingKey = GetInspectorStringConstant(inspectorType, "LiveProfilerCapturePendingKey");
            string activeKey = GetInspectorStringConstant(inspectorType, "LiveProfilerCaptureActiveKey");
            string profilerKey = GetInspectorStringConstant(inspectorType, "LiveProfilerWasEnabledKey");
            string cpuAreaKey = GetInspectorStringConstant(inspectorType, "LiveCpuAreaWasEnabledKey");
            bool profilerWasEnabled = ProfilerDriver.enabled;
            bool cpuAreaWasEnabled = ProfilerDriver.IsAreaEnabled(
                UnityEngine.Profiling.ProfilerArea.CPU);

            try
            {
                SessionState.SetBool(pendingKey, true);
                SessionState.SetBool(activeKey, false);
                SessionState.SetBool(profilerKey, profilerWasEnabled);
                SessionState.SetBool(cpuAreaKey, cpuAreaWasEnabled);

                passLogHandler.Invoke(null, new object[] { "[Other] PASS;", string.Empty, LogType.Log });
                Assert.IsTrue(SessionState.GetBool(pendingKey, false));
                Assert.IsFalse(SessionState.GetBool(activeKey, false));

                LogAssert.Expect(
                    LogType.Log,
                    new Regex("CPU hierarchy capture started after qualified loader PASS"));
                passLogHandler.Invoke(null, new object[]
                {
                    "[Codex Load Latest] PASS; key=6",
                    string.Empty,
                    LogType.Log
                });
                Assert.IsFalse(SessionState.GetBool(pendingKey, true));
                Assert.IsTrue(SessionState.GetBool(activeKey, false));
                Assert.IsTrue(ProfilerDriver.enabled);
                Assert.IsTrue(ProfilerDriver.IsAreaEnabled(UnityEngine.Profiling.ProfilerArea.CPU));

                LogAssert.Expect(
                    LogType.Log,
                    new Regex("CPU hierarchy capture restored profiler settings; reason=contract-test"));
                restore.Invoke(null, new object[] { "contract-test" });
                Assert.AreEqual(profilerWasEnabled, ProfilerDriver.enabled);
                Assert.AreEqual(
                    cpuAreaWasEnabled,
                    ProfilerDriver.IsAreaEnabled(UnityEngine.Profiling.ProfilerArea.CPU));
                Assert.IsFalse(SessionState.GetBool(activeKey, false));
            }
            finally
            {
                disarm.Invoke(null, null);
                ProfilerDriver.enabled = profilerWasEnabled;
                ProfilerDriver.SetAreaEnabled(
                    UnityEngine.Profiling.ProfilerArea.CPU,
                    cpuAreaWasEnabled);
                SessionState.SetBool(pendingKey, false);
                SessionState.SetBool(activeKey, false);
            }
        }

        [Test]
        public void ProfilerHierarchySummaryRanksChildrenAndAccountsOmittedTime()
        {
            global::PortableRuntimeV2ProfilerRawInspector.HierarchyChildSample[] children =
            {
                new global::PortableRuntimeV2ProfilerRawInspector.HierarchyChildSample(5, "z-tie", 20.0, 10.0),
                new global::PortableRuntimeV2ProfilerRawInspector.HierarchyChildSample(1, "low", 4.0, 4.0),
                new global::PortableRuntimeV2ProfilerRawInspector.HierarchyChildSample(4, "high-inclusive", 50.0, 5.0),
                new global::PortableRuntimeV2ProfilerRawInspector.HierarchyChildSample(6, "high-self", 50.0, 9.0),
                new global::PortableRuntimeV2ProfilerRawInspector.HierarchyChildSample(3, "a-tie", 20.0, 10.0),
                new global::PortableRuntimeV2ProfilerRawInspector.HierarchyChildSample(2, "crc", 30.0, 2.0),
            };

            global::PortableRuntimeV2ProfilerRawInspector.HierarchyChildSummary summary =
                global::PortableRuntimeV2ProfilerRawInspector.SummarizeHierarchyChildren(children, 4);

            Assert.AreEqual(6, summary.SampledCount);
            Assert.AreEqual(6, summary.ValidSampleCount);
            Assert.AreEqual(0, summary.InvalidSampleCount);
            Assert.AreEqual(4, summary.DisplayedCount);
            Assert.AreEqual(2, summary.OmittedCount);
            Assert.AreEqual("high-self", summary.TopChildren[0].Name);
            Assert.AreEqual("high-inclusive", summary.TopChildren[1].Name);
            Assert.AreEqual("crc", summary.TopChildren[2].Name);
            Assert.AreEqual("a-tie", summary.TopChildren[3].Name);
            Assert.AreEqual(174.0, summary.SampledInclusiveMs, 0.0001);
            Assert.AreEqual(40.0, summary.SampledSelfMs, 0.0001);
            Assert.AreEqual(150.0, summary.DisplayedInclusiveMs, 0.0001);
            Assert.AreEqual(26.0, summary.DisplayedSelfMs, 0.0001);
            Assert.AreEqual(24.0, summary.OmittedInclusiveMs, 0.0001);
            Assert.AreEqual(14.0, summary.OmittedSelfMs, 0.0001);
        }

        [Test]
        public void ProfilerHierarchySummaryExcludesInvalidTimingsAndClampsDisplayBudget()
        {
            global::PortableRuntimeV2ProfilerRawInspector.HierarchyChildSample[] children =
            {
                new global::PortableRuntimeV2ProfilerRawInspector.HierarchyChildSample(1, "valid", 10.0, 3.0),
                new global::PortableRuntimeV2ProfilerRawInspector.HierarchyChildSample(2, "non-finite", double.NaN, 1.0),
                new global::PortableRuntimeV2ProfilerRawInspector.HierarchyChildSample(3, "negative", -1.0, 0.0),
            };

            global::PortableRuntimeV2ProfilerRawInspector.HierarchyChildSummary summary =
                global::PortableRuntimeV2ProfilerRawInspector.SummarizeHierarchyChildren(children, -1);

            Assert.AreEqual(3, summary.SampledCount);
            Assert.AreEqual(1, summary.ValidSampleCount);
            Assert.AreEqual(2, summary.InvalidSampleCount);
            Assert.AreEqual(0, summary.DisplayedCount);
            Assert.AreEqual(1, summary.OmittedCount);
            Assert.AreEqual(10.0, summary.SampledInclusiveMs, 0.0001);
            Assert.AreEqual(3.0, summary.SampledSelfMs, 0.0001);
            Assert.AreEqual(0.0, summary.DisplayedInclusiveMs, 0.0001);
            Assert.AreEqual(0.0, summary.DisplayedSelfMs, 0.0001);
            Assert.AreEqual(10.0, summary.OmittedInclusiveMs, 0.0001);
            Assert.AreEqual(3.0, summary.OmittedSelfMs, 0.0001);
        }


        [Test]
        public void ProfilerHierarchyNameSummaryAggregatesWithinCapAndAccountsOverflow()
        {
            global::PortableRuntimeV2ProfilerRawInspector.HierarchyChildNameSummaryBuilder builder =
                new global::PortableRuntimeV2ProfilerRawInspector.HierarchyChildNameSummaryBuilder(2);
            builder.Add(new global::PortableRuntimeV2ProfilerRawInspector.HierarchyChildSample(11, "Load", 4.0, 1.0));
            builder.Add(new global::PortableRuntimeV2ProfilerRawInspector.HierarchyChildSample(20, "Other", 10.0, 2.0));
            builder.Add(new global::PortableRuntimeV2ProfilerRawInspector.HierarchyChildSample(3, "Load", 7.0, 3.0));
            builder.Add(new global::PortableRuntimeV2ProfilerRawInspector.HierarchyChildSample(4, "Load", 7.0, 3.0));
            builder.Add(new global::PortableRuntimeV2ProfilerRawInspector.HierarchyChildSample(30, "Overflow", 2.0, 1.0));
            builder.Add(new global::PortableRuntimeV2ProfilerRawInspector.HierarchyChildSample(40, "Invalid", double.NaN, 1.0));

            global::PortableRuntimeV2ProfilerRawInspector.HierarchyChildNameSummary summary =
                builder.BuildSummary(1);

            Assert.AreEqual(6, summary.SampledCount);
            Assert.AreEqual(5, summary.ValidSampleCount);
            Assert.AreEqual(1, summary.InvalidSampleCount);
            Assert.AreEqual(2, summary.TrackedNameCount);
            Assert.AreEqual(1, summary.UntrackedNameSampleCount);
            Assert.AreEqual(1, summary.DisplayedCount);
            Assert.AreEqual(1, summary.OmittedCount);
            Assert.AreEqual(30.0, summary.SampledInclusiveMs, 0.0001);
            Assert.AreEqual(10.0, summary.SampledSelfMs, 0.0001);
            Assert.AreEqual(28.0, summary.TrackedInclusiveMs, 0.0001);
            Assert.AreEqual(9.0, summary.TrackedSelfMs, 0.0001);
            Assert.AreEqual(2.0, summary.UntrackedInclusiveMs, 0.0001);
            Assert.AreEqual(1.0, summary.UntrackedSelfMs, 0.0001);
            Assert.AreEqual(18.0, summary.DisplayedInclusiveMs, 0.0001);
            Assert.AreEqual(7.0, summary.DisplayedSelfMs, 0.0001);
            Assert.AreEqual(10.0, summary.OmittedInclusiveMs, 0.0001);
            Assert.AreEqual(2.0, summary.OmittedSelfMs, 0.0001);

            global::PortableRuntimeV2ProfilerRawInspector.HierarchyChildNameGroup top =
                summary.TopGroups[0];
            Assert.AreEqual("Load", top.Name);
            Assert.AreEqual(3, top.SampleCount);
            Assert.AreEqual(3, top.RepresentativeItemId);
            Assert.AreEqual(18.0, top.TotalMs, 0.0001);
            Assert.AreEqual(7.0, top.SelfMs, 0.0001);
            Assert.AreEqual(7.0, top.RepresentativeTotalMs, 0.0001);
            Assert.AreEqual(3.0, top.RepresentativeSelfMs, 0.0001);
        }

        [Test]
        public void UniversalRmbBundleLoadTraceCapsEntriesAndPreservesChronologicalPaths()
        {
            PortableRuntimeV2UniversalRmbRuntimePackage.EditorBundleLoadTrace.Clear();
            try
            {
                for (int i = 0;
                     i < PortableRuntimeV2UniversalRmbRuntimePackage.EditorBundleLoadTrace.Capacity + 6;
                     i++)
                {
                    PortableRuntimeV2UniversalRmbRuntimePackage.EditorBundleLoadTrace.Record(
                        "C:/bundle-" + i,
                        true,
                        "miss",
                        "catalog-validated",
                        i + 1.0,
                        (i + 1.0) / 2.0);
                }

                PortableRuntimeV2UniversalRmbRuntimePackage.EditorBundleLoadTrace.Entry[] rows =
                    PortableRuntimeV2UniversalRmbRuntimePackage.EditorBundleLoadTrace.Snapshot();
                Assert.AreEqual(
                    PortableRuntimeV2UniversalRmbRuntimePackage.EditorBundleLoadTrace.Capacity,
                    rows.Length);
                Assert.AreEqual(7L, rows[0].Sequence);
                Assert.AreEqual(134L, rows[rows.Length - 1].Sequence);
                Assert.AreEqual("C:/bundle-6", rows[0].BundlePath);
                Assert.IsTrue(rows[0].PathNormalized);
                Assert.AreEqual("miss", rows[0].CacheOutcome);
                Assert.AreEqual("catalog-validated", rows[0].Outcome);
                Assert.AreEqual(7.0, rows[0].EnsureBundleLoadedMilliseconds, 0.0001);
                Assert.AreEqual(3.5, rows[0].AssetBundleLoadFromFileMilliseconds, 0.0001);
            }
            finally
            {
                PortableRuntimeV2UniversalRmbRuntimePackage.EditorBundleLoadTrace.Clear();
            }
        }

        [Test]
        public void UniversalRmbBundleLoadTraceBoundsTextAndInvalidTimings()
        {
            PortableRuntimeV2UniversalRmbRuntimePackage.EditorBundleLoadTrace.Clear();
            try
            {
                PortableRuntimeV2UniversalRmbRuntimePackage.EditorBundleLoadTrace.Record(
                    new string('p', 1200),
                    false,
                    "cache-check",
                    new string('o', 100),
                    double.NaN,
                    double.PositiveInfinity);

                PortableRuntimeV2UniversalRmbRuntimePackage.EditorBundleLoadTrace.Entry[] rows =
                    PortableRuntimeV2UniversalRmbRuntimePackage.EditorBundleLoadTrace.Snapshot();
                Assert.AreEqual(1, rows.Length);
                Assert.AreEqual(1024, rows[0].BundlePath.Length);
                Assert.AreEqual('\u2026', rows[0].BundlePath[rows[0].BundlePath.Length - 1]);
                Assert.AreEqual(80, rows[0].Outcome.Length);
                Assert.AreEqual(-1.0, rows[0].EnsureBundleLoadedMilliseconds);
                Assert.AreEqual(-1.0, rows[0].AssetBundleLoadFromFileMilliseconds);
            }
            finally
            {
                PortableRuntimeV2UniversalRmbRuntimePackage.EditorBundleLoadTrace.Clear();
            }
        }

        private static string GetInspectorStringConstant(Type inspectorType, string name)
        {
            FieldInfo field = inspectorType.GetField(
                name,
                BindingFlags.Static | BindingFlags.NonPublic);
            Assert.IsNotNull(field);
            return (string)field.GetRawConstantValue();
        }

    }
}
#endif
