#if UNITY_EDITOR
using NUnit.Framework;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.TestTools;

namespace DaggerfallWorkshop.PortableRuntimeV2.Editor
{
    public sealed class PortableRuntimeV2VisibilityDiagnosticBuildContractTests
    {
        [Test]
        public void ReleaseEquivalentBuildUsesOnlyTheFrameworkDiagnosticsDefine()
        {
            CollectionAssert.AreEqual(
                new[] { PortableRuntimeV2AtomicAndroidBuild.FrameworkDiagnosticsCompileDefine },
                PortableRuntimeV2AtomicAndroidBuild.GetVisibilityDiagnosticExtraScriptingDefines());
            StringAssert.Contains(
                "VisibilityDiagnostic",
                PortableRuntimeV2AtomicAndroidBuild.VisibilityDiagnosticReleaseOutputRelativePath);
            StringAssert.EndsWith(
                ".apk",
                PortableRuntimeV2AtomicAndroidBuild.VisibilityDiagnosticReleaseOutputRelativePath);
            Assert.AreNotEqual(
                PortableRuntimeV2AtomicAndroidBuild.RK3326HybridNatureDistanceTiersOutputRelativePath,
                PortableRuntimeV2AtomicAndroidBuild.VisibilityDiagnosticReleaseOutputRelativePath);

            string[] shaders = PortableRuntimeV2AtomicAndroidBuild.GetRK3326ProductionShaderAssetPaths();
            Assert.Greater(shaders.Length, 0);
            CollectionAssert.Contains(
                shaders,
                "Assets/Shaders/PortableRuntimeV2RK3326Billboard.shader");
            CollectionAssert.Contains(
                shaders,
                "Assets/Shaders/PortableRuntimeV2RK3326ExteriorFarProxy.shader");
        }

        [Test]
        public void RenderPerformanceDiagnosticsReleaseBuildIncludesRK3326ProductionShaders()
        {
            string[] shaders = PortableRuntimeV2AtomicAndroidBuild.GetRK3326ProductionShaderAssetPaths();
            Assert.AreEqual(8, shaders.Length);
            CollectionAssert.Contains(
                shaders,
                "Assets/Shaders/PortableRuntimeV2RK3326Default.shader");

            string helper = ReadProjectFile("Assets/Editor/PortableRuntimeV2/PortableRuntimeV2AtomicAndroidBuild.cs");
            StringAssert.Contains(
                "RenderPerformanceDiagnosticsReleaseOutputRelativePath,\n                RenderPerformanceDiagnosticsExtraScriptingDefines,\n                \"clean performance release + render diagnostics\",\n                (string[])RK3326ProductionShaderAssetPaths.Clone()",
                helper);
        }

        [Test]
        public void SnapshotOnlyReleaseBuildUsesOneExclusiveDefineAndAllProductionShaders()
        {
            CollectionAssert.AreEqual(
                new[] { PortableRuntimeV2AtomicAndroidBuild.VisibilitySnapshotOnlyDiagnosticsCompileDefine },
                PortableRuntimeV2AtomicAndroidBuild.GetVisibilitySnapshotOnlyDiagnosticExtraScriptingDefines());

            string output =
                PortableRuntimeV2AtomicAndroidBuild.VisibilitySnapshotOnlyDiagnosticReleaseOutputRelativePath;
            StringAssert.Contains("VisibilitySnapshotOnly", output);
            StringAssert.EndsWith(".apk", output);
            Assert.AreNotEqual(
                PortableRuntimeV2AtomicAndroidBuild.VisibilityDiagnosticReleaseOutputRelativePath,
                output);
            Assert.AreNotEqual(
                PortableRuntimeV2AtomicAndroidBuild.RK3326HybridNatureDistanceTiersOutputRelativePath,
                output);

            string[] shaders = PortableRuntimeV2AtomicAndroidBuild.GetRK3326ProductionShaderAssetPaths();
            Assert.AreEqual(10, shaders.Length);
            CollectionAssert.Contains(
                shaders,
                "Assets/Shaders/PortableRuntimeV2RK3326Billboard.shader");
            CollectionAssert.Contains(
                shaders,
                "Assets/Resources/PortableRuntimeV2RK3326DungeonWater.shader");
            CollectionAssert.Contains(
                shaders,
                "Assets/Shaders/PortableRuntimeV2RK3326ExteriorFarProxy.shader");
            CollectionAssert.Contains(
                shaders,
                "Assets/Shaders/PortableRuntimeV2RdbActionArray.shader");

            string helper = ReadProjectFile("Assets/Editor/PortableRuntimeV2/PortableRuntimeV2AtomicAndroidBuild.cs");
            StringAssert.Contains(
                "VisibilitySnapshotOnlyDiagnosticReleaseOutputRelativePath,\n                VisibilitySnapshotOnlyDiagnosticExtraScriptingDefines,\n                \"RK3326 hybrid nature + distance tiers visibility snapshot-only diagnostic release-equivalent\",\n                (string[])RK3326ProductionShaderAssetPaths.Clone()",
                helper);
        }

