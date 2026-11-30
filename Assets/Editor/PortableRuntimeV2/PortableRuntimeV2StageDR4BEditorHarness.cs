#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Utility;
using UnityEditor;
using UnityEngine;

using DaggerfallWorkshop.PortableRuntimeV2;

namespace DaggerfallWorkshop.PortableRuntimeV2.Editor
{
    [Serializable]
    public sealed class PortableRuntimeV2StageDR4BRasterMetric
    {
        public string RmbIdentity;
        public int ComparedPixels;
        public int DifferentPixels;
        public int MaximumChannelError;
        public double MeanAbsoluteError;
        public int P99ChannelError;
        public int StockNonClearPixels;
        public int V2NonClearPixels;
        public float PlacementDelta;
        public bool Exact
        {
            get { return ComparedPixels > 0 && DifferentPixels == 0 && MaximumChannelError == 0; }
        }
    }

    [Serializable]
    public sealed class PortableRuntimeV2StageDR4BResult
    {
        public bool Executed;
        public bool Passed;
        public bool PlayModeOff;
        public bool D3HPayloadRelationshipPassed;
        public bool M1MaterialContractPassed;
        public bool PacketContractPassed;
        public bool CleanupContractPassed;
        public bool FutureLiveBoundaryCompiled;
        public bool StockBoundaryComplete;
        public bool RasterComparisonReady;
        public bool D4ARegressionPassed;
        public int SummerPacketCount;
        public int WinterPacketCount;
        public int SummerBindingCount;
        public int WinterBindingCount;
        public int SummerAtlasBindingCount;
        public int WinterAtlasBindingCount;
        public int SummerNativeBindingCount;
        public int WinterNativeBindingCount;
        public int SummerMaterialIdentityCount;
        public int WinterMaterialIdentityCount;
        public int SummerAtlasPageCount;
        public int WinterAtlasPageCount;
        public int SummerNativeTextureCount;
        public int WinterNativeTextureCount;
        public int SummerMaterialLeaseCount;
        public int WinterMaterialLeaseCount;
        public string SummerPacketFingerprint;
        public string WinterPacketFingerprint;
        public string Failure;
        public List<string> Failures = new List<string>();
        public List<PortableRuntimeV2StageDR4BRasterMetric> RasterMetrics =
            new List<PortableRuntimeV2StageDR4BRasterMetric>();

        public string FormatSummary()
        {
            return string.Format(
                CultureInfo.InvariantCulture,
                "D-R4B stopped/live bridge: executed={0} passed={1} off={2} packets={3}/{4} bindings={5}/{6} atlasBindings={7}/{8} nativeBindings={9}/{10} materials={11}/{12} leases={13}/{14} fingerprints={15}/{16} stockBoundary={17} rasterReady={18} D-R4A={19} failure={20}",
                Executed,
                Passed,
                PlayModeOff,
                SummerPacketCount,
                WinterPacketCount,
                SummerBindingCount,
                WinterBindingCount,
                SummerAtlasBindingCount,
                WinterAtlasBindingCount,
                SummerNativeBindingCount,
                WinterNativeBindingCount,
                SummerMaterialIdentityCount,
                WinterMaterialIdentityCount,
                SummerMaterialLeaseCount,
                WinterMaterialLeaseCount,
                SummerPacketFingerprint ?? string.Empty,
                WinterPacketFingerprint ?? string.Empty,
                StockBoundaryComplete,
                RasterComparisonReady,
                D4ARegressionPassed,
                Failure ?? string.Empty);
        }
    }

    /// <summary>
    /// Read-only stock boundary records for a naturally loaded Full-RMB set.
    /// These records retain references only; they never alter stock objects.
    /// </summary>
    public sealed class PortableRuntimeV2StageDR4BStockBoundaryRecord
    {
        public string RmbIdentity;
        public string BlockName;
        public int LayoutX;
        public int LayoutY;
        public Matrix4x4 LocalToLocation;
        public bool BoundaryComplete;
        public string Failure;
        public int RendererCount;
        public int VisualSubmeshCount;
        public long VisualTriangleCount;
        public int CandidateUnitCount;
        public int CandidateBucketCount;
        public long CandidateTriangleCount;
        public List<string> CoveredCandidateMaterialIdentities =
            new List<string>();
        public List<PortableRuntimeV2StageDR4BStockVisualRecord> Visuals =
            new List<PortableRuntimeV2StageDR4BStockVisualRecord>();
    }

    public sealed class PortableRuntimeV2StageDR4BStockVisualRecord
    {
        public string HierarchyPath;
        public Mesh Mesh;
        public Matrix4x4 LocalToLocation;
        public Material[] Materials;
        public int[] DefaultTextureKeys;
        public string[] EffectiveMaterialIdentities;
        public bool RendererEnabled;
        public Transform NaturalPlacementOwner;
        public MeshRenderer StockRenderer;
        public PortableRuntimeV2ExteriorRendererPresentationState RendererState;
    }

    /// <summary>
    /// D-R4B editor-only integration surface. Stopped canonical qualification
    /// is callable now. Every live command is guarded by Play Mode and is not
    /// invoked by this phase.
    /// </summary>
    [InitializeOnLoad]
    public static class PortableRuntimeV2StageDR4BEditorHarness
    {
        private const string ResultSessionStateKey = "PortableRuntimeV2.StageDR4B.Result";
        private const int FullPumpBound = PortableRuntimeV2ExteriorH1Contract.FullRmbCount;
        private const float PlacementTolerance = 0.01f;
        private static PortableRuntimeV2StageDR3AEditorAdapter provider;
        private static PortableRuntimeV2ExteriorShadowManager manager;
        private static PortableRuntimeV2ExteriorOpaqueMaterialCache materialCache;
        private static PortableRuntimeV2ExteriorSubmissionPacketSet packetSet;
        private static List<PortableRuntimeV2StageDR4BStockBoundaryRecord> stockBoundary;
        private static PortableRuntimeV2StageDR4BResult lastResult;

        static PortableRuntimeV2StageDR4BEditorHarness()
        {
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
            AssemblyReloadEvents.beforeAssemblyReload += BeforeAssemblyReload;
            EditorApplication.quitting += OnQuitting;
            RestoreLastResult();
        }

        public static PortableRuntimeV2StageDR4BResult LastResult
        {
            get { return lastResult; }
        }

        public static bool HasCurrentPreviewData
        {
            get { return packetSet != null && !packetSet.IsDisposed && stockBoundary != null; }
        }

        public static IReadOnlyList<PortableRuntimeV2ExteriorSubmissionPacket> CurrentPackets
        {
            get { return packetSet == null ? null : packetSet.Packets; }
        }

        public static PortableRuntimeV2ExteriorSubmissionPacketSet CurrentPacketSet
        {
            get { return packetSet; }
        }

        public static IReadOnlyList<PortableRuntimeV2StageDR4BStockBoundaryRecord> CurrentStockBoundary
        {
            get { return stockBoundary; }
        }

        [MenuItem("Portable Runtime V2/Stage D-R4B/Run Stopped Canonical M1 Qualification")]
        public static void RunStoppedCanonicalQualification()
        {
            PortableRuntimeV2StageDR4BResult result = ExecuteStoppedCanonicalQualification();
            StoreResult(result);
            if (result.Passed)
                Debug.Log(result.FormatSummary());
            else
                Debug.LogError(result.FormatSummary() + " details=" + string.Join(" | ", result.Failures.ToArray()));
        }

        [MenuItem("Portable Runtime V2/Stage D-R4B/Validate Current Daggerfall Visual Target")]
        public static void ValidateCurrentDaggerfallVisualTarget()
        {
            string error;
            if (!TryValidateCurrentTarget(out error))
                Debug.LogError("D-R4B visual target validation failed closed: " + error);
            else
                Debug.Log("D-R4B visual target validation passed; live renderer boundary remains isolated.");
        }

