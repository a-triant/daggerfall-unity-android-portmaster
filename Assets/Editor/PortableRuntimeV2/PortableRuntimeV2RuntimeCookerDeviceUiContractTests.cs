#if UNITY_EDITOR
using System;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    public sealed class PortableRuntimeV2RuntimeCookerDeviceUiContractTests
    {
        [Test]
        public void R36SControllerAndProgressContractsPass()
        {
            string detail;
            Assert.IsTrue(PortableRuntimeV2OptimizationManager.RunControllerInputContractForEditor(out detail), detail);
            Assert.IsTrue(PortableRuntimeV2OptimizationManager.RunUiLayoutContractForEditor(out detail), detail);

            Assert.AreEqual(KeyCode.JoystickButton16, ReadDpadKey("DpadUp"));
            Assert.AreEqual(KeyCode.JoystickButton17, ReadDpadKey("DpadDown"));
            Assert.AreEqual(KeyCode.JoystickButton18, ReadDpadKey("DpadLeft"));
            Assert.AreEqual(KeyCode.JoystickButton19, ReadDpadKey("DpadRight"));

            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            string managerSource = File.ReadAllText(Path.Combine(projectRoot,
                "Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2OptimizationManager.cs"));
            StringAssert.Contains("ReadMenuKey(DpadUp) || ReadMenuKey(KeyCode.UpArrow)", managerSource,
                "D-pad up must accept both the GO-Super button and the Android arrow key.");
            StringAssert.Contains("ReadMenuKey(DpadRight) || ReadMenuKey(KeyCode.RightArrow)", managerSource,
                "D-pad right must accept both the GO-Super button and the Android arrow key.");
            // The job page keeps a fixed journal band so the log can
            // never be squeezed below eight readable rows by the progress block.
            StringAssert.Contains("JobJournalBottom - journalTop", managerSource,
                "The job journal must keep its fixed band above the button strip.");
            StringAssert.Contains("private const float JobJournalTop = 202f;", managerSource,
                "The job journal band top must stay pinned for the 640x480 layout.");
            // The committed generation is shortened for the 640x480
            // body row; the full hash lives on the texture details page.
            StringAssert.Contains("PortableRuntimeV2PreparationDependency.ShortGeneration", managerSource,
                "The texture page must shorten the generation hash to fit one body row.");
            StringAssert.Contains("Texture generation: ", managerSource,
                "The details page must still expose the full generation hash.");
            StringAssert.DoesNotContain("params KeyCode[] keys", managerSource,
                "Visible-menu input polling must not allocate a params array every frame.");
        }

        [Test]
        public void ArrayRuntimeSnapshotContainsCacheAndActualOwnerEvidence()
        {
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            string targetSource = File.ReadAllText(Path.Combine(projectRoot,
                "Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2CombinedModelsAtlasTarget.cs"));
            string cookerSource = File.ReadAllText(Path.Combine(projectRoot,
                "Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2RuntimeCookerPoc.cs"));
            string snapshotSource = File.ReadAllText(Path.Combine(projectRoot,
                "Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2ArrayFreezeOneShotSnapshot.cs"));
            string visibilitySource = File.ReadAllText(Path.Combine(projectRoot,
                "Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2VisibilitySnapshotOnlyDiagnostics.cs"));
            string buildSource = File.ReadAllText(Path.Combine(projectRoot,
                "Assets/Editor/PortableRuntimeV2/PortableRuntimeV2AtomicAndroidBuild.cs"));

            StringAssert.Contains("eligible=", targetSource);
            StringAssert.Contains("failEvents=", targetSource);
            StringAssert.Contains("GetArrayRuntimeCacheDiagnosticSummary", targetSource);
            StringAssert.Contains("#define PORTABLE_RUNTIME_V2_FRAMEWORK_DIAGNOSTICS", targetSource,
                "The release one-shot build must compile the renderer-owner counters.");
            StringAssert.Contains("diagnosticArrayCacheRecordsValid", cookerSource);
            StringAssert.Contains("diagnosticArrayCachePagesBuilt", cookerSource);
            StringAssert.Contains("EmitSnapshotOnce", snapshotSource);
            StringAssert.Contains("Debug.Log(snapshot)", snapshotSource);
            StringAssert.Contains("visibility.snapshotOnly.snapshot-END", visibilitySource,
                "The Array snapshot must fire from the proven visibility-log boundary.");
            StringAssert.Contains("ArrayRuntimeActivationDiagnosticReleaseMenuPath", buildSource);
            StringAssert.Contains("ArrayFreezeOneShotCompileDefine,", buildSource);
            StringAssert.Contains("GetUniqueArrayRuntimeActivationDiagnosticOutputRelativePath", buildSource);

            MethodInfo cacheSummaryMethod = typeof(PortableRuntimeV2RuntimeCookerPoc).GetMethod(
                "GetArrayRuntimeCacheDiagnosticSummary", BindingFlags.Static | BindingFlags.NonPublic);
            Assert.IsNotNull(cacheSummaryMethod);
            string cacheSummary = (string)cacheSummaryMethod.Invoke(null, null);
            StringAssert.Contains("enabled=", cacheSummary);
            StringAssert.Contains("records=", cacheSummary);
            StringAssert.Contains("batches=", cacheSummary);
            StringAssert.Contains("pages=", cacheSummary);
        }

        [Test]
        public void ArraySnapshotHasBoundaryTriggerAndBoundedFallback()
        {
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            string snapshotSource = File.ReadAllText(Path.Combine(projectRoot,
                "Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2ArrayFreezeOneShotSnapshot.cs"));
            string visibilitySource = File.ReadAllText(Path.Combine(projectRoot,
                "Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2VisibilitySnapshotOnlyDiagnostics.cs"));

            StringAssert.Contains("RuntimeInitializeLoadType.BeforeSceneLoad", snapshotSource);
            StringAssert.Contains("LogDiagnosticTrace(\"armed\"", snapshotSource);
            StringAssert.Contains("bounded-game-ready-fallback", snapshotSource);
            StringAssert.Contains("game-readiness-timeout", snapshotSource);
            StringAssert.DoesNotContain("stablePolls > 0", snapshotSource,
                "The former stability gate could never increment its sample counter.");
            StringAssert.Contains("eventName == \"snapshot-END\"", visibilitySource);
            StringAssert.Contains("EmitSnapshotOnce(", visibilitySource);
            StringAssert.Contains("\"visibility.snapshotOnly.snapshot-END\"", visibilitySource);

            MethodInfo unavailableBuilder = typeof(PortableRuntimeV2ArrayFreezeOneShotSnapshot).GetMethod(
                "BuildUnavailableSnapshotLine",
                BindingFlags.Static | BindingFlags.NonPublic,
                null,
                new[] { typeof(string), typeof(string), typeof(string) },
                null);
            Assert.IsNotNull(unavailableBuilder);
            string line = (string)unavailableBuilder.Invoke(null, new object[]
            {
                "bounded fallback", "no Array attempts", "no cache request",
            });
            StringAssert.Contains("[V2_ARRAY_FREEZE_SNAPSHOT]", line);
            StringAssert.Contains("trigger=bounded_fallback", line);
            StringAssert.Contains("enabled=UNAVAILABLE", line);
            StringAssert.Contains("ownerCensus=UNAVAILABLE", line);
            StringAssert.Contains("counters=UNAVAILABLE", line);
            StringAssert.Contains("cache=UNAVAILABLE", line);
            StringAssert.DoesNotContain("resident=0", line);
        }

        [Test]
        public void ArraySnapshotsSeparateStartupAndGameplaySceneCensuses()
        {
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            string snapshotSource = File.ReadAllText(Path.Combine(projectRoot,
                "Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2ArrayFreezeOneShotSnapshot.cs"));
            string targetSource = File.ReadAllText(Path.Combine(projectRoot,
                "Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2CombinedModelsAtlasTarget.cs"));
            string visibilitySource = File.ReadAllText(Path.Combine(projectRoot,
                "Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2VisibilitySnapshotOnlyDiagnostics.cs"));

            StringAssert.Contains("StartupSceneName = \"DaggerfallUnityStartup\"", snapshotSource);
            StringAssert.Contains("SceneManager.sceneLoaded += HandleSceneLoaded", snapshotSource);
            StringAssert.Contains("EmitSnapshotForPhase(\n                StartupSnapshotBit,\n                \"startup\"", snapshotSource);
            StringAssert.Contains("EmitSnapshotForPhase(\n                    GameplaySnapshotBit,\n                    \"gameplay\"", snapshotSource);
            StringAssert.Contains("startup-scene-not-captured", snapshotSource);
            StringAssert.Contains("GetCurrentPresentationCountsForScene", targetSource);
            StringAssert.Contains("target.gameObject.scene.name", targetSource);
            StringAssert.Contains("phase={0} scene={1}", targetSource);
            StringAssert.Contains("counterScope=process-cumulative", targetSource);
            StringAssert.Contains("SceneManager.GetActiveScene().name == \"DaggerfallUnityGame\"", visibilitySource);

            Type helperType = typeof(PortableRuntimeV2ArrayFreezeOneShotSnapshot);
            MethodInfo reset = helperType.GetMethod("ResetOneShotState",
                BindingFlags.Static | BindingFlags.NonPublic);
            MethodInfo claim = helperType.GetMethod("TryClaimSnapshotPhase",
                BindingFlags.Static | BindingFlags.NonPublic);
            FieldInfo startupBit = helperType.GetField("StartupSnapshotBit",
                BindingFlags.Static | BindingFlags.NonPublic);
            FieldInfo gameplayBit = helperType.GetField("GameplaySnapshotBit",
                BindingFlags.Static | BindingFlags.NonPublic);
            Assert.IsNotNull(reset);
            Assert.IsNotNull(claim);
            Assert.IsNotNull(startupBit);
            Assert.IsNotNull(gameplayBit);

            try
            {
                reset.Invoke(null, null);
                int startup = (int)startupBit.GetRawConstantValue();
                int gameplay = (int)gameplayBit.GetRawConstantValue();
                Assert.IsTrue((bool)claim.Invoke(null, new object[] { startup }));
                Assert.IsFalse((bool)claim.Invoke(null, new object[] { startup }));
                Assert.IsTrue((bool)claim.Invoke(null, new object[] { gameplay }));
                Assert.IsFalse((bool)claim.Invoke(null, new object[] { gameplay }));
            }
            finally
            {
                reset.Invoke(null, null);
            }
        }

        [Test]
        public void UnobservedArrayCacheAndApplyDiagnosticsAreNotReportedAsZero()
        {
            MethodInfo resetCacheDiagnostics = typeof(PortableRuntimeV2RuntimeCookerPoc).GetMethod(
                "ResetArrayRuntimeCacheDiagnostics", BindingFlags.Static | BindingFlags.NonPublic);
            MethodInfo resetApplyDiagnostics = typeof(PortableRuntimeV2CombinedModelsAtlasTarget).GetMethod(
                "ResetArrayApplyDiagnostics", BindingFlags.Static | BindingFlags.NonPublic);
            Assert.IsNotNull(resetCacheDiagnostics);
            Assert.IsNotNull(resetApplyDiagnostics);
            resetCacheDiagnostics.Invoke(null, null);
            resetApplyDiagnostics.Invoke(null, null);

            MethodInfo cacheSummaryMethod = typeof(PortableRuntimeV2RuntimeCookerPoc).GetMethod(
                "GetArrayRuntimeCacheDiagnosticSummary", BindingFlags.Static | BindingFlags.NonPublic);
            Assert.IsNotNull(cacheSummaryMethod);
            string cacheSummary = (string)cacheSummaryMethod.Invoke(null, null);
            StringAssert.Contains("state=not-requested", cacheSummary);
            StringAssert.Contains("records=UNAVAILABLE", cacheSummary);
            StringAssert.Contains("checked=UNAVAILABLE", cacheSummary);
            StringAssert.Contains("pages=UNAVAILABLE", cacheSummary);

            string applySummary = PortableRuntimeV2CombinedModelsAtlasTarget.GetArrayApplyDiagnosticSummary();
            StringAssert.Contains("state=unobserved", applySummary);
            StringAssert.Contains("apply=UNAVAILABLE", applySummary);
            StringAssert.Contains("failEvents=UNAVAILABLE", applySummary);
        }

        [Test]
        public void InvalidStorageDiagnosticCarriesExactPathAndNativeValues()
        {
            Type cacheType = typeof(PortableRuntimeV2RuntimeCookerPoc).GetNestedType(
                "PocCache", BindingFlags.NonPublic);
            Assert.IsNotNull(cacheType);
            MethodInfo buildMessage = cacheType.GetMethod(
                "BuildInvalidFreeSpaceMessage", BindingFlags.Static | BindingFlags.NonPublic);
            Assert.IsNotNull(buildMessage);

            string path = Path.Combine(Path.GetTempPath(), "PRV2_SD",
                "PortableRuntimeV2", "DeviceCache", "RuntimeCookerPoc", "v2");
            string message = (string)buildMessage.Invoke(null, new object[] { path, 0L, 0L });
            StringAssert.Contains(Path.GetFullPath(path), message);
            StringAssert.Contains("availableBytes=0", message);
            StringAssert.Contains("totalBytes=0", message);
        }

        private static KeyCode ReadDpadKey(string fieldName)
        {
            FieldInfo field = typeof(PortableRuntimeV2OptimizationManager).GetField(
                fieldName, BindingFlags.Static | BindingFlags.NonPublic);
            Assert.IsNotNull(field);
            return (KeyCode)field.GetValue(null);
        }
    }
}
#endif
