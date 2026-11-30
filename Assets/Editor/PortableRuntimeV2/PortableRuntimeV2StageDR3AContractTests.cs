using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2.Tests
{
    public sealed class PortableRuntimeV2StageDR3AContractTests
    {
        [SetUp]
        public void EstablishCleanSharedContentAuthority()
        {
            Assert.IsFalse(UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode);
            PortableRuntimeV2ExteriorVisualContentAuthority.ResetForTests();
        }

        [TearDown]
        public void RestoreEditorContentAuthority()
        {
            string ignored;
            PortableRuntimeV2ExteriorVisualContentAuthority.EnsureCurrentExteriorContentObserved(
                out ignored);
        }

        [Test]
        public void D3AContractCarriesTheAuditedT2Counts()
        {
            Assert.AreEqual(512, PortableRuntimeV2ExteriorH1Contract.PageCap);
            Assert.AreEqual(30, PortableRuntimeV2ExteriorH1Contract.FullRmbCount);
            Assert.AreEqual(34, PortableRuntimeV2ExteriorH1Contract.PartialRmbCount);
            Assert.AreEqual(169, PortableRuntimeV2ExteriorH1Contract.FullStockCandidateBucketCount);
            Assert.AreEqual(123, PortableRuntimeV2ExteriorH1Contract.FullBindingCount);
        }

        [Test]
        public void MonthZeroIsWinter()
        {
            Assert.AreEqual(PortableRuntimeV2ExteriorSeason.Winter,
                PortableRuntimeV2ExteriorSeasonRules.FromMonth(0));
        }

        [Test]
        public void MonthOneIsWinter()
        {
            Assert.AreEqual(PortableRuntimeV2ExteriorSeason.Winter,
                PortableRuntimeV2ExteriorSeasonRules.FromMonth(1));
        }

        [Test]
        public void MonthTwoIsSummerEffective()
        {
            Assert.AreEqual(PortableRuntimeV2ExteriorSeason.SummerEffective,
                PortableRuntimeV2ExteriorSeasonRules.FromMonth(2));
        }

        [Test]
        public void MonthTenIsSummerEffective()
        {
            Assert.AreEqual(PortableRuntimeV2ExteriorSeason.SummerEffective,
                PortableRuntimeV2ExteriorSeasonRules.FromMonth(10));
        }

        [Test]
        public void MonthElevenIsWinter()
        {
            Assert.AreEqual(PortableRuntimeV2ExteriorSeason.Winter,
                PortableRuntimeV2ExteriorSeasonRules.FromMonth(11));
        }

        [Test]
        public void InvalidMonthIsRejected()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                PortableRuntimeV2ExteriorSeasonRules.FromMonth(-1));
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                PortableRuntimeV2ExteriorSeasonRules.FromMonth(12));
        }

        [Test]
        public void FirstSeasonObservationCreatesRevisionOne()
        {
            PortableRuntimeV2ExteriorVisualContentTracker tracker =
                new PortableRuntimeV2ExteriorVisualContentTracker();
            Assert.IsTrue(tracker.ObserveMonth(5));
            Assert.AreEqual(1UL, tracker.CurrentRevision.Value);
            Assert.AreEqual(PortableRuntimeV2ExteriorSeason.SummerEffective, tracker.CurrentSeason);
        }

        [Test]
        public void RepeatedEffectiveSeasonDoesNotAdvanceRevision()
        {
            PortableRuntimeV2ExteriorVisualContentTracker tracker =
                new PortableRuntimeV2ExteriorVisualContentTracker();
            tracker.ObserveMonth(5);
            Assert.IsFalse(tracker.ObserveMonth(8));
            Assert.AreEqual(1UL, tracker.CurrentRevision.Value);
        }

        [Test]
        public void EffectiveSeasonChangeAdvancesRevision()
        {
            PortableRuntimeV2ExteriorVisualContentTracker tracker =
                new PortableRuntimeV2ExteriorVisualContentTracker();
            tracker.ObserveMonth(5);
            Assert.IsTrue(tracker.ObserveMonth(11));
            Assert.AreEqual(2UL, tracker.CurrentRevision.Value);
            Assert.AreEqual(PortableRuntimeV2ExteriorSeason.Winter, tracker.CurrentSeason);
        }

        [Test]
        public void WorldAndVisibilityAreSeparateFromContentEpoch()
        {
            PortableRuntimeV2ExteriorVisualContentToken first = MakeToken(1, 1, PortableRuntimeV2ExteriorSeason.SummerEffective);
            PortableRuntimeV2ExteriorVisualContentToken visibilityOnly = MakeToken(1, 2, PortableRuntimeV2ExteriorSeason.SummerEffective);
            PortableRuntimeV2ExteriorVisualContentToken worldChanged = MakeToken(2, 3, PortableRuntimeV2ExteriorSeason.SummerEffective);

            Assert.IsTrue(first.HasSameWorldAndContentEpoch(visibilityOnly));
            Assert.IsTrue(first.HasSameVisibility(first));
            Assert.IsFalse(first.HasSameVisibility(visibilityOnly));
            Assert.IsFalse(first.HasSameWorldAndContentEpoch(worldChanged));
        }

        [Test]
        public void UnknownSeasonTokenIsInvalid()
        {
            PortableRuntimeV2ExteriorVisualContentToken token = new PortableRuntimeV2ExteriorVisualContentToken(
                new PortableRuntimeV2GenerationToken(new WorldGenerationId(1), new VisibilityRevision(1)),
                PortableRuntimeV2ExteriorSeason.Unknown,
                new PortableRuntimeV2ExteriorVisualContentRevision(1));
            Assert.IsFalse(token.IsValid);
        }

        [Test]
        public void InvalidWorldTokenIsInvalid()
        {
            PortableRuntimeV2ExteriorVisualContentToken token = new PortableRuntimeV2ExteriorVisualContentToken(
                new PortableRuntimeV2GenerationToken(WorldGenerationId.Invalid, new VisibilityRevision(1)),
                PortableRuntimeV2ExteriorSeason.SummerEffective,
                new PortableRuntimeV2ExteriorVisualContentRevision(1));
            Assert.IsFalse(token.IsValid);
        }

        [Test]
        public void TextureIdentityIncludesRepresentation()
        {
            PortableRuntimeV2H1TextureIdentity atlas = MakeTextureIdentity(
                PortableRuntimeV2H1BindingRepresentation.AtlasPage);
            PortableRuntimeV2H1TextureIdentity native = atlas;
            native.Representation = PortableRuntimeV2H1BindingRepresentation.NativeNpot;
            Assert.AreNotEqual(atlas, native);
        }

        [Test]
        public void TextureIdentityIncludesSamplerState()
        {
            PortableRuntimeV2H1TextureIdentity first = MakeTextureIdentity(
                PortableRuntimeV2H1BindingRepresentation.AtlasPage);
            PortableRuntimeV2H1TextureIdentity second = first;
            second.FilterMode = FilterMode.Bilinear;
            Assert.AreNotEqual(first, second);
        }

        [Test]
        public void TextureIdentityIncludesContentHash()
        {
            PortableRuntimeV2H1TextureIdentity first = MakeTextureIdentity(
                PortableRuntimeV2H1BindingRepresentation.AtlasPage);
            PortableRuntimeV2H1TextureIdentity second = first;
            second.ContentHash++;
            Assert.AreNotEqual(first, second);
        }

        [Test]
        public void BindingDescriptorRequiresTriangleIndexCount()
        {
            PortableRuntimeV2H1BindingDescriptor binding = new PortableRuntimeV2H1BindingDescriptor
            {
                StableIdentity = "binding",
                TextureStableIdentity = "texture",
                IndexStart = 0,
                IndexCount = 2,
                SourceTriangleCount = 1,
            };
            Assert.IsFalse(binding.IsValid);
        }

        [Test]
        public void GeometryByteAccountingUsesTheH1Widths()
        {
            PortableRuntimeV2H1PreparedGeometry geometry = MakeGeometry();
            Assert.AreEqual(3 * 32L + 3 * 2L, geometry.GeometryBytes);
        }

        [Test]
        public void FullManifestRequiresLegacySemanticAndCollisionAuthority()
        {
            PortableRuntimeV2H1CoverageManifest manifest = MakeManifest();
            Assert.IsTrue(manifest.IsValidFullManifest);
            manifest.SemanticAuthority = "V2";
            Assert.IsFalse(manifest.IsValidFullManifest);
        }

        [Test]
        public void FullManifestRejectsPartialSuppressionCredit()
        {
            PortableRuntimeV2H1CoverageManifest manifest = MakeManifest();
            manifest.PartialSuppressionCredit = 1;
            Assert.IsFalse(manifest.IsValidFullManifest);
        }

        [Test]
        public void PayloadRejectsCompleteGlobalPoolFlag()
        {
            PortableRuntimeV2ExteriorH1PreparedPayload payload = MakePayload(MakeToken());
            payload.IsCompleteGlobalPool = true;
            Assert.IsFalse(payload.IsValid);
        }

        [Test]
        public void PayloadRejectsInactiveDemandFlag()
        {
            PortableRuntimeV2ExteriorH1PreparedPayload payload = MakePayload(MakeToken());
            payload.ActiveDemandOnly = false;
            Assert.IsFalse(payload.IsValid);
        }

        [Test]
        public void ManagerStartsWithLegacyVisualAuthority()
        {
            FakeProvider provider = new FakeProvider();
            PortableRuntimeV2ExteriorShadowManager manager =
                new PortableRuntimeV2ExteriorShadowManager(provider);
            try
            {
                Assert.AreEqual(PortableRuntimeV2ExteriorVisualAuthority.Legacy, manager.VisualAuthority);
                Assert.AreEqual(PortableRuntimeV2ExteriorShadowReadiness.Unloaded, manager.Readiness);
            }
            finally
            {
                manager.Dispose();
            }
        }

        [Test]
        public void QueueAndPumpRespectTheExplicitItemBound()
        {
            FakeProvider provider = new FakeProvider();
            PortableRuntimeV2ExteriorVisualContentToken token = MakeToken();
            provider.Add(MakePayload(token, "rmb-a"));
            provider.Add(MakePayload(token, "rmb-b"));
            PortableRuntimeV2ExteriorShadowManager manager =
                new PortableRuntimeV2ExteriorShadowManager(provider);
            try
            {
                Assert.IsTrue(manager.QueueDemand(MakeRequest(token, "rmb-a"), out _));
                Assert.IsTrue(manager.QueueDemand(MakeRequest(token, "rmb-b"), out _));
                Assert.AreEqual(2, manager.QueuedDemandCount);
                string error;
                Assert.AreEqual(1, manager.Pump(1, out error), error);
                Assert.AreEqual(1, manager.QueuedDemandCount);
                Assert.AreEqual(1, manager.ActiveDemandCount);
            }
            finally
            {
                manager.Dispose();
            }
        }

        [Test]
        public void QueueReplacesTheSameRmbDemandInsteadOfGrowingUnbounded()
        {
            FakeProvider provider = new FakeProvider();
            PortableRuntimeV2ExteriorVisualContentToken token = MakeToken();
            provider.Add(MakePayload(token, "rmb-a"));
            PortableRuntimeV2ExteriorShadowManager manager =
                new PortableRuntimeV2ExteriorShadowManager(provider);
            try
            {
                Assert.IsTrue(manager.QueueDemand(MakeRequest(token, "rmb-a"), out _));
                Assert.IsTrue(manager.QueueDemand(MakeRequest(token, "rmb-a"), out _));
                Assert.AreEqual(1, manager.QueuedDemandCount);
            }
            finally
            {
                manager.Dispose();
            }
        }

        [Test]
        public void ProviderIsTheOnlyPreparationBoundary()
        {
            FakeProvider provider = new FakeProvider();
            PortableRuntimeV2ExteriorVisualContentToken token = MakeToken();
            provider.Add(MakePayload(token));
            PortableRuntimeV2ExteriorShadowManager manager =
                new PortableRuntimeV2ExteriorShadowManager(provider);
            try
            {
                PortableRuntimeV2ExteriorShadowLease lease;
                string error;
                Assert.IsTrue(manager.TryPrepare(MakeRequest(token), out lease, out error), error);
                Assert.AreEqual(1, provider.CallCount);
            }
            finally
            {
                manager.Dispose();
            }
        }

        [Test]
        public void PreparationCreatesARealMeshWithoutAVisibleAuthority()
        {
            FakeProvider provider = new FakeProvider();
            PortableRuntimeV2ExteriorVisualContentToken token = MakeToken();
            provider.Add(MakePayload(token));
            PortableRuntimeV2ExteriorShadowManager manager =
                new PortableRuntimeV2ExteriorShadowManager(provider);
            try
            {
                PortableRuntimeV2ExteriorShadowLease lease;
                string error;
                Assert.IsTrue(manager.TryPrepare(MakeRequest(token), out lease, out error), error);
                Assert.IsNotNull(lease.ShadowMesh);
                Assert.AreEqual(1, lease.ShadowMesh.subMeshCount);
                Assert.AreEqual(3, lease.ShadowMesh.vertexCount);
                Assert.AreEqual(PortableRuntimeV2ExteriorVisualAuthority.Legacy, manager.VisualAuthority);
            }
            finally
            {
                manager.Dispose();
            }
        }

        [Test]
        public void SharedTextureIsDeduplicatedAcrossFullRmbLeases()
        {
            FakeProvider provider = new FakeProvider();
            PortableRuntimeV2ExteriorVisualContentToken token = MakeToken();
            Texture2D shared = MakeTexture();
            provider.Add(MakePayload(token, "rmb-a", shared));
            provider.Add(MakePayload(token, "rmb-b", shared));
            PortableRuntimeV2ExteriorShadowManager manager =
                new PortableRuntimeV2ExteriorShadowManager(provider);
            try
            {
                PortableRuntimeV2ExteriorShadowLease first;
                PortableRuntimeV2ExteriorShadowLease second;
                string error;
                Assert.IsTrue(manager.TryPrepare(MakeRequest(token, "rmb-a"), out first, out error), error);
                Assert.IsTrue(manager.TryPrepare(MakeRequest(token, "rmb-b"), out second, out error), error);
                PortableRuntimeV2ExteriorShadowMemorySnapshot snapshot = manager.CaptureMemorySnapshot();
                Assert.AreEqual(2, snapshot.ActiveFullRmbCount);
                Assert.AreEqual(1, snapshot.UniqueAtlasPageCount);
                Assert.AreEqual(16L, snapshot.AtlasBytes);
            }
            finally
            {
                manager.Dispose();
            }
        }

        [Test]
        public void SharedTextureSurvivesUntilTheLastLeaseReleases()
        {
            FakeProvider provider = new FakeProvider();
            PortableRuntimeV2ExteriorVisualContentToken token = MakeToken();
            Texture2D shared = MakeTexture();
            provider.Add(MakePayload(token, "rmb-a", shared));
            provider.Add(MakePayload(token, "rmb-b", shared));
            PortableRuntimeV2ExteriorShadowManager manager =
                new PortableRuntimeV2ExteriorShadowManager(provider);
            try
            {
                PortableRuntimeV2ExteriorShadowLease first;
                PortableRuntimeV2ExteriorShadowLease second;
                string error;
                Assert.IsTrue(manager.TryPrepare(MakeRequest(token, "rmb-a"), out first, out error), error);
                Assert.IsTrue(manager.TryPrepare(MakeRequest(token, "rmb-b"), out second, out error), error);
                first.Dispose();
                Assert.IsFalse(manager.CaptureMemorySnapshot().IsZero);
                second.Dispose();
                Assert.IsTrue(manager.CaptureMemorySnapshot().IsZero);
            }
            finally
            {
                manager.Dispose();
            }
        }

        [Test]
        public void ManagerReleaseReclaimsMeshTextureAndBindingOwnership()
        {
            FakeProvider provider = new FakeProvider();
            PortableRuntimeV2ExteriorVisualContentToken token = MakeToken();
            provider.Add(MakePayload(token));
            PortableRuntimeV2ExteriorShadowManager manager =
                new PortableRuntimeV2ExteriorShadowManager(provider);
            try
            {
                PortableRuntimeV2ExteriorShadowLease lease;
                string error;
                Assert.IsTrue(manager.TryPrepare(MakeRequest(token), out lease, out error), error);
                Assert.Greater(manager.CaptureOwnershipSnapshot().ResourceCount, 0);
                lease.Dispose();
                Assert.IsTrue(manager.CaptureOwnershipSnapshot().ToSummary().IsZero);
            }
            finally
            {
                manager.Dispose();
            }
        }

        [Test]
        public void ManagerDetectsDirectDoubleRelease()
        {
            FakeProvider provider = new FakeProvider();
            PortableRuntimeV2ExteriorVisualContentToken token = MakeToken();
            provider.Add(MakePayload(token));
            PortableRuntimeV2ExteriorShadowManager manager =
                new PortableRuntimeV2ExteriorShadowManager(provider);
            try
            {
                PortableRuntimeV2ExteriorShadowLease lease;
                string error;
                Assert.IsTrue(manager.TryPrepare(MakeRequest(token), out lease, out error), error);
                lease.Dispose();
                Assert.Throws<InvalidOperationException>(() => manager.Release(lease));
            }
            finally
            {
                manager.Dispose();
            }
        }

        [Test]
        public void ManagerRejectsStaleWorldGeneration()
        {
            FakeProvider provider = new FakeProvider();
            PortableRuntimeV2ExteriorVisualContentToken oldToken = MakeToken(1, 1, PortableRuntimeV2ExteriorSeason.SummerEffective);
            PortableRuntimeV2ExteriorVisualContentToken newToken = MakeToken(2, 2, PortableRuntimeV2ExteriorSeason.SummerEffective);
            provider.Add(MakePayload(oldToken));
            PortableRuntimeV2ExteriorShadowManager manager =
                new PortableRuntimeV2ExteriorShadowManager(provider);
            try
            {
                PortableRuntimeV2ExteriorShadowLease lease;
                string error;
                Assert.IsFalse(manager.TryPrepare(MakeRequest(newToken), out lease, out error));
                Assert.IsNotEmpty(error);
                Assert.AreEqual(0, manager.ActiveDemandCount);
            }
            finally
            {
                manager.Dispose();
            }
        }

        [Test]
        public void ManagerRejectsStaleContentRevision()
        {
            FakeProvider provider = new FakeProvider();
            PortableRuntimeV2ExteriorVisualContentToken oldToken = MakeToken(1, 1, PortableRuntimeV2ExteriorSeason.SummerEffective, 1);
            PortableRuntimeV2ExteriorVisualContentToken newToken = MakeToken(1, 2, PortableRuntimeV2ExteriorSeason.Winter, 2);
            provider.Add(MakePayload(oldToken));
            PortableRuntimeV2ExteriorShadowManager manager =
                new PortableRuntimeV2ExteriorShadowManager(provider);
            try
            {
                PortableRuntimeV2ExteriorShadowLease lease;
                string error;
                Assert.IsFalse(manager.TryPrepare(MakeRequest(newToken), out lease, out error));
                Assert.IsNotEmpty(error);
            }
            finally
            {
                manager.Dispose();
            }
        }

        [Test]
        public void VisibilityOnlyChangeCanReusePreparedPayload()
        {
            FakeProvider provider = new FakeProvider();
            PortableRuntimeV2ExteriorVisualContentToken oldToken = MakeToken(1, 1, PortableRuntimeV2ExteriorSeason.SummerEffective);
            PortableRuntimeV2ExteriorVisualContentToken newToken = MakeToken(1, 2, PortableRuntimeV2ExteriorSeason.SummerEffective);
            provider.Add(MakePayload(oldToken));
            PortableRuntimeV2ExteriorShadowManager manager =
                new PortableRuntimeV2ExteriorShadowManager(provider);
            try
            {
                PortableRuntimeV2ExteriorShadowLease lease;
                string error;
                Assert.IsTrue(manager.TryPrepare(MakeRequest(oldToken), out lease, out error), error);
                PortableRuntimeV2ExteriorShadowLease reused;
                Assert.IsTrue(manager.TryPrepare(MakeRequest(newToken), out reused, out error), error);
                Assert.AreEqual(2, manager.ActiveDemandCount);
            }
            finally
            {
                manager.Dispose();
            }
        }

        [Test]
        public void ExactVisibilityRequirementRejectsStalePreparedPayload()
        {
            FakeProvider provider = new FakeProvider();
            PortableRuntimeV2ExteriorVisualContentToken oldToken = MakeToken(1, 1, PortableRuntimeV2ExteriorSeason.SummerEffective);
            PortableRuntimeV2ExteriorVisualContentToken newToken = MakeToken(1, 2, PortableRuntimeV2ExteriorSeason.SummerEffective);
            provider.Add(MakePayload(oldToken));
            PortableRuntimeV2ExteriorShadowManager manager =
                new PortableRuntimeV2ExteriorShadowManager(provider);
            try
            {
                PortableRuntimeV2ExteriorShadowLease lease;
                string error;
                Assert.IsFalse(manager.TryPrepare(MakeRequest(newToken, "rmb-a", true), out lease, out error));
                Assert.IsNotEmpty(error);
            }
            finally
            {
                manager.Dispose();
            }
        }

        [Test]
        public void SeasonChangeRetiresActiveDemand()
        {
            FakeProvider provider = new FakeProvider();
            PortableRuntimeV2ExteriorVisualContentToken token = MakeToken();
            provider.Add(MakePayload(token));
            PortableRuntimeV2ExteriorShadowManager manager =
                new PortableRuntimeV2ExteriorShadowManager(provider);
            try
            {
                PortableRuntimeV2ExteriorShadowLease lease;
                string error;
                Assert.IsTrue(manager.TryPrepare(MakeRequest(token), out lease, out error), error);
                Assert.IsTrue(manager.ObserveEffectiveSeason(PortableRuntimeV2ExteriorSeason.Winter, out error), error);
                Assert.AreEqual(0, manager.ActiveDemandCount);
                Assert.IsTrue(manager.CaptureOwnershipSnapshot().ToSummary().IsZero);
            }
            finally
            {
                manager.Dispose();
            }
        }

        [Test]
        public void SeasonChangeRetiresActiveDemandAfterExistingValidAuthority()
        {
            PortableRuntimeV2ExteriorShadowManager seedManager =
                new PortableRuntimeV2ExteriorShadowManager(new FakeProvider());
            try
            {
                string seedError;
                Assert.IsTrue(seedManager.ObserveEffectiveSeason(
                    PortableRuntimeV2ExteriorSeason.SummerEffective,
                    out seedError), seedError);
            }
            finally
            {
                seedManager.Dispose();
            }

            FakeProvider provider = new FakeProvider();
            PortableRuntimeV2ExteriorVisualContentToken token = MakeToken(
                1,
                1,
                PortableRuntimeV2ExteriorSeason.SummerEffective,
                PortableRuntimeV2ExteriorVisualContentAuthority.CurrentRevision.Value);
            provider.Add(MakePayload(token));
            PortableRuntimeV2ExteriorShadowManager manager =
                new PortableRuntimeV2ExteriorShadowManager(provider);
            try
            {
                PortableRuntimeV2ExteriorShadowLease lease;
                string error;
                Assert.IsTrue(manager.TryPrepare(MakeRequest(token), out lease, out error), error);
                Assert.IsTrue(manager.ObserveEffectiveSeason(
                    PortableRuntimeV2ExteriorSeason.Winter,
                    out error), error);
                Assert.AreEqual(0, manager.ActiveDemandCount);
                Assert.IsTrue(manager.CaptureOwnershipSnapshot().ToSummary().IsZero);
            }
            finally
            {
                manager.Dispose();
            }
        }

        [Test]
        public void SameEffectiveSeasonDoesNotRetireActiveDemand()
        {
            PortableRuntimeV2ExteriorShadowManager seedManager =
                new PortableRuntimeV2ExteriorShadowManager(new FakeProvider());
            try
            {
                string seedError;
                Assert.IsTrue(seedManager.ObserveEffectiveSeason(
                    PortableRuntimeV2ExteriorSeason.Winter,
                    out seedError), seedError);
            }
            finally
            {
                seedManager.Dispose();
            }

            FakeProvider provider = new FakeProvider();
            PortableRuntimeV2ExteriorVisualContentToken token = MakeToken(
                1,
                1,
                PortableRuntimeV2ExteriorSeason.Winter,
                PortableRuntimeV2ExteriorVisualContentAuthority.CurrentRevision.Value);
            provider.Add(MakePayload(token));
            PortableRuntimeV2ExteriorShadowManager manager =
                new PortableRuntimeV2ExteriorShadowManager(provider);
            try
            {
                PortableRuntimeV2ExteriorShadowLease lease;
                string error;
                Assert.IsTrue(manager.TryPrepare(MakeRequest(token), out lease, out error), error);
                Assert.IsTrue(manager.ObserveEffectiveSeason(
                    PortableRuntimeV2ExteriorSeason.Winter,
                    out error), error);
                Assert.AreEqual(1, manager.ActiveDemandCount);
                Assert.IsFalse(manager.CaptureOwnershipSnapshot().ToSummary().IsZero);
            }
            finally
            {
                manager.Dispose();
            }
        }

        [Test]
        public void SummerToWinterRetiresExactlyOnce()
        {
            PortableRuntimeV2ExteriorShadowManager seedManager =
                new PortableRuntimeV2ExteriorShadowManager(new FakeProvider());
            try
            {
                string seedError;
                Assert.IsTrue(seedManager.ObserveEffectiveSeason(
                    PortableRuntimeV2ExteriorSeason.SummerEffective,
                    out seedError), seedError);
            }
            finally
            {
                seedManager.Dispose();
            }

            FakeProvider provider = new FakeProvider();
            PortableRuntimeV2ExteriorVisualContentToken token = MakeToken(
                1,
                1,
                PortableRuntimeV2ExteriorSeason.SummerEffective,
                PortableRuntimeV2ExteriorVisualContentAuthority.CurrentRevision.Value);
            provider.Add(MakePayload(token));
            PortableRuntimeV2ExteriorShadowManager manager =
                new PortableRuntimeV2ExteriorShadowManager(provider);
            try
            {
                PortableRuntimeV2ExteriorShadowLease lease;
                string error;
                Assert.IsTrue(manager.TryPrepare(MakeRequest(token), out lease, out error), error);
                Assert.IsTrue(manager.ObserveEffectiveSeason(
                    PortableRuntimeV2ExteriorSeason.Winter,
                    out error), error);
                Assert.AreEqual(0, manager.ActiveDemandCount);
                Assert.IsTrue(manager.CaptureOwnershipSnapshot().ToSummary().IsZero);
                Assert.IsTrue(manager.ObserveEffectiveSeason(
                    PortableRuntimeV2ExteriorSeason.Winter,
                    out error), error);
                Assert.AreEqual(0, manager.ActiveDemandCount);
                Assert.IsTrue(manager.CaptureOwnershipSnapshot().ToSummary().IsZero);
            }
            finally
            {
                manager.Dispose();
            }
        }

        [Test]
        public void WinterToSummerRetiresExactlyOnce()
        {
            PortableRuntimeV2ExteriorShadowManager seedManager =
                new PortableRuntimeV2ExteriorShadowManager(new FakeProvider());
            try
            {
                string seedError;
                Assert.IsTrue(seedManager.ObserveEffectiveSeason(
                    PortableRuntimeV2ExteriorSeason.Winter,
                    out seedError), seedError);
            }
            finally
            {
                seedManager.Dispose();
            }

            FakeProvider provider = new FakeProvider();
            PortableRuntimeV2ExteriorVisualContentToken token = MakeToken(
                1,
                1,
                PortableRuntimeV2ExteriorSeason.Winter,
                PortableRuntimeV2ExteriorVisualContentAuthority.CurrentRevision.Value);
            provider.Add(MakePayload(token));
            PortableRuntimeV2ExteriorShadowManager manager =
                new PortableRuntimeV2ExteriorShadowManager(provider);
            try
            {
                PortableRuntimeV2ExteriorShadowLease lease;
                string error;
                Assert.IsTrue(manager.TryPrepare(MakeRequest(token), out lease, out error), error);
                Assert.IsTrue(manager.ObserveEffectiveSeason(
                    PortableRuntimeV2ExteriorSeason.SummerEffective,
                    out error), error);
                Assert.AreEqual(0, manager.ActiveDemandCount);
                Assert.IsTrue(manager.CaptureOwnershipSnapshot().ToSummary().IsZero);
                Assert.IsTrue(manager.ObserveEffectiveSeason(
                    PortableRuntimeV2ExteriorSeason.SummerEffective,
                    out error), error);
                Assert.AreEqual(0, manager.ActiveDemandCount);
                Assert.IsTrue(manager.CaptureOwnershipSnapshot().ToSummary().IsZero);
            }
            finally
            {
                manager.Dispose();
            }
        }

        [Test]
        public void ManagerClearDoesNotResetAuthoritativeContentRevision()
        {
            PortableRuntimeV2ExteriorShadowManager seedManager =
                new PortableRuntimeV2ExteriorShadowManager(new FakeProvider());
            try
            {
                string seedError;
                Assert.IsTrue(seedManager.ObserveEffectiveSeason(
                    PortableRuntimeV2ExteriorSeason.Winter,
                    out seedError), seedError);
            }
            finally
            {
                seedManager.Dispose();
            }

            ulong revision = PortableRuntimeV2ExteriorVisualContentAuthority.CurrentRevision.Value;
            PortableRuntimeV2ExteriorShadowManager manager =
                new PortableRuntimeV2ExteriorShadowManager(new FakeProvider());
            manager.RetireAll();
            manager.Dispose();
            Assert.AreEqual(revision,
                PortableRuntimeV2ExteriorVisualContentAuthority.CurrentRevision.Value);
            Assert.AreEqual(PortableRuntimeV2ExteriorSeason.Winter,
                PortableRuntimeV2ExteriorVisualContentAuthority.CurrentSeason);
        }

        [Test]
        public void ManagerRejectsInvalidBindingCoverage()
        {
            FakeProvider provider = new FakeProvider();
            PortableRuntimeV2ExteriorVisualContentToken token = MakeToken();
            PortableRuntimeV2ExteriorH1PreparedPayload payload = MakePayload(token);
            payload.Geometry.TriangleCoverage[0].BindingStableIdentity = "missing";
            provider.Add(payload);
            AssertManagerRejects(provider, MakeRequest(token));
        }

        [Test]
        public void ManagerRejectsOverlappingBindingRanges()
        {
            FakeProvider provider = new FakeProvider();
            PortableRuntimeV2ExteriorVisualContentToken token = MakeToken();
            PortableRuntimeV2ExteriorH1PreparedPayload payload = MakePayload(token);
            payload.Bindings.Add(new PortableRuntimeV2H1BindingDescriptor
            {
                StableIdentity = "overlap",
                Representation = PortableRuntimeV2H1BindingRepresentation.AtlasPage,
                TextureStableIdentity = "test-texture",
                IndexStart = 0,
                IndexCount = 3,
                SourceTriangleCount = 1,
            });
            provider.Add(payload);
            AssertManagerRejects(provider, MakeRequest(token));
        }

        [Test]
        public void ManagerRejectsDuplicatePreparedTextureIdentities()
        {
            FakeProvider provider = new FakeProvider();
            PortableRuntimeV2ExteriorVisualContentToken token = MakeToken();
            PortableRuntimeV2ExteriorH1PreparedPayload payload = MakePayload(token);
            payload.Textures.Add(payload.Textures[0]);
            provider.Add(payload);
            AssertManagerRejects(provider, MakeRequest(token));
        }

        [Test]
        public void ManagerRejectsNonFiniteGeometry()
        {
            FakeProvider provider = new FakeProvider();
            PortableRuntimeV2ExteriorVisualContentToken token = MakeToken();
            PortableRuntimeV2ExteriorH1PreparedPayload payload = MakePayload(token);
            payload.Geometry.Vertices[0] = new Vector3(float.NaN, 0f, 0f);
            provider.Add(payload);
            AssertManagerRejects(provider, MakeRequest(token));
        }

        [Test]
        public void ProductionShadowSourcesHaveNoEditorRendererOrMaterialDependency()
        {
            string root = Directory.GetParent(Application.dataPath).FullName;
            string[] paths =
            {
                Path.Combine(root, "Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2ExteriorContent.cs"),
                Path.Combine(root, "Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2ExteriorH1Payload.cs"),
                Path.Combine(root, "Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2ExteriorShadowManager.cs"),
            };
            for (int i = 0; i < paths.Length; i++)
            {
                string source = File.ReadAllText(paths[i]);
                StringAssert.DoesNotContain("UnityEditor", source, paths[i]);
                StringAssert.DoesNotContain("MeshRenderer", source, paths[i]);
                StringAssert.DoesNotContain("Graphics.DrawMesh", source, paths[i]);
                StringAssert.DoesNotContain("new Material", source, paths[i]);
            }
        }

        [Test]
        public void ManagerDisposeIsIdempotent()
        {
            PortableRuntimeV2ExteriorShadowManager manager =
                new PortableRuntimeV2ExteriorShadowManager(new FakeProvider());
            Assert.DoesNotThrow(() => manager.Dispose());
            Assert.DoesNotThrow(() => manager.Dispose());
        }

        [Test]
        public void ManagerRejectsWorkAfterDispose()
        {
            PortableRuntimeV2ExteriorShadowManager manager =
                new PortableRuntimeV2ExteriorShadowManager(new FakeProvider());
            manager.Dispose();
            string error;
            Assert.IsFalse(manager.QueueDemand(
                MakeRequest(MakeToken()), out error));
            Assert.IsNotEmpty(error);
        }

        private static void AssertManagerRejects(
            FakeProvider provider,
            PortableRuntimeV2ExteriorH1PreparedPayloadRequest request)
        {
            PortableRuntimeV2ExteriorShadowManager manager =
                new PortableRuntimeV2ExteriorShadowManager(provider);
            try
            {
                PortableRuntimeV2ExteriorShadowLease lease;
                string error;
                Assert.IsFalse(manager.TryPrepare(request, out lease, out error), error);
                Assert.AreEqual(0, manager.ActiveDemandCount);
            }
            finally
            {
                manager.Dispose();
            }
        }

        private static PortableRuntimeV2ExteriorH1PreparedPayloadRequest MakeRequest(
            PortableRuntimeV2ExteriorVisualContentToken token,
            string rmbIdentity = "rmb-a",
            bool exactVisibility = false)
        {
            return new PortableRuntimeV2ExteriorH1PreparedPayloadRequest
            {
                RmbIdentity = rmbIdentity,
                Token = token,
                RequireExactVisibilityRevision = exactVisibility,
            };
        }

        private static PortableRuntimeV2ExteriorVisualContentToken MakeToken(
            ulong world = 1,
            ulong visibility = 1,
            PortableRuntimeV2ExteriorSeason season = PortableRuntimeV2ExteriorSeason.SummerEffective,
            ulong revision = 1)
        {
            return new PortableRuntimeV2ExteriorVisualContentToken(
                new PortableRuntimeV2GenerationToken(
                    new WorldGenerationId(world),
                    new VisibilityRevision(visibility)),
                season,
                new PortableRuntimeV2ExteriorVisualContentRevision(revision));
        }

        private static PortableRuntimeV2H1TextureIdentity MakeTextureIdentity(
            PortableRuntimeV2H1BindingRepresentation representation)
        {
            return new PortableRuntimeV2H1TextureIdentity
            {
                StableIdentity = "test-texture",
                Representation = representation,
                Width = 2,
                Height = 2,
                MipmapCount = 1,
                WrapMode = TextureWrapMode.Clamp,
                FilterMode = FilterMode.Point,
                IsSrgb = false,
                ContentHash = 0x101UL,
            };
        }

        private static Texture2D MakeTexture()
        {
            Texture2D texture = new Texture2D(2, 2, TextureFormat.ARGB32, 1, false)
            {
                name = "D-R3A.ContractTest.Texture",
                hideFlags = HideFlags.HideAndDontSave,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Point,
            };
            texture.SetPixels32(new[]
            {
                new Color32(255, 255, 255, 255),
                new Color32(255, 255, 255, 255),
                new Color32(255, 255, 255, 255),
                new Color32(255, 255, 255, 255),
            });
            texture.Apply(false, false);
            return texture;
        }

        private static PortableRuntimeV2H1PreparedGeometry MakeGeometry()
        {
            List<Vector3> vertices = new List<Vector3>
            {
                new Vector3(0f, 0f, 0f),
                new Vector3(1f, 0f, 0f),
                new Vector3(0f, 1f, 0f),
            };
            return new PortableRuntimeV2H1PreparedGeometry
            {
                Vertices = vertices.ToArray(),
                Normals = new[] { Vector3.forward, Vector3.forward, Vector3.forward },
                UVs = new[] { Vector2.zero, Vector2.right, Vector2.up },
                Indices = new[] { 0, 1, 2 },
                TriangleCoverage = new[]
                {
                    new PortableRuntimeV2H1TriangleCoverage
                    {
                        SourceTriangleIdentity = "source-triangle-0",
                        SourceVisualUnitId = "source-unit-0",
                        SourceSubmeshIndex = 0,
                        SourceTriangleOrdinal = 0,
                        BindingStableIdentity = "binding",
                    },
                },
                LocalBounds = PortableRuntimeV2Bounds.FromPoints(vertices),
                GeometryIdentity = "test-geometry",
            };
        }

        private static PortableRuntimeV2H1CoverageManifest MakeManifest()
        {
            return new PortableRuntimeV2H1CoverageManifest
            {
                PolicyName = PortableRuntimeV2H1CoverageManifest.Policy2Name,
                PageCap = PortableRuntimeV2ExteriorH1Contract.PageCap,
                OwnershipExact = true,
                StockCandidateBucketCount = 1,
                CandidateUnitCount = 1,
                CandidateTriangleCount = 1,
                SemanticAuthority = "Legacy",
                CollisionAuthority = "Legacy",
                IncludesMisc3dObjectRecords = true,
                IncludesDoorParentOrdinaryUnits = true,
                ExcludesStandaloneCityGates = true,
                ExcludesStandaloneBulletinBoards = true,
                ExcludesCustomReplacementSpecials = true,
                PartialSuppressionCredit = 0,
            };
        }

        private static PortableRuntimeV2H1PreparedGeometry MakeAtlasAddressedGeometry()
        {
            PortableRuntimeV2H1PreparedGeometry geometry = MakeGeometry();
            geometry.AtlasRects = new[]
            {
                new Vector4(0f, 0f, 1f, 1f),
                new Vector4(0f, 0f, 1f, 1f),
                new Vector4(0f, 0f, 1f, 1f),
            };
            geometry.WrapModes = new[] { Vector4.zero, Vector4.zero, Vector4.zero };
            return geometry;
        }

        private static PortableRuntimeV2ExteriorH1PreparedPayload MakePayload(
            PortableRuntimeV2ExteriorVisualContentToken token,
            string rmbIdentity = "rmb-a",
            Texture2D sharedTexture = null)
        {
            Texture2D texture = sharedTexture ?? MakeTexture();
            return new PortableRuntimeV2ExteriorH1PreparedPayload
            {
                RmbIdentity = rmbIdentity,
                BlockName = "TEST.BLOCK",
                LayoutX = 0,
                LayoutY = 0,
                RmbLocalToLocationMatrix = Matrix4x4.identity,
                Token = token,
                Geometry = MakeAtlasAddressedGeometry(),
                Bindings = new List<PortableRuntimeV2H1BindingDescriptor>
                {
                    new PortableRuntimeV2H1BindingDescriptor
                    {
                        StableIdentity = "binding",
                        Representation = PortableRuntimeV2H1BindingRepresentation.AtlasPage,
                        TextureStableIdentity = "test-texture",
                        IndexStart = 0,
                        IndexCount = 3,
                        SourceTriangleCount = 1,
                        SourceMaterialIdentity = "test-material",
                    },
                },
                Textures = new List<PortableRuntimeV2H1PreparedTexture>
                {
                    new PortableRuntimeV2H1PreparedTexture
                    {
                        Identity = MakeTextureIdentity(PortableRuntimeV2H1BindingRepresentation.AtlasPage),
                        Texture = texture,
                        AccountedBytes = 16,
                        MetadataBytes = 0,
                        StagingBytes = 0,
                    },
                },
                Coverage = MakeManifest(),
                BindingMetadataBytes = PortableRuntimeV2ExteriorH1Contract.BindingMetadataBytes,
                StagingPeakBytes = 0,
                ActiveDemandOnly = true,
                IsCompleteGlobalPool = false,
            };
        }

        private sealed class FakeProvider : IPortableRuntimeV2ExteriorH1PreparedPayloadProvider
        {
            private readonly Dictionary<string, PortableRuntimeV2ExteriorH1PreparedPayload> payloads =
                new Dictionary<string, PortableRuntimeV2ExteriorH1PreparedPayload>(StringComparer.Ordinal);

            public int CallCount { get; private set; }

            public void Add(PortableRuntimeV2ExteriorH1PreparedPayload payload)
            {
                payloads[payload.RmbIdentity] = payload;
            }

            public bool TryGetPreparedPayload(
                PortableRuntimeV2ExteriorH1PreparedPayloadRequest request,
                out PortableRuntimeV2ExteriorH1PreparedPayload payload,
                out string error)
            {
                CallCount++;
                payload = null;
                error = null;
                PortableRuntimeV2ExteriorH1PreparedPayload candidate;
                if (!payloads.TryGetValue(request.RmbIdentity, out candidate))
                {
                    error = "test provider missing payload";
                    return false;
                }
                if (!candidate.Token.HasSameWorldAndContentEpoch(request.Token) ||
                    (request.RequireExactVisibilityRevision && candidate.Token != request.Token))
                {
                    error = "test provider stale payload";
                    return false;
                }
                payload = candidate;
                return true;
            }
        }
    }
}