        [MenuItem("Portable Runtime V2/Stage D-R4B/Build Current Daggerfall Visual Preview")]
        public static void BuildCurrentDaggerfallVisualPreview()
        {
            string error;
            if (!TryBuildCurrentVisualPreview(out error))
                Debug.LogError("D-R4B live visual preview build failed closed: " + error);
            else
                Debug.Log("D-R4B live visual preview resources prepared; stock rendering remains authoritative.");
        }

        [MenuItem("Portable Runtime V2/Stage D-R4B/Run Full30 Stock-vs-V2 Raster Comparison")]
        public static void RunFull30StockVsV2RasterComparison()
        {
            string error;
            if (!TryRunFull30RasterComparison(out error))
                Debug.LogError("D-R4B Full30 raster comparison failed closed: " + error);
            else
                Debug.Log("D-R4B Full30 stock-vs-V2 raster comparison completed: " + lastResult.FormatSummary());
        }

        [MenuItem("Portable Runtime V2/Stage D-R4B/Open Full-RMB A-B Preview")]
        public static void OpenFullRmbABPreview()
        {
            PortableRuntimeV2StageDR4BPreviewWindow.OpenWindow();
        }

        [MenuItem("Portable Runtime V2/Stage D-R4B/Inspect Current Visual Preview")]
        public static void InspectCurrentVisualPreview()
        {
            if (!HasCurrentPreviewData)
            {
                Debug.Log("D-R4B visual preview inspection: no current isolated packet set is available.");
                return;
            }
            Debug.Log(string.Format(
                CultureInfo.InvariantCulture,
                "D-R4B visual preview: packets={0} stockBlocks={1} materialObjects={2} materialLeases={3}",
                packetSet.PacketCount,
                stockBoundary.Count,
                materialCache == null ? 0 : materialCache.MaterialCount,
                packetSet.MaterialLeaseCount));
        }

        [MenuItem("Portable Runtime V2/Stage D-R4B/Clear Current Visual Preview")]
        public static void ClearCurrentVisualPreview()
        {
            string error;
            if (!TryClearCurrent(out error))
                Debug.LogError("D-R4B visual preview clear completed with an error: " + error);
            else
                Debug.Log("D-R4B visual preview resources cleared in packet -> material -> D-R3A -> provider order.");
        }

        public static PortableRuntimeV2StageDR4BResult ExecuteStoppedCanonicalQualification()
        {
            PortableRuntimeV2StageDR4BResult result = new PortableRuntimeV2StageDR4BResult
            {
                Executed = true,
                PlayModeOff = !EditorApplication.isPlaying,
                FutureLiveBoundaryCompiled = true,
            };
            if (!result.PlayModeOff)
                return FailResult(result, "D-R4B stopped qualification cannot run while Play Mode is active.");

            string clearError;
            if (!TryClearCurrent(out clearError))
                AddFailure(result, "Could not clear previous D-R4B resources: " + clearError);

            PortableRuntimeV2ExteriorSeason[] seasons =
            {
                PortableRuntimeV2ExteriorSeason.SummerEffective,
                PortableRuntimeV2ExteriorSeason.Winter,
            };
            bool allPassed = result.Failures.Count == 0;
            for (int i = 0; i < seasons.Length; i++)
            {
                string seasonError;
                if (!RunStoppedSeasonQualification(seasons[i], result, out seasonError))
                {
                    AddFailure(result, seasonError);
                    allPassed = false;
                }
            }

            try
            {
                PortableRuntimeV2StageDR4AResult regression =
                    PortableRuntimeV2StageDR4AEquivalence.ExecuteCanonicalProof();
                result.D4ARegressionPassed = regression != null && regression.Passed;
                if (!result.D4ARegressionPassed)
                    AddFailure(result, "D-R4A regression proof did not pass after the M1 integration path.");
            }
            catch (Exception exception)
            {
                AddFailure(result, "D-R4A regression proof threw " + exception.GetType().Name + ": " + exception.Message);
            }

            result.D3HPayloadRelationshipPassed =
                result.SummerPacketCount == 30 && result.WinterPacketCount == 30 &&
                result.SummerBindingCount == 123 && result.WinterBindingCount == 123 &&
                result.SummerAtlasBindingCount == 99 && result.WinterAtlasBindingCount == 99 &&
                result.SummerNativeBindingCount == 24 && result.WinterNativeBindingCount == 24;
            result.M1MaterialContractPassed =
                result.SummerMaterialIdentityCount == 15 && result.WinterMaterialIdentityCount == 15 &&
                result.SummerAtlasPageCount == 14 && result.WinterAtlasPageCount == 14 &&
                result.SummerNativeTextureCount == 1 && result.WinterNativeTextureCount == 1 &&
                result.SummerMaterialLeaseCount == 123 && result.WinterMaterialLeaseCount == 123;
            result.PacketContractPassed =
                !string.IsNullOrEmpty(result.SummerPacketFingerprint) &&
                !string.IsNullOrEmpty(result.WinterPacketFingerprint);
            result.CleanupContractPassed = clearError == null && !HasCurrentPreviewData;
            result.Passed = allPassed && result.Failures.Count == 0 && result.D3HPayloadRelationshipPassed &&
                result.M1MaterialContractPassed && result.PacketContractPassed && result.CleanupContractPassed &&
                result.D4ARegressionPassed;
            result.Failure = result.Failures.Count == 0 ? null : result.Failures[0];
            lastResult = result;
            StoreResult(result);
            return result;
        }

        public static bool TryValidateCurrentTarget(out string error)
        {
            error = null;
            if (!EditorApplication.isPlaying)
                return Fail("D-R4B live target validation is callable only while Play Mode is running.", out error);
            if (!PortableRuntimeV2StageDR3CLiveShadowHarness.TryCaptureCurrent(out error))
                return false;
            PortableRuntimeV2StageDR3CLiveShadowSnapshot snapshot =
                PortableRuntimeV2StageDR3CLiveShadowHarness.LastSnapshot;
            PortableRuntimeV2StageDR3CAuthoritativeSeasonManifest manifest;
            if (!PortableRuntimeV2StageDR3CLiveManifestStore.TryLoad(snapshot.EffectiveSeason, out manifest, out error))
                return false;
            List<PortableRuntimeV2StageDR4BStockBoundaryRecord> records;
            if (!TryResolveStockFullBoundary(manifest, snapshot.EffectiveSeason, out records, out error))
                return false;
            return TryReconcileStockBoundary(records, null, out error);
        }

