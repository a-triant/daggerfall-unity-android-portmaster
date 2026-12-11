using System;
using DaggerfallWorkshop;
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    [Serializable]
    public struct PortableRuntimeV2ExteriorVisualContentChange
    {
        public PortableRuntimeV2ExteriorSeason PreviousSeason { get; private set; }
        public PortableRuntimeV2ExteriorSeason CurrentSeason { get; private set; }
        public PortableRuntimeV2ExteriorVisualContentRevision PreviousRevision { get; private set; }
        public PortableRuntimeV2ExteriorVisualContentRevision CurrentRevision { get; private set; }

        public PortableRuntimeV2ExteriorVisualContentChange(
            PortableRuntimeV2ExteriorSeason previousSeason,
            PortableRuntimeV2ExteriorSeason currentSeason,
            PortableRuntimeV2ExteriorVisualContentRevision previousRevision,
            PortableRuntimeV2ExteriorVisualContentRevision currentRevision)
        {
            PreviousSeason = previousSeason;
            CurrentSeason = currentSeason;
            PreviousRevision = previousRevision;
            CurrentRevision = currentRevision;
        }
    }

    /// <summary>
    /// Resource-independent owner for the process/runtime exterior visual
    /// content epoch. It observes WorldTime only after normal DFU services are
    /// ready and never creates graphics, scene, or ownership objects.
    /// </summary>
    public sealed class PortableRuntimeV2ExteriorVisualContentStateOwner
    {
        private readonly PortableRuntimeV2ExteriorVisualContentTracker tracker =
            new PortableRuntimeV2ExteriorVisualContentTracker();
        private bool monthObservationSubscribed;

        public event Action<PortableRuntimeV2ExteriorVisualContentChange> ContentChanged;

        public PortableRuntimeV2ExteriorSeason CurrentSeason
        {
            get { return tracker.CurrentSeason; }
        }

        public PortableRuntimeV2ExteriorVisualContentRevision CurrentRevision
        {
            get { return tracker.CurrentRevision; }
        }

        public bool HasObservedContent
        {
            get { return tracker.HasSeason && tracker.CurrentRevision.IsValid; }
        }

        public bool IsMonthObservationSubscribed
        {
            get { return monthObservationSubscribed; }
        }

        public bool ObserveEffectiveSeason(PortableRuntimeV2ExteriorSeason season)
        {
            string error;
            return ObserveEffectiveSeason(season, out error);
        }

        public bool ObserveEffectiveSeason(
            PortableRuntimeV2ExteriorSeason season,
            out string error)
        {
            error = null;
            PortableRuntimeV2ExteriorSeason previousSeason = tracker.CurrentSeason;
            PortableRuntimeV2ExteriorVisualContentRevision previousRevision = tracker.CurrentRevision;
            bool changed;
            try
            {
                changed = tracker.ObserveEffectiveSeason(season);
            }
            catch (Exception exception)
            {
                error = exception.Message;
                return false;
            }

            if (!changed)
                return false;

            RaiseContentChanged(new PortableRuntimeV2ExteriorVisualContentChange(
                previousSeason,
                tracker.CurrentSeason,
                previousRevision,
                tracker.CurrentRevision));
            return true;
        }

        public bool ObserveMonth(int month, out string error)
        {
            error = null;
            PortableRuntimeV2ExteriorSeason season;
            try
            {
                season = PortableRuntimeV2ExteriorSeasonRules.FromMonth(month);
            }
            catch (Exception exception)
            {
                error = exception.Message;
                return false;
            }
            return ObserveEffectiveSeason(season, out error);
        }

        /// <summary>
        /// Idempotently initializes the single runtime observer from the
        /// current stock WorldTime. This is allocation-free with respect to
        /// V2 graphics/resources and is safe to call repeatedly. The return
        /// value reports whether the current season/revision is valid, not
        /// whether this call advanced the content epoch.
        /// </summary>
        public bool EnsureCurrentExteriorContentObserved(out string error)
        {
            error = null;
            DaggerfallUnity dfUnity = DaggerfallUnity.HasInstance
                ? DaggerfallUnity.Instance
                : null;
            if (dfUnity == null || !dfUnity.IsReady || dfUnity.WorldTime == null)
            {
                error = "DaggerfallUnity and WorldTime are not ready for exterior content observation.";
                return false;
            }

            if (!monthObservationSubscribed)
            {
                WorldTime.OnNewMonth += WorldTime_OnNewMonth;
                monthObservationSubscribed = true;
            }

            ObserveMonth(dfUnity.WorldTime.Now.Month, out error);
            if (!string.IsNullOrEmpty(error))
                return false;
            if (!HasObservedContent)
            {
                error = "Current exterior content observation did not produce a valid season/revision.";
                return false;
            }
            return true;
        }

        public PortableRuntimeV2ExteriorVisualContentToken Capture(
            PortableRuntimeV2GenerationToken generationToken)
        {
            return new PortableRuntimeV2ExteriorVisualContentToken(
                generationToken,
                tracker.CurrentSeason,
                tracker.CurrentRevision);
        }

        public void StopObservation()
        {
            if (!monthObservationSubscribed)
                return;
            WorldTime.OnNewMonth -= WorldTime_OnNewMonth;
            monthObservationSubscribed = false;
        }

        private void WorldTime_OnNewMonth()
        {
            if (!PortableRuntimeV2Config.InstrumentationEnabled || !DaggerfallUnity.HasInstance)
                return;
            DaggerfallUnity dfUnity = DaggerfallUnity.Instance;
            if (dfUnity == null || dfUnity.WorldTime == null)
                return;

            string error;
            if (!ObserveMonth(dfUnity.WorldTime.Now.Month, out error) && !string.IsNullOrEmpty(error))
                PortableRuntimeV2Diagnostics.RecordObserverError();
        }

        private void RaiseContentChanged(PortableRuntimeV2ExteriorVisualContentChange change)
        {
            Action<PortableRuntimeV2ExteriorVisualContentChange> handler = ContentChanged;
            if (handler == null)
                return;
            try
            {
                handler(change);
            }
            catch (Exception)
            {
                PortableRuntimeV2Diagnostics.RecordObserverError();
            }
        }
    }

    /// <summary>
    /// Process/runtime façade consumed by D-R3A, D-R4B, and D-R5A. The
    /// mutable state owner remains private; consumers receive only snapshots
    /// and the current token.
    /// </summary>
    public static class PortableRuntimeV2ExteriorVisualContentAuthority
    {
        private static PortableRuntimeV2ExteriorVisualContentStateOwner owner =
            new PortableRuntimeV2ExteriorVisualContentStateOwner();

        public static event Action<PortableRuntimeV2ExteriorVisualContentChange> ContentChanged
        {
            add { owner.ContentChanged += value; }
            remove { owner.ContentChanged -= value; }
        }

        public static PortableRuntimeV2ExteriorSeason CurrentSeason
        {
            get { return owner.CurrentSeason; }
        }

        public static PortableRuntimeV2ExteriorVisualContentRevision CurrentRevision
        {
            get { return owner.CurrentRevision; }
        }

        public static bool HasObservedContent
        {
            get { return PortableRuntimeV2Config.InstrumentationEnabled && owner.HasObservedContent; }
        }

        public static bool EnsureCurrentExteriorContentObserved(out string error)
        {
            if (!PortableRuntimeV2Config.InstrumentationEnabled)
            {
                error = "Portable Runtime V2 instrumentation is disabled.";
                return false;
            }
            return owner.EnsureCurrentExteriorContentObserved(out error);
        }

        public static PortableRuntimeV2ExteriorVisualContentToken Capture(
            PortableRuntimeV2GenerationToken generationToken)
        {
            if (!PortableRuntimeV2Config.InstrumentationEnabled)
                return default(PortableRuntimeV2ExteriorVisualContentToken);
            return owner.Capture(generationToken);
        }

        internal static bool ObserveEffectiveSeason(
            PortableRuntimeV2ExteriorSeason season,
            out string error)
        {
            if (!PortableRuntimeV2Config.InstrumentationEnabled)
            {
                error = "Portable Runtime V2 instrumentation is disabled.";
                return false;
            }
            return owner.ObserveEffectiveSeason(season, out error);
        }

        internal static bool IsMonthObservationSubscribed
        {
            get { return owner.IsMonthObservationSubscribed; }
        }

#if UNITY_EDITOR
        /// <summary>
        /// Editor-only test boundary that invokes the same owner replacement
        /// used for a new runtime. It is not available in player builds and
        /// does not participate in ordinary gameplay lifecycle.
        /// </summary>
        public static void ResetForTests()
        {
            ResetForNewRuntime();
        }
#endif

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetForNewRuntime()
        {
            if (owner != null)
                owner.StopObservation();
            owner = new PortableRuntimeV2ExteriorVisualContentStateOwner();
        }
    }
}
