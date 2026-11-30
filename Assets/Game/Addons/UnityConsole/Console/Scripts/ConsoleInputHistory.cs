using System;
using System.Collections.Generic;

namespace Wenzil.Console
{
    /// <summary>
    /// Bounded, in-memory history for recently submitted console commands.
    /// Entries are stored from oldest to newest, with a draft slot after the newest entry.
    /// </summary>
    public class ConsoleInputHistory
    {
        private readonly List<string> inputHistory;
        private readonly int maxCapacity;
        private int currentIndex;
        private string draft;
        private bool isNavigating;

        public int Count { get { return inputHistory.Count; } }

        public ConsoleInputHistory(int maxCapacity)
        {
            this.maxCapacity = Math.Max(1, maxCapacity);
            inputHistory = new List<string>(this.maxCapacity);
            currentIndex = 0;
        }

        /// <summary>
        /// Moves to the previous command, saving the current input as a draft when browsing starts.
        /// Returns false without changing the input when history is empty.
        /// </summary>
        public bool TryNavigatePrevious(string currentInput, out string navigatedInput)
        {
            navigatedInput = currentInput ?? string.Empty;
            if (inputHistory.Count == 0)
                return false;

            if (!isNavigating)
            {
                draft = navigatedInput;
                currentIndex = inputHistory.Count;
                isNavigating = true;
            }

            if (currentIndex > 0)
                currentIndex--;

            navigatedInput = inputHistory[currentIndex];
            return true;
        }

        /// <summary>
        /// Moves to the next command, restoring the saved draft after the newest entry.
        /// Returns false when history browsing has not started.
        /// </summary>
        public bool TryNavigateNext(out string navigatedInput)
        {
            navigatedInput = draft ?? string.Empty;
            if (!isNavigating)
                return false;

            if (currentIndex < inputHistory.Count - 1)
            {
                currentIndex++;
                navigatedInput = inputHistory[currentIndex];
                return true;
            }

            string savedDraft = draft ?? string.Empty;
            ResetNavigation();
            navigatedInput = savedDraft;
            return true;
        }

        /// <summary>
        /// Adds a submitted command. Empty inputs are ignored and consecutive case-insensitive
        /// duplicates remain suppressed, matching the console's previous history behavior.
        /// </summary>
        public void AddNewInputEntry(string input)
        {
            ResetNavigation();

            if (string.IsNullOrWhiteSpace(input))
                return;

            if (inputHistory.Count > 0 &&
                string.Equals(inputHistory[inputHistory.Count - 1], input, StringComparison.OrdinalIgnoreCase))
                return;

            inputHistory.Add(input);
            if (inputHistory.Count > maxCapacity)
                inputHistory.RemoveAt(0);

            currentIndex = inputHistory.Count;
        }

        /// <summary>
        /// Ends an active browse without removing commands from the current-session history.
        /// </summary>
        public void ResetNavigation()
        {
            currentIndex = inputHistory.Count;
            draft = null;
            isNavigating = false;
        }

        /// <summary>
        /// Clears all history entries and returns navigation to the initial state.
        /// </summary>
        public void Clear()
        {
            inputHistory.Clear();
            ResetNavigation();
        }
    }
}