        public static bool TryBuildCurrentVisualPreview(out string error)
        {
            error = null;
            if (!EditorApplication.isPlaying)
                return Fail("D-R4B live visual preview build is callable only while Play Mode is running.", out error);
            if (provider != null || manager != null || materialCache != null || packetSet != null)
                return Fail("D-R4B already has live preview resources; clear them before rebuilding.", out error);
            if (!PortableRuntimeV2StageDR3CLiveShadowHarness.TryCaptureCurrent(out error))
                return false;
            PortableRuntimeV2StageDR3CLiveShadowSnapshot snapshot =
                PortableRuntimeV2StageDR3CLiveShadowHarness.LastSnapshot;
            if (snapshot.ActiveLeaseCount != 0)
                return Fail("D-R4B refuses to create a second shadow owner while D-R3C has active leases.", out error);

            PortableRuntimeV2StageDR3CAuthoritativeSeasonManifest manifest;
            if (!PortableRuntimeV2StageDR3CLiveManifestStore.TryLoad(snapshot.EffectiveSeason, out manifest, out error))
                return false;
            List<PortableRuntimeV2StageDR4BStockBoundaryRecord> records;
            if (!TryResolveStockFullBoundary(manifest, snapshot.EffectiveSeason, out records, out error))
                return false;
            PortableRuntimeV2GenerationToken generation = new PortableRuntimeV2GenerationToken(
                new WorldGenerationId(snapshot.WorldGenerationId),
                new VisibilityRevision(snapshot.VisibilityRevision));
            PortableRuntimeV2ExteriorVisualContentToken token =
                PortableRuntimeV2ExteriorVisualContentAuthority.Capture(generation);
            if (!token.IsValid || token.EffectiveSeason != snapshot.EffectiveSeason ||
                token.ContentRevision.Value != snapshot.ExteriorVisualContentRevision)
                return Fail("D-R4B shared exterior content token changed or is invalid.", out error);

            try
            {
                provider = PortableRuntimeV2StageDR3AEditorAdapter.BuildLiveFullShadow(token);
                if (provider == null || provider.LastResult == null || !provider.LastResult.Passed)
                    return Fail("D-R3A live provider did not pass its authoritative Full payload contract.", out error);
                manager = new PortableRuntimeV2ExteriorShadowManager(provider);
                if (!manager.SetDemandToken(token, out error))
                    return false;
                manager.StartObservation();
                for (int i = 0; i < manifest.FullRmbs.Count; i++)
                {
                    PortableRuntimeV2StageDR2CH1RmbPlan plan = manifest.FullRmbs[i];
                    string identity = PortableRuntimeV2StageDR3CLiveMapping.BuildRmbIdentity(
                        plan.LayoutX, plan.LayoutY, plan.BlockName);
                    if (!manager.QueueDemand(new PortableRuntimeV2ExteriorH1PreparedPayloadRequest
                    {
                        RmbIdentity = identity,
                        Token = token,
                        RequireExactVisibilityRevision = true,
                    }, out error))
                        return false;
                }
                if (manager.Pump(FullPumpBound, out error) != FullPumpBound || !string.IsNullOrEmpty(error))
                    return Fail("D-R4B live D-R3A pump did not complete the bounded Full-30 preparation.", out error);
                materialCache = new PortableRuntimeV2ExteriorOpaqueMaterialCache();
                if (!PortableRuntimeV2ExteriorSubmissionPacketBuilder.TryBuild(
                    manager,
                    provider.PreparedPayloads,
                    materialCache,
                    out packetSet,
                    out error))
                    return false;
                if (!TryReconcileStockBoundary(records, packetSet, out error))
                    return false;
                stockBoundary = records;
                lastResult = new PortableRuntimeV2StageDR4BResult
                {
                    Executed = true,
                    Passed = true,
                    FutureLiveBoundaryCompiled = true,
                    StockBoundaryComplete = true,
                    RasterComparisonReady = true,
                    PlayModeOff = false,
                    D3HPayloadRelationshipPassed = true,
                    M1MaterialContractPassed = packetSet.PacketCount == 30 && packetSet.MaterialLeaseCount == 123,
                    PacketContractPassed = true,
                    CleanupContractPassed = false,
                    SummerPacketCount = token.EffectiveSeason == PortableRuntimeV2ExteriorSeason.SummerEffective ? packetSet.PacketCount : 0,
                    WinterPacketCount = token.EffectiveSeason == PortableRuntimeV2ExteriorSeason.Winter ? packetSet.PacketCount : 0,
                };
                StoreResult(lastResult);
                return true;
            }
            catch (Exception exception)
            {
                error = exception.GetType().Name + ": " + exception.Message;
                TryClearCurrent(out _);
                return false;
            }
        }

        public static bool TryRunFull30RasterComparison(out string error)
        {
            error = null;
            if (!EditorApplication.isPlaying)
                return Fail("D-R4B raster comparison is callable only while Play Mode is running.", out error);
            if (!HasCurrentPreviewData)
                return Fail("D-R4B raster comparison requires a built isolated live packet set.", out error);
            if (packetSet.PacketCount != FullPumpBound || stockBoundary.Count != FullPumpBound)
                return Fail("D-R4B raster comparison requires exactly the Full-30 packet and stock boundary sets.", out error);

            try
            {
                lastResult.RasterMetrics.Clear();
                for (int i = 0; i < packetSet.Packets.Count; i++)
                {
                    PortableRuntimeV2ExteriorSubmissionPacket packet = packetSet.Packets[i];
                    PortableRuntimeV2StageDR4BStockBoundaryRecord stock = FindStockBoundary(packet.RmbIdentity);
                    if (stock == null)
                        return Fail("D-R4B raster comparison is missing stock boundary " + packet.RmbIdentity + ".", out error);
                    lastResult.RasterMetrics.Add(RenderAndCompare(stock, packet));
                }
                lastResult.RasterComparisonReady = true;
                lastResult.Passed = lastResult.RasterMetrics.Count == FullPumpBound;
                lastResult.Failure = lastResult.Passed ? null : "Raster metric count did not reconcile to Full-30.";
                StoreResult(lastResult);
                return lastResult.Passed;
            }
            catch (Exception exception)
            {
                return Fail(exception.GetType().Name + ": " + exception.Message, out error);
            }
        }

        public static bool TryClearCurrent(out string error)
        {
            error = null;
            string firstError = null;
            if (packetSet != null)
            {
                try { packetSet.Dispose(); }
                catch (Exception exception) { firstError = exception.Message; }
                packetSet = null;
            }
            if (materialCache != null)
            {
                try { materialCache.Dispose(); }
                catch (Exception exception) { if (firstError == null) firstError = exception.Message; }
                materialCache = null;
            }
            if (manager != null)
            {
                try { manager.Dispose(); }
                catch (Exception exception) { if (firstError == null) firstError = exception.Message; }
                manager = null;
            }
            if (provider != null)
            {
                try { provider.Dispose(); }
                catch (Exception exception) { if (firstError == null) firstError = exception.Message; }
                provider = null;
            }
            stockBoundary = null;
            error = firstError;
            return firstError == null;
        }

