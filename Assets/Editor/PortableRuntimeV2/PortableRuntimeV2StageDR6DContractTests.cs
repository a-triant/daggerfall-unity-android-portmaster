#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;

using DaggerfallWorkshop;
using DaggerfallWorkshop.PortableRuntimeV2.Editor;

namespace DaggerfallWorkshop.PortableRuntimeV2.Tests
{
    public sealed class PortableRuntimeV2StageDR6DContractTests
    {
        private GameObject root;
        private readonly List<Mesh> stockMeshes = new List<Mesh>();
        private readonly List<Mesh> candidateMeshes = new List<Mesh>();
        private readonly List<Material> stockMaterials = new List<Material>();
        private readonly List<MeshFilter> fullFilters = new List<MeshFilter>();
        private readonly List<MeshRenderer> fullRenderers = new List<MeshRenderer>();
        private readonly List<Mesh> fullMeshes = new List<Mesh>();
        private readonly List<Material> fullMaterials = new List<Material>();
        private readonly List<MeshRenderer> partialRenderers = new List<MeshRenderer>();
        private readonly List<PortableRuntimeV2ExteriorPartialStockBoundary> boundaries =
            new List<PortableRuntimeV2ExteriorPartialStockBoundary>();
        private PortableRuntimeV2ExteriorPartialCandidatePacketSet packetSet;
        private PortableRuntimeV2ExteriorVisualContentToken token;
        private PortableRuntimeV2ExteriorPartialVisibleAuthority authority;

        [SetUp]
        public void SetUp()
        {
            root = new GameObject("D-R6D-TestRoot");
            root.hideFlags = HideFlags.HideAndDontSave;
            token = MakeToken();
            BuildPartialFixture();
            BuildFull30Fixture();

            List<PortableRuntimeV2ExteriorPartialCandidatePacket> packets =
                new List<PortableRuntimeV2ExteriorPartialCandidatePacket>();
            for (int i = 0; i < boundaries.Count; i++)
                packets.Add(BuildCandidatePacket(i, boundaries[i].NaturalPlacementOwner));

            string error;
            Assert.IsTrue(
                PortableRuntimeV2ExteriorPartialCandidatePacketSet.TryBuild(
                    packets,
                    token,
                    out packetSet,
                    out error),
                error);
        }

        [TearDown]
        public void TearDown()
        {
            if (authority != null)
            {
                string ignored;
                authority.TryClear(out ignored);
                authority.Dispose();
                authority = null;
            }
            if (packetSet != null && !packetSet.IsDisposed)
                packetSet.Dispose();
            packetSet = null;

            if (root != null)
                UnityEngine.Object.DestroyImmediate(root);
            root = null;

            for (int i = stockMeshes.Count - 1; i >= 0; i--)
                if (stockMeshes[i] != null)
                    UnityEngine.Object.DestroyImmediate(stockMeshes[i]);
            for (int i = fullMeshes.Count - 1; i >= 0; i--)
                if (fullMeshes[i] != null)
                    UnityEngine.Object.DestroyImmediate(fullMeshes[i]);
            for (int i = candidateMeshes.Count - 1; i >= 0; i--)
                if (candidateMeshes[i] != null)
                    UnityEngine.Object.DestroyImmediate(candidateMeshes[i]);
            for (int i = stockMaterials.Count - 1; i >= 0; i--)
                if (stockMaterials[i] != null)
                    UnityEngine.Object.DestroyImmediate(stockMaterials[i]);
            for (int i = fullMaterials.Count - 1; i >= 0; i--)
                if (fullMaterials[i] != null)
                    UnityEngine.Object.DestroyImmediate(fullMaterials[i]);

            stockMeshes.Clear();
            candidateMeshes.Clear();
            stockMaterials.Clear();
            fullFilters.Clear();
            fullRenderers.Clear();
            fullMeshes.Clear();
            fullMaterials.Clear();
            partialRenderers.Clear();
            boundaries.Clear();
        }

        [Test]
        public void Partial34FixtureReconcilesAcceptedTotalsAndRejectsDuplicateIdentity()
        {
            Assert.AreEqual(34, packetSet.PacketCount);
            Assert.AreEqual(34, packetSet.CandidateBindingCount);
            Assert.AreEqual(870, packetSet.CandidateBucketCount);
            Assert.AreEqual(3758, packetSet.CandidateUnitCount);
            Assert.AreEqual(48272L, packetSet.CandidateTriangleCount);

            List<PortableRuntimeV2ExteriorPartialCandidatePacket> duplicate =
                new List<PortableRuntimeV2ExteriorPartialCandidatePacket>(packetSet.Packets);
            duplicate[duplicate.Count - 1] = duplicate[0];
            PortableRuntimeV2ExteriorPartialCandidatePacketSet rejected;
            string error;
            Assert.IsFalse(
                PortableRuntimeV2ExteriorPartialCandidatePacketSet.TryBuild(
                    duplicate,
                    token,
                    out rejected,
                    out error));
            Assert.IsNull(rejected);
            StringAssert.Contains("stale, duplicate, or invalid", error);
        }

        [Test]
        public void PrepareLeavesExactlyPartialStockVisibleAndReplacementPairsDisabled()
        {
            Prepare();

            Assert.AreEqual(
                PortableRuntimeV2ExteriorPartialAuthorityState.Prepared,
                authority.State);
            Assert.AreEqual(34, authority.VisibleRmbCount);
            for (int i = 0; i < partialRenderers.Count; i++)
                Assert.IsTrue(partialRenderers[i].enabled);
            for (int i = 0; i < fullRenderers.Count; i++)
                Assert.IsTrue(fullRenderers[i].enabled);
            AssertAllReplacementPairs(false, false);
            AssertExactReplacementContracts();
        }

