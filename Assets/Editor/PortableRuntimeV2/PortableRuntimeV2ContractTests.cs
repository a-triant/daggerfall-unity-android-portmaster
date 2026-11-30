using System;
using NUnit.Framework;

namespace DaggerfallWorkshop.PortableRuntimeV2.Tests
{
    public class PortableRuntimeV2ContractTests
    {
        [Test]
        public void WorldGenerationIdsAreMonotonicAndVisibilityIsSeparate()
        {
            PortableRuntimeV2GenerationTracker tracker = new PortableRuntimeV2GenerationTracker();

            PortableRuntimeV2WorldGenerationChange first = tracker.AdvanceWorldGeneration(
                PortableRuntimeV2WorldGenerationReason.InitialWorldContextReady);
            PortableRuntimeV2GenerationToken firstToken = tracker.CaptureToken();
            PortableRuntimeV2VisibilityRevisionChange visibility = tracker.AdvanceVisibilityRevision(
                PortableRuntimeV2VisibilityReason.TerrainWindowUpdate);

            Assert.AreEqual(1UL, first.WorldGenerationId.Value);
            Assert.AreEqual(first.WorldGenerationId, visibility.WorldGenerationId);
            Assert.AreEqual(2UL, visibility.VisibilityRevision.Value);
            Assert.IsTrue(tracker.IsCurrentGeneration(firstToken));
            Assert.IsFalse(tracker.IsCurrent(firstToken, true));

            PortableRuntimeV2WorldGenerationChange second = tracker.AdvanceWorldGeneration(
                PortableRuntimeV2WorldGenerationReason.ExteriorMapContextReplacement);
            Assert.AreEqual(2UL, second.WorldGenerationId.Value);
            Assert.Greater(second.WorldGenerationId.Value, first.WorldGenerationId.Value);
            Assert.IsFalse(tracker.IsCurrentGeneration(firstToken));
        }

        [Test]
        public void StaleGenerationTokenIsDetectable()
        {
            PortableRuntimeV2GenerationTracker tracker = new PortableRuntimeV2GenerationTracker();
            tracker.AdvanceWorldGeneration(PortableRuntimeV2WorldGenerationReason.InitialWorldContextReady);
            PortableRuntimeV2GenerationToken token = tracker.CaptureToken();

            tracker.AdvanceWorldGeneration(PortableRuntimeV2WorldGenerationReason.EnterDungeon);

            Assert.IsFalse(tracker.IsCurrentGeneration(token));
            Assert.IsFalse(tracker.IsCurrent(token, false));
        }

        [Test]
        public void GenerationRejectsUnknownAndSentinelReasons()
        {
            PortableRuntimeV2GenerationTracker tracker = new PortableRuntimeV2GenerationTracker();

            Assert.Throws<ArgumentException>(() => tracker.AdvanceWorldGeneration(
                PortableRuntimeV2WorldGenerationReason.Unknown));
            Assert.Throws<ArgumentException>(() => tracker.AdvanceWorldGeneration(
                PortableRuntimeV2WorldGenerationReason.Count));
            Assert.Throws<ArgumentException>(() => tracker.AdvanceVisibilityRevision(
                PortableRuntimeV2VisibilityReason.Unknown));
            Assert.Throws<ArgumentException>(() => tracker.AdvanceVisibilityRevision(
                PortableRuntimeV2VisibilityReason.Count));
        }

