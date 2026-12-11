using System;
using System.Collections.Generic;
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    /// <summary>
    /// Bounds native weather collision searches with four spatial emitters.
    /// Keeps the authored High collision, full emission area and aggregate
    /// particle budgets. PlayerWeather still owns weather/inside activation.
    ///
    /// The quality mode is switchable at runtime so a diagnostic A/B can
    /// decompose the snow cost into collision (CPU) and drawing (GPU) without
    /// asking for a staged scene.
    /// </summary>
    internal sealed class RK3326WeatherParticlePartition : IDisposable
    {
        const int Grid = 2;
        const int CellCount = Grid * Grid;
        const float AbSeconds = 45f;
        const float VolumeWidth = 60f;
        const float VolumeDepth = 60f;
        const float VolumeHeight = 60f;
        const float VolumeBottomOffset = 8f;
        const float VolumeForwardOffset = 7f;
        static int volumeState = -1;
        static float volumeWidth = VolumeWidth;
        static float volumeDepth = VolumeDepth;
        static float volumeHeight = VolumeHeight;
        static float volumeDensity = 1f;
        static bool volumeParsed;

        internal const int ModeFull = 0;
        internal const int ModeNoCollision = 1;
        internal const int ModeMinimal = 2;
        internal const int ModeNoDraw = 3;

        private sealed class CellRuntime
        {
            public ParticleSystem Particles;
            public ParticleSystemRenderer[] Renderers;
            public float BaseRate = -1f;
            public float BaseSplashRate = -1f;
            public int BaseMax;
            public int BaseSplashMax;
        }

        readonly ParticleSystem source;
        readonly ParticleSystemRenderer sourceRenderer;
        readonly bool originalEmission;
        readonly bool originalRenderer;
        readonly List<CellRuntime> cells = new List<CellRuntime>(CellCount);
        GameObject holder;
        static readonly List<RK3326WeatherParticlePartition> live =
            new List<RK3326WeatherParticlePartition>(4);
        static int qualityMode = -1;
        static bool abEnabled;
        static bool abConfigured;
        static int abStep;
        static float abNext;
        static int abLastLive;

        /// <summary>
        /// 0 = authored (High collision, full budget), 1 = nocol (no collision,
        /// full budget), 2 = minimal (no collision, 50% budget), 3 = nodraw
        /// (authored simulation, no rendering).
        /// </summary>
        internal static int QualityMode
        {
            get
            {
                if (qualityMode >= 0)
                    return qualityMode;
                qualityMode = ParseMode();
                return qualityMode;
            }
        }

        /// <summary>
        /// Camera-sized emitter volume. On by default: it keeps the on-screen
        /// snow density while simulating a fraction of the stock particle
        /// count. DFU_SNOW_VOLUME=0 restores the full-area field.
        /// </summary>
        internal static bool VolumeEnabled
        {
            get
            {
                if (volumeState < 0)
                {
                    volumeState = 2; // no environment override
                    ParseVolumeSettings();
                    try
                    {
                        string value = Environment.GetEnvironmentVariable("DFU_SNOW_VOLUME");
                        if (!string.IsNullOrEmpty(value))
                            volumeState = value.Trim() == "0" ? 0 : 1;
                    }
                    catch (Exception)
                    {
                    }
                }
                if (volumeState == 0)
                    return false;
                if (volumeState == 1)
                    return true;
                return PortableRuntimeV2RuntimeToggles.SnowCameraVolume;
            }
        }

        private static void ParseVolumeSettings()
        {
            if (volumeParsed)
                return;
            volumeParsed = true;
            try
            {
                // "28x60x28" - width x height x depth in world units.
                string size = Environment.GetEnvironmentVariable("DFU_SNOW_VOLUME_SIZE");
                if (!string.IsNullOrEmpty(size))
                {
                    string[] parts = size.Trim().Split('x');
                    float w, h, d;
                    if (parts.Length == 3 &&
                        float.TryParse(parts[0], System.Globalization.NumberStyles.Float,
                            System.Globalization.CultureInfo.InvariantCulture, out w) &&
                        float.TryParse(parts[1], System.Globalization.NumberStyles.Float,
                            System.Globalization.CultureInfo.InvariantCulture, out h) &&
                        float.TryParse(parts[2], System.Globalization.NumberStyles.Float,
                            System.Globalization.CultureInfo.InvariantCulture, out d) &&
                        w > 0f && h > 0f && d > 0f)
                    {
                        volumeWidth = w;
                        volumeHeight = h;
                        volumeDepth = d;
                    }
                }

                string density = Environment.GetEnvironmentVariable("DFU_SNOW_VOLUME_DENSITY");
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

        internal static string ModeName(int mode)
        {            switch (mode)
            {
                case ModeNoCollision: return "nocol";
                case ModeMinimal: return "minimal";
                case ModeNoDraw: return "nodraw";
                default: return "full";
            }
        }

        internal static string CurrentModeName { get { return ModeName(QualityMode); } }

        internal static int LiveSystemCount { get { return live.Count; } }

        internal static int LiveParticleCount
        {
            get
            {
                int total = 0;
                for (int i = 0; i < live.Count; i++)
                {
                    RK3326WeatherParticlePartition partition = live[i];
                    for (int c = 0; c < partition.cells.Count; c++)
                    {
                        CellRuntime cell = partition.cells[c];
                        if (cell != null && cell.Particles != null)
                            total += cell.Particles.particleCount;
                    }
                }
                return total;
            }
        }

        /// <summary>
        /// Diagnostic A/B: cycles full -> nocol -> nodraw every 45 s while snow
        /// is actually alive, and logs each switch. Pairing the windows answers
        /// whether the snow cost is collision or fill rate.
        /// </summary>
        internal static void AbTick(float now)
        {
            if (!abConfigured)
            {
                abConfigured = true;
                abEnabled = ReadFlag("DFU_SNOW_AB");
                if (abEnabled)
                {
                    qualityMode = ModeFull;
                    abNext = now + AbSeconds;
                    Debug.Log("[RK3326 SNOW] ab=1 cycle=full,nocol,nodraw,minimal period=" + AbSeconds.ToString("F0"));
                }
            }
            if (!abEnabled || now < abNext)
                return;

            // A fresh snow system starts from a known phase instead of
            // inheriting a timer that already expired while it was clear.
            if (live.Count > 0 && abLastLive == 0)
            {
                abLastLive = live.Count;
                abStep = 0;
                abNext = now + AbSeconds;
                ApplyAll(ModeFull);
                Debug.Log("[RK3326 SNOW] ab reset mode=full systems=" + live.Count);
                return;
            }
            abLastLive = live.Count;
            if (live.Count == 0)
                return;

            abNext = now + AbSeconds;
            abStep++;
            int next = (abStep % 4) switch
            {
                1 => ModeNoCollision,
                2 => ModeNoDraw,
                3 => ModeMinimal,
                _ => ModeFull,
            };
            ApplyAll(next);
            Debug.Log("[RK3326 SNOW] ab mode=" + ModeName(next) + " systems=" + live.Count);
        }

        private static void ApplyAll(int mode)
        {
            qualityMode = mode;
            for (int i = 0; i < live.Count; i++)
            {
                RK3326WeatherParticlePartition partition = live[i];
                for (int c = 0; c < partition.cells.Count; c++)
                    partition.ApplyToCell(partition.cells[c], mode);
            }
        }

        private static int ParseMode()
        {
            try
            {
                string value = Environment.GetEnvironmentVariable("DFU_SNOW_QUALITY");
                if (string.Equals(value, "reduced", StringComparison.OrdinalIgnoreCase))
                    return 1;
                if (string.Equals(value, "minimal", StringComparison.OrdinalIgnoreCase))
                    return ModeMinimal;
                if (string.Equals(value, "nocol", StringComparison.OrdinalIgnoreCase))
                    return ModeNoCollision;
                if (string.Equals(value, "nodraw", StringComparison.OrdinalIgnoreCase))
                    return ModeNoDraw;
            }
            catch (Exception)
            {
            }
            return ModeFull;
        }

        private static bool ReadFlag(string name)
        {
            try
            {
                string value = Environment.GetEnvironmentVariable(name);
                return !string.IsNullOrEmpty(value) && value.Trim() == "1";
            }
            catch (Exception)
            {
                return false;
            }
        }

        RK3326WeatherParticlePartition(ParticleSystem source, ParticleSystemRenderer renderer)
        {
            this.source = source;
            sourceRenderer = renderer;
            originalEmission = source.emission.enabled;
            originalRenderer = renderer.enabled;
        }

        internal static RK3326WeatherParticlePartition TryCreate(GameObject root)
        {
            if (root == null)
                return null;
            // Custom gameplay/physics/audio components must never be cloned.
            foreach (Component component in root.GetComponentsInChildren<Component>(true))
                if (component == null || !(component is Transform ||
                    component is ParticleSystem || component is ParticleSystemRenderer))
                    return null;

            ParticleSystem main = root.GetComponent<ParticleSystem>();
            ParticleSystemRenderer renderer = root.GetComponent<ParticleSystemRenderer>();
            ParticleSystem[] systems = root.GetComponentsInChildren<ParticleSystem>(true);
            if (main == null || renderer == null || systems.Length != 2 ||
                !renderer.enabled || !main.emission.enabled ||
                !main.main.loop || !main.main.playOnAwake ||
                main.main.simulationSpace != ParticleSystemSimulationSpace.World ||
                main.main.scalingMode != ParticleSystemScalingMode.Shape ||
                (root.transform.lossyScale - Vector3.one).sqrMagnitude > 0.000001f ||
                main.shape.shapeType != ParticleSystemShapeType.Box ||
                main.shape.scale.x <= 0f || main.shape.scale.z <= 0f ||
                main.shape.position.sqrMagnitude > 0.000001f ||
                main.shape.rotation.sqrMagnitude > 0.000001f ||
                main.shape.texture != null || main.shape.randomPositionAmount != 0f ||
                main.inheritVelocity.enabled || main.velocityOverLifetime.enabled ||
                main.main.ringBufferMode != ParticleSystemRingBufferMode.Disabled ||
                main.emission.rateOverTime.mode != ParticleSystemCurveMode.Constant ||
                main.emission.rateOverDistance.mode != ParticleSystemCurveMode.Constant ||
                main.emission.rateOverDistance.constantMax != 0f || main.emission.burstCount != 0 ||
                main.main.startLifetime.mode != ParticleSystemCurveMode.Constant ||
                main.main.maxParticles < main.emission.rateOverTime.constantMax * main.main.startLifetime.constantMax ||
                !main.collision.enabled || main.collision.type != ParticleSystemCollisionType.World ||
                main.collision.sendCollisionMessages || main.collision.colliderForce != 0f ||
                main.subEmitters.subEmittersCount != 1)
                return null;

            ParticleSystem splash = main.subEmitters.GetSubEmitterSystem(0);
            if (splash == null || splash.transform.parent != root.transform ||
                splash.main.simulationSpace != ParticleSystemSimulationSpace.World ||
                splash.collision.enabled || splash.subEmitters.subEmittersCount != 0 ||
                main.subEmitters.GetSubEmitterType(0) != ParticleSystemSubEmitterType.Collision)
                return null;

            foreach (ParticleSystem system in systems)
                if (system.main.maxParticles < CellCount)
                    return null;

            var partition = new RK3326WeatherParticlePartition(main, renderer);
            if (!partition.Build(root))
                return null;
            return partition;
        }

        /// <summary>
        /// Creates, or recreates after a live setting change, the owned cells.
        /// </summary>
        internal bool Build(GameObject root)
        {
            ParticleSystem main = source;
            ParticleSystemRenderer renderer = sourceRenderer;
            GameObject template = null;
            GameObject templateHost = null;
            try
            {
                // Build under an inactive host so no temporary clone can emit.
                // The owned cells stay under an inactive holder until the stock
                // emitter has stopped and relinquished rendering.
                templateHost = new GameObject(root.name + " RK3326 Cell Template Host");
                templateHost.SetActive(false);
                templateHost.hideFlags = HideFlags.DontSave;
                template = UnityEngine.Object.Instantiate(root, templateHost.transform, false);
                template.name = root.name + " RK3326 Cell Template";
                template.SetActive(false);
                template.hideFlags = HideFlags.DontSave;
                template.GetComponent<ParticleSystem>().Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

                holder = new GameObject(root.name + " RK3326 Collision Cells");
                holder.SetActive(false);
                holder.hideFlags = HideFlags.DontSave;
                holder.transform.SetParent(root.transform, false);
                Vector3 area = main.shape.scale;

                // Shrink the emitter to a camera-sized volume. Density is kept
                // by scaling the emission rate with the volume, so the field
                // looks the same while a fraction of the particles is
                // simulated. The column is deliberately tall: snow has to be
                // present overhead when the player looks up.
                float sourceArea = Mathf.Max(0.01f, area.x * area.z);
                float sourceHeight = area.y;
                float densityFactor = 1f;
                if (VolumeEnabled)
                {
                    ParseVolumeSettings();
                    float width = Mathf.Min(area.x, volumeWidth);
                    float depth = Mathf.Min(area.z, volumeDepth);
                    float height = Mathf.Max(area.y, volumeHeight);
                    // Snow falls vertically, so the on-screen density follows the
                    // footprint, not the column height: the column only decides
                    // how far overhead the flakes start.
                    densityFactor = (width * depth) / sourceArea * volumeDensity;
                    if (densityFactor > 1f)
                        densityFactor = 1f;
                    area = new Vector3(width, height, depth);
                }

                int mode = QualityMode;

                for (int z = 0; z < Grid; z++)
                for (int x = 0; x < Grid; x++)
                {
                    int index = z * Grid + x;
                    GameObject cell = UnityEngine.Object.Instantiate(template, holder.transform, false);
                    cell.name = root.name + "_Cell_" + index;
                    cell.hideFlags = HideFlags.DontSave;
                    cell.transform.localPosition = new Vector3(
                        (x + 0.5f) * area.x / Grid - area.x * 0.5f, 0f,
                        (z + 0.5f) * area.z / Grid - area.z * 0.5f);
                    cell.transform.localRotation = Quaternion.identity;
                    cell.transform.localScale = Vector3.one;
                    ParticleSystem particles = cell.GetComponent<ParticleSystem>();
                    var shape = particles.shape;
                    shape.scale = new Vector3(area.x / Grid, area.y, area.z / Grid);
                    var emission = particles.emission;
                    emission.rateOverTimeMultiplier =
                        main.emission.rateOverTimeMultiplier / CellCount * densityFactor;

                    CellRuntime runtime = new CellRuntime
                    {
                        Particles = particles,
                        Renderers = cell.GetComponentsInChildren<ParticleSystemRenderer>(true),
                        BaseRate = emission.rateOverTimeMultiplier,
                    };
                    foreach (ParticleSystem child in cell.GetComponentsInChildren<ParticleSystem>(true))
                    {
                        var module = child.main;
                        int budget = densityFactor < 1f
                            ? Mathf.Max(CellCount, (int)(module.maxParticles * densityFactor))
                            : module.maxParticles;
                        module.maxParticles = budget / CellCount + (index < budget % CellCount ? 1 : 0);
                        // The full stock field normally remains visible. Keep
                        // every cell live to avoid offscreen catch-up or stale
                        // weather when the player turns, walks or wind changes.
                        module.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
                        if (!child.useAutoRandomSeed)
                            child.randomSeed = child.randomSeed + (uint)(index * 2654435761u);
                        if (child == particles)
                        {
                            runtime.BaseMax = module.maxParticles;
                            runtime.BaseRate = particles.emission.rateOverTimeMultiplier;
                        }
                        else
                        {
                            runtime.BaseSplashMax = module.maxParticles;
                            runtime.BaseSplashRate = child.emission.rateOverTimeMultiplier;
                        }
                    }

                    cells.Add(runtime);
                    ApplyToCell(runtime, mode);
                    cell.SetActive(true);
                }

                main.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var sourceEmission = main.emission;
                sourceEmission.enabled = false;
                renderer.enabled = false;
                if (VolumeEnabled)
                {
                    RK3326WeatherVolumeFollower follower =
                        holder.AddComponent<RK3326WeatherVolumeFollower>();
                    follower.Configure(VolumeForwardOffset, area.y, VolumeBottomOffset);
                }
                holder.SetActive(true);
                if (!live.Contains(this))
                    live.Add(this);
                Debug.Log("[RK3326 SNOW] mode=" + ModeName(mode) +
                    " cells=" + CellCount + " systems=" + live.Count +
                    " volume=" + (VolumeEnabled ? "1" : "0") +
                    " size=" + area.x.ToString("F0") + "x" + area.y.ToString("F0") + "x" + area.z.ToString("F0") +
                    " srcH=" + sourceHeight.ToString("F0") +
                    " density=" + densityFactor.ToString("F3"));
                return true;
            }
            catch (Exception exception)
            {
                Teardown();
                Debug.LogWarning("RK3326 weather partition kept legacy " + root.name + ": " + exception.Message);
                return false;
            }
            finally
            {
                DestroyOwnedObject(templateHost != null ? templateHost : template);
            }
        }

        private void ApplyToCell(CellRuntime cell, int mode)
        {
            if (cell == null || cell.Particles == null)
                return;

            var collision = cell.Particles.collision;
            if (mode == ModeNoCollision || mode == ModeMinimal)
            {
                collision.enabled = false;
            }
            else
            {
                collision.enabled = true;
                collision.quality = ParticleSystemCollisionQuality.High;
            }

            float budget = mode == ModeMinimal ? 0.5f : 1f;
            var emission = cell.Particles.emission;
            emission.rateOverTimeMultiplier = cell.BaseRate * budget;
            var main = cell.Particles.main;
            main.maxParticles = Mathf.Max(1, (int)(cell.BaseMax * budget));

            foreach (ParticleSystem child in cell.Particles.GetComponentsInChildren<ParticleSystem>(true))
            {
                if (child == cell.Particles)
                    continue;
                var childEmission = child.emission;
                childEmission.rateOverTimeMultiplier = cell.BaseSplashRate * budget;
                var childMain = child.main;
                childMain.maxParticles = Mathf.Max(1, (int)(cell.BaseSplashMax * budget));
            }

            bool draw = mode != ModeNoDraw;
            for (int i = 0; i < cell.Renderers.Length; i++)
                if (cell.Renderers[i] != null)
                    cell.Renderers[i].enabled = draw;
        }

        public void Dispose()
        {
            live.Remove(this);
            Teardown();
        }

        /// <summary>
        /// Restores the stock emitter and destroys the owned cells without
        /// removing this instance from the live list, so a setting change can
        /// rebuild in place.
        /// </summary>
        private void Teardown()
        {
            cells.Clear();
            if (holder != null)
            {
                holder.SetActive(false);
                DestroyOwnedObject(holder);
                holder = null;
            }
            if (source != null)
            {
                var emission = source.emission;
                emission.enabled = originalEmission;
            }
            if (sourceRenderer != null)
                sourceRenderer.enabled = originalRenderer;
            if (source != null && source.gameObject.activeInHierarchy && originalEmission)
                source.Play(true);
        }

        /// <summary>
        /// Rebuilds every live partition, used when the player flips the snow
        /// volume setting while the weather is already active.
        /// </summary>
        internal static void RebuildLive()
        {
            List<RK3326WeatherParticlePartition> snapshot =
                new List<RK3326WeatherParticlePartition>(live);
            for (int i = 0; i < snapshot.Count; i++)
            {
                RK3326WeatherParticlePartition partition = snapshot[i];
                if (partition == null || partition.source == null)
                    continue;
                GameObject root = partition.source.gameObject;
                partition.Teardown();
                partition.Build(root);
            }
        }

        private static void DestroyOwnedObject(GameObject ownedObject)
        {
            if (ownedObject == null)
                return;

            if (Application.isPlaying)
                UnityEngine.Object.Destroy(ownedObject);
            else
                UnityEngine.Object.DestroyImmediate(ownedObject);
        }
    }
}