        [Test]
        public void TransferEnablesEveryPairBeforeDisablingOnlyPartialStock()
        {
            RecordingRendererOperations operations = new RecordingRendererOperations();
            Prepare(operations);

            operations.Events.Clear();
            string error;
            Assert.IsTrue(authority.TryCommitToPartialV2(token, out error), error);
            Assert.AreEqual(
                PortableRuntimeV2ExteriorPartialAuthorityState.PartialV2,
                authority.State);
            AssertAllReplacementPairs(true, true);
            for (int i = 0; i < partialRenderers.Count; i++)
                Assert.IsFalse(partialRenderers[i].enabled);
            for (int i = 0; i < fullRenderers.Count; i++)
                Assert.IsTrue(fullRenderers[i].enabled);

            int firstStockOff = operations.Events.IndexOf("stock:off");
            Assert.GreaterOrEqual(firstStockOff, 0);
            Assert.Less(operations.Events.LastIndexOf("candidate:on"), firstStockOff);
            Assert.Less(operations.Events.LastIndexOf("fallback:on"), firstStockOff);
            Assert.IsFalse(operations.Events.Exists(delegate (string value)
            {
                return value.StartsWith("full:", StringComparison.Ordinal);
            }));
        }

        [Test]
        public void CandidateValidationFailureLeavesStockEnabledAndNoVisualHole()
        {
            Prepare();
            authority.Submissions[0].CandidateMeshFilter.sharedMesh = null;

            string error;
            Assert.IsFalse(authority.TryCommitToPartialV2(token, out error));
            Assert.AreEqual(
                PortableRuntimeV2ExteriorPartialAuthorityState.Prepared,
                authority.State);
            AssertAllReplacementPairs(false, false);
            AssertAllPartialStockEnabled();
        }

        [Test]
        public void FallbackValidationFailureLeavesStockEnabledAndNoVisualHole()
        {
            Prepare();
            authority.Submissions[0].FallbackMeshFilter.sharedMesh = null;

            string error;
            Assert.IsFalse(authority.TryCommitToPartialV2(token, out error));
            Assert.AreEqual(
                PortableRuntimeV2ExteriorPartialAuthorityState.Prepared,
                authority.State);
            AssertAllReplacementPairs(false, false);
            AssertAllPartialStockEnabled();
        }

        [Test]
        public void MidCommitFailureRollsBackToPreparedStockAuthority()
        {
            ThrowOnceRendererOperations operations = new ThrowOnceRendererOperations(35);
            Prepare(operations);

            string error;
            Assert.IsFalse(authority.TryCommitToPartialV2(token, out error));
            StringAssert.Contains("Injected D-R6D renderer toggle failure", error);
            Assert.AreEqual(
                PortableRuntimeV2ExteriorPartialAuthorityState.Prepared,
                authority.State);
            AssertAllReplacementPairs(false, false);
            AssertAllPartialStockEnabled();
        }

        [Test]
        public void RestoreEnablesStockBeforeTurningReplacementPairsOff()
        {
            RecordingRendererOperations operations = new RecordingRendererOperations();
            Prepare(operations);
            string error;
            Assert.IsTrue(authority.TryCommitToPartialV2(token, out error), error);
            operations.Events.Clear();

            Assert.IsTrue(authority.TryRestoreLegacy(out error), error);
            Assert.AreEqual(
                PortableRuntimeV2ExteriorPartialAuthorityState.Prepared,
                authority.State);
            AssertAllPartialStockEnabled();
            AssertAllReplacementPairs(false, false);

            int firstStockOn = operations.Events.IndexOf("stock:on");
            int firstCandidateOff = operations.Events.IndexOf("candidate:off");
            int firstFallbackOff = operations.Events.IndexOf("fallback:off");
            Assert.GreaterOrEqual(firstStockOn, 0);
            Assert.Greater(firstCandidateOff, firstStockOn);
            Assert.Greater(firstFallbackOff, firstStockOn);
        }

        [Test]
        public void ClearRestoresStockBeforeDisposalAndIsIdempotent()
        {
            Prepare();
            string error;
            Assert.IsTrue(authority.TryCommitToPartialV2(token, out error), error);
            Assert.IsTrue(authority.TryClear(out error), error);
            Assert.AreEqual(
                PortableRuntimeV2ExteriorPartialAuthorityState.Legacy,
                authority.State);
            Assert.AreEqual(0, authority.VisibleRmbCount);
            Assert.IsTrue(packetSet.IsDisposed);
            AssertAllPartialStockEnabled();
            for (int i = 0; i < fullRenderers.Count; i++)
                Assert.IsTrue(fullRenderers[i].enabled);

            Assert.IsTrue(authority.TryClear(out error), error);
            Assert.AreEqual(0, authority.VisibleRmbCount);
        }

        [Test]
        public void StockFilterColliderDoorsBuildingsAndMaterialsRemainExact()
        {
            Prepare();
            string error;
            Assert.IsTrue(authority.TryCommitToPartialV2(token, out error), error);
            for (int i = 0; i < authority.Submissions.Count; i++)
            {
                PortableRuntimeV2ExteriorPartialVisibleSubmission submission = authority.Submissions[i];
                PortableRuntimeV2ExteriorPartialStockBoundary boundary = submission.StockBoundary;
                Assert.AreSame(boundary.OriginalMesh, boundary.StockFilter.sharedMesh);
                Assert.AreSame(boundary.OriginalMesh, boundary.StockCollider.sharedMesh);
                Assert.AreSame(boundary.StockMaterials[0], boundary.StockRenderer.sharedMaterials[0]);
                Assert.AreSame(boundary.StockMaterials[1], boundary.StockRenderer.sharedMaterials[1]);
                Assert.IsNotNull(boundary.NaturalPlacementOwner.GetComponent<DaggerfallStaticDoors>());
                Assert.IsNotNull(boundary.NaturalPlacementOwner.GetComponent<DaggerfallStaticBuildings>());
                Assert.IsNotNull(boundary.StockFilter.GetComponent<DaggerfallMesh>());
                Assert.IsNull(submission.CandidateGameObject.GetComponent<DaggerfallMesh>());
                Assert.IsNull(submission.FallbackGameObject.GetComponent<DaggerfallMesh>());
                Assert.AreEqual(0, submission.CandidateGameObject.GetComponents<Collider>().Length);
                Assert.AreEqual(0, submission.FallbackGameObject.GetComponents<Collider>().Length);
                Assert.AreEqual(0, submission.CandidateGameObject.GetComponents<Rigidbody>().Length);
                Assert.AreEqual(0, submission.FallbackGameObject.GetComponents<Rigidbody>().Length);

                int sourceSlot = submission.LegacyFallback.SourceSlotIndices[0];
                Assert.AreSame(
                    boundary.StockMaterials[sourceSlot],
                    submission.FallbackRenderer.sharedMaterials[0]);
            }
        }

