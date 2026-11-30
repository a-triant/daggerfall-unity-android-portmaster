#if UNITY_EDITOR
using System.Collections.Generic;
using DaggerfallWorkshop;
using NUnit.Framework;
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2.Editor
{
    public class PortableRuntimeV2StageDR2AContractTests
    {
        [Test]
        public void EffectiveIdentityKeyIncludesArchiveRecordFrameAndVariant()
        {
            PortableRuntimeV2StageDSourceIdentity identity = new PortableRuntimeV2StageDSourceIdentity
            {
                TextureArchive = 85,
                TextureRecord = 6,
                Frame = 2,
                EffectiveVariantHash = 0x1234UL,
            };

            Assert.AreEqual(
                "archive=85:record=6:frame=2:variant=0x0000000000001234",
                PortableRuntimeV2StageDR2ARules.BuildIdentityKey(identity));
        }

        [Test]
        public void MipDimensionsAndAlignmentFollowFullChainRequirements()
        {
            Assert.AreEqual(46, PortableRuntimeV2StageDR2ARules.ExpectedMipDimension(92, 1));
            Assert.AreEqual(1, PortableRuntimeV2StageDR2ARules.ExpectedMipDimension(92, 7));
            Assert.AreEqual(64, PortableRuntimeV2StageDR2ARules.ComputeAlignmentQuantum(7));
            Assert.AreEqual(128, PortableRuntimeV2StageDR2ARules.AlignUp(92, 64));
        }

        [Test]
        public void MipDimensionValidationRejectsMissingOrMisorderedLevels()
        {
            List<PortableRuntimeV2StageDR2AMipDimension> valid = new List<PortableRuntimeV2StageDR2AMipDimension>
            {
                new PortableRuntimeV2StageDR2AMipDimension { Level = 0, Width = 8, Height = 4, TexelCount = 32 },
                new PortableRuntimeV2StageDR2AMipDimension { Level = 1, Width = 4, Height = 2, TexelCount = 8 },
                new PortableRuntimeV2StageDR2AMipDimension { Level = 2, Width = 2, Height = 1, TexelCount = 2 },
                new PortableRuntimeV2StageDR2AMipDimension { Level = 3, Width = 1, Height = 1, TexelCount = 1 },
            };
            Assert.IsTrue(PortableRuntimeV2StageDR2ARules.ValidateMipDimensions(8, 4, valid));
            valid[2].Level = 3;
            Assert.IsFalse(PortableRuntimeV2StageDR2ARules.ValidateMipDimensions(8, 4, valid));
        }

        [Test]
        public void TextureClassKeySeparatesDimensionMipAndSamplingState()
        {
            PortableRuntimeV2StageDR2ATextureIdentity point = MakeTexture(64, 32, 7, FilterMode.Point, TextureWrapMode.Repeat, true);
            PortableRuntimeV2StageDR2ATextureIdentity bilinear = MakeTexture(64, 32, 7, FilterMode.Bilinear, TextureWrapMode.Repeat, true);
            PortableRuntimeV2StageDR2ATextureIdentity linear = MakeTexture(64, 32, 7, FilterMode.Point, TextureWrapMode.Repeat, false);

            Assert.AreNotEqual(point.DimensionMipClassKey, bilinear.DimensionMipClassKey);
            Assert.AreNotEqual(point.DimensionMipClassKey, linear.DimensionMipClassKey);
        }

        [Test]
        public void StrictAtlasEstimatorHonorsMipmapAlignment()
        {
            List<PortableRuntimeV2StageDR2AAtlasShape> shapes = new List<PortableRuntimeV2StageDR2AAtlasShape>
            {
                new PortableRuntimeV2StageDR2AAtlasShape
                {
                    IdentityKey = "a",
                    Width = 92,
                    Height = 44,
                    RequiredOriginAlignmentX = 64,
                    RequiredOriginAlignmentY = 64,
                    MipmapCount = 7,
                },
                new PortableRuntimeV2StageDR2AAtlasShape
                {
                    IdentityKey = "b",
                    Width = 62,
                    Height = 52,
                    RequiredOriginAlignmentX = 32,
                    RequiredOriginAlignmentY = 32,
                    MipmapCount = 6,
                },
            };
            int dimension;
            int pageMipmapCount;
            long texels;
            string error;
            Assert.IsTrue(PortableRuntimeV2StageDR2ARules.TryEstimateAtlasDimension(
                shapes,
                false,
                0,
                2048,
                out dimension,
                out pageMipmapCount,
                out texels,
                out error));
            Assert.GreaterOrEqual(dimension, 128);
            Assert.AreEqual(7, pageMipmapCount);
            Assert.AreEqual(
                PortableRuntimeV2StageDR2ARules.ComputeMipChainTexels(dimension, pageMipmapCount),
                texels);
        }

[Test]
        public void AtlasEstimatorRejectsCellWiderThanCandidateAfterRowWrap()
        {
            List<PortableRuntimeV2StageDR2AAtlasShape> shapes = new List<PortableRuntimeV2StageDR2AAtlasShape>
            {
                new PortableRuntimeV2StageDR2AAtlasShape
                {
                    IdentityKey = "wide-a",
                    Width = 128,
                    Height = 16,
                    RequiredOriginAlignmentX = 1,
                    RequiredOriginAlignmentY = 1,
                    MipmapCount = 1,
                },
                new PortableRuntimeV2StageDR2AAtlasShape
                {
                    IdentityKey = "wide-b",
                    Width = 128,
                    Height = 16,
                    RequiredOriginAlignmentX = 1,
                    RequiredOriginAlignmentY = 1,
                    MipmapCount = 1,
                },
            };
            int dimension;
            int pageMipmapCount;
            long texels;
            string error;

            Assert.IsTrue(PortableRuntimeV2StageDR2ARules.TryEstimateAtlasDimension(
                shapes,
                false,
                0,
                256,
                out dimension,
                out pageMipmapCount,
                out texels,
                out error));
            Assert.AreEqual(128, dimension);
            Assert.AreEqual(1, pageMipmapCount);
        }


        [Test]
        public void GuardedAtlasEstimatorAddsExplicitGutter()
        {
            List<PortableRuntimeV2StageDR2AAtlasShape> shapes = new List<PortableRuntimeV2StageDR2AAtlasShape>
            {
                new PortableRuntimeV2StageDR2AAtlasShape
                {
                    IdentityKey = "a",
                    Width = 64,
                    Height = 64,
                    RequiredOriginAlignmentX = 1,
                    RequiredOriginAlignmentY = 1,
                    MipmapCount = 7,
                },
            };
            int strictDimension;
            int strictMips;
            long strictTexels;
            string strictError;
            int guardedDimension;
            int guardedMips;
            long guardedTexels;
            string guardedError;
            Assert.IsTrue(PortableRuntimeV2StageDR2ARules.TryEstimateAtlasDimension(
                shapes, false, 0, 2048, out strictDimension, out strictMips, out strictTexels, out strictError));
            Assert.IsTrue(PortableRuntimeV2StageDR2ARules.TryEstimateAtlasDimension(
                shapes, true, 4, 2048, out guardedDimension, out guardedMips, out guardedTexels, out guardedError));
            Assert.GreaterOrEqual(guardedDimension, strictDimension);
            Assert.AreEqual(strictMips, guardedMips);
            Assert.GreaterOrEqual(guardedTexels, strictTexels);
        }

        [Test]
        public void Etc2EstimateUsesFourByFourEightByteBlocks()
        {
            Assert.AreEqual(8L, PortableRuntimeV2StageDR2ARules.ComputeEtc2RgbBytes(4, 1));
            Assert.AreEqual(32L, PortableRuntimeV2StageDR2ARules.ComputeEtc2RgbBytes(8, 1));
        }

        [Test]
        public void EmptyAtlasIsAnExplicitZeroEntryEstimate()
        {
            int dimension;
            int pageMipmapCount;
            long texels;
            string error;
            Assert.IsTrue(PortableRuntimeV2StageDR2ARules.TryEstimateAtlasDimension(
                new List<PortableRuntimeV2StageDR2AAtlasShape>(),
                false,
                0,
                2048,
                out dimension,
                out pageMipmapCount,
                out texels,
                out error));
            Assert.AreEqual(0, dimension);
            Assert.AreEqual(0, pageMipmapCount);
            Assert.AreEqual(0L, texels);
        }

        private static PortableRuntimeV2StageDR2ATextureIdentity MakeTexture(
            int width,
            int height,
            int mipmapCount,
            FilterMode filter,
            TextureWrapMode wrap,
            bool srgb)
        {
            return new PortableRuntimeV2StageDR2ATextureIdentity
            {
                Width = width,
                Height = height,
                MipmapCount = mipmapCount,
                FilterMode = filter,
                WrapMode = wrap,
                IsSrgb = srgb,
            };
        }
    }
}
#endif
