namespace DaggerfallWorkshop.PortableRuntimeV2
{
    /// <summary>
    /// Narrow diagnostic configuration for the Stage A contracts.
    /// This is intentionally not a quality or user settings surface.
    /// </summary>
    public static class PortableRuntimeV2Config
    {
        public const string LifecycleObserverObjectName = "PortableRuntimeV2.DevelopmentDiagnostics";

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        private static bool instrumentationEnabled = true;
#else
        private static bool instrumentationEnabled = false;
#endif

#if PORTABLE_RUNTIME_V2_ISOLATION
        private static bool isolationInstrumentationEnabled = true;
#else
        private static bool isolationInstrumentationEnabled = false;
#endif

#if UNITY_EDITOR || DEVELOPMENT_BUILD || PORTABLE_RUNTIME_V2_FRAMEWORK_DIAGNOSTICS
        private static bool frameWorkInstrumentationEnabled = true;
#else
        private static bool frameWorkInstrumentationEnabled = false;
#endif

        /// <summary>
        /// Enables the lifecycle observer and development accounting.
        /// Release builds default to the safe no-op state and have no user-facing switch.
        /// </summary>
        public static bool InstrumentationEnabled
        {
            get
            {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                return instrumentationEnabled;
#else
                return false;
#endif
            }
            set
            {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                instrumentationEnabled = value;
#endif
            }
        }

        /// <summary>
        /// Enables only the steady-state isolation controller in the
        /// release-equivalent Portable Runtime V2 diagnostic payload. It is
        /// off by default in Editor and Development builds; Editor diagnostics
        /// require the explicit Editor toggle, and player diagnostics require
        /// PORTABLE_RUNTIME_V2_ISOLATION. This is intentionally separate from
        /// the broader Stage A instrumentation switch.
        /// </summary>
        public static bool IsolationInstrumentationEnabled
        {
            get
            {
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_ISOLATION
                return isolationInstrumentationEnabled;
#else
                return false;
#endif
            }
            set
            {
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_ISOLATION
                isolationInstrumentationEnabled = value;
#endif
            }
        }

        /// <summary>
        /// Enables the bounded frame-work/CPU recorder used by the dedicated
        /// profiling candidate. A non-Development player must explicitly
        /// define PORTABLE_RUNTIME_V2_FRAMEWORK_DIAGNOSTICS; ordinary release
        /// builds compile this surface out.
        /// </summary>
        public static bool FrameWorkInstrumentationEnabled
        {
            get
            {
#if UNITY_EDITOR || DEVELOPMENT_BUILD || PORTABLE_RUNTIME_V2_FRAMEWORK_DIAGNOSTICS
                return frameWorkInstrumentationEnabled;
#else
                return false;
#endif
            }
            set
            {
#if UNITY_EDITOR || DEVELOPMENT_BUILD || PORTABLE_RUNTIME_V2_FRAMEWORK_DIAGNOSTICS
                frameWorkInstrumentationEnabled = value;
#endif
            }
        }

        /// <summary>
        /// True when Stage A instrumentation is disabled and stock DFU should be unaffected.
        /// </summary>
        public static bool IsSafeNoOp
        {
            get { return !InstrumentationEnabled; }
        }
    }
}
