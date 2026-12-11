using UnityEngine;
using DaggerfallWorkshop.Game;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    /// <summary>
    /// Exact-equivalence reductions for recurring actor hot paths. The Editor
    /// and development builds expose one reversible A/B switch; player builds
    /// always use the optimized implementation.
    /// </summary>
    public static class PortableRuntimeV2ActorHotPathOptimizations
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD || PORTABLE_RUNTIME_V2_ACTOR_HOT_PATH_DIAGNOSTICS
        private static bool enabled = true;
        private static long skippedHearingRaycasts;

        public static bool Enabled
        {
            get { return enabled; }
            set { enabled = value; }
        }

        public static long SkippedHearingRaycasts
        {
            get { return skippedHearingRaycasts; }
        }

        public static void ResetDiagnostics()
        {
            skippedHearingRaycasts = 0;
        }

        public static void RecordSkippedHearingRaycast()
        {
            skippedHearingRaycasts++;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetForRuntimeSession()
        {
            enabled = true;
            skippedHearingRaycasts = 0;
        }
#else
        public static bool Enabled
        {
            get { return true; }
        }
#endif

        /// <summary>
        /// A hearing ray cannot change the stock result after the strict stock
        /// range predicate is false. Keep NaN and boundary behavior identical.
        /// </summary>
        public static bool IsWithinHearingRange(
            float distanceToTarget,
            float maximumHearingDistance)
        {
            return distanceToTarget < maximumHearingDistance;
        }

        public static bool ShouldSkipHearingRaycast(
            bool optimizationEnabled,
            bool withinHearingRange)
        {
            return optimizationEnabled && !withinHearingRange;
        }

        /// <summary>
        /// Builds the same exclusion mask as the legacy LINQ/GetMask path,
        /// without creating an iterator or a temporary layer-name array.
        /// Layer names are resolved each call so the public source list remains
        /// authoritative if a development mod changes it.
        /// </summary>
        public static int GetMobilePersonObstacleMask(int mobileAssetLayer)
        {
            int ignoredMask = 0;
            string[] ignoredLayerNames = DFULayerMasks.CorporealIgnoredLayers;
            for (int i = 0; i < ignoredLayerNames.Length; i++)
            {
                int ignoredLayer = LayerMask.NameToLayer(ignoredLayerNames[i]);
                if (ignoredLayer >= 0)
                    ignoredMask |= 1 << ignoredLayer;
            }

            string mobileLayerName = LayerMask.LayerToName(mobileAssetLayer);
            int mobileLayerIndex = LayerMask.NameToLayer(mobileLayerName);
            if (mobileLayerIndex >= 0)
                ignoredMask |= 1 << mobileLayerIndex;

            return ~ignoredMask;
        }
    }
}