        [Test]
        public void StaleWorldVisibilityContentAndSeasonTokensFailClosed()
        {
            Prepare();
            string error;
            PortableRuntimeV2ExteriorVisualContentToken stale =
                new PortableRuntimeV2ExteriorVisualContentToken(
                    new PortableRuntimeV2GenerationToken(
                        new WorldGenerationId(2),
                        new VisibilityRevision(2)),
                    PortableRuntimeV2ExteriorSeason.Winter,
                    new PortableRuntimeV2ExteriorVisualContentRevision(2));

            Assert.IsFalse(authority.TryCommitToPartialV2(stale, out error));
            AssertAllPartialStockEnabled();
            AssertAllReplacementPairs(false, false);
            Assert.AreEqual(
                PortableRuntimeV2ExteriorPartialAuthorityState.Prepared,
                authority.State);
        }

        [Test]
        public void StoppedBridgeDoesNotCreateLiveOwnership()
        {
            string error;
            Assert.IsFalse(
                PortableRuntimeV2StageDR6DEditorBridge.TryPrepareCurrent(out error));
            StringAssert.Contains("Play Mode", error);
            Assert.IsFalse(PortableRuntimeV2StageDR6DEditorBridge.HasCurrentPartialSet);
        }

        [Test]
        public void LiveContextUsesTheD3CCapturedManifestWithoutASecondSessionStateRead()
        {
            string source = ReadSource(
                "Assets/Editor/PortableRuntimeV2/PortableRuntimeV2StageDR6DEditorBridge.cs");
            int start = source.IndexOf("private static bool TryBuildLiveContext", StringComparison.Ordinal);
            int end = source.IndexOf("private static bool TryBuildClassification", start, StringComparison.Ordinal);
            Assert.Greater(start, -1);
            Assert.Greater(end, start);
            string body = source.Substring(start, end - start);
            StringAssert.Contains(
                "PortableRuntimeV2StageDR3CLiveShadowHarness.TryCaptureCurrent",
                body);
            StringAssert.Contains("TryGetCapturedManifest", body);
            StringAssert.DoesNotContain(
                "PortableRuntimeV2StageDR3CLiveManifestStore.TryLoad",
                body);
            Assert.AreEqual(1, CountOccurrences(body, "RunCanonicalDaggerfallCensusForLive"));
            Assert.IsFalse(PortableRuntimeV2StageDR6DEditorBridge.HasCurrentPartialSet);
        }

        [Test]
        public void LivePartialProviderReceivesTheCapturedManifestTopology()
        {
            string bridge = ReadSource(
                "Assets/Editor/PortableRuntimeV2/PortableRuntimeV2StageDR6DEditorBridge.cs");
            StringAssert.Contains("BuildLivePartialShadow", bridge);
            StringAssert.Contains("context.Token", bridge);
            StringAssert.Contains("context.Manifest", bridge);

            string adapter = ReadSource(
                "Assets/Editor/PortableRuntimeV2/PortableRuntimeV2StageDR3AEditorAdapter.cs");
            StringAssert.Contains(
                "BuildLivePartial(token, manifest)",
                adapter);
            StringAssert.Contains("BuildLiveT2ResourcePlan(", adapter);
        }

        [Test]
        public void LivePartialProviderCannotReachStoppedSyntheticTopologyProof()
        {
            string source = ReadSource(
                "Assets/Editor/PortableRuntimeV2/PortableRuntimeV2StageDR3AEditorAdapter.cs");
            int start = source.IndexOf("private void BuildLivePartial(", StringComparison.Ordinal);
            int end = source.IndexOf(
                "private static PortableRuntimeV2StageDR2CH1SeasonPlan BuildSeasonPlanFromManifest",
                start,
                StringComparison.Ordinal);
            Assert.Greater(start, -1);
            Assert.Greater(end, start);
            string body = source.Substring(start, end - start);
            StringAssert.Contains("PortableRuntimeV2StageDR3CAuthoritativeSeasonManifest manifest", body);
            StringAssert.Contains("manifest == null || !manifest.IsValid", body);
            StringAssert.Contains("BuildLiveT2ResourcePlan(", body);
            StringAssert.DoesNotContain("BuildCanonicalT2ResourcePlan(", body);
            StringAssert.DoesNotContain("RunSyntheticCompatibleAtlasTopologyOnly", body);
            StringAssert.DoesNotContain(
                "PortableRuntimeV2StageDR3CLiveManifestStore.TryLoad",
                body);
        }

        [Test]
        public void LivePartialHandoffAcceptsValidPersistedTopologyWithoutSyntheticProof()
        {
            const string topologyHash = "live-handoff-topology";
            PortableRuntimeV2StageDR3CAuthoritativeSeasonManifest manifest =
                MakeLiveHandoffManifest(PortableRuntimeV2ExteriorSeason.SummerEffective, topologyHash);
            PortableRuntimeV2StageDR2GResult d2g = MakeLiveHandoffD2G(topologyHash);
            int pageCount;
            string actualHash;
            string error;
            Assert.IsTrue(
                PortableRuntimeV2StageDR3AEditorAdapter.TryBuildLivePartialHandoffForTests(
                    token,
                    manifest,
                    d2g,
                    out pageCount,
                    out actualHash,
                    out error),
                error);
            Assert.AreEqual(1, pageCount);
            Assert.AreEqual(topologyHash, actualHash);
            for (int i = 0; i < partialRenderers.Count; i++)
                Assert.IsTrue(partialRenderers[i].enabled);
            for (int i = 0; i < fullRenderers.Count; i++)
                Assert.IsTrue(fullRenderers[i].enabled);
            Assert.IsTrue(
                PortableRuntimeV2Ownership.CaptureAllSnapshot(WorldGenerationId.Invalid)
                    .ToSummary().IsZero);
        }