        [Test]
        public void VisibilitySnapshotReportsBoundedPerTargetRegistrationAndMaterialRejectionDetails()
        {
            string snapshot = ReadProjectFile(
                "Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2VisibilityDiagnosticSnapshot.cs");
            string tierTarget = ReadProjectFile(
                "Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2StockCombinedModelsTierTarget.cs");
            string profile = ReadProjectFile(
                "Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2RK3326Profile.cs");

            StringAssert.Contains("MaximumTierTargetDiagnosticRows", snapshot);
            StringAssert.Contains("visibility.snapshot.target", snapshot);
            StringAssert.Contains("preOwnerDecision=target-not-provisioned", snapshot);
            StringAssert.Contains("GetExteriorTierRegistrationDiagnosticState", snapshot);
            StringAssert.Contains("managerRegistered=", snapshot);
            StringAssert.Contains("requestedTier=", snapshot);
            StringAssert.Contains("farFailure.primary=", snapshot);
            StringAssert.Contains("FailureSlotMask", snapshot);
            StringAssert.Contains("shaderKeywords", snapshot);
            StringAssert.Contains("TryGetStockPresentation", snapshot);
            StringAssert.Contains("validated-stock-presentation", snapshot);
            StringAssert.Contains("currentMeshId=", snapshot);
            StringAssert.Contains("stockMeshId=", snapshot);
            StringAssert.Contains("GetOwningRmbBlockName", snapshot + tierTarget);
            StringAssert.Contains("TierManagerRegistrationAttemptCountForDiagnostics", tierTarget);
            StringAssert.Contains("ManagerRejected", profile);

            // Capturing this row must remain observational: the snapshot reader
            // does not run registration, claim ownership, or change a tier.
            StringAssert.DoesNotContain("TryBeginTierOwnership(", snapshot);
            StringAssert.DoesNotContain("TryApplyTier(", snapshot);
            StringAssert.DoesNotContain("RegisterCombinedModelsTierTarget(", snapshot);
        }

        [Test]
        public void VisibilitySnapshotEmitsSourceIdentityForCombinedModelsWithoutTierTarget()
        {
            GameObject block = null;
            Mesh mesh = null;
            try
            {
                block = new GameObject("DaggerfallBlock [MAGEAA01.RMB]");
                GameObject combinedModels = new GameObject("CombinedModels");
                combinedModels.transform.SetParent(block.transform, false);
                combinedModels.AddComponent<MeshFilter>();
                mesh = new Mesh();
                combinedModels.GetComponent<MeshFilter>().sharedMesh = mesh;
                combinedModels.AddComponent<MeshRenderer>();

                LogAssert.Expect(
                    LogType.Log,
                    new Regex("^visibility\\.snapshot label=per-target-contract .*boundsCandidatesOnly=true"));
                LogAssert.Expect(
                    LogType.Log,
                    new Regex("^visibility\\.snapshot\\.target .*rmb=\\\"MAGEAA01\\.RMB\\\".*tierComponent=missing preOwnerDecision=target-not-provisioned"));

                DaggerfallWorkshop.PortableRuntimeV2.PortableRuntimeV2VisibilityDiagnosticSnapshot
                    .CaptureAndLog("per-target-contract");
            }
            finally
            {
                if (block != null)
                    UnityEngine.Object.DestroyImmediate(block);
                if (mesh != null)
                    UnityEngine.Object.DestroyImmediate(mesh);
            }
        }

