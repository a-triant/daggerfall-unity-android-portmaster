#if UNITY_EDITOR
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Wenzil.Console.Tests
{
    public sealed class ConsoleInputHistoryTests
    {
        private GameObject eventSystemObject;
        private GameObject consoleObject;
        private ConsoleController controller;
        private ConsoleUI consoleUI;
        private InputField inputField;
        private EventSystem eventSystem;

        [TearDown]
        public void TearDown()
        {
            if (consoleObject != null)
                Object.DestroyImmediate(consoleObject);
            if (eventSystemObject != null)
                Object.DestroyImmediate(eventSystemObject);
        }

        [Test]
        public void PreviousAndNextRespectOrderBoundariesAndRestoreDraft()
        {
            var history = new ConsoleInputHistory(20);
            history.AddNewInputEntry("first");
            history.AddNewInputEntry("second");

            Assert.IsTrue(history.TryNavigatePrevious("unfinished", out string value));
            Assert.AreEqual("second", value);
            Assert.IsTrue(history.TryNavigatePrevious(value, out value));
            Assert.AreEqual("first", value);
            Assert.IsTrue(history.TryNavigatePrevious(value, out value));
            Assert.AreEqual("first", value, "Previous must stop at the oldest entry.");

            Assert.IsTrue(history.TryNavigateNext(out value));
            Assert.AreEqual("second", value);
            Assert.IsTrue(history.TryNavigateNext(out value));
            Assert.AreEqual("unfinished", value, "Next past the newest entry must restore the draft.");
            Assert.IsFalse(history.TryNavigateNext(out value));
        }

        [Test]
        public void EmptyInputsAndConsecutiveRepeatedCommandsAreHandledSafely()
        {
            var history = new ConsoleInputHistory(20);
            history.AddNewInputEntry(string.Empty);
            history.AddNewInputEntry("   ");
            Assert.IsFalse(history.TryNavigatePrevious("draft", out string value));
            Assert.AreEqual("draft", value);

            history.AddNewInputEntry("help");
            history.AddNewInputEntry("HELP");
            Assert.AreEqual(1, history.Count);
            Assert.IsTrue(history.TryNavigatePrevious(string.Empty, out value));
            Assert.AreEqual("help", value);
        }

        [Test]
        public void CapacityAndSubmissionAfterBrowsingKeepNewestCommandsInOrder()
        {
            var history = new ConsoleInputHistory(3);
            history.AddNewInputEntry("one");
            history.AddNewInputEntry("two");
            history.AddNewInputEntry("three");
            history.AddNewInputEntry("four");

            Assert.IsTrue(history.TryNavigatePrevious("draft", out string value));
            Assert.AreEqual("four", value);
            history.AddNewInputEntry("five");
            Assert.AreEqual(3, history.Count);

            Assert.IsTrue(history.TryNavigatePrevious(string.Empty, out value));
            Assert.AreEqual("five", value, "Submitting a command must reset browsing to the newest entry.");
            Assert.IsTrue(history.TryNavigatePrevious(value, out value));
            Assert.AreEqual("four", value);
            Assert.IsTrue(history.TryNavigatePrevious(value, out value));
            Assert.AreEqual("three", value, "The oldest retained entry must be the third command.");
        }

        [Test]
        public void ResetNavigationPreservesCurrentSessionHistory()
        {
            var history = new ConsoleInputHistory(20);
            history.AddNewInputEntry("look");
            Assert.IsTrue(history.TryNavigatePrevious("draft", out _));

            history.ResetNavigation();

            Assert.AreEqual(1, history.Count);
            Assert.IsTrue(history.TryNavigatePrevious("new draft", out string value));
            Assert.AreEqual("look", value);
        }

        [Test]
        public void KeyboardAndNativeRequestsRequireConsoleInputFocusAndSurviveCloseReopen()
        {
            CreateConsoleHarness();
            ConsoleInputHistory history = GetHistory();
            history.AddNewInputEntry("first");
            history.AddNewInputEntry("second");
            inputField.text = "unfinished";

            inputField.DeactivateInputField();
            eventSystem.SetSelectedGameObject(null);
            controller.PreviousCommandHistory(string.Empty);
            Assert.AreEqual("second", inputField.text,
                "The native bridge must restore console input focus and navigate history.");

            InvokeKeyboardHistory(KeyCode.UpArrow);
            Assert.AreEqual("first", inputField.text);
            InvokeKeyboardHistory(KeyCode.DownArrow);
            Assert.AreEqual("second", inputField.text);
            InvokeKeyboardHistory(KeyCode.DownArrow);
            Assert.AreEqual("unfinished", inputField.text);

            consoleUI.CloseConsole();
            inputField.text = "closed input";
            controller.PreviousCommandHistory(string.Empty);
            Assert.AreEqual("closed input", inputField.text, "History requests must do nothing while closed.");
            Assert.AreEqual(2, history.Count, "Closing the console must preserve the session history.");

            consoleUI.OpenConsole();
            FocusInputField();
            InvokeKeyboardHistory(KeyCode.UpArrow);
            Assert.AreEqual("second", inputField.text, "Reopening must start from the newest command.");
        }

        private void CreateConsoleHarness()
        {
            eventSystemObject = new GameObject("ConsoleHistoryTestEventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
            eventSystem = eventSystemObject.GetComponent<EventSystem>();

            consoleObject = new GameObject("ConsoleHistoryTest", typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup));
            consoleObject.SetActive(false);

            var inputObject = CreateChild("Input", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            inputField = inputObject.AddComponent<InputField>();
            var inputText = CreateChild("InputText", typeof(RectTransform), typeof(CanvasRenderer));
            Text inputTextComponent = inputText.AddComponent<Text>();
            inputTextComponent.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            inputField.textComponent = inputTextComponent;
            inputField.targetGraphic = inputObject.GetComponent<Image>();

            var outputObject = CreateChild("Output", typeof(RectTransform), typeof(CanvasRenderer));
            Text outputText = outputObject.AddComponent<Text>();
            outputText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            var outputAreaObject = CreateChild("OutputArea", typeof(RectTransform));
            ScrollRect outputArea = outputAreaObject.AddComponent<ScrollRect>();
            var scrollbarObject = CreateChild("Scrollbar", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            Scrollbar scrollbar = scrollbarObject.AddComponent<Scrollbar>();

            controller = consoleObject.AddComponent<ConsoleController>();
            consoleUI = consoleObject.AddComponent<ConsoleUI>();
            consoleUI.inputField = inputField;
            consoleUI.outputText = outputText;
            consoleUI.outputArea = outputArea;
            consoleUI.scrollbar = scrollbar;
            controller.ui = consoleUI;

            consoleObject.SetActive(true);
        }

        private GameObject CreateChild(string name, params System.Type[] components)
        {
            var child = new GameObject(name, components);
            child.transform.SetParent(consoleObject.transform, false);
            return child;
        }

        private void FocusInputField()
        {
            eventSystem.SetSelectedGameObject(inputField.gameObject);
            inputField.ActivateInputField();
            if (!inputField.isFocused)
            {
                FieldInfo allowInput = typeof(InputField).GetField("m_AllowInput", BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.IsNotNull(allowInput, "Unity UI must expose its edit-focus state to this EditMode harness.");
                allowInput.SetValue(inputField, true);
            }
            Assert.IsTrue(inputField.isFocused, "The test field must own edit focus before navigation.");
        }

        private void InvokeKeyboardHistory(KeyCode key)
        {
            MethodInfo method = typeof(ConsoleController).GetMethod("HandleHistoryKey", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(method);
            method.Invoke(controller, new object[] { key });
        }

        private ConsoleInputHistory GetHistory()
        {
            FieldInfo field = typeof(ConsoleController).GetField("inputHistory", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(field);
            return (ConsoleInputHistory)field.GetValue(controller);
        }
    }
}
#endif
