using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using System;
using System.Linq;
using System.Collections.Generic;


namespace Wenzil.Console
{
    /// <summary>
    /// The behavior of the console.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(ConsoleController))]
    public class ConsoleController : MonoBehaviour
    {
        private const int inputHistoryCapacity = 20;

        public ConsoleUI ui;
        public KeyCode toggleKey = KeyCode.BackQuote;
        public bool closeOnEscape = false;
        public string AwakeMessage = "Type Help for list of commands and Help <command> for more details on a specific command";

        private ConsoleInputHistory inputHistory = new ConsoleInputHistory(inputHistoryCapacity);

        void Awake()
        {
            /* This instantiation causes a bug when Unity rebuilds the project while in play mode
               Solution: move it to class level initialization, and make inputHistoryCapacity a const */
            // inputHistory = new ConsoleInputHistory(inputHistoryCapacity); 
        }

        void Start()
        {
            DaggerfallWorkshop.Game.InputManager.OnSavedKeyBinds += GetConsoleKeyBind;
        }

        void OnEnable()
        {
            DaggerfallWorkshop.Game.InputManager.OnLoadedKeyBinds += GetConsoleKeyBind;
            Console.OnConsoleLog += ui.AddNewOutputLine;
            ui.onSubmitCommand += ExecuteCommand;
            ui.onToggleConsole += OnConsoleToggle;
            ui.onClearConsole += inputHistory.ResetNavigation;
            ui.AddNewOutputLine(AwakeMessage);
        }

        void OnDisable()
        {
            DaggerfallWorkshop.Game.InputManager.OnLoadedKeyBinds -= GetConsoleKeyBind;
            Console.OnConsoleLog -= ui.AddNewOutputLine;
            ui.onSubmitCommand -= ExecuteCommand;
            ui.onToggleConsole -= OnConsoleToggle;
            ui.onClearConsole -= inputHistory.ResetNavigation;
        }

        void Update()
        {
            if (DaggerfallWorkshop.Game.InputManager.Instance.GetKeyDown(toggleKey) || IsAndroidEscapingConsole())
                ui.ToggleConsole();
            else if (DaggerfallWorkshop.Game.InputManager.Instance.GetBackButtonDown() && closeOnEscape)
                ui.CloseConsole();
            else if (Input.GetKeyDown(KeyCode.UpArrow))
                HandleHistoryKey(KeyCode.UpArrow);
            else if (Input.GetKeyDown(KeyCode.DownArrow))
                HandleHistoryKey(KeyCode.DownArrow);
        }

        private bool IsAndroidEscapingConsole() => Application.isMobilePlatform && ui.isConsoleOpen && DaggerfallWorkshop.Game.InputManager.Instance.GetBackButtonDown();

        private void OnConsoleToggle(bool open)
        {
            inputHistory.ResetNavigation();
        }

        /// <summary>
        /// Native input bridges may send these messages for reserved controller chords.
        /// Both requests are ignored unless this console is open; the explicit bridge
        /// also restores input focus after a submitted command.
        /// </summary>
        public void PreviousCommandHistory(string unused)
        {
            NavigateInputHistoryFromBridge(true);
        }

        public void NextCommandHistory(string unused)
        {
            NavigateInputHistoryFromBridge(false);
        }

        /// <summary>
        /// Native caret bridges. The owner moves the InputField caret by one
        /// character; key injection into Unity proved unreliable on device.
        /// </summary>
        public void MoveCaretLeft(string unused)
        {
            MoveCaret(-1);
        }

        public void MoveCaretRight(string unused)
        {
            MoveCaret(1);
        }

        private void MoveCaret(int delta)
        {
            if (ui == null || ui.inputField == null)
                return;

            InputField field = ui.inputField;
            if (!field.isFocused && field.isActiveAndEnabled)
                field.ActivateInputField();

            string text = field.text ?? string.Empty;
            int position = Mathf.Clamp(field.caretPosition + delta, 0, text.Length);
            field.caretPosition = position;
            field.selectionAnchorPosition = position;
            field.selectionFocusPosition = position;
            field.ForceLabelUpdate();
        }

        private void HandleHistoryKey(KeyCode key)
        {
            if (key == KeyCode.UpArrow)
                NavigateInputHistory(true);
            else if (key == KeyCode.DownArrow)
                NavigateInputHistory(false);
        }

        private void NavigateInputHistory(bool previous)
        {
            if (!HasConsoleInputFocus())
                return;

            NavigateInputHistoryCore(previous);
        }

        /// <summary>
        /// Explicit native bridge: the console is already open, so history must
        /// remain reachable even after InputField lost focus on submit. Restore
        /// focus first, then use the same bounded ConsoleInputHistory owner.
        /// </summary>
        private void NavigateInputHistoryFromBridge(bool previous)
        {
            bool eligible = ui != null && ui.isConsoleOpen &&
                            ui.inputField != null &&
                            ui.inputField.isActiveAndEnabled;
            bool navigated = false;

            if (eligible)
            {
                if (!ui.inputField.isFocused)
                    ui.inputField.ActivateInputField();
                navigated = NavigateInputHistoryCore(previous);
            }
            LogBridgeHistory(previous, eligible, navigated);
        }

        private bool NavigateInputHistoryCore(bool previous)
        {
            string navigatedToInput;
            bool navigated = previous
                ? inputHistory.TryNavigatePrevious(ui.inputField.text, out navigatedToInput)
                : inputHistory.TryNavigateNext(out navigatedToInput);

            if (navigated)
                ui.SetInputText(navigatedToInput);
            return navigated;
        }

        private static int bridgeHistoryLogCount;

        private void LogBridgeHistory(bool previous, bool eligible, bool navigated)
        {
            if (bridgeHistoryLogCount >= 16)
                return;
            ++bridgeHistoryLogCount;
            Debug.Log("[PRV2 CONSOLEHIST] action=" + (previous ? "UP" : "DOWN") +
                      " eligible=" + eligible + " navigated=" + navigated +
                      " entries=" + inputHistory.Count);
        }

        private bool HasConsoleInputFocus()
        {
            if (ui == null || !ui.isConsoleOpen || ui.inputField == null ||
                !ui.inputField.isActiveAndEnabled || !ui.inputField.isFocused)
                return false;

            EventSystem eventSystem = EventSystem.current;
            return eventSystem == null || eventSystem.currentSelectedGameObject == ui.inputField.gameObject;
        }

        private void ExecuteCommand(string input)
        {
            string[] parts = input.Split(' ');
            string command = parts[0];
            string[] args = parts.Skip(1).ToArray();

            Console.Log("> " + input);
            Console.Log(ConsoleCommandsDatabase.ExecuteCommand(command, args));
            inputHistory.AddNewInputEntry(input);
        }


        public void GetConsoleKeyBind()
        {
            toggleKey = DaggerfallWorkshop.Game.InputManager.Instance.GetBinding(DaggerfallWorkshop.Game.InputManager.Actions.ToggleConsole);
            if (toggleKey == KeyCode.None)
                toggleKey = KeyCode.BackQuote;
        }



    }
}
