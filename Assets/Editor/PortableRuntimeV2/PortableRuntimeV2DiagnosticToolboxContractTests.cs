#if UNITY_EDITOR
using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2.Editor
{
    public sealed class PortableRuntimeV2DiagnosticToolboxContractTests
    {
        [Test]
        public void ToolboxBuildIsSeparateReleaseStyleArm64Artifact()
        {
            CollectionAssert.AreEqual(
                new[] { PortableRuntimeV2AtomicAndroidBuild.DiagnosticToolboxCompileDefine },
                PortableRuntimeV2AtomicAndroidBuild.GetDiagnosticToolboxExtraScriptingDefines());

            string[] shaders = PortableRuntimeV2AtomicAndroidBuild.GetDevicePauseDiagnosticShaderAssetPaths();
            Assert.AreEqual(9, shaders.Length);
            CollectionAssert.Contains(shaders, "Assets/Shaders/PortableRuntimeV2RdbActionArray.shader");

            StringAssert.Contains(
                "Build Generic Diagnostic Toolbox Release Android ARM64",
                PortableRuntimeV2AtomicAndroidBuild.DiagnosticToolboxReleaseMenuPath);

            string build = ReadProjectFile(
                "Assets/Editor/PortableRuntimeV2/PortableRuntimeV2AtomicAndroidBuild.cs");
            StringAssert.Contains("RuntimeV2_DiagnosticToolbox_Release_ARM64_", build);
            StringAssert.Contains("generic save-independent diagnostic toolbox release", build);
            StringAssert.Contains("new[] { GraphicsDeviceType.OpenGLES3 }", build);
            int methodStart = build.IndexOf(
                "private static void BuildGenericDiagnosticToolboxReleasePlayer()",
                System.StringComparison.Ordinal);
            Assert.GreaterOrEqual(methodStart, 0);
            int methodEnd = build.IndexOf("\n        }", methodStart, System.StringComparison.Ordinal);
            Assert.Greater(methodEnd, methodStart);
            StringAssert.Contains(
                "GetDevicePauseDiagnosticShaderAssetPaths()",
                build.Substring(methodStart, methodEnd - methodStart));
        }

        [Test]
        public void RuntimeToolboxIsProcessLocalAndUsesCurrentGoSuperControlMapping()
        {
            string toolbox = ReadProjectFile(
                "Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2DiagnosticToolbox.cs");
            StringAssert.StartsWith("#if PORTABLE_RUNTIME_V2_DIAGNOSTIC_TOOLBOX", toolbox);
            StringAssert.Contains("SelectButton = 11", toolbox);
            StringAssert.Contains("StartButton = 10", toolbox);
            StringAssert.Contains("DpadUp = 12", toolbox);
            StringAssert.Contains("DpadDown = 14", toolbox);
            StringAssert.Contains("DpadLeft = 15", toolbox);
            StringAssert.Contains("DpadRight = 13", toolbox);
            StringAssert.Contains("Input.GetAxisRaw(\"Axis7\")", toolbox);
            StringAssert.Contains("Input.GetAxisRaw(\"Axis8\")", toolbox);
            StringAssert.Contains("SELECT+START quit remains on the existing port path", toolbox);
            StringAssert.Contains("L2+R2+SELECT: toggle overlay", toolbox);
            StringAssert.DoesNotContain("PlayerPrefs.Set", toolbox);
            StringAssert.DoesNotContain("PlayerPrefs.Save", toolbox);
            StringAssert.DoesNotContain("SaveLoadManager", toolbox);
            StringAssert.DoesNotContain("insidee", toolbox);
            StringAssert.DoesNotContain("Solid-Wall", toolbox);
        }

        [Test]
        public void AllMajorRuntimeSwitchGroupsHaveDiagnosticHooks()
        {
            string enemyMotor = ReadProjectFile("Assets/Scripts/Game/EnemyMotor.cs");
            string enemySenses = ReadProjectFile("Assets/Scripts/Game/EnemySenses.cs");
            string mobileMotor = ReadProjectFile("Assets/Scripts/Game/MobilePersonMotor.cs");
            string missile = ReadProjectFile("Assets/Scripts/Game/DaggerfallMissile.cs");
            string input = ReadProjectFile("Assets/Scripts/Game/InputManager.cs");

            StringAssert.Contains("NonPlayerPhysicsQueries", enemyMotor);
            StringAssert.Contains("NonPlayerCharacterController", enemyMotor);
            StringAssert.Contains("NonPlayerPhysicsQueries", enemySenses);
            StringAssert.Contains("NonPlayerPhysicsQueries", mobileMotor);
            StringAssert.Contains("NonPlayerPhysicsQueries", missile);
            StringAssert.Contains("IsInputConsumed(k)", input);
            StringAssert.Contains("ApplyPhysicsOff", ReadProjectFile(
                "Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2DiagnosticToolbox.cs"));
        }

        private static string ReadProjectFile(string relativePath)
        {
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            return File.ReadAllText(Path.Combine(projectRoot, relativePath))
                .Replace("\r\n", "\n");
        }
    }
}
#endif
