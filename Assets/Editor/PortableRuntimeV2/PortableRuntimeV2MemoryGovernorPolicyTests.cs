using DaggerfallWorkshop.PortableRuntimeV2;
using NUnit.Framework;
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2.Editor
{
    /// <summary>
    /// Pure-logic checks for the earlier revision device-class prune policy, the
    /// routine mesh-cache rule, the texture byte estimator and the billboard
    /// atlas probe. No scene, no device, no I/O.
    ///
    /// ComputeThresholds works in kilobytes, so the threshold cases use Kb;
    /// the texture estimator works in bytes, so those cases use BytesPerMb.
    /// </summary>
    public sealed class PortableRuntimeV2MemoryGovernorPolicyTests
    {
        private const long Kb = 1024L;
        private const long BytesPerMb = 1024L * 1024L;

        [Test]
        public void LargeDeviceUsesRelaxedPruneAndTrim()
        {
            long prune;
            long trim;
            bool large;
            PortableRuntimeV2MemoryGovernorPolicy.ComputeThresholds(1900 * Kb, out prune, out trim, out large);
            Assert.IsTrue(large);
            Assert.AreEqual(1235 * Kb, prune, "65 percent of 1900 MB");
            Assert.AreEqual(1425 * Kb, trim, "75 percent of 1900 MB");
        }

        [Test]
        public void SmallDeviceKeepsExistingConservativeLadder()
        {
            long prune;
            long trim;
            bool large;
            PortableRuntimeV2MemoryGovernorPolicy.ComputeThresholds(872 * Kb, out prune, out trim, out large);
            Assert.IsFalse(large);
            Assert.AreEqual(500 * Kb, prune, "45 percent of 872 MB floors to 500 MB");
            Assert.AreEqual(650 * Kb, trim, "55 percent of 872 MB floors to 650 MB");
        }

        [Test]
        public void GigabyteDeviceIsSmallClass()
        {
            long prune;
            long trim;
            bool large;
            PortableRuntimeV2MemoryGovernorPolicy.ComputeThresholds(1024 * Kb, out prune, out trim, out large);
            Assert.IsFalse(large);
            Assert.AreEqual(500 * Kb, prune);
            Assert.AreEqual(650 * Kb, trim);
        }

        [Test]
        public void HugeDeviceClampsToCaps()
        {
            long prune;
            long trim;
            bool large;
            PortableRuntimeV2MemoryGovernorPolicy.ComputeThresholds(4096 * Kb, out prune, out trim, out large);
            Assert.IsTrue(large);
            Assert.AreEqual(1300 * Kb, prune);
            Assert.AreEqual(1500 * Kb, trim);
        }

        [Test]
        public void UnknownMemTotalFallsBackToSmallClass()
        {
            long prune;
            long trim;
            bool large;
            PortableRuntimeV2MemoryGovernorPolicy.ComputeThresholds(0, out prune, out trim, out large);
            Assert.IsFalse(large);
            Assert.AreEqual(500 * Kb, prune);
            Assert.AreEqual(650 * Kb, trim);
        }

        [Test]
        public void PruneThresholdNeverExceedsTrim()
        {
            for (int megabytes = 256; megabytes <= 8192; megabytes += 128)
            {
                long prune;
                long trim;
                bool large;
                PortableRuntimeV2MemoryGovernorPolicy.ComputeThresholds(megabytes * Kb, out prune, out trim, out large);
                Assert.Greater(prune, 0, "prune must be positive at " + megabytes + " MB");
                Assert.LessOrEqual(prune, trim, "prune must not exceed trim at " + megabytes + " MB");
            }
        }

        [Test]
        public void BillboardSizingReturnsMaximumForEmptyInputs()
        {
            // Empty inputs cannot be sized; the stock maximum is returned even
            // though the sizer is enabled by default.
            Assert.AreEqual(2048, PortableRuntimeV2BillboardAtlasSizing.ResolveAtlasSize(null, 4, 2048));
            Assert.AreEqual(2048, PortableRuntimeV2BillboardAtlasSizing.ResolveAtlasSize(new Texture2D[0], 4, 2048));
            Assert.AreEqual(4096, PortableRuntimeV2BillboardAtlasSizing.ResolveAtlasSize(null, 4, 4096));
        }

        [Test]
        public void TextureEstimateCountsTheMipChain()
        {
            Assert.AreEqual(4 * BytesPerMb, PortableRuntimeV2TextureByteEstimator.EstimateBytes(1024, 1024, 32.0, 1));
            Assert.AreEqual(5592404L, PortableRuntimeV2TextureByteEstimator.EstimateBytes(1024, 1024, 32.0, 11));
            Assert.AreEqual(0L, PortableRuntimeV2TextureByteEstimator.EstimateBytes(0, 1024, 32.0, 1));
        }

        [Test]
        public void TextureBucketsSplitAtOneFourAndSixteenMegabytes()
        {
            var buckets = new PortableRuntimeV2TextureByteEstimator.Buckets();
            buckets.Add(512 * 1024);
            buckets.Add(2 * BytesPerMb);
            buckets.Add(8 * BytesPerMb);
            buckets.Add(32 * BytesPerMb);
            Assert.AreEqual(1, buckets.Small);
            Assert.AreEqual(1, buckets.OneToFour);
            Assert.AreEqual(1, buckets.FourToSixteen);
            Assert.AreEqual(1, buckets.Large);
            Assert.AreEqual(42 * BytesPerMb + 512 * 1024, buckets.TotalBytes);
        }

        [Test]
        public void BillboardAreaSideRoundsUpToPowerOfTwo()
        {
            Assert.AreEqual(16, PortableRuntimeV2BillboardAtlasSizing.SmallestPowerOfTwo(0));
            Assert.AreEqual(512, PortableRuntimeV2BillboardAtlasSizing.SmallestPowerOfTwo(512L * 512L));
            Assert.AreEqual(1024, PortableRuntimeV2BillboardAtlasSizing.SmallestPowerOfTwo(512L * 512L + 1));
            Assert.AreEqual(4096, PortableRuntimeV2BillboardAtlasSizing.SmallestPowerOfTwo(4096L * 4096L * 4));
        }

        [Test]
        public void BillboardSizerDefaultsOnAndProbeIsOff()
        {
            Assert.IsTrue(PortableRuntimeV2BillboardAtlasSizing.DefaultEnabled);
            Assert.IsFalse(PortableRuntimeV2BillboardAtlasSizing.ProbeEnabled);
        }
    }
}
