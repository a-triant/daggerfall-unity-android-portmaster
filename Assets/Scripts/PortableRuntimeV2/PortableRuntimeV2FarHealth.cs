using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    public enum PortableRuntimeV2FarHealthState
    {
        Unknown = 0,
        Building,
        Ok,
        Degraded,
        NoData,
    }

    /// <summary>
    /// Truthful FAR status: how many Far blocks in the loaded location asked for
    /// a proxy and how many actually hold one.  The settings switch is a
    /// preference; this is the measured result, so the UI can no longer show
    /// "ON" while every loaded block quietly stayed on stock geometry.
    ///
    /// Counters are a gauge over the currently loaded Far set, not a running
    /// total: a block that leaves the Far band is removed from both sides.
    /// </summary>
    public static class PortableRuntimeV2FarHealth
    {
        private const int MinimumSamples = 4;

        private static int entered;
        private static int ready;
        private static int failed;
        private static bool warnedNoData;
        private static bool warnedDegraded;
        private static string lastFailure = string.Empty;

        public static void Reset()
        {
            entered = 0;
            ready = 0;
            failed = 0;
            warnedNoData = false;
            warnedDegraded = false;
            lastFailure = string.Empty;
        }

        public static int Entered { get { return entered; } }
        public static int Ready { get { return ready; } }
        public static int Failed { get { return failed; } }

        /// <summary>A target entered the Far band and asked for a proxy.</summary>
        public static void NoteEnter()
        {
            entered++;
        }

        /// <summary>The target received its proxy and is rendering it.</summary>
        public static void NoteReady()
        {
            /* A retry after a cleared latch converts its earlier failure into
             * a success, so the gauge stays consistent with the Far set. */
            if (failed > 0)
                failed--;
            if (ready < entered)
                ready++;
            Evaluate();
        }

        public static void NoteFailure(string detail, bool noRecord)
        {
            if (ready + failed < entered)
                failed++;
            if (!string.IsNullOrEmpty(detail))
                lastFailure = detail;
            if (noRecord && !warnedNoData)
            {
                warnedNoData = true;
                Debug.LogWarning("[PRV2 FARHEALTH] state=no-data entered=" + entered +
                    " failed=" + failed + " detail=" + detail +
                    "; run Prepare All FAR for this build");
            }
            Evaluate();
        }

        /// <summary>The target stopped requesting a proxy (left Far or released).</summary>
        public static void NoteLeave(bool hadProxy, bool hadFailure)
        {
            if (entered > 0)
                entered--;
            if (hadProxy && ready > 0)
                ready--;
            if (hadFailure && failed > 0)
                failed--;
        }

        public static void NoteFailureCleared()
        {
            if (failed > 0)
                failed--;
        }

        public static PortableRuntimeV2FarHealthState State
        {
            get
            {
                if (entered < MinimumSamples)
                    return PortableRuntimeV2FarHealthState.Unknown;
                /* ProbeBuild activity is visible through PendingFarBuildCount;
                 * the state stays Building until the drain settles so a city
                 * that is still queuing never reads as broken. */
                if (PortableRuntimeV2StockCombinedModelsTierTarget.PendingFarBuildCount > 0 &&
                    failed == 0)
                    return PortableRuntimeV2FarHealthState.Building;
                if (ready * 10 >= entered * 9)
                    return PortableRuntimeV2FarHealthState.Ok;
                if (ready > 0)
                    return PortableRuntimeV2FarHealthState.Degraded;
                return PortableRuntimeV2FarHealthState.NoData;
            }
        }

        public static string Summary
        {
            get
            {
                if (entered == 0)
                    return "no Far blocks yet";
                switch (State)
                {
                    case PortableRuntimeV2FarHealthState.Ok:
                        return "working " + ready + "/" + entered;
                    case PortableRuntimeV2FarHealthState.Building:
                        return "building " + ready + "/" + entered;
                    case PortableRuntimeV2FarHealthState.Degraded:
                        return "degraded " + ready + "/" + entered;
                    case PortableRuntimeV2FarHealthState.NoData:
                        return "no cache records 0/" + entered;
                    default:
                        return "sampling " + ready + "/" + entered;
                }
            }
        }

        public static string FailureDetail
        {
            get { return lastFailure; }
        }

        /// <summary>Green only for a measured pass; never for a bare preference.</summary>
        public static bool IsMeasuredOk
        {
            get { return State == PortableRuntimeV2FarHealthState.Ok; }
        }

        private static void Evaluate()
        {
            if (!warnedDegraded &&
                State == PortableRuntimeV2FarHealthState.Degraded)
            {
                warnedDegraded = true;
                Debug.LogWarning("[PRV2 FARHEALTH] state=degraded ready=" + ready +
                    " entered=" + entered + " failed=" + failed +
                    " detail=" + lastFailure);
            }
        }
    }
}
