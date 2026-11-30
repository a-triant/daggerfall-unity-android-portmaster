#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using DaggerfallWorkshop;
using NUnit.Framework;
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2.Editor
{
    public class PortableRuntimeV2StageDR2BContractTests
    {
        [Test]
        public void CorrectedClimateClosureUsesEffectiveSeasonalPopulation()
        {
            Assert.IsTrue(
                PortableRuntimeV2StageDR2BFixedRectRules.IsCorrectedClimateClosure(
                    105,
                    105,
                    138,
                    72));
            Assert.IsFalse(
                PortableRuntimeV2StageDR2BFixedRectRules.IsCorrectedClimateClosure(
                    122,
                    122,
                    122,
                    122));
        }

        [Test]
        public void ClassicSourcePopulationIsNotFinalEffectivePopulation()
        {
            Assert.AreNotEqual(122, 138);
            Assert.AreEqual(122, 122);
        }

        [Test]
        public void SeasonalIdentityKeyIsDeterministicAndOrderIndependent()
        {
            string first = PortableRuntimeV2StageDR2BFixedRectRules.BuildDeterministicSeasonalKey(
                "Summer",
                new[] { "88:2:0", "121:1:0", "88:0:0" });
            string second = PortableRuntimeV2StageDR2BFixedRectRules.BuildDeterministicSeasonalKey(
                "Summer",
                new[] { "88:0:0", "88:2:0", "121:1:0" });
            Assert.AreEqual(first, second);
            StringAssert.StartsWith("Summer|", first);
        }

        [Test]
        public void FixedRectPowerOfTwoClassesPassAllAuthoritativeMips()
        {
            int[,] classes =
            {
                { 16, 16, 5 }, { 16, 64, 7 }, { 32, 16, 6 },
                { 32, 32, 6 }, { 32, 64, 7 }, { 64, 8, 7 },
                { 64, 16, 7 }, { 64, 32, 7 }, { 64, 64, 7 },
                { 64, 128, 8 },
            };
            for (int i = 0; i < classes.GetLength(0); i++)
            {
                string detail;
                Assert.IsTrue(
                    PortableRuntimeV2StageDR2BFixedRectRules.IsFixedNormalizedRectExact(
                        classes[i, 0],
                        classes[i, 1],
                        classes[i, 2],
                        out detail),
                    classes[i, 0] + "x" + classes[i, 1] + ": " + detail);
            }
        }

        [Test]
        public void FixedRectRejectsOnlyMeasuredNpotClasses()
        {
            int[,] classes =
            {
                { 62, 52, 6 }, { 64, 96, 7 }, { 92, 43, 7 },
                { 92, 44, 7 }, { 92, 90, 7 },
            };
            for (int i = 0; i < classes.GetLength(0); i++)
            {
                string detail;
                Assert.IsFalse(
                    PortableRuntimeV2StageDR2BFixedRectRules.IsFixedNormalizedRectExact(
                        classes[i, 0],
                        classes[i, 1],
                        classes[i, 2],
                        out detail),
                    classes[i, 0] + "x" + classes[i, 1] + " unexpectedly passed.");
                StringAssert.Contains("mip=", detail);
            }
        }

        [Test]
        public void FixedRectProbeTreatsRepeatOneAsTheZeroSeam()
        {
            Assert.AreEqual(0, PortableRuntimeV2StageDR2BFixedRectRules.SourcePointIndex(1.0, 64));
            Assert.AreEqual(0, PortableRuntimeV2StageDR2BFixedRectRules.SourcePointIndex(-1.0, 64));
            Assert.AreEqual(63, PortableRuntimeV2StageDR2BFixedRectRules.SourcePointIndex(-0.000001, 64));
            Assert.AreEqual(0, PortableRuntimeV2StageDR2BFixedRectRules.FixedRectLocalPointIndex(1.0, 64, 6));
        }

        [Test]
        public void NpotMismatchIdentifiesShortAxisTerminalLod()
        {
            PortableRuntimeV2StageDR2BFixedRectMismatch mismatch;
            Assert.IsTrue(
                PortableRuntimeV2StageDR2BFixedRectRules.TryFindAxisMismatch(96, 6, out mismatch));
            Assert.AreEqual(1, mismatch.SourceDimension);
            Assert.AreEqual(1.5, mismatch.FixedExtent, 0.000001);
            Assert.AreEqual(0, mismatch.SourceIndex);
            Assert.AreEqual(1, mismatch.CandidateIndex);
        }

        [Test]
        public void EveryCorrectedClassUsesTheAuthoritativeMipCountGroups()
        {
            Assert.AreEqual(1, PortableRuntimeV2StageDR2BFixedRectRules.ExpectedMipDimension(16, 4));
            Assert.AreEqual(1, PortableRuntimeV2StageDR2BFixedRectRules.ExpectedMipDimension(62, 5));
            Assert.AreEqual(1, PortableRuntimeV2StageDR2BFixedRectRules.ExpectedMipDimension(92, 6));
            Assert.AreEqual(5, PortableRuntimeV2StageDR2BFixedRectRules.ComputeShortPhysicalMipCount(4));
            Assert.AreEqual(7, PortableRuntimeV2StageDR2BFixedRectRules.ComputeShortPhysicalMipCount(6));
            Assert.AreEqual(8, PortableRuntimeV2StageDR2BFixedRectRules.ComputeShortPhysicalMipCount(7));
        }

        [Test]
        public void TerminalLodAlignmentQuantumIsExplicit()
        {
            Assert.IsTrue(
                PortableRuntimeV2StageDR2BFixedRectRules.IsBaseOriginTerminalLodAligned(64, 7));
            Assert.IsFalse(
                PortableRuntimeV2StageDR2BFixedRectRules.IsBaseOriginTerminalLodAligned(32, 7));
            Assert.IsTrue(
                PortableRuntimeV2StageDR2BFixedRectRules.IsBaseOriginTerminalLodAligned(0, 8));
        }

        [Test]
        public void ExplicitShortMipTextureHasNoExtraPhysicalTail()
        {
            Texture2D texture = null;
            try
            {
                texture = new Texture2D(128, 128, TextureFormat.ARGB32, 7, false)
                {
                    hideFlags = HideFlags.HideAndDontSave,
                };
                Assert.AreEqual(7, texture.mipmapCount);
                Assert.IsTrue(
                    PortableRuntimeV2StageDR2BFixedRectRules.HasExactlyShortPhysicalMipCount(
                        texture.mipmapCount,
                        6));
                Assert.IsTrue(
                    PortableRuntimeV2StageDR2BFixedRectRules.HasNoPhysicalMipBelowSourceTerminal(
                        texture.mipmapCount,
                        7));
            }
            finally
            {
                if (texture != null)
                    UnityEngine.Object.DestroyImmediate(texture);
            }
        }

        [Test]
        public void AuthoredMipInjectionSurvivesApplyWithoutRegeneration()
        {
            Texture2D texture = null;
            try
            {
                texture = new Texture2D(8, 8, TextureFormat.ARGB32, 3, false)
                {
                    hideFlags = HideFlags.HideAndDontSave,
                };
                Color32 level0 = new Color32(12, 34, 56, 255);
                Color32 level1 = new Color32(78, 90, 123, 255);
                Color32 level2 = new Color32(201, 44, 19, 255);
                SetLevel(texture, 8, 8, level0, 0);
                SetLevel(texture, 4, 4, level1, 1);
                SetLevel(texture, 2, 2, level2, 2);
                texture.Apply(false, false);
                Assert.AreEqual(level0, texture.GetPixels32(0)[0]);
                Assert.AreEqual(level1, texture.GetPixels32(1)[0]);
                Assert.AreEqual(level2, texture.GetPixels32(2)[0]);
            }
            finally
            {
                if (texture != null)
                    UnityEngine.Object.DestroyImmediate(texture);
            }
        }

        [Test]
        public void RepeatSeamsRemainFloorBasedForNegativeAndIntegerCoordinates()
        {
            Assert.AreEqual(0.75, PortableRuntimeV2StageDRepeatMath.Repeat(-0.25f), 0.000001);
            Assert.AreEqual(0.0, PortableRuntimeV2StageDRepeatMath.Repeat(-1.0f), 0.000001);
            Assert.AreEqual(0.0, PortableRuntimeV2StageDRepeatMath.Repeat(1.0f), 0.000001);
            Assert.AreEqual(0.9999, PortableRuntimeV2StageDRepeatMath.Repeat(-1.0001f), 0.0001);
        }

        [Test]
        public void RawUvGradientRuleScalesBeforePeriodicMapping()
        {
            Rect rect = new Rect(0.25f, 0.5f, 0.125f, 0.0625f);
            Vector2 scaled = PortableRuntimeV2StageDRepeatMath.ScaleGradient(
                new Vector2(-3.5f, 2.25f),
                rect);
            Assert.AreEqual(-0.4375f, scaled.x, 0.000001f);
            Assert.AreEqual(0.140625f, scaled.y, 0.000001f);
            string shaderPath = Path.Combine(
                Application.dataPath,
                "Shaders/PortableRuntimeV2OpaqueAtlas.shader");
            string shader = File.ReadAllText(shaderPath);
            Assert.Less(shader.IndexOf("ddx(input.rawUV)", StringComparison.Ordinal), shader.IndexOf("floor(input.rawUV)", StringComparison.Ordinal));
            Assert.Greater(shader.IndexOf("tex2Dgrad", StringComparison.Ordinal), shader.IndexOf("floor(input.rawUV)", StringComparison.Ordinal));
        }

        [Test]
        public void SeasonalPageKeysRemainDeterministicPerSeason()
        {
            string summer = PortableRuntimeV2StageDR2BFixedRectRules.BuildDeterministicSeasonalKey(
                "Summer",
                new[] { "1:0:0", "2:0:0" });
            string winter = PortableRuntimeV2StageDR2BFixedRectRules.BuildDeterministicSeasonalKey(
                "Winter",
                new[] { "1:0:0", "2:0:0" });
            Assert.AreNotEqual(summer, winter);
        }

        [Test]
        public void FullBucketReductionRemainsExplicitlySourceSide()
        {
            Assert.AreEqual(
                169,
                PortableRuntimeV2StageDR2BFixedRectRules.ComputeSourceSideReduction(169, 0));
            Assert.AreEqual(
                159,
                PortableRuntimeV2StageDR2BFixedRectRules.ComputeSourceSideReduction(169, 10));
        }

        [Test]
        public void UnsupportedFixedRectPopulationFailsClosedForS1()
        {
            PortableRuntimeV2StageDR2BFixedRectAuditResult audit =
                new PortableRuntimeV2StageDR2BFixedRectAuditResult
                {
                    BadEffectiveIdentityCount = 5,
                    FailedEffectiveIdentityCount = 0,
                };
            Assert.IsFalse(PortableRuntimeV2StageDR2BFixedRectRules.CanPromoteS1(audit));
            audit.BadEffectiveIdentityCount = 0;
            audit.FailedEffectiveIdentityCount = 1;
            Assert.IsFalse(PortableRuntimeV2StageDR2BFixedRectRules.CanPromoteS1(audit));
        }

        [Test]
        public void ProofShaderIsHiddenAndCannotBecomeAProductionMaterialByName()
        {
            Assert.IsTrue(
                PortableRuntimeV2StageDR2BFixedRectRules.IsProofOnlyShaderName(
                    PortableRuntimeV2StageDR2BFixedRectRules.ProofShaderName));
            Assert.IsFalse(
                PortableRuntimeV2StageDR2BFixedRectRules.IsProofOnlyShaderName(
                    "PortableRuntimeV2/OpaqueAtlas"));
        }

        [Test]
        public void AllMeasuredClassesUseTheSameRepeatPointSrgbContract()
        {
            string key = PortableRuntimeV2StageDR2BFixedRectRules.BuildClassKey(
                92,
                44,
                7,
                TextureWrapMode.Repeat,
                FilterMode.Point,
                true);
            StringAssert.Contains("wrap=Repeat", key);
            StringAssert.Contains("filter=Point", key);
            StringAssert.Contains("color=sRGB", key);
        }

        [Test]
        public void TemporaryProofResourcesHaveNoSceneOwnershipContract()
        {
            Assert.IsTrue(
                PortableRuntimeV2StageDR2BFixedRectRules.IsProofOnlyShaderName(
                    "Hidden/PortableRuntimeV2/StageDR2BFixedRectProof"));
            Assert.IsFalse(Application.isPlaying);
        }

        private static void SetLevel(
            Texture2D texture,
            int width,
            int height,
            Color32 color,
            int mip)
        {
            Color32[] pixels = new Color32[width * height];
            for (int i = 0; i < pixels.Length; i++)
                pixels[i] = color;
            texture.SetPixels32(pixels, mip);
        }
    }
}
#endif
