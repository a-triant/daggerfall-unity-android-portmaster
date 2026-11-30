#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.PortableRuntimeV2;
using DaggerfallWorkshop.Utility;
using UnityEditor;
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2.Editor
{
    [Serializable]
    public sealed class PortableRuntimeV2StageDR6CLiveRmbResult
    {
        public string RmbIdentity;
        public string BlockName;
        public int LayoutX;
        public int LayoutY;
        public bool Passed;
        public string Failure;
        public int StockSlotCount;
        public int CandidateSlotCount;
        public int LegacySlotCount;
        public int MixedSlotCount;
        public int UnknownSlotCount;
        public int DuplicateOwnershipSlotCount;
        public int MissingSlotCount;
        public int SourceCandidateUnitCount;
        public long SourceCandidateTriangleCount;
        public long ResolvedCandidateTriangleCount;
        public long LegacyTriangleCount;

        public string FormatSummary()
        {
            return string.Format(
                CultureInfo.InvariantCulture,
                "{0} passed={1} slots={2}/{3}/{4} candidateTriangles={5}/{6} legacyTriangles={7} mixed={8} unknown={9} duplicate={10} missing={11} units={12} failure={13}",
                RmbIdentity ?? string.Empty,
                Passed,
                CandidateSlotCount,
                LegacySlotCount,
                StockSlotCount,
                SourceCandidateTriangleCount,
                ResolvedCandidateTriangleCount,
                LegacyTriangleCount,
                MixedSlotCount,
                UnknownSlotCount,
                DuplicateOwnershipSlotCount,
                MissingSlotCount,
                SourceCandidateUnitCount,
                Failure ?? string.Empty);
        }
    }

    [Serializable]
    public sealed class PortableRuntimeV2StageDR6CLiveAggregate
    {
        public int PartialRmbCount;
        public int CandidateSlotCount;
        public int LegacySlotCount;
        public int TotalSlotCount;
        public int MixedSlotCount;
        public int UnknownSlotCount;
        public int DuplicateOwnershipSlotCount;
        public int MissingSlotCount;
        public int CandidateUnitCount;
        public long CandidateTriangleCount;
        public long ResolvedCandidateTriangleCount;
        public long LegacyTriangleCount;
        public List<PortableRuntimeV2StageDR6CLiveRmbResult> Rmbs =
            new List<PortableRuntimeV2StageDR6CLiveRmbResult>();
    }

    [Serializable]
    public sealed class PortableRuntimeV2StageDR6CLivePreflightFacts
    {
        public bool PlayModeSettled;
        public bool DaggerfallReady;
        public bool NaturalDaggerfallTarget;
        public bool Outside;
        public bool OnePlayerAdvanced;
        public bool AssetInjectionFalse;
        public bool CurrentGenerationValid;
        public bool CurrentVisibilityValid;
        public bool CurrentContentRevisionValid;
        public bool EffectiveSeasonValid;
        public bool CurrentSeasonManifestPresent;
        public bool CurrentSeasonManifestMatches;
        public bool CanonicalRmbSetValid;
        public bool FullPartialCountsValid;
        public bool ZeroV2Ownership;
    }

    [Serializable]
    public sealed class PortableRuntimeV2StageDR6CLiveResult
    {
        public bool Executed;
        public bool Passed;
        public string Decision = "D";
        public string Failure;
        public bool PlayModeRunning;
        public bool PlayModeSettled;
        public bool DaggerfallReady;
        public bool NaturalDaggerfallTarget;
        public bool Outside;
        public bool OnePlayerAdvanced;
        public bool AssetInjectionFalse;
        public bool CurrentGenerationValid;
        public bool CurrentVisibilityValid;
        public bool CurrentContentRevisionValid;
        public bool EffectiveSeasonValid;
        public bool CurrentSeasonManifestPresent;
        public bool CurrentSeasonManifestMatches;
        public bool CanonicalRmbSetValid;
        public bool FullPartialCountsValid;
        public bool ZeroV2OwnershipBefore;
        public bool ZeroV2OwnershipAfter;
        public bool NoV2GraphicsAllocation;
        public bool NoStockRendererMutation;
        public bool NoStockMeshMutation;
        public bool NoStockColliderMutation;
        public bool NoStockMaterialMutation;
        public bool NoStockHierarchyMutation;
        public bool NoStockMutation;
        public bool NoGameplayMutation;
        public bool NoV2HandoffCalled;
        public bool ResultBounded;
        public ulong WorldGenerationId;
        public ulong VisibilityRevision;
        public ulong ExteriorVisualContentRevision;
        public PortableRuntimeV2ExteriorSeason EffectiveSeason;
        public string TokenSummary;
        public int CanonicalRmbCount;
        public int FullRmbCount;
        public int PartialRmbCount;
        public int CandidateSlotCount;
        public int LegacySlotCount;
        public int TotalSlotCount;
        public int MixedSlotCount;
        public int UnknownSlotCount;
        public int DuplicateOwnershipSlotCount;
        public int MissingSlotCount;
        public int CandidateUnitCount;
        public long CandidateTriangleCount;
        public long LegacyTriangleCount;
        public int ResolvedPartialRmbCount;
        public int KDRAAL00StockSlotCount;
        public int KDRAAL00CandidateSlotCount;
        public int KDRAAL00LegacySlotCount;
        public long KDRAAL00CandidateTriangleCount;
        public long KDRAAL00LegacyTriangleCount;
        public int KDRAAL00MixedSlotCount;
        public int KDRAAL00UnknownSlotCount;
        public int KDRAAL00MissingSlotCount;
        public int MARKAA00StockSlotCount;
        public int MARKAA00CandidateSlotCount;
        public int MARKAA00LegacySlotCount;
        public long MARKAA00CandidateTriangleCount;
        public long MARKAA00LegacyTriangleCount;
        public int MARKAA00MixedSlotCount;
        public int MARKAA00UnknownSlotCount;
        public int MARKAA00MissingSlotCount;
        public List<PortableRuntimeV2StageDR6CLiveRmbResult> Rmbs =
            new List<PortableRuntimeV2StageDR6CLiveRmbResult>();

        public string FormatSummary()
        {
            return string.Format(
                CultureInfo.InvariantCulture,
                "D-R6C live Partial34: executed={0} passed={1} decision={2} target={3} outside={4} season={5} token={6} canonical={7} Full/Partial={8}/{9} slots={10}/{11}/{12} candidateUnits={13} triangles={14}/{15} mixed={16} unknown={17} duplicate={18} missing={19} zeroV2={20}/{21} noAllocation={22} noMutation={23} KDRAAL00={24}/{25}/{26}/{27}/{28} MARKAA00={29}/{30}/{31}/{32}/{33} failure={34}",
                Executed,
                Passed,
                Decision,
                NaturalDaggerfallTarget,
                Outside,
                EffectiveSeason,
                TokenSummary ?? string.Empty,
                CanonicalRmbCount,
                FullRmbCount,
                PartialRmbCount,
                CandidateSlotCount,
                LegacySlotCount,
                TotalSlotCount,
                CandidateUnitCount,
                CandidateTriangleCount,
                LegacyTriangleCount,
                MixedSlotCount,
                UnknownSlotCount,
                DuplicateOwnershipSlotCount,
                MissingSlotCount,
                ZeroV2OwnershipBefore,
                ZeroV2OwnershipAfter,
                NoV2GraphicsAllocation,
                NoStockMutation,
                KDRAAL00CandidateSlotCount,
                KDRAAL00LegacySlotCount,
                KDRAAL00StockSlotCount,
                KDRAAL00CandidateTriangleCount,
                KDRAAL00LegacyTriangleCount,
                MARKAA00CandidateSlotCount,
                MARKAA00LegacySlotCount,
                MARKAA00StockSlotCount,
                MARKAA00CandidateTriangleCount,
                MARKAA00LegacyTriangleCount,
                Failure ?? string.Empty);
        }
    }

    /// <summary>
    /// Editor-only, validation-only bridge for the next fresh live Partial34
    /// gate. It observes real stock CombinedModels boundaries through the
    /// stopped-qualified D-R6B resolver. It never creates V2 graphics,
    /// changes stock authority, or invokes a Full30 validator.
    /// </summary>
    [InitializeOnLoad]
    public static class PortableRuntimeV2StageDR6CLiveQualification
    {
        public const string MenuPath =
            "Portable Runtime V2/Stage D-R6C/Validate Current Daggerfall Partial34 Target";

        private const int CanonicalRmbCount = 64;
        private const int ExpectedFullRmbCount = 30;
        private const int ExpectedPartialRmbCount = PortableRuntimeV2ExteriorPartialContract.ExpectedRmbCount;
        private const int ExpectedTotalSlotCount = 1023;
        private const int ExpectedCandidateSlotCount = PortableRuntimeV2ExteriorPartialContract.ExpectedCandidateBucketCount;
        private const int ExpectedLegacySlotCount = PortableRuntimeV2ExteriorPartialContract.ExpectedLegacySlotCount;
        private const int ExpectedCandidateUnitCount = PortableRuntimeV2ExteriorPartialContract.ExpectedCandidateUnitCount;
        private const long ExpectedCandidateTriangleCount = PortableRuntimeV2ExteriorPartialContract.ExpectedCandidateTriangleCount;
        private const long ExpectedLegacyTriangleCount = 5478L;
        private const string KDRAAL00Name = "KDRAAL00.RMB";
        private const string MARKAA00Name = "MARKAA00.RMB";
        private static PortableRuntimeV2StageDR6CLiveResult lastResult;

        private sealed class StockRmbState
        {
            public DaggerfallMesh Combined;
            public MeshFilter Filter;
            public MeshRenderer Renderer;
            public MeshCollider Collider;
            public Mesh FilterMesh;
            public Mesh ColliderMesh;
            public Material[] Materials;
            public int[] DefaultTextures;
            public bool RendererEnabled;
            public bool ColliderEnabled;
            public bool BlockActive;
            public int CombinedChildCount;
            public Matrix4x4 BlockLocalToWorld;
        }

        private sealed class StockState
        {
            private readonly Dictionary<string, StockRmbState> entries =
                new Dictionary<string, StockRmbState>(StringComparer.Ordinal);

            public static bool TryCapture(
                Dictionary<string, DaggerfallRMBBlock> blocks,
                out StockState state,
                out string error)
            {
                state = new StockState();
                error = null;
                if (blocks == null || blocks.Count != ExpectedPartialRmbCount)
                    return Fail("D-R6C stock safety capture requires exactly 34 Partial RMB blocks.", out error);

                foreach (KeyValuePair<string, DaggerfallRMBBlock> pair in blocks)
                {
                    DaggerfallMesh combined;
                    if (!PortableRuntimeV2StageDR4BEditorHarness.TryFindAuthoritativeCombinedModels(
                        pair.Value,
                        out combined,
                        out error))
                        return false;

                    MeshFilter filter = combined.GetComponent<MeshFilter>();
                    MeshRenderer renderer = combined.GetComponent<MeshRenderer>();
                    MeshCollider collider = combined.GetComponent<MeshCollider>();
                    if (filter == null || renderer == null)
                        return Fail("D-R6C stock safety capture found an incomplete CombinedModels boundary.", out error);

                    state.entries.Add(pair.Key, new StockRmbState
                    {
                        Combined = combined,
                        Filter = filter,
                        Renderer = renderer,
                        Collider = collider,
                        FilterMesh = filter.sharedMesh,
                        ColliderMesh = collider == null ? null : collider.sharedMesh,
                        Materials = renderer.sharedMaterials,
                        DefaultTextures = combined.GetDefaultTextures(),
                        RendererEnabled = renderer.enabled,
                        ColliderEnabled = collider == null || collider.enabled,
                        BlockActive = pair.Value.gameObject.activeSelf,
                        CombinedChildCount = combined.transform.childCount,
                        BlockLocalToWorld = pair.Value.transform.localToWorldMatrix,
                    });
                }
                return true;
            }

            public bool Compare(
                StockState other,
                out bool rendererSame,
                out bool meshSame,
                out bool colliderSame,
                out bool materialSame,
                out bool hierarchySame)
            {
                rendererSame = true;
                meshSame = true;
                colliderSame = true;
                materialSame = true;
                hierarchySame = true;
                if (other == null || entries.Count != other.entries.Count)
                {
                    rendererSame = meshSame = colliderSame = materialSame = hierarchySame = false;
                    return false;
                }

                foreach (KeyValuePair<string, StockRmbState> pair in entries)
                {
                    StockRmbState right;
                    if (!other.entries.TryGetValue(pair.Key, out right) || right == null)
                    {
                        rendererSame = meshSame = colliderSame = materialSame = hierarchySame = false;
                        continue;
                    }
                    StockRmbState left = pair.Value;
                    rendererSame &= ReferenceEquals(left.Combined, right.Combined) &&
                        ReferenceEquals(left.Renderer, right.Renderer) &&
                        left.RendererEnabled == right.RendererEnabled;
                    meshSame &= ReferenceEquals(left.Filter, right.Filter) &&
                        ReferenceEquals(left.FilterMesh, right.FilterMesh);
                    colliderSame &= ReferenceEquals(left.Collider, right.Collider) &&
                        ReferenceEquals(left.ColliderMesh, right.ColliderMesh) &&
                        left.ColliderEnabled == right.ColliderEnabled;
                    materialSame &= SameReferences(left.Materials, right.Materials) &&
                        SameValues(left.DefaultTextures, right.DefaultTextures);
                    hierarchySame &= left.BlockActive == right.BlockActive &&
                        left.CombinedChildCount == right.CombinedChildCount &&
                        SameMatrix(left.BlockLocalToWorld, right.BlockLocalToWorld);
                }
                return rendererSame && meshSame && colliderSame && materialSame && hierarchySame;
            }

            private static bool SameReferences(Material[] left, Material[] right)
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

            private static bool SameValues(int[] left, int[] right)
            {
                if (left == null || right == null)
                    return left == right;
                if (left.Length != right.Length)
                    return false;
                for (int i = 0; i < left.Length; i++)
                    if (left[i] != right[i])
                        return false;
                return true;
            }

            private static bool SameMatrix(Matrix4x4 left, Matrix4x4 right)
            {
                for (int row = 0; row < 4; row++)
                    for (int column = 0; column < 4; column++)
                        if (left[row, column] != right[row, column])
                            return false;
                return true;
            }
        }

        public static PortableRuntimeV2StageDR6CLiveResult LastResult
        {
            get { return lastResult; }
        }

        [MenuItem(MenuPath)]
        public static void ValidateCurrentDaggerfallPartial34Target()
        {
            PortableRuntimeV2StageDR6CLiveResult result;
            string error;
            TryRunCurrent(out result, out error);
            if (result != null && result.Passed)
                Debug.Log(result.FormatSummary());
            else
                Debug.LogError(result == null ? "D-R6C live Partial34 validation failed closed." : result.FormatSummary());
        }

        private static bool IsSettledLivePlayMode(
            bool isPlaying,
            bool isPaused,
            bool isCompiling,
            bool isUpdating)
        {
            return isPlaying && !isPaused && !isCompiling && !isUpdating;
        }

        internal static bool IsSettledLivePlayModeForTests(
            bool isPlaying,
            bool isPaused,
            bool isCompiling,
            bool isUpdating,
            bool isPlayingOrWillChangePlaymode)
        {
            // Unity reports isPlayingOrWillChangePlaymode=true throughout
            // established Play Mode. Actual isPlaying plus the remaining
            // editor-idle gates determine whether live validation may start.
            return IsSettledLivePlayMode(
                isPlaying,
                isPaused,
                isCompiling,
                isUpdating);
        }

        public static bool TryRunCurrent(
            out PortableRuntimeV2StageDR6CLiveResult result,
            out string error)
        {
            result = new PortableRuntimeV2StageDR6CLiveResult
            {
                Executed = true,
                PlayModeRunning = EditorApplication.isPlaying,
                PlayModeSettled = IsSettledLivePlayMode(
                    EditorApplication.isPlaying,
                    EditorApplication.isPaused,
                    EditorApplication.isCompiling,
                    EditorApplication.isUpdating),
                NoV2HandoffCalled = true,
            };
            lastResult = result;
            error = null;
            if (!result.PlayModeSettled)
                return Fail(result, "D-R6C requires settled Play Mode.", out error);

            DaggerfallUnity dfUnity = DaggerfallUnity.Instance;
            result.DaggerfallReady = dfUnity != null && dfUnity.IsReady &&
                dfUnity.WorldTime != null && dfUnity.ContentReader != null &&
                dfUnity.ContentReader.IsReady && dfUnity.MeshReader != null &&
                dfUnity.MeshReader.IsReady;
            if (!result.DaggerfallReady)
                return Fail(result, "D-R6C requires a ready DaggerfallUnity, ContentReader, and MeshReader.", out error);

            if (!PortableRuntimeV2StageDR3CLiveShadowHarness.TryCaptureCurrent(out error))
                return Fail(result, error, out error);

            PortableRuntimeV2StageDR3CLiveShadowSnapshot snapshot =
                PortableRuntimeV2StageDR3CLiveShadowHarness.LastSnapshot;
            result.CanonicalRmbCount = snapshot.CanonicalRmbCount;
            result.FullRmbCount = snapshot.FullRmbCount;
            result.PartialRmbCount = snapshot.PartialRmbCount;
            result.NaturalDaggerfallTarget = snapshot.HasTarget &&
                snapshot.MapId == PortableRuntimeV2StageDR3CLiveMapping.CanonicalMapId &&
                string.Equals(snapshot.RegionName, "Daggerfall", StringComparison.OrdinalIgnoreCase) &&
                string.Equals(snapshot.LocationName, "Daggerfall", StringComparison.OrdinalIgnoreCase);
            result.Outside = snapshot.Outside;
            result.AssetInjectionFalse = !snapshot.AssetInjection;
            result.CurrentGenerationValid = snapshot.WorldGenerationId != 0;
            result.CurrentVisibilityValid = snapshot.VisibilityRevision != 0;
            result.CurrentContentRevisionValid = snapshot.ExteriorVisualContentRevision != 0;
            result.EffectiveSeason = snapshot.EffectiveSeason;
            result.EffectiveSeasonValid = snapshot.EffectiveSeason != PortableRuntimeV2ExteriorSeason.Unknown;
            result.CanonicalRmbSetValid = snapshot.CanonicalRmbCount == CanonicalRmbCount;
            result.FullPartialCountsValid = snapshot.FullRmbCount == ExpectedFullRmbCount &&
                snapshot.PartialRmbCount == ExpectedPartialRmbCount;
            result.OnePlayerAdvanced = GameObject.Find("PlayerAdvanced") != null;

            PortableRuntimeV2StageDR3CAuthoritativeSeasonManifest manifest;
            if (!PortableRuntimeV2StageDR3CLiveManifestStore.TryLoad(
                snapshot.EffectiveSeason,
                out manifest,
                out error))
                return Fail(result, error, out error);
            result.CurrentSeasonManifestPresent = manifest != null && manifest.IsValid;
            result.CurrentSeasonManifestMatches = result.CurrentSeasonManifestPresent &&
                manifest.Season == snapshot.EffectiveSeason;

            PortableRuntimeV2GenerationToken generation = PortableRuntimeV2Generation.CaptureToken();
            PortableRuntimeV2ExteriorVisualContentToken token =
                PortableRuntimeV2ExteriorVisualContentAuthority.Capture(generation);
            result.CurrentGenerationValid &= generation.IsValid &&
                generation.WorldGenerationId.Value == snapshot.WorldGenerationId;
            result.CurrentVisibilityValid &= generation.VisibilityRevision.IsValid &&
                generation.VisibilityRevision.Value == snapshot.VisibilityRevision;
            result.CurrentContentRevisionValid &= token.ContentRevision.IsValid &&
                token.ContentRevision.Value == snapshot.ExteriorVisualContentRevision;
            result.EffectiveSeasonValid &= token.IsValid && token.EffectiveSeason == snapshot.EffectiveSeason;
            result.TokenSummary = string.Format(
                CultureInfo.InvariantCulture,
                "{0}/{1}/{2}",
                generation.WorldGenerationId.Value,
                generation.VisibilityRevision.Value,
                token.ContentRevision.Value);

            result.ZeroV2OwnershipBefore = IsZeroV2Ownership(snapshot) &&
                !PortableRuntimeV2StageDR4BEditorHarness.HasCurrentPreviewData &&
                PortableRuntimeV2StageDR5AEditorBridge.CurrentVisibleAuthority == null;
            PortableRuntimeV2StageDR6CLivePreflightFacts facts =
                new PortableRuntimeV2StageDR6CLivePreflightFacts
                {
                    PlayModeSettled = result.PlayModeSettled,
                    DaggerfallReady = result.DaggerfallReady,
                    NaturalDaggerfallTarget = result.NaturalDaggerfallTarget,
                    Outside = result.Outside,
                    OnePlayerAdvanced = result.OnePlayerAdvanced,
                    AssetInjectionFalse = result.AssetInjectionFalse,
                    CurrentGenerationValid = result.CurrentGenerationValid,
                    CurrentVisibilityValid = result.CurrentVisibilityValid,
                    CurrentContentRevisionValid = result.CurrentContentRevisionValid,
                    EffectiveSeasonValid = result.EffectiveSeasonValid,
                    CurrentSeasonManifestPresent = result.CurrentSeasonManifestPresent,
                    CurrentSeasonManifestMatches = result.CurrentSeasonManifestMatches,
                    CanonicalRmbSetValid = result.CanonicalRmbSetValid,
                    FullPartialCountsValid = result.FullPartialCountsValid,
                    ZeroV2Ownership = result.ZeroV2OwnershipBefore,
                };
            if (!ValidatePreflightFactsForTests(facts, out error))
                return Fail(result, error, out error);

            int monthBefore = dfUnity.WorldTime.Now.Month;
            PortableRuntimeV2StageDR2CResult d2c = PortableRuntimeV2StageDR2CGlobalCensus.LastResult;
            if (d2c == null || !d2c.EnumerationComplete ||
                !d2c.EffectiveIdentityClosureComplete || d2c.H1Seasons == null)
                return Fail(result, "D-R6C requires the established successful D-R2C classification in this Editor session.", out error);

            PortableRuntimeV2StageDR2CH1SeasonPlan seasonPlan = FindSeasonPlan(d2c, token.EffectiveSeason);
            if (seasonPlan == null || seasonPlan.Rmbs == null)
                return Fail(result, "D-R6C could not resolve the current-season D-R2C classification.", out error);

            Dictionary<string, PortableRuntimeV2StageDR2CH1RmbPlan> plans;
            HashSet<string> fullIdentities;
            List<PortableRuntimeV2StageDR2CH1RmbPlan> partialPlans;
            if (!TryBuildClassification(
                seasonPlan,
                manifest,
                out plans,
                out fullIdentities,
                out partialPlans,
                out error))
                return Fail(result, error, out error);

            result.FullRmbCount = fullIdentities.Count;
            result.PartialRmbCount = partialPlans.Count;
            result.FullPartialCountsValid = result.FullRmbCount == ExpectedFullRmbCount &&
                result.PartialRmbCount == ExpectedPartialRmbCount;
            if (!result.FullPartialCountsValid)
                return Fail(result, "D-R6C current classification did not reconcile to Full30/Partial34.", out error);

            PortableRuntimeV2StageDR1CensusResult census;
            try
            {
                census = PortableRuntimeV2StageDR1Census.RunCanonicalDaggerfallCensusForLive();
            }
            catch (Exception exception)
            {
                return Fail(result, "D-R6C live source census failed: " + exception.Message, out error);
            }
            Dictionary<string, PortableRuntimeV2StageDR1RmbAnalysis> analyses;
            if (!TryBuildAnalysisIndex(census, out analyses, out error))
                return Fail(result, error, out error);

            DaggerfallLocation location;
            if (!TryFindCanonicalLocation(out location, out error))
                return Fail(result, error, out error);
            Dictionary<string, DaggerfallRMBBlock> loadedBlocks;
            if (!TryBuildLoadedBlockIndex(location, out loadedBlocks, out error))
                return Fail(result, error, out error);
            if (!TryReconcileLoadedClassification(plans, loadedBlocks, out error))
                return Fail(result, error, out error);

            Dictionary<string, DaggerfallRMBBlock> partialBlocks =
                new Dictionary<string, DaggerfallRMBBlock>(StringComparer.Ordinal);
            for (int i = 0; i < partialPlans.Count; i++)
            {
                string identity = BuildIdentity(partialPlans[i]);
                DaggerfallRMBBlock block;
                if (!loadedBlocks.TryGetValue(identity, out block))
                    return Fail(result, "D-R6C is missing loaded Partial RMB " + identity + ".", out error);
                partialBlocks.Add(identity, block);
            }

            StockState before;
            if (!StockState.TryCapture(partialBlocks, out before, out error))
                return Fail(result, error, out error);

            PortableRuntimeV2StageDR6CLiveAggregate aggregate =
                new PortableRuntimeV2StageDR6CLiveAggregate();
            string resolverFailure = null;
            ClimateBases climate;
            if (!TryParseClimate(seasonPlan.Climate, out climate, out error))
                return Fail(result, error, out error);
            ClimateSeason climateSeason = token.EffectiveSeason == PortableRuntimeV2ExteriorSeason.Winter
                ? ClimateSeason.Winter
                : ClimateSeason.Summer;

            try
            {
                for (int i = 0; i < partialPlans.Count; i++)
                {
                    PortableRuntimeV2StageDR2CH1RmbPlan plan = partialPlans[i];
                    string identity = BuildIdentity(plan);
                    DaggerfallRMBBlock block = partialBlocks[identity];
                    PortableRuntimeV2StageDR1RmbAnalysis analysis;
                    if (!analyses.TryGetValue(identity, out analysis))
                    {
                        resolverFailure = "D-R6C is missing source analysis for " + identity + ".";
                        break;
                    }

                    PortableRuntimeV2ExteriorPartialStockBoundary boundary;
                    PortableRuntimeV2StageDR6BPartialSlotResolution resolution;
                    string resolverError;
                    bool resolved = PortableRuntimeV2StageDR6BStockResolver.TryResolve(
                        block,
                        identity,
                        plan.LayoutX,
                        plan.LayoutY,
                        analysis,
                        token,
                        climate,
                        climateSeason,
                        location.transform.worldToLocalMatrix * block.transform.localToWorldMatrix,
                        dfUnity,
                        out boundary,
                        out resolution,
                        out resolverError);
                    boundary = null;
                    PortableRuntimeV2StageDR6CLiveRmbResult row = ToRow(plan, resolution, resolved, resolverError);
                    aggregate.Rmbs.Add(row);
                    AddAggregate(aggregate, row);
                    if (!resolved)
                    {
                        resolverFailure = resolverError;
                        break;
                    }
                }
            }
            catch (Exception exception)
            {
                resolverFailure = exception.GetType().Name + ": " + exception.Message;
            }

            StockState after;
            if (!StockState.TryCapture(partialBlocks, out after, out error))
                return Fail(result, error, out error);
            bool rendererSame;
            bool meshSame;
            bool colliderSame;
            bool materialSame;
            bool hierarchySame;
            bool stockSame = before.Compare(
                after,
                out rendererSame,
                out meshSame,
                out colliderSame,
                out materialSame,
                out hierarchySame);
            result.NoStockRendererMutation = rendererSame;
            result.NoStockMeshMutation = meshSame;
            result.NoStockColliderMutation = colliderSame;
            result.NoStockMaterialMutation = materialSame;
            result.NoStockHierarchyMutation = hierarchySame;
            result.NoStockMutation = stockSame;

            PortableRuntimeV2StageDR3CLiveShadowSnapshot afterSnapshot =
                PortableRuntimeV2StageDR3CLiveShadowHarness.LastSnapshot;
            result.ZeroV2OwnershipAfter = IsZeroV2Ownership(afterSnapshot) &&
                !PortableRuntimeV2StageDR4BEditorHarness.HasCurrentPreviewData &&
                PortableRuntimeV2StageDR5AEditorBridge.CurrentVisibleAuthority == null;
            result.NoV2GraphicsAllocation = result.ZeroV2OwnershipBefore && result.ZeroV2OwnershipAfter;
            PortableRuntimeV2ExteriorVisualContentToken afterToken =
                PortableRuntimeV2ExteriorVisualContentAuthority.Capture(
                    PortableRuntimeV2Generation.CaptureToken());
            int monthAfter = dfUnity.WorldTime.Now.Month;
            result.NoGameplayMutation = monthBefore == monthAfter &&
                !DaggerfallUnity.Settings.AssetInjection &&
                afterToken == token;

            CopyAggregate(result, aggregate);
            result.ResultBounded = result.Rmbs != null &&
                result.Rmbs.Count <= ExpectedPartialRmbCount;
            if (!string.IsNullOrEmpty(resolverFailure))
                return Fail(result, resolverFailure, out error);
            if (!result.NoStockMutation || !result.NoGameplayMutation)
                return Fail(result, "D-R6C stock/gameplay safety comparison changed during resolver observation.", out error);
            if (!result.NoV2GraphicsAllocation)
                return Fail(result, "D-R6C detected V2 graphics ownership before or after validation.", out error);
            if (!result.ResultBounded)
                return Fail(result, "D-R6C result exceeded the bounded Partial34 row contract.", out error);
            if (!ValidateAggregateForTests(aggregate, out error))
                return Fail(result, error, out error);

            PortableRuntimeV2StageDR6CLiveRmbResult kdra;
            PortableRuntimeV2StageDR6CLiveRmbResult mark;
            if (!TryFindRepresentativeRows(aggregate, out kdra, out mark, out error))
                return Fail(result, error, out error);
            SetRepresentativeResult(result, kdra, mark);
            result.Passed = true;
            result.Decision = "A";
            result.Failure = null;
            lastResult = result;
            return true;
        }

        public static bool ValidatePreflightFactsForTests(
            PortableRuntimeV2StageDR6CLivePreflightFacts facts,
            out string error)
        {
            error = null;
            if (facts == null)
                return Fail("D-R6C preflight facts are missing.", out error);
            if (!facts.PlayModeSettled)
                return Fail("D-R6C requires settled Play Mode.", out error);
            if (!facts.DaggerfallReady)
                return Fail("D-R6C requires DaggerfallUnity and its readers to be ready.", out error);
            if (!facts.NaturalDaggerfallTarget)
                return Fail("D-R6C requires the natural Daggerfall/Daggerfall target.", out error);
            if (!facts.Outside)
                return Fail("D-R6C requires the player outside.", out error);
            if (!facts.OnePlayerAdvanced)
                return Fail("D-R6C requires exactly one PlayerAdvanced object.", out error);
            if (!facts.AssetInjectionFalse)
                return Fail("D-R6C requires AssetInjection=false.", out error);
            if (!facts.CurrentGenerationValid)
                return Fail("D-R6C requires a valid current WorldGenerationId.", out error);
            if (!facts.CurrentVisibilityValid)
                return Fail("D-R6C requires a valid current VisibilityRevision.", out error);
            if (!facts.CurrentContentRevisionValid)
                return Fail("D-R6C requires a valid current ExteriorVisualContentRevision.", out error);
            if (!facts.EffectiveSeasonValid)
                return Fail("D-R6C requires a valid current effective season.", out error);
            if (!facts.CurrentSeasonManifestPresent)
                return Fail("D-R6C requires the current-season D-R3C live manifest.", out error);
            if (!facts.CurrentSeasonManifestMatches)
                return Fail("D-R6C current-season manifest does not match the current effective season.", out error);
            if (!facts.CanonicalRmbSetValid)
                return Fail("D-R6C requires the canonical 64-RMB hierarchy.", out error);
            if (!facts.FullPartialCountsValid)
                return Fail("D-R6C requires Full30/Partial34 classification.", out error);
            if (!facts.ZeroV2Ownership)
                return Fail("D-R6C requires zero V2 graphics ownership before validation.", out error);
            return true;
        }

        public static bool ValidateAggregateForTests(
            PortableRuntimeV2StageDR6CLiveAggregate aggregate,
            out string error)
        {
            error = null;
            if (aggregate == null || aggregate.Rmbs == null)
                return Fail("D-R6C Partial aggregate is missing.", out error);
            if (aggregate.PartialRmbCount != ExpectedPartialRmbCount)
                return Fail("D-R6C Partial aggregate did not reconcile to 34 RMBs.", out error);
            if (aggregate.CandidateSlotCount != ExpectedCandidateSlotCount ||
                aggregate.LegacySlotCount != ExpectedLegacySlotCount ||
                aggregate.TotalSlotCount != ExpectedTotalSlotCount)
                return Fail("D-R6C Partial slot aggregate did not reconcile to 870/153/1023.", out error);
            if (aggregate.MixedSlotCount != 0 || aggregate.UnknownSlotCount != 0 ||
                aggregate.DuplicateOwnershipSlotCount != 0 || aggregate.MissingSlotCount != 0)
                return Fail("D-R6C Partial slot aggregate contains mixed, unknown, duplicate, or missing ownership.", out error);
            if (aggregate.CandidateUnitCount != ExpectedCandidateUnitCount ||
                aggregate.CandidateTriangleCount != ExpectedCandidateTriangleCount ||
                aggregate.ResolvedCandidateTriangleCount != ExpectedCandidateTriangleCount ||
                aggregate.LegacyTriangleCount != ExpectedLegacyTriangleCount)
                return Fail("D-R6C Partial source/stock triangle aggregate did not reconcile to the accepted result.", out error);
            if (aggregate.Rmbs.Count != ExpectedPartialRmbCount)
                return Fail("D-R6C Partial result rows are not exactly bounded to 34.", out error);

            HashSet<string> identities = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < aggregate.Rmbs.Count; i++)
            {
                PortableRuntimeV2StageDR6CLiveRmbResult row = aggregate.Rmbs[i];
                if (row == null || !row.Passed || !identities.Add(row.RmbIdentity))
                    return Fail("D-R6C Partial result rows contain a failed or duplicate identity.", out error);
            }
            PortableRuntimeV2StageDR6CLiveRmbResult kdra;
            PortableRuntimeV2StageDR6CLiveRmbResult mark;
            if (!TryFindRepresentativeRows(aggregate, out kdra, out mark, out error))
                return false;
            if (!IsRepresentative(kdra, 34, 28, 6, 1892L, 144L) ||
                !IsRepresentative(mark, 41, 36, 5, 1496L, 158L))
                return Fail("D-R6C representative Partial rows did not reconcile to the accepted KDRAAL00/MARKAA00 values.", out error);
            return true;
        }

        internal static bool TryFindRepresentativeRowsForTests(
            PortableRuntimeV2StageDR6CLiveAggregate aggregate,
            out PortableRuntimeV2StageDR6CLiveRmbResult kdra,
            out PortableRuntimeV2StageDR6CLiveRmbResult mark,
            out string error)
        {
            return TryFindRepresentativeRows(aggregate, out kdra, out mark, out error);
        }

        internal static bool ApplyRepresentativeRowsForTests(
            PortableRuntimeV2StageDR6CLiveResult result,
            PortableRuntimeV2StageDR6CLiveAggregate aggregate,
            out string error)
        {
            PortableRuntimeV2StageDR6CLiveRmbResult kdra;
            PortableRuntimeV2StageDR6CLiveRmbResult mark;
            if (!TryFindRepresentativeRows(aggregate, out kdra, out mark, out error))
                return false;
            SetRepresentativeResult(result, kdra, mark);
            error = null;
            return true;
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
                return Fail("D-R6C current-season D-R2C plan does not contain exactly 64 RMBs.", out error);
            for (int i = 0; i < seasonPlan.Rmbs.Count; i++)
            {
                PortableRuntimeV2StageDR2CH1RmbPlan plan = seasonPlan.Rmbs[i];
                if (plan == null)
                    return Fail("D-R6C current-season D-R2C plan contains a null RMB.", out error);
                string identity = BuildIdentity(plan);
                if (!plans.ContainsKey(identity))
                    plans.Add(identity, plan);
                else
                    return Fail("D-R6C current-season D-R2C classification contains duplicate identity " + identity + ".", out error);
                if (plan.Coverage == PortableRuntimeV2StageDR1RendererCoverage.FullyCoverable)
                    fullIdentities.Add(identity);
                else if (plan.Coverage == PortableRuntimeV2StageDR1RendererCoverage.PartiallyCoverable)
                    partialPlans.Add(plan);
                else
                    return Fail("D-R6C current-season D-R2C classification contains unsupported coverage for " + identity + ".", out error);
            }
            if (manifest == null || !manifest.IsValid || manifest.Season !=
                (string.Equals(seasonPlan.Season, "Winter", StringComparison.Ordinal)
                    ? PortableRuntimeV2ExteriorSeason.Winter
                    : PortableRuntimeV2ExteriorSeason.SummerEffective))
                return Fail("D-R6C current-season manifest is not aligned with the D-R2C classification.", out error);
            if (fullIdentities.Count != ExpectedFullRmbCount || partialPlans.Count != ExpectedPartialRmbCount)
                return Fail("D-R6C D-R2C classification did not produce Full30/Partial34.", out error);

            HashSet<string> manifestFull = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < manifest.FullRmbs.Count; i++)
            {
                PortableRuntimeV2StageDR2CH1RmbPlan plan = manifest.FullRmbs[i];
                if (plan == null || !manifestFull.Add(BuildIdentity(plan)))
                    return Fail("D-R6C current-season manifest contains a duplicate or null Full identity.", out error);
            }
            if (!fullIdentities.SetEquals(manifestFull))
                return Fail("D-R6C current-season manifest Full set does not match current accepted classification.", out error);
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
                return Fail("D-R6C live source census did not reconcile to canonical Daggerfall/64 RMBs.", out error);
            for (int i = 0; i < census.Rmbs.Count; i++)
            {
                PortableRuntimeV2StageDR1RmbAnalysis analysis = census.Rmbs[i];
                if (analysis == null || !analysis.SourceLoadSucceeded)
                    return Fail("D-R6C live source census contains a failed source analysis.", out error);
                string identity = BuildIdentity(analysis.LayoutX, analysis.LayoutY, analysis.BlockName);
                if (!analyses.ContainsKey(identity))
                    analyses.Add(identity, analysis);
                else
                    return Fail("D-R6C live source census contains duplicate identity " + identity + ".", out error);
            }
            return true;
        }

        private static bool TryFindCanonicalLocation(
            out DaggerfallLocation location,
            out string error)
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
                    return Fail("D-R6C found more than one canonical Daggerfall location.", out error);
                location = candidate;
            }
            if (location == null)
                return Fail("D-R6C could not find the naturally loaded canonical Daggerfall location.", out error);
            if (!string.Equals(location.Summary.RegionName, "Daggerfall", StringComparison.OrdinalIgnoreCase) ||
                !string.Equals(location.Summary.LocationName, "Daggerfall", StringComparison.OrdinalIgnoreCase))
                return Fail("D-R6C found the map ID but not Daggerfall/Daggerfall.", out error);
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
                return Fail("D-R6C cannot enumerate a null Daggerfall location.", out error);
            DaggerfallRMBBlock[] components = location.GetComponentsInChildren<DaggerfallRMBBlock>(true);
            if (components == null || components.Length != CanonicalRmbCount)
                return Fail("D-R6C loaded target does not contain exactly 64 RMB blocks.", out error);
            for (int i = 0; i < components.Length; i++)
            {
                DaggerfallRMBBlock block = components[i];
                if (block == null || block.transform == null)
                    return Fail("D-R6C loaded target contains a null RMB block.", out error);
                Matrix4x4 matrix = location.transform.worldToLocalMatrix * block.transform.localToWorldMatrix;
                Vector3 position = matrix.GetColumn(3);
                int layoutX = Mathf.RoundToInt(position.x / RMBLayout.RMBSide);
                int layoutY = Mathf.RoundToInt(position.z / RMBLayout.RMBSide);
                string identity = BuildIdentity(layoutX, layoutY, ParseBlockName(block.gameObject.name));
                if (blocks.ContainsKey(identity))
                    return Fail("D-R6C loaded target contains duplicate identity " + identity + ".", out error);
                blocks.Add(identity, block);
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
                return Fail("D-R6C loaded/planned canonical identity counts do not reconcile to 64.", out error);
            foreach (KeyValuePair<string, PortableRuntimeV2StageDR2CH1RmbPlan> pair in plans)
                if (!blocks.ContainsKey(pair.Key))
                    return Fail("D-R6C loaded target is missing planned identity " + pair.Key + ".", out error);
            foreach (KeyValuePair<string, DaggerfallRMBBlock> pair in blocks)
                if (!plans.ContainsKey(pair.Key))
                    return Fail("D-R6C loaded target contains unplanned identity " + pair.Key + ".", out error);
            return true;
        }

        private static bool TryParseClimate(string name, out ClimateBases climate, out string error)
        {
            climate = ClimateBases.Temperate;
            error = null;
            if (string.IsNullOrEmpty(name))
                return Fail("D-R6C current-season climate is missing.", out error);
            try
            {
                climate = (ClimateBases)Enum.Parse(typeof(ClimateBases), name, true);
                return true;
            }
            catch (Exception exception)
            {
                return Fail("D-R6C current-season climate is invalid: " + exception.Message, out error);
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

        private static PortableRuntimeV2StageDR6CLiveRmbResult ToRow(
            PortableRuntimeV2StageDR2CH1RmbPlan plan,
            PortableRuntimeV2StageDR6BPartialSlotResolution resolution,
            bool passed,
            string failure)
        {
            return new PortableRuntimeV2StageDR6CLiveRmbResult
            {
                RmbIdentity = resolution == null || string.IsNullOrEmpty(resolution.RmbIdentity)
                    ? BuildIdentity(plan)
                    : resolution.RmbIdentity,
                BlockName = plan == null ? string.Empty : plan.BlockName,
                LayoutX = plan == null ? -1 : plan.LayoutX,
                LayoutY = plan == null ? -1 : plan.LayoutY,
                Passed = passed && resolution != null && resolution.Passed,
                Failure = failure ?? (resolution == null ? "D-R6C resolver returned no result." : resolution.Failure),
                StockSlotCount = resolution == null ? 0 : resolution.StockSlotCount,
                CandidateSlotCount = resolution == null ? 0 : resolution.CandidateSlotCount,
                LegacySlotCount = resolution == null ? 0 : resolution.LegacySlotCount,
                MixedSlotCount = resolution == null ? 0 : resolution.MixedBucketCount,
                UnknownSlotCount = resolution == null ? 0 : resolution.UnknownBucketCount,
                DuplicateOwnershipSlotCount = resolution == null ? 0 : resolution.DuplicateDefaultKeyCount,
                MissingSlotCount = resolution == null ? 0 : resolution.MissingBucketCount,
                SourceCandidateUnitCount = plan == null ? 0 : plan.CandidateUnitCount,
                SourceCandidateTriangleCount = plan == null ? 0L : plan.CandidateTriangleCount,
                ResolvedCandidateTriangleCount = resolution == null ? 0L : resolution.CandidateTriangleCount,
                LegacyTriangleCount = resolution == null ? 0L : resolution.LegacyTriangleCount,
            };
        }

        private static void AddAggregate(
            PortableRuntimeV2StageDR6CLiveAggregate aggregate,
            PortableRuntimeV2StageDR6CLiveRmbResult row)
        {
            if (aggregate == null || row == null)
                return;
            aggregate.PartialRmbCount++;
            aggregate.CandidateSlotCount += row.CandidateSlotCount;
            aggregate.LegacySlotCount += row.LegacySlotCount;
            aggregate.TotalSlotCount += row.StockSlotCount;
            aggregate.MixedSlotCount += row.MixedSlotCount;
            aggregate.UnknownSlotCount += row.UnknownSlotCount;
            aggregate.DuplicateOwnershipSlotCount += row.DuplicateOwnershipSlotCount;
            aggregate.MissingSlotCount += row.MissingSlotCount;
            aggregate.CandidateUnitCount += row.SourceCandidateUnitCount;
            aggregate.CandidateTriangleCount += row.SourceCandidateTriangleCount;
            aggregate.ResolvedCandidateTriangleCount += row.ResolvedCandidateTriangleCount;
            aggregate.LegacyTriangleCount += row.LegacyTriangleCount;
        }

        private static void CopyAggregate(
            PortableRuntimeV2StageDR6CLiveResult result,
            PortableRuntimeV2StageDR6CLiveAggregate aggregate)
        {
            result.Rmbs = aggregate.Rmbs;
            result.ResolvedPartialRmbCount = aggregate.PartialRmbCount;
            result.CandidateSlotCount = aggregate.CandidateSlotCount;
            result.LegacySlotCount = aggregate.LegacySlotCount;
            result.TotalSlotCount = aggregate.TotalSlotCount;
            result.MixedSlotCount = aggregate.MixedSlotCount;
            result.UnknownSlotCount = aggregate.UnknownSlotCount;
            result.DuplicateOwnershipSlotCount = aggregate.DuplicateOwnershipSlotCount;
            result.MissingSlotCount = aggregate.MissingSlotCount;
            result.CandidateUnitCount = aggregate.CandidateUnitCount;
            result.CandidateTriangleCount = aggregate.CandidateTriangleCount;
            result.LegacyTriangleCount = aggregate.LegacyTriangleCount;
        }

        private static bool TryFindRepresentativeRows(
            PortableRuntimeV2StageDR6CLiveAggregate aggregate,
            out PortableRuntimeV2StageDR6CLiveRmbResult kdra,
            out PortableRuntimeV2StageDR6CLiveRmbResult mark,
            out string error)
        {
            kdra = null;
            mark = null;
            error = null;
            if (!TryFindUniqueRepresentativeRow(
                aggregate,
                KDRAAL00Name,
                6,
                5,
                out kdra,
                out error))
                return false;
            if (!TryFindUniqueRepresentativeRow(
                aggregate,
                MARKAA00Name,
                4,
                4,
                out mark,
                out error))
                return false;
            return true;
        }

        private static bool TryFindUniqueRepresentativeRow(
            PortableRuntimeV2StageDR6CLiveAggregate aggregate,
            string blockName,
            int layoutX,
            int layoutY,
            out PortableRuntimeV2StageDR6CLiveRmbResult row,
            out string error)
        {
            row = null;
            error = null;
            if (aggregate == null || aggregate.Rmbs == null)
                return Fail("D-R6C representative lookup received no Partial rows.", out error);

            string expectedIdentity = BuildIdentity(blockName, layoutX, layoutY);
            int matchCount = 0;
            for (int i = 0; i < aggregate.Rmbs.Count; i++)
            {
                PortableRuntimeV2StageDR6CLiveRmbResult candidate = aggregate.Rmbs[i];
                if (candidate == null ||
                    !string.Equals(candidate.BlockName, blockName, StringComparison.Ordinal) ||
                    candidate.LayoutX != layoutX ||
                    candidate.LayoutY != layoutY ||
                    !string.Equals(candidate.RmbIdentity, expectedIdentity, StringComparison.Ordinal))
                    continue;
                matchCount++;
                if (matchCount > 1)
                    return Fail(
                        "D-R6C representative lookup found multiple rows for " + expectedIdentity + ".",
                        out error);
                row = candidate;
            }
            if (matchCount == 0)
                return Fail(
                    "D-R6C representative lookup found zero rows for " + expectedIdentity + ".",
                    out error);
            return true;
        }

        private static void SetRepresentativeResult(
            PortableRuntimeV2StageDR6CLiveResult result,
            PortableRuntimeV2StageDR6CLiveRmbResult kdra,
            PortableRuntimeV2StageDR6CLiveRmbResult mark)
        {
            if (result == null || kdra == null || mark == null)
                return;
            result.KDRAAL00StockSlotCount = kdra.StockSlotCount;
            result.KDRAAL00CandidateSlotCount = kdra.CandidateSlotCount;
            result.KDRAAL00LegacySlotCount = kdra.LegacySlotCount;
            result.KDRAAL00CandidateTriangleCount = kdra.ResolvedCandidateTriangleCount;
            result.KDRAAL00LegacyTriangleCount = kdra.LegacyTriangleCount;
            result.KDRAAL00MixedSlotCount = kdra.MixedSlotCount;
            result.KDRAAL00UnknownSlotCount = kdra.UnknownSlotCount;
            result.KDRAAL00MissingSlotCount = kdra.MissingSlotCount;
            result.MARKAA00StockSlotCount = mark.StockSlotCount;
            result.MARKAA00CandidateSlotCount = mark.CandidateSlotCount;
            result.MARKAA00LegacySlotCount = mark.LegacySlotCount;
            result.MARKAA00CandidateTriangleCount = mark.ResolvedCandidateTriangleCount;
            result.MARKAA00LegacyTriangleCount = mark.LegacyTriangleCount;
            result.MARKAA00MixedSlotCount = mark.MixedSlotCount;
            result.MARKAA00UnknownSlotCount = mark.UnknownSlotCount;
            result.MARKAA00MissingSlotCount = mark.MissingSlotCount;
        }

        private static bool IsRepresentative(
            PortableRuntimeV2StageDR6CLiveRmbResult row,
            int stockSlots,
            int candidateSlots,
            int legacySlots,
            long candidateTriangles,
            long legacyTriangles)
        {
            return row != null && row.Passed && row.StockSlotCount == stockSlots &&
                row.CandidateSlotCount == candidateSlots &&
                row.LegacySlotCount == legacySlots &&
                row.ResolvedCandidateTriangleCount == candidateTriangles &&
                row.LegacyTriangleCount == legacyTriangles &&
                row.MixedSlotCount == 0 && row.UnknownSlotCount == 0 &&
                row.DuplicateOwnershipSlotCount == 0 && row.MissingSlotCount == 0;
        }

        private static string BuildIdentity(PortableRuntimeV2StageDR2CH1RmbPlan plan)
        {
            return plan == null ? string.Empty : BuildIdentity(plan.BlockName, plan.LayoutX, plan.LayoutY);
        }

        private static string BuildIdentity(
            string blockName,
            int layoutX,
            int layoutY)
        {
            return PortableRuntimeV2StageDR3CLiveMapping.BuildRmbIdentity(layoutX, layoutY, blockName);
        }

        private static string BuildIdentity(
            int layoutX,
            int layoutY,
            string blockName)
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

        private static bool IsZeroV2Ownership(PortableRuntimeV2StageDR3CLiveShadowSnapshot snapshot)
        {
            return snapshot != null &&
                snapshot.ManagerState == PortableRuntimeV2ExteriorShadowReadiness.Unloaded &&
                snapshot.VisualAuthority == PortableRuntimeV2ExteriorVisualAuthority.Legacy &&
                snapshot.QueuedDemandCount == 0 &&
                snapshot.ActiveLeaseCount == 0 &&
                snapshot.StaleCount == 0 &&
                snapshot.MeshCount == 0 &&
                snapshot.AtlasTextureCount == 0 &&
                snapshot.NativeTextureCount == 0 &&
                snapshot.H1BindingCount == 0 &&
                snapshot.SharedResourceCount == 0 &&
                snapshot.SharedLeaseCount == 0 &&
                snapshot.ZeroReferenceResidentCount == 0 &&
                snapshot.AtlasLogicalBytes == 0 &&
                snapshot.NativeLogicalBytes == 0 &&
                snapshot.TextureLogicalBytes == 0 &&
                snapshot.MeshVertexBytes == 0 &&
                snapshot.MeshIndexBytes == 0 &&
                snapshot.MetadataBytes == 0 &&
                snapshot.StagingBytes == 0 &&
                snapshot.TotalV2AccountedBytes == 0;
        }

        private static bool Fail(string message, out string error)
        {
            error = message;
            return false;
        }

        private static bool Fail(
            PortableRuntimeV2StageDR6CLiveResult result,
            string message,
            out string error)
        {
            result.Passed = false;
            result.Decision = "D";
            result.Failure = message;
            error = message;
            lastResult = result;
            return false;
        }
    }
}
#endif
