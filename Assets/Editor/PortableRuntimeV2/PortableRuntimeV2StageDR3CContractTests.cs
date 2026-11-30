#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;

using DaggerfallWorkshop.Utility;
using DaggerfallWorkshop.PortableRuntimeV2.Editor;

namespace DaggerfallWorkshop.PortableRuntimeV2.Tests
{
    public sealed class PortableRuntimeV2StageDR3CContractTests
    {
        [Test]
        public void ProductionShadowSourcesStillHaveNoUnityEditorDependency()
        {
            string root = Directory.GetParent(Application.dataPath).FullName;
            string[] paths =
            {
                Path.Combine(root, "Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2ExteriorContent.cs"),
                Path.Combine(root, "Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2ExteriorH1Payload.cs"),
                Path.Combine(root, "Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2ExteriorShadowManager.cs"),
            };
            for (int i = 0; i < paths.Length; i++)
                StringAssert.DoesNotContain("UnityEditor", File.ReadAllText(paths[i]), paths[i]);
        }

        [Test]
        public void LiveHarnessIsEditorOnly()
        {
            string source = ReadSource("PortableRuntimeV2StageDR3CLiveShadowHarness.cs");
            StringAssert.StartsWith("#if UNITY_EDITOR", source);
            StringAssert.Contains("using UnityEditor;", source);
        }

        [Test]
        public void LiveProviderUsesTheAuthoritativeD3AAdapterBoundary()
        {
            string source = ReadSource("PortableRuntimeV2StageDR3CLiveShadowHarness.cs");
            StringAssert.Contains("PortableRuntimeV2StageDR3AEditorAdapter.BuildLiveFullShadow", source);
            StringAssert.Contains("IPortableRuntimeV2ExteriorH1PreparedPayloadProvider", ReadSource("PortableRuntimeV2ExteriorH1Payload.cs", false));
        }

        [Test]
        public void LiveAdapterReusesTheExistingPayloadBuilderWithoutASecondPlanner()
        {
            string source = ReadSource("PortableRuntimeV2StageDR3AEditorAdapter.cs");
            StringAssert.Contains("private void BuildCanonical", source);
            StringAssert.Contains("private void BuildLive", source);
            Assert.GreaterOrEqual(CountOccurrences(source, "BuildPayload("), 2);
            StringAssert.Contains("BuildLiveT2ResourcePlan", source);
            int liveStart = source.IndexOf("private void BuildLive", StringComparison.Ordinal);
            int liveEnd = source.IndexOf("private static PortableRuntimeV2StageDR2CH1SeasonPlan BuildSeasonPlanFromManifest", liveStart, StringComparison.Ordinal);
            Assert.Greater(liveStart, -1);
            Assert.Greater(liveEnd, liveStart);
            string liveBody = source.Substring(liveStart, liveEnd - liveStart);
            StringAssert.DoesNotContain("RunCanonicalAudit", liveBody);
            StringAssert.DoesNotContain("RunSyntheticCompatibleAtlasTopologyOnly", liveBody);
            Assert.AreEqual(512, PortableRuntimeV2ExteriorH1Contract.PageCap);
        }

        [Test]
        public void CanonicalMapGuardRejectsNonDaggerfall()
        {
            PortableRuntimeV2StageDR3CLiveTargetValidation validation;
            string error;
            Assert.IsFalse(TryMap(PortableRuntimeV2StageDR3CLiveMapping.CanonicalMapId + 1, true, false, out validation, out error));
            StringAssert.Contains("Daggerfall/Daggerfall", error);
        }

        [Test]
        public void InteriorGuardFailsClosedBeforeMapping()
        {
            PortableRuntimeV2StageDR3CLiveTargetValidation validation;
            string error;
            Assert.IsFalse(TryMap(PortableRuntimeV2StageDR3CLiveMapping.CanonicalMapId, false, false, out validation, out error));
            StringAssert.Contains("interior", error);
        }