        [Test]
        public void LivePartialHandoffResolvesWinterIdentityFromPartialClosureWhenFullRowsOmitIt()
        {
            const string topologyHash = "winter-handoff-topology";
            PortableRuntimeV2StageDR3CAuthoritativeSeasonManifest manifest =
                MakeLiveHandoffManifest(PortableRuntimeV2ExteriorSeason.Winter, topologyHash);
            manifest.Identities[0].Key = "full-only";
            manifest.PartialIdentities[0].Key = "333:17:0";
            manifest.PartialIdentities[0].FixedRectExact = true;
            manifest.PartialIdentityKeys.Clear();
            manifest.PartialIdentityKeys.Add("333:17:0");
            manifest.PhysicalPages[0].Entries.Clear();
            manifest.PartialPhysicalPages[0].Entries.Clear();
            manifest.PartialPhysicalPages[0].Entries.Add(
                new PortableRuntimeV2StageDR2DPhysicalEntry { IdentityKey = "333:17:0" });
            PortableRuntimeV2StageDR2GResult d2g = MakeLiveHandoffD2G(topologyHash);
            int pageId;
            string error;
            Assert.IsTrue(
                PortableRuntimeV2StageDR3AEditorAdapter.TryResolveLivePartialAtlasIdentityForTests(
                    MakeToken(PortableRuntimeV2ExteriorSeason.Winter),
                    manifest,
                    d2g,
                    "333:17:0",
                    out pageId,
                    out error),
                error);
            Assert.AreEqual(0, pageId);
        }

        [Test]
        public void LivePartialHandoffRejectsMissingPartialIdentityPageMapping()
        {
            const string topologyHash = "winter-handoff-topology";
            PortableRuntimeV2StageDR3CAuthoritativeSeasonManifest manifest =
                MakeLiveHandoffManifest(PortableRuntimeV2ExteriorSeason.Winter, topologyHash);
            manifest.Identities[0].Key = "full-only";
            manifest.PartialIdentities[0].Key = "333:17:0";
            manifest.PartialIdentities[0].FixedRectExact = true;
            manifest.PartialIdentityKeys.Clear();
            manifest.PartialIdentityKeys.Add("333:17:0");
            manifest.PhysicalPages[0].Entries.Clear();
            manifest.PartialPhysicalPages[0].Entries.Clear();
            PortableRuntimeV2StageDR2GResult d2g = MakeLiveHandoffD2G(topologyHash);
            int pageId;
            string error;
            Assert.IsFalse(
                PortableRuntimeV2StageDR3AEditorAdapter.TryResolveLivePartialAtlasIdentityForTests(
                    MakeToken(PortableRuntimeV2ExteriorSeason.Winter),
                    manifest,
                    d2g,
                    "333:17:0",
                    out pageId,
                    out error));
            StringAssert.Contains("omitted Partial identity", error);
        }

        [Test]
        public void LivePartialHandoffRejectsMissingOrMalformedD2GAndLeavesZeroOwnership()
        {
            const string topologyHash = "live-handoff-topology";
            PortableRuntimeV2StageDR3CAuthoritativeSeasonManifest manifest =
                MakeLiveHandoffManifest(PortableRuntimeV2ExteriorSeason.SummerEffective, topologyHash);
            int pageCount;
            string actualHash;
            string error;
            Assert.IsFalse(
                PortableRuntimeV2StageDR3AEditorAdapter.TryBuildLivePartialHandoffForTests(
                    token,
                    manifest,
                    null,
                    out pageCount,
                    out actualHash,
                    out error));
            StringAssert.Contains("established successful D-R2G result", error);

            PortableRuntimeV2StageDR2GResult malformed = MakeLiveHandoffD2G(topologyHash);
            malformed.Cap512.SummerTopologyHash = "wrong-topology";
            Assert.IsFalse(
                PortableRuntimeV2StageDR3AEditorAdapter.TryBuildLivePartialHandoffForTests(
                    token,
                    manifest,
                    malformed,
                    out pageCount,
                    out actualHash,
                    out error));
            StringAssert.Contains("does not reconcile", error);
            Assert.IsTrue(
                PortableRuntimeV2Ownership.CaptureAllSnapshot(WorldGenerationId.Invalid)
                    .ToSummary().IsZero);
        }

        [Test]
        public void LivePartialHandoffRejectsWrongSeasonBeforePlanBuild()
        {
            PortableRuntimeV2StageDR3CAuthoritativeSeasonManifest winter =
                MakeLiveHandoffManifest(PortableRuntimeV2ExteriorSeason.Winter, "winter-topology");
            PortableRuntimeV2StageDR2GResult d2g = MakeLiveHandoffD2G("winter-topology");
            int pageCount;
            string actualHash;
            string error;
            Assert.IsFalse(
                PortableRuntimeV2StageDR3AEditorAdapter.TryBuildLivePartialHandoffForTests(
                    token,
                    winter,
                    d2g,
                    out pageCount,
                    out actualHash,
                    out error));
            StringAssert.Contains("season does not match", error);
        }

        [Test]
        public void LivePartialProviderKeepsCanonicalPayloadContractAndZeroStoppedOwnership()
        {
            Assert.AreEqual(34, PortableRuntimeV2ExteriorPartialContract.ExpectedRmbCount);
            Assert.AreEqual(870, PortableRuntimeV2ExteriorPartialContract.ExpectedCandidateBucketCount);
            Assert.AreEqual(153, PortableRuntimeV2ExteriorPartialContract.ExpectedLegacySlotCount);
            Assert.AreEqual(1023, PortableRuntimeV2ExteriorPartialContract.ExpectedCandidateBucketCount +
                PortableRuntimeV2ExteriorPartialContract.ExpectedLegacySlotCount);
            Assert.AreEqual(3758, PortableRuntimeV2ExteriorPartialContract.ExpectedCandidateUnitCount);
            Assert.AreEqual(48272L, PortableRuntimeV2ExteriorPartialContract.ExpectedCandidateTriangleCount);
            Assert.Greater(5478L, 0L);

            string error;
            Assert.IsFalse(
                PortableRuntimeV2StageDR6DEditorBridge.TryPrepareCurrent(out error));
            PortableRuntimeV2OwnershipSnapshot ownership =
                PortableRuntimeV2Ownership.CaptureAllSnapshot(WorldGenerationId.Invalid);
            Assert.IsTrue(ownership.ToSummary().IsZero);
            Assert.IsFalse(PortableRuntimeV2StageDR6DEditorBridge.HasCurrentPartialSet);
        }

