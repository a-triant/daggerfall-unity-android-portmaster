using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    /// <summary>
    /// Registry of everything that belongs to the location currently loaded.
    ///
    /// The port used to release each cache by hand at each transition, which is
    /// why a new cache (the ASTC texture path, for example) could leak for
    /// weeks without anyone noticing. Every module that keeps world-scoped
    /// objects now registers a release action here, and every covered
    /// transition calls ReleaseAll() once. A module that forgets to register
    /// shows up in the survivor log instead of hiding.
    ///
    /// Release actions must be safe to call at any transition: they run while
    /// the screen is covered (LOADING card or black dungeon-exit frame), after
    /// the old location has been destroyed and before the new one is built.
    /// </summary>
    public static class PortableRuntimeV2WorldScope
    {
        public const string LogPrefix = "[PRV2 WORLD] ";

        /// <summary>
        /// Age threshold used when the mesh cache is released. A transition
        /// passes a short value (10 s) because everything the retired location
        /// built is older than that; the default is for opportunistic pruning.
        /// </summary>
        public static float MeshPruneSeconds = MeshReader.DefaultPruneThresholdSeconds;

        private sealed class Entry
        {
            public string Name;
            public Func<int> Release;
        }

        private static readonly List<Entry> entries = new List<Entry>(16);
        private static readonly List<string> reported = new List<string>(32);
        private static bool installed;

        /// <summary>
        /// Registers a world-scoped release action. Registering the same name
        /// twice replaces the previous action, so modules can re-register after
        /// a domain reload without duplicating work.
        /// </summary>
        public static void Register(string name, Func<int> release)
        {
            if (string.IsNullOrEmpty(name) || release == null)
                return;

            for (int i = 0; i < entries.Count; i++)
            {
                if (string.Equals(entries[i].Name, name, StringComparison.Ordinal))
                {
                    entries[i].Release = release;
                    return;
                }
            }

            entries.Add(new Entry { Name = name, Release = release });
        }

        /// <summary>
        /// Installs the port's own registrations once per process. Modules that
        /// are created later (atlas targets, texture packs) register themselves
        /// when they first allocate.
        /// </summary>
        public static void InstallDefaults()
        {
            if (installed)
                return;
            installed = true;

            Register("material-cache", ReleaseMaterialCache);
            Register("mesh-cache", ReleaseMeshCache);
            Register("far-material-facts", ReleaseFarMaterialFacts);
            Register("atlas-textures", ReleaseAtlasTextures);
            Register("astc-blobs", ReleaseAstcBlobs);
            Register("rdb-array-pages", ReleaseRdbArrayPages);
        }

        /// <summary>
        /// Releases every registered world-scoped resource and reports, per
        /// module, how many objects it released. Returns the total.
        /// </summary>
        public static int ReleaseAll(string reason)
        {
            InstallDefaults();

            int total = 0;
            reported.Clear();
            for (int i = 0; i < entries.Count; i++)
            {
                int released;
                try
                {
                    released = entries[i].Release();
                }
                catch (Exception)
                {
                    released = -1;
                }
                total += released > 0 ? released : 0;
                reported.Add(entries[i].Name + "=" + released.ToString(CultureInfo.InvariantCulture));
            }

            Debug.Log(LogPrefix + "release reason=" + (reason ?? "?") +
                " total=" + total.ToString(CultureInfo.InvariantCulture) +
                " parts=" + string.Join(",", reported.ToArray()));
            return total;
        }

        /// <summary>
        /// Save-load release runs after the world is already built and drawn, so a
        /// full ClearCache() would orphan the live material set: renderers keep
        /// their instances while every later GetMaterial() for the same key builds
        /// a fresh duplicate (the dungeon material count tripled across loads).
        /// Prune only entries that have not been used for a while; live keys stay
        /// in the dictionary and the same instance keeps being returned.
        /// </summary>
        private const float MaterialPruneMinutes = 3.0f;

        private static int ReleaseMaterialCache()
        {
            DaggerfallUnity unity = DaggerfallUnity.Instance;
            if (unity == null || unity.MaterialReader == null)
                return -1;
            int before = unity.MaterialReader.CachedMaterialCount;
            /* MaterialReader timestamps are Time.realtimeSinceStartup seconds
             * and the threshold is seconds too (DaggerfallUnity.PruneCache
             * passes minutes * 60). Dividing the clock made the cutoff grow
             * with uptime, so load-time materials were never pruned. */
            unity.MaterialReader.PruneCache(Time.realtimeSinceStartup,
                MaterialPruneMinutes * 60f);
            int after = unity.MaterialReader.CachedMaterialCount;
            return before - after;
        }

        private static int ReleaseMeshCache()
        {
            DaggerfallUnity unity = DaggerfallUnity.Instance;
            if (unity == null || unity.MeshReader == null)
                return -1;
            return unity.MeshReader.PruneInactive(MeshPruneSeconds);
        }

        private static int ReleaseFarMaterialFacts()
        {
            PortableRuntimeV2StockCombinedModelsTierTarget.DropCachedMaterialFacts();
            return 1;
        }

        private static int ReleaseAtlasTextures()
        {
            return PortableRuntimeV2AtlasCache.DropCachedAtlases();
        }

        private static int ReleaseRdbArrayPages()
        {
            return PortableRuntimeV2RdbArrayPageResourceCache.ReleaseZeroOwnerPages();
        }

        private static int ReleaseAstcBlobs()
        {
            return PortableRuntimeV2AstcProbe.DropCachedBlobs();
        }

        private static readonly string[] ProtectedShaderPrefixes =
        {
            "GUI/", "Text", "Hidden/", "Sprites/", "UI/",
            "Daggerfall/SDFFont", "Daggerfall/PixelFont", "Daggerfall/PaperDoll",
            "Daggerfall/UIBlit", "Daggerfall/UIBlend", "Daggerfall/Default",
        };

        /// <summary>
        /// Destroys world materials that nothing draws any more.
        ///
        /// At a covered transition the retired location is already destroyed, so
        /// any material that no Renderer and no CanvasRenderer references
        /// belongs to the world that was just left. Only materials on the port's
        /// runtime world shaders are touched (assets from bundles must never be
        /// destroyed), and the UI/font shaders are protected. The textures those
        /// materials held become unreferenced and the following
        /// UnloadUnusedAssets frees them.
        /// </summary>
        private static int ReleaseOrphanMaterials()
        {
            Material[] all = Resources.FindObjectsOfTypeAll<Material>();
            if (all == null || all.Length == 0)
                return 0;

            var live = new HashSet<int>();
            Renderer[] renderers = Resources.FindObjectsOfTypeAll<Renderer>();
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer renderer = renderers[i];
                if (renderer == null)
                    continue;
                Material[] shared = renderer.sharedMaterials;
                for (int m = 0; m < shared.Length; m++)
                    if (shared[m] != null)
                        live.Add(shared[m].GetInstanceID());
            }

            CanvasRenderer[] canvases = Resources.FindObjectsOfTypeAll<CanvasRenderer>();
            for (int i = 0; i < canvases.Length; i++)
            {
                CanvasRenderer canvas = canvases[i];
                if (canvas == null)
                    continue;
                int count = canvas.materialCount;
                for (int m = 0; m < count; m++)
                {
                    Material material = canvas.GetMaterial(m);
                    if (material != null)
                        live.Add(material.GetInstanceID());
                }
            }

            int destroyed = 0;
            for (int i = 0; i < all.Length; i++)
            {
                Material material = all[i];
                if (material == null || live.Contains(material.GetInstanceID()))
                    continue;
                Shader shader = material.shader;
                if (shader == null)
                    continue;
                string shaderName = shader.name;
                if (!IsWorldShader(shaderName))
                    continue;

                UnityEngine.Object.Destroy(material);
                destroyed++;
            }

            return destroyed;
        }

        private static bool IsWorldShader(string shaderName)
        {
            if (string.IsNullOrEmpty(shaderName))
                return false;
            for (int i = 0; i < ProtectedShaderPrefixes.Length; i++)
                if (shaderName.StartsWith(ProtectedShaderPrefixes[i], StringComparison.Ordinal))
                    return false;
            if (shaderName.StartsWith("Portable Runtime V2/", StringComparison.Ordinal))
                return true;
            return string.Equals(shaderName, "Daggerfall/Billboard", StringComparison.Ordinal);
        }
    }
}
