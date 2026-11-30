#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_RUNTIME_COOKER_POC || PORTABLE_RUNTIME_V2_DEVICE_GENERATED_RESOURCES
namespace DaggerfallWorkshop.PortableRuntimeV2
{
    public sealed partial class PortableRuntimeV2RuntimeCookerPoc
    {
        /// <summary>
        /// Shared root for the texture pack, dependency state, Array and FAR
        /// stores. The texture cooker must not invent a second cache root.
        /// </summary>
        public static string TexturePrepareRoot
        {
            get { return PocCache.Root; }
        }

        public static bool IsAnyJobRunning
        {
            get { return owner != null && owner.busy; }
        }

        /// <summary>
        /// The tracked RMB-major FAR coordinator stays active between its
        /// per-RMB sub-jobs, when no single job is busy.
        /// </summary>
        public static bool IsFarPrepareAllRunning
        {
            get { return owner != null && owner.farPrepareAllActive; }
        }
    }
}
#endif