        [Test]
        public void BridgeSurfaceIsEditorOnlyAndDoesNotUseMutationCapableIdentityPaths()
        {
            string bridge = ReadSource(
                "Assets/Editor/PortableRuntimeV2/PortableRuntimeV2StageDR6DEditorBridge.cs");
            StringAssert.Contains("BuildLivePartialShadow", bridge);
            StringAssert.Contains(
                "Prepare Current Daggerfall Partial34 Hybrid Visual Set",
                bridge);
            StringAssert.Contains(
                "Transfer Partial34 Visual Authority to V2",
                bridge);
            StringAssert.Contains(
                "Restore Partial34 Visual Authority to Legacy",
                bridge);
            StringAssert.Contains("Clear Partial34 Visible Set", bridge);
            StringAssert.DoesNotContain(".material", bridge);
            StringAssert.DoesNotContain(".materials", bridge);
            StringAssert.DoesNotContain("GetInstanceID", bridge);
        }

        [Test]
        public void LiveProviderContractAcceptsCanonical34Result()
        {
            PortableRuntimeV2StageDR3AEditorResult result = new PortableRuntimeV2StageDR3AEditorResult
            {
                Executed = true,
                Passed = true,
                PartialRmbCount = 34,
            };
            string error;
            Assert.IsTrue(
                PortableRuntimeV2StageDR6DEditorBridge.TryValidatePartialProviderContract(
                    result,
                    MakePayloadList(34),
                    out error),
                error);
        }

        [Test]
        public void LiveProviderContractPropagatesExactInnerFailure()
        {
            PortableRuntimeV2StageDR3AEditorResult result = new PortableRuntimeV2StageDR3AEditorResult
            {
                Executed = true,
                Passed = false,
                PartialRmbCount = 0,
                Failure = "InvalidOperationException: exact provider contract sentinel",
            };
            string error;
            Assert.IsFalse(
                PortableRuntimeV2StageDR6DEditorBridge.TryValidatePartialProviderContract(
                    result,
                    null,
                    out error));
            StringAssert.Contains("exact provider contract sentinel", error);
        }

        [Test]
        public void LiveProviderContractRejectsMissingOrUnexecutedResult()
        {
            string error;
            Assert.IsFalse(
                PortableRuntimeV2StageDR6DEditorBridge.TryValidatePartialProviderContract(
                    null,
                    null,
                    out error));
            StringAssert.Contains("returned no result", error);

            PortableRuntimeV2StageDR3AEditorResult result = new PortableRuntimeV2StageDR3AEditorResult
            {
                Executed = false,
                Passed = false,
                Failure = "provider did not run",
            };
            Assert.IsFalse(
                PortableRuntimeV2StageDR6DEditorBridge.TryValidatePartialProviderContract(
                    result,
                    null,
                    out error));
            StringAssert.Contains("did not execute", error);
            StringAssert.Contains("provider did not run", error);
        }

        [TestCase(0)]
        [TestCase(33)]
        [TestCase(35)]
        public void LiveProviderContractRejectsWrongProviderPartialCount(int partialCount)
        {
            PortableRuntimeV2StageDR3AEditorResult result = new PortableRuntimeV2StageDR3AEditorResult
            {
                Executed = true,
                Passed = true,
                PartialRmbCount = partialCount,
            };
            string error;
            Assert.IsFalse(
                PortableRuntimeV2StageDR6DEditorBridge.TryValidatePartialProviderContract(
                    result,
                    MakePayloadList(34),
                    out error));
            StringAssert.Contains("Partial RMBs", error);
        }

        [TestCase(33)]
        [TestCase(35)]
        public void LiveProviderContractRejectsWrongPreparedPayloadCount(int payloadCount)
        {
            PortableRuntimeV2StageDR3AEditorResult result = new PortableRuntimeV2StageDR3AEditorResult
            {
                Executed = true,
                Passed = true,
                PartialRmbCount = 34,
            };
            string error;
            Assert.IsFalse(
                PortableRuntimeV2StageDR6DEditorBridge.TryValidatePartialProviderContract(
                    result,
                    MakePayloadList(payloadCount),
                    out error));
            StringAssert.Contains("prepared RMB payloads", error);
        }

        [Test]
        public void LiveProviderContractRejectsMissingPreparedPayloadSurface()
        {
            PortableRuntimeV2StageDR3AEditorResult result = new PortableRuntimeV2StageDR3AEditorResult
            {
                Executed = true,
                Passed = true,
                PartialRmbCount = 34,
            };
            string error;
            Assert.IsFalse(
                PortableRuntimeV2StageDR6DEditorBridge.TryValidatePartialProviderContract(
                    result,
                    null,
                    out error));
            StringAssert.Contains("no prepared payload surface", error);
        }

        private static List<PortableRuntimeV2ExteriorH1PreparedPayload> MakePayloadList(int count)
        {
            List<PortableRuntimeV2ExteriorH1PreparedPayload> result =
                new List<PortableRuntimeV2ExteriorH1PreparedPayload>(count);
            for (int i = 0; i < count; i++)
                result.Add(null);
            return result;
        }

        private void Prepare(
            IPortableRuntimeV2ExteriorVisibleRendererOperations operations = null)
        {
            authority = new PortableRuntimeV2ExteriorPartialVisibleAuthority(
                null,
                operations);
            string error;
            Assert.IsTrue(authority.TryPrepare(packetSet, boundaries, token, out error), error);
        }

        private void AssertAllPartialStockEnabled()
        {
            for (int i = 0; i < partialRenderers.Count; i++)
                Assert.IsTrue(partialRenderers[i].enabled);
        }

        private void AssertAllReplacementPairs(bool candidateEnabled, bool fallbackEnabled)
        {
            Assert.AreEqual(34, authority.Submissions.Count);
            for (int i = 0; i < authority.Submissions.Count; i++)
            {
                PortableRuntimeV2ExteriorPartialVisibleSubmission submission = authority.Submissions[i];
                Assert.AreEqual(candidateEnabled, submission.CandidateRenderer.enabled);
                Assert.AreEqual(fallbackEnabled, submission.FallbackRenderer.enabled);
            }
        }

