using System;
using UnityEngine;

// Root namespace on purpose: DaggerfallBillboardBatch.cs only imports
// DaggerfallWorkshop.PortableRuntimeV2 under editor/development defines.
namespace DaggerfallWorkshop
{
    /// <summary>
    /// Nature billboard city-lamp switch. DFU_BILLBOARD_LAMP_LIGHT=0 compiles the
    /// lamp payload loop out of the RK3326 batch shader for nature atlases only.
    /// Lights (210) and animals (201) keep the loop.
    /// </summary>
    public static class PortableRuntimeV2BillboardLampLight
    {
        public const string EnableVariable = "DFU_BILLBOARD_LAMP_LIGHT";
        public const string NoLampKeyword = "PORTABLE_RUNTIME_V2_BILLBOARD_NO_LAMP";
        // Owner decision (2026-11-19): smooth gameplay is worth more than lamp
        // pools on grass and trees, so the no-lamp variant is the default.
        public const bool DefaultEnabled = false;
        private const string PreferenceKey = "DFU_BILLBOARD_LAMP_LIGHT";
        private const string LogPrefix = "[PRV2 LIGHTS] ";

        private static bool enabled = ReadConfigured();

        public static bool Enabled { get { return enabled; } }

        /// <summary>
        /// Owner-facing toggle (Optimization Manager). Takes effect for batches
        /// created after the change; an already streamed location keeps its
        /// material until it is rebuilt.
        /// </summary>
        public static void SetEnabled(bool value)
        {
            bool forcedByEnvironment = false;
            try
            {
                forcedByEnvironment = !string.IsNullOrEmpty(
                    Environment.GetEnvironmentVariable(EnableVariable));
            }
            catch (Exception) { }

            enabled = value;
            if (!forcedByEnvironment)
            {
                try { PlayerPrefs.SetInt(PreferenceKey, value ? 1 : 0); PlayerPrefs.Save(); }
                catch (Exception) { }
            }
            UnityEngine.Debug.Log(LogPrefix + "billboard_lamp=" + (value ? "on" : "off") +
                " source=settings" + (forcedByEnvironment ? " (env override active)" : string.Empty));
        }

        public static bool ParseEnabled(string raw)
        {
            if (string.IsNullOrEmpty(raw))
                return DefaultEnabled;
            switch (raw.Trim().ToLowerInvariant())
            {
                case "1":
                case "on":
                case "true":
                    return true;
                case "0":
                case "off":
                case "false":
                    return false;
                default:
                    return DefaultEnabled; // fail safe: keep the proven loop
            }
        }

        public static bool ShouldEnableNoLampKeyword(bool lampLightEnabled, int archive)
        {
            return !lampLightEnabled &&
                PortableRuntimeV2RK3326Profile.IsNatureTextureArchive(archive);
        }

        public static bool ShouldEnableNoLampKeyword(int archive)
        {
            return ShouldEnableNoLampKeyword(enabled, archive);
        }

        private static bool ReadConfigured()
        {
            string raw = null;
            try { raw = Environment.GetEnvironmentVariable(EnableVariable); }
            catch (Exception) { }

            bool value;
            string source;
            if (!string.IsNullOrEmpty(raw))
            {
                value = ParseEnabled(raw);
                source = "env";
            }
            else
            {
                int stored = DefaultEnabled ? 1 : 0;
                try { stored = PlayerPrefs.GetInt(PreferenceKey, stored); }
                catch (Exception) { }
                value = stored != 0;
                source = "prefs";
            }

            try
            {
                UnityEngine.Debug.Log(LogPrefix + "billboard_lamp=" + (value ? "on" : "off") +
                    " source=" + source +
                    " keyword=" + NoLampKeyword);
            }
            catch (Exception) { }
            return value;
        }
    }
}