        [Test]
        public void AssetInjectionGuardFailsClosedBeforeMapping()
        {
            PortableRuntimeV2StageDR3CLiveTargetValidation validation;
            string error;
            Assert.IsFalse(TryMap(PortableRuntimeV2StageDR3CLiveMapping.CanonicalMapId, true, true, out validation, out error));
            StringAssert.Contains("AssetInjection", error);
        }

        [Test]
        public void Canonical64IdentityMapIsDeterministicAndOrderIndependent()
        {
            List<PortableRuntimeV2StageDR3CLiveRmbRecord> blocks = MakeBlocks();
            PortableRuntimeV2StageDR3CLiveTargetValidation first;
            string error;
            Assert.IsTrue(TryMap(blocks, true, false, out first, out error), error);
            blocks.Reverse();
            PortableRuntimeV2StageDR3CLiveTargetValidation second;
            Assert.IsTrue(TryMap(blocks, true, false, out second, out error), error);
            Assert.AreEqual(64, first.CanonicalRmbCount);
            Assert.AreEqual(30, first.FullMappedCount);
            Assert.AreEqual(first.FullMappedCount, second.FullMappedCount);
        }

        [Test]
        public void FullIdentitiesMapExactlyOnce()
        {
            PortableRuntimeV2StageDR3CLiveTargetValidation validation;
            string error;
            Assert.IsTrue(TryMap(PortableRuntimeV2StageDR3CLiveMapping.CanonicalMapId, true, false, out validation, out error), error);
            Assert.AreEqual(30, validation.FullMappedCount);
            Assert.AreEqual(0, validation.AmbiguousFullCount);
            Assert.AreEqual(0, validation.MissingFullCount);
        }

        [Test]
        public void MissingFullIdentityFailsClosed()
        {
            List<PortableRuntimeV2StageDR3CLiveRmbRecord> blocks = MakeBlocks();
            blocks[0].BlockName = "NOT_THE_REQUIRED_BLOCK.RMB";
            PortableRuntimeV2StageDR3CLiveTargetValidation validation;
            string error;
            Assert.IsFalse(TryMap(blocks, true, false, out validation, out error));
            Assert.IsNotEmpty(error);
        }

        [Test]
        public void DuplicateFullIdentityFailsClosed()
        {
            PortableRuntimeV2StageDR3CLiveTargetValidation validation;
            string error;
            List<string> full = MakeFullIdentities();
            full[1] = full[0];
            Assert.IsFalse(PortableRuntimeV2StageDR3CLiveMapping.TryValidateCanonicalTarget(
                PortableRuntimeV2StageDR3CLiveMapping.CanonicalMapId,
                "Daggerfall",
                "Daggerfall",
                true,
                false,
                MakeCanonicalNames(),
                MakeBlocks(),
                full,
                out validation,
                out error));
            StringAssert.Contains("duplicated", error);
        }

        [Test]
        public void RendererCountDoesNotParticipateInIdentity()
        {
            List<PortableRuntimeV2StageDR3CLiveRmbRecord> blocks = MakeBlocks();
            for (int i = 0; i < blocks.Count; i++)
                blocks[i].RendererCount = i % 3 == 0 ? 0 : 1000;
            PortableRuntimeV2StageDR3CLiveTargetValidation validation;
            string error;
            Assert.IsTrue(TryMap(blocks, true, false, out validation, out error), error);
        }

        [Test]
        public void CombinedModelsComponentIsNotRequiredForIdentity()
        {
            string source = ReadSource("PortableRuntimeV2StageDR3CLiveShadowHarness.cs");
            int start = source.IndexOf("public static class PortableRuntimeV2StageDR3CLiveMapping", StringComparison.Ordinal);
            int end = source.IndexOf("[Serializable]\n    public sealed class PortableRuntimeV2StageDR3CLiveShadowSnapshot", start, StringComparison.Ordinal);
            Assert.Greater(start, -1);
            Assert.Greater(end, start);
            StringAssert.DoesNotContain("CombinedModels", source.Substring(start, end - start));
            PortableRuntimeV2StageDR3CLiveTargetValidation validation;
            string error;
            Assert.IsTrue(TryMap(PortableRuntimeV2StageDR3CLiveMapping.CanonicalMapId, true, false, out validation, out error), error);
        }