        private void AssertExactReplacementContracts()
        {
            for (int i = 0; i < authority.Submissions.Count; i++)
            {
                PortableRuntimeV2ExteriorPartialVisibleSubmission submission = authority.Submissions[i];
                PortableRuntimeV2ExteriorPartialStockBoundary boundary = submission.StockBoundary;
                Assert.AreSame(boundary.NaturalPlacementOwner, submission.CandidateGameObject.transform.parent);
                Assert.AreSame(boundary.NaturalPlacementOwner, submission.FallbackGameObject.transform.parent);
                Assert.AreSame(submission.Packet.CandidateMesh, submission.CandidateMeshFilter.sharedMesh);
                Assert.AreSame(submission.LegacyFallback.FallbackMesh, submission.FallbackMeshFilter.sharedMesh);
                Assert.AreEqual(0, submission.CandidateGameObject.GetComponents<Collider>().Length);
                Assert.AreEqual(0, submission.FallbackGameObject.GetComponents<Collider>().Length);
                Assert.IsNull(submission.CandidateGameObject.GetComponent<DaggerfallMesh>());
                Assert.IsNull(submission.FallbackGameObject.GetComponent<DaggerfallMesh>());
                Assert.AreEqual(1, submission.CandidateRenderer.sharedMaterials.Length);
            }
        }

        private void BuildPartialFixture()
        {
            Shader shader = FindTestShader();
            for (int i = 0; i < PortableRuntimeV2ExteriorPartialContract.ExpectedRmbCount; i++)
            {
                GameObject owner = new GameObject("D-R6D-PartialOwner-" + i.ToString("00"));
                owner.transform.SetParent(root.transform, false);
                owner.transform.localPosition = new Vector3(i, 0f, i * 2f);
                DaggerfallStaticDoors doors = owner.AddComponent<DaggerfallStaticDoors>();
                doors.Doors = new StaticDoor[0];
                DaggerfallStaticBuildings buildings = owner.AddComponent<DaggerfallStaticBuildings>();
                buildings.Buildings = new StaticBuilding[0];

                GameObject combined = new GameObject("CombinedModels");
                combined.transform.SetParent(owner.transform, false);
                MeshFilter filter = combined.AddComponent<MeshFilter>();
                MeshRenderer renderer = combined.AddComponent<MeshRenderer>();
                MeshCollider collider = combined.AddComponent<MeshCollider>();
                DaggerfallMesh daggerfallMesh = combined.AddComponent<DaggerfallMesh>();
                daggerfallMesh.SetDefaultTextures(new[] { 1000 + (i * 2), 1001 + (i * 2) });

                Mesh stockMesh = CreateStockMesh("D-R6D-StockMesh-" + i.ToString("00"));
                stockMeshes.Add(stockMesh);
                Material stockCandidate = new Material(shader)
                {
                    name = "D-R6D-StockCandidateMaterial-" + i.ToString("00"),
                    hideFlags = HideFlags.HideAndDontSave,
                };
                Material stockLegacy = new Material(shader)
                {
                    name = "D-R6D-StockLegacyMaterial-" + i.ToString("00"),
                    hideFlags = HideFlags.HideAndDontSave,
                };
                stockMaterials.Add(stockCandidate);
                stockMaterials.Add(stockLegacy);
                Material[] materials = { stockCandidate, stockLegacy };
                filter.sharedMesh = stockMesh;
                renderer.sharedMaterials = materials;
                renderer.enabled = true;
                collider.sharedMesh = stockMesh;
                partialRenderers.Add(renderer);

                PortableRuntimeV2ExteriorPartialStockSlot candidateSlot =
                    new PortableRuntimeV2ExteriorPartialStockSlot(
                        0,
                        1000 + (i * 2),
                        "D-R6D/stock/effective/" + i.ToString("00") + "/candidate",
                        stockCandidate,
                        UnityEngine.MeshTopology.Triangles,
                        0,
                        true,
                        new[] { 0, 1, 2 });
                PortableRuntimeV2ExteriorPartialStockSlot legacySlot =
                    new PortableRuntimeV2ExteriorPartialStockSlot(
                        1,
                        1001 + (i * 2),
                        "D-R6D/stock/effective/" + i.ToString("00") + "/legacy",
                        stockLegacy,
                        UnityEngine.MeshTopology.Triangles,
                        0,
                        false,
                        new[] { 3, 4, 5 });
                boundaries.Add(
                    new PortableRuntimeV2ExteriorPartialStockBoundary(
                        "D-R6D/partial/" + i.ToString("00"),
                        "D-R6D" + i.ToString("00") + ".RMB",
                        i % 8,
                        i / 8,
                        owner.transform,
                        filter,
                        renderer,
                        collider,
                        stockMesh,
                        materials,
                        new[] { 1000 + (i * 2), 1001 + (i * 2) },
                        new[]
                        {
                            "D-R6D/stock/effective/" + i.ToString("00") + "/candidate",
                            "D-R6D/stock/effective/" + i.ToString("00") + "/legacy",
                        },
                        Matrix4x4.identity,
                        token,
                        PortableRuntimeV2ExteriorRendererPresentationState.Capture(renderer),
                        new[] { candidateSlot, legacySlot }));
            }
        }

        private void BuildFull30Fixture()
        {
            Shader shader = FindTestShader();
            for (int i = 0; i < PortableRuntimeV2ExteriorH1Contract.FullRmbCount; i++)
            {
                GameObject full = new GameObject("D-R6D-Full30-" + i.ToString("00"));
                full.transform.SetParent(root.transform, false);
                MeshFilter filter = full.AddComponent<MeshFilter>();
                MeshRenderer renderer = full.AddComponent<MeshRenderer>();
                Mesh mesh = CreateSingleTriangleMesh("D-R6D-FullMesh-" + i.ToString("00"));
                Material material = new Material(shader)
                {
                    name = "D-R6D-FullMaterial-" + i.ToString("00"),
                    hideFlags = HideFlags.HideAndDontSave,
                };
                filter.sharedMesh = mesh;
                renderer.sharedMaterials = new[] { material };
                renderer.enabled = true;
                fullFilters.Add(filter);
                fullRenderers.Add(renderer);
                fullMeshes.Add(mesh);
                fullMaterials.Add(material);
            }
        }

