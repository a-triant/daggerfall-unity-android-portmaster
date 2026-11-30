#if UNITY_EDITOR
using System;
using System.IO;
using NUnit.Framework;
using UnityEditor.Build.Reporting;

namespace DaggerfallWorkshop.PortableRuntimeV2.Editor
{
    public class PortableRuntimeV2TerrainSolidAlbedoBuildContractTests
    {
        [Test]
        public void ReleaseEquivalentBuildUsesOnlyIsolationDefineAndUniqueApkPath()
        {
            string[] defines =
                PortableRuntimeV2AtomicAndroidBuild.GetTerrainSolidAlbedoReleaseEquivalentExtraScriptingDefines();

            CollectionAssert.AreEqual(new[] { "PORTABLE_RUNTIME_V2_ISOLATION" }, defines);
            StringAssert.Contains(
                "ShaderIncluded",
                PortableRuntimeV2AtomicAndroidBuild.TerrainSolidAlbedoReleaseEquivalentOutputRelativePath);
            Assert.AreNotEqual(
                PortableRuntimeV2AtomicAndroidBuild.TerrainSolidAlbedoOutputRelativePath,
                PortableRuntimeV2AtomicAndroidBuild.TerrainSolidAlbedoReleaseEquivalentOutputRelativePath);
            Assert.AreNotEqual(
                "Builds/RuntimeV2_TerrainSolidAlbedo_ReleaseEquivalent_ARM64_20260918.apk",
                PortableRuntimeV2AtomicAndroidBuild.TerrainSolidAlbedoReleaseEquivalentOutputRelativePath);
        }

        [Test]
        public void DiagnosticShaderIsNotLeftInOrdinaryAlwaysIncludedSettings()
        {
            string[] shaderPaths =
                PortableRuntimeV2AtomicAndroidBuild.GetAlwaysIncludedShaderAssetPaths();

            CollectionAssert.DoesNotContain(
                shaderPaths,
                PortableRuntimeV2AtomicAndroidBuild.TerrainSolidAlbedoShaderAssetPath);
        }

        [Test]
        public void LatestQualifiedBuildReportMustPackDiagnosticShader()
        {
            BuildReport report = BuildReport.GetLatestReport();
            string expectedOutput = Path.GetFullPath(
                Path.Combine(
                    Directory.GetParent(UnityEngine.Application.dataPath).FullName,
                    PortableRuntimeV2AtomicAndroidBuild.TerrainSolidAlbedoReleaseEquivalentOutputRelativePath));

            if (report == null ||
                !PathsEqual(report.summary.outputPath, expectedOutput))
            {
                Assert.Ignore(
                    "The latest build is not the Terrain Solid-Albedo shader-included release qualification.");
            }

            Assert.IsTrue(
                PortableRuntimeV2AtomicAndroidBuild.BuildReportContainsPackedAssetSourcePath(
                    report,
                    PortableRuntimeV2AtomicAndroidBuild.TerrainSolidAlbedoShaderAssetPath),
                "The player BuildReport must list the diagnostic shader source asset.");

            Assert.IsFalse(
                PortableRuntimeV2AtomicAndroidBuild.BuildReportContainsPackedAssetSourcePath(
                    report,
                    "Assets/Shaders/PortableRuntimeV2TerrainSolidAlbedo_NotThePlayerShader.shader"),
                "A similarly named asset must not satisfy the exact player-inclusion check.");
        }

        private static bool PathsEqual(string left, string right)
        {
            if (string.IsNullOrEmpty(left) || string.IsNullOrEmpty(right))
                return false;

            return string.Equals(
                Path.GetFullPath(left).Replace('\\', '/'),
                Path.GetFullPath(right).Replace('\\', '/'),
                StringComparison.OrdinalIgnoreCase);
        }
    }
}
#endif
