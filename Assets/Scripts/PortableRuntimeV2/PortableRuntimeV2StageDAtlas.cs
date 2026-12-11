using System;
using System.Collections.Generic;
using System.IO;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop.Utility;
using DaggerfallWorkshop.Utility.AssetInjection;
using UnityEngine;
using UnityEngine.Rendering;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    /// <summary>
    /// Bounded settings for the Stage D ordinary-opaque proof atlas. This is
    /// intentionally a proof/backend contract, not the final cooked format.
    /// </summary>
    [Serializable]
    public sealed class PortableRuntimeV2StageDAtlasSettings
    {
        public int MaxAtlasDimension = 1024;
        public int Gutter = 4;
        public FilterMode FilterMode = FilterMode.Point;
        public bool IsSrgb = true;

        public bool IsValid(out string error)
        {
            error = null;
            if (MaxAtlasDimension <= 0 || MaxAtlasDimension > 2048 ||
                (MaxAtlasDimension & (MaxAtlasDimension - 1)) != 0)
            {
                error = "Stage D atlas dimension must be a power of two from 1 through 2048.";
                return false;
            }
            if (Gutter < 1 || Gutter > MaxAtlasDimension / 4)
            {
                error = "Stage D atlas gutter is outside the bounded proof range.";
                return false;
            }
            if (FilterMode != UnityEngine.FilterMode.Point &&
                FilterMode != UnityEngine.FilterMode.Bilinear &&
                FilterMode != UnityEngine.FilterMode.Trilinear)
            {
                error = "Stage D atlas filter mode is invalid.";
                return false;
            }
            return true;
        }
    }

    [Serializable]
    public struct PortableRuntimeV2StageDSourceIdentity : IEquatable<PortableRuntimeV2StageDSourceIdentity>
    {
        public int TextureArchive;
        public int TextureRecord;
        public int Frame;
        public ulong EffectiveVariantHash;

        public bool IsValid
        {
            get
            {
                return TextureArchive >= 0 && TextureRecord >= 0 && Frame >= 0 &&
                    EffectiveVariantHash != 0;
            }
        }

        public bool Equals(PortableRuntimeV2StageDSourceIdentity other)
        {
            return TextureArchive == other.TextureArchive &&
                TextureRecord == other.TextureRecord &&
                Frame == other.Frame &&
                EffectiveVariantHash == other.EffectiveVariantHash;
        }

        public override bool Equals(object obj)
        {
            return obj is PortableRuntimeV2StageDSourceIdentity &&
                Equals((PortableRuntimeV2StageDSourceIdentity)obj);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = TextureArchive;
                hash = (hash * 397) ^ TextureRecord;
                hash = (hash * 397) ^ Frame;
                hash = (hash * 397) ^ EffectiveVariantHash.GetHashCode();
                return hash;
            }
        }

        public static bool operator ==(
            PortableRuntimeV2StageDSourceIdentity left,
            PortableRuntimeV2StageDSourceIdentity right)
        {
            return left.Equals(right);
        }

        public static bool operator !=(
            PortableRuntimeV2StageDSourceIdentity left,
            PortableRuntimeV2StageDSourceIdentity right)
        {
            return !left.Equals(right);
        }
    }

    /// <summary>
    /// CPU-readable effective source image used by the proof packer. It is
    /// deliberately pixel/content based so archive identity alone cannot hide
    /// climate, palette, replacement, or decode differences.
    /// </summary>
    public sealed class PortableRuntimeV2StageDSourcePixels
    {
        public PortableRuntimeV2StageDSourceIdentity Identity;
        public int Width;
        public int Height;
        public Color32[] Pixels;
        public Color32[][] SourceMipPixels;
        public FilterMode SourceFilterMode;
        public TextureWrapMode SourceWrapMode;
        public TextureWrapMode SourceWrapModeU;
        public TextureWrapMode SourceWrapModeV;
        public int SourceMipCount;
        public bool IsSrgb;
        public string VariantDescription;

        public ulong ContentHash
        {
            get { return PortableRuntimeV2StageDHash.HashPixels(Width, Height, Pixels); }
        }

        public bool IsValid
        {
            get
            {
                if (!Identity.IsValid || Width <= 0 || Height <= 0 || Pixels == null ||
                    Pixels.Length != Width * Height || SourceMipCount <= 0)
                    return false;

                if (SourceMipPixels != null)
                {
                    if (SourceMipPixels.Length != SourceMipCount ||
                        SourceMipPixels.Length == 0 || SourceMipPixels[0] != Pixels)
                        return false;

                    for (int mip = 0; mip < SourceMipPixels.Length; mip++)
                    {
                        int mipWidth = Math.Max(1, Width >> mip);
                        int mipHeight = Math.Max(1, Height >> mip);
                        if (SourceMipPixels[mip] == null ||
                            SourceMipPixels[mip].Length != mipWidth * mipHeight)
                            return false;
                    }
                }

                return true;
            }
        }
    }

    [Serializable]
    public sealed class PortableRuntimeV2StageDAtlasEntry
    {
        public PortableRuntimeV2StageDSourceIdentity Source;
        public int SourceWidth;
        public int SourceHeight;
        public int PageIndex;
        public int ContentX;
        public int ContentY;
        public int ContentWidth;
        public int ContentHeight;
        public int PaddedX;
        public int PaddedY;
        public int PaddedWidth;
        public int PaddedHeight;
        public Rect NormalizedSamplingRect;
        public int Gutter;
        public TextureWrapMode SourceWrapMode;
        public ulong SourceContentHash;

        public bool IsValid(int atlasWidth, int atlasHeight)
        {
            return Source.IsValid && SourceWidth > 0 && SourceHeight > 0 &&
                ContentWidth == SourceWidth && ContentHeight == SourceHeight &&
                ContentX >= 0 && ContentY >= 0 &&
                PaddedX >= 0 && PaddedY >= 0 && PaddedWidth >= ContentWidth &&
                PaddedHeight >= ContentHeight &&
                PaddedX + PaddedWidth <= atlasWidth &&
                PaddedY + PaddedHeight <= atlasHeight &&
                ContentX >= PaddedX && ContentY >= PaddedY &&
                ContentX + ContentWidth <= PaddedX + PaddedWidth &&
                ContentY + ContentHeight <= PaddedY + PaddedHeight &&
                NormalizedSamplingRect.xMin >= 0f &&
                NormalizedSamplingRect.yMin >= 0f &&
                NormalizedSamplingRect.xMax <= 1f &&
                NormalizedSamplingRect.yMax <= 1f &&
                NormalizedSamplingRect.width > 0f &&
                NormalizedSamplingRect.height > 0f &&
                (SourceWrapMode == TextureWrapMode.Clamp || SourceWrapMode == TextureWrapMode.Repeat) &&
                Gutter >= 1 && SourceContentHash != 0;
        }
    }

    [Serializable]
    public sealed class PortableRuntimeV2StageDAtlasManifest
    {
        public const string OrdinaryOpaqueClass = "OrdinaryOpaque";

        public string AtlasIdentity;
        public ulong CanonicalAtlasHash;
        public int Width;
        public int Height;
        public int UsedWidth;
        public int UsedHeight;
        public int UsedArea;
        public int Gutter;
        public int MipCount;
        public int GutterSafeMipCount;
        public int SourceTextureCount;
        public bool IsSrgb;
        public FilterMode FilterMode;
        public TextureWrapMode WrapMode;
        public string MaterialClass;
        public PortableRuntimeV2StageDAtlasEntry[] Entries;

        public bool TryGetEntry(
            int archive,
            int record,
            int frame,
            out PortableRuntimeV2StageDAtlasEntry entry,
            out int entryIndex)
        {
            entry = null;
            entryIndex = -1;
            if (Entries == null)
                return false;
            for (int i = 0; i < Entries.Length; i++)
            {
                PortableRuntimeV2StageDAtlasEntry candidate = Entries[i];
                if (candidate.Source.TextureArchive == archive &&
                    candidate.Source.TextureRecord == record &&
                    candidate.Source.Frame == frame)
                {
                    entry = candidate;
                    entryIndex = i;
                    return true;
                }
            }
            return false;
        }
    }

    public sealed class PortableRuntimeV2StageDAtlasBuildData
    {
        public PortableRuntimeV2StageDAtlasManifest Manifest;
        public Color32[][] MipPixels;
        public int[] MipWidths;
        public int[] MipHeights;
        public List<PortableRuntimeV2StageDSourcePixels> Sources;

public Texture2D CreateTexture(string name)
        {
            if (Manifest == null || MipPixels == null ||
                MipWidths == null || MipHeights == null)
                throw new InvalidOperationException("Cannot create a texture from an incomplete Stage D atlas.");

            Texture2D texture = new Texture2D(
                Manifest.Width,
                Manifest.Height,
                TextureFormat.ARGB32,
                Manifest.MipCount,
                !Manifest.IsSrgb);
            texture.name = name;
            if (texture.mipmapCount != Manifest.MipCount)
            {
                UnityEngine.Object.DestroyImmediate(texture);
                throw new InvalidOperationException("Stage D atlas texture mip count differs from its manifest.");
            }
            for (int mip = 0; mip < MipPixels.Length; mip++)
                texture.SetPixels32(MipPixels[mip], mip);
            texture.Apply(false, false);
            texture.filterMode = Manifest.FilterMode;
            texture.wrapMode = Manifest.WrapMode;
            texture.anisoLevel = 0;
            return texture;
        }
    }

    public static class PortableRuntimeV2StageDHash
    {
        private const ulong OffsetBasis = 14695981039346656037UL;
        private const ulong Prime = 1099511628211UL;

        public static ulong HashPixels(int width, int height, Color32[] pixels)
        {
            if (width <= 0 || height <= 0 || pixels == null || pixels.Length != width * height)
                return 0;
            ulong hash = OffsetBasis;
            Add(ref hash, width);
            Add(ref hash, height);
            Add(ref hash, pixels.Length);
            for (int i = 0; i < pixels.Length; i++)
            {
                Add(ref hash, pixels[i].r);
                Add(ref hash, pixels[i].g);
                Add(ref hash, pixels[i].b);
                Add(ref hash, pixels[i].a);
            }
            return Finish(hash);
        }

        public static ulong ComputeAtlasHash(
            PortableRuntimeV2StageDAtlasManifest manifest)
        {
            if (manifest == null || manifest.Entries == null ||
                manifest.Entries.Length == 0)
                return 0;

            ulong hash = OffsetBasis;
            Add(ref hash, manifest.Width);
            Add(ref hash, manifest.Height);
            Add(ref hash, manifest.UsedWidth);
            Add(ref hash, manifest.UsedHeight);
            Add(ref hash, manifest.UsedArea);
            Add(ref hash, manifest.Gutter);
            Add(ref hash, manifest.MipCount);
            Add(ref hash, manifest.GutterSafeMipCount);
            Add(ref hash, manifest.SourceTextureCount);
            Add(ref hash, manifest.IsSrgb ? 1 : 0);
            Add(ref hash, (int)manifest.FilterMode);
            Add(ref hash, (int)manifest.WrapMode);
            Add(ref hash, manifest.MaterialClass);
            for (int i = 0; i < manifest.Entries.Length; i++)
            {
                PortableRuntimeV2StageDAtlasEntry entry = manifest.Entries[i];
                if (entry == null)
                    return 0;
                Add(ref hash, entry.Source.TextureArchive);
                Add(ref hash, entry.Source.TextureRecord);
                Add(ref hash, entry.Source.Frame);
                Add(ref hash, entry.Source.EffectiveVariantHash);
                Add(ref hash, entry.SourceWidth);
                Add(ref hash, entry.SourceHeight);
                Add(ref hash, entry.PageIndex);
                Add(ref hash, entry.ContentX);
                Add(ref hash, entry.ContentY);
                Add(ref hash, entry.ContentWidth);
                Add(ref hash, entry.ContentHeight);
                Add(ref hash, entry.PaddedX);
                Add(ref hash, entry.PaddedY);
                Add(ref hash, entry.PaddedWidth);
                Add(ref hash, entry.PaddedHeight);
                Add(ref hash, entry.Gutter);
                Add(ref hash, (int)entry.SourceWrapMode);
                Add(ref hash, entry.SourceContentHash);
            }
            return Finish(hash);
        }

        private static void Add(ref ulong hash, string value)
        {
            if (value == null)
            {
                Add(ref hash, -1);
                return;
            }
            Add(ref hash, value.Length);
            for (int i = 0; i < value.Length; i++)
                Add(ref hash, value[i]);
        }

        private static void Add(ref ulong hash, ulong value)
        {
            for (int i = 0; i < 8; i++)
            {
                hash ^= (byte)(value & 0xffUL);
                hash *= Prime;
                value >>= 8;
            }
        }

        private static void Add(ref ulong hash, int value)
        {
            Add(ref hash, unchecked((uint)value));
        }

        private static void Add(ref ulong hash, uint value)
        {
            for (int i = 0; i < 4; i++)
            {
                hash ^= (byte)(value & 0xffU);
                hash *= Prime;
                value >>= 8;
            }
        }

        private static ulong Finish(ulong hash)
        {
            return hash == 0 ? 1UL : hash;
        }
    }

    public static class PortableRuntimeV2StageDAtlasPacker
    {
        private sealed class Placement
        {
            public PortableRuntimeV2StageDSourcePixels Source;
            public int ContentX;
            public int ContentY;
            public int PaddedX;
            public int PaddedY;
            public int PaddedWidth;
            public int PaddedHeight;
        }

        public static bool TryBuild(
            IList<PortableRuntimeV2StageDSourcePixels> inputSources,
            PortableRuntimeV2StageDAtlasSettings settings,
            out PortableRuntimeV2StageDAtlasBuildData build,
            out string error)
        {
            build = null;
            error = null;
            if (settings == null || !settings.IsValid(out error))
                return false;
            if (inputSources == null || inputSources.Count == 0)
            {
                error = "Stage D atlas requires at least one source texture.";
                return false;
            }

            Dictionary<PortableRuntimeV2StageDSourceIdentity, PortableRuntimeV2StageDSourcePixels> unique =
                new Dictionary<PortableRuntimeV2StageDSourceIdentity, PortableRuntimeV2StageDSourcePixels>();
            for (int i = 0; i < inputSources.Count; i++)
            {
                PortableRuntimeV2StageDSourcePixels source = inputSources[i];
                if (source == null || !source.IsValid)
                {
                    error = "Stage D atlas contains an invalid source texture.";
                    return false;
                }
                if (source.SourceWrapMode != TextureWrapMode.Clamp &&
                    source.SourceWrapMode != TextureWrapMode.Repeat)
                {
                    error = "Stage D atlas source wrap mode is outside the proven Clamp/Repeat class.";
                    return false;
                }
                if (source.IsSrgb != settings.IsSrgb)
                {
                    error = "Stage D atlas sources do not agree on sRGB interpretation.";
                    return false;
                }

                PortableRuntimeV2StageDSourcePixels existing;
                if (unique.TryGetValue(source.Identity, out existing))
                {
                    if (existing.Width != source.Width || existing.Height != source.Height ||
                        existing.ContentHash != source.ContentHash)
                    {
                        error = "Duplicate Stage D source identity has conflicting effective content.";
                        return false;
                    }
                    continue;
                }
                unique.Add(source.Identity, source);
            }

            List<PortableRuntimeV2StageDSourcePixels> sources =
                new List<PortableRuntimeV2StageDSourcePixels>(unique.Values);
            sources.Sort(CompareSources);

            int firstDimension = 1;
            for (int i = 0; i < sources.Count; i++)
            {
                int required = Math.Max(sources[i].Width, sources[i].Height) + settings.Gutter * 2;
                firstDimension = Math.Max(firstDimension, NextPowerOfTwo(required));
            }

            List<Placement> placements = null;
            int atlasDimension = firstDimension;
            while (atlasDimension <= settings.MaxAtlasDimension)
            {
                if (TryPlace(sources, atlasDimension, settings.Gutter, out placements))
                    break;
                atlasDimension *= 2;
            }
            if (placements == null || atlasDimension > settings.MaxAtlasDimension)
            {
                error = "Stage D source textures do not fit within the bounded atlas dimension.";
                return false;
            }

            int usedWidth = settings.Gutter;
            int usedHeight = settings.Gutter;
            for (int i = 0; i < placements.Count; i++)
            {
                Placement placement = placements[i];
                usedWidth = Math.Max(usedWidth, placement.PaddedX + placement.PaddedWidth);
                usedHeight = Math.Max(usedHeight, placement.PaddedY + placement.PaddedHeight);
            }

            int pageMaximumMipCount = FloorLog2(atlasDimension) + 1;
            int gutterSafeMipCount = ComputeGutterSafeMipCount(placements, atlasDimension);
            int sourceMipCount = int.MaxValue;
            for (int i = 0; i < sources.Count; i++)
                sourceMipCount = Math.Min(sourceMipCount, sources[i].SourceMipCount);
            int mipCount = Math.Min(pageMaximumMipCount, Math.Min(gutterSafeMipCount, sourceMipCount));
            if (mipCount <= 0)
                return Fail("Stage D atlas has no safe source mip levels.", out error);
            PortableRuntimeV2StageDAtlasManifest manifest = new PortableRuntimeV2StageDAtlasManifest
            {
                Width = atlasDimension,
                Height = atlasDimension,
                UsedWidth = usedWidth,
                UsedHeight = usedHeight,
                UsedArea = checked(usedWidth * usedHeight),
                Gutter = settings.Gutter,
                MipCount = mipCount,
                GutterSafeMipCount = gutterSafeMipCount,
                SourceTextureCount = sources.Count,
                IsSrgb = settings.IsSrgb,
                FilterMode = settings.FilterMode,
                WrapMode = TextureWrapMode.Clamp,
                MaterialClass = PortableRuntimeV2StageDAtlasManifest.OrdinaryOpaqueClass,
                Entries = new PortableRuntimeV2StageDAtlasEntry[placements.Count],
            };

            for (int i = 0; i < placements.Count; i++)
            {
                Placement placement = placements[i];
                PortableRuntimeV2StageDSourcePixels source = placement.Source;
                manifest.Entries[i] = new PortableRuntimeV2StageDAtlasEntry
                {
                    Source = source.Identity,
                    SourceWidth = source.Width,
                    SourceHeight = source.Height,
                    PageIndex = 0,
                    ContentX = placement.ContentX,
                    ContentY = placement.ContentY,
                    ContentWidth = source.Width,
                    ContentHeight = source.Height,
                    PaddedX = placement.PaddedX,
                    PaddedY = placement.PaddedY,
                    PaddedWidth = placement.PaddedWidth,
                    PaddedHeight = placement.PaddedHeight,
                    NormalizedSamplingRect = new Rect(
                        placement.ContentX / (float)atlasDimension,
                        placement.ContentY / (float)atlasDimension,
                        source.Width / (float)atlasDimension,
                        source.Height / (float)atlasDimension),
                    Gutter = settings.Gutter,
                    SourceWrapMode = source.SourceWrapMode,
                    SourceContentHash = source.ContentHash,
                };
            }
            manifest.AtlasIdentity = BuildAtlasIdentity(manifest);
            manifest.CanonicalAtlasHash = PortableRuntimeV2StageDHash.ComputeAtlasHash(manifest);
            if (manifest.CanonicalAtlasHash == 0)
            {
                error = "Stage D atlas identity hash was empty.";
                return false;
            }

            Color32[] basePixels = new Color32[atlasDimension * atlasDimension];
            for (int i = 0; i < basePixels.Length; i++)
                basePixels[i] = new Color32(0, 0, 0, 255);
            for (int i = 0; i < placements.Count; i++)
                WriteDilatedBasePixels(basePixels, atlasDimension, placements[i], settings.Gutter);

            Color32[][] mipPixels = new Color32[mipCount][];
            int[] mipWidths = new int[mipCount];
            int[] mipHeights = new int[mipCount];
            Dictionary<PortableRuntimeV2StageDSourceIdentity, Color32[][]> sourceMipCache =
                new Dictionary<PortableRuntimeV2StageDSourceIdentity, Color32[][]>();
            mipPixels[0] = basePixels;
            mipWidths[0] = atlasDimension;
            mipHeights[0] = atlasDimension;
            for (int mip = 1; mip < mipCount; mip++)
            {
                mipWidths[mip] = Math.Max(1, mipWidths[mip - 1] / 2);
                mipHeights[mip] = Math.Max(1, mipHeights[mip - 1] / 2);
                mipPixels[mip] = Downsample(mipPixels[mip - 1], mipWidths[mip - 1], mipHeights[mip - 1]);
                RedilateMipPixels(
                    mipPixels[mip],
                    mipWidths[mip],
                    mipHeights[mip],
                    placements,
                    mip,
                    settings.Gutter,
                    sourceMipCache);
            }

            if (!Validate(manifest, mipPixels, mipWidths, mipHeights, out error))
                return false;

            build = new PortableRuntimeV2StageDAtlasBuildData
            {
                Manifest = manifest,
                MipPixels = mipPixels,
                MipWidths = mipWidths,
                MipHeights = mipHeights,
                Sources = sources,
            };
            return true;
        }

        public static bool Validate(
            PortableRuntimeV2StageDAtlasManifest manifest,
            Color32[][] mipPixels,
            int[] mipWidths,
            int[] mipHeights,
            out string error)
        {
            error = null;
            if (manifest == null || manifest.Entries == null || manifest.Entries.Length == 0)
                return Fail("Stage D atlas manifest has no entries.", out error);
            if (manifest.Width <= 0 || manifest.Height <= 0 ||
                manifest.Width != manifest.Height ||
                (manifest.Width & (manifest.Width - 1)) != 0)
                return Fail("Stage D atlas dimensions are invalid.", out error);
            if (manifest.Gutter < 1 || manifest.SourceTextureCount != manifest.Entries.Length)
                return Fail("Stage D atlas gutter/source-count metadata is invalid.", out error);
            int maximumMipCount = FloorLog2(manifest.Width) + 1;
            if (manifest.MipCount <= 0 || manifest.MipCount > maximumMipCount ||
                manifest.GutterSafeMipCount < manifest.MipCount ||
                manifest.GutterSafeMipCount > maximumMipCount)
                return Fail("Stage D atlas mip count exceeds the source/page safety bound.", out error);
            if (manifest.MaterialClass != PortableRuntimeV2StageDAtlasManifest.OrdinaryOpaqueClass)
                return Fail("Stage D atlas material class is not ordinary opaque.", out error);
            if (mipPixels == null || mipWidths == null || mipHeights == null ||
                mipPixels.Length != manifest.MipCount ||
                mipWidths.Length != manifest.MipCount || mipHeights.Length != manifest.MipCount)
                return Fail("Stage D atlas mip metadata is incomplete.", out error);

            for (int mip = 0; mip < manifest.MipCount; mip++)
            {
                int expectedWidth = Math.Max(1, manifest.Width >> mip);
                int expectedHeight = Math.Max(1, manifest.Height >> mip);
                if (mipWidths[mip] != expectedWidth || mipHeights[mip] != expectedHeight ||
                    mipPixels[mip] == null || mipPixels[mip].Length != expectedWidth * expectedHeight)
                    return Fail("Stage D atlas mip dimensions or pixels are invalid.", out error);
            }

            for (int i = 0; i < manifest.Entries.Length; i++)
            {
                PortableRuntimeV2StageDAtlasEntry entry = manifest.Entries[i];
                if (entry == null || !entry.IsValid(manifest.Width, manifest.Height))
                    return Fail("Stage D atlas contains an out-of-range entry.", out error);
                for (int j = i + 1; j < manifest.Entries.Length; j++)
                {
                    if (Overlaps(entry.PaddedX, entry.PaddedY, entry.PaddedWidth, entry.PaddedHeight,
                        manifest.Entries[j].PaddedX, manifest.Entries[j].PaddedY,
                        manifest.Entries[j].PaddedWidth, manifest.Entries[j].PaddedHeight))
                        return Fail("Stage D atlas padded rectangles overlap.", out error);
                }
            }

            if (PortableRuntimeV2StageDHash.ComputeAtlasHash(manifest) != manifest.CanonicalAtlasHash)
                return Fail("Stage D atlas canonical identity/hash does not match its metadata.", out error);
            return true;
        }

        private static bool TryPlace(
            List<PortableRuntimeV2StageDSourcePixels> sources,
            int dimension,
            int gutter,
            out List<Placement> placements)
        {
            placements = new List<Placement>(sources.Count);
            int x = gutter;
            int y = gutter;
            int rowHeight = 0;
            for (int i = 0; i < sources.Count; i++)
            {
                PortableRuntimeV2StageDSourcePixels source = sources[i];
                int paddedWidth = source.Width + gutter * 2;
                int paddedHeight = source.Height + gutter * 2;
                if (paddedWidth > dimension || paddedHeight > dimension)
                {
                    placements = null;
                    return false;
                }
                if (x + paddedWidth > dimension)
                {
                    x = gutter;
                    y += rowHeight;
                    rowHeight = 0;
                }
                if (y + paddedHeight > dimension)
                {
                    placements = null;
                    return false;
                }
                placements.Add(new Placement
                {
                    Source = source,
                    ContentX = x + gutter,
                    ContentY = y + gutter,
                    PaddedX = x,
                    PaddedY = y,
                    PaddedWidth = paddedWidth,
                    PaddedHeight = paddedHeight,
                });
                x += paddedWidth;
                rowHeight = Math.Max(rowHeight, paddedHeight);
            }
            return placements.Count == sources.Count;
        }

        private static int CompareSources(
            PortableRuntimeV2StageDSourcePixels left,
            PortableRuntimeV2StageDSourcePixels right)
        {
            int comparison = left.Identity.TextureArchive.CompareTo(right.Identity.TextureArchive);
            if (comparison != 0) return comparison;
            comparison = left.Identity.TextureRecord.CompareTo(right.Identity.TextureRecord);
            if (comparison != 0) return comparison;
            comparison = left.Identity.Frame.CompareTo(right.Identity.Frame);
            if (comparison != 0) return comparison;
            return left.Identity.EffectiveVariantHash.CompareTo(right.Identity.EffectiveVariantHash);
        }

        private static string BuildAtlasIdentity(PortableRuntimeV2StageDAtlasManifest manifest)
        {
            return string.Format(
                "StageD/OrdinaryOpaque/{0}x{1}/g{2}/m{3}/h{4:X16}",
                manifest.Width,
                manifest.Height,
                manifest.Gutter,
                manifest.MipCount,
                PortableRuntimeV2StageDHash.ComputeAtlasHash(manifest));
        }

        private static void WriteDilatedBasePixels(
            Color32[] pixels,
            int dimension,
            Placement placement,
            int gutter)
        {
            PortableRuntimeV2StageDSourcePixels source = placement.Source;
            for (int y = 0; y < placement.PaddedHeight; y++)
            {
                int sourceY = GetWrappedOrClampedIndex(
                    y - gutter,
                    source.Height,
                    source.SourceWrapMode == TextureWrapMode.Repeat);
                for (int x = 0; x < placement.PaddedWidth; x++)
                {
                    int sourceX = GetWrappedOrClampedIndex(
                        x - gutter,
                        source.Width,
                        source.SourceWrapMode == TextureWrapMode.Repeat);
                    pixels[(placement.PaddedY + y) * dimension + placement.PaddedX + x] =
                        source.Pixels[sourceY * source.Width + sourceX];
                }
            }
        }

        private static int GetWrappedOrClampedIndex(int index, int size, bool repeat)
        {
            if (!repeat)
                return Mathf.Clamp(index, 0, size - 1);

            int wrapped = index % size;
            return wrapped < 0 ? wrapped + size : wrapped;
        }

        private static void RedilateMipPixels(
            Color32[] pixels,
            int width,
            int height,
            List<Placement> placements,
            int mip,
            int gutter,
            Dictionary<PortableRuntimeV2StageDSourceIdentity, Color32[][]> sourceMipCache)
        {
            int scale = 1 << mip;
            for (int i = 0; i < placements.Count; i++)
            {
                Placement placement = placements[i];
                PortableRuntimeV2StageDSourcePixels source = placement.Source;
                int paddedX = placement.PaddedX / scale;
                int paddedY = placement.PaddedY / scale;
                int paddedEndX = (placement.PaddedX + placement.PaddedWidth + scale - 1) / scale;
                int paddedEndY = (placement.PaddedY + placement.PaddedHeight + scale - 1) / scale;
                int contentX = placement.ContentX / scale;
                int contentY = placement.ContentY / scale;
                int contentEndX = (placement.ContentX + placement.Source.Width + scale - 1) / scale;
                int contentEndY = (placement.ContentY + placement.Source.Height + scale - 1) / scale;
                int contentWidth = Math.Max(1, contentEndX - contentX);
                int contentHeight = Math.Max(1, contentEndY - contentY);
                Color32[] sourceMip = GetSourceMip(source, mip, sourceMipCache);
                int sourceMipWidth = Math.Max(1, source.Width >> mip);
                int sourceMipHeight = Math.Max(1, source.Height >> mip);
                for (int y = paddedY; y < paddedEndY && y < height; y++)
                {
                    if (y < 0) continue;
                    int sourceY = Mathf.FloorToInt(
                        (y - contentY) * sourceMipHeight / (float)contentHeight);
                    sourceY = GetWrappedOrClampedIndex(
                        sourceY,
                        sourceMipHeight,
                        source.SourceWrapMode == TextureWrapMode.Repeat);
                    for (int x = paddedX; x < paddedEndX && x < width; x++)
                    {
                        if (x < 0) continue;
                        int sourceX = Mathf.FloorToInt(
                            (x - contentX) * sourceMipWidth / (float)contentWidth);
                        sourceX = GetWrappedOrClampedIndex(
                            sourceX,
                            sourceMipWidth,
                            source.SourceWrapMode == TextureWrapMode.Repeat);
                        pixels[y * width + x] = sourceMip[sourceY * sourceMipWidth + sourceX];
                    }
                }
            }
        }

        private static Color32[] GetSourceMip(
            PortableRuntimeV2StageDSourcePixels source,
            int mip,
            Dictionary<PortableRuntimeV2StageDSourceIdentity, Color32[][]> sourceMipCache)
        {
            Color32[][] mips;
            if (!sourceMipCache.TryGetValue(source.Identity, out mips))
            {
                if (source.SourceMipPixels != null)
                {
                    mips = source.SourceMipPixels;
                }
                else
                {
                    int count = FloorLog2(Math.Max(source.Width, source.Height)) + 1;
                    mips = new Color32[count][];
                    mips[0] = source.Pixels;
                    int width = source.Width;
                    int height = source.Height;
                    for (int level = 1; level < count; level++)
                    {
                        int nextWidth = Math.Max(1, width / 2);
                        int nextHeight = Math.Max(1, height / 2);
                        mips[level] = Downsample(mips[level - 1], width, height);
                        width = nextWidth;
                        height = nextHeight;
                    }
                }
                sourceMipCache.Add(source.Identity, mips);
            }
            return mips[Math.Min(mip, mips.Length - 1)];
        }

        private static Color32[] Downsample(Color32[] source, int sourceWidth, int sourceHeight)
        {
            int width = Math.Max(1, sourceWidth / 2);
            int height = Math.Max(1, sourceHeight / 2);
            Color32[] result = new Color32[width * height];
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    Color32 a = source[Math.Min(sourceHeight - 1, y * 2) * sourceWidth + Math.Min(sourceWidth - 1, x * 2)];
                    Color32 b = source[Math.Min(sourceHeight - 1, y * 2) * sourceWidth + Math.Min(sourceWidth - 1, x * 2 + 1)];
                    Color32 c = source[Math.Min(sourceHeight - 1, y * 2 + 1) * sourceWidth + Math.Min(sourceWidth - 1, x * 2)];
                    Color32 d = source[Math.Min(sourceHeight - 1, y * 2 + 1) * sourceWidth + Math.Min(sourceWidth - 1, x * 2 + 1)];
                    result[y * width + x] = new Color32(
                        (byte)((a.r + b.r + c.r + d.r + 2) / 4),
                        (byte)((a.g + b.g + c.g + d.g + 2) / 4),
                        (byte)((a.b + b.b + c.b + d.b + 2) / 4),
                        (byte)((a.a + b.a + c.a + d.a + 2) / 4));
                }
            }
            return result;
        }

        private static int ComputeGutterSafeMipCount(List<Placement> placements, int atlasDimension)
        {
            int maxSafe = 1;
            int mipCount = FloorLog2(atlasDimension) + 1;
            for (int mip = 1; mip < mipCount; mip++)
            {
                bool safe = true;
                int scale = 1 << mip;
                for (int i = 0; i < placements.Count && safe; i++)
                {
                    Placement a = placements[i];
                    int ax = a.PaddedX / scale;
                    int ay = a.PaddedY / scale;
                    int aw = (a.PaddedX + a.PaddedWidth + scale - 1) / scale - ax;
                    int ah = (a.PaddedY + a.PaddedHeight + scale - 1) / scale - ay;
                    for (int j = i + 1; j < placements.Count; j++)
                    {
                        Placement b = placements[j];
                        int bx = b.PaddedX / scale;
                        int by = b.PaddedY / scale;
                        int bw = (b.PaddedX + b.PaddedWidth + scale - 1) / scale - bx;
                        int bh = (b.PaddedY + b.PaddedHeight + scale - 1) / scale - by;
                        if (Overlaps(ax, ay, aw, ah, bx, by, bw, bh))
                        {
                            safe = false;
                            break;
                        }
                    }
                }
                if (!safe)
                    break;
                maxSafe = mip + 1;
            }
            return maxSafe;
        }

        private static bool Overlaps(
            int ax, int ay, int aw, int ah,
            int bx, int by, int bw, int bh)
        {
            return ax < bx + bw && ax + aw > bx && ay < by + bh && ay + ah > by;
        }

        private static int NextPowerOfTwo(int value)
        {
            int result = 1;
            while (result < value && result < 4096)
                result *= 2;
            return result;
        }

        private static int FloorLog2(int value)
        {
            int result = 0;
            while (value > 1)
            {
                value >>= 1;
                result++;
            }
            return result;
        }

        private static bool Fail(string message, out string error)
        {
            error = message;
            return false;
        }
    }

    public static class PortableRuntimeV2StageDSourceClassification
    {
        public static bool IsUnitRange(Vector2 value, float tolerance = 0.00001f)
        {
            return value.x >= -tolerance && value.x <= 1f + tolerance &&
                value.y >= -tolerance && value.y <= 1f + tolerance;
        }

        public static bool TryClassifyOpaque(
            Color32[] pixels,
            int width,
            int height,
            int frameCount,
            bool isWindow,
            bool isSpectral,
            bool isEmissive,
            bool isCustom,
            int sourceMipCount,
            out string reason)
        {
            reason = null;
            if (isCustom)
                return Fail("Custom/replacement texture behavior is outside the proven ordinary opaque class.", out reason);
            if (isWindow)
                return Fail("Window/emissive texture behavior is outside the ordinary opaque class.", out reason);
            if (isSpectral)
                return Fail("Spectral texture behavior is outside the ordinary opaque class.", out reason);
            if (isEmissive)
                return Fail("Emissive texture behavior is outside the ordinary opaque class.", out reason);
            if (frameCount != 1)
                return Fail("Animated texture has more than one frame.", out reason);
            if (pixels == null || width <= 0 || height <= 0 || pixels.Length != width * height)
                return Fail("Effective source texture is missing or invalid.", out reason);
            if (sourceMipCount <= 0)
                return Fail("Effective source texture has invalid mip metadata.", out reason);
            for (int i = 0; i < pixels.Length; i++)
            {
                if (pixels[i].a != 255)
                    return Fail("Effective source texture contains alpha/cutout data.", out reason);
            }
            return true;
        }

        private static bool Fail(string message, out string reason)
        {
            reason = message;
            return false;
        }
    }

    public static class PortableRuntimeV2StageDSourceAudit
    {
        public static bool TryLoadOpaqueSource(
            DaggerfallUnity dfUnity,
            int archive,
            int record,
            int frame,
            out PortableRuntimeV2StageDSourcePixels source,
            out string reason)
        {
            return TryLoadOpaqueSource(dfUnity, archive, record, frame, 2048, out source, out reason);
        }

        public static bool TryLoadOpaqueSource(
            DaggerfallUnity dfUnity,
            int archive,
            int record,
            int frame,
            int maximumTextureDimension,
            out PortableRuntimeV2StageDSourcePixels source,
            out string reason)
        {
            source = null;
            reason = null;
            if (maximumTextureDimension <= 0 || maximumTextureDimension > 2048)
                return Fail("Maximum source texture dimension is outside the supported bounded range.", out reason);
            if (dfUnity == null || !dfUnity.IsReady || dfUnity.MaterialReader == null ||
                dfUnity.MaterialReader.TextureReader == null)
                return Fail("DaggerfallUnity/TextureReader is not ready.", out reason);
            if (DaggerfallUnity.Settings.AssetInjection)
                return Fail("Asset injection is enabled; custom effective texture variants remain legacy-backed.", out reason);
            if (TextureFile.IsSpectralArchive(archive))
                return Fail("Spectral texture archive is outside the ordinary opaque class.", out reason);
            if (ClimateSwaps.IsExteriorWindow(archive, record))
                return Fail("Climate/window texture semantics are outside the ordinary opaque class.", out reason);
            if (dfUnity.MaterialReader.TextureReader.IsEmissive(archive, record))
                return Fail("Known emissive texture is outside the ordinary opaque class.", out reason);
            if (TextureReplacement.TextureExistsAmongLooseFiles(archive, record, frame))
                return Fail("Loose replacement texture is outside the proven ordinary opaque variant.", out reason);

            TextureFile textureFile = new TextureFile();
            Texture2D decoded = null;
            try
            {
                string path = Path.Combine(
                    dfUnity.Arena2Path,
                    TextureFile.IndexToFileName(archive));
                bool loaded;
                try
                {
                    loaded = textureFile.Load(path, FileUsage.UseMemory, true);
                }
                catch (Exception exception)
                {
                    return Fail("Source texture archive could not be read: " + exception.Message, out reason);
                }
                if (!loaded)
                    return Fail("Source texture archive is missing: " + path, out reason);

                int frameCount;
                try
                {
                    frameCount = textureFile.GetFrameCount(record);
                }
                catch (Exception exception)
                {
                    return Fail("Source texture record could not be read: " + exception.Message, out reason);
                }
                if (frame < 0 || frame >= frameCount)
                    return Fail("Source texture frame is outside the authoritative record range.", out reason);

                GetTextureSettings settings = TextureReader.CreateTextureSettings(
                    archive,
                    record,
                    frame,
                    -1,
                    0,
                    false,
                    maximumTextureDimension);
                settings.textureFile = textureFile;
                settings.stayReadable = true;
                settings.autoEmission = false;
                settings.autoEmissionForWindows = false;
                settings.createNormalMap = false;
                settings.createEmissionMap = false;

                try
                {
                    GetTextureResults results = dfUnity.MaterialReader.TextureReader.GetTexture2D(
                        settings,
                        SupportedAlphaTextureFormats.ARGB32,
                        TextureImport.None);
                    decoded = results.albedoMap;
                    if (decoded == null || !decoded.isReadable)
                        return Fail("Effective source albedo could not be decoded as readable pixels.", out reason);
                    if (decoded.width > maximumTextureDimension || decoded.height > maximumTextureDimension)
                        return Fail("Effective source texture exceeded the requested dimension bound.", out reason);
                    if ((decoded.wrapModeU != TextureWrapMode.Clamp &&
                         decoded.wrapModeU != TextureWrapMode.Repeat) ||
                        (decoded.wrapModeV != TextureWrapMode.Clamp &&
                         decoded.wrapModeV != TextureWrapMode.Repeat))
                        return Fail("Effective source texture uses unsupported per-axis mirror wrap semantics.", out reason);

                    Color32[][] mipPixels = new Color32[decoded.mipmapCount][];
                    for (int mip = 0; mip < mipPixels.Length; mip++)
                        mipPixels[mip] = decoded.GetPixels32(mip);
                    Color32[] pixels = mipPixels[0];
                    if (!PortableRuntimeV2StageDSourceClassification.TryClassifyOpaque(
                        pixels,
                        decoded.width,
                        decoded.height,
                        frameCount,
                        results.isWindow,
                        TextureFile.IsSpectralArchive(archive),
                        results.isEmissive || dfUnity.MaterialReader.TextureReader.IsEmissive(archive, record),
                        false,
                        decoded.mipmapCount,
                        out reason))
                        return false;

                    ulong contentHash = PortableRuntimeV2StageDHash.HashPixels(
                        decoded.width,
                        decoded.height,
                        pixels);
                    ulong variantHash = ComputeVariantHash(
                        archive,
                        record,
                        frame,
                        contentHash,
                        frameCount,
                        DaggerfallUnity.Settings.RetroRenderingMode,
                        DaggerfallUnity.Settings.UseMipMapsInRetroMode);
                    source = new PortableRuntimeV2StageDSourcePixels
                    {
                        Identity = new PortableRuntimeV2StageDSourceIdentity
                        {
                            TextureArchive = archive,
                            TextureRecord = record,
                            Frame = frame,
                            EffectiveVariantHash = variantHash,
                        },
                        Width = decoded.width,
                        Height = decoded.height,
                        Pixels = pixels,
                        SourceMipPixels = mipPixels,
                        SourceFilterMode = dfUnity.MaterialReader.MainFilterMode,
                        SourceWrapMode = decoded.wrapMode,
                        SourceMipCount = decoded.mipmapCount,
                        SourceWrapModeU = decoded.wrapModeU,
                        SourceWrapModeV = decoded.wrapModeV,
                        IsSrgb = decoded.isDataSRGB,
                        VariantDescription = string.Format(
                            "classic archive={0},record={1},frame={2},alphaIndex=-1,assetInjection=False,content=0x{3:X16}",
                            archive,
                            record,
                            frame,
                            contentHash),
                    };
                    return true;
                }
                catch (Exception exception)
                {
                    return Fail("Effective source texture audit failed: " + exception.Message, out reason);
                }
            }
            finally
            {
                try
                {
                    DestroyTransient(decoded);
                }
                finally
                {
                    if (textureFile.managedFile != null)
                    {
                        try
                        {
                            textureFile.managedFile.Close();
                        }
                        catch (Exception exception)
                        {
                            Debug.LogWarning("[PortableRuntimeV2] Failed to close audited texture archive: " + exception.Message);
                        }
                    }
                }
            }
        }

        private static ulong ComputeVariantHash(
            int archive,
            int record,
            int frame,
            ulong contentHash,
            int frameCount,
            int retroMode,
            bool useMipMapsInRetroMode)
        {
            ulong hash = 14695981039346656037UL;
            Add(ref hash, archive);
            Add(ref hash, record);
            Add(ref hash, frame);
            Add(ref hash, contentHash);
            Add(ref hash, frameCount);
            Add(ref hash, retroMode);
            Add(ref hash, useMipMapsInRetroMode ? 1 : 0);
            return hash == 0 ? 1UL : hash;
        }

        private static void Add(ref ulong hash, ulong value)
        {
            for (int i = 0; i < 8; i++)
            {
                hash ^= (byte)(value & 0xffUL);
                hash *= 1099511628211UL;
                value >>= 8;
            }
        }

        private static void Add(ref ulong hash, int value)
        {
            Add(ref hash, unchecked((uint)value));
        }

        private static void Add(ref ulong hash, uint value)
        {
            for (int i = 0; i < 4; i++)
            {
                hash ^= (byte)(value & 0xffU);
                hash *= 1099511628211UL;
                value >>= 8;
            }
        }

        private static bool Fail(string message, out string reason)
        {
            reason = message;
            return false;
        }

        private static void DestroyTransient(UnityEngine.Object value)
        {
            if (value == null)
                return;
            if (Application.isPlaying)
                UnityEngine.Object.Destroy(value);
            else
                UnityEngine.Object.DestroyImmediate(value);
        }
    }

    [Serializable]
    public struct PortableRuntimeV2StageDTriangleMapping
    {
        public int SourceCoverageIndex;
        public int SourceOutputIndexStart;
        public int OutputIndexStart;
        public PortableRuntimeV2MaterialIdentity SourceMaterial;
        public int AtlasEntryIndex;
    }

    public sealed class PortableRuntimeV2StageDIndexedGeometry
    {
        public Vector3[] Vertices;
        public Vector3[] Normals;
        public Vector2[] UVs;
        public int[] Indices;

        public int VertexCount { get { return Vertices == null ? 0 : Vertices.Length; } }
        public int IndexCount { get { return Indices == null ? 0 : Indices.Length; } }
    }

    public static class PortableRuntimeV2StageDRemapper
    {
        private struct VertexKey : IEquatable<VertexKey>
        {
            public int SourceVertexIndex;
            public int AtlasEntryIndex;

            public bool Equals(VertexKey other)
            {
                return SourceVertexIndex == other.SourceVertexIndex &&
                    AtlasEntryIndex == other.AtlasEntryIndex;
            }

            public override bool Equals(object obj)
            {
                return obj is VertexKey && Equals((VertexKey)obj);
            }

            public override int GetHashCode()
            {
                unchecked { return (SourceVertexIndex * 397) ^ AtlasEntryIndex; }
            }
        }

        public static bool TryRemap(
            PortableRuntimeV2IndexedGeometry sourceGeometry,
            PortableRuntimeV2TriangleCoverage[] sourceCoverage,
            PortableRuntimeV2StageDAtlasManifest atlas,
            out PortableRuntimeV2StageDIndexedGeometry remapped,
            out PortableRuntimeV2StageDTriangleMapping[] mappings,
            out string error)
        {
            return TryRemap(
                sourceGeometry,
                sourceCoverage,
                atlas,
                TextureWrapMode.Clamp,
                out remapped,
                out mappings,
                out error);
        }

        public static bool TryRemap(
            PortableRuntimeV2IndexedGeometry sourceGeometry,
            PortableRuntimeV2TriangleCoverage[] sourceCoverage,
            PortableRuntimeV2StageDAtlasManifest atlas,
            TextureWrapMode sourceWrapMode,
            out PortableRuntimeV2StageDIndexedGeometry remapped,
            out PortableRuntimeV2StageDTriangleMapping[] mappings,
            out string error)
        {
            remapped = null;
            mappings = null;
            error = null;
            if (sourceGeometry == null || sourceCoverage == null || atlas == null ||
                sourceGeometry.Vertices == null || sourceGeometry.Normals == null ||
                sourceGeometry.UVs == null || sourceGeometry.Indices == null)
                return Fail("Stage D UV remap input is incomplete.", out error);
            if (sourceGeometry.Vertices.Length != sourceGeometry.Normals.Length ||
                sourceGeometry.Vertices.Length != sourceGeometry.UVs.Length)
                return Fail("Stage D UV remap source vertex arrays are not aligned.", out error);
            if (sourceGeometry.Indices.Length != sourceCoverage.Length * 3)
                return Fail("Stage D source coverage does not align with the source index buffer.", out error);
            if (sourceWrapMode != TextureWrapMode.Clamp && sourceWrapMode != TextureWrapMode.Repeat)
                return Fail("Stage D source wrap mode is outside the proven Clamp/Repeat class.", out error);

            List<Vector3> vertices = new List<Vector3>(sourceGeometry.Vertices.Length);
            List<Vector3> normals = new List<Vector3>(sourceGeometry.Normals.Length);
            List<Vector2> uvs = new List<Vector2>(sourceGeometry.UVs.Length);
            List<int> indices = new List<int>(sourceGeometry.Indices.Length);
            List<PortableRuntimeV2StageDTriangleMapping> mappingList =
                new List<PortableRuntimeV2StageDTriangleMapping>(sourceCoverage.Length);
            Dictionary<VertexKey, int> vertexLookup = new Dictionary<VertexKey, int>();

            for (int coverageIndex = 0; coverageIndex < sourceCoverage.Length; coverageIndex++)
            {
                PortableRuntimeV2TriangleCoverage coverage = sourceCoverage[coverageIndex];
                PortableRuntimeV2StageDAtlasEntry entry;
                int entryIndex;
                if (!atlas.TryGetEntry(
                    coverage.Material.TextureArchive,
                    coverage.Material.TextureRecord,
                    coverage.Material.Frame,
                    out entry,
                    out entryIndex))
                    return Fail("Stage D source material has no atlas entry.", out error);
                int outputStart = indices.Count;
                for (int corner = 0; corner < 3; corner++)
                {
                    int sourceIndex = sourceGeometry.Indices[coverage.OutputIndexStart + corner];
                    if (sourceIndex < 0 || sourceIndex >= sourceGeometry.Vertices.Length)
                        return Fail("Stage D source triangle contains an invalid vertex index.", out error);
                    Vector2 sourceUv = sourceGeometry.UVs[sourceIndex];
                    if (!PortableRuntimeV2StageDSourceClassification.IsUnitRange(sourceUv))
                        return Fail("Stage D source UV uses repeat/wrap outside [0,1].", out error);
                    if (sourceWrapMode == TextureWrapMode.Repeat)
                    {
                        sourceUv.x = Mathf.Repeat(sourceUv.x, 1f);
                        sourceUv.y = Mathf.Repeat(sourceUv.y, 1f);
                    }
                    else
                    {
                        sourceUv.x = Mathf.Clamp01(sourceUv.x);
                        sourceUv.y = Mathf.Clamp01(sourceUv.y);
                    }
                    Vector2 remappedUv = new Vector2(
                        entry.NormalizedSamplingRect.x + sourceUv.x * entry.NormalizedSamplingRect.width,
                        entry.NormalizedSamplingRect.y + sourceUv.y * entry.NormalizedSamplingRect.height);
                    VertexKey key = new VertexKey
                    {
                        SourceVertexIndex = sourceIndex,
                        AtlasEntryIndex = entryIndex,
                    };
                    int outputIndex;
                    if (!vertexLookup.TryGetValue(key, out outputIndex))
                    {
                        outputIndex = vertices.Count;
                        vertexLookup.Add(key, outputIndex);
                        vertices.Add(sourceGeometry.Vertices[sourceIndex]);
                        normals.Add(sourceGeometry.Normals[sourceIndex]);
                        uvs.Add(remappedUv);
                    }
                    else if (uvs[outputIndex] != remappedUv)
                    {
                        return Fail("Stage D shared-vertex atlas remap produced inconsistent UVs.", out error);
                    }
                    indices.Add(outputIndex);
                }
                mappingList.Add(new PortableRuntimeV2StageDTriangleMapping
                {
                    SourceCoverageIndex = coverageIndex,
                    SourceOutputIndexStart = coverage.OutputIndexStart,
                    OutputIndexStart = outputStart,
                    SourceMaterial = coverage.Material,
                    AtlasEntryIndex = entryIndex,
                });
            }

            remapped = new PortableRuntimeV2StageDIndexedGeometry
            {
                Vertices = vertices.ToArray(),
                Normals = normals.ToArray(),
                UVs = uvs.ToArray(),
                Indices = indices.ToArray(),
            };
            mappings = mappingList.ToArray();
            return true;
        }

        private static bool Fail(string message, out string error)
        {
            error = message;
            return false;
        }
    }

    public static class PortableRuntimeV2StageDMaterialIdentityContract
    {
        public const string DefaultShaderName = "PortableRuntimeV2/OpaqueAtlas";
        public const string DefaultShaderSemanticVersion = "StageD.OpaqueAtlas.v1";
        public const string RK3326ShaderName = "Portable Runtime V2/RK3326/StageDAtlas";
        public const string RK3326ShaderSemanticVersion = "StageD.RK3326.StageDAtlas.v1";

        public static bool IsSupportedShaderSelection(string shaderName, string shaderSemanticVersion)
        {
            return (string.Equals(shaderName, DefaultShaderName, StringComparison.Ordinal) &&
                    string.Equals(shaderSemanticVersion, DefaultShaderSemanticVersion, StringComparison.Ordinal)) ||
                (string.Equals(shaderName, RK3326ShaderName, StringComparison.Ordinal) &&
                    string.Equals(shaderSemanticVersion, RK3326ShaderSemanticVersion, StringComparison.Ordinal));
        }

        public static string CreateStableIdentity(
            string shaderName,
            string shaderSemanticVersion,
            ulong atlasHash)
        {
            if (!IsSupportedShaderSelection(shaderName, shaderSemanticVersion) || atlasHash == 0)
                return string.Empty;

            return shaderName.Length.ToString(System.Globalization.CultureInfo.InvariantCulture) + ":" +
                shaderName + "|" +
                shaderSemanticVersion.Length.ToString(System.Globalization.CultureInfo.InvariantCulture) + ":" +
                shaderSemanticVersion + "|" + atlasHash.ToString("X16", System.Globalization.CultureInfo.InvariantCulture);
        }

        public static bool TryValidateManifestIdentity(
            PortableRuntimeV2StageDPageManifest manifest,
            out string error)
        {
            error = null;
            if (manifest == null || !IsSupportedShaderSelection(manifest.MaterialShaderName, manifest.MaterialShaderSemanticVersion))
                return Fail("Stage D material shader name/version is unsupported or missing.", out error);

            string expected = CreateStableIdentity(
                manifest.MaterialShaderName,
                manifest.MaterialShaderSemanticVersion,
                manifest.CanonicalAtlasHash);
            if (string.IsNullOrEmpty(expected) ||
                !string.Equals(manifest.MaterialIdentity, expected, StringComparison.Ordinal))
                return Fail("Stage D material identity does not include the selected shader version and atlas hash.", out error);

            return true;
        }

        private static bool Fail(string message, out string error)
        {
            error = message;
            return false;
        }
    }

    [Serializable]
    public sealed class PortableRuntimeV2StageDPageManifest
    {
        public const string ShaderName = PortableRuntimeV2StageDMaterialIdentityContract.DefaultShaderName;
        public const string ShaderSemanticVersion = PortableRuntimeV2StageDMaterialIdentityContract.DefaultShaderSemanticVersion;
        public const string RK3326ShaderName = PortableRuntimeV2StageDMaterialIdentityContract.RK3326ShaderName;
        public const string RK3326ShaderSemanticVersion = PortableRuntimeV2StageDMaterialIdentityContract.RK3326ShaderSemanticVersion;

        public string MaterialShaderName;
        public string MaterialShaderSemanticVersion;
        public string MaterialIdentity;

        public ulong SourcePageHash;
        public ulong CanonicalAtlasHash;
        public string AtlasIdentity;
        public PortableRuntimeV2StageDAtlasManifest Atlas;
        public PortableRuntimeV2StageDTriangleMapping[] TriangleMappings;
        public int SourceCandidateRecordCount;
        public int SourceFallbackRecordCount;
        public int SourceRejectedRecordCount;
        public int SourceTriangleCount;
        public int OutputTriangleCount;
        public int SourceVertexCount;
        public int OutputVertexCount;
        public int IndexCount;
        public int VertexSplitCount;
        public int AtlasTextureCount;
        public int MaterialCount;
        public int SubmeshCount;
        public int ReferenceTextureCount;
        public int ReferenceMaterialCount;
        public int ReferenceSubmeshCount;
        public bool UsesUInt16Indices;
        public bool IsOrdinaryOpaque;
        public bool UsesSourceMaterialReader;
        public bool UsesSrgbAlbedo;
        public FilterMode SourceFilterMode;
        public TextureWrapMode SourceWrapMode;
        public string LightingPolicy;
        public string FailureReason;
        public int OwnershipBytes;
    }

    public static class PortableRuntimeV2StageDPageValidator
    {
        public static bool Validate(
            PortableRuntimeV2PageManifest sourceManifest,
            PortableRuntimeV2IndexedGeometry sourceGeometry,
            PortableRuntimeV2TriangleCoverage[] sourceCoverage,
            PortableRuntimeV2StageDPageManifest stageDManifest,
            PortableRuntimeV2StageDIndexedGeometry stageDGeometry,
            out string error)
        {
            error = null;
            if (sourceManifest == null || sourceGeometry == null || sourceCoverage == null ||
                stageDManifest == null || stageDGeometry == null)
                return Fail("Stage D page validation input is incomplete.", out error);
            if (sourceManifest.CanonicalPageHash == 0 ||
                stageDManifest.SourcePageHash != sourceManifest.CanonicalPageHash)
                return Fail("Stage D page is not bound to the current Stage C page identity.", out error);
            if (!stageDManifest.IsOrdinaryOpaque || stageDManifest.UsesSourceMaterialReader ||
                stageDManifest.AtlasTextureCount != 1 || stageDManifest.MaterialCount != 1 ||
                stageDManifest.SubmeshCount != 1 ||
                stageDManifest.ReferenceTextureCount != stageDManifest.ReferenceMaterialCount ||
                stageDManifest.ReferenceMaterialCount != stageDManifest.ReferenceSubmeshCount)
                return Fail("Stage D page does not satisfy the one ordinary opaque material/submesh contract.", out error);
            if (!PortableRuntimeV2StageDMaterialIdentityContract.TryValidateManifestIdentity(
                stageDManifest,
                out string shaderIdentityError))
                return Fail(shaderIdentityError, out error);
            // The packer validates pixels, mip dimensions, gutters, and hashes
            // before the page reaches this boundary. Re-check only the
            // metadata here so this validator never fabricates empty mip arrays.
            if (!ValidateAtlasMetadataOnly(stageDManifest.Atlas, out string atlasMetadataError))
                return Fail(atlasMetadataError, out error);
            if (stageDManifest.CanonicalAtlasHash != stageDManifest.Atlas.CanonicalAtlasHash ||
                stageDManifest.AtlasIdentity != stageDManifest.Atlas.AtlasIdentity ||
                stageDManifest.TriangleMappings == null ||
                stageDManifest.TriangleMappings.Length != sourceCoverage.Length)
                return Fail("Stage D atlas identity or triangle mapping metadata is incomplete.", out error);
            if (stageDGeometry.Vertices == null || stageDGeometry.Normals == null ||
                stageDGeometry.UVs == null || stageDGeometry.Indices == null ||
                stageDGeometry.Vertices.Length != stageDGeometry.Normals.Length ||
                stageDGeometry.Vertices.Length != stageDGeometry.UVs.Length ||
                stageDGeometry.Indices.Length != sourceGeometry.Indices.Length ||
                stageDGeometry.Indices.Length % 3 != 0)
                return Fail("Stage D remapped geometry arrays are incomplete or changed coverage.", out error);
            if (stageDGeometry.Vertices.Length > PortableRuntimeV2StageBLimits.InitialVertexTarget ||
                stageDGeometry.Indices.Length > PortableRuntimeV2StageBLimits.InitialIndexTarget ||
                stageDGeometry.Vertices.Length > ushort.MaxValue)
                return Fail("Stage D remapped geometry exceeds the bounded UInt16 proof limits.", out error);
            if (stageDManifest.SourceCandidateRecordCount != sourceManifest.CandidateRecordCount ||
                stageDManifest.SourceFallbackRecordCount != sourceManifest.FallbackRecordCount ||
                stageDManifest.SourceRejectedRecordCount != sourceManifest.RejectedRecordCount ||
                stageDManifest.SourceTriangleCount != sourceManifest.SourceTriangleCount ||
                stageDManifest.OutputTriangleCount != sourceManifest.OutputTriangleCount ||
                stageDManifest.SourceVertexCount != sourceGeometry.Vertices.Length ||
                stageDManifest.OutputVertexCount != stageDGeometry.Vertices.Length ||
                stageDManifest.IndexCount != stageDGeometry.Indices.Length ||
                stageDManifest.VertexSplitCount != stageDGeometry.Vertices.Length - sourceGeometry.Vertices.Length)
                return Fail("Stage D geometry/count metadata does not match the Stage C source page.", out error);

            HashSet<int> usedEntries = new HashSet<int>();
            for (int i = 0; i < sourceCoverage.Length; i++)
            {
                PortableRuntimeV2TriangleCoverage sourceTriangle = sourceCoverage[i];
                PortableRuntimeV2StageDTriangleMapping mapping = stageDManifest.TriangleMappings[i];
                if (mapping.SourceCoverageIndex != i ||
                    mapping.SourceOutputIndexStart != sourceTriangle.OutputIndexStart ||
                    mapping.OutputIndexStart != i * 3 ||
                    mapping.SourceMaterial != sourceTriangle.Material ||
                    mapping.AtlasEntryIndex < 0 ||
                    mapping.AtlasEntryIndex >= stageDManifest.Atlas.Entries.Length)
                    return Fail("Stage D triangle mapping changed source coverage or atlas identity.", out error);
                usedEntries.Add(mapping.AtlasEntryIndex);
                for (int corner = 0; corner < 3; corner++)
                {
                    int sourceIndex = sourceGeometry.Indices[sourceTriangle.OutputIndexStart + corner];
                    int outputIndex = stageDGeometry.Indices[mapping.OutputIndexStart + corner];
                    if (outputIndex < 0 || outputIndex >= stageDGeometry.Vertices.Length ||
                        sourceIndex < 0 || sourceIndex >= sourceGeometry.Vertices.Length)
                        return Fail("Stage D triangle mapping contains an invalid index.", out error);
                    if (stageDGeometry.Vertices[outputIndex] != sourceGeometry.Vertices[sourceIndex] ||
                        stageDGeometry.Normals[outputIndex] != sourceGeometry.Normals[sourceIndex])
                        return Fail("Stage D UV remap changed positions or normals.", out error);
                    if (!PortableRuntimeV2Bounds.IsFinite(stageDGeometry.UVs[outputIndex]) ||
                        stageDGeometry.UVs[outputIndex].x < 0f || stageDGeometry.UVs[outputIndex].x > 1f ||
                        stageDGeometry.UVs[outputIndex].y < 0f || stageDGeometry.UVs[outputIndex].y > 1f)
                        return Fail("Stage D remapped UV is outside the atlas.", out error);
                }
            }
            if (usedEntries.Count != stageDManifest.Atlas.Entries.Length)
                return Fail("Stage D atlas contains an unused or unresolved source entry.", out error);
            return true;
        }

        private static bool ValidateAtlasMetadataOnly(
            PortableRuntimeV2StageDAtlasManifest atlas,
            out string error)
        {
            error = null;
            if (atlas == null || atlas.Entries == null || atlas.Entries.Length == 0 ||
                atlas.Width <= 0 || atlas.Height <= 0 || atlas.Gutter < 1 ||
                atlas.SourceTextureCount != atlas.Entries.Length ||
                atlas.MaterialClass != PortableRuntimeV2StageDAtlasManifest.OrdinaryOpaqueClass)
                return Fail("Stage D atlas metadata is invalid.", out error);
            for (int i = 0; i < atlas.Entries.Length; i++)
            {
                if (!atlas.Entries[i].IsValid(atlas.Width, atlas.Height))
                    return Fail("Stage D atlas entry metadata is invalid.", out error);
                for (int j = i + 1; j < atlas.Entries.Length; j++)
                {
                    PortableRuntimeV2StageDAtlasEntry a = atlas.Entries[i];
                    PortableRuntimeV2StageDAtlasEntry b = atlas.Entries[j];
                    if (a.PaddedX < b.PaddedX + b.PaddedWidth &&
                        a.PaddedX + a.PaddedWidth > b.PaddedX &&
                        a.PaddedY < b.PaddedY + b.PaddedHeight &&
                        a.PaddedY + a.PaddedHeight > b.PaddedY)
                        return Fail("Stage D atlas metadata contains overlapping padded rectangles.", out error);
                }
            }
            if (PortableRuntimeV2StageDHash.ComputeAtlasHash(atlas) != atlas.CanonicalAtlasHash)
                return Fail("Stage D atlas metadata hash is invalid.", out error);
            return true;
        }

        private static bool Fail(string message, out string error)
        {
            error = message;
            return false;
        }
    }
}