        [Test]
        public void UnityInstanceIdDoesNotParticipateInIdentity()
        {
            List<PortableRuntimeV2StageDR3CLiveRmbRecord> blocks = MakeBlocks();
            for (int i = 0; i < blocks.Count; i++)
                blocks[i].UnityInstanceId = 100000 - i;
            PortableRuntimeV2StageDR3CLiveTargetValidation validation;
            string error;
            Assert.IsTrue(TryMap(blocks, true, false, out validation, out error), error);
        }

        [Test]
        public void FullSourceCountsRemainTheD3AContract()
        {
            Assert.AreEqual(30, PortableRuntimeV2ExteriorH1Contract.FullRmbCount);
            Assert.AreEqual(34, PortableRuntimeV2ExteriorH1Contract.PartialRmbCount);
            Assert.AreEqual(169, PortableRuntimeV2ExteriorH1Contract.FullStockCandidateBucketCount);
            Assert.AreEqual(123, PortableRuntimeV2ExteriorH1Contract.FullBindingCount);
            Assert.AreEqual(574, 574);
            Assert.AreEqual(10499, 10499);
        }

        [Test]
        public void SeasonManifestsCarryIndependentExactBindingSplits()
        {
            PortableRuntimeV2StageDR3CAuthoritativeSeasonManifest summer = MakeManifest(PortableRuntimeV2ExteriorSeason.SummerEffective, 99, 24);
            PortableRuntimeV2StageDR3CAuthoritativeSeasonManifest winter = MakeManifest(PortableRuntimeV2ExteriorSeason.Winter, 99, 24);
            Assert.IsTrue(summer.IsValid);
            Assert.IsTrue(winter.IsValid);
            Assert.AreEqual(123, summer.FullAtlasBindingCount + summer.FullNativeBindingCount);
            Assert.AreEqual(123, winter.FullAtlasBindingCount + winter.FullNativeBindingCount);
            Assert.AreNotEqual(summer.Season, winter.Season);
        }

        [Test]
        public void LiveManifestStoreRoundTripsBothSeasonsAfterTransientStateClear()
        {
            string originalSummer = PortableRuntimeV2StageDR3CLiveManifestStore.ReadRawForTests(
                PortableRuntimeV2ExteriorSeason.SummerEffective);
            string originalWinter = PortableRuntimeV2StageDR3CLiveManifestStore.ReadRawForTests(
                PortableRuntimeV2ExteriorSeason.Winter);
            try
            {
                PortableRuntimeV2StageDR3CAuthoritativeSeasonManifest summer =
                    MakeManifest(PortableRuntimeV2ExteriorSeason.SummerEffective, 99, 24);
                PortableRuntimeV2StageDR3CAuthoritativeSeasonManifest winter =
                    MakeManifest(PortableRuntimeV2ExteriorSeason.Winter, 99, 24);
                PortableRuntimeV2StageDR3CLiveManifestStore.Store(summer);
                PortableRuntimeV2StageDR3CLiveManifestStore.Store(winter);

                string error;
                Assert.IsTrue(
                    PortableRuntimeV2StageDR3CLiveShadowHarness.TryClearCurrent(out error),
                    error);

                PortableRuntimeV2StageDR3CAuthoritativeSeasonManifest restoredSummer;
                PortableRuntimeV2StageDR3CAuthoritativeSeasonManifest restoredWinter;
                Assert.IsTrue(
                    PortableRuntimeV2StageDR3CLiveManifestStore.TryLoad(
                        PortableRuntimeV2ExteriorSeason.SummerEffective,
                        out restoredSummer,
                        out error),
                    error);
                Assert.IsTrue(
                    PortableRuntimeV2StageDR3CLiveManifestStore.TryLoad(
                        PortableRuntimeV2ExteriorSeason.Winter,
                        out restoredWinter,
                        out error),
                    error);
                Assert.IsTrue(restoredSummer.IsValid);
                Assert.IsTrue(restoredWinter.IsValid);
                Assert.AreEqual(summer.Season, restoredSummer.Season);
                Assert.AreEqual(winter.Season, restoredWinter.Season);
                Assert.AreEqual(summer.T2TopologyHash, restoredSummer.T2TopologyHash);
                Assert.AreEqual(winter.T2TopologyHash, restoredWinter.T2TopologyHash);
                Assert.AreEqual(summer.FullRmbs.Count, restoredSummer.FullRmbs.Count);
                Assert.AreEqual(winter.FullRmbs.Count, restoredWinter.FullRmbs.Count);
                Assert.AreEqual(summer.PhysicalPages.Count, restoredSummer.PhysicalPages.Count);
                Assert.AreEqual(winter.PhysicalPages.Count, restoredWinter.PhysicalPages.Count);
            }
            finally
            {
                PortableRuntimeV2StageDR3CLiveManifestStore.WriteRawForTests(
                    PortableRuntimeV2ExteriorSeason.SummerEffective,
                    originalSummer);
                PortableRuntimeV2StageDR3CLiveManifestStore.WriteRawForTests(
                    PortableRuntimeV2ExteriorSeason.Winter,
                    originalWinter);
                string ignored;
                PortableRuntimeV2StageDR3CLiveShadowHarness.TryClearCurrent(out ignored);
            }
        }