        [Test]
        public void OwnershipAcquireReleaseIsBalancedAndDoubleReleaseIsDetected()
        {
            PortableRuntimeV2GenerationTracker tracker = new PortableRuntimeV2GenerationTracker();
            tracker.AdvanceWorldGeneration(PortableRuntimeV2WorldGenerationReason.InitialWorldContextReady);
            WorldGenerationId generation = tracker.CurrentWorldGenerationId;
            PortableRuntimeV2ResourceOwner owner = PortableRuntimeV2ResourceOwner.ForGeneration(generation);
            PortableRuntimeV2ResourceKey key = new PortableRuntimeV2ResourceKey(11);
            PortableRuntimeV2OwnershipRegistry registry = new PortableRuntimeV2OwnershipRegistry();

            PortableRuntimeV2ResourceLease first = registry.Acquire(
                key,
                PortableRuntimeV2ResourceCategory.Mesh,
                owner,
                128);
            PortableRuntimeV2ResourceLease second = registry.Acquire(
                key,
                PortableRuntimeV2ResourceCategory.Mesh,
                owner,
                128);

            PortableRuntimeV2OwnershipSnapshot leased = registry.CaptureGenerationSnapshot(generation);
            Assert.AreEqual(1, leased.ResourceCount);
            Assert.AreEqual(2, leased.LeaseCount);
            Assert.AreEqual(128L, leased.Bytes);

            registry.Release(first);
            Assert.Throws<InvalidOperationException>(() => registry.Release(first));
            registry.Release(second);

            PortableRuntimeV2OwnershipSnapshot empty = registry.CaptureGenerationSnapshot(generation);
            Assert.AreEqual(0, empty.ResourceCount);
            Assert.AreEqual(0, empty.LeaseCount);
            Assert.AreEqual(0L, empty.Bytes);
        }

        [Test]
        public void SharedImmutableOwnershipIsDistinctAndGenerationStalenessIsVisible()
        {
            PortableRuntimeV2GenerationTracker tracker = new PortableRuntimeV2GenerationTracker();
            tracker.AdvanceWorldGeneration(PortableRuntimeV2WorldGenerationReason.InitialWorldContextReady);
            WorldGenerationId firstGeneration = tracker.CurrentWorldGenerationId;
            tracker.AdvanceWorldGeneration(PortableRuntimeV2WorldGenerationReason.EnterBuildingInterior);
            WorldGenerationId secondGeneration = tracker.CurrentWorldGenerationId;

            PortableRuntimeV2OwnershipRegistry registry = new PortableRuntimeV2OwnershipRegistry();
            PortableRuntimeV2ResourceLease generationLease = registry.Acquire(
                new PortableRuntimeV2ResourceKey(21),
                PortableRuntimeV2ResourceCategory.Mesh,
                PortableRuntimeV2ResourceOwner.ForGeneration(firstGeneration),
                128);
            PortableRuntimeV2ResourceLease sharedLease = registry.Acquire(
                new PortableRuntimeV2ResourceKey(22),
                PortableRuntimeV2ResourceCategory.Texture,
                PortableRuntimeV2ResourceOwner.SharedImmutable,
                64);

            PortableRuntimeV2OwnershipSnapshot generationOnly = registry.CaptureGenerationSnapshot(firstGeneration);
            PortableRuntimeV2OwnershipSnapshot withShared = registry.CaptureGenerationSnapshot(firstGeneration, true);
            PortableRuntimeV2OwnershipSnapshot all = registry.CaptureAllSnapshot(secondGeneration);

            Assert.AreEqual(1, generationOnly.ResourceCount);
            Assert.AreEqual(128L, generationOnly.Bytes);
            Assert.AreEqual(2, withShared.ResourceCount);
            Assert.AreEqual(192L, withShared.Bytes);
            Assert.AreEqual(1, all.StaleResourceCount);
            Assert.AreEqual(128L, all.StaleBytes);
            Assert.IsTrue(registry.IsStale(generationLease, secondGeneration));
            Assert.IsFalse(registry.IsStale(sharedLease, secondGeneration));

            registry.Release(generationLease);
            registry.Release(sharedLease);
        }

        [Test]
        public void OwnershipRejectsInvalidOwnersAndNegativeBytes()
        {
            PortableRuntimeV2OwnershipRegistry registry = new PortableRuntimeV2OwnershipRegistry();
            PortableRuntimeV2ResourceKey key = new PortableRuntimeV2ResourceKey(31);

            Assert.Throws<ArgumentException>(() => registry.Acquire(
                key,
                PortableRuntimeV2ResourceCategory.Mesh,
                default(PortableRuntimeV2ResourceOwner),
                1));
            Assert.Throws<ArgumentOutOfRangeException>(() => registry.Acquire(
                key,
                PortableRuntimeV2ResourceCategory.Mesh,
                PortableRuntimeV2ResourceOwner.SharedImmutable,
                -1));
        }