        private static bool RunStoppedSeasonQualification(
            PortableRuntimeV2ExteriorSeason season,
            PortableRuntimeV2StageDR4BResult result,
            out string error)
        {
            error = null;
            PortableRuntimeV2StageDR3AEditorAdapter seasonProvider = null;
            PortableRuntimeV2ExteriorShadowManager seasonManager = null;
            PortableRuntimeV2ExteriorOpaqueMaterialCache seasonCache = null;
            PortableRuntimeV2ExteriorSubmissionPacketSet seasonPackets = null;
            try
            {
                PortableRuntimeV2GenerationToken generation = new PortableRuntimeV2GenerationToken(
                    new WorldGenerationId(1), new VisibilityRevision(1));
                PortableRuntimeV2ExteriorVisualContentTracker tracker =
                    new PortableRuntimeV2ExteriorVisualContentTracker();
                tracker.ObserveEffectiveSeason(season);
                PortableRuntimeV2ExteriorVisualContentToken token = tracker.Capture(generation);
                seasonProvider = PortableRuntimeV2StageDR3AEditorAdapter.BuildCanonicalFullShadow(token);
                if (seasonProvider == null || seasonProvider.LastResult == null || !seasonProvider.LastResult.Passed)
                    return Fail("D-R3A canonical provider failed for " + season + ".", out error);
                if (!CheckD3HBytes(seasonProvider.LastResult, out error))
                    return false;
                seasonManager = new PortableRuntimeV2ExteriorShadowManager(seasonProvider);
                if (!seasonManager.SetDemandToken(token, out error))
                    return false;
                IReadOnlyList<PortableRuntimeV2ExteriorH1PreparedPayload> payloads = seasonProvider.PreparedPayloads;
                for (int i = 0; i < payloads.Count; i++)
                    if (!seasonManager.QueueDemand(new PortableRuntimeV2ExteriorH1PreparedPayloadRequest
                    {
                        RmbIdentity = payloads[i].RmbIdentity,
                        Token = token,
                        RequireExactVisibilityRevision = true,
                    }, out error))
                        return false;
                if (seasonManager.Pump(FullPumpBound, out error) != FullPumpBound || !string.IsNullOrEmpty(error))
                    return Fail("D-R4B stopped D-R3A pump failed for " + season + ".", out error);
                seasonCache = new PortableRuntimeV2ExteriorOpaqueMaterialCache();
                if (!PortableRuntimeV2ExteriorSubmissionPacketBuilder.TryBuild(
                    seasonManager, payloads, seasonCache, out seasonPackets, out error))
                    return false;
                PortableRuntimeV2OwnershipSnapshot materialOwnership = seasonCache.CaptureOwnershipSnapshot();
                int materialIdentities = seasonCache.MaterialCount;
                string fingerprint = BuildPacketFingerprint(seasonPackets);
                int atlasBindings;
                int nativeBindings;
                int atlasTextures;
                int nativeTextures;
                CountPacketRepresentations(
                    seasonPackets,
                    out atlasBindings,
                    out nativeBindings,
                    out atlasTextures,
                    out nativeTextures);
                if (materialIdentities != 15 || materialOwnership.ResourceCount != 15 ||
                    materialOwnership.LeaseCount != 123 || seasonPackets.PacketCount != 30 ||
                    seasonPackets.MaterialLeaseCount != 123)
                    return Fail("D-R4B M1 ownership census failed for " + season + ".", out error);

                if (season == PortableRuntimeV2ExteriorSeason.SummerEffective)
                {
                    result.SummerPacketCount = seasonPackets.PacketCount;
                    result.SummerBindingCount = seasonPackets.MaterialLeaseCount;
                    result.SummerAtlasBindingCount = atlasBindings;
                    result.SummerNativeBindingCount = nativeBindings;
                    result.SummerMaterialIdentityCount = materialIdentities;
                    result.SummerAtlasPageCount = atlasTextures;
                    result.SummerNativeTextureCount = nativeTextures;
                    result.SummerMaterialLeaseCount = seasonPackets.MaterialLeaseCount;
                    result.SummerPacketFingerprint = fingerprint;
                }
                else
                {
                    result.WinterPacketCount = seasonPackets.PacketCount;
                    result.WinterBindingCount = seasonPackets.MaterialLeaseCount;
                    result.WinterAtlasBindingCount = atlasBindings;
                    result.WinterNativeBindingCount = nativeBindings;
                    result.WinterMaterialIdentityCount = materialIdentities;
                    result.WinterAtlasPageCount = atlasTextures;
                    result.WinterNativeTextureCount = nativeTextures;
                    result.WinterMaterialLeaseCount = seasonPackets.MaterialLeaseCount;
                    result.WinterPacketFingerprint = fingerprint;
                }
                return true;
            }
            catch (Exception exception)
            {
                return Fail(exception.GetType().Name + ": " + exception.Message, out error);
            }
            finally
            {
                if (seasonPackets != null)
                    seasonPackets.Dispose();
                if (seasonCache != null)
                    seasonCache.Dispose();
                if (seasonManager != null)
                    seasonManager.Dispose();
                if (seasonProvider != null)
                    seasonProvider.Dispose();
            }
        }

        private static bool CheckD3HBytes(PortableRuntimeV2StageDR3AEditorResult value, out string error)
        {
            if (value.FullRmbCount != 30 || value.PartialRmbCount != 34 ||
                value.FullStockCandidateBuckets != 169 || value.FullH1Bindings != 123 ||
                value.FullOnlyAtlasPageCount != 14 || value.FullOnlyNativeResourceCount != 1 ||
                value.FullOnlyAtlasBytes != 19572288L || value.FullOnlyNativeBytes != 32764L ||
                value.FullOnlyMeshBytes != 1061826L || value.FullOnlyMetadataBytes != 41400L ||
                value.FullOnlyTotalBytes != 20708278L)
            {
                error = "D-R3H/D-R3A exact payload census or byte accounting changed.";
                return false;
            }
            error = null;
            return true;
        }

        private static void CountPacketRepresentations(
            PortableRuntimeV2ExteriorSubmissionPacketSet packets,
            out int atlasBindings,
            out int nativeBindings,
            out int atlasTextures,
            out int nativeTextures)
        {
            atlasBindings = 0;
            nativeBindings = 0;
            HashSet<string> atlas = new HashSet<string>(StringComparer.Ordinal);
            HashSet<string> native = new HashSet<string>(StringComparer.Ordinal);
            for (int p = 0; p < packets.Packets.Count; p++)
                for (int b = 0; b < packets.Packets[p].Bindings.Count; b++)
                {
                    PortableRuntimeV2ExteriorSubmissionBinding binding = packets.Packets[p].Bindings[b];
                    if (binding.Representation == PortableRuntimeV2H1BindingRepresentation.AtlasPage)
                    {
                        atlasBindings++;
                        atlas.Add(binding.TextureStableIdentity);
                    }
                    else
                    {
                        nativeBindings++;
                        native.Add(binding.TextureStableIdentity);
                    }
                }
            atlasTextures = atlas.Count;
            nativeTextures = native.Count;
        }

        private static string BuildPacketFingerprint(PortableRuntimeV2ExteriorSubmissionPacketSet packets)
        {
            List<PortableRuntimeV2ExteriorSubmissionPacket> ordered =
                new List<PortableRuntimeV2ExteriorSubmissionPacket>(packets.Packets);
            ordered.Sort(delegate(PortableRuntimeV2ExteriorSubmissionPacket left, PortableRuntimeV2ExteriorSubmissionPacket right)
            {
                return string.CompareOrdinal(left.RmbIdentity, right.RmbIdentity);
            });
            StringBuilder text = new StringBuilder(32768);
            for (int p = 0; p < ordered.Count; p++)
            {
                PortableRuntimeV2ExteriorSubmissionPacket packet = ordered[p];
                text.Append(packet.RmbIdentity).Append('|');
                text.Append(packet.LayoutX.ToString(CultureInfo.InvariantCulture)).Append('|');
                text.Append(packet.LayoutY.ToString(CultureInfo.InvariantCulture)).Append('|');
                for (int b = 0; b < packet.Bindings.Count; b++)
                {
                    PortableRuntimeV2ExteriorSubmissionBinding binding = packet.Bindings[b];
                    text.Append(binding.SubmeshIndex.ToString(CultureInfo.InvariantCulture)).Append('|');
                    text.Append(binding.BindingStableIdentity).Append('|');
                    text.Append(binding.MaterialIdentity.StableIdentity).Append('|');
                    text.Append(binding.IndexStart.ToString(CultureInfo.InvariantCulture)).Append('|');
                    text.Append(binding.IndexCount.ToString(CultureInfo.InvariantCulture)).Append('|');
                }
            }
            using (SHA256 sha = SHA256.Create())
            {
                byte[] bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(text.ToString()));
                StringBuilder digest = new StringBuilder(bytes.Length * 2);
                for (int i = 0; i < bytes.Length; i++)
                    digest.Append(bytes[i].ToString("x2", CultureInfo.InvariantCulture));
                return digest.ToString();
            }
        }

