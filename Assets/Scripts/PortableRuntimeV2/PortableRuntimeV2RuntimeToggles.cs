using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    /// <summary>
    /// Session-scoped switches owned by the in-game Optimization Manager.
    ///
    /// These are deliberately not persisted: every launch starts from the
    /// optimized defaults, and a player who turns one off gets the stock
    /// behaviour for that session only.
    /// </summary>
    public static class PortableRuntimeV2RuntimeToggles
    {
        private static bool snowCameraVolume = true;

        /// <summary>
        /// ON keeps the camera-sized snow emitter (default). OFF restores the
        /// stock full-area snow field.
        /// </summary>
        public static bool SnowCameraVolume
        {
            get { return snowCameraVolume; }
            set
            {
                if (snowCameraVolume == value)
                    return;
                snowCameraVolume = value;
                try
                {
                    RK3326WeatherParticlePartition.RebuildLive();
                    if (value && RK3326WeatherParticlePartition.VolumeEnabled)
                        RK3326RainVolume.Rebuild();
                    else
                        RK3326RainVolume.Restore();
                }
                catch (System.Exception exception)
                {
                    Debug.LogWarning("[PRV2 SNOW] volume rebuild failed: " + exception.Message);
                }
            }
        }
    }
}
