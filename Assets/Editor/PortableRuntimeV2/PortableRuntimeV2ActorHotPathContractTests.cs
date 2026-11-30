using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using DaggerfallWorkshop.Game;

namespace DaggerfallWorkshop.PortableRuntimeV2.Editor
{
    public sealed class PortableRuntimeV2ActorHotPathContractTests
    {
        private bool originalEnabled;

        [SetUp]
        public void SetUp()
        {
            originalEnabled = PortableRuntimeV2ActorHotPathOptimizations.Enabled;
        }

        [TearDown]
        public void TearDown()
        {
            PortableRuntimeV2ActorHotPathOptimizations.Enabled = originalEnabled;
        }

        [TestCase(0f, 1f)]
        [TestCase(0.999f, 1f)]
        [TestCase(1f, 1f)]
        [TestCase(1.001f, 1f)]
        [TestCase(float.PositiveInfinity, float.PositiveInfinity)]
        [TestCase(float.NaN, 1f)]
        [TestCase(1f, float.NaN)]
        public void HearingEarlyOutMatchesTheStockStrictRangePredicate(
            float distanceToTarget,
            float maximumHearingDistance)
        {
            bool stockWithinRange = distanceToTarget < maximumHearingDistance;

            PortableRuntimeV2ActorHotPathOptimizations.Enabled = true;
            bool optimizedWithinRange = PortableRuntimeV2ActorHotPathOptimizations
                .IsWithinHearingRange(distanceToTarget, maximumHearingDistance);
            bool shouldSkipRay = PortableRuntimeV2ActorHotPathOptimizations
                .ShouldSkipHearingRaycast(true, optimizedWithinRange);

            Assert.AreEqual(stockWithinRange, optimizedWithinRange);
            Assert.AreEqual(!stockWithinRange, shouldSkipRay);
        }

        [Test]
        public void DisabledOptimizationNeverSkipsTheStockHearingRay()
        {
            PortableRuntimeV2ActorHotPathOptimizations.Enabled = false;

            Assert.IsFalse(PortableRuntimeV2ActorHotPathOptimizations
                .ShouldSkipHearingRaycast(false, false));
            Assert.IsFalse(PortableRuntimeV2ActorHotPathOptimizations
                .ShouldSkipHearingRaycast(false, false));
        }

        [Test]
        public void MobilePersonObstacleMaskMatchesStockForEveryUnityLayer()
        {
            string[] ignoredLayerNames = DFULayerMasks.CorporealIgnoredLayers;
            for (int actorLayer = 0; actorLayer < 32; actorLayer++)
            {
                string[] stockLayerNames = new string[ignoredLayerNames.Length + 1];
                Array.Copy(ignoredLayerNames, stockLayerNames, ignoredLayerNames.Length);
                stockLayerNames[stockLayerNames.Length - 1] = LayerMask.LayerToName(actorLayer);
                int expected = ~LayerMask.GetMask(stockLayerNames);

                Assert.AreEqual(
                    expected,
                    PortableRuntimeV2ActorHotPathOptimizations
                        .GetMobilePersonObstacleMask(actorLayer),
                    "Layer " + actorLayer);
            }
        }

        [Test]
        public void MobilePersonMaskHonorsTheCurrentPublicIgnoredLayerNames()
        {
            string[] ignoredLayerNames = DFULayerMasks.CorporealIgnoredLayers;
            string[] originalNames = (string[])ignoredLayerNames.Clone();
            try
            {
                int playerLayer = LayerMask.NameToLayer("Player");
                if (playerLayer < 0)
                    Assert.Ignore("The project does not define a Player layer.");

                ignoredLayerNames[0] = "Player";
                string[] stockLayerNames = new string[ignoredLayerNames.Length + 1];
                Array.Copy(ignoredLayerNames, stockLayerNames, ignoredLayerNames.Length);
                stockLayerNames[stockLayerNames.Length - 1] = LayerMask.LayerToName(0);

                Assert.AreEqual(
                    ~LayerMask.GetMask(stockLayerNames),
                    PortableRuntimeV2ActorHotPathOptimizations
                        .GetMobilePersonObstacleMask(0));
            }
            finally
            {
                Array.Copy(originalNames, ignoredLayerNames, originalNames.Length);
            }
        }

        [Test]
        public void SourcePlacesTheHearingGuardBeforeEveryRaycastAndKeepsTheFinalPredicate()
        {
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            string source = File.ReadAllText(Path.Combine(
                projectRoot,
                "Assets/Scripts/Game/EnemySenses.cs"));
            int methodStart = source.IndexOf("bool CanHearTarget()", StringComparison.Ordinal);
            Assert.GreaterOrEqual(methodStart, 0);
            int methodEnd = source.IndexOf("#endregion", methodStart, StringComparison.Ordinal);
            Assert.Greater(methodEnd, methodStart);
            string method = source.Substring(methodStart, methodEnd - methodStart);

            int rangePredicate = method.IndexOf(
                "IsWithinHearingRange(distanceToTarget, maximumHearingDistance)",
                StringComparison.Ordinal);
            int earlyOut = method.IndexOf(
                "ShouldSkipHearingRaycast(useHotPathOptimization, withinHearingRange)",
                StringComparison.Ordinal);
            int rayCounter = method.IndexOf("RecordOperation(", StringComparison.Ordinal);
            int raycast = method.IndexOf("Physics.Raycast(", StringComparison.Ordinal);

            Assert.GreaterOrEqual(rangePredicate, 0);
            Assert.GreaterOrEqual(earlyOut, 0);
            Assert.Greater(earlyOut, rangePredicate);
            Assert.Greater(rayCounter, earlyOut);
            Assert.Greater(raycast, rayCounter);
            StringAssert.Contains("return useHotPathOptimization", method);
            StringAssert.Contains(
                "distanceToTarget < (HearingRadius * hearingScale) + mobile.Enemy.HearingModifier",
                method);
        }

        [Test]
        public void SourceKeepsTheOriginalMobileMaskAsTheDisabledAPath()
        {
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            string source = File.ReadAllText(Path.Combine(
                projectRoot,
                "Assets/Scripts/Game/MobilePersonMotor.cs"));
            int methodStart = source.IndexOf("bool IsDirectionClear(", StringComparison.Ordinal);
            Assert.GreaterOrEqual(methodStart, 0);
            int methodEnd = source.IndexOf("void SetTargetPosition()", methodStart, StringComparison.Ordinal);
            Assert.Greater(methodEnd, methodStart);
            string method = source.Substring(methodStart, methodEnd - methodStart);

            StringAssert.Contains(
                "PortableRuntimeV2ActorHotPathOptimizations.Enabled",
                method);
            StringAssert.Contains(".Append(LayerMask.LayerToName(mobileAsset.gameObject.layer))", method);
            StringAssert.Contains(".ToArray());", method);
        }
    }
}