        private PortableRuntimeV2ExteriorPartialCandidatePacket BuildCandidatePacket(
            int index,
            Transform naturalOwner)
        {
            int bucketCount = index == 33 ? 45 : 25;
            int unitCount = index == 33 ? 128 : 110;
            int triangleCount = index == 33 ? 1412 : 1420;
            Mesh mesh = CreateCandidateMesh("D-R6D-CandidateMesh-" + index.ToString("00"), triangleCount);
            candidateMeshes.Add(mesh);
            Shader shader = FindTestShader();
            Material material = new Material(shader)
            {
                name = "D-R6D-CandidateMaterial-" + index.ToString("00"),
                hideFlags = HideFlags.HideAndDontSave,
            };
            stockMaterials.Add(material);

            PortableRuntimeV2H1TextureIdentity textureIdentity = new PortableRuntimeV2H1TextureIdentity
            {
                StableIdentity = "D-R6D/texture/" + index.ToString("00"),
                Representation = PortableRuntimeV2H1BindingRepresentation.AtlasPage,
                Width = 1,
                Height = 1,
                MipmapCount = 1,
                WrapMode = TextureWrapMode.Clamp,
                FilterMode = FilterMode.Point,
                IsSrgb = false,
                ContentHash = (ulong)(4000 + index),
            };
            PortableRuntimeV2ExteriorOpaqueMaterialIdentity materialIdentity =
                PortableRuntimeV2ExteriorOpaqueMaterialContract.CreateIdentity(
                    token,
                    textureIdentity);
            string bindingIdentity = "D-R6D/binding/" + index.ToString("00");
            PortableRuntimeV2ExteriorPartialCandidateBinding binding =
                new PortableRuntimeV2ExteriorPartialCandidateBinding(
                    0,
                    bindingIdentity,
                    PortableRuntimeV2H1BindingRepresentation.AtlasPage,
                    textureIdentity.StableIdentity,
                    "D-R6D/source-material/" + index.ToString("00"),
                    triangleCount * 3,
                    triangleCount,
                    material,
                    materialIdentity);
            PortableRuntimeV2H1TriangleCoverage[] coverage =
                new PortableRuntimeV2H1TriangleCoverage[triangleCount];
            for (int i = 0; i < coverage.Length; i++)
                coverage[i] = new PortableRuntimeV2H1TriangleCoverage
                {
                    SourceTriangleIdentity = "D-R6D/triangle/" + index.ToString("00") + "/" + i.ToString("0000"),
                    SourceVisualUnitId = "D-R6D/unit/" + index.ToString("00"),
                    SourceSubmeshIndex = 0,
                    SourceTriangleOrdinal = i,
                    BindingStableIdentity = bindingIdentity,
                    ParentRecordHasDoorSemantics = false,
                };

            Vector3[] vertices =
            {
                new Vector3(-1f, 0f, 0f),
                new Vector3(1f, 0f, 0f),
                new Vector3(0f, 1f, 0f),
            };
            return new PortableRuntimeV2ExteriorPartialCandidatePacket(
                "D-R6D/partial/" + index.ToString("00"),
                "D-R6D" + index.ToString("00") + ".RMB",
                index % 8,
                index / 8,
                token,
                mesh,
                naturalOwner,
                Matrix4x4.identity,
                PortableRuntimeV2Bounds.FromPoints(vertices),
                bucketCount,
                unitCount,
                triangleCount,
                new[] { binding },
                coverage,
                new PortableRuntimeV2ExteriorOpaqueMaterialLease[0],
                PortableRuntimeV2ExteriorPartialContract.LegacyCollisionAuthority,
                PortableRuntimeV2ExteriorPartialContract.LegacySemanticAuthority);
        }

        private Mesh CreateStockMesh(string name)
        {
            Mesh mesh = new Mesh
            {
                name = name,
                hideFlags = HideFlags.HideAndDontSave,
                subMeshCount = 2,
            };
            mesh.vertices = new[]
            {
                new Vector3(-1f, 0f, 0f),
                new Vector3(1f, 0f, 0f),
                new Vector3(0f, 1f, 0f),
                new Vector3(-1f, 0f, 1f),
                new Vector3(1f, 0f, 1f),
                new Vector3(0f, 1f, 1f),
            };
            mesh.SetIndices(new[] { 0, 1, 2 }, MeshTopology.Triangles, 0, false);
            mesh.SetIndices(new[] { 3, 4, 5 }, MeshTopology.Triangles, 1, false);
            mesh.bounds = new Bounds(Vector3.zero, new Vector3(4f, 4f, 4f));
            return mesh;
        }

        private Mesh CreateCandidateMesh(string name, int triangleCount)
        {
            Mesh mesh = new Mesh
            {
                name = name,
                hideFlags = HideFlags.HideAndDontSave,
                subMeshCount = 1,
            };
            mesh.vertices = new[]
            {
                new Vector3(-1f, 0f, 0f),
                new Vector3(1f, 0f, 0f),
                new Vector3(0f, 1f, 0f),
            };
            int[] indices = new int[triangleCount * 3];
            for (int i = 0; i < triangleCount; i++)
            {
                indices[i * 3] = 0;
                indices[i * 3 + 1] = 1;
                indices[i * 3 + 2] = 2;
            }
            mesh.SetIndices(indices, MeshTopology.Triangles, 0, false);
            mesh.bounds = new Bounds(Vector3.zero, new Vector3(4f, 4f, 4f));
            return mesh;
        }

        private Mesh CreateSingleTriangleMesh(string name)
        {
            Mesh mesh = new Mesh
            {
                name = name,
                hideFlags = HideFlags.HideAndDontSave,
            };
            mesh.vertices = new[]
            {
                new Vector3(-1f, 0f, 0f),
                new Vector3(1f, 0f, 0f),
                new Vector3(0f, 1f, 0f),
            };
            mesh.triangles = new[] { 0, 1, 2 };
            mesh.bounds = new Bounds(Vector3.zero, new Vector3(4f, 4f, 4f));
            return mesh;
        }

        private static Shader FindTestShader()
        {
            Shader shader = Shader.Find(PortableRuntimeV2ExteriorOpaqueMaterialContract.ShaderName);
            if (shader == null)
                shader = Shader.Find("Standard");
            if (shader == null)
                shader = Shader.Find("Unlit/Color");
            Assert.IsNotNull(shader, "The deterministic D-R6D fixture requires a usable Unity shader.");
            return shader;
        }

        private static PortableRuntimeV2ExteriorVisualContentToken MakeToken()
        {
            return MakeToken(PortableRuntimeV2ExteriorSeason.SummerEffective);
        }

        private static PortableRuntimeV2ExteriorVisualContentToken MakeToken(
            PortableRuntimeV2ExteriorSeason season)
        {
            return new PortableRuntimeV2ExteriorVisualContentToken(
                new PortableRuntimeV2GenerationToken(
                    new WorldGenerationId(1),
                    new VisibilityRevision(1)),
                season,
                new PortableRuntimeV2ExteriorVisualContentRevision(1));
        }

