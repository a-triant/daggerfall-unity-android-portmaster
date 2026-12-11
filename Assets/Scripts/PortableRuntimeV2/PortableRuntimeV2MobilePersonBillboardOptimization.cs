using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    /// <summary>
    /// Development A/B control and shared policy for the measured idle-billboard
    /// orientation candidate. The Editor switch defaults off; player builds stay
    /// stock until the candidate is explicitly promoted after qualification.
    /// </summary>
    public static class PortableRuntimeV2MobilePersonBillboardOptimization
    {
#if UNITY_EDITOR
        private static bool enabled;

        public static bool Enabled
        {
            get { return enabled; }
            set { enabled = value; }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetForRuntimeSession()
        {
            enabled = false;
        }
#else
        public static bool Enabled
        {
            get { return false; }
        }
#endif

        public static bool TryGetIdleOrientationFastPath(
            bool candidateEnabled,
            bool isIdle,
            int lastOrientation,
            out bool requiresRefresh)
        {
            requiresRefresh = false;
            if (!candidateEnabled || !isIdle)
                return false;

            // Both stock idle animation sets have only orientation zero.
            // Reapply that state once when entering idle from a stale orientation.
            requiresRefresh = lastOrientation != 0;
            return true;
        }
    }
}