        [Test]
        public void FreezeIsolationBuildUsesOverlayOnlyNoProfilerAndProductionShaders()
        {
            CollectionAssert.AreEqual(
                new[]
                {
                    PortableRuntimeV2AtomicAndroidBuild.FrameworkDiagnosticsCompileDefine,
                    PortableRuntimeV2AtomicAndroidBuild.FrameworkNoProfilerRecorderCompileDefine,
                    PortableRuntimeV2AtomicAndroidBuild.FrameworkOverlayOnlyCompileDefine,
                },
                PortableRuntimeV2AtomicAndroidBuild.GetFreezeIsolationExtraScriptingDefines());

            string output = PortableRuntimeV2AtomicAndroidBuild.FreezeIsolationReleaseOutputRelativePath;
            StringAssert.Contains("ArrayFreezeIsolation_NoProfilerDiagnostics", output);
            StringAssert.EndsWith(".apk", output);
            Assert.AreNotEqual(
                PortableRuntimeV2AtomicAndroidBuild.RenderPerformanceDiagnosticsReleaseOutputRelativePath,
                output);
            Assert.AreNotEqual(
                PortableRuntimeV2AtomicAndroidBuild.CleanOutputRelativePath,
                output);

            string[] shaders = PortableRuntimeV2AtomicAndroidBuild.GetRK3326ProductionShaderAssetPaths();
            CollectionAssert.Contains(
                shaders,
                "Assets/Shaders/PortableRuntimeV2RK3326Default.shader");

            string helper = ReadProjectFile("Assets/Editor/PortableRuntimeV2/PortableRuntimeV2AtomicAndroidBuild.cs");
            StringAssert.Contains("[MenuItem(FreezeIsolationReleaseMenuPath)]", helper);
            StringAssert.Contains("FreezeIsolationExtraScriptingDefines,", helper);
            StringAssert.Contains("(string[])RK3326ProductionShaderAssetPaths.Clone()", helper);
        }

        [Test]
        public void CleanRuntimeFreezeIsolationBuildUsesOneShotOnlyAndProductionShaders()
        {
            CollectionAssert.AreEqual(
                new[] { PortableRuntimeV2AtomicAndroidBuild.ArrayFreezeOneShotCompileDefine },
                PortableRuntimeV2AtomicAndroidBuild.GetFreezeIsolationCleanRuntimeExtraScriptingDefines());

            string output =
                PortableRuntimeV2AtomicAndroidBuild.FreezeIsolationCleanRuntimeReleaseOutputRelativePath;
            Assert.AreEqual(
                "Builds/RuntimeV2_ArrayFreezeIsolation_CleanRuntime_Release_ARM64_20260927.apk",
                output);
            Assert.AreNotEqual(
                PortableRuntimeV2AtomicAndroidBuild.FreezeIsolationReleaseOutputRelativePath,
                output);
            Assert.AreNotEqual(
                PortableRuntimeV2AtomicAndroidBuild.RenderPerformanceDiagnosticsReleaseOutputRelativePath,
                output);

            string[] shaders = PortableRuntimeV2AtomicAndroidBuild.GetRK3326ProductionShaderAssetPaths();
            Assert.AreEqual(8, shaders.Length);
            CollectionAssert.Contains(
                shaders,
                "Assets/Shaders/PortableRuntimeV2RK3326Default.shader");

            string helper = ReadProjectFile("Assets/Editor/PortableRuntimeV2/PortableRuntimeV2AtomicAndroidBuild.cs");
            StringAssert.Contains("[MenuItem(FreezeIsolationCleanRuntimeReleaseMenuPath)]", helper);
            StringAssert.Contains("FreezeIsolationCleanRuntimeExtraScriptingDefines,", helper);
            StringAssert.Contains("(string[])RK3326ProductionShaderAssetPaths.Clone()", helper);

            string oneShot = ReadProjectFile(
                "Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2ArrayFreezeOneShotSnapshot.cs");
            StringAssert.DoesNotContain("ProfilerRecorder", oneShot);
            StringAssert.DoesNotContain("Input.GetKeyDown", oneShot);
            StringAssert.DoesNotContain("private void Update(", oneShot);
            StringAssert.DoesNotContain("private void LateUpdate(", oneShot);
            StringAssert.DoesNotContain("private void OnGUI(", oneShot);
            StringAssert.Contains("TryGetFreezeIsolationCounterFingerprint", oneShot);
            StringAssert.Contains("EmitSnapshotOnce();", oneShot);
            StringAssert.Contains("Finish();", oneShot);
        }

