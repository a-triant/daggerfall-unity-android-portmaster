using System;
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    /// <summary>
    /// Dormant, environment-gated texture memory policy.
    ///
    /// DFU_TEXTURE_MEMORY=bit16 stores MaterialReader albedo/emission textures
    /// as RGBA4444 instead of the stock ARGB32 format. Normal maps keep ARGB32.
    /// Missing/empty/other values leave the stock scene-selected format.
    ///
    /// This is a laboratory switch for the texture-memory phase. The future
    /// Optimization Manager entry will drive the same policy through a
    /// persistent setting instead of the environment.
    /// </summary>
    public static class PortableRuntimeV2TextureMemoryPolicy
    {
        public const string EnvironmentVariable = "DFU_TEXTURE_MEMORY";

        static bool initialized;
        static bool bit16;
        static string configured = string.Empty;
        static bool logged;

        public static SupportedAlphaTextureFormats EffectiveAlphaFormat(
            SupportedAlphaTextureFormats stock)
        {
            EnsureInitialized();
            return bit16 ? SupportedAlphaTextureFormats.RGBA444 : stock;
        }

        public static bool IsBit16
        {
            get { EnsureInitialized(); return bit16; }
        }

        static void EnsureInitialized()
        {
            if (initialized)
                return;
            initialized = true;

            string value;
            try
            {
                value = Environment.GetEnvironmentVariable(EnvironmentVariable);
            }
            catch (Exception)
            {
                return;
            }

            if (string.IsNullOrEmpty(value))
                return;

            configured = value.Trim().ToLowerInvariant();
            if (configured == "bit16" || configured == "16")
                bit16 = true;

            if (!logged)
            {
                logged = true;
                Debug.Log("[DFU_TEXTURE_MEMORY] mode=" + configured +
                    (bit16 ? " active=bit16" : " active=stock"));
            }
        }
    }
}
