using System;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    /// <summary>
    /// Device-class prune/trim ladder for PortableRuntimeV2MemoryGovernor.
    ///
    /// A 1 GiB-class handheld and a 1.9 GiB handheld need different numbers:
    /// the 45% rule that protects the small device fires on a perfectly healthy
    /// 1.9 GB city working set (871-891 MB) and drops caches that resident
    /// renderers still reference, which was physically measured in the earlier revision as
    /// the cause of the late rotation stutters. The large class therefore moves
    /// the routine prune above the measured city footprint and keeps the small
    /// class unchanged.
    ///
    /// The class is derived only from MemTotal. There is no user-facing switch
    /// and no per-game override; an unreadable MemTotal falls back to the small
    /// (conservative) class.
    /// </summary>
    public static class PortableRuntimeV2MemoryGovernorPolicy
    {
        internal const long LargeDeviceThresholdKilobytes = 1500L * 1024L;
        internal const int LargePrunePercent = 65;
        internal const long LargePruneCapKilobytes = 1300L * 1024L;
        internal const int LargeTrimPercent = 75;
        internal const long LargeTrimCapKilobytes = 1500L * 1024L;

        internal const int SmallPrunePercent = 45;
        internal const long SmallPruneCapKilobytes = 900L * 1024L;
        internal const int SmallTrimPercent = 55;
        internal const long SmallTrimCapKilobytes = 1050L * 1024L;

        internal const long PruneFloorKilobytes = 500L * 1024L;
        internal const long TrimFloorKilobytes = 650L * 1024L;

        /// <summary>
        /// Resolves the prune/trim thresholds in kilobytes for a MemTotal.
        /// Pure: same input, same output, no I/O and no state.
        /// </summary>
        public static void ComputeThresholds(
            long totalKilobytes,
            out long pruneKilobytes,
            out long trimKilobytes,
            out bool largeDevice)
        {
            if (totalKilobytes <= 0)
                totalKilobytes = 1024L * 1024L;

            largeDevice = totalKilobytes >= LargeDeviceThresholdKilobytes;
            int prunePercent = largeDevice ? LargePrunePercent : SmallPrunePercent;
            int trimPercent = largeDevice ? LargeTrimPercent : SmallTrimPercent;
            long pruneCap = largeDevice ? LargePruneCapKilobytes : SmallPruneCapKilobytes;
            long trimCap = largeDevice ? LargeTrimCapKilobytes : SmallTrimCapKilobytes;

            long prune = totalKilobytes * prunePercent / 100L;
            long trim = totalKilobytes * trimPercent / 100L;
            if (prune < PruneFloorKilobytes)
                prune = PruneFloorKilobytes;
            if (prune > pruneCap)
                prune = pruneCap;
            if (trim < TrimFloorKilobytes)
                trim = TrimFloorKilobytes;
            if (trim > trimCap)
                trim = trimCap;

            pruneKilobytes = prune;
            trimKilobytes = trim;
        }
    }
}
