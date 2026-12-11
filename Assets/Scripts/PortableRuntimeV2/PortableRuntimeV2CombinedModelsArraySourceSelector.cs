using DaggerfallWorkshop;
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    /// <summary>The three exterior CombinedModels Array presentations supported by diagnostics.</summary>
    public enum PortableRuntimeV2CombinedModelsArraySource
    {
        Stock = 0,
        PcCooked = 1,
        DeviceCache = 2,
    }

    /// <summary>
    /// Session-only source override for the diagnostic build. Without an explicit
    /// override, the persistent Array preference keeps its existing STOCK/OFF and
    /// DEVICE_CACHE/ON meaning. Interior targets never consume the override.
    /// </summary>
    public static class PortableRuntimeV2CombinedModelsArraySourceSelector
    {
        private static bool diagnosticOverrideActive;
        private static PortableRuntimeV2CombinedModelsArraySource diagnosticSource;

        public static bool IsPcCookedSourceAvailable
        {
            get
            {
#if PORTABLE_RUNTIME_V2_COMPACT_DEVICE_GENERATED_RELEASE
                return false;
#else
                return true;
#endif
            }
        }

        public static bool IsDiagnosticOverrideActive
        {
            get
            {
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_OPTIMIZATION_MANAGER_DIAGNOSTIC
                return diagnosticOverrideActive;
#else
                return false;
#endif
            }
        }

        public static PortableRuntimeV2CombinedModelsArraySource EffectiveExteriorSource
        {
            get { return GetEffectiveSource(true); }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetDiagnosticSelection()
        {
            diagnosticOverrideActive = false;
            diagnosticSource = PortableRuntimeV2CombinedModelsArraySource.Stock;
        }

        public static PortableRuntimeV2CombinedModelsArraySource GetEffectiveSource(bool exteriorSource)
        {
            bool persistentEnabled = PortableRuntimeV2DeviceOptimizationSettings.CombinedModelsArrayEnabled;
            return ResolveEffectiveSource(
                exteriorSource,
                persistentEnabled,
                IsDiagnosticOverrideActive,
                diagnosticSource);
        }

        public static PortableRuntimeV2CombinedModelsArraySource ResolveEffectiveSource(
            bool exteriorSource,
            bool persistentArrayEnabled,
            bool hasDiagnosticOverride,
            PortableRuntimeV2CombinedModelsArraySource diagnosticMode)
        {
            if (exteriorSource && hasDiagnosticOverride && IsValid(diagnosticMode))
            {
                if (IsSelectable(diagnosticMode, IsPcCookedSourceAvailable))
                    return diagnosticMode;
            }

            return persistentArrayEnabled
                ? PortableRuntimeV2CombinedModelsArraySource.DeviceCache
                : PortableRuntimeV2CombinedModelsArraySource.Stock;
        }

        public static PortableRuntimeV2CombinedModelsArraySource Next(
            PortableRuntimeV2CombinedModelsArraySource source,
            int direction)
        {
            return Next(source, direction, IsPcCookedSourceAvailable);
        }

        public static PortableRuntimeV2CombinedModelsArraySource Next(
            PortableRuntimeV2CombinedModelsArraySource source,
            int direction,
            bool includePcCooked)
        {
            if (!includePcCooked)
            {
                if (source == PortableRuntimeV2CombinedModelsArraySource.Stock)
                    return PortableRuntimeV2CombinedModelsArraySource.DeviceCache;
                if (source == PortableRuntimeV2CombinedModelsArraySource.DeviceCache)
                    return PortableRuntimeV2CombinedModelsArraySource.Stock;
                return direction < 0
                    ? PortableRuntimeV2CombinedModelsArraySource.Stock
                    : PortableRuntimeV2CombinedModelsArraySource.DeviceCache;
            }

            int value = (int)source;
            if (!IsValid(source))
                value = 0;
            int step = direction < 0 ? -1 : 1;
            value = (value + step + 3) % 3;
            return (PortableRuntimeV2CombinedModelsArraySource)value;
        }

        public static string GetSourceLabel(PortableRuntimeV2CombinedModelsArraySource source)
        {
            switch (source)
            {
                case PortableRuntimeV2CombinedModelsArraySource.Stock: return "STOCK";
                case PortableRuntimeV2CombinedModelsArraySource.PcCooked: return "PC_COOKED";
                case PortableRuntimeV2CombinedModelsArraySource.DeviceCache: return "DEVICE_CACHE";
                default: return "INVALID";
            }
        }

#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_OPTIMIZATION_MANAGER_DIAGNOSTIC
        public static bool TrySetDiagnosticSource(
            PortableRuntimeV2CombinedModelsArraySource source,
            out string error)
        {
            if (!IsSelectable(source, IsPcCookedSourceAvailable))
            {
                error = "Unavailable exterior CombinedModels Array source.";
                return false;
            }

            diagnosticSource = source;
            diagnosticOverrideActive = true;
            error = null;

            if (Application.isPlaying)
                PortableRuntimeV2CombinedModelsAtlasTarget.ReloadCatalogAndRefreshTargets();

            return true;
        }

        public static void ClearDiagnosticSource()
        {
            if (!diagnosticOverrideActive)
                return;

            diagnosticOverrideActive = false;
            if (Application.isPlaying)
                PortableRuntimeV2CombinedModelsAtlasTarget.ReloadCatalogAndRefreshTargets();
        }

        internal static void SetDiagnosticSourceForContractTesting(
            bool active,
            PortableRuntimeV2CombinedModelsArraySource source)
        {
            diagnosticOverrideActive = active;
            diagnosticSource = source;
        }
#endif

        private static bool IsValid(PortableRuntimeV2CombinedModelsArraySource source)
        {
            return source == PortableRuntimeV2CombinedModelsArraySource.Stock ||
                source == PortableRuntimeV2CombinedModelsArraySource.PcCooked ||
                source == PortableRuntimeV2CombinedModelsArraySource.DeviceCache;
        }

        private static bool IsSelectable(
            PortableRuntimeV2CombinedModelsArraySource source,
            bool includePcCooked)
        {
            return IsValid(source) &&
                (includePcCooked || source != PortableRuntimeV2CombinedModelsArraySource.PcCooked);
        }
    }
}