        [Test]
        public void DiagnosticsWithNoPagesRemainZeroAndReasonCountersAreStable()
        {
            PortableRuntimeV2GenerationTracker tracker = new PortableRuntimeV2GenerationTracker();
            PortableRuntimeV2WorldGenerationChange change = tracker.AdvanceWorldGeneration(
                PortableRuntimeV2WorldGenerationReason.InitialWorldContextReady,
                12.5);
            PortableRuntimeV2DiagnosticsStore store = new PortableRuntimeV2DiagnosticsStore(true);
            store.RecordWorldGenerationChanged(
                change,
                default(PortableRuntimeV2OwnershipSummary),
                default(PortableRuntimeV2OwnershipSummary));
            store.RecordLifecycleBoundary(PortableRuntimeV2LifecycleBoundary.StreamingWorldReady);

            PortableRuntimeV2DiagnosticsSnapshot snapshot = store.CaptureSnapshot(
                tracker.CurrentWorldGenerationId,
                tracker.CurrentVisibilityRevision);
            Assert.IsTrue(snapshot.Enabled);
            Assert.IsFalse(snapshot.HasPageActivity);
            Assert.AreEqual(1, snapshot.Generations.Length);
            Assert.AreEqual(0, snapshot.Generations[0].GetPageCount(PortableRuntimeV2PageState.Visible));
            Assert.AreEqual(0L, snapshot.Generations[0].GeometryBytes);
            Assert.AreEqual(1L, snapshot.GetWorldGenerationReasonCount(
                PortableRuntimeV2WorldGenerationReason.InitialWorldContextReady));
            Assert.AreEqual(1L, snapshot.GetLifecycleBoundaryCount(
                PortableRuntimeV2LifecycleBoundary.StreamingWorldReady));
            Assert.AreEqual(12.5, snapshot.Generations[0].LastTransition.TimestampSeconds);
        }

        [Test]
        public void DiagnosticsCountsAndBytesCannotBecomeNegative()
        {
            PortableRuntimeV2GenerationTracker tracker = new PortableRuntimeV2GenerationTracker();
            tracker.AdvanceWorldGeneration(PortableRuntimeV2WorldGenerationReason.InitialWorldContextReady);
            WorldGenerationId generation = tracker.CurrentWorldGenerationId;
            PortableRuntimeV2DiagnosticsStore store = new PortableRuntimeV2DiagnosticsStore(true);

            Assert.Throws<InvalidOperationException>(() => store.AdjustPageState(
                generation,
                PortableRuntimeV2PageState.Visible,
                -1));
            store.AdjustResource(
                generation,
                PortableRuntimeV2DiagnosticResourceCategory.Mesh,
                1,
                10);
            Assert.Throws<InvalidOperationException>(() => store.AdjustResource(
                generation,
                PortableRuntimeV2DiagnosticResourceCategory.Mesh,
                -1,
                -11));

            PortableRuntimeV2DiagnosticsSnapshot snapshot = store.CaptureSnapshot(
                generation,
                tracker.CurrentVisibilityRevision);
            Assert.AreEqual(1, snapshot.Generations[0].GetResourceCount(
                PortableRuntimeV2DiagnosticResourceCategory.Mesh));
            Assert.AreEqual(10L, snapshot.Generations[0].MeshBytes);
        }

        [Test]
        public void DisabledDiagnosticsStoreIsAnEffectiveNoOp()
        {
            PortableRuntimeV2DiagnosticsStore store = new PortableRuntimeV2DiagnosticsStore(false);
            PortableRuntimeV2GenerationTracker tracker = new PortableRuntimeV2GenerationTracker();
            PortableRuntimeV2WorldGenerationChange change = tracker.AdvanceWorldGeneration(
                PortableRuntimeV2WorldGenerationReason.InitialWorldContextReady);

            store.RecordWorldGenerationChanged(
                change,
                default(PortableRuntimeV2OwnershipSummary),
                default(PortableRuntimeV2OwnershipSummary));
            store.RecordLifecycleBoundary(PortableRuntimeV2LifecycleBoundary.NewGameStarted);
            store.AdjustPageState(
                change.WorldGenerationId,
                PortableRuntimeV2PageState.Visible,
                1);
            store.RecordFallback(change.WorldGenerationId, PortableRuntimeV2FallbackReason.DiagnosticsDisabled);

            PortableRuntimeV2DiagnosticsSnapshot snapshot = store.CaptureSnapshot(
                change.WorldGenerationId,
                change.VisibilityRevision);
            Assert.IsFalse(snapshot.Enabled);
            Assert.AreEqual(0, snapshot.Generations.Length);
        }