        private static string ReadProjectFile(string relativePath)
        {
            string projectRoot = System.IO.Directory.GetParent(UnityEngine.Application.dataPath).FullName;
            return System.IO.File.ReadAllText(System.IO.Path.Combine(projectRoot, relativePath))
                .Replace("\r\n", "\n");
        }
    

        [Test]
        public void StaticGeometryOcclusionReleaseBuildUsesOneExclusiveDefineAndAllProductionShaders()
        {
            CollectionAssert.AreEqual(
                new[] { PortableRuntimeV2AtomicAndroidBuild.StaticGeometryOcclusionDiagnosticsCompileDefine },
                PortableRuntimeV2AtomicAndroidBuild.GetStaticGeometryOcclusionDiagnosticExtraScriptingDefines());

            string output =
                PortableRuntimeV2AtomicAndroidBuild.StaticGeometryOcclusionDiagnosticReleaseOutputRelativePath;
            Assert.AreEqual(
                "Builds/RuntimeV2_RK3326_StaticGeometryOcclusion_Release_ARM64_20260921_01.apk",
                output);
            StringAssert.EndsWith(".apk", output);
            Assert.AreNotEqual(
                PortableRuntimeV2AtomicAndroidBuild.VisibilityDiagnosticReleaseOutputRelativePath,
                output);
            Assert.AreNotEqual(
                PortableRuntimeV2AtomicAndroidBuild.VisibilitySnapshotOnlyDiagnosticReleaseOutputRelativePath,
                output);
            Assert.AreNotEqual(
                PortableRuntimeV2AtomicAndroidBuild.RK3326HybridNatureDistanceTiersOutputRelativePath,
                output);

            string[] shaders = PortableRuntimeV2AtomicAndroidBuild.GetRK3326ProductionShaderAssetPaths();
            Assert.AreEqual(8, shaders.Length);
            CollectionAssert.Contains(
                shaders,
                "Assets/Shaders/PortableRuntimeV2RK3326Default.shader");
            CollectionAssert.Contains(
                shaders,
                "Assets/Shaders/PortableRuntimeV2RK3326ExteriorH1Opaque.shader");
            CollectionAssert.Contains(
                shaders,
                "Assets/Resources/PortableRuntimeV2RK3326DungeonWater.shader");

            string helper = ReadProjectFile("Assets/Editor/PortableRuntimeV2/PortableRuntimeV2AtomicAndroidBuild.cs");
            StringAssert.Contains(
                "[MenuItem(StaticGeometryOcclusionDiagnosticReleaseMenuPath)]",
                helper);
            StringAssert.Contains(
                "StaticGeometryOcclusionDiagnosticReleaseOutputRelativePath,\n                StaticGeometryOcclusionDiagnosticExtraScriptingDefines,\n                \"RK3326 static geometry occlusion diagnostic release-equivalent\",\n                (string[])RK3326ProductionShaderAssetPaths.Clone()",
                helper);
            StringAssert.Contains(
                "baseline.PersistedDefines.Contains(StaticGeometryOcclusionDiagnosticsCompileDefine) ||",
                helper);
        }
}
}
#endif
