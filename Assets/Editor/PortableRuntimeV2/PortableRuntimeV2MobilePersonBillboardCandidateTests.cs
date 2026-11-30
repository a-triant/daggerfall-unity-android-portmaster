using System;
using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2.Editor
{
    public sealed class PortableRuntimeV2MobilePersonBillboardCandidateTests
    {
        [TestCase(false, true)]
        [TestCase(true, false)]
        public void CandidateDisabledOrMovingKeepsStockOrientationPath(
            bool candidateEnabled,
            bool isIdle)
        {
            bool requiresRefresh;

            Assert.IsFalse(PortableRuntimeV2MobilePersonBillboardOptimization
                .TryGetIdleOrientationFastPath(candidateEnabled, isIdle, 4, out requiresRefresh));
            Assert.IsFalse(requiresRefresh);
        }

        [TestCase(-1)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        [TestCase(5)]
        [TestCase(6)]
        [TestCase(7)]
        public void EnteringIdleFromAnyOtherOrientationRequiresOneRefresh(int lastOrientation)
        {
            bool requiresRefresh;

            Assert.IsTrue(PortableRuntimeV2MobilePersonBillboardOptimization
                .TryGetIdleOrientationFastPath(true, true, lastOrientation, out requiresRefresh));
            Assert.IsTrue(requiresRefresh);
        }

        [Test]
        public void AlreadyCorrectIdleOrientationSkipsRepeatedRefresh()
        {
            bool requiresRefresh;

            Assert.IsTrue(PortableRuntimeV2MobilePersonBillboardOptimization
                .TryGetIdleOrientationFastPath(true, true, 0, out requiresRefresh));
            Assert.IsFalse(requiresRefresh);
        }

        [Test]
        public void StockIdleRecordsAreSingleOrientationAndAnimationStillAdvances()
        {
            string source = ReadProjectSource("Assets/Scripts/Internal/MobilePersonBillboard.cs");
            string idleAnims = ExtractSection(source,
                "static MobileAnimation[] IdleAnims = new MobileAnimation[]",
                "};");
            string guardIdleAnims = ExtractSection(source,
                "static MobileAnimation[] IdleAnimsGuard = new MobileAnimation[]",
                "};");

            Assert.AreEqual(1, CountOccurrences(idleAnims, "new MobileAnimation()"));
            StringAssert.Contains("Record = 5", idleAnims);
            Assert.AreEqual(1, CountOccurrences(guardIdleAnims, "new MobileAnimation()"));
            StringAssert.Contains("Record = 15", guardIdleAnims);

            string update = ExtractSection(source, "private void Update()", "#endregion");
            int orientationUpdate = update.IndexOf("UpdateOrientation();", StringComparison.Ordinal);
            int animationTimer = update.IndexOf("animTimer += Time.deltaTime;", StringComparison.Ordinal);
            int frameAdvance = update.IndexOf("if (++currentFrame >= stateAnims[0].NumFrames)", StringComparison.Ordinal);
            Assert.GreaterOrEqual(orientationUpdate, 0);
            Assert.Greater(animationTimer, orientationUpdate);
            Assert.Greater(frameAdvance, animationTimer);
        }

        [Test]
        public void IdleRefreshRemainsClampedToOrientationZeroAndMovingMathRemainsStock()
        {
            string source = ReadProjectSource("Assets/Scripts/Internal/MobilePersonBillboard.cs");
            string updatePerson = ExtractSection(source,
                "private void UpdatePerson(int orientation)",
                "private MobileAnimation[] GetStateAnims");
            string updateOrientation = ExtractSection(source,
                "private void UpdateOrientation()",
                "private void UpdatePerson(int orientation)");

            StringAssert.Contains("if (currentAnimState == AnimStates.Idle && orientation != 0)", updatePerson);
            StringAssert.Contains("orientation = 0;", updatePerson);
            StringAssert.Contains("Vector3.Normalize(", updateOrientation);
            StringAssert.Contains("Vector3.Angle(dir, parentForward)", updateOrientation);
            StringAssert.Contains("PortableRuntimeV2MobilePersonBillboardOptimization.TryGetIdleOrientationFastPath(",
                updateOrientation);
            int fastPathStart = updateOrientation.IndexOf(
                "PortableRuntimeV2MobilePersonBillboardOptimization.TryGetIdleOrientationFastPath(",
                StringComparison.Ordinal);
            int fastPathReturn = updateOrientation.IndexOf("return;", fastPathStart, StringComparison.Ordinal);
            Assert.Less(
                fastPathReturn,
                updateOrientation.IndexOf("Vector3.Normalize(", StringComparison.Ordinal));
        }

        [Test]
        public void ExercisedCandidateRunsMatchedBracketEvenWhenItsSourceScopeIsBelowNoise()
        {
            string source = ReadProjectSource(
                "Assets/Editor/PortableRuntimeV2/PortableRuntimeV2MobilePersonCityBenchmark.cs");
            int attributionStart = source.IndexOf(
                "case \"FIXED_COHORT_STOCK_ATTRIBUTION\":",
                StringComparison.Ordinal);
            Assert.GreaterOrEqual(attributionStart, 0);
            int candidateStart = source.IndexOf(
                "case \"FIXED_COHORT_IDLE_ORIENTATION_A1\":",
                attributionStart,
                StringComparison.Ordinal);
            Assert.Greater(candidateStart, attributionStart);

            string attributionStep = source.Substring(attributionStart, candidateStart - attributionStart);
            StringAssert.Contains("if (stockIdleCalls == 0)", attributionStep);
            StringAssert.DoesNotContain(
                "candidateIdleSourceWorkMsPerFrame <= stockNoiseSpreadMs",
                attributionStep);
            StringAssert.Contains("FIXED_COHORT_IDLE_ORIENTATION_A1", attributionStep);
        }

        private static string ReadProjectSource(string relativePath)
        {
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            return File.ReadAllText(Path.Combine(projectRoot, relativePath));
        }

        private static string ExtractSection(string source, string startToken, string endToken)
        {
            int start = source.IndexOf(startToken, StringComparison.Ordinal);
            Assert.GreaterOrEqual(start, 0, "Missing source token: " + startToken);
            int end = source.IndexOf(endToken, start + startToken.Length, StringComparison.Ordinal);
            Assert.Greater(end, start, "Missing source boundary: " + endToken);
            return source.Substring(start, end - start);
        }

        private static int CountOccurrences(string source, string token)
        {
            int count = 0;
            int position = 0;
            while ((position = source.IndexOf(token, position, StringComparison.Ordinal)) >= 0)
            {
                count++;
                position += token.Length;
            }
            return count;
        }
    }
}
