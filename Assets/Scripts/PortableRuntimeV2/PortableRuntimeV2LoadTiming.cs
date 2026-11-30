// Project:         Daggerfall Unity
// Copyright:       Copyright (C) 2009-2023 Daggerfall Workshop
// Web Site:        http://www.dfworkshop.net
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
// Source Code:     https://github.com/Interkarma/daggerfall-unity

using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    /// <summary>
    /// Lab measurement of how a dungeon is assembled, phase by phase.
    ///
    /// Entering a dungeon costs one very long frame (13.7 s measured on the
    /// device). Which part of the layout owns that time was never measured, and
    /// guessing at it would mean optimising the wrong phase. This accumulates
    /// the wall time of each phase across all blocks and prints one line.
    ///
    /// Lab gate: DFU_LOAD_TIMING=1, otherwise every call is a branch on a cached
    /// false.
    /// </summary>
    internal static class PortableRuntimeV2LoadTiming
    {
        private const string Variable = "DFU_LOAD_TIMING";

        private static int enabledState = -1;
        private static readonly Dictionary<string, double> totals =
            new Dictionary<string, double>(16);
        private static readonly Dictionary<string, int> counts =
            new Dictionary<string, int>(16);
        private static readonly List<string> order = new List<string>(16);
        /* The save-load timeline needs its own storage: LogSummary() resets the
         * layout counters in the middle of a load, which would erase it. */
        private static readonly Dictionary<string, double> loadTotals =
            new Dictionary<string, double>(16);
        private static readonly List<string> loadOrder = new List<string>(16);

        internal static bool Enabled
        {
            get
            {
                if (enabledState < 0)
                    enabledState = System.Environment.GetEnvironmentVariable(Variable) == "1" ? 1 : 0;
                return enabledState == 1;
            }
        }

        internal static long Stamp()
        {
            return Enabled ? Stopwatch.GetTimestamp() : 0L;
        }

        internal static void Add(string phase, long stamp)
        {
            if (!Enabled || stamp == 0L)
                return;
            long now = Stopwatch.GetTimestamp();
            double milliseconds = (now - stamp) * 1000.0 / Stopwatch.Frequency;
            double total;
            totals.TryGetValue(phase, out total);
            totals[phase] = total + milliseconds;
            int count;
            counts.TryGetValue(phase, out count);
            counts[phase] = count + 1;
            if (!order.Contains(phase))
                order.Add(phase);
        }

        /// <summary>
        /// Save-load timeline: named steps of one load, accumulated in their own
        /// storage so the per-dungeon layout summary cannot reset them.
        /// </summary>
        internal static void MarkLoad(string phase, ref long stamp)
        {
            if (!Enabled)
                return;
            long now = Stopwatch.GetTimestamp();
            if (stamp != 0L)
            {
                double milliseconds = (now - stamp) * 1000.0 / Stopwatch.Frequency;
                double total;
                loadTotals.TryGetValue(phase, out total);
                loadTotals[phase] = total + milliseconds;
                if (!loadOrder.Contains(phase))
                    loadOrder.Add(phase);
            }
            stamp = now;
        }

        /// <summary>
        /// Clears the timeline at the start of one save load, so markers
        /// collected by a street entry (which never ends with a log) cannot leak
        /// into the next measurement.
        /// </summary>
        internal static void BeginLoad()
        {
            if (!Enabled)
                return;
            loadTotals.Clear();
            loadOrder.Clear();
        }

        internal static void LogLoad(string tag, bool reset)
        {
            if (!Enabled)
                return;
            string detail = string.Empty;
            for (int i = 0; i < loadOrder.Count; i++)
            {
                if (i > 0)
                    detail += ";";
                detail += loadOrder[i] + "=" + loadTotals[loadOrder[i]].ToString("F1", CultureInfo.InvariantCulture) +
                    "ms";
            }
            UnityEngine.Debug.Log("[PRV2 PHASES] " + tag + " " + detail);
            if (!reset)
                return;
            loadTotals.Clear();
            loadOrder.Clear();
        }

        internal static void Reset()
        {
            totals.Clear();
            counts.Clear();
            order.Clear();
        }

        internal static void LogSummary(double totalMilliseconds, int blocks)
        {
            if (!Enabled)
                return;
            order.Sort(delegate(string left, string right)
            {
                double a;
                double b;
                totals.TryGetValue(left, out a);
                totals.TryGetValue(right, out b);
                return b.CompareTo(a);
            });
            string detail = string.Empty;
            for (int i = 0; i < order.Count; i++)
            {
                if (i > 0)
                    detail += ";";
                detail += order[i] + "=" + totals[order[i]].ToString("F1", CultureInfo.InvariantCulture) +
                    "ms/" + counts[order[i]].ToString(CultureInfo.InvariantCulture);
            }
            UnityEngine.Debug.Log("[PRV2 LOADTIME] blocks=" + blocks.ToString(CultureInfo.InvariantCulture) +
                " total=" + totalMilliseconds.ToString("F1", CultureInfo.InvariantCulture) + "ms" +
                " " + detail);
            Reset();
        }
    }
}