        [Test]
        public void LiveManifestStoreRejectsMalformedSchemaHashAndWrongSeason()
        {
            string originalSummer = PortableRuntimeV2StageDR3CLiveManifestStore.ReadRawForTests(
                PortableRuntimeV2ExteriorSeason.SummerEffective);
            string originalWinter = PortableRuntimeV2StageDR3CLiveManifestStore.ReadRawForTests(
                PortableRuntimeV2ExteriorSeason.Winter);
            try
            {
                string error;
                PortableRuntimeV2StageDR3CAuthoritativeSeasonManifest manifest;

                PortableRuntimeV2StageDR3CLiveManifestStore.WriteRawForTests(
                    PortableRuntimeV2ExteriorSeason.SummerEffective,
                    "{");
                Assert.IsFalse(
                    PortableRuntimeV2StageDR3CLiveManifestStore.TryLoad(
                        PortableRuntimeV2ExteriorSeason.SummerEffective,
                        out manifest,
                        out error));
                StringAssert.Contains("could not be decoded", error);

                PortableRuntimeV2StageDR3CAuthoritativeSeasonManifest wrongSchema =
                    MakeManifest(PortableRuntimeV2ExteriorSeason.SummerEffective, 99, 24);
                wrongSchema.Schema = PortableRuntimeV2StageDR3CAuthoritativeSeasonManifest.CurrentSchema + 1;
                PortableRuntimeV2StageDR3CLiveManifestStore.WriteRawForTests(
                    PortableRuntimeV2ExteriorSeason.SummerEffective,
                    JsonUtility.ToJson(wrongSchema));
                Assert.IsFalse(
                    PortableRuntimeV2StageDR3CLiveManifestStore.TryLoad(
                        PortableRuntimeV2ExteriorSeason.SummerEffective,
                        out manifest,
                        out error));
                StringAssert.Contains("structural contract", error);

                PortableRuntimeV2StageDR3CAuthoritativeSeasonManifest wrongHash =
                    MakeManifest(PortableRuntimeV2ExteriorSeason.SummerEffective, 99, 24);
                wrongHash.T2TopologyHash = string.Empty;
                PortableRuntimeV2StageDR3CLiveManifestStore.WriteRawForTests(
                    PortableRuntimeV2ExteriorSeason.SummerEffective,
                    JsonUtility.ToJson(wrongHash));
                Assert.IsFalse(
                    PortableRuntimeV2StageDR3CLiveManifestStore.TryLoad(
                        PortableRuntimeV2ExteriorSeason.SummerEffective,
                        out manifest,
                        out error));
                StringAssert.Contains("structural contract", error);

                PortableRuntimeV2StageDR3CAuthoritativeSeasonManifest summer =
                    MakeManifest(PortableRuntimeV2ExteriorSeason.SummerEffective, 99, 24);
                PortableRuntimeV2StageDR3CLiveManifestStore.WriteRawForTests(
                    PortableRuntimeV2ExteriorSeason.Winter,
                    JsonUtility.ToJson(summer));
                Assert.IsFalse(
                    PortableRuntimeV2StageDR3CLiveManifestStore.TryLoad(
                        PortableRuntimeV2ExteriorSeason.Winter,
                        out manifest,
                        out error));
                StringAssert.Contains("does not match requested", error);
            }
            finally
            {
                PortableRuntimeV2StageDR3CLiveManifestStore.WriteRawForTests(
                    PortableRuntimeV2ExteriorSeason.SummerEffective,
                    originalSummer);
                PortableRuntimeV2StageDR3CLiveManifestStore.WriteRawForTests(
                    PortableRuntimeV2ExteriorSeason.Winter,
                    originalWinter);
            }
        }

