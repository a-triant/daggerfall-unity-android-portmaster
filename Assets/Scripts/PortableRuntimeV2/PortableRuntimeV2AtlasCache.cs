using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    /// <summary>
    /// Bounded, archive-keyed reuse of a finished runtime atlas.
    ///
    /// MaterialReader keys one atlas material per archive, but that entry is
    /// pruned by the memory governor and released by the world scope.  Every
    /// rebuild re-reads the whole TEXTURE.xxx archive, packs it and runs ETC2
    /// compression again (10-45 ms per atlas on the RK3326), and mobile-person
    /// sprites ask for the same archive from several NPC material keys.  The
    /// finished result is deterministic for the exact option set below, so it
    /// is cached until the world scope or the memory governor releases it.
    ///
    /// The cache holds Texture2D references only; dropping it releases those
    /// references and leaves destruction to the owner's UnloadUnusedAssets, so
    /// a texture that a live material still uses is never destroyed here.
    /// </summary>
    public static class PortableRuntimeV2AtlasCache
    {
        public const string LogPrefix = "[PRV2 ATLASCACHE] ";

        private const int MaximumEntries = 4;
        private const int MaximumHitLogs = 8;

        public struct Key : IEquatable<Key>
        {
            public int Archive;
            public int AlphaFormat;
            public int BorderSize;
            public int AlphaIndex;
            public int Padding;
            public int MaxSize;
            public int ShrinkUVs;
            public int MipMaps;
            public int RetroMode;
            public int ColorSpace;
            public int NormalStrengthBits;
            public int EmissionIndex;
            public int Flags;

            public bool Equals(Key other)
            {
                return Archive == other.Archive &&
                    AlphaFormat == other.AlphaFormat &&
                    BorderSize == other.BorderSize &&
                    AlphaIndex == other.AlphaIndex &&
                    Padding == other.Padding &&
                    MaxSize == other.MaxSize &&
                    ShrinkUVs == other.ShrinkUVs &&
                    MipMaps == other.MipMaps &&
                    RetroMode == other.RetroMode &&
                    ColorSpace == other.ColorSpace &&
                    NormalStrengthBits == other.NormalStrengthBits &&
                    EmissionIndex == other.EmissionIndex &&
                    Flags == other.Flags;
            }

            public override bool Equals(object obj)
            {
                return obj is Key && Equals((Key)obj);
            }

            public override int GetHashCode()
            {
                unchecked
                {
                    int hash = Archive;
                    hash = (hash * 397) ^ AlphaFormat;
                    hash = (hash * 397) ^ BorderSize;
                    hash = (hash * 397) ^ AlphaIndex;
                    hash = (hash * 397) ^ Padding;
                    hash = (hash * 397) ^ MaxSize;
                    hash = (hash * 397) ^ ShrinkUVs;
                    hash = (hash * 397) ^ MipMaps;
                    hash = (hash * 397) ^ RetroMode;
                    hash = (hash * 397) ^ ColorSpace;
                    hash = (hash * 397) ^ NormalStrengthBits;
                    hash = (hash * 397) ^ EmissionIndex;
                    hash = (hash * 397) ^ Flags;
                    return hash;
                }
            }
        }

        private sealed class Entry
        {
            public Key Key;
            public GetTextureResults Results;
            public long Sequence;
        }

        private static readonly Dictionary<Key, Entry> entries =
            new Dictionary<Key, Entry>(MaximumEntries);
        private static readonly List<Entry> order = new List<Entry>(MaximumEntries);
        private static long sequence;
        private static int hitCount;
        private static int missCount;
        private static int evictCount;
        private static int hitLogCount;

        public static int CachedCount { get { return entries.Count; } }
        public static int HitCount { get { return hitCount; } }
        public static int MissCount { get { return missCount; } }
        public static int EvictCount { get { return evictCount; } }

        /// <summary>
        /// Builds the exact option key for one atlas request.  Only fields that
        /// change the finished pixels or surface belong here; record/frame do
        /// not, because an atlas always contains the whole archive.
        /// </summary>
        public static Key CreateKey(GetTextureSettings settings,
            SupportedAlphaTextureFormats alphaFormat, bool mipMaps)
        {
            int flags = 0;
            if (settings.dilate) flags |= 1;
            if (settings.copyToOppositeBorder) flags |= 2;
            if (settings.sharpen) flags |= 4;
            if (settings.createNormalMap) flags |= 8;
            if (settings.createEmissionMap) flags |= 16;
            if (settings.autoEmission) flags |= 32;
            if (settings.autoEmissionForWindows) flags |= 64;
            if (settings.stayReadable) flags |= 128;
            if (mipMaps) flags |= 256;
            if (PortableRuntimeV2AtlasFormatPolicy.CompressAtlases) flags |= 512;

            int retroMode = DaggerfallUnity.Settings != null                ? DaggerfallUnity.Settings.RetroRenderingMode : 0;
            bool useRetroMips = DaggerfallUnity.Settings != null &&
                DaggerfallUnity.Settings.UseMipMapsInRetroMode;

            return new Key
            {
                Archive = settings.archive,
                AlphaFormat = (int)alphaFormat,
                BorderSize = settings.borderSize,
                AlphaIndex = settings.alphaIndex,
                Padding = settings.atlasPadding,
                MaxSize = settings.atlasMaxSize,
                ShrinkUVs = settings.atlasShrinkUVs,
                MipMaps = mipMaps ? 1 : 0,
                RetroMode = retroMode > 0 ? (useRetroMips ? 2 : 1) : 0,
                ColorSpace = (int)QualitySettings.activeColorSpace,
                NormalStrengthBits = BitConverter.ToInt32(
                    BitConverter.GetBytes(settings.normalStrength), 0),
                EmissionIndex = settings.emissionIndex,
                Flags = flags,
            };
        }

        /// <summary>
        /// Returns the finished atlas for an exact key.  Callers treat the
        /// result as read-only; MaterialReader only reads the rect and size
        /// lists and assigns the surfaces to a new material.
        /// </summary>
        public static bool TryGet(Key key, out GetTextureResults results)
        {
            Entry entry;
            if (!entries.TryGetValue(key, out entry))
            {
                missCount++;
                results = default(GetTextureResults);
                return false;
            }

            entry.Sequence = ++sequence;
            hitCount++;
            if (hitLogCount < MaximumHitLogs)
            {
                hitLogCount++;
                Debug.Log(LogPrefix + "hit archive=" +
                    key.Archive.ToString(CultureInfo.InvariantCulture) +
                    " entries=" + entries.Count.ToString(CultureInfo.InvariantCulture));
            }
            results = entry.Results;
            return true;
        }

        public static void Store(Key key, GetTextureResults results)
        {
            if (results.albedoMap == null)
                return;

            // Never retain the source archive bytes through the cached result;
            // the atlas surface is the only long-lived copy this cache owns.
            results.textureFile = null;

            Entry entry;
            if (entries.TryGetValue(key, out entry))
            {
                entry.Results = results;
                entry.Sequence = ++sequence;
                return;
            }

            if (entries.Count >= MaximumEntries)
            {
                int oldest = 0;
                for (int i = 1; i < order.Count; i++)
                    if (order[i].Sequence < order[oldest].Sequence)
                        oldest = i;
                evictCount++;
                entries.Remove(order[oldest].Key);
                order.RemoveAt(oldest);
            }

            entry = new Entry
            {
                Key = key,
                Results = results,
                Sequence = ++sequence,
            };
            entries[key] = entry;
            order.Add(entry);
        }

        /// <summary>
        /// Releases the cached references.  Registered in the world scope and
        /// used by the memory governor under pressure; the surfaces themselves
        /// stay alive while any live material still references them.
        /// </summary>
        internal static int DropCachedAtlases()
        {
            int count = entries.Count;
            int hits = hitCount;
            int misses = missCount;
            int evictions = evictCount;
            if (count > 0 || hits > 0)
            {
                Debug.Log(LogPrefix + "drop entries=" +
                    count.ToString(CultureInfo.InvariantCulture) +
                    " hits=" + hits.ToString(CultureInfo.InvariantCulture) +
                    " misses=" + misses.ToString(CultureInfo.InvariantCulture) +
                    " evictions=" + evictions.ToString(CultureInfo.InvariantCulture));
            }
            entries.Clear();
            order.Clear();
            hitCount = 0;
            missCount = 0;
            evictCount = 0;
            hitLogCount = 0;
            return count;
        }
    }
}
