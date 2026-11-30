#if UNITY_EDITOR
using System.Diagnostics;
using NUnit.Framework;

using DaggerfallWorkshop.PortableRuntimeV2;

namespace DaggerfallWorkshop.PortableRuntimeV2.Editor
{
    public sealed class PortableRuntimeV2SourceTimingsContractTests
    {
        [SetUp]
        public void SetUp()
        {
            PortableRuntimeV2SourceTimings.ResetForTests();
        }

        [TearDown]
        public void TearDown()
        {
            PortableRuntimeV2SourceTimings.ResetForTests();
        }

        [Test]
        public void SourceTimingCompileGateIsExplicit()
        {
            Assert.AreEqual(
                "PORTABLE_RUNTIME_V2_SOURCE_TIMINGS",
                PortableRuntimeV2SourceTimings.CompileDefine);
#if PORTABLE_RUNTIME_V2_SOURCE_TIMINGS
            Assert.IsTrue(PortableRuntimeV2SourceTimings.CompileGateEnabled);
#else
            Assert.IsFalse(PortableRuntimeV2SourceTimings.CompileGateEnabled);
#endif
        }

        [Test]
        public void DisabledOrNotCapturingPathDoesNotAccumulate()
        {
            PortableRuntimeV2SourceTimingScope scope =
                PortableRuntimeV2SourceTimings.BeginScope(
                    PortableRuntimeV2SourceTimingBucket.Coordinator);
            PortableRuntimeV2SourceTimings.Count(
                PortableRuntimeV2SourceTimingCounter.StreamingWorldSteadyUpdateCalls);
            scope.Dispose();

            Assert.AreEqual(
                0L,
                PortableRuntimeV2SourceTimings.GetBucketSnapshot(
                    PortableRuntimeV2SourceTimingBucket.Coordinator).Calls);
            Assert.AreEqual(
                0L,
                PortableRuntimeV2SourceTimings.GetCounterCount(
                    PortableRuntimeV2SourceTimingCounter.StreamingWorldSteadyUpdateCalls));
        }

        [Test]
        public void AggregateMathUsesFixedTicksAndSafeZeroDenominators()
        {
            Assert.AreEqual(
                1000.0,
                PortableRuntimeV2SourceTimings.TicksToMilliseconds(Stopwatch.Frequency),
                0.0001);
            Assert.AreEqual(
                200.0,
                PortableRuntimeV2SourceTimings.ComputeMillisecondsPerSecond(
                    Stopwatch.Frequency,
                    5.0),
                0.0001);
            Assert.AreEqual(
                500.0,
                PortableRuntimeV2SourceTimings.ComputeAverageMilliseconds(
                    Stopwatch.Frequency,
                    2),
                0.0001);
            Assert.AreEqual(
                25.0,
                PortableRuntimeV2SourceTimings.ComputeSharePercent(1, 4),
                0.0001);
            Assert.AreEqual(
                0.0,
                PortableRuntimeV2SourceTimings.ComputeSharePercent(1, 0));
        }

        [Test]
        public void NestedScopesAreIgnoredAndUnbalancedScopeDoesNotCorruptState()
        {
            Assert.IsTrue(PortableRuntimeV2SourceTimings.BeginCaptureForTests());
            PortableRuntimeV2SourceTimingScope outer =
                PortableRuntimeV2SourceTimings.BeginScope(
                    PortableRuntimeV2SourceTimingBucket.Coordinator);
            PortableRuntimeV2SourceTimingScope inner =
                PortableRuntimeV2SourceTimings.BeginScope(
                    PortableRuntimeV2SourceTimingBucket.InputUi);
            inner.Dispose();
            outer.Dispose();

            PortableRuntimeV2SourceTimingBucketSnapshot coordinator =
                PortableRuntimeV2SourceTimings.GetBucketSnapshot(
                    PortableRuntimeV2SourceTimingBucket.Coordinator);
            PortableRuntimeV2SourceTimingBucketSnapshot inputUi =
                PortableRuntimeV2SourceTimings.GetBucketSnapshot(
                    PortableRuntimeV2SourceTimingBucket.InputUi);
            Assert.AreEqual(1L, coordinator.Calls);
            Assert.AreEqual(0L, inputUi.Calls);

            // A scope that is intentionally left undisposed blocks only the
            // subsequent nested scope; reset remains a safe session boundary.
            PortableRuntimeV2SourceTimingScope unbalanced =
                PortableRuntimeV2SourceTimings.BeginScope(
                    PortableRuntimeV2SourceTimingBucket.PlayerPhysics);
            PortableRuntimeV2SourceTimingScope blocked =
                PortableRuntimeV2SourceTimings.BeginScope(
                    PortableRuntimeV2SourceTimingBucket.EntitiesAiEffects);
            blocked.Dispose();
            unbalanced.Dispose();
            Assert.AreEqual(
                1L,
                PortableRuntimeV2SourceTimings.GetBucketSnapshot(
                    PortableRuntimeV2SourceTimingBucket.PlayerPhysics).Calls);
        }

