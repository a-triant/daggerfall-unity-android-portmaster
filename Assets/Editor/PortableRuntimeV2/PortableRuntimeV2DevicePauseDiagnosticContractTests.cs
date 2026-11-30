#if UNITY_EDITOR
using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2.Editor
{
    public sealed class PortableRuntimeV2DevicePauseDiagnosticContractTests
    {
        [Test]
        public void ReleaseEquivalentDeviceDiagnosticUsesOnePrivateDefineAndProductionShaders()
        {
            CollectionAssert.AreEqual(
                new[] { PortableRuntimeV2AtomicAndroidBuild.DevicePauseDiagnosticCompileDefine },
                PortableRuntimeV2AtomicAndroidBuild.GetDevicePauseDiagnosticExtraScriptingDefines());

            string[] shaders = PortableRuntimeV2AtomicAndroidBuild.GetDevicePauseDiagnosticShaderAssetPaths();
            Assert.AreEqual(9, shaders.Length);
            CollectionAssert.Contains(
                shaders,
                "Assets/Shaders/PortableRuntimeV2RK3326Default.shader");
            CollectionAssert.Contains(
                shaders,
                "Assets/Shaders/PortableRuntimeV2RdbActionArray.shader");

            StringAssert.Contains(
                "Current-Best Device Pause Diagnostic Release Android ARM64",
                PortableRuntimeV2AtomicAndroidBuild.DevicePauseDiagnosticReleaseMenuPath);

            string helper = ReadProjectFile(
                "Assets/Editor/PortableRuntimeV2/PortableRuntimeV2AtomicAndroidBuild.cs");
            StringAssert.Contains("new[] { GraphicsDeviceType.OpenGLES3 }", helper);
            StringAssert.Contains("VerifyTemporaryGraphicsApis(explicitGraphicsApis);", helper);
            StringAssert.Contains("Exact Android graphics API restoration verification failed.", helper);
        }

        [Test]
        public void DeviceArmIsTheExistingMinimalL1R1L3LatchWithoutProfilerOrPauseGate()
        {
            string diagnostic = ReadProjectFile(
                "Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2DevicePauseDiagnostic.cs");
            StringAssert.StartsWith(
                "#if PORTABLE_RUNTIME_V2_DEVICE_PAUSE_DIAGNOSTIC",
                diagnostic);
            StringAssert.Contains("Input.GetKey(KeyCode.JoystickButton4)", diagnostic);
            StringAssert.Contains("Input.GetKey(KeyCode.JoystickButton5)", diagnostic);
            StringAssert.Contains("Input.GetKey(KeyCode.JoystickButton8)", diagnostic);
            StringAssert.Contains("ARM latched by L1+R1+L3", diagnostic);
            StringAssert.Contains("no Pause-state gate", diagnostic);
            StringAssert.Contains("CaptureSeconds = 30.0", diagnostic);
            StringAssert.Contains("SettleSeconds = 8.0", diagnostic);
            StringAssert.DoesNotContain("ProfilerRecorder", diagnostic);
            StringAssert.DoesNotContain("Unity.Profiling", diagnostic);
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