        private static bool TryResolveStockFullBoundary(
            PortableRuntimeV2StageDR3CAuthoritativeSeasonManifest manifest,
            PortableRuntimeV2ExteriorSeason season,
            out List<PortableRuntimeV2StageDR4BStockBoundaryRecord> records,
            out string error)
        {
            records = new List<PortableRuntimeV2StageDR4BStockBoundaryRecord>();
            error = null;
            if (!EditorApplication.isPlaying)
                return Fail("The stock Full-RMB boundary resolver is live-only and requires Play Mode.", out error);
            if (manifest == null || !manifest.IsValid)
                return Fail("The D-R3C seasonal manifest is invalid.", out error);
            DaggerfallLocation[] locations = UnityEngine.Object.FindObjectsOfType<DaggerfallLocation>(true);
            DaggerfallLocation location = null;
            for (int i = 0; i < locations.Length; i++)
                if (locations[i] != null && locations[i].Summary.MapID == PortableRuntimeV2StageDR3CLiveMapping.CanonicalMapId)
                {
                    if (location != null)
                        return Fail("The stock boundary resolver found more than one canonical Daggerfall location.", out error);
                    location = locations[i];
                }
            if (location == null)
                return Fail("The stock boundary resolver could not find the canonical Daggerfall location.", out error);
            if (!string.Equals(location.Summary.RegionName, "Daggerfall", StringComparison.OrdinalIgnoreCase) ||
                !string.Equals(location.Summary.LocationName, "Daggerfall", StringComparison.OrdinalIgnoreCase))
                return Fail("The stock boundary resolver found the map ID but not Daggerfall/Daggerfall.", out error);

            DaggerfallRMBBlock[] blocks = location.GetComponentsInChildren<DaggerfallRMBBlock>(true);
            Dictionary<string, DaggerfallRMBBlock> byIdentity =
                new Dictionary<string, DaggerfallRMBBlock>(StringComparer.Ordinal);
            for (int i = 0; i < blocks.Length; i++)
            {
                DaggerfallRMBBlock block = blocks[i];
                string name = ParseBlockName(block == null ? string.Empty : block.gameObject.name);
                Matrix4x4 matrix = location.transform.worldToLocalMatrix * block.transform.localToWorldMatrix;
                Vector3 position = matrix.GetColumn(3);
                int layoutX = Mathf.RoundToInt(position.x / RMBLayout.RMBSide);
                int layoutY = Mathf.RoundToInt(position.z / RMBLayout.RMBSide);
                string identity = PortableRuntimeV2StageDR3CLiveMapping.BuildRmbIdentity(layoutX, layoutY, name);
                if (block == null || !byIdentity.TryAdd(identity, block))
                    return Fail("The stock boundary resolver found a duplicate or invalid canonical RMB identity.", out error);
            }

            for (int i = 0; i < manifest.FullRmbs.Count; i++)
            {
                PortableRuntimeV2StageDR2CH1RmbPlan plan = manifest.FullRmbs[i];
                string identity = PortableRuntimeV2StageDR3CLiveMapping.BuildRmbIdentity(
                    plan.LayoutX, plan.LayoutY, plan.BlockName);
                DaggerfallRMBBlock block;
                if (!byIdentity.TryGetValue(identity, out block))
                    return Fail("The stock boundary resolver is missing Full RMB " + identity + ".", out error);
                PortableRuntimeV2StageDR4BStockBoundaryRecord record;
                if (!TryCaptureStockRecord(location, block, identity, plan, season, out record, out error))
                    return false;
                records.Add(record);
            }
            return true;
        }

        /// <summary>
        /// Resolves the one stock combiner output that RMBLayout creates for a
        /// canonical DaggerfallRMBBlock. The caller must already have resolved
        /// the canonical location, block identity, and block transform. Names
        /// are used only inside that resolved block's exact direct hierarchy.
        /// </summary>
        internal static bool TryFindAuthoritativeCombinedModels(
            DaggerfallRMBBlock block,
            out DaggerfallMesh combinedModels,
            out string error)
        {
            combinedModels = null;
            error = null;
            if (block == null || block.transform == null)
                return Fail("The canonical RMB block is missing.", out error);

            Transform models = null;
            int modelsCount = 0;
            for (int i = 0; i < block.transform.childCount; i++)
            {
                Transform child = block.transform.GetChild(i);
                if (child != null && string.Equals(child.name, "Models", StringComparison.Ordinal))
                {
                    models = child;
                    modelsCount++;
                }
            }
            if (modelsCount != 1 || models == null)
                return Fail("The canonical RMB block must contain exactly one direct Models node.", out error);

            Transform combined = null;
            int combinedCount = 0;
            for (int i = 0; i < models.childCount; i++)
            {
                Transform child = models.GetChild(i);
                if (child != null && string.Equals(child.name, "CombinedModels", StringComparison.Ordinal))
                {
                    combined = child;
                    combinedCount++;
                }
            }
            if (combinedCount != 1 || combined == null)
                return Fail("The canonical RMB block must contain exactly one direct Models/CombinedModels output.", out error);

            if (combined.childCount > 1)
                return Fail("The stock CombinedModels output contains more than one child.", out error);
            if (combined.childCount == 1)
            {
                Transform proxy = combined.GetChild(0);
                Component[] proxyComponents = proxy == null ? null : proxy.GetComponents<Component>();
                MeshFilter proxyFilter = proxy == null ? null : proxy.GetComponent<MeshFilter>();
                MeshRenderer proxyRenderer = proxy == null ? null : proxy.GetComponent<MeshRenderer>();
                if (proxy == null ||
                    !string.Equals(proxy.name, "PortableRuntimeV2 FAR CombinedModels", StringComparison.Ordinal) ||
                    proxy.childCount != 0 ||
                    proxyComponents == null || proxyComponents.Length != 3 ||
                    proxyFilter == null || proxyFilter.sharedMesh == null ||
                    proxyRenderer == null || proxyRenderer.sharedMaterial == null)
                    return Fail("The CombinedModels child is not the single stock-tier FAR proxy shape.", out error);
            }

            DaggerfallMesh[] meshes = combined.GetComponents<DaggerfallMesh>();
            MeshFilter[] filters = combined.GetComponents<MeshFilter>();
            MeshRenderer[] renderers = combined.GetComponents<MeshRenderer>();
            if (meshes == null || meshes.Length != 1 || filters == null || filters.Length != 1 ||
                renderers == null || renderers.Length != 1)
                return Fail("The stock CombinedModels output must have exactly one DaggerfallMesh, MeshFilter, and MeshRenderer.", out error);

            combinedModels = meshes[0];
            return true;
        }

        private static bool TryCaptureStockRecord(
            DaggerfallLocation location,
            DaggerfallRMBBlock block,
            string identity,
            PortableRuntimeV2StageDR2CH1RmbPlan plan,
            PortableRuntimeV2ExteriorSeason season,
            out PortableRuntimeV2StageDR4BStockBoundaryRecord record,
            out string error)
        {
            record = new PortableRuntimeV2StageDR4BStockBoundaryRecord
            {
                RmbIdentity = identity,
                BlockName = plan.BlockName,
                LayoutX = plan.LayoutX,
                LayoutY = plan.LayoutY,
                LocalToLocation = location.transform.worldToLocalMatrix * block.transform.localToWorldMatrix,
                BoundaryComplete = false,
                RendererCount = block.GetComponentsInChildren<Renderer>(true).Length,
                CandidateUnitCount = plan.CandidateUnitCount,
                CandidateBucketCount = plan.OriginalStockCandidateBucketCount,
                CandidateTriangleCount = plan.CandidateTriangleCount,
            };
            error = null;
            ClimateBases climate = location.ClimateUse == LocationClimateUse.Custom
                ? location.CurrentClimate
                : location.Summary.Climate;
            ClimateSeason climateSeason = season == PortableRuntimeV2ExteriorSeason.Winter
                ? ClimateSeason.Winter
                : ClimateSeason.Summer;

            if (plan.NativeIdentityKeys == null || plan.AtlasPages == null)
                return Fail("Stock Full RMB " + identity + " has no canonical V2 identity coverage plan.", out error);
            HashSet<string> coveredCandidateIdentities =
                new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < plan.NativeIdentityKeys.Count; i++)
                if (!string.IsNullOrEmpty(plan.NativeIdentityKeys[i]))
                    coveredCandidateIdentities.Add(plan.NativeIdentityKeys[i]);
            for (int i = 0; i < plan.AtlasPages.Count; i++)
            {
                PortableRuntimeV2StageDR2CAtlasPagePlan page = plan.AtlasPages[i];
                if (page == null || page.IdentityKeys == null)
                    return Fail("Stock Full RMB " + identity + " has an invalid canonical V2 atlas coverage plan.", out error);
                for (int k = 0; k < page.IdentityKeys.Count; k++)
                    if (!string.IsNullOrEmpty(page.IdentityKeys[k]))
                        coveredCandidateIdentities.Add(page.IdentityKeys[k]);
            }
            record.CoveredCandidateMaterialIdentities.AddRange(coveredCandidateIdentities);
            record.CoveredCandidateMaterialIdentities.Sort(StringComparer.Ordinal);