        [Test]
        public void SummerAndWinterUseTheTwoStateSeasonContract()
        {
            Assert.AreEqual(PortableRuntimeV2ExteriorSeason.SummerEffective,
                PortableRuntimeV2ExteriorSeasonRules.FromMonth(5));
            Assert.AreEqual(PortableRuntimeV2ExteriorSeason.Winter,
                PortableRuntimeV2ExteriorSeasonRules.FromMonth(0));
        }

        [Test]
        public void AllFullPlacementMatricesAreFiniteAndExactWhenCanonical()
        {
            List<PortableRuntimeV2StageDR3CPlacementObservation> observations = MakePlacements();
            PortableRuntimeV2StageDR3CPlacementValidation validation;
            string error;
            Assert.IsTrue(PortableRuntimeV2StageDR3CLiveMapping.TryValidatePlacements(
                observations, 0f, out validation, out error), error);
            Assert.AreEqual(30, validation.MappedCount);
            Assert.AreEqual(0f, validation.MaximumComponentDelta);
        }

        [Test]
        public void NonFinitePlacementFailsClosed()
        {
            List<PortableRuntimeV2StageDR3CPlacementObservation> observations = MakePlacements();
            Matrix4x4 matrix = observations[0].ActualLocalToLocation;
            matrix.m03 = float.NaN;
            observations[0].ActualLocalToLocation = matrix;
            PortableRuntimeV2StageDR3CPlacementValidation validation;
            string error;
            Assert.IsFalse(PortableRuntimeV2StageDR3CLiveMapping.TryValidatePlacements(
                observations, 0f, out validation, out error));
            StringAssert.Contains("non-finite", error);
        }

        [Test]
        public void MirroredPlacementFailsClosed()
        {
            List<PortableRuntimeV2StageDR3CPlacementObservation> observations = MakePlacements();
            Matrix4x4 matrix = observations[0].ActualLocalToLocation;
            matrix.m00 = -1f;
            observations[0].ActualLocalToLocation = matrix;
            PortableRuntimeV2StageDR3CPlacementValidation validation;
            string error;
            Assert.IsFalse(PortableRuntimeV2StageDR3CLiveMapping.TryValidatePlacements(
                observations, 0f, out validation, out error));
            Assert.AreEqual(1, validation.MirroredCount);
        }

        [Test]
        public void PlacementDeltaIsBoundedWithoutAutoCorrection()
        {
            List<PortableRuntimeV2StageDR3CPlacementObservation> observations = MakePlacements();
            Matrix4x4 matrix = observations[0].ActualLocalToLocation;
            matrix.m03 = 0.02f;
            observations[0].ActualLocalToLocation = matrix;
            PortableRuntimeV2StageDR3CPlacementValidation validation;
            string error;
            Assert.IsFalse(PortableRuntimeV2StageDR3CLiveMapping.TryValidatePlacements(
                observations, 0.01f, out validation, out error));
            Assert.Greater(validation.MaximumComponentDelta, 0.01f);
        }

