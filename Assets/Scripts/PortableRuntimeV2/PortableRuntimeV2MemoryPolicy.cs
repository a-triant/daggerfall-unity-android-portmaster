using System;
using DaggerfallConnect;
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    /// <summary>
    /// Dormant, environment-gated storage policy for the large Arena2 archives.
    ///
    /// DFU_DISK_ARENA2 is a comma-separated list of archive tokens:
    ///   blocks, maps, woods, arch3d, snd
    /// Any other value or a missing variable leaves the stock FileUsage.UseMemory
    /// behavior. The option exists only to measure the managed-heap versus
    /// file-cache trade-off on the target device; it performs no writes and never
    /// changes file content.
    /// </summary>
    public static class PortableRuntimeV2MemoryPolicy
    {
        public const string EnvironmentVariable = "DFU_DISK_ARENA2";

        static bool initialized;
        static bool blocks;
        static bool maps;
        static bool woods;
        static bool arch3d;
        static bool snd;
        static string configured = string.Empty;

        public static FileUsage BlocksUsage { get { EnsureInitialized(); return Usage(blocks); } }
        public static FileUsage MapsUsage { get { EnsureInitialized(); return Usage(maps); } }
        public static FileUsage WoodsUsage { get { EnsureInitialized(); return Usage(woods); } }
        public static FileUsage Arch3dUsage { get { EnsureInitialized(); return Usage(arch3d); } }
        public static FileUsage SndUsage { get { EnsureInitialized(); return Usage(snd); } }

        static FileUsage Usage(bool disk)
        {
            return disk ? FileUsage.UseDisk : FileUsage.UseMemory;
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

            configured = value.Trim();
            string[] tokens = configured.Split(',');
            for (int i = 0; i < tokens.Length; i++)
            {
                switch (tokens[i].Trim().ToLowerInvariant())
                {
                    case "blocks":
                        blocks = true;
                        break;
                    case "maps":
                        maps = true;
                        break;
                    case "woods":
                        woods = true;
                        break;
                    case "arch3d":
                        arch3d = true;
                        break;
                    case "snd":
                        snd = true;
                        break;
                }
            }

            Debug.Log("[DFU_MEMORY_POLICY] disk=" + configured);
        }
    }
}
