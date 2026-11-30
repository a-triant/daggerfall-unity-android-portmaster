using System;
using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2.Editor
{
    public sealed class PortableRuntimeV2EnemyQueryOptimizationContractTests
    {
        private bool originalEnabled;

        [SetUp]
        public void SetUp()
        {
            originalEnabled = PortableRuntimeV2EnemyQueryOptimizations.DuplicatePlayerSightEnabled;
            PortableRuntimeV2EnemyQueryOptimizations.DuplicatePlayerSightEnabled = false;
        }

        [TearDown]
        public void TearDown()
        {
            PortableRuntimeV2EnemyQueryOptimizations.DuplicatePlayerSightEnabled = originalEnabled;
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ExactSameFixedUpdateReuseReturnsTheStockPrecheckResult(bool stockResult)
        {
            bool reusedResult;
            bool reused = PortableRuntimeV2EnemyQueryOptimizations.TryGetReusableDirectPlayerSightResult(
                true, true, true, true, false, stockResult, out reusedResult);

            Assert.IsTrue(reused);
            Assert.AreEqual(stockResult, reusedResult);
        }

        [TestCase(false, true, true, true, false)]
        [TestCase(true, false, true, true, false)]
        [TestCase(true, true, false, true, false)]
        [TestCase(true, true, true, false, false)]
        [TestCase(true, true, true, true, true)]
        public void ReuseFailsClosedWhenAnyEquivalenceGateChanges(
            bool enabled,
            bool hasSameFixedUpdatePrecheck,
            bool usesStockHandler,
            bool currentTargetIsPlayer,
            bool targetSearchOccurred)
        {
            bool reusedResult;
            Assert.IsFalse(PortableRuntimeV2EnemyQueryOptimizations.TryGetReusableDirectPlayerSightResult(
                enabled,
                hasSameFixedUpdatePrecheck,
                usesStockHandler,
                currentTargetIsPlayer,
                targetSearchOccurred,
                true,
                out reusedResult));
            Assert.IsFalse(reusedResult);
        }

        [Test]
        public void AAndRuntimeInitializationKeepTheCandidateDisabled()
        {
            Assert.IsFalse(PortableRuntimeV2EnemyQueryOptimizations.DuplicatePlayerSightEnabled);

            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            string source = File.ReadAllText(Path.Combine(
                projectRoot,
                "Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2EnemyQueryOptimizations.cs"));
            StringAssert.Contains("private static bool duplicatePlayerSightEnabled;", source);
            StringAssert.Contains("duplicatePlayerSightEnabled = false;", source);
        }

        [Test]
        public void CandidateIsLocalToFixedUpdateAndTargetSearchInvalidatesIt()
        {
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            string source = File.ReadAllText(Path.Combine(
                projectRoot,
                "Assets/Scripts/Game/EnemySenses.cs"));
            int fixedUpdateStart = source.IndexOf("void FixedUpdate()", StringComparison.Ordinal);
            int fixedUpdateEnd = source.IndexOf("#endregion", fixedUpdateStart, StringComparison.Ordinal);
            Assert.GreaterOrEqual(fixedUpdateStart, 0);
            Assert.Greater(fixedUpdateEnd, fixedUpdateStart);
            string fixedUpdate = source.Substring(fixedUpdateStart, fixedUpdateEnd - fixedUpdateStart);

            int localResult = fixedUpdate.IndexOf(
                "bool hasReusableDirectPlayerSightResult = false;", StringComparison.Ordinal);
            int stockHandlerGate = fixedUpdate.IndexOf(
                "CanSeeTargetHandler == CanSeeTarget", StringComparison.Ordinal);
            int directPrecheck = fixedUpdate.IndexOf(
                "playerInSight = CanSeeTargetHandler(player);", StringComparison.Ordinal);
            int searchInvalidation = fixedUpdate.IndexOf(
                "hasReusableDirectPlayerSightResult = false;", localResult + 1, StringComparison.Ordinal);
            int getTargets = fixedUpdate.IndexOf("GetTargets();", StringComparison.Ordinal);
            int reuseCall = fixedUpdate.IndexOf(
                "TryGetReusableDirectPlayerSightResult(", StringComparison.Ordinal);
            int actualRayRequirement = fixedUpdate.IndexOf(
                "lastStockCanSeeTargetIssuedPhysicsQuery", StringComparison.Ordinal);

            Assert.GreaterOrEqual(localResult, 0);
            Assert.GreaterOrEqual(directPrecheck, 0);
            Assert.Greater(directPrecheck, stockHandlerGate);
            Assert.Greater(searchInvalidation, localResult);
            Assert.Greater(getTargets, searchInvalidation);
            Assert.Greater(reuseCall, getTargets);
            Assert.Greater(reuseCall, stockHandlerGate);
            Assert.Greater(actualRayRequirement, directPrecheck);
        }

        [Test]
        public void SightQueryAttributionSeparatesDirectPrecheckFromTargetAcquisition()
        {
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            string source = File.ReadAllText(Path.Combine(
                projectRoot,
                "Assets/Scripts/Game/EnemySenses.cs"));

            StringAssert.Contains("directPlayerSightPrecheckInProgress = true;", source);
            StringAssert.Contains("lastStockCanSeeTargetIssuedPhysicsQuery = false;", source);
            StringAssert.Contains("PortableRuntimeV2EnemyPhysicsQueryReason.DirectPlayerSightPrecheck", source);
            StringAssert.Contains("PortableRuntimeV2EnemyPhysicsQueryReason.TargetAcquisitionCandidate", source);
            int queryCall = source.IndexOf("bool sightRayHit = Physics.Raycast(", StringComparison.Ordinal);
            int issuedFlag = source.IndexOf(
                "lastStockCanSeeTargetIssuedPhysicsQuery = true;", queryCall, StringComparison.Ordinal);
            Assert.GreaterOrEqual(queryCall, 0);
            Assert.Greater(issuedFlag, queryCall);
        }

        [Test]
        public void QueryAttributionUsesOnlyTheFrameWorkMeasuredWindow()
        {
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            string source = File.ReadAllText(Path.Combine(
                projectRoot,
                "Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2EnemyPhysicsQueryDiagnostics.cs"));
            int alignStart = source.IndexOf("public static void BeginFrameWorkAlignedCapture()", StringComparison.Ordinal);
            int recordStart = source.IndexOf("private static bool BeginRecord()", StringComparison.Ordinal);
            Assert.GreaterOrEqual(alignStart, 0);
            Assert.GreaterOrEqual(recordStart, 0);
            string record = source.Substring(recordStart);

            int frameworkGate = record.IndexOf(
                "if (!PortableRuntimeV2FrameWorkDiagnostics.IsMeasuring)", StringComparison.Ordinal);
            int registerActors = record.IndexOf("RegisterActors();", StringComparison.Ordinal);
            Assert.GreaterOrEqual(frameworkGate, 0);
            Assert.Greater(registerActors, frameworkGate);
            StringAssert.Contains("frameWorkAligned", source);
        }

        [Test]
        public void MissileQueriesAreAttributedOnlyWhenTheCasterOwnsAnEnemyMotor()
        {
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            string source = File.ReadAllText(Path.Combine(
                projectRoot,
                "Assets/Scripts/Game/DaggerfallMissile.cs"));
            StringAssert.Contains("GetEntityTargetInTouchRange(aimPosition, aimDirection, null)", source);
            StringAssert.Contains("GetComponent<EnemyMotor>()", source);
            StringAssert.Contains("PortableRuntimeV2EnemyPhysicsQuerySite.MissileTouchRangeSphere", source);
            StringAssert.Contains("PortableRuntimeV2EnemyPhysicsQuerySite.MissileAreaOfEffectOverlap", source);
            StringAssert.Contains("if (queryOwner != null)", source);
        }
    }
}