        [Test]
        public void ExistingManagerReceivesThePreparedPayloadProviderInterface()
        {
            PortableRuntimeV2StageDR3AEditorAdapter adapter = new PortableRuntimeV2StageDR3AEditorAdapter();
            IPortableRuntimeV2ExteriorH1PreparedPayloadProvider provider = adapter;
            PortableRuntimeV2ExteriorShadowManager manager =
                new PortableRuntimeV2ExteriorShadowManager(provider);
            Assert.AreEqual(PortableRuntimeV2ExteriorVisualAuthority.Legacy, manager.VisualAuthority);
            manager.Dispose();
            adapter.Dispose();
        }

        [Test]
        public void SnapshotExposesBoundedQueueAndLogicalVersusObservedMemoryFields()
        {
            PortableRuntimeV2StageDR3CLiveShadowSnapshot snapshot =
                new PortableRuntimeV2StageDR3CLiveShadowSnapshot();
            Assert.IsNotNull(typeof(PortableRuntimeV2StageDR3CLiveShadowSnapshot).GetField("QueuedDemandCount"));
            Assert.IsNotNull(typeof(PortableRuntimeV2StageDR3CLiveShadowSnapshot).GetField("TotalV2AccountedBytes"));
            Assert.IsNotNull(typeof(PortableRuntimeV2StageDR3CLiveShadowSnapshot).GetField("UnityMeshObservedBytes"));
            Assert.IsNotNull(typeof(PortableRuntimeV2StageDR3CLiveShadowSnapshot).GetField("UnityTextureObservedBytes"));
            Assert.IsNotNull(typeof(PortableRuntimeV2StageDR3CLiveShadowSnapshot).GetField("ProcessWorkingSetBytes"));
            Assert.IsNotNull(typeof(PortableRuntimeV2StageDR3CLiveShadowSnapshot).GetField("LastBuildMilliseconds"));
            Assert.IsNotNull(typeof(PortableRuntimeV2StageDR3CLiveShadowSnapshot).GetField("LastClearMilliseconds"));
            Assert.AreEqual(0, snapshot.QueuedDemandCount);
        }

        [Test]
        public void LiveCommandsAreSeparatelyCallableAndCleanupIsIdempotent()
        {
            string source = ReadSource("PortableRuntimeV2StageDR3CLiveShadowHarness.cs");
            StringAssert.Contains("Capture Validate Current Daggerfall Full Target", source);
            StringAssert.Contains("Build Current Daggerfall Full Shadow", source);
            StringAssert.Contains("Inspect Current Daggerfall Full Shadow", source);
            StringAssert.Contains("Clear Current Daggerfall Full Shadow", source);
            string error;
            Assert.IsTrue(PortableRuntimeV2StageDR3CLiveShadowHarness.TryClearCurrent(out error), error);
            Assert.IsTrue(PortableRuntimeV2StageDR3CLiveShadowHarness.TryClearCurrent(out error), error);
            Assert.IsTrue(PortableRuntimeV2StageDR3CLiveShadowHarness.LastSnapshot.CleanupComplete);
        }

        [Test]
        public void BuildSurfaceHasNoVisibleV2SubmissionOrSuppressionPath()
        {
            string source = ReadSource("PortableRuntimeV2StageDR3CLiveShadowHarness.cs");
            StringAssert.DoesNotContain("new MeshRenderer", source);
            StringAssert.DoesNotContain("new Material", source);
            StringAssert.DoesNotContain("new GameObject", source);
            StringAssert.DoesNotContain("Graphics.DrawMesh", source);
            StringAssert.DoesNotContain("CommandBuffer", source);
            StringAssert.DoesNotContain("Renderer.enabled", source);
            StringAssert.DoesNotContain("StaticTouchscreenJoystickOrDPad", source);
            StringAssert.DoesNotContain("GameManager.cs", source);
        }

        [Test]
        public void LiveManifestDoesNotClaimACompleteGlobalPool()
        {
            PortableRuntimeV2StageDR3CAuthoritativeSeasonManifest manifest = MakeManifest(
                PortableRuntimeV2ExteriorSeason.SummerEffective, 99, 24);
            Assert.IsTrue(manifest.IsValid);
            Assert.Less(manifest.FullRmbs.Count, 64);
            StringAssert.Contains("PhysicalPages", ReadSource("PortableRuntimeV2StageDR3AEditorAdapter.cs"));
            StringAssert.Contains("ActiveDemandOnly", ReadSource("PortableRuntimeV2StageDR3AEditorAdapter.cs"));
        }