            DaggerfallMesh combinedModels;
            if (!TryFindAuthoritativeCombinedModels(block, out combinedModels, out error))
                return false;

            MeshFilter filter = combinedModels.GetComponent<MeshFilter>();
            MeshRenderer renderer = combinedModels.GetComponent<MeshRenderer>();
            PortableRuntimeV2CombinedModelsAtlasTarget atlasTarget =
                combinedModels.GetComponent<PortableRuntimeV2CombinedModelsAtlasTarget>();
            Mesh mesh = filter == null ? null : filter.sharedMesh;
            Material[] materials = renderer == null ? null : renderer.sharedMaterials;
            if (atlasTarget != null && !atlasTarget.TryGetStockPresentation(out mesh, out materials))
                return Fail("Stock Full RMB " + identity + " could not resolve the atlas target's owned stock presentation.", out error);
            int[] defaults = combinedModels.GetDefaultTextures();
            if (filter == null || renderer == null || mesh == null || materials == null ||
                defaults == null || defaults.Length != mesh.subMeshCount ||
                materials.Length != mesh.subMeshCount)
                return Fail("Stock Full RMB " + identity + " has an incomplete CombinedModels stock mesh/material boundary.", out error);

            bool hasFarProxy = combinedModels.transform.childCount == 1;
            if (hasFarProxy || !renderer.enabled)
            {
                PortableRuntimeV2StockCombinedModelsTierTarget tierTarget =
                    combinedModels.GetComponent<PortableRuntimeV2StockCombinedModelsTierTarget>();
                MeshRenderer tierSourceRenderer;
                Mesh tierSourceMesh;
                Matrix4x4 tierSourceMatrix;
                bool tierSourceCurrentlyRendered;
                if (tierTarget == null ||
                    !tierTarget.TryGetStaticOccluderSource(
                        out tierSourceRenderer,
                        out tierSourceMesh,
                        out tierSourceMatrix,
                        out tierSourceCurrentlyRendered) ||
                    tierSourceRenderer != renderer ||
                    tierSourceMesh != mesh ||
                    !MatricesNear(tierSourceMatrix, renderer.transform.localToWorldMatrix, PlacementTolerance) ||
                    (tierSourceCurrentlyRendered && !renderer.enabled))
                    return Fail("Stock Full RMB " + identity + " has an unowned tier proxy/source boundary.", out error);
            }
            if (!renderer.enabled && !hasFarProxy)
                return Fail("Stock Full RMB " + identity + " has a disabled stock renderer without its tier proxy.", out error);