        [Test]
        public void CompletionIsTerminalAndEmitsOneSummary()
        {
            Assert.IsTrue(PortableRuntimeV2SourceTimings.BeginCaptureForTests());
            PortableRuntimeV2SourceTimings.RecordElapsedTicksForTests(
                PortableRuntimeV2SourceTimingBucket.GpsWorld,
                Stopwatch.Frequency);
            PortableRuntimeV2SourceTimings.ForceCompleteForTests();

            Assert.AreEqual(
                PortableRuntimeV2SourceTimingCaptureState.Complete,
                PortableRuntimeV2SourceTimings.State);
            Assert.AreEqual(1, PortableRuntimeV2SourceTimings.SummaryEmissionCount);
            Assert.IsFalse(PortableRuntimeV2SourceTimings.IsCapturing);

            PortableRuntimeV2SourceTimingScope afterCompletion =
                PortableRuntimeV2SourceTimings.BeginScope(
                    PortableRuntimeV2SourceTimingBucket.GpsWorld);
            PortableRuntimeV2SourceTimings.Count(
                PortableRuntimeV2SourceTimingCounter.PlayerGpsNearbyRefreshCalls);
            afterCompletion.Dispose();
            PortableRuntimeV2SourceTimings.ForceCompleteForTests();

            Assert.AreEqual(1, PortableRuntimeV2SourceTimings.SummaryEmissionCount);
            Assert.AreEqual(
                1L,
                PortableRuntimeV2SourceTimings.GetBucketSnapshot(
                    PortableRuntimeV2SourceTimingBucket.GpsWorld).Calls);
            Assert.AreEqual(
                0L,
                PortableRuntimeV2SourceTimings.GetCounterCount(
                    PortableRuntimeV2SourceTimingCounter.PlayerGpsNearbyRefreshCalls));
        }

        [Test]
        public void FixedStorageAndResetDoNotRetainPreviousSessionTotals()
        {
            Assert.AreEqual(8, PortableRuntimeV2SourceTimings.BucketCount);
            Assert.AreEqual(25, PortableRuntimeV2SourceTimings.CounterCount);

            Assert.IsTrue(PortableRuntimeV2SourceTimings.BeginCaptureForTests());
            PortableRuntimeV2SourceTimings.RecordElapsedTicksForTests(
                PortableRuntimeV2SourceTimingBucket.TerrainLocation,
                42);
            PortableRuntimeV2SourceTimings.Count(
                PortableRuntimeV2SourceTimingCounter.TerrainUpdateActivities,
                7);
            Assert.AreEqual(
                1L,
                PortableRuntimeV2SourceTimings.GetBucketSnapshot(
                    PortableRuntimeV2SourceTimingBucket.TerrainLocation).Calls);
            Assert.AreEqual(
                7L,
                PortableRuntimeV2SourceTimings.GetCounterCount(
                    PortableRuntimeV2SourceTimingCounter.TerrainUpdateActivities));

            PortableRuntimeV2SourceTimings.ResetForTests();

            Assert.AreEqual(
                PortableRuntimeV2SourceTimingCaptureState.Inactive,
                PortableRuntimeV2SourceTimings.State);
            Assert.AreEqual(
                0L,
                PortableRuntimeV2SourceTimings.GetBucketSnapshot(
                    PortableRuntimeV2SourceTimingBucket.TerrainLocation).Calls);
            Assert.AreEqual(
                0L,
                PortableRuntimeV2SourceTimings.GetCounterCount(
                    PortableRuntimeV2SourceTimingCounter.TerrainUpdateActivities));
        }

        [Test]
        public void QualificationCountersSeparateSettledAndUnexpectedFrames()
        {
            Assert.IsTrue(PortableRuntimeV2SourceTimings.BeginCaptureForTests());
            PortableRuntimeV2SourceTimings.RecordQualificationState(true, true, true);
            PortableRuntimeV2SourceTimings.RecordQualificationState(false, true, true);
            PortableRuntimeV2SourceTimings.RecordQualificationState(true, false, false);

            Assert.AreEqual(3L, PortableRuntimeV2SourceTimings.QualificationFrameCount);
            Assert.AreEqual(1L, PortableRuntimeV2SourceTimings.StationaryExteriorSettledFrameCount);
            Assert.AreEqual(1L, PortableRuntimeV2SourceTimings.InsideFrameCount);
            Assert.AreEqual(1L, PortableRuntimeV2SourceTimings.MovedFrameCount);
            Assert.AreEqual(1L, PortableRuntimeV2SourceTimings.UnsettledFrameCount);
            Assert.AreEqual(1L, PortableRuntimeV2SourceTimings.TransitionFrameCount);
            Assert.AreEqual(2L, PortableRuntimeV2SourceTimings.UnqualifiedFrameCount);
        }
    }
}
#endif