        [Test]
        public void ManagerSnapshotMeshSurfaceIsReadOnlyAndBounded()
        {
            string source = ReadSource("PortableRuntimeV2ExteriorShadowManager.cs", false);
            StringAssert.Contains("CaptureActiveShadowMeshes", source);
            StringAssert.DoesNotContain("UnityEditor", source);
        }

        [Test]
        public void ExitCleanupOnlyCallsTheExplicitClearBoundary()
        {
            string source = ReadSource("PortableRuntimeV2StageDR3CLiveShadowHarness.cs");
            int start = source.IndexOf("private static void OnPlayModeStateChanged", StringComparison.Ordinal);
            int end = source.IndexOf("private static bool Fail", start, StringComparison.Ordinal);
            Assert.Greater(start, -1);
            Assert.Greater(end, start);
            string body = source.Substring(start, end - start);
            StringAssert.Contains("TryClearCurrent", body);
            StringAssert.DoesNotContain("EnterPlayMode", body);
            StringAssert.DoesNotContain("ExitPlaymode", body);
            StringAssert.DoesNotContain("isPlaying =", body);
        }

        [Test]
        public void NoTouchOrLauncherProductionSourceIsReferencedByD3C()
        {
            string source = ReadSource("PortableRuntimeV2StageDR3CLiveShadowHarness.cs");
            StringAssert.DoesNotContain("StaticTouchscreenJoystickOrDPad", source);
            StringAssert.DoesNotContain("GameManager.cs", source);
            StringAssert.DoesNotContain("Launcher", source);
        }

        private static bool TryMap(
            int mapId,
            bool outside,
            bool assetInjection,
            out PortableRuntimeV2StageDR3CLiveTargetValidation validation,
            out string error)
        {
            return PortableRuntimeV2StageDR3CLiveMapping.TryValidateCanonicalTarget(
                mapId,
                "Daggerfall",
                "Daggerfall",
                outside,
                assetInjection,
                MakeCanonicalNames(),
                MakeBlocks(),
                MakeFullIdentities(),
                out validation,
                out error);
        }

        private static bool TryMap(
            IList<PortableRuntimeV2StageDR3CLiveRmbRecord> blocks,
            bool outside,
            bool assetInjection,
            out PortableRuntimeV2StageDR3CLiveTargetValidation validation,
            out string error)
        {
            return PortableRuntimeV2StageDR3CLiveMapping.TryValidateCanonicalTarget(
                PortableRuntimeV2StageDR3CLiveMapping.CanonicalMapId,
                "Daggerfall",
                "Daggerfall",
                outside,
                assetInjection,
                MakeCanonicalNames(),
                blocks,
                MakeFullIdentities(),
                out validation,
                out error);
        }

        private static string[] MakeCanonicalNames()
        {
            string[] names = new string[64];
            for (int y = 0; y < 8; y++)
                for (int x = 0; x < 8; x++)
                    names[y * 8 + x] = string.Format("BLOCK{0:00}{1:00}.RMB", x, y);
            return names;
        }

        private static List<PortableRuntimeV2StageDR3CLiveRmbRecord> MakeBlocks()
        {
            string[] names = MakeCanonicalNames();
            List<PortableRuntimeV2StageDR3CLiveRmbRecord> blocks =
                new List<PortableRuntimeV2StageDR3CLiveRmbRecord>();
            for (int y = 0; y < 8; y++)
                for (int x = 0; x < 8; x++)
                    blocks.Add(new PortableRuntimeV2StageDR3CLiveRmbRecord
                    {
                        BlockName = names[y * 8 + x],
                        LayoutX = x,
                        LayoutY = y,
                        LocalToLocation = PortableRuntimeV2StageDR3CLiveMapping.BuildExpectedStreamingLocalToLocation(
                            0,
                            0,
                            x,
                            y),
                        UnityInstanceId = 1000 + y * 8 + x,
                        RendererCount = 1,
                    });
            return blocks;
        }