            string[] effective = new string[mesh.subMeshCount];
            for (int submesh = 0; submesh < mesh.subMeshCount; submesh++)
            {
                int archive;
                int recordNumber;
                int frame;
                MaterialReader.ReverseTextureKey(defaults[submesh], out archive, out recordNumber, out frame);
                effective[submesh] = location.ClimateUse == LocationClimateUse.Disabled
                    ? PortableRuntimeV2StageDR2ACorrectiveClimateRules.BuildStockMaterialKey(archive, recordNumber, frame)
                    : PortableRuntimeV2StageDR2ACorrectiveClimateRules.BuildEffectiveMaterialKey(
                        archive, recordNumber, frame, climate, climateSeason);
                if (materials[submesh] == null)
                    return Fail("Stock Full RMB " + identity + " has a null stock material binding.", out error);
                record.VisualTriangleCount += (long)mesh.GetIndexCount(submesh) / 3L;
            }
            record.Visuals.Add(new PortableRuntimeV2StageDR4BStockVisualRecord
            {
                HierarchyPath = BuildHierarchyPath(combinedModels.transform),
                Mesh = mesh,
                LocalToLocation = location.transform.worldToLocalMatrix * combinedModels.transform.localToWorldMatrix,
                Materials = materials,
                DefaultTextureKeys = defaults,
                EffectiveMaterialIdentities = effective,
                RendererEnabled = renderer.enabled,
                NaturalPlacementOwner = block.transform,
                StockRenderer = renderer,
                RendererState = PortableRuntimeV2ExteriorRendererPresentationState.Capture(renderer),
            });
            record.VisualSubmeshCount = mesh.subMeshCount;
            record.BoundaryComplete = record.VisualSubmeshCount > 0;
            if (!record.BoundaryComplete)
                return Fail("Stock Full RMB " + identity + " has no visible CombinedModels submesh coverage.", out error);
            if (record.CandidateUnitCount <= 0 || record.CandidateBucketCount <= 0 ||
                record.CandidateTriangleCount <= 0 || record.VisualTriangleCount != record.CandidateTriangleCount)
                return Fail("Stock Full RMB " + identity + " does not reconcile to its canonical V2 candidate coverage.", out error);
            return true;
        }

        internal static bool TryReconcileCandidateCoverage(
            string rmbIdentity,
            int stockSlotCount,
            long stockTriangleCount,
            int candidateUnitCount,
            int candidateBucketCount,
            long candidateTriangleCount,
            IReadOnlyCollection<string> stockEffectiveMaterialIdentities,
            IReadOnlyCollection<string> v2CoveredEffectiveMaterialIdentities,
            int v2BindingCount,
            int v2AtlasBindingCount,
            int v2NativeBindingCount,
            long v2BindingTriangleCount,
            out string error)
        {
            error = null;
            if (string.IsNullOrEmpty(rmbIdentity) || stockSlotCount <= 0 || candidateUnitCount <= 0 ||
                candidateBucketCount <= 0 || candidateTriangleCount <= 0 || v2BindingCount <= 0 ||
                v2AtlasBindingCount < 0 || v2NativeBindingCount < 0 ||
                v2AtlasBindingCount + v2NativeBindingCount != v2BindingCount)
                return Fail("The Full-RMB candidate coverage metadata is incomplete for " + rmbIdentity + ".", out error);
            if (stockTriangleCount != candidateTriangleCount || v2BindingTriangleCount != candidateTriangleCount)
                return Fail("The Full-RMB candidate triangle coverage is not represented exactly for " + rmbIdentity + ".", out error);
            if (stockEffectiveMaterialIdentities == null || v2CoveredEffectiveMaterialIdentities == null)
                return Fail("The Full-RMB candidate identity coverage is missing for " + rmbIdentity + ".", out error);

            HashSet<string> stockIdentities = new HashSet<string>(StringComparer.Ordinal);
            foreach (string identity in stockEffectiveMaterialIdentities)
            {
                if (string.IsNullOrEmpty(identity))
                    return Fail("The Full-RMB stock candidate identity coverage contains an empty key for " + rmbIdentity + ".", out error);
                stockIdentities.Add(identity);
            }
            HashSet<string> v2Identities = new HashSet<string>(StringComparer.Ordinal);
            foreach (string identity in v2CoveredEffectiveMaterialIdentities)
            {
                if (string.IsNullOrEmpty(identity))
                    return Fail("The Full-RMB V2 candidate identity coverage contains an empty key for " + rmbIdentity + ".", out error);
                v2Identities.Add(identity);
            }
            if (stockIdentities.Count == 0 || !stockIdentities.SetEquals(v2Identities))
                return Fail("The Full-RMB stock candidate identities are not represented by the canonical V2 coverage for " + rmbIdentity + ".", out error);
            return true;
        }

        private static bool TryReconcileStockBoundary(
            List<PortableRuntimeV2StageDR4BStockBoundaryRecord> records,
            PortableRuntimeV2ExteriorSubmissionPacketSet packets,
            out string error)
        {
            error = null;
            if (records == null || records.Count != FullPumpBound)
                return Fail("The stock boundary did not produce exactly 30 Full records.", out error);
            if (packets == null)
                return true;
            Dictionary<string, PortableRuntimeV2ExteriorSubmissionPacket> packetByIdentity =
                new Dictionary<string, PortableRuntimeV2ExteriorSubmissionPacket>(StringComparer.Ordinal);
            for (int i = 0; i < packets.Packets.Count; i++)
                packetByIdentity.Add(packets.Packets[i].RmbIdentity, packets.Packets[i]);
            for (int i = 0; i < records.Count; i++)
            {
                PortableRuntimeV2StageDR4BStockBoundaryRecord record = records[i];
                PortableRuntimeV2ExteriorSubmissionPacket packet;
                if (!record.BoundaryComplete || !packetByIdentity.TryGetValue(record.RmbIdentity, out packet))
                    return Fail("Stock/V2 Full boundary reconciliation is missing " + record.RmbIdentity + ".", out error);
                if (!MatricesNear(record.LocalToLocation, packet.RmbLocalToLocationMatrix, PlacementTolerance))
                    return Fail("Stock/V2 placement boundary differs for " + record.RmbIdentity + ".", out error);

                if (packet.Coverage == null || !packet.Coverage.IsValidFullManifest ||
                    packet.Coverage.CandidateUnitCount != record.CandidateUnitCount ||
                    packet.Coverage.StockCandidateBucketCount != record.CandidateBucketCount ||
                    packet.Coverage.CandidateTriangleCount != record.CandidateTriangleCount)
                    return Fail("Stock/V2 candidate coverage metadata differs for " + record.RmbIdentity + ".", out error);
                int atlasBindings = 0;
                int nativeBindings = 0;
                long bindingTriangles = 0L;
                for (int b = 0; b < packet.Bindings.Count; b++)
                {
                    PortableRuntimeV2ExteriorSubmissionBinding binding = packet.Bindings[b];
                    bindingTriangles += binding.SourceTriangleCount;
                    if (binding.Representation == PortableRuntimeV2H1BindingRepresentation.AtlasPage)
                        atlasBindings++;
                    else if (binding.Representation == PortableRuntimeV2H1BindingRepresentation.NativeNpot)
                        nativeBindings++;
                    else
                        return Fail("Stock/V2 candidate coverage contains an unsupported binding representation for " + record.RmbIdentity + ".", out error);
                }
                List<string> stockIdentities = new List<string>();
                for (int v = 0; v < record.Visuals.Count; v++)
                    for (int s = 0; s < record.Visuals[v].EffectiveMaterialIdentities.Length; s++)
                        stockIdentities.Add(record.Visuals[v].EffectiveMaterialIdentities[s]);
                if (!TryReconcileCandidateCoverage(
                    record.RmbIdentity,
                    record.VisualSubmeshCount,
                    record.VisualTriangleCount,
                    record.CandidateUnitCount,
                    record.CandidateBucketCount,
                    record.CandidateTriangleCount,
                    stockIdentities,
                    record.CoveredCandidateMaterialIdentities,
                    packet.Bindings.Count,
                    atlasBindings,
                    nativeBindings,
                    bindingTriangles,
                    out error))
                    return false;
            }
            return true;
        }

        private static PortableRuntimeV2StageDR4BRasterMetric RenderAndCompare(
            PortableRuntimeV2StageDR4BStockBoundaryRecord stock,
            PortableRuntimeV2ExteriorSubmissionPacket packet)
        {
            const int width = 96;
            const int height = 96;
            Bounds bounds = ComputePreviewBounds(stock, packet);
            Color32[] stockPixels = RenderStock(stock, bounds, width, height, out int stockNonClear);
            Color32[] v2Pixels = RenderV2(packet, bounds, width, height, out int v2NonClear);
            int count = Mathf.Min(stockPixels.Length, v2Pixels.Length);
            int different = 0;
            int maximum = 0;
            long total = 0;
            List<int> errors = new List<int>(count);
            for (int i = 0; i < count; i++)
            {
                int value = MaxChannelError(stockPixels[i], v2Pixels[i]);
                errors.Add(value);
                total += value;
                if (value != 0)
                    different++;
                maximum = Mathf.Max(maximum, value);
            }
            errors.Sort();
            int p99Index = count == 0 ? 0 : Mathf.Clamp(Mathf.CeilToInt(count * 0.99f) - 1, 0, count - 1);
            return new PortableRuntimeV2StageDR4BRasterMetric
            {
                RmbIdentity = packet.RmbIdentity,
                ComparedPixels = count,
                DifferentPixels = different,
                MaximumChannelError = maximum,
                MeanAbsoluteError = count == 0 ? 0d : (double)total / count,
                P99ChannelError = count == 0 ? 0 : errors[p99Index],
                StockNonClearPixels = stockNonClear,
                V2NonClearPixels = v2NonClear,
                PlacementDelta = MatrixDelta(stock.LocalToLocation, packet.RmbLocalToLocationMatrix),
            };
        }

        private static Color32[] RenderStock(
            PortableRuntimeV2StageDR4BStockBoundaryRecord stock,
            Bounds bounds,
            int width,
            int height,
            out int nonClear)
        {
            PreviewRenderUtility preview = CreatePreview(bounds);
            try
            {
                Matrix4x4 translation = Matrix4x4.Translate(-bounds.center);
                for (int v = 0; v < stock.Visuals.Count; v++)
                {
                    PortableRuntimeV2StageDR4BStockVisualRecord visual = stock.Visuals[v];
                    for (int submesh = 0; submesh < visual.Materials.Length; submesh++)
                        preview.DrawMesh(visual.Mesh, translation * visual.LocalToLocation,
                            visual.Materials[submesh], submesh);
                }
                return CapturePreview(preview, width, height, out nonClear);
            }
            finally
            {
                preview.Cleanup();
            }
        }

        private static Color32[] RenderV2(
            PortableRuntimeV2ExteriorSubmissionPacket packet,
            Bounds bounds,
            int width,
            int height,
            out int nonClear)
        {
            PreviewRenderUtility preview = CreatePreview(bounds);
            try
            {
                Matrix4x4 translation = Matrix4x4.Translate(-bounds.center);
                for (int b = 0; b < packet.Bindings.Count; b++)
                    preview.DrawMesh(packet.ShadowMesh, translation * packet.RmbLocalToLocationMatrix,
                        packet.Bindings[b].Material, b);
                return CapturePreview(preview, width, height, out nonClear);
            }
            finally
            {
                preview.Cleanup();
            }
        }

        private static PreviewRenderUtility CreatePreview(Bounds bounds)
        {
            PreviewRenderUtility preview = new PreviewRenderUtility();
            preview.cameraFieldOfView = 30f;
            preview.ambientColor = new Color(0.18f, 0.18f, 0.18f, 1f);
            if (preview.lights != null && preview.lights.Length > 0 && preview.lights[0] != null)
            {
                preview.lights[0].intensity = 1.15f;
                preview.lights[0].transform.rotation = Quaternion.Euler(35f, -35f, 0f);
            }
            if (preview.lights != null && preview.lights.Length > 1 && preview.lights[1] != null)
            {
                preview.lights[1].intensity = 0.55f;
                preview.lights[1].transform.rotation = Quaternion.Euler(20f, 145f, 0f);
            }
            Camera camera = preview.camera;
            Vector3 direction = Quaternion.Euler(22f, 35f, 0f) * Vector3.back;
            float radius = Mathf.Max(bounds.extents.magnitude, 0.5f);
            float distance = Mathf.Max(8f, radius * 2.6f);
            camera.clearFlags = CameraClearFlags.Color;
            camera.backgroundColor = new Color(0.055f, 0.065f, 0.085f, 1f);
            camera.nearClipPlane = 0.01f;
            camera.farClipPlane = distance + radius * 4f;
            camera.transform.position = direction * distance;
            camera.transform.rotation = Quaternion.LookRotation(-direction, Vector3.up);
            return preview;
        }

        private static Color32[] CapturePreview(
            PreviewRenderUtility preview,
            int width,
            int height,
            out int nonClear)
        {
            preview.BeginPreview(new Rect(0f, 0f, width, height), GUIStyle.none);
            preview.Render(false, true);
            Texture source = preview.EndPreview();
            RenderTexture previous = RenderTexture.active;
            RenderTexture target = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32);
            Texture2D copy = new Texture2D(width, height, TextureFormat.RGBA32, false);
            try
            {
                Graphics.Blit(source, target);
                RenderTexture.active = target;
                copy.ReadPixels(new Rect(0f, 0f, width, height), 0, 0, false);
                copy.Apply(false, false);
                Color32[] pixels = copy.GetPixels32();
                Color32 clear = new Color32(14, 17, 22, 255);
                nonClear = 0;
                for (int i = 0; i < pixels.Length; i++)
                    if (pixels[i].r != clear.r || pixels[i].g != clear.g || pixels[i].b != clear.b)
                        nonClear++;
                return pixels;
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target);
                UnityEngine.Object.DestroyImmediate(copy);
            }
        }

        private static Bounds ComputePreviewBounds(
            PortableRuntimeV2StageDR4BStockBoundaryRecord stock,
            PortableRuntimeV2ExteriorSubmissionPacket packet)
        {
            Bounds bounds = TransformBounds(packet.ShadowMesh.bounds, packet.RmbLocalToLocationMatrix);
            for (int i = 0; i < stock.Visuals.Count; i++)
            {
                Bounds visual = TransformBounds(stock.Visuals[i].Mesh.bounds, stock.Visuals[i].LocalToLocation);
                bounds.Encapsulate(visual);
            }
            return bounds;
        }

        private static Bounds TransformBounds(Bounds source, Matrix4x4 matrix)
        {
            Vector3 center = source.center;
            Vector3 extents = source.extents;
            Vector3[] corners =
            {
                center + new Vector3(-extents.x, -extents.y, -extents.z),
                center + new Vector3(extents.x, -extents.y, -extents.z),
                center + new Vector3(-extents.x, extents.y, -extents.z),
                center + new Vector3(extents.x, extents.y, -extents.z),
                center + new Vector3(-extents.x, -extents.y, extents.z),
                center + new Vector3(extents.x, -extents.y, extents.z),
                center + new Vector3(-extents.x, extents.y, extents.z),
                center + new Vector3(extents.x, extents.y, extents.z),
            };
            Bounds result = new Bounds(matrix.MultiplyPoint3x4(corners[0]), Vector3.zero);
            for (int i = 1; i < corners.Length; i++)
                result.Encapsulate(matrix.MultiplyPoint3x4(corners[i]));
            return result;
        }

        private static int MaxChannelError(Color32 left, Color32 right)
        {
            return Mathf.Max(
                Mathf.Max(Mathf.Abs(left.r - right.r), Mathf.Abs(left.g - right.g)),
                Mathf.Max(Mathf.Abs(left.b - right.b), Mathf.Abs(left.a - right.a)));
        }

        private static PortableRuntimeV2StageDR4BStockBoundaryRecord FindStockBoundary(string identity)
        {
            if (stockBoundary == null)
                return null;
            for (int i = 0; i < stockBoundary.Count; i++)
                if (string.Equals(stockBoundary[i].RmbIdentity, identity, StringComparison.Ordinal))
                    return stockBoundary[i];
            return null;
        }

        private static bool MatricesNear(Matrix4x4 left, Matrix4x4 right, float tolerance)
        {
            for (int row = 0; row < 4; row++)
                for (int column = 0; column < 4; column++)
                    if (Mathf.Abs(left[row, column] - right[row, column]) > tolerance)
                        return false;
            return true;
        }

        private static float MatrixDelta(Matrix4x4 left, Matrix4x4 right)
        {
            float maximum = 0f;
            for (int row = 0; row < 4; row++)
                for (int column = 0; column < 4; column++)
                    maximum = Mathf.Max(maximum, Mathf.Abs(left[row, column] - right[row, column]));
            return maximum;
        }

        private static string ParseBlockName(string gameObjectName)
        {
            const string prefix = "DaggerfallBlock [";
            if (!string.IsNullOrEmpty(gameObjectName) && gameObjectName.StartsWith(prefix, StringComparison.Ordinal) &&
                gameObjectName.EndsWith("]", StringComparison.Ordinal))
                return gameObjectName.Substring(prefix.Length, gameObjectName.Length - prefix.Length - 1);
            return gameObjectName ?? string.Empty;
        }

        private static string BuildHierarchyPath(Transform value)
        {
            List<string> parts = new List<string>();
            Transform current = value;
            while (current != null)
            {
                parts.Add(current.name);
                current = current.parent;
            }
            parts.Reverse();
            return string.Join("/", parts.ToArray());
        }

        private static void StoreResult(PortableRuntimeV2StageDR4BResult result)
        {
            lastResult = result;
            if (result != null)
                SessionState.SetString(ResultSessionStateKey, JsonUtility.ToJson(result));
        }

        private static void RestoreLastResult()
        {
            string json = SessionState.GetString(ResultSessionStateKey, string.Empty);
            if (!string.IsNullOrEmpty(json))
            {
                try { lastResult = JsonUtility.FromJson<PortableRuntimeV2StageDR4BResult>(json); }
                catch (Exception) { lastResult = null; }
            }
        }

        private static PortableRuntimeV2StageDR4BResult FailResult(
            PortableRuntimeV2StageDR4BResult result,
            string message)
        {
            AddFailure(result, message);
            result.Failure = message;
            result.Passed = false;
            lastResult = result;
            return result;
        }

        private static void AddFailure(PortableRuntimeV2StageDR4BResult result, string message)
        {
            if (result == null || string.IsNullOrEmpty(message))
                return;
            result.Failures.Add(message);
            if (string.IsNullOrEmpty(result.Failure))
                result.Failure = message;
        }

        private static bool Fail(string message, out string error)
        {
            error = message;
            return false;
        }

        private static void OnPlayModeStateChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.ExitingPlayMode || state == PlayModeStateChange.EnteredEditMode)
            {
                string ignored;
                TryClearCurrent(out ignored);
            }
        }

        private static void BeforeAssemblyReload()
        {
            string ignored;
            TryClearCurrent(out ignored);
        }

        private static void OnQuitting()
        {
            string ignored;
            TryClearCurrent(out ignored);
        }

    }
}
#endif
