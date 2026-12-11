#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_OPTIMIZATION_MANAGER_DIAGNOSTIC
using System;
using System.Collections.Generic;
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    public sealed partial class PortableRuntimeV2OptimizationManager
    {
        private sealed class JournalView
        {
            public float Y;
            public bool Follow = true, Details;
            public int Dropped;
        }
        private readonly Dictionary<string, JournalView> journalViews = new Dictionary<string, JournalView>(StringComparer.Ordinal);
        private string journalViewKey;

        private void SelectJournalView(string key)
        {
            if (key == journalViewKey) return;
            journalViewKey = key;
            if (!journalViews.TryGetValue(key, out JournalView view))
            { view = new JournalView(); journalViews.Add(key, view); }
            detailScroll.y = view.Y; followJournal = view.Follow;
            displayedDropped = view.Dropped; showJobDetails = view.Details;
            displayedVersion = -1; displayedJournal = string.Empty;
            cachedJobDetails = null; nextJobDetailsRefresh = 0;
        }

        private void SaveJournalView()
        {
            if (journalViewKey == null || !journalViews.TryGetValue(journalViewKey, out JournalView view)) return;
            view.Y = detailScroll.y; view.Follow = followJournal;
            view.Dropped = displayedDropped; view.Details = showJobDetails;
        }
    }
}
#endif
