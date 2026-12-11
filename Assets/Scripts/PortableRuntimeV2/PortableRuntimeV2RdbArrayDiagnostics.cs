using System;
using System.Collections.Generic;
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    /// <summary>
    /// Bounded diagnostics for the ordinary-RDB Array owner. Records the first
    /// distinct (block, reason) pairs of a session, then reports a throttled
    /// applied/total summary so the final state of the dungeon is visible
    /// instead of individual transitions. At most MaximumPairs pair lines and
    /// MaximumSummaries summary lines per process.
    /// </summary>
    internal static class PortableRuntimeV2RdbArrayDiagnostics
    {
        private const int MaximumPairs = 64;
        private const int MaximumSummaries = 18;
        private const float SummarySeconds = 10f;
        private static readonly HashSet<string> Seen = new HashSet<string>(StringComparer.Ordinal);
        private static int logged;
        private static int summaries;
        private static float nextSummary;

        internal static void Note(string blockName, string reason)
        {
            if (string.IsNullOrEmpty(reason))
                return;
            if (string.Equals(reason, "awaiting-gameplay-start", StringComparison.Ordinal))
                return;
            if (logged >= MaximumPairs)
                return;
            string key = (blockName ?? "<unknown>") + "|" + reason;
            if (!Seen.Add(key))
                return;
            logged++;
            Debug.Log("[PRV2 RDB] block=" + (blockName ?? "<unknown>") +
                " reason=" + reason);
        }

        internal static void Tick(int appliedOwners, int totalOwners)
        {
            if (summaries >= MaximumSummaries || totalOwners <= 0)
                return;
            float now = Time.realtimeSinceStartup;
            if (now < nextSummary)
                return;
            nextSummary = now + SummarySeconds;
            summaries++;
            Debug.Log("[PRV2 RDB] summary applied=" + appliedOwners +
                " total=" + totalOwners + " pairLines=" + logged);
        }
    }
}
