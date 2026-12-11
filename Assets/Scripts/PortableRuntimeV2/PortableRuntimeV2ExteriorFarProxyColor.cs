using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    /// <summary>
    /// Converts legacy sRGB palette colors into the color space used by FAR
    /// vertex colors and averages samples in the same space as texture sampling.
    /// </summary>
    public static class PortableRuntimeV2ExteriorFarProxyColor
    {
        public struct AverageAccumulator
        {
            private readonly bool useLinearSpace;
            private long redByteSum;
            private long greenByteSum;
            private long blueByteSum;
            private double redLinearSum;
            private double greenLinearSum;
            private double blueLinearSum;
            private int sampleCount;

            public AverageAccumulator(ColorSpace colorSpace)
            {
                useLinearSpace = colorSpace == ColorSpace.Linear;
                redByteSum = 0;
                greenByteSum = 0;
                blueByteSum = 0;
                redLinearSum = 0.0;
                greenLinearSum = 0.0;
                blueLinearSum = 0.0;
                sampleCount = 0;
            }

            /// <summary>Adds one encoded palette RGB sample.</summary>
            public void Add(byte red, byte green, byte blue)
            {
                if (useLinearSpace)
                {
                    redLinearSum += Mathf.GammaToLinearSpace(red / 255.0f);
                    greenLinearSum += Mathf.GammaToLinearSpace(green / 255.0f);
                    blueLinearSum += Mathf.GammaToLinearSpace(blue / 255.0f);
                }
                else
                {
                    redByteSum += red;
                    greenByteSum += green;
                    blueByteSum += blue;
                }

                sampleCount++;
            }

            public bool TryGetAverage(out Color32 average)
            {
                average = new Color32(255, 255, 255, 255);
                if (sampleCount <= 0)
                    return false;

                if (!useLinearSpace)
                {
                    average = new Color32(
                        (byte)(redByteSum / sampleCount),
                        (byte)(greenByteSum / sampleCount),
                        (byte)(blueByteSum / sampleCount),
                        255);
                    return true;
                }

                average = (Color32)new Color(
                    (float)(redLinearSum / sampleCount),
                    (float)(greenLinearSum / sampleCount),
                    (float)(blueLinearSum / sampleCount),
                    1.0f);
                return true;
            }
        }

        /// <summary>
        /// Applies a Unity material Color property to a representative texture
        /// color. GetColor returns its sRGB-facing value, so decode the tint once
        /// before multiplying when the active project space is Linear.
        /// </summary>
        public static Color32 ApplyMaterialTint(
            Color32 averageTextureColor,
            Color materialTint,
            ColorSpace colorSpace)
        {
            if (colorSpace == ColorSpace.Linear)
                materialTint = materialTint.linear;

            Color average = averageTextureColor;
            return (Color32)new Color(
                average.r * materialTint.r,
                average.g * materialTint.g,
                average.b * materialTint.b,
                average.a * materialTint.a);
        }
    }
}
