#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using DaggerfallConnect;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.PortableRuntimeV2;
using DaggerfallWorkshop.Utility;
using UnityEditor;
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2.Editor
{
    [Serializable]
    public sealed class PortableRuntimeV2StageDR6DResult
    {
        public bool Executed;
        public bool Passed;
        public string Decision = "D";
        public string Operation;
        public string Failure;
        public bool PlayModeRunning;
        public bool PlayModeSettled;
        public bool DaggerfallReady;
        public bool NaturalDaggerfallTarget;
        public bool Outside;
        public bool AssetInjectionFalse;
        public bool CurrentTokenValid;
        public bool CurrentManifestValid;
        public bool D2CPersistedLastResult;
        public bool D2GLastResult;
        public bool D3CSummerManifestPresent;
        public bool D3CWinterManifestPresent;
        public bool D3GLastResult;
        public bool D4ALastResult;
        public ulong WorldGenerationId;
        public ulong VisibilityRevision;
        public ulong ExteriorVisualContentRevision;
        public PortableRuntimeV2ExteriorSeason EffectiveSeason;
        public string TokenSummary;
        public PortableRuntimeV2ExteriorPartialAuthorityState AuthorityState;
        public string PublishedVisualAuthority;
        public int PartialRmbCount;
        public int CandidateRendererCount;
        public int CandidateEnabledCount;
        public int FallbackRendererCount;
        public int FallbackEnabledCount;
        public int StockPartialRendererCount;
        public int StockPartialEnabledCount;
        public int StockFullRendererCount;
        public int StockFullEnabledCount;
        public int MissingMappingCount;
        public int AmbiguousMappingCount;
        public int DualDisabledVisualHoleCount;
        public int DuplicateOwnershipCount;
        public int CandidatePacketCount;
        public int CandidateBindingCount;
        public int CandidateMaterialIdentityCount;
        public int CandidateMaterialLeaseCount;
        public int MaterialObjectCount;
        public int ActiveMaterialLeaseCount;
        public int FallbackMeshCount;
        public long FallbackMeshBytes;
        public int ProviderTextureCount;
        public long ProviderTextureBytes;
        public long ProviderTextureMetadataBytes;
        public long ProviderStagingBytes;
        public int OwnedResourceCount;
        public int OwnedLeaseCount;
        public long OwnedBytes;
        public int StaleResourceCount;
        public long StaleBytes;
        public long TotalAccountedBytes;
        public int ExactStockMeshCount;
        public int ExactStockColliderCount;
        public int ExactStockMaterialReferenceCount;
        public int ExactParentPlacementCount;
        public int CandidateFallbackPairCount;
        public bool CandidateFallbackPairsValid;
        public bool StockMeshesPreserved;
        public bool StockCollidersPreserved;
        public bool StockMaterialsPreserved;
        public bool ColliderGameplayAuthorityPreserved;
        public bool Full30StatePreserved;
        public bool NoDualDisabledVisualHoles;
        public bool NoDuplicateOwnership;
        public bool R5AStatePreserved;
        public string R5AState;

        public string FormatSummary()
        {
            return string.Format(
                CultureInfo.InvariantCulture,
                "D-R6D {0}: executed={1} passed={2} decision={3} authority={4} Partial={5} candidate={6}/{7} fallback={8}/{9} stockPartial={10}/{11} stockFull={12}/{13} packets={14} bindings={15} leases={16} resources={17}/{18}/{19} stale={20} bytes={21} holes={22} duplicate={23} Full30={24} failure={25}",
                Operation ?? string.Empty,
                Executed,
                Passed,
                Decision,
                PublishedVisualAuthority ?? string.Empty,
                PartialRmbCount,
                CandidateEnabledCount,
                CandidateRendererCount,
                FallbackEnabledCount,
                FallbackRendererCount,
                StockPartialEnabledCount,
                StockPartialRendererCount,
                StockFullEnabledCount,
                StockFullRendererCount,
                CandidatePacketCount,
                CandidateBindingCount,
                CandidateMaterialLeaseCount,
                OwnedResourceCount,
                OwnedLeaseCount,
                OwnedBytes,
                StaleResourceCount,
                TotalAccountedBytes,
                DualDisabledVisualHoleCount,
                DuplicateOwnershipCount,
                Full30StatePreserved,
                Failure ?? string.Empty);
        }
    }

    /// <summary>
    /// Editor-only live bridge for the Partial34 post-combine Architecture-P
    /// owner. It reuses the stopped-qualified D-R6B resolver and Partial
    /// authority core; no Full30 manager or automatic lifecycle is involved.
    /// </summary>
    [InitializeOnLoad]
    public static class PortableRuntimeV2StageDR6DEditorBridge
    {
        public const string PrepareMenuPath =
            "Portable Runtime V2/Stage D-R6D/Prepare Current Daggerfall Partial34 Hybrid Visual Set";
        public const string TransferMenuPath =
            "Portable Runtime V2/Stage D-R6D/Transfer Partial34 Visual Authority to V2";
        public const string RestoreMenuPath =
            "Portable Runtime V2/Stage D-R6D/Restore Partial34 Visual Authority to Legacy";
        public const string ClearMenuPath =
            "Portable Runtime V2/Stage D-R6D/Clear Partial34 Visible Set";

        private const int CanonicalRmbCount = 64;
        private const int ExpectedFullRmbCount = 30;
        private const int ExpectedPartialRmbCount = PortableRuntimeV2ExteriorPartialContract.ExpectedRmbCount;

        private sealed class LiveContext
        {
            public PortableRuntimeV2StageDR3CLiveShadowSnapshot Snapshot;
            public PortableRuntimeV2ExteriorVisualContentToken Token;
            public DaggerfallUnity DfUnity;
            public PortableRuntimeV2StageDR3CAuthoritativeSeasonManifest Manifest;
            public PortableRuntimeV2StageDR2CResult D2C;
            public PortableRuntimeV2StageDR2GResult D2G;
            public PortableRuntimeV2StageDR2CH1SeasonPlan SeasonPlan;
            public DaggerfallLocation Location;
            public Dictionary<string, DaggerfallRMBBlock> Blocks;
            public Dictionary<string, PortableRuntimeV2StageDR1RmbAnalysis> Analyses;
            public Dictionary<string, PortableRuntimeV2StageDR2CH1RmbPlan> Plans;
            public HashSet<string> FullIdentities;
            public List<PortableRuntimeV2StageDR2CH1RmbPlan> PartialPlans;
        }

        private sealed class FullStockEntry
        {
            public MeshFilter Filter;
            public MeshRenderer Renderer;
            public Mesh Mesh;
            public Material[] Materials;
            public bool Enabled;
        }

        private sealed class FullStockSnapshot
        {
            public readonly Dictionary<string, FullStockEntry> Entries =
                new Dictionary<string, FullStockEntry>(StringComparer.Ordinal);
            public PortableRuntimeV2ExteriorVisibleAuthorityManager R5AAuthority;
            public string R5AState;

            public bool Matches()
            {
                if (Entries.Count != ExpectedFullRmbCount)
                    return false;
                foreach (KeyValuePair<string, FullStockEntry> pair in Entries)
                {
                    FullStockEntry entry = pair.Value;
                    if (entry == null || entry.Filter == null || entry.Renderer == null ||
                        entry.Filter.sharedMesh != entry.Mesh || entry.Renderer.enabled != entry.Enabled ||
                        !SameMaterials(entry.Materials, entry.Renderer.sharedMaterials))
                        return false;
                }
                PortableRuntimeV2ExteriorVisibleAuthorityManager current =
                    PortableRuntimeV2StageDR5AEditorBridge.CurrentVisibleAuthority;
                string currentState = FormatR5AState(current);
                return current == R5AAuthority && string.Equals(currentState, R5AState, StringComparison.Ordinal);
            }
        }

        private static PortableRuntimeV2StageDR3AEditorAdapter partialProvider;
        private static PortableRuntimeV2ExteriorOpaqueMaterialCache partialMaterialCache;
        private static PortableRuntimeV2ExteriorPartialCandidatePacketSet partialPacketSet;
        private static List<PortableRuntimeV2ExteriorPartialStockBoundary> partialBoundaries;
        private static PortableRuntimeV2ExteriorPartialVisibleAuthority partialAuthority;
        private static FullStockSnapshot fullStockBefore;
        private static LiveContext lastContext;
        private static PortableRuntimeV2StageDR6DResult lastResult;

        static PortableRuntimeV2StageDR6DEditorBridge()
        {
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
            AssemblyReloadEvents.beforeAssemblyReload += OnBeforeAssemblyReload;
            EditorApplication.quitting += OnQuitting;
        }

        public static PortableRuntimeV2StageDR6DResult LastResult
        {
            get { return lastResult; }
        }

        public static PortableRuntimeV2ExteriorPartialVisibleAuthority CurrentAuthority
        {
            get { return partialAuthority; }
        }

        public static bool HasCurrentPartialSet
        {
            get
            {
                return partialAuthority != null && !partialAuthority.IsDisposed &&
                    partialPacketSet != null && !partialPacketSet.IsDisposed &&
                    partialBoundaries != null;
            }
        }

        [MenuItem(PrepareMenuPath)]
        public static void PrepareCurrentDaggerfallPartial34HybridVisualSet()
        {
            string error;
            if (!TryPrepareCurrent(out error))
                Debug.LogError("D-R6D Partial34 preparation failed closed: " + error);
            else
                Debug.Log(lastResult.FormatSummary());
        }

        [MenuItem(TransferMenuPath)]
        public static void TransferPartial34VisualAuthorityToV2()
        {
            string error;
            if (!TryTransferCurrent(out error))
                Debug.LogError("D-R6D Partial34 transfer failed closed: " + error);
            else
                Debug.Log(lastResult.FormatSummary());
        }

        [MenuItem(RestoreMenuPath)]
        public static void RestorePartial34VisualAuthorityToLegacy()
        {
            string error;
            if (!TryRestoreCurrent(out error))
                Debug.LogError("D-R6D Partial34 Legacy restore failed closed: " + error);
            else
                Debug.Log(lastResult.FormatSummary());
        }

        [MenuItem(ClearMenuPath)]
        public static void ClearPartial34VisibleSet()
        {
            string error;
            if (!TryClearCurrent(out error))
                Debug.LogError("D-R6D Partial34 clear failed closed: " + error);
            else
                Debug.Log(lastResult.FormatSummary());
        }

        public static bool TryPrepareCurrent(out string error)
        {
            error = null;
            PortableRuntimeV2StageDR6DResult result = NewResult("Prepare");
            if (partialAuthority != null || partialPacketSet != null || partialMaterialCache != null ||
                partialProvider != null || partialBoundaries != null)
                return Finish(result, "A D-R6D Partial set already exists; clear it before preparing again.", out error);

            LiveContext context;
            if (!TryBuildLiveContext(out context, out error))
                return Finish(result, error, out error);
            FullStockSnapshot fullSnapshot;
            if (!TryCaptureFullStockState(context, out fullSnapshot, out error))
                return Finish(result, error, out error);
            List<PortableRuntimeV2ExteriorPartialStockBoundary> boundaries;
            if (!TryResolvePartialBoundaries(context, out boundaries, out error))
                return Finish(result, error, out error);

            PortableRuntimeV2StageDR3AEditorAdapter provider = null;
            PortableRuntimeV2ExteriorOpaqueMaterialCache materialCache = null;
            PortableRuntimeV2ExteriorPartialCandidatePacketSet packets = null;
            PortableRuntimeV2ExteriorPartialVisibleAuthority authority = null;
            try
            {
                if (!TryBuildPartialPacketSet(context, boundaries, out provider, out materialCache, out packets, out error))
                    return Finish(result, error, out error);
                authority = new PortableRuntimeV2ExteriorPartialVisibleAuthority();
                if (!authority.TryPrepare(packets, boundaries, context.Token, out error))
                    return FinishPreparedFailure(
                        result,
                        authority,
                        packets,
                        materialCache,
                        provider,
                        error,
                        out error);

                partialProvider = provider;
                partialMaterialCache = materialCache;
                partialPacketSet = packets;
                partialBoundaries = boundaries;
                partialAuthority = authority;
                fullStockBefore = fullSnapshot;
                lastContext = context;
                provider = null;
                materialCache = null;
                packets = null;
                authority = null;

                result = CaptureResult(context, "Prepare");
                result.Passed = result.AuthorityState == PortableRuntimeV2ExteriorPartialAuthorityState.Prepared &&
                    result.PartialRmbCount == ExpectedPartialRmbCount &&
                    result.CandidateRendererCount == ExpectedPartialRmbCount &&
                    result.FallbackRendererCount == ExpectedPartialRmbCount &&
                    result.CandidateEnabledCount == 0 && result.FallbackEnabledCount == 0 &&
                    result.StockPartialEnabledCount == ExpectedPartialRmbCount &&
                    result.CandidateFallbackPairsValid && result.Full30StatePreserved;
                result.Decision = result.Passed ? "A" : "B";
                result.Failure = result.Passed ? null : "D-R6D Prepared state did not satisfy the full bounded contract.";
                lastResult = result;
                if (!result.Passed)
                {
                    string cleanupError;
                    if (!TryClearOwned(out cleanupError))
                    {
                        result.Failure += " cleanup=" + cleanupError;
                        lastResult = result;
                        return false;
                    }
                    ResetReferences();
                    error = result.Failure;
                    return false;
                }
                return true;
            }
            finally
            {
                if (authority != null)
                    authority.Dispose();
                DisposePartialBuild(packets, materialCache, provider);
            }
        }

        public static bool TryTransferCurrent(out string error)
        {
            error = null;
            PortableRuntimeV2StageDR6DResult result = NewResult("Transfer");
            if (partialAuthority == null || partialAuthority.IsDisposed ||
                partialAuthority.State != PortableRuntimeV2ExteriorPartialAuthorityState.Prepared)
                return Finish(result, "D-R6D transfer requires an existing Prepared Partial34 set.", out error);

            LiveContext context;
            if (!TryBuildLiveContext(out context, out error))
                return Finish(result, error, out error);
            if (partialAuthority.PreparedToken != context.Token)
                return Finish(result, "D-R6D transfer rejected a stale world/visibility/content token.", out error);

            if (!partialAuthority.TryCommitToPartialV2(context.Token, out error))
                return Finish(result, error, out error);
            lastContext = context;
            result = CaptureResult(context, "Transfer");
            result.Passed = result.AuthorityState == PortableRuntimeV2ExteriorPartialAuthorityState.PartialV2 &&
                result.CandidateEnabledCount == ExpectedPartialRmbCount &&
                result.FallbackEnabledCount == ExpectedPartialRmbCount &&
                result.StockPartialEnabledCount == 0 &&
                result.DualDisabledVisualHoleCount == 0 && result.DuplicateOwnershipCount == 0 &&
                result.CandidateFallbackPairsValid && result.Full30StatePreserved && result.R5AStatePreserved;
            result.Decision = result.Passed ? "A" : "B";
            result.Failure = result.Passed ? null : "D-R6D PartialV2 transfer did not satisfy the bounded authority contract.";
            lastResult = result;
            if (!result.Passed)
            {
                string restoreError;
                partialAuthority.TryRestoreLegacy(out restoreError);
                error = result.Failure;
                if (!string.IsNullOrEmpty(restoreError))
                    error += " restore=" + restoreError;
                return false;
            }
            return true;
        }

        public static bool TryRestoreCurrent(out string error)
        {
            error = null;
            PortableRuntimeV2StageDR6DResult result = NewResult("Restore");
            if (partialAuthority == null || partialAuthority.IsDisposed)
                return Finish(result, "D-R6D restore requires an existing Partial34 set.", out error);
            LiveContext context;
            if (!TryBuildLiveContext(out context, out error))
                return Finish(result, error, out error);
            if (!partialAuthority.TryRestoreLegacy(out error))
                return Finish(result, error, out error);
            lastContext = context;
            result = CaptureResult(context, "Restore");
            result.Passed = (result.AuthorityState == PortableRuntimeV2ExteriorPartialAuthorityState.Prepared ||
                    result.AuthorityState == PortableRuntimeV2ExteriorPartialAuthorityState.Legacy) &&
                result.StockPartialEnabledCount == ExpectedPartialRmbCount &&
                result.CandidateEnabledCount == 0 && result.FallbackEnabledCount == 0 &&
                result.Full30StatePreserved && result.R5AStatePreserved;
            result.Decision = result.Passed ? "A" : "B";
            result.Failure = result.Passed ? null : "D-R6D Legacy restore did not prove stock-first authority.";
            lastResult = result;
            if (!result.Passed)
            {
                error = result.Failure;
                return false;
            }
            return true;
        }

        public static bool TryClearCurrent(out string error)
        {
            error = null;
            PortableRuntimeV2StageDR6DResult result = NewResult("Clear");
            if (!EditorApplication.isPlaying)
                return Finish(result, "D-R6D live clear is callable only while Play Mode is running.", out error);
            if (!TryClearOwned(out error))
                return Finish(result, error, out error);
            result = CaptureResult(lastContext, "Clear");
            result.Passed = result.AuthorityState == PortableRuntimeV2ExteriorPartialAuthorityState.Legacy &&
                result.CandidateRendererCount == 0 && result.FallbackRendererCount == 0 &&
                result.CandidatePacketCount == 0 && result.CandidateBindingCount == 0 &&
                result.FallbackMeshCount == 0 && result.OwnedResourceCount == 0 &&
                result.OwnedLeaseCount == 0 && result.OwnedBytes == 0L &&
                result.StockPartialEnabledCount == ExpectedPartialRmbCount &&
                result.Full30StatePreserved && result.R5AStatePreserved;
            result.Decision = result.Passed ? "A" : "B";
            result.Failure = result.Passed ? null : "D-R6D clear did not prove zero Partial ownership with stock authority.";
            lastResult = result;
            ResetReferences();
            if (!result.Passed)
            {
                error = result.Failure;
                return false;
            }
            return true;
        }

        private static bool TryBuildLiveContext(out LiveContext context, out string error)
        {
            context = null;
            error = null;
            if (!EditorApplication.isPlaying)
                return Fail("D-R6D live commands are callable only while Play Mode is running.", out error);
            if (EditorApplication.isPaused || EditorApplication.isCompiling || EditorApplication.isUpdating)
                return Fail("D-R6D requires settled, unpaused, non-compiling live Play Mode.", out error);
            if (!PortableRuntimeV2StageDR3CLiveShadowHarness.TryCaptureCurrent(out error))
                return false;

            PortableRuntimeV2StageDR3CLiveShadowSnapshot snapshot =
                PortableRuntimeV2StageDR3CLiveShadowHarness.LastSnapshot;
            if (snapshot == null || !snapshot.HasTarget || !snapshot.Outside || snapshot.AssetInjection ||
                snapshot.MapId != PortableRuntimeV2StageDR3CLiveMapping.CanonicalMapId ||
                !string.Equals(snapshot.RegionName, "Daggerfall", StringComparison.Ordinal) ||
                !string.Equals(snapshot.LocationName, "Daggerfall", StringComparison.Ordinal) ||
                snapshot.CanonicalRmbCount != CanonicalRmbCount ||
                snapshot.FullRmbCount != ExpectedFullRmbCount ||
                snapshot.PartialRmbCount != ExpectedPartialRmbCount ||
                snapshot.WorldGenerationId == 0 || snapshot.VisibilityRevision == 0 ||
                snapshot.ExteriorVisualContentRevision == 0)
                return Fail("D-R6D requires the current natural Daggerfall/Daggerfall 64-RMB exterior target with AssetInjection=false.", out error);
            if (GameObject.Find("PlayerAdvanced") == null)
                return Fail("D-R6D requires the normal PlayerAdvanced gameplay object.", out error);

            DaggerfallUnity dfUnity = DaggerfallUnity.Instance;
            if (dfUnity == null || !dfUnity.IsReady || dfUnity.WorldTime == null ||
                dfUnity.ContentReader == null || !dfUnity.ContentReader.IsReady ||
                dfUnity.MeshReader == null || !dfUnity.MeshReader.IsReady)
                return Fail("D-R6D requires ready Daggerfall readers.", out error);

            PortableRuntimeV2StageDR2CResult d2c = PortableRuntimeV2StageDR2CGlobalCensus.LastResult;
            if (d2c == null || !d2c.EnumerationComplete || !d2c.EffectiveIdentityClosureComplete ||
                d2c.H1Seasons == null)
                return Fail("D-R6D requires the established successful D-R2C result and will not run a new census in Play Mode.", out error);
            PortableRuntimeV2StageDR2GResult d2g = PortableRuntimeV2StageDR2GDemandResidentArchitecture.LastResult;
            if (d2g == null || !d2g.Executed || !d2g.Passed || d2g.Cap512 == null)
                return Fail("D-R6D requires the established successful D-R2G result.", out error);

            PortableRuntimeV2StageDR3CAuthoritativeSeasonManifest manifest;
            if (!PortableRuntimeV2StageDR3CLiveShadowHarness.TryGetCapturedManifest(
                snapshot.EffectiveSeason,
                out manifest,
                out error))
                return false;

            PortableRuntimeV2StageDR2CH1SeasonPlan seasonPlan = FindSeasonPlan(d2c, snapshot.EffectiveSeason);
            Dictionary<string, PortableRuntimeV2StageDR2CH1RmbPlan> plans;
            HashSet<string> fullIdentities;
            List<PortableRuntimeV2StageDR2CH1RmbPlan> partialPlans;
            if (!TryBuildClassification(seasonPlan, manifest, out plans, out fullIdentities, out partialPlans, out error))
                return false;

            PortableRuntimeV2StageDR1CensusResult census;
            try
            {
                census = PortableRuntimeV2StageDR1Census.RunCanonicalDaggerfallCensusForLive();
            }
            catch (Exception exception)
            {
                return Fail("D-R6D live source census failed: " + exception.Message, out error);
            }
            Dictionary<string, PortableRuntimeV2StageDR1RmbAnalysis> analyses;
            if (!TryBuildAnalysisIndex(census, out analyses, out error))
                return false;
            DaggerfallLocation location;
            if (!TryFindCanonicalLocation(out location, out error))
                return false;
            Dictionary<string, DaggerfallRMBBlock> blocks;
            if (!TryBuildLoadedBlockIndex(location, out blocks, out error))
                return false;
            if (!TryReconcileLoadedClassification(plans, blocks, out error))
                return false;

            PortableRuntimeV2GenerationToken generation = PortableRuntimeV2Generation.CaptureToken();
            PortableRuntimeV2ExteriorVisualContentToken token =
                PortableRuntimeV2ExteriorVisualContentAuthority.Capture(generation);
            if (!token.IsValid || token.EffectiveSeason != snapshot.EffectiveSeason ||
                token.GenerationToken.WorldGenerationId.Value != snapshot.WorldGenerationId ||
                token.GenerationToken.VisibilityRevision.Value != snapshot.VisibilityRevision ||
                token.ContentRevision.Value != snapshot.ExteriorVisualContentRevision)
                return Fail("D-R6D current world/visibility/content token did not reconcile to the live target snapshot.", out error);

            context = new LiveContext
            {
                Snapshot = snapshot,
                Token = token,
                DfUnity = dfUnity,
                Manifest = manifest,
                D2C = d2c,
                D2G = d2g,
                SeasonPlan = seasonPlan,
                Location = location,
                Blocks = blocks,
                Analyses = analyses,
                Plans = plans,
                FullIdentities = fullIdentities,
                PartialPlans = partialPlans,
            };
            return true;
        }

        private static bool TryCaptureFullStockState(
            LiveContext context,
            out FullStockSnapshot snapshot,
            out string error)
        {
            snapshot = new FullStockSnapshot();
            error = null;
            if (context == null || context.FullIdentities == null ||
                context.FullIdentities.Count != ExpectedFullRmbCount)
                return Fail("D-R6D Full30 coexistence capture requires exactly 30 planned Full identities.", out error);
            foreach (string identity in context.FullIdentities)
            {
                DaggerfallRMBBlock block;
                if (!context.Blocks.TryGetValue(identity, out block))
                    return Fail("D-R6D Full30 coexistence capture is missing " + identity + ".", out error);
                DaggerfallMesh combined;
                if (!PortableRuntimeV2StageDR4BEditorHarness.TryFindAuthoritativeCombinedModels(
                    block,
                    out combined,
                    out error))
                    return false;
                MeshFilter filter = combined == null ? null : combined.GetComponent<MeshFilter>();
                MeshRenderer renderer = combined == null ? null : combined.GetComponent<MeshRenderer>();
                if (filter == null || renderer == null || filter.sharedMesh == null)
                    return Fail("D-R6D Full30 coexistence capture found an incomplete CombinedModels boundary.", out error);
                snapshot.Entries.Add(identity, new FullStockEntry
                {
                    Filter = filter,
                    Renderer = renderer,
                    Mesh = filter.sharedMesh,
                    Materials = renderer.sharedMaterials,
                    Enabled = renderer.enabled,
                });
            }
            snapshot.R5AAuthority = PortableRuntimeV2StageDR5AEditorBridge.CurrentVisibleAuthority;
            snapshot.R5AState = FormatR5AState(snapshot.R5AAuthority);
            return true;
        }

        private static bool TryResolvePartialBoundaries(
            LiveContext context,
            out List<PortableRuntimeV2ExteriorPartialStockBoundary> boundaries,
            out string error)
        {
            boundaries = new List<PortableRuntimeV2ExteriorPartialStockBoundary>(ExpectedPartialRmbCount);
            error = null;
            ClimateBases climate;
            if (!TryParseClimate(context.SeasonPlan.Climate, out climate, out error))
                return false;
            ClimateSeason climateSeason = context.Token.EffectiveSeason == PortableRuntimeV2ExteriorSeason.Winter
                ? ClimateSeason.Winter
                : ClimateSeason.Summer;
            HashSet<string> identities = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < context.PartialPlans.Count; i++)
            {
                PortableRuntimeV2StageDR2CH1RmbPlan plan = context.PartialPlans[i];
                string identity = BuildIdentity(plan);
                if (!identities.Add(identity))
                    return Fail("D-R6D Partial classification contains duplicate identity " + identity + ".", out error);
                DaggerfallRMBBlock block;
                PortableRuntimeV2StageDR1RmbAnalysis analysis;
                if (!context.Blocks.TryGetValue(identity, out block) ||
                    !context.Analyses.TryGetValue(identity, out analysis))
                    return Fail("D-R6D Partial boundary is missing loaded/source identity " + identity + ".", out error);
                PortableRuntimeV2ExteriorPartialStockBoundary boundary;
                PortableRuntimeV2StageDR6BPartialSlotResolution resolution;
                string resolverError;
                if (!PortableRuntimeV2StageDR6BStockResolver.TryResolve(
                    block,
                    identity,
                    plan.LayoutX,
                    plan.LayoutY,
                    analysis,
                    context.Token,
                    climate,
                    climateSeason,
                    context.Location.transform.worldToLocalMatrix * block.transform.localToWorldMatrix,
                    context.DfUnity,
                    out boundary,
                    out resolution,
                    out resolverError) || boundary == null || resolution == null || !resolution.Passed)
                    return Fail("D-R6D Partial stock resolver failed for " + identity + ": " +
                        (resolverError ?? (resolution == null ? "no resolution" : resolution.Failure)), out error);
                boundaries.Add(boundary);
            }
            if (boundaries.Count != ExpectedPartialRmbCount)
                return Fail("D-R6D did not resolve exactly 34 Partial stock boundaries.", out error);
            return true;
        }

        private static bool TryBuildPartialPacketSet(
            LiveContext context,
            IList<PortableRuntimeV2ExteriorPartialStockBoundary> boundaries,
            out PortableRuntimeV2StageDR3AEditorAdapter provider,
            out PortableRuntimeV2ExteriorOpaqueMaterialCache materialCache,
            out PortableRuntimeV2ExteriorPartialCandidatePacketSet packetSet,
            out string error)
        {
            provider = null;
            materialCache = null;
            packetSet = null;
            error = null;
            try
            {
                provider = PortableRuntimeV2StageDR3AEditorAdapter.BuildLivePartialShadow(
                    context.Token,
                    context.Manifest);
                if (provider == null)
                    return Fail("D-R6D live Partial payload provider returned null.", out error);

                IReadOnlyList<PortableRuntimeV2ExteriorH1PreparedPayload> preparedPayloads =
                    provider.PreparedPartialPayloads;
                if (!TryValidatePartialProviderContract(
                    provider.LastResult,
                    preparedPayloads,
                    out error))
                    return false;

                Dictionary<string, PortableRuntimeV2ExteriorPartialStockBoundary> boundaryByIdentity =
                    new Dictionary<string, PortableRuntimeV2ExteriorPartialStockBoundary>(StringComparer.Ordinal);
                for (int i = 0; i < boundaries.Count; i++)
                    if (boundaries[i] == null || !boundaryByIdentity.TryAdd(boundaries[i].RmbIdentity, boundaries[i]))
                        return Fail("D-R6D Partial boundary set contains a null or duplicate identity.", out error);

                materialCache = new PortableRuntimeV2ExteriorOpaqueMaterialCache();
                List<PortableRuntimeV2ExteriorPartialCandidatePacket> candidates =
                    new List<PortableRuntimeV2ExteriorPartialCandidatePacket>(ExpectedPartialRmbCount);
                IReadOnlyList<PortableRuntimeV2ExteriorH1PreparedPayload> payloads = preparedPayloads;
                for (int i = 0; i < payloads.Count; i++)
                {
                    PortableRuntimeV2ExteriorH1PreparedPayload payload = payloads[i];
                    PortableRuntimeV2ExteriorPartialStockBoundary boundary;
                    if (payload == null || !boundaryByIdentity.TryGetValue(payload.RmbIdentity, out boundary))
                        return Fail("D-R6D Partial provider emitted an unmapped payload.", out error);
                    PortableRuntimeV2ExteriorPartialCandidatePacket candidate;
                    if (!PortableRuntimeV2ExteriorPartialCandidatePacketBuilder.TryBuildFromPreparedPayload(
                        payload,
                        boundary.NaturalPlacementOwner,
                        materialCache,
                        out candidate,
                        out error))
                        return false;
                    candidates.Add(candidate);
                }
                if (!PortableRuntimeV2ExteriorPartialCandidatePacketSet.TryBuild(
                    candidates,
                    context.Token,
                    out packetSet,
                    out error))
                {
                    for (int i = 0; i < candidates.Count; i++)
                        if (candidates[i] != null)
                            candidates[i].Dispose();
                    return false;
                }
                return true;
            }
            catch (Exception exception)
            {
                error = exception.GetType().Name + ": " + exception.Message;
                return false;
            }
        }

        internal static bool TryValidatePartialProviderContract(
            PortableRuntimeV2StageDR3AEditorResult providerResult,
            IReadOnlyList<PortableRuntimeV2ExteriorH1PreparedPayload> preparedPayloads,
            out string error)
        {
            error = null;
            if (providerResult == null)
                return Fail("D-R6D live Partial payload provider returned no result.", out error);
            if (!providerResult.Executed)
                return Fail(
                    "D-R6D live Partial payload provider did not execute: " +
                    ProviderFailureDetail(providerResult),
                    out error);
            if (!providerResult.Passed)
                return Fail(
                    "D-R6D live Partial payload provider failed: " +
                    ProviderFailureDetail(providerResult),
                    out error);
            if (providerResult.PartialRmbCount != ExpectedPartialRmbCount)
                return Fail(
                    "D-R6D live Partial payload provider reported " +
                    providerResult.PartialRmbCount.ToString(CultureInfo.InvariantCulture) +
                    " Partial RMBs; expected " +
                    ExpectedPartialRmbCount.ToString(CultureInfo.InvariantCulture) + ".",
                    out error);
            if (preparedPayloads == null)
                return Fail("D-R6D live Partial payload provider returned no prepared payload surface.", out error);
            if (preparedPayloads.Count != ExpectedPartialRmbCount)
                return Fail(
                    "D-R6D live Partial payload provider returned " +
                    preparedPayloads.Count.ToString(CultureInfo.InvariantCulture) +
                    " prepared RMB payloads; expected " +
                    ExpectedPartialRmbCount.ToString(CultureInfo.InvariantCulture) + ".",
                    out error);
            return true;
        }

        private static string ProviderFailureDetail(PortableRuntimeV2StageDR3AEditorResult providerResult)
        {
            return providerResult == null || string.IsNullOrEmpty(providerResult.Failure)
                ? "no inner failure detail was reported."
                : providerResult.Failure;
        }

        private static PortableRuntimeV2StageDR6DResult CaptureResult(
            LiveContext context,
            string operation)
        {
            PortableRuntimeV2StageDR6DResult result = NewResult(operation);
            result.Executed = true;
            if (context != null)
            {
                PortableRuntimeV2StageDR3CLiveShadowSnapshot snapshot = context.Snapshot;
                result.PlayModeRunning = true;
                result.PlayModeSettled = !EditorApplication.isPaused && !EditorApplication.isCompiling &&
                    !EditorApplication.isUpdating;
                result.DaggerfallReady = context.DfUnity != null && context.DfUnity.IsReady &&
                    context.DfUnity.ContentReader != null && context.DfUnity.ContentReader.IsReady &&
                    context.DfUnity.MeshReader != null && context.DfUnity.MeshReader.IsReady;
                result.NaturalDaggerfallTarget = snapshot != null && snapshot.HasTarget &&
                    snapshot.MapId == PortableRuntimeV2StageDR3CLiveMapping.CanonicalMapId &&
                    string.Equals(snapshot.RegionName, "Daggerfall", StringComparison.Ordinal) &&
                    string.Equals(snapshot.LocationName, "Daggerfall", StringComparison.Ordinal);
                result.Outside = snapshot != null && snapshot.Outside;
                result.AssetInjectionFalse = snapshot != null && !snapshot.AssetInjection;
                result.CurrentTokenValid = context.Token.IsValid;
                result.CurrentManifestValid = context.Manifest != null && context.Manifest.IsValid &&
                    context.Manifest.Season == context.Token.EffectiveSeason;
                result.D2CPersistedLastResult = context.D2C != null && context.D2C.EnumerationComplete &&
                    context.D2C.EffectiveIdentityClosureComplete;
                result.D2GLastResult = context.D2G != null && context.D2G.Executed && context.D2G.Passed;
                result.D3CSummerManifestPresent = TryLoadManifest(
                    PortableRuntimeV2ExteriorSeason.SummerEffective);
                result.D3CWinterManifestPresent = TryLoadManifest(
                    PortableRuntimeV2ExteriorSeason.Winter);
                result.D3GLastResult = HasPassedD3GResult();
                result.D4ALastResult = HasPassedD4AResult();
                result.WorldGenerationId = context.Token.GenerationToken.WorldGenerationId.Value;
                result.VisibilityRevision = context.Token.GenerationToken.VisibilityRevision.Value;
                result.ExteriorVisualContentRevision = context.Token.ContentRevision.Value;
                result.EffectiveSeason = context.Token.EffectiveSeason;
                result.TokenSummary = string.Format(
                    CultureInfo.InvariantCulture,
                    "{0}/{1}/{2}",
                    result.WorldGenerationId,
                    result.VisibilityRevision,
                    result.ExteriorVisualContentRevision);
            }

            result.AuthorityState = partialAuthority == null
                ? PortableRuntimeV2ExteriorPartialAuthorityState.Legacy
                : partialAuthority.State;
            result.PublishedVisualAuthority = partialAuthority == null
                ? "Legacy"
                : partialAuthority.VisualAuthority.ToString();
            result.R5AState = FormatR5AState(PortableRuntimeV2StageDR5AEditorBridge.CurrentVisibleAuthority);
            result.R5AStatePreserved = fullStockBefore == null ||
                fullStockBefore.R5AAuthority == PortableRuntimeV2StageDR5AEditorBridge.CurrentVisibleAuthority &&
                string.Equals(fullStockBefore.R5AState, result.R5AState, StringComparison.Ordinal);

            if (partialAuthority != null)
            {
                IReadOnlyList<PortableRuntimeV2ExteriorPartialVisibleSubmission> submissions =
                    partialAuthority.Submissions;
                result.PartialRmbCount = submissions.Count;
                result.CandidateRendererCount = submissions.Count;
                result.FallbackRendererCount = submissions.Count;
                HashSet<string> identities = new HashSet<string>(StringComparer.Ordinal);
                for (int i = 0; i < submissions.Count; i++)
                {
                    PortableRuntimeV2ExteriorPartialVisibleSubmission submission = submissions[i];
                    if (submission == null)
                        continue;
                    if (submission.CandidateRenderer != null && submission.CandidateRenderer.enabled)
                        result.CandidateEnabledCount++;
                    if (submission.FallbackRenderer != null && submission.FallbackRenderer.enabled)
                        result.FallbackEnabledCount++;
                    if (submission.StockBoundary != null && submission.StockBoundary.StockRenderer != null &&
                        !submission.StockBoundary.StockRenderer.enabled &&
                        (submission.CandidateRenderer == null || !submission.CandidateRenderer.enabled) &&
                        (submission.FallbackRenderer == null || !submission.FallbackRenderer.enabled))
                        result.DualDisabledVisualHoleCount++;
                    if (submission.StockBoundary == null || !identities.Add(submission.StockBoundary.RmbIdentity))
                        result.DuplicateOwnershipCount++;
                    if (IsExactPair(submission))
                        result.CandidateFallbackPairCount++;
                }
            }

            result.CandidateFallbackPairsValid = result.PartialRmbCount == 0 ||
                result.CandidateFallbackPairCount == result.PartialRmbCount;
            result.NoDualDisabledVisualHoles = result.DualDisabledVisualHoleCount == 0;
            result.NoDuplicateOwnership = result.DuplicateOwnershipCount == 0;
            CaptureStockCounts(context, result);
            CaptureResourceCounts(result);
            result.Full30StatePreserved = fullStockBefore == null || fullStockBefore.Matches();
            return result;
        }

        private static void CaptureStockCounts(
            LiveContext context,
            PortableRuntimeV2StageDR6DResult result)
        {
            bool meshPreserved = true;
            bool colliderPreserved = true;
            bool materialPreserved = true;
            bool placementPreserved = true;
            if (partialBoundaries != null)
            {
                result.StockPartialRendererCount = partialBoundaries.Count;
                for (int i = 0; i < partialBoundaries.Count; i++)
                {
                    PortableRuntimeV2ExteriorPartialStockBoundary boundary = partialBoundaries[i];
                    if (boundary == null || boundary.StockRenderer == null)
                        continue;
                    if (boundary.StockRenderer.enabled)
                        result.StockPartialEnabledCount++;
                    bool mesh = boundary.StockFilter != null && boundary.StockFilter.sharedMesh == boundary.OriginalMesh;
                    bool collider = boundary.StockCollider == null || boundary.StockCollider.sharedMesh == boundary.OriginalMesh;
                    bool materials = SameMaterials(boundary.StockMaterials, boundary.StockRenderer.sharedMaterials);
                    bool placement = boundary.NaturalPlacementOwner != null &&
                        boundary.StockRenderer.transform.IsChildOf(boundary.NaturalPlacementOwner) &&
                        boundary.StockRenderer.transform != boundary.NaturalPlacementOwner;
                    if (mesh) result.ExactStockMeshCount++;
                    if (collider) result.ExactStockColliderCount++;
                    if (materials) result.ExactStockMaterialReferenceCount++;
                    if (placement) result.ExactParentPlacementCount++;
                    meshPreserved &= mesh;
                    colliderPreserved &= collider;
                    materialPreserved &= materials;
                    placementPreserved &= placement;
                }
                result.MissingMappingCount = ExpectedPartialRmbCount - partialBoundaries.Count;
            }
            else if (context != null && context.PartialPlans != null)
            {
                result.StockPartialRendererCount = context.PartialPlans.Count;
                for (int i = 0; i < context.PartialPlans.Count; i++)
                {
                    DaggerfallRMBBlock block;
                    if (!context.Blocks.TryGetValue(BuildIdentity(context.PartialPlans[i]), out block))
                    {
                        result.MissingMappingCount++;
                        continue;
                    }
                    DaggerfallMesh combined;
                    string ignored;
                    if (!PortableRuntimeV2StageDR4BEditorHarness.TryFindAuthoritativeCombinedModels(
                        block,
                        out combined,
                        out ignored))
                    {
                        result.AmbiguousMappingCount++;
                        continue;
                    }
                    MeshFilter filter = combined.GetComponent<MeshFilter>();
                    MeshRenderer renderer = combined.GetComponent<MeshRenderer>();
                    if (renderer != null && renderer.enabled)
                        result.StockPartialEnabledCount++;
                    if (filter != null && filter.sharedMesh != null)
                        result.ExactStockMeshCount++;
                    if (renderer != null)
                        result.ExactStockMaterialReferenceCount++;
                    result.ExactStockColliderCount++;
                    result.ExactParentPlacementCount++;
                }
            }

            result.StockMeshesPreserved = meshPreserved;
            result.StockCollidersPreserved = colliderPreserved;
            result.StockMaterialsPreserved = materialPreserved;
            result.ColliderGameplayAuthorityPreserved = colliderPreserved && placementPreserved;

            if (fullStockBefore != null)
            {
                result.StockFullRendererCount = fullStockBefore.Entries.Count;
                foreach (KeyValuePair<string, FullStockEntry> pair in fullStockBefore.Entries)
                    if (pair.Value != null && pair.Value.Renderer != null && pair.Value.Renderer.enabled)
                        result.StockFullEnabledCount++;
            }
            else if (context != null && context.FullIdentities != null)
            {
                result.StockFullRendererCount = context.FullIdentities.Count;
                foreach (string identity in context.FullIdentities)
                {
                    DaggerfallRMBBlock block;
                    if (!context.Blocks.TryGetValue(identity, out block))
                        continue;
                    DaggerfallMesh combined;
                    string ignored;
                    if (PortableRuntimeV2StageDR4BEditorHarness.TryFindAuthoritativeCombinedModels(
                        block,
                        out combined,
                        out ignored))
                    {
                        MeshRenderer renderer = combined.GetComponent<MeshRenderer>();
                        if (renderer != null && renderer.enabled)
                            result.StockFullEnabledCount++;
                    }
                }
            }
        }

        private static void CaptureResourceCounts(PortableRuntimeV2StageDR6DResult result)
        {
            if (partialPacketSet != null && !partialPacketSet.IsDisposed)
            {
                result.CandidatePacketCount = partialPacketSet.PacketCount;
                result.CandidateBindingCount = partialPacketSet.CandidateBindingCount;
                result.CandidateMaterialIdentityCount = partialPacketSet.CandidateMaterialIdentityCount;
                result.CandidateMaterialLeaseCount = partialPacketSet.MaterialLeaseCount;
            }
            if (partialAuthority != null && !partialAuthority.IsDisposed)
            {
                PortableRuntimeV2ExteriorPartialOwnershipSnapshot ownership =
                    partialAuthority.CaptureOwnershipSnapshot();
                result.FallbackMeshCount = ownership.FallbackMeshCount;
                result.FallbackMeshBytes = ownership.FallbackMeshBytes;
            }
            if (partialMaterialCache != null && !partialMaterialCache.IsDisposed)
            {
                result.MaterialObjectCount = partialMaterialCache.MaterialCount;
                result.ActiveMaterialLeaseCount = partialMaterialCache.ActiveLeaseCount;
                PortableRuntimeV2OwnershipSnapshot ownership = partialMaterialCache.CaptureOwnershipSnapshot();
                result.OwnedResourceCount = ownership.ResourceCount;
                result.OwnedLeaseCount = ownership.LeaseCount;
                result.OwnedBytes = ownership.Bytes;
                result.StaleResourceCount = ownership.StaleResourceCount;
                result.StaleBytes = ownership.StaleBytes;
            }
            if (partialProvider != null)
            {
                IReadOnlyList<PortableRuntimeV2H1PreparedTexture> textures = partialProvider.PreparedTextures;
                for (int i = 0; i < textures.Count; i++)
                {
                    PortableRuntimeV2H1PreparedTexture texture = textures[i];
                    if (texture == null)
                        continue;
                    result.ProviderTextureCount++;
                    result.ProviderTextureBytes += texture.AccountedBytes;
                    result.ProviderTextureMetadataBytes += texture.MetadataBytes;
                    result.ProviderStagingBytes += texture.StagingBytes;
                }
            }
            result.TotalAccountedBytes = result.OwnedBytes + result.FallbackMeshBytes +
                result.ProviderTextureBytes + result.ProviderTextureMetadataBytes + result.ProviderStagingBytes;
        }

        private static bool IsExactPair(PortableRuntimeV2ExteriorPartialVisibleSubmission submission)
        {
            if (submission == null || submission.Packet == null || submission.StockBoundary == null ||
                submission.CandidateGameObject == null || submission.FallbackGameObject == null ||
                submission.CandidateMeshFilter == null || submission.FallbackMeshFilter == null ||
                submission.CandidateRenderer == null || submission.FallbackRenderer == null ||
                submission.LegacyFallback == null || !submission.LegacyFallback.IsValid)
                return false;
            bool candidate = submission.CandidateMeshFilter.sharedMesh == submission.Packet.CandidateMesh &&
                submission.CandidateGameObject.transform.parent == submission.StockBoundary.NaturalPlacementOwner &&
                submission.CandidateGameObject.transform.localPosition == Vector3.zero &&
                submission.CandidateGameObject.transform.localRotation == Quaternion.identity &&
                submission.CandidateGameObject.transform.localScale == Vector3.one &&
                submission.StockBoundary.RendererState.Matches(submission.CandidateRenderer) &&
                submission.CandidateGameObject.GetComponents<Collider>().Length == 0 &&
                submission.CandidateGameObject.GetComponents<Rigidbody>().Length == 0 &&
                submission.CandidateGameObject.GetComponent<DaggerfallMesh>() == null;
            bool fallback = submission.FallbackMeshFilter.sharedMesh == submission.LegacyFallback.FallbackMesh &&
                submission.FallbackGameObject.transform.parent == submission.StockBoundary.NaturalPlacementOwner &&
                submission.FallbackGameObject.transform.localPosition == Vector3.zero &&
                submission.FallbackGameObject.transform.localRotation == Quaternion.identity &&
                submission.FallbackGameObject.transform.localScale == Vector3.one &&
                submission.StockBoundary.RendererState.Matches(submission.FallbackRenderer) &&
                submission.FallbackGameObject.GetComponents<Collider>().Length == 0 &&
                submission.FallbackGameObject.GetComponents<Rigidbody>().Length == 0 &&
                submission.FallbackGameObject.GetComponent<DaggerfallMesh>() == null &&
                SameMaterials(submission.LegacyFallback.BorrowedMaterials, submission.FallbackRenderer.sharedMaterials);
            return candidate && fallback;
        }

        private static PortableRuntimeV2StageDR6DResult NewResult(string operation)
        {
            return new PortableRuntimeV2StageDR6DResult
            {
                Executed = true,
                Operation = operation,
                PlayModeRunning = EditorApplication.isPlaying,
                PlayModeSettled = EditorApplication.isPlaying && !EditorApplication.isPaused &&
                    !EditorApplication.isCompiling && !EditorApplication.isUpdating,
                AssetInjectionFalse = DaggerfallUnity.Instance == null ||
                    !DaggerfallUnity.Settings.AssetInjection,
            };
        }

        private static bool Finish(
            PortableRuntimeV2StageDR6DResult result,
            string failure,
            out string error)
        {
            result.Executed = true;
            result.Passed = false;
            result.Decision = "B";
            result.Failure = failure;
            lastResult = result;
            error = failure;
            return false;
        }

        private static bool FinishPreparedFailure(
            PortableRuntimeV2StageDR6DResult result,
            PortableRuntimeV2ExteriorPartialVisibleAuthority authority,
            PortableRuntimeV2ExteriorPartialCandidatePacketSet packets,
            PortableRuntimeV2ExteriorOpaqueMaterialCache materialCache,
            PortableRuntimeV2StageDR3AEditorAdapter provider,
            string failure,
            out string error)
        {
            if (authority != null)
                authority.Dispose();
            DisposePartialBuild(packets, materialCache, provider);
            return Finish(result, failure, out error);
        }

        private static void DisposePartialBuild(
            PortableRuntimeV2ExteriorPartialCandidatePacketSet packets,
            PortableRuntimeV2ExteriorOpaqueMaterialCache materialCache,
            PortableRuntimeV2StageDR3AEditorAdapter provider)
        {
            if (packets != null)
                packets.Dispose();
            if (materialCache != null)
                materialCache.Dispose();
            if (provider != null)
                provider.Dispose();
        }

        private static bool TryClearOwned(out string error)
        {
            error = null;
            string firstError = null;
            if (partialAuthority != null)
            {
                string authorityError;
                if (!partialAuthority.TryClear(out authorityError) && firstError == null)
                    firstError = authorityError;
                if (firstError == null)
                    partialAuthority.Dispose();
                else
                    return Fail(firstError, out error);
                partialAuthority = null;
            }
            if (partialPacketSet != null)
            {
                try { partialPacketSet.Dispose(); }
                catch (Exception exception) { if (firstError == null) firstError = exception.Message; }
                partialPacketSet = null;
            }
            if (partialMaterialCache != null)
            {
                try { partialMaterialCache.Dispose(); }
                catch (Exception exception) { if (firstError == null) firstError = exception.Message; }
                partialMaterialCache = null;
            }
            if (partialProvider != null)
            {
                try { partialProvider.Dispose(); }
                catch (Exception exception) { if (firstError == null) firstError = exception.Message; }
                partialProvider = null;
            }
            if (firstError != null)
                return Fail(firstError, out error);
            return true;
        }

        private static void ResetReferences()
        {
            partialBoundaries = null;
            fullStockBefore = null;
            lastContext = null;
        }

        private static bool TryBuildClassification(
            PortableRuntimeV2StageDR2CH1SeasonPlan seasonPlan,
            PortableRuntimeV2StageDR3CAuthoritativeSeasonManifest manifest,
            out Dictionary<string, PortableRuntimeV2StageDR2CH1RmbPlan> plans,
            out HashSet<string> fullIdentities,
            out List<PortableRuntimeV2StageDR2CH1RmbPlan> partialPlans,
            out string error)
        {
            plans = new Dictionary<string, PortableRuntimeV2StageDR2CH1RmbPlan>(StringComparer.Ordinal);
            fullIdentities = new HashSet<string>(StringComparer.Ordinal);
            partialPlans = new List<PortableRuntimeV2StageDR2CH1RmbPlan>(ExpectedPartialRmbCount);
            error = null;
            if (seasonPlan == null || seasonPlan.Rmbs == null || seasonPlan.Rmbs.Count != CanonicalRmbCount)
                return Fail("D-R6D current-season D-R2C plan does not contain exactly 64 RMBs.", out error);
            for (int i = 0; i < seasonPlan.Rmbs.Count; i++)
            {
                PortableRuntimeV2StageDR2CH1RmbPlan plan = seasonPlan.Rmbs[i];
                if (plan == null)
                    return Fail("D-R6D current-season D-R2C plan contains a null RMB.", out error);
                string identity = BuildIdentity(plan);
                if (!plans.TryAdd(identity, plan))
                    return Fail("D-R6D current-season D-R2C classification contains duplicate identity " + identity + ".", out error);
                if (plan.Coverage == PortableRuntimeV2StageDR1RendererCoverage.FullyCoverable)
                    fullIdentities.Add(identity);
                else if (plan.Coverage == PortableRuntimeV2StageDR1RendererCoverage.PartiallyCoverable)
                    partialPlans.Add(plan);
                else
                    return Fail("D-R6D current-season D-R2C classification contains unsupported coverage for " + identity + ".", out error);
            }
            PortableRuntimeV2ExteriorSeason expectedSeason =
                string.Equals(seasonPlan.Season, "Winter", StringComparison.Ordinal)
                    ? PortableRuntimeV2ExteriorSeason.Winter
                    : PortableRuntimeV2ExteriorSeason.SummerEffective;
            if (manifest == null || !manifest.IsValid || manifest.Season != expectedSeason)
                return Fail("D-R6D current-season D-R3C manifest is not aligned with the D-R2C classification.", out error);
            if (fullIdentities.Count != ExpectedFullRmbCount || partialPlans.Count != ExpectedPartialRmbCount)
                return Fail("D-R6D D-R2C classification did not produce Full30/Partial34.", out error);
            HashSet<string> manifestFull = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < manifest.FullRmbs.Count; i++)
            {
                PortableRuntimeV2StageDR2CH1RmbPlan plan = manifest.FullRmbs[i];
                if (plan == null || !manifestFull.Add(BuildIdentity(plan)))
                    return Fail("D-R6D current-season manifest contains a duplicate or null Full identity.", out error);
            }
            if (!fullIdentities.SetEquals(manifestFull))
                return Fail("D-R6D current-season manifest Full set does not match the accepted classification.", out error);
            return true;
        }

        private static bool TryBuildAnalysisIndex(
            PortableRuntimeV2StageDR1CensusResult census,
            out Dictionary<string, PortableRuntimeV2StageDR1RmbAnalysis> analyses,
            out string error)
        {
            analyses = new Dictionary<string, PortableRuntimeV2StageDR1RmbAnalysis>(StringComparer.Ordinal);
            error = null;
            if (census == null || census.MapId != PortableRuntimeV2StageDR3CLiveMapping.CanonicalMapId ||
                census.Rmbs == null || census.Rmbs.Count != CanonicalRmbCount)
                return Fail("D-R6D live source census did not reconcile to canonical Daggerfall/64 RMBs.", out error);
            for (int i = 0; i < census.Rmbs.Count; i++)
            {
                PortableRuntimeV2StageDR1RmbAnalysis analysis = census.Rmbs[i];
                if (analysis == null || !analysis.SourceLoadSucceeded)
                    return Fail("D-R6D live source census contains a failed source analysis.", out error);
                string identity = BuildIdentity(analysis.LayoutX, analysis.LayoutY, analysis.BlockName);
                if (!analyses.TryAdd(identity, analysis))
                    return Fail("D-R6D live source census contains duplicate identity " + identity + ".", out error);
            }
            return true;
        }

        private static bool TryFindCanonicalLocation(out DaggerfallLocation location, out string error)
        {
            location = null;
            error = null;
            DaggerfallLocation[] locations = UnityEngine.Object.FindObjectsOfType<DaggerfallLocation>(true);
            for (int i = 0; i < locations.Length; i++)
            {
                DaggerfallLocation candidate = locations[i];
                if (candidate == null || candidate.Summary.MapID != PortableRuntimeV2StageDR3CLiveMapping.CanonicalMapId)
                    continue;
                if (location != null)
                    return Fail("D-R6D found more than one canonical Daggerfall location.", out error);
                location = candidate;
            }
            if (location == null)
                return Fail("D-R6D could not find the naturally loaded canonical Daggerfall location.", out error);
            if (!string.Equals(location.Summary.RegionName, "Daggerfall", StringComparison.OrdinalIgnoreCase) ||
                !string.Equals(location.Summary.LocationName, "Daggerfall", StringComparison.OrdinalIgnoreCase))
                return Fail("D-R6D found the map ID but not Daggerfall/Daggerfall.", out error);
            return true;
        }

        private static bool TryBuildLoadedBlockIndex(
            DaggerfallLocation location,
            out Dictionary<string, DaggerfallRMBBlock> blocks,
            out string error)
        {
            blocks = new Dictionary<string, DaggerfallRMBBlock>(StringComparer.Ordinal);
            error = null;
            if (location == null)
                return Fail("D-R6D cannot enumerate a null Daggerfall location.", out error);
            DaggerfallRMBBlock[] components = location.GetComponentsInChildren<DaggerfallRMBBlock>(true);
            if (components == null || components.Length != CanonicalRmbCount)
                return Fail("D-R6D loaded target does not contain exactly 64 RMB blocks.", out error);
            for (int i = 0; i < components.Length; i++)
            {
                DaggerfallRMBBlock block = components[i];
                if (block == null || block.transform == null)
                    return Fail("D-R6D loaded target contains a null RMB block.", out error);
                Matrix4x4 matrix = location.transform.worldToLocalMatrix * block.transform.localToWorldMatrix;
                Vector3 position = matrix.GetColumn(3);
                int layoutX = Mathf.RoundToInt(position.x / RMBLayout.RMBSide);
                int layoutY = Mathf.RoundToInt(position.z / RMBLayout.RMBSide);
                string identity = BuildIdentity(layoutX, layoutY, ParseBlockName(block.gameObject.name));
                if (!blocks.TryAdd(identity, block))
                    return Fail("D-R6D loaded target contains duplicate identity " + identity + ".", out error);
            }
            return true;
        }

        private static bool TryReconcileLoadedClassification(
            Dictionary<string, PortableRuntimeV2StageDR2CH1RmbPlan> plans,
            Dictionary<string, DaggerfallRMBBlock> blocks,
            out string error)
        {
            error = null;
            if (plans == null || blocks == null || plans.Count != CanonicalRmbCount ||
                blocks.Count != CanonicalRmbCount)
                return Fail("D-R6D loaded/planned canonical identity counts do not reconcile to 64.", out error);
            foreach (KeyValuePair<string, PortableRuntimeV2StageDR2CH1RmbPlan> pair in plans)
                if (!blocks.ContainsKey(pair.Key))
                    return Fail("D-R6D loaded target is missing planned identity " + pair.Key + ".", out error);
            foreach (KeyValuePair<string, DaggerfallRMBBlock> pair in blocks)
                if (!plans.ContainsKey(pair.Key))
                    return Fail("D-R6D loaded target contains unplanned identity " + pair.Key + ".", out error);
            return true;
        }

        private static bool TryParseClimate(string name, out ClimateBases climate, out string error)
        {
            climate = ClimateBases.Temperate;
            error = null;
            if (string.IsNullOrEmpty(name))
                return Fail("D-R6D current-season climate is missing.", out error);
            try
            {
                climate = (ClimateBases)Enum.Parse(typeof(ClimateBases), name, true);
                return true;
            }
            catch (Exception exception)
            {
                return Fail("D-R6D current-season climate is invalid: " + exception.Message, out error);
            }
        }

        private static PortableRuntimeV2StageDR2CH1SeasonPlan FindSeasonPlan(
            PortableRuntimeV2StageDR2CResult result,
            PortableRuntimeV2ExteriorSeason season)
        {
            if (result == null || result.H1Seasons == null)
                return null;
            string name = season == PortableRuntimeV2ExteriorSeason.Winter ? "Winter" : "Summer";
            for (int i = 0; i < result.H1Seasons.Count; i++)
                if (result.H1Seasons[i] != null && string.Equals(result.H1Seasons[i].Season, name, StringComparison.Ordinal))
                    return result.H1Seasons[i];
            return null;
        }

        private static string BuildIdentity(PortableRuntimeV2StageDR2CH1RmbPlan plan)
        {
            return plan == null ? string.Empty : BuildIdentity(plan.LayoutX, plan.LayoutY, plan.BlockName);
        }

        private static string BuildIdentity(int layoutX, int layoutY, string blockName)
        {
            return PortableRuntimeV2StageDR3CLiveMapping.BuildRmbIdentity(layoutX, layoutY, blockName);
        }

        private static string ParseBlockName(string gameObjectName)
        {
            const string prefix = "DaggerfallBlock [";
            if (!string.IsNullOrEmpty(gameObjectName) && gameObjectName.StartsWith(prefix, StringComparison.Ordinal) &&
                gameObjectName.EndsWith("]", StringComparison.Ordinal))
                return gameObjectName.Substring(prefix.Length, gameObjectName.Length - prefix.Length - 1);
            return gameObjectName ?? string.Empty;
        }

        private static bool SameMaterials(Material[] left, Material[] right)
        {
            if (left == null || right == null)
                return left == right;
            if (left.Length != right.Length)
                return false;
            for (int i = 0; i < left.Length; i++)
                if (!ReferenceEquals(left[i], right[i]))
                    return false;
            return true;
        }

        private static string FormatR5AState(PortableRuntimeV2ExteriorVisibleAuthorityManager manager)
        {
            return manager == null
                ? "None"
                : manager.State + "/" + manager.VisualAuthority + "/" + manager.VisibleRendererCount.ToString(CultureInfo.InvariantCulture);
        }

        private static bool TryLoadManifest(PortableRuntimeV2ExteriorSeason season)
        {
            PortableRuntimeV2StageDR3CAuthoritativeSeasonManifest manifest;
            string error;
            return PortableRuntimeV2StageDR3CLiveManifestStore.TryLoad(season, out manifest, out error) &&
                manifest != null && manifest.IsValid && manifest.Season == season;
        }

        private static bool HasPassedD3GResult()
        {
            PortableRuntimeV2StageDR3GResult result = PortableRuntimeV2StageDR3GIdentityClosure.LastResult;
            return result != null && result.Executed && result.Passed;
        }

        private static bool HasPassedD4AResult()
        {
            PortableRuntimeV2StageDR4AResult result = PortableRuntimeV2StageDR4AEquivalence.LastResult;
            return result != null && result.Executed && result.Passed;
        }

        private static void OnPlayModeStateChanged(PlayModeStateChange state)
        {
            if (state != PlayModeStateChange.ExitingPlayMode && state != PlayModeStateChange.EnteredEditMode)
                return;
            string ignored;
            TryClearOwned(out ignored);
            ResetReferences();
        }

        private static void OnBeforeAssemblyReload()
        {
            string ignored;
            TryClearOwned(out ignored);
            ResetReferences();
        }

        private static void OnQuitting()
        {
            string ignored;
            TryClearOwned(out ignored);
            ResetReferences();
        }

        private static bool Fail(string message, out string error)
        {
            error = message;
            return false;
        }
    }
}
#endif
