#if UNITY_EDITOR
using System;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using DaggerfallWorkshop.Game;

namespace DaggerfallWorkshop.PortableRuntimeV2.Editor
{
    public sealed class PortableRuntimeV2TouchscreenHandheldProfileContractTests
    {
        [TestCase(true, false)]
        [TestCase(false, true)]
        public void PortableHandheldProfileControlsTouchscreenUiInitialization(
            bool portableHandheldProfileActive,
            bool expectedEnabled)
        {
            Assert.AreEqual(
                expectedEnabled,
                TouchscreenInputManager.ShouldInitializeTouchscreenUi(portableHandheldProfileActive));
        }

        [Test]
        public void HandheldGateDisablesTouchManagerBeforeLayoutAndJoystickStartup()
        {
            string manager = ReadSource("Assets/Android/Scripts/TouchscreenInputManager.cs");
            string awake = ExtractMethod(manager, "private void Awake()", "private void Start()");
            string start = ExtractMethod(manager, "private void Start()", "public void SetUIAlpha");
            string setup = ExtractMethod(manager, "private void Setup()", "private void Update()");

            int profileGate = awake.IndexOf(
                "ShouldInitializeTouchscreenUi(PortableRuntimeV2PortableHandheldProfile.IsActive)",
                StringComparison.Ordinal);
            int deactivateRoot = awake.IndexOf("gameObject.SetActive(false);", StringComparison.Ordinal);
            int setupSingleton = awake.IndexOf("SetupSingleton()", StringComparison.Ordinal);

            Assert.That(profileGate, Is.GreaterThanOrEqualTo(0));
            Assert.That(deactivateRoot, Is.GreaterThan(profileGate));
            Assert.That(setupSingleton, Is.GreaterThan(deactivateRoot));
            StringAssert.Contains("Setup();", start);
            StringAssert.Contains("TouchscreenLayoutsManager.Instance.LoadLastSelectedOrDefaultLayout();", setup);

            string joystick = ReadSource("Assets/Android/Scripts/StaticTouchscreenJoystickOrDPad.cs");
            StringAssert.Contains("private void Start()", joystick);
            StringAssert.Contains("SetJoystickRadius();", joystick);
            string button = ReadSource("Assets/Android/Scripts/TouchscreenButton.cs");
            StringAssert.Contains("joystickOrDPad.enabled = false;", button);
            StringAssert.Contains("joystickOrDPad.enabled = true;", button);

            string defaultLayout = ReadSource("Assets/Android/Text/initial-default-layout.json");
            int joystickConfig = defaultLayout.IndexOf("\"name\": \"joystick\"", StringComparison.Ordinal);
            Assert.That(joystickConfig, Is.GreaterThanOrEqualTo(0));
            int joystickConfigEnd = defaultLayout.IndexOf("\n    },", joystickConfig, StringComparison.Ordinal);
            Assert.That(joystickConfigEnd, Is.GreaterThan(joystickConfig));
            string joystickBlock = defaultLayout.Substring(joystickConfig, joystickConfigEnd - joystickConfig);
            StringAssert.Contains("\"buttonType\": \"Joystick\"", joystickBlock);
            StringAssert.Contains("\"isEnabled\": true", joystickBlock);

            string controlsPrefab = ReadSource("Assets/Android/Prefabs/TouchscreenControlsManager.prefab");
            StringAssert.Contains("m_Name: TouchscreenControlsManager", controlsPrefab);
            StringAssert.Contains("m_Name: Joysticks", controlsPrefab);
            StringAssert.Contains("m_RenderMode: 2", controlsPrefab);
            StringAssert.Contains("m_Camera: {fileID: 0}", controlsPrefab);
        }

        [Test]
        public void NonHandheldAndroidRetainsExistingTouchscreenLayoutBehavior()
        {
            Assert.IsTrue(TouchscreenInputManager.ShouldInitializeTouchscreenUi(false));

            string manager = ReadSource("Assets/Android/Scripts/TouchscreenInputManager.cs");
            string start = ExtractMethod(manager, "private void Start()", "public void SetUIAlpha");
            string setup = ExtractMethod(manager, "private void Setup()", "private void Update()");
            string button = ReadSource("Assets/Android/Scripts/TouchscreenButton.cs");
            string controlsWindow = ReadSource("Assets/Scripts/Game/UserInterfaceWindows/DaggerfallJoystickControlsWindow.cs");

            StringAssert.Contains("Setup();", start);
            StringAssert.Contains("TouchscreenLayoutsManager.Instance.LoadLastSelectedOrDefaultLayout();", setup);
            StringAssert.Contains("TouchscreenInputManager.IsTouchscreenInputEnabled = enableOnScreenControlsCheckbox.IsChecked;", controlsWindow);
            StringAssert.Contains("case TouchscreenButtonType.DPad:", button);
            StringAssert.Contains("case TouchscreenButtonType.Joystick:", button);
            StringAssert.Contains("joystickOrDPad.enabled = true;", button);
        }

        [Test]
        public void PortableHandheldProfileSuppressesTouchStateButKeepsPhysicalControllerPath()
        {
            Assert.IsFalse(TouchscreenInputManager.ShouldInitializeTouchscreenUi(true));

            string manager = ReadSource("Assets/Android/Scripts/TouchscreenInputManager.cs");
            StringAssert.Contains(
                "ShouldInitializeTouchscreenUi(PortableRuntimeV2PortableHandheldProfile.IsActive) &&",
                manager);
            StringAssert.Contains(
                "if (!ShouldInitializeTouchscreenUi(PortableRuntimeV2PortableHandheldProfile.IsActive) || !isMobilePlatform)",
                manager);

            string input = ReadSource("Assets/Scripts/Game/InputManager.cs");
            string movement = ExtractMethod(input, "void FindInputAxisActions()", "#endregion");
            StringAssert.Contains("if (!EnableController", movement);
            StringAssert.Contains("Input.GetAxis(movementAxisBindingCache[0])", movement);
            StringAssert.Contains("Input.GetAxis(movementAxisBindingCache[1])", movement);
            StringAssert.Contains("TouchscreenInputManager.GetAxis(AxisActions.MovementHorizontal)", movement);

            StringAssert.Contains("Input.GetAxis(cameraAxisBindingCache[0])", input);
            StringAssert.Contains("EnableController && GetKeyDown(joystickUICache[button], false)", input);
            StringAssert.DoesNotContain("StaticTouchscreenJoystickOrDPad", input);
        }

        private static string ReadSource(string relativePath)
        {
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            return File.ReadAllText(Path.Combine(projectRoot, relativePath));
        }

        private static string ExtractMethod(string source, string startMarker, string endMarker)
        {
            int start = source.IndexOf(startMarker, StringComparison.Ordinal);
            Assert.That(start, Is.GreaterThanOrEqualTo(0), "Missing source marker: " + startMarker);
            int end = source.IndexOf(endMarker, start + startMarker.Length, StringComparison.Ordinal);
            Assert.That(end, Is.GreaterThan(start), "Missing source marker: " + endMarker);
            return source.Substring(start, end - start);
        }
    }
}
#endif