        [Test]
        public void DisabledInstrumentationFacadeDoesNotAdvanceOrAcquire()
        {
            bool previous = PortableRuntimeV2Config.InstrumentationEnabled;
            try
            {
                PortableRuntimeV2Config.InstrumentationEnabled = false;

                Assert.IsFalse(PortableRuntimeV2Generation.CaptureToken().IsValid);
                Assert.IsFalse(PortableRuntimeV2Generation.AdvanceWorldGeneration(
                    PortableRuntimeV2WorldGenerationReason.NewGameReconstruction).HasChanged);

                PortableRuntimeV2ResourceLease lease = PortableRuntimeV2Ownership.Acquire(
                    new PortableRuntimeV2ResourceKey(41),
                    PortableRuntimeV2ResourceCategory.Mesh,
                    PortableRuntimeV2ResourceOwner.ForGeneration(new WorldGenerationId(1)),
                    1);
                Assert.IsFalse(lease.IsValid);
                Assert.IsFalse(PortableRuntimeV2Ownership.IsStale(
                    default(PortableRuntimeV2ResourceLease),
                    new WorldGenerationId(1)));

                PortableRuntimeV2DiagnosticsSnapshot snapshot = PortableRuntimeV2Diagnostics.CaptureSnapshot();
                Assert.IsFalse(snapshot.Enabled);
                Assert.AreEqual(0, snapshot.Generations.Length);
            }
            finally
            {
                PortableRuntimeV2Config.InstrumentationEnabled = previous;
            }
        }

        [Test]
        public void RuntimePageBuildTokensRequireExplicitOptInWithoutEnablingDiagnostics()
        {
            bool previousInstrumentation = PortableRuntimeV2Config.InstrumentationEnabled;
            try
            {
                PortableRuntimeV2Generation.DisableRuntimePageBuildTokens();
                PortableRuntimeV2Config.InstrumentationEnabled = false;

                Assert.IsFalse(PortableRuntimeV2Generation.CaptureToken().IsValid);
                PortableRuntimeV2GenerationToken token =
                    PortableRuntimeV2Generation.EnableRuntimePageBuildTokens();

                Assert.IsTrue(token.IsValid);
                Assert.IsFalse(PortableRuntimeV2Config.InstrumentationEnabled);
                Assert.AreEqual(token, PortableRuntimeV2Generation.CaptureToken());
                Assert.IsTrue(PortableRuntimeV2Generation.IsCurrent(token, true));
                Assert.IsFalse(PortableRuntimeV2Diagnostics.CaptureSnapshot().Enabled);
            }
            finally
            {
                PortableRuntimeV2Generation.DisableRuntimePageBuildTokens();
                PortableRuntimeV2Config.InstrumentationEnabled = previousInstrumentation;
            }

            if (!previousInstrumentation)
                Assert.IsFalse(PortableRuntimeV2Generation.CaptureToken().IsValid);
        }

        [Test]
        public void RecordIdUsesSourceIdentityInsteadOfObjectInstanceIds()
        {
            PortableRuntimeV2RecordId first = new PortableRuntimeV2RecordId(
                PortableRuntimeV2RecordDomain.ExteriorRmb,
                1001,
                2,
                3,
                4,
                5,
                6,
                7,
                8);
            PortableRuntimeV2RecordId same = new PortableRuntimeV2RecordId(
                PortableRuntimeV2RecordDomain.ExteriorRmb,
                1001,
                2,
                3,
                4,
                5,
                6,
                7,
                8);
            PortableRuntimeV2RecordId differentPlacement = new PortableRuntimeV2RecordId(
                PortableRuntimeV2RecordDomain.ExteriorRmb,
                1001,
                2,
                3,
                4,
                5,
                6,
                7,
                9);

            Assert.IsTrue(first.IsValid);
            Assert.AreEqual(first, same);
            Assert.AreEqual(first.StableHash, same.StableHash);
            Assert.AreNotEqual(first, differentPlacement);
            Assert.IsFalse(default(PortableRuntimeV2RecordId).IsValid);
        }
    }
}
