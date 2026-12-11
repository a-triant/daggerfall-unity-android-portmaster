#if UNITY_EDITOR
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    /// <summary>
    /// Editor-only A/B switch for exact same-FixedUpdate enemy query reuse.
    /// The candidate starts disabled and has no saved or cross-frame state.
    /// </summary>
    public static class PortableRuntimeV2EnemyQueryOptimizations
    {
        private static bool duplicatePlayerSightEnabled;

        public static bool DuplicatePlayerSightEnabled
        {
            get { return duplicatePlayerSightEnabled; }
            set { duplicatePlayerSightEnabled = value; }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetForRuntimeSession()
        {
            duplicatePlayerSightEnabled = false;
        }

        /// <summary>
        /// A sight result is reusable only after an actual ray in the same
        /// FixedUpdate, from the stock handler, for the still-selected player,
        /// before target search can change query inputs or action-door state.
        /// </summary>
        public static bool TryGetReusableDirectPlayerSightResult(
            bool enabled,
            bool hasSameFixedUpdateRaycast,
            bool usesStockHandler,
            bool currentTargetIsPlayer,
            bool targetSearchOccurred,
            bool precheckResult,
            out bool result)
        {
            if (enabled && hasSameFixedUpdateRaycast && usesStockHandler &&
                currentTargetIsPlayer && !targetSearchOccurred)
            {
                result = precheckResult;
                return true;
            }

            result = false;
            return false;
        }
    }
}
#endif