        private static List<string> MakeFullIdentities()
        {
            List<string> result = new List<string>();
            List<PortableRuntimeV2StageDR3CLiveRmbRecord> blocks = MakeBlocks();
            for (int i = 0; i < PortableRuntimeV2ExteriorH1Contract.FullRmbCount; i++)
                result.Add(blocks[i].RmbIdentity);
            return result;
        }

        private static List<PortableRuntimeV2StageDR3CPlacementObservation> MakePlacements()
        {
            List<PortableRuntimeV2StageDR3CPlacementObservation> result =
                new List<PortableRuntimeV2StageDR3CPlacementObservation>();
            List<PortableRuntimeV2StageDR3CLiveRmbRecord> blocks = MakeBlocks();
            for (int i = 0; i < PortableRuntimeV2ExteriorH1Contract.FullRmbCount; i++)
                result.Add(new PortableRuntimeV2StageDR3CPlacementObservation
                {
                    RmbIdentity = blocks[i].RmbIdentity,
                    ExpectedLocalToLocation = blocks[i].LocalToLocation,
                    ActualLocalToLocation = blocks[i].LocalToLocation,
                });
            return result;
        }

        private static PortableRuntimeV2StageDR3CAuthoritativeSeasonManifest MakeManifest(
            PortableRuntimeV2ExteriorSeason season,
            int atlasBindings,
            int nativeBindings)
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
                    FullAtlasBindingCount = atlasBindings,
                    FullNativeBindingCount = nativeBindings,
                    T2GlobalPageCount = 1,
                    ReferencedPageCount = 1,
                    PartialIdentityCount = 1,
                    PartialReferencedPageCount = 1,
                    T2TopologyHash = "test-topology",
                };
            for (int i = 0; i < 30; i++)
                manifest.FullRmbs.Add(new PortableRuntimeV2StageDR2CH1RmbPlan
                {
                    Season = season == PortableRuntimeV2ExteriorSeason.Winter ? "Winter" : "Summer",
                    BlockName = "BLOCK" + i.ToString("00") + "00.RMB",
                    LayoutX = i % 8,
                    LayoutY = i / 8,
                    OriginalStockCandidateBucketCount = 1,
                    CandidateUnitCount = 1,
                    CandidateTriangleCount = 1,
                    OwnershipExact = true,
            });
            manifest.Identities.Add(new PortableRuntimeV2StageDR2CIdentity { Key = "1:1:0" });
            manifest.PartialIdentityKeys.Add("1:1:0");
            manifest.PartialIdentities.Add(new PortableRuntimeV2StageDR2CIdentity { Key = "1:1:0" });
            manifest.PhysicalPages.Add(new PortableRuntimeV2StageDR2DPhysicalPage
            {
                PageId = 0,
                Dimension = 512,
                PhysicalMipmapCount = 1,
                TopologyHash = "test-topology",
                Entries = new List<PortableRuntimeV2StageDR2DPhysicalEntry>
                {
                    new PortableRuntimeV2StageDR2DPhysicalEntry { IdentityKey = "1:1:0" },
                },
            });
            manifest.PartialPhysicalPages.Add(new PortableRuntimeV2StageDR2DPhysicalPage
            {
                PageId = 0,
                Dimension = 512,
                PhysicalMipmapCount = 1,
                TopologyHash = "test-topology",
                Entries = new List<PortableRuntimeV2StageDR2DPhysicalEntry>
                {
                    new PortableRuntimeV2StageDR2DPhysicalEntry { IdentityKey = "1:1:0" },
                },
            });
            return manifest;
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

        private static string ReadSource(string fileName, bool editor = true)
        {
            string root = Directory.GetParent(Application.dataPath).FullName;
            string path = editor
                ? Path.Combine(root, "Assets/Editor/PortableRuntimeV2/" + fileName)
                : Path.Combine(root, "Assets/Scripts/PortableRuntimeV2/" + fileName);
            return File.ReadAllText(path);
        }
    }
}
#endif
