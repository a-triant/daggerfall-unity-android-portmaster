using System;
using System.Collections.Generic;
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    /// <summary>
    /// Camera-sized emitter volume for the stock rain system.
    ///
    /// Rain has no world collision and no splash sub-emitter, so it never
    /// matches the snow partition. Its cost is particle count and overdraw, and
    /// the stock emitter spreads both over a whole exterior cell. The rain is
    /// therefore handled separately: the emitter box is clamped, the emission
    /// rate is scaled with the footprint so the on-screen density stays the
    /// same, and the emitter follows the camera.
    ///
    /// The authored vertical placement is preserved - only XZ follows the
    /// player - because rain is already spawned at the right height in the
    /// stock scene.
    /// </summary>
    internal static class RK3326RainVolume
    {
        private const string LogPrefix = "[RK3326 RAIN] ";
        private const float DefaultWidth = 36f;
        private const float DefaultDepth = 36f;
        private const float ForwardOffset = 7f;

        private static float volumeWidth = DefaultWidth;
        private static float volumeDepth = DefaultDepth;
        private static float volumeDensity = 1f;
        private static bool parsed;

        private static void ParseSettings()
        {
            if (parsed)
                return;
            parsed = true;
            try
            {
                string size = Environment.GetEnvironmentVariable("DFU_RAIN_VOLUME_SIZE");
                if (!string.IsNullOrEmpty(size))
                {
                    string[] parts = size.Trim().Split('x');
                    float w, d;
                    if (parts.Length >= 2 &&
                        float.TryParse(parts[0], System.Globalization.NumberStyles.Float,
                            System.Globalization.CultureInfo.InvariantCulture, out w) &&
                        float.TryParse(parts[1], System.Globalization.NumberStyles.Float,
                            System.Globalization.CultureInfo.InvariantCulture, out d) &&
                        w > 0f && d > 0f)
                    {
                        volumeWidth = w;
                        volumeDepth = d;
                    }
                }

                string density = Environment.GetEnvironmentVariable("DFU_RAIN_VOLUME_DENSITY");
                float multiplier;
                if (!string.IsNullOrEmpty(density) &&
                    float.TryParse(density.Trim(), System.Globalization.NumberStyles.Float,
                        System.Globalization.CultureInfo.InvariantCulture, out multiplier) &&
                    multiplier > 0f)
                {
                    volumeDensity = multiplier;
                }
            }
            catch (Exception)
            {
            }
        }

        private static readonly List<ParticleSystem> systems = new List<ParticleSystem>(8);
        private static readonly List<float> originalRates = new List<float>(8);
        private static readonly List<int> originalMax = new List<int>(8);
        private static GameObject currentRoot;
        private static GameObject lastRoot;
        private static bool applied;

        internal static bool Applied { get { return applied; } }

        internal static void Apply(GameObject root)
        {
            if (root == null)
            {
                Restore();
                return;
            }

            if (applied && currentRoot == root)
                return;

            Restore();
            lastRoot = root;

            ParticleSystem main = root.GetComponent<ParticleSystem>();
            if (main == null)
            {
                ParticleSystem[] all = root.GetComponentsInChildren<ParticleSystem>(true);
                if (all.Length == 0)
                    return;
                main = all[0];
            }

            Vector3 scale = main.shape.scale;
            if (main.shape.shapeType != ParticleSystemShapeType.Box ||
                scale.x <= 0f || scale.z <= 0f)
                return;

            ParseSettings();
            float width = Mathf.Min(scale.x, volumeWidth);
            float depth = Mathf.Min(scale.z, volumeDepth);
            float ratio = (width * depth) / (scale.x * scale.z) * volumeDensity;
            if (ratio >= 0.999f)
                return;

            systems.Clear();
            originalRates.Clear();
            originalMax.Clear();
            foreach (ParticleSystem system in root.GetComponentsInChildren<ParticleSystem>(true))
            {
                if (system == null)
                    continue;
                var emission = system.emission;
                var module = system.main;
                systems.Add(system);
                originalRates.Add(emission.rateOverTimeMultiplier);
                originalMax.Add(module.maxParticles);

                emission.rateOverTimeMultiplier = emission.rateOverTimeMultiplier * ratio;
                module.maxParticles = Mathf.Max(16, (int)(module.maxParticles * ratio));
            }

            RK3326WeatherVolumeFollower follower = root.GetComponent<RK3326WeatherVolumeFollower>();
            if (follower == null)
                follower = root.AddComponent<RK3326WeatherVolumeFollower>();
            follower.Configure(ForwardOffset, 0f, 0f, true);

            currentRoot = root;
            applied = true;
            Debug.Log(LogPrefix + "volume=1 systems=" + systems.Count +
                " size=" + width.ToString("F0") + "x" + depth.ToString("F0") +
                " src=" + scale.x.ToString("F0") + "x" + scale.z.ToString("F0") +
                " ratio=" + ratio.ToString("F3"));
        }

        internal static void Restore()
        {
            if (!applied)
                return;

            for (int i = 0; i < systems.Count; i++)
            {
                ParticleSystem system = systems[i];
                if (system == null)
                    continue;
                var emission = system.emission;
                emission.rateOverTimeMultiplier = originalRates[i];
                var module = system.main;
                module.maxParticles = originalMax[i];
            }

            if (currentRoot != null)
            {
                RK3326WeatherVolumeFollower follower =
                    currentRoot.GetComponent<RK3326WeatherVolumeFollower>();
                if (follower != null)
                    UnityEngine.Object.Destroy(follower);
            }

            systems.Clear();
            originalRates.Clear();
            originalMax.Clear();
            currentRoot = null;
            applied = false;
            Debug.Log(LogPrefix + "volume=0");
        }

        internal static void Rebuild()
        {
            GameObject root = currentRoot != null ? currentRoot : lastRoot;
            Restore();
            if (root != null)
                Apply(root);
        }
    }
}
