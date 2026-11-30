#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace DaggerfallWorkshop.PortableRuntimeV2.Editor
{
    public sealed class PortableRuntimeV2VisibilitySnapshotOnlyContractTests
    {
        private const string SnapshotOnlyDefine =
            "PORTABLE_RUNTIME_V2_VISIBILITY_SNAPSHOT_ONLY_DIAGNOSTICS";

        [Test]
        public void CandidateOwnerIsExclusiveOneShotAndHasNoFrameworkOrInputPath()
        {
            string owner = ReadProjectFile(
                "Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2VisibilitySnapshotOnlyDiagnostics.cs");
            StringAssert.StartsWith("#if " + SnapshotOnlyDefine, owner);
            StringAssert.Contains(
                "[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]",
                owner);
            StringAssert.Contains("new GameObject(OwnerObjectName)", owner);
            StringAssert.Contains("AddComponent<PortableRuntimeV2VisibilitySnapshotOnlyDiagnosticsOwner>()", owner);
            StringAssert.Contains("OwnerObjectName = \"PortableRuntimeV2.VisibilitySnapshotOnlyDiagnostics\"", owner);
            StringAssert.DoesNotContain("PortableRuntimeV2FrameWorkDiagnostics", owner);
            StringAssert.DoesNotContain("ProfilerRecorder", owner);
            StringAssert.DoesNotContain("Input.", owner);
            StringAssert.DoesNotContain("KeyCode", owner);
            StringAssert.DoesNotContain("Dispose", owner);
            StringAssert.DoesNotContain("Sample()", owner);

            string frameWork = ReadProjectFile(
                "Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2FrameWorkDiagnostics.cs");
            StringAssert.StartsWith(
                "#if UNITY_EDITOR || DEVELOPMENT_BUILD || PORTABLE_RUNTIME_V2_FRAMEWORK_DIAGNOSTICS",
                frameWork);
            StringAssert.DoesNotContain(SnapshotOnlyDefine, frameWork);
            StringAssert.Contains("ProfilerRecorder.StartNew", frameWork);
            StringAssert.Contains("metrics[i].Sample();", frameWork);
            StringAssert.Contains("recorder.Dispose();", frameWork);
        }

        [Test]
        public void AutoArmKeepsTheExteriorStationaryEightSecondSnapshotFlow()
        {
            string owner = ReadProjectFile(
                "Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2VisibilitySnapshotOnlyDiagnostics.cs");
            StringAssert.Contains("AutoArmStationarySeconds = 8.0f", owner);
            StringAssert.Contains("StationaryDistanceSquared = 0.0001f", owner);
            StringAssert.Contains("stationarySeconds += Time.unscaledDeltaTime", owner);
            StringAssert.Contains("settled && exterior", owner);
            StringAssert.Contains("stationarySeconds < AutoArmStationarySeconds", owner);
            StringAssert.Contains("PortableRuntimeV2SourceTimingQualification.TryGetState", owner);
            StringAssert.Contains("PortableRuntimeV2VisibilityDiagnosticSnapshot.CaptureAndLog(SnapshotLabel)", owner);
            StringAssert.Contains("SnapshotLabel = \"auto-stationary-exterior\"", owner);
        }

        [Test]
        public void BoundaryReceiptsAreCompleteAndNotEmittedEachFrame()
        {
            string owner = ReadProjectFile(
                "Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2VisibilitySnapshotOnlyDiagnostics.cs");
            string update = ExtractBlock(owner, "private void Update()", "private void CaptureVisibilitySnapshot(");

            StringAssert.Contains("controller-installed", owner);
            StringAssert.Contains("exterior-eligibility-entered", owner);
            StringAssert.Contains("stationary-timer-started", owner);
            StringAssert.Contains("stationary-threshold-reached", owner);
            StringAssert.Contains("snapshot-BEGIN", owner);
            StringAssert.Contains("snapshot-END", owner);
            StringAssert.Contains("post-snapshot-frame-plus-\" + targetFrame + \"-reached", owner);
            StringAssert.Contains("PostSnapshotFrameTargets = { 1, 2, 5, 15 }", owner);
            StringAssert.Contains("re-arm-eligibility-reached", owner);
            StringAssert.Contains("Time.frameCount", owner);
            StringAssert.Contains("Time.realtimeSinceStartup", owner);
            StringAssert.Contains("mapPixel=", owner);
            StringAssert.Contains("exterior=", owner);
            StringAssert.Contains("Debug.Log(", owner);
            StringAssert.DoesNotContain("Debug.Log(", update);
            StringAssert.Contains("framesAfterSnapshot=", owner);
            StringAssert.Contains("snapshotBudget=one-per-process exhausted=true", owner);
        }

        [Test]
        public void CandidateCompileGatesIncludeSnapshotReadersButExcludeFullProfileOwner()
        {
            string snapshot = ReadProjectFile(
                "Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2VisibilityDiagnosticSnapshot.cs");
            string sourceTiming = ReadProjectFile(
                "Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2SourceTimingQualification.cs");
            string culler = ReadProjectFile("Assets/Android/Scripts/CulledGameObjectManager.cs");
            string tierTarget = ReadProjectFile(
                "Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2StockCombinedModelsTierTarget.cs");
            string framework = ReadProjectFile(
                "Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2FrameWorkDiagnostics.cs");

            StringAssert.StartsWith("#if UNITY_EDITOR || DEVELOPMENT_BUILD || PORTABLE_RUNTIME_V2_FRAMEWORK_DIAGNOSTICS || " + SnapshotOnlyDefine, snapshot);
            StringAssert.StartsWith("#if UNITY_EDITOR || DEVELOPMENT_BUILD || PORTABLE_RUNTIME_V2_SOURCE_TIMINGS || PORTABLE_RUNTIME_V2_FRAMEWORK_DIAGNOSTICS || " + SnapshotOnlyDefine, sourceTiming);
            StringAssert.Contains("|| " + SnapshotOnlyDefine, culler);
            StringAssert.Contains("|| " + SnapshotOnlyDefine, tierTarget);
            StringAssert.DoesNotContain(SnapshotOnlyDefine, framework);
            StringAssert.Contains("PortableRuntimeV2Config.FrameWorkInstrumentationEnabled", framework);
        }

        [Test]
        public void SnapshotClearsRetainedUnityObjectScratchReferencesOnCompletion()
        {
            GameObject cameraObject = new GameObject("Snapshot-Only Scratch Test Camera");
            GameObject renderObject = GameObject.CreatePrimitive(PrimitiveType.Cube);
            try
            {
                cameraObject.tag = "MainCamera";
                Camera camera = cameraObject.AddComponent<Camera>();
                camera.nearClipPlane = 0.1f;
                camera.farClipPlane = 100.0f;
                renderObject.transform.position = new Vector3(0.0f, 0.0f, 10.0f);

                LogAssert.Expect(
                    LogType.Log,
                    new Regex("visibility\\.snapshot label=snapshot-only-scratch-contract .*boundsCandidatesOnly=true"));
                DaggerfallWorkshop.PortableRuntimeV2.PortableRuntimeV2VisibilityDiagnosticSnapshot
                    .CaptureAndLog("snapshot-only-scratch-contract");

                FieldInfo traversalStackField = typeof(
                    DaggerfallWorkshop.PortableRuntimeV2.PortableRuntimeV2VisibilityDiagnosticSnapshot).GetField(
                        "traversalStack",
                        BindingFlags.Static | BindingFlags.NonPublic);
                FieldInfo rootScratchField = typeof(
                    DaggerfallWorkshop.PortableRuntimeV2.PortableRuntimeV2VisibilityDiagnosticSnapshot).GetField(
                        "rootScratch",
                        BindingFlags.Static | BindingFlags.NonPublic);
                FieldInfo traversalCountField = typeof(
                    DaggerfallWorkshop.PortableRuntimeV2.PortableRuntimeV2VisibilityDiagnosticSnapshot).GetField(
                        "traversalCount",
                        BindingFlags.Static | BindingFlags.NonPublic);
                Assert.IsNotNull(traversalStackField);
                Assert.IsNotNull(rootScratchField);
                Assert.IsNotNull(traversalCountField);

                Transform[] traversalStack = (Transform[])traversalStackField.GetValue(null);
                foreach (Transform transform in traversalStack)
                    Assert.IsTrue(transform == null, "Traversal scratch retained a Transform reference.");
                List<GameObject> rootScratch = (List<GameObject>)rootScratchField.GetValue(null);
                Assert.AreEqual(0, rootScratch.Count);
                Assert.AreEqual(0, traversalCountField.GetValue(null));
                Assert.IsTrue(camera.enabled);
            }
            finally
            {
                Object.DestroyImmediate(renderObject);
                Object.DestroyImmediate(cameraObject);
            }
        }

        [Test]
        public void SnapshotScratchCleanupAlsoRunsForCaughtScanExceptions()
        {
            string snapshot = ReadProjectFile(
                "Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2VisibilityDiagnosticSnapshot.cs");
            StringAssert.Contains(
                "finally\n            {\n                ClearTraversalScratch();\n            }",
                snapshot);
            StringAssert.Contains("while (traversalCount > 0)", snapshot);
            StringAssert.Contains("rootScratch.Clear();", snapshot);
        }

        private static string ReadProjectFile(string relativePath)
        {
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            return File.ReadAllText(Path.Combine(projectRoot, relativePath))
                .Replace("\r\n", "\n");
        }

        private static string ExtractBlock(string source, string startMarker, string endMarker)
        {
            int start = source.IndexOf(startMarker, System.StringComparison.Ordinal);
            Assert.That(start, Is.GreaterThanOrEqualTo(0), "Missing source marker: " + startMarker);
            int end = source.IndexOf(endMarker, start + startMarker.Length, System.StringComparison.Ordinal);
            Assert.That(end, Is.GreaterThan(start), "Missing source marker: " + endMarker);
            return source.Substring(start, end - start);
        }
    }
}
#endif
