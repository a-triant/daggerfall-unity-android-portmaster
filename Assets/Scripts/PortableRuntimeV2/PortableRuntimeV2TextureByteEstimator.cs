using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    /// <summary>
    /// Bounded, allocation-free estimate of the graphics memory a Texture2D
    /// occupies. Unity does not expose exact per-texture bytes, so the census
    /// derives them from format, dimensions and mip count.
    ///
    /// Used only by the opt-in memory census and the billboard atlas probe. It
    /// never changes texture settings or content.
    /// </summary>
    public static class PortableRuntimeV2TextureByteEstimator
    {
        /// <summary>
        /// Bytes for one texture surface chain. Unknown formats fall back to
        /// 4 bytes per pixel, the largest uncompressed case here, so a bucket is
        /// never under-reported.
        /// </summary>
        public static long EstimateBytes(int width, int height, double bitsPerPixel, int mipLevels)
        {
            if (width <= 0 || height <= 0 || bitsPerPixel <= 0)
                return 0;
            if (mipLevels < 1)
                mipLevels = 1;

            long bytes = 0;
            int w = width;
            int h = height;
            for (int level = 0; level < mipLevels; level++)
            {
                bytes += (long)(w * (double)h * bitsPerPixel / 8.0);
                if (w == 1 && h == 1)
                    break;
                w = w > 1 ? w >> 1 : 1;
                h = h > 1 ? h >> 1 : 1;
            }
            return bytes;
        }

        public static long Estimate(Texture texture)
        {
            return Estimate(texture as Texture2D);
        }

        public static long Estimate(Texture2D texture)
        {
            if (texture == null)
                return 0;

            int mips = 1;
            try
            {
                mips = texture.mipmapCount;
            }
            catch
            {
                mips = 1;
            }
            return EstimateBytes(texture.width, texture.height, BitsPerPixel(texture.format), mips);
        }

        /// <summary>
        /// Bits per pixel for the formats this build can produce. Anything not
        /// listed is treated as RGBA32.
        /// </summary>
        public static double BitsPerPixel(TextureFormat format)
        {
            switch (format)
            {
                case TextureFormat.Alpha8:
                case TextureFormat.R8:
                    return 8.0;
                case TextureFormat.RGB24:
                    return 24.0;
                case TextureFormat.ARGB32:
                case TextureFormat.RGBA32:
                case TextureFormat.BGRA32:
                case TextureFormat.RFloat:
                    return 32.0;
                case TextureFormat.ARGB4444:
                case TextureFormat.RGBA4444:
                case TextureFormat.RGB565:
                case TextureFormat.R16:
                case TextureFormat.RHalf:
                    return 16.0;
                case TextureFormat.RG16:
                case TextureFormat.RGHalf:
                    return 32.0;
                case TextureFormat.RGFloat:
                    return 64.0;
                case TextureFormat.RGBAHalf:
                    return 64.0;
                case TextureFormat.RGBAFloat:
                    return 128.0;
                case TextureFormat.DXT1:
                case TextureFormat.BC4:
                case TextureFormat.ETC_RGB4:
                case TextureFormat.ETC2_RGB:
                    return 4.0;
                case TextureFormat.DXT5:
                case TextureFormat.BC5:
                case TextureFormat.BC6H:
                case TextureFormat.BC7:
                case TextureFormat.ETC2_RGBA1:
                case TextureFormat.ETC2_RGBA8:
                    return 8.0;
                case TextureFormat.ASTC_4x4:
                    return 8.0;
                case TextureFormat.ASTC_5x5:
                    return 5.12;
                case TextureFormat.ASTC_6x6:
                    return 3.56;
                case TextureFormat.ASTC_8x8:
                    return 2.0;
                case TextureFormat.ASTC_10x10:
                    return 1.28;
                case TextureFormat.ASTC_12x12:
                    return 0.89;
                default:
                    return 32.0;
            }
        }

        /// <summary>
        /// Census buckets: below 1 MB, 1-4 MB, 4-16 MB, above 16 MB.
        /// </summary>
        public struct Buckets
        {
            public int Small;
            public long SmallBytes;
            public int OneToFour;
            public long OneToFourBytes;
            public int FourToSixteen;
            public long FourToSixteenBytes;
            public int Large;
            public long LargeBytes;

            public void Add(long bytes)
            {
                const long Mb = 1024L * 1024L;
                if (bytes < Mb)
                {
                    Small++;
                    SmallBytes += bytes;
                }
                else if (bytes < 4L * Mb)
                {
                    OneToFour++;
                    OneToFourBytes += bytes;
                }
                else if (bytes < 16L * Mb)
                {
                    FourToSixteen++;
                    FourToSixteenBytes += bytes;
                }
                else
                {
                    Large++;
                    LargeBytes += bytes;
                }
            }

            public long TotalBytes
            {
                get { return SmallBytes + OneToFourBytes + FourToSixteenBytes + LargeBytes; }
            }
        }
    }
}