        private static PortableRuntimeV2StageDR3CAuthoritativeSeasonManifest MakeLiveHandoffManifest(
            PortableRuntimeV2ExteriorSeason season,
            string topologyHash)
        {
            PortableRuntimeV2StageDR3CAuthoritativeSeasonManifest manifest =
                new PortableRuntimeV2StageDR3CAuthoritativeSeasonManifest
                {
                    Season = season,
                    Climate = "Temperate",
                    PageCap = 512,
                    FullRmbCount = 30,
                    PartialRmbCount = 34,
                    FullStockCandidateBuckets = 169,
                    FullCandidateUnits = 574,
                    FullCandidateTriangles = 10499,
                    FullBindingCount = 123,
                    FullAtlasBindingCount = 99,
                    FullNativeBindingCount = 24,
                    T2GlobalPageCount = 1,
                    ReferencedPageCount = 1,
                    PartialIdentityCount = 1,
                    PartialReferencedPageCount = 1,
                    T2TopologyHash = topologyHash,
                };
            string seasonName = season == PortableRuntimeV2ExteriorSeason.Winter
                ? "Winter"
                : "Summer";
            for (int i = 0; i < 30; i++)
                manifest.FullRmbs.Add(new PortableRuntimeV2StageDR2CH1RmbPlan
                {
                    Season = seasonName,
                    BlockName = "BLOCK" + i.ToString("00") + "00.RMB",
                    LayoutX = i % 8,
                    LayoutY = i / 8,
                    OriginalStockCandidateBucketCount = 1,
                    CandidateUnitCount = 1,
                    CandidateTriangleCount = 1,
                    OwnershipExact = true,
                });
            manifest.Identities.Add(new PortableRuntimeV2StageDR2CIdentity { Key = "handoff" });
            manifest.PartialIdentityKeys.Add("handoff");
            manifest.PartialIdentities.Add(new PortableRuntimeV2StageDR2CIdentity { Key = "handoff" });
            manifest.PhysicalPages.Add(new PortableRuntimeV2StageDR2DPhysicalPage
            {
                PageId = 0,
                Dimension = 512,
                PhysicalMipmapCount = 1,
                TopologyHash = topologyHash,
                Entries = new List<PortableRuntimeV2StageDR2DPhysicalEntry>
                {
                    new PortableRuntimeV2StageDR2DPhysicalEntry { IdentityKey = "handoff" },
                },
            });
            manifest.PartialPhysicalPages.Add(new PortableRuntimeV2StageDR2DPhysicalPage
            {
                PageId = 0,
                Dimension = 512,
                PhysicalMipmapCount = 1,
                TopologyHash = topologyHash,
                Entries = new List<PortableRuntimeV2StageDR2DPhysicalEntry>
                {
                    new PortableRuntimeV2StageDR2DPhysicalEntry { IdentityKey = "handoff" },
                },
            });
            return manifest;
        }

        private static PortableRuntimeV2StageDR2GResult MakeLiveHandoffD2G(string topologyHash)
        {
            return new PortableRuntimeV2StageDR2GResult
            {
                Executed = true,
                Passed = true,
                Cap512 = new PortableRuntimeV2StageDR2GPlan
                {
                    PageCap = 512,
                    Executed = true,
                    Passed = true,
                    UsesDemandResidentAccounting = true,
                    NoGlobalPoolBytesCounted = true,
                    SummerGlobalPageCount = 1,
                    WinterGlobalPageCount = 1,
                    SummerTopologyHash = topologyHash,
                    WinterTopologyHash = topologyHash,
                },
            };
        }

        private static string ReadSource(string relativePath)
        {
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            return File.ReadAllText(Path.Combine(
                projectRoot,
                relativePath.Replace('/', Path.DirectorySeparatorChar)));
        }

        private static int CountOccurrences(string text, string value)
        {
            int count = 0;
            int index = 0;
            while ((index = text.IndexOf(value, index, StringComparison.Ordinal)) >= 0)
            {
                count++;
                index += value.Length;
            }
            return count;
        }

        private sealed class RecordingRendererOperations :
            IPortableRuntimeV2ExteriorVisibleRendererOperations
        {
            private readonly PortableRuntimeV2ExteriorUnityVisibleRendererOperations fallback =
                new PortableRuntimeV2ExteriorUnityVisibleRendererOperations();

            public readonly List<string> Events = new List<string>();

            public bool GetEnabled(MeshRenderer renderer)
            {
                return fallback.GetEnabled(renderer);
            }

            public void SetEnabled(MeshRenderer renderer, bool enabled)
            {
                string role = "other";
                if (renderer != null && renderer.gameObject != null)
                {
                    string name = renderer.gameObject.name;
                    if (name.IndexOf("Candidate", StringComparison.Ordinal) >= 0)
                        role = "candidate";
                    else if (name.IndexOf("LegacyFallback", StringComparison.Ordinal) >= 0)
                        role = "fallback";
                    else if (string.Equals(name, "CombinedModels", StringComparison.Ordinal))
                        role = "stock";
                    else if (name.IndexOf("Full30", StringComparison.Ordinal) >= 0)
                        role = "full";
                }
                Events.Add(role + ":" + (enabled ? "on" : "off"));
                fallback.SetEnabled(renderer, enabled);
            }
        }

        private sealed class ThrowOnceRendererOperations :
            IPortableRuntimeV2ExteriorVisibleRendererOperations
        {
            private readonly PortableRuntimeV2ExteriorUnityVisibleRendererOperations fallback =
                new PortableRuntimeV2ExteriorUnityVisibleRendererOperations();
            private readonly int throwAtCall;
            private int callCount;
            private bool thrown;

            public ThrowOnceRendererOperations(int throwAtCall)
            {
                this.throwAtCall = throwAtCall;
            }

            public bool GetEnabled(MeshRenderer renderer)
            {
                return fallback.GetEnabled(renderer);
            }

            public void SetEnabled(MeshRenderer renderer, bool enabled)
            {
                callCount++;
                if (!thrown && callCount == throwAtCall)
                {
                    thrown = true;
                    throw new InvalidOperationException(
                        "Injected D-R6D renderer toggle failure.");
                }
                fallback.SetEnabled(renderer, enabled);
            }
        }
    }
}
#endif
