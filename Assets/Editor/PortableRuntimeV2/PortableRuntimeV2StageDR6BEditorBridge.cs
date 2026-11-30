#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop;
using DaggerfallWorkshop.PortableRuntimeV2;
using DaggerfallWorkshop.Utility;
using UnityEditor;
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2.Editor
{
    [Serializable]
    public sealed class PortableRuntimeV2StageDR6BResult
    {
        public bool Executed;
        public bool Passed;
        public string Decision;
        public string Failure;
        public bool PlayModeOff;
        public bool EditorIdle;
        public bool ReadersReady;
        public bool AssetInjectionFalse;
        public bool D2GExecuted;
        public bool D2GPassed;
        public bool D3CExecuted;
        public bool D3CPassed;
        public bool D3GExecuted;
        public bool D3GPassed;
        public bool D4AExecuted;
        public bool D4APassed;
        public bool D4BExecuted;
        public bool D4BPassed;
        public bool PartialPayloadsPrepared;
        public bool SlotResolutionPassed;
        public bool PacketSetPrepared;
        public bool CandidatePacketSourceOnly;
        public bool PreparedStatePassed;
        public bool PartialV2StatePassed;
        public bool RollbackStatePassed;
        public bool CleanupStatePassed;
        public bool StockAuthorityPreserved;
        public bool CollisionAuthorityLegacy;
        public bool SemanticAuthorityLegacy;
        public int PartialRmbCount;
        public int StockSlotCount;
        public int CandidateSlotCount;
        public int LegacySlotCount;
        public long CandidateTriangleCount;
        public long LegacyTriangleCount;
        public int CandidatePacketCount;
        public int CandidateBindingCount;
        public int CandidateMaterialIdentityCount;
        public int CandidateMaterialLeaseCount;
        public int FallbackMeshCount;
        public long FallbackMeshBytes;
        public string D4ASelfCheckDigest;
        public bool D4ASelfCheckUnchanged;
        public int D3D11Errors;
        public int D3D11Warnings;
        public int GLES3Errors;
        public int GLES3Warnings;
        public List<PortableRuntimeV2StageDR6BPartialSlotResolution> SlotResolutions =
            new List<PortableRuntimeV2StageDR6BPartialSlotResolution>();

        public string FormatSummary()
        {
            return string.Format(
                CultureInfo.InvariantCulture,
                "D-R6B stopped Partial34: executed={0} passed={1} decision={2} chain={3}/{4}/{5}/{6}/{7}/{8}/{9}/{10} partial={11} slots={12}/{13}/{14} triangles={15}/{16} packets={17} bindings={18} materials={19} leases={20} fallback={21}/{22} selfCheck={23} shaderErrors={24}/{25} warnings={26}/{27} failure={28}",
                Executed,
                Passed,
                Decision ?? string.Empty,
                D2GExecuted && D2GPassed,
                D3CExecuted && D3CPassed,
                D3GExecuted && D3GPassed,
                D4AExecuted && D4APassed,
                D4BExecuted && D4BPassed,
                PartialPayloadsPrepared,
                SlotResolutionPassed,
                CleanupStatePassed,
                PartialRmbCount,
                CandidateSlotCount,
                LegacySlotCount,
                StockSlotCount,
                CandidateTriangleCount,
                LegacyTriangleCount,
                CandidatePacketCount,
                CandidateBindingCount,
                CandidateMaterialIdentityCount,
                CandidateMaterialLeaseCount,
                FallbackMeshCount,
                FallbackMeshBytes,
                D4ASelfCheckDigest ?? string.Empty,
                D3D11Errors,
                GLES3Errors,
                D3D11Warnings,
                GLES3Warnings,
                Failure ?? string.Empty);
        }
    }

    /// <summary>
    /// Stopped-only Architecture-P proof. It reconstructs the already
    /// established prerequisite chain, builds a temporary canonical 34-RMB
    /// stock boundary from the authoritative census, and exercises the
    /// Partial owner transaction without changing a saved scene or gameplay
    /// lifecycle.
    /// </summary>
    [InitializeOnLoad]
    public static class PortableRuntimeV2StageDR6BEditorBridge
    {
        public const string MenuPath =
            "Portable Runtime V2/Stage D-R6B/Run Stopped Partial34 Hybrid Proof";

        private static PortableRuntimeV2StageDR6BResult lastResult;

        static PortableRuntimeV2StageDR6BEditorBridge()
        {
            AssemblyReloadEvents.beforeAssemblyReload += OnBeforeAssemblyReload;
            EditorApplication.quitting += OnQuitting;
        }

        public static PortableRuntimeV2StageDR6BResult LastResult
        {
            get { return lastResult; }
        }

        [MenuItem(MenuPath)]
        public static void RunStoppedPartialProofMenu()
        {
            PortableRuntimeV2StageDR6BResult result = ExecuteStoppedPartialProof();
            if (result.Passed)
                Debug.Log(result.FormatSummary());
            else
                Debug.LogError(result.FormatSummary());
        }

        public static PortableRuntimeV2StageDR6BResult ExecuteStoppedPartialProof()
        {
            PortableRuntimeV2StageDR6BResult result = new PortableRuntimeV2StageDR6BResult
            {
                Executed = true,
                Decision = "D",
                PlayModeOff = !EditorApplication.isPlaying && !EditorApplication.isPlayingOrWillChangePlaymode,
                EditorIdle = !EditorApplication.isCompiling &&
                    !EditorApplication.isUpdating &&
                    !EditorApplication.isPlayingOrWillChangePlaymode,
            };
            if (!result.PlayModeOff)
                return Finish(result, "D-R6B requires Play Mode to remain stopped.", "D");
            if (!result.EditorIdle)
                return Finish(result, "D-R6B requires an idle stopped Editor before allocation.", "D");

            DaggerfallUnity dfUnity = DaggerfallUnity.HasInstance ? DaggerfallUnity.Instance : null;
            result.ReadersReady = dfUnity != null && dfUnity.IsReady && dfUnity.ContentReader != null &&
                dfUnity.ContentReader.IsReady && dfUnity.MeshReader != null && dfUnity.MeshReader.IsReady;
            result.AssetInjectionFalse = dfUnity != null && !DaggerfallUnity.Settings.AssetInjection;
            if (!result.ReadersReady || !result.AssetInjectionFalse)
                return Finish(result, "D-R6B requires the ready stopped Daggerfall ContentReader/MeshReader and AssetInjection=false.", "D");

            try
            {
                PortableRuntimeV2StageDR2GResult d2g =
                    PortableRuntimeV2StageDR2GDemandResidentArchitecture.LastResult;
                if (d2g == null || !d2g.Executed || !d2g.Passed || d2g.Cap512 == null)
                    d2g = PortableRuntimeV2StageDR2GDemandResidentArchitecture.RunCanonicalAudit();
                result.D2GExecuted = d2g != null && d2g.Executed;
                result.D2GPassed = result.D2GExecuted && d2g.Passed;
                Require(result.D2GPassed, "D-R2G did not execute and pass.");

                PortableRuntimeV2StageDR3CSeasonPreparationResult d3c =
                    PortableRuntimeV2StageDR3AEditorAdapter.PrepareLiveAuthoritativeSeasonManifests();
                result.D3CExecuted = d3c != null && d3c.Executed;
                result.D3CPassed = result.D3CExecuted && d3c.Passed;
                Require(result.D3CPassed, "D-R3C did not execute and pass.");

                PortableRuntimeV2StageDR3GResult d3g =
                    PortableRuntimeV2StageDR3GIdentityClosure.RunCanonicalAudit();
                result.D3GExecuted = d3g != null && d3g.Executed;
                result.D3GPassed = result.D3GExecuted && d3g.Passed;
                Require(result.D3GPassed, "D-R3G did not execute and pass.");

                PortableRuntimeV2StageDR4AResult d4a =
                    PortableRuntimeV2StageDR4AEquivalence.ExecuteCanonicalProof();
                result.D4AExecuted = d4a != null && d4a.Executed;
                result.D4APassed = result.D4AExecuted && d4a.Passed;
                if (d4a != null)
                {
                    result.D4ASelfCheckDigest = d4a.StockFingerprint;
                    result.D4ASelfCheckUnchanged = string.Equals(
                        d4a.StockFingerprint,
                        "b5dc0d24047d38f767442ddc2a46f0268d6482ea235c4a7c7e2f625300fc218e",
                        StringComparison.Ordinal);
                    result.D3D11Errors = d4a.D3D11StockErrors + d4a.D3D11CandidateErrors;
                    result.D3D11Warnings = d4a.D3D11StockWarnings + d4a.D3D11CandidateWarnings;
                    result.GLES3Errors = d4a.GLES3StockErrors + d4a.GLES3CandidateErrors;
                    result.GLES3Warnings = d4a.GLES3StockWarnings + d4a.GLES3CandidateWarnings;
                }
                Require(result.D4APassed, "D-R4A did not execute and pass.");
                Require(result.D4ASelfCheckUnchanged, "D-R4A self-check digest changed.");
                Require(result.D3D11Errors == 0 && result.D3D11Warnings == 0 &&
                    result.GLES3Errors == 0 && result.GLES3Warnings == 0,
                    "D-R4A shader diagnostics are not zero errors and zero warnings.");

                PortableRuntimeV2StageDR4BResult d4b =
                    PortableRuntimeV2StageDR4BEditorHarness.ExecuteStoppedCanonicalQualification();
                result.D4BExecuted = d4b != null && d4b.Executed;
                result.D4BPassed = result.D4BExecuted && d4b.Passed;
                Require(result.D4BPassed, "D-R4B stopped canonical qualification did not pass.");

                PortableRuntimeV2GenerationToken generation = new PortableRuntimeV2GenerationToken(
                    new WorldGenerationId(1),
                    new VisibilityRevision(1));
                PortableRuntimeV2ExteriorVisualContentTracker tracker =
                    new PortableRuntimeV2ExteriorVisualContentTracker();
                tracker.ObserveEffectiveSeason(PortableRuntimeV2ExteriorSeason.SummerEffective);
                PortableRuntimeV2ExteriorVisualContentToken token = tracker.Capture(generation);
                PortableRuntimeV2StageDR3AEditorAdapter provider =
                    PortableRuntimeV2StageDR3AEditorAdapter.BuildCanonicalPartialShadow(token, d2g);
                Require(provider != null && provider.LastResult != null && provider.LastResult.Passed,
                    "D-R6B direct-source Partial payload preparation did not pass.");
                result.PartialPayloadsPrepared = true;

                PortableRuntimeV2StageDR1CensusResult census =
                    PortableRuntimeV2StageDR1Census.RunCanonicalDaggerfallCensus();
                PortableRuntimeV2StageDR2CResult d2c =
                    PortableRuntimeV2StageDR2CGlobalCensus.RunCanonicalAudit();
                PortableRuntimeV2StageDR2CH1SeasonPlan seasonPlan = FindSeasonPlan(
                    d2c,
                    PortableRuntimeV2ExteriorSeason.SummerEffective);
                Require(seasonPlan != null, "D-R6B could not resolve the selected Partial season plan.");
                Dictionary<string, PortableRuntimeV2StageDR1RmbAnalysis> analyses =
                    BuildAnalysisIndex(census);
                Dictionary<string, PortableRuntimeV2StageDR2CH1RmbPlan> partialPlans =
                    BuildPartialPlanIndex(seasonPlan);
                ClimateBases partialClimate;
                Require(Enum.TryParse<ClimateBases>(seasonPlan.Climate, out partialClimate),
                    "D-R6B Partial season plan has an unknown climate: " + seasonPlan.Climate);
                IReadOnlyList<PortableRuntimeV2ExteriorH1PreparedPayload> payloads = provider.PreparedPartialPayloads;
                Require(payloads != null && payloads.Count == PortableRuntimeV2ExteriorPartialContract.ExpectedRmbCount,
                    "D-R6B did not produce the complete 34-payload Partial set.");

                List<PortableRuntimeV2ExteriorPartialStockBoundary> boundaries =
                    new List<PortableRuntimeV2ExteriorPartialStockBoundary>(payloads.Count);
                List<PortableRuntimeV2ExteriorPartialCandidatePacket> candidates =
                    new List<PortableRuntimeV2ExteriorPartialCandidatePacket>(payloads.Count);
                List<DaggerfallRMBBlock> blocks = new List<DaggerfallRMBBlock>(payloads.Count);
                List<Fixture> fixtures = new List<Fixture>(payloads.Count);
                PortableRuntimeV2ExteriorOpaqueMaterialCache materialCache =
                    new PortableRuntimeV2ExteriorOpaqueMaterialCache();
                PortableRuntimeV2ExteriorPartialVisibleAuthority authority = null;
                try
                {
                    for (int i = 0; i < payloads.Count; i++)
                    {
                        PortableRuntimeV2ExteriorH1PreparedPayload payload = payloads[i];
                        PortableRuntimeV2StageDR2CH1RmbPlan plan;
                        PortableRuntimeV2StageDR1RmbAnalysis analysis;
                        Require(partialPlans.TryGetValue(payload.RmbIdentity, out plan),
                            "D-R6B Partial payload has no matching H1 plan: " + payload.RmbIdentity);
                        Require(analyses.TryGetValue(payload.RmbIdentity, out analysis),
                            "D-R6B Partial payload has no matching D-R1 analysis: " + payload.RmbIdentity);

                        Fixture fixture = CreateFixture(
                            plan,
                            analysis,
                            dfUnity,
                            token,
                            partialClimate,
                            PortableRuntimeV2ExteriorSeason.SummerEffective);
                        fixtures.Add(fixture);
                        blocks.Add(fixture.Block);
                        PortableRuntimeV2ExteriorPartialStockBoundary boundary;
                        PortableRuntimeV2StageDR6BPartialSlotResolution resolution;
                        string error;
                        if (!PortableRuntimeV2StageDR6BStockResolver.TryResolve(
                            fixture.Block,
                            payload.RmbIdentity,
                            payload.LayoutX,
                            payload.LayoutY,
                            analysis,
                            token,
                            fixture.Climate,
                            ClimateSeason.Summer,
                            fixture.Block.transform.localToWorldMatrix,
                            dfUnity,
                            out boundary,
                            out resolution,
                            out error))
                            throw new InvalidOperationException(error);
                        result.SlotResolutions.Add(resolution);
                        boundaries.Add(boundary);
                        PortableRuntimeV2ExteriorPartialCandidatePacket candidate;
                        if (!PortableRuntimeV2ExteriorPartialCandidatePacketBuilder.TryBuildFromPreparedPayload(
                            payload,
                            fixture.Block.transform,
                            materialCache,
                            out candidate,
                            out error))
                            throw new InvalidOperationException(error);
                        candidates.Add(candidate);
                    }

                    for (int i = 0; i < result.SlotResolutions.Count; i++)
                    {
                        PortableRuntimeV2StageDR6BPartialSlotResolution resolution = result.SlotResolutions[i];
                        result.StockSlotCount += resolution.StockSlotCount;
                        result.CandidateSlotCount += resolution.CandidateSlotCount;
                        result.LegacySlotCount += resolution.LegacySlotCount;
                        result.CandidateTriangleCount += resolution.CandidateTriangleCount;
                        result.LegacyTriangleCount += resolution.LegacyTriangleCount;
                        Require(resolution.Passed, resolution.Failure ?? "D-R6B slot resolution failed.");
                    }
                    Require(result.SlotResolutions.Count == PortableRuntimeV2ExteriorPartialContract.ExpectedRmbCount,
                        "D-R6B did not resolve all 34 Partial stock boundaries.");
                    Require(result.CandidateSlotCount == PortableRuntimeV2ExteriorPartialContract.ExpectedCandidateBucketCount &&
                        result.CandidateTriangleCount == PortableRuntimeV2ExteriorPartialContract.ExpectedCandidateTriangleCount &&
                        result.LegacySlotCount == PortableRuntimeV2ExteriorPartialContract.ExpectedLegacySlotCount &&
                        result.LegacyTriangleCount == 5478L,
                        "D-R6B Partial stock slot totals did not reconcile to the accepted census.");
                    result.SlotResolutionPassed = true;

                    PortableRuntimeV2ExteriorPartialCandidatePacketSet packetSet;
                    string packetError;
                    if (!PortableRuntimeV2ExteriorPartialCandidatePacketSet.TryBuild(
                        candidates,
                        token,
                        out packetSet,
                        out packetError))
                        throw new InvalidOperationException(packetError);
                    result.PacketSetPrepared = true;
                    result.CandidatePacketCount = packetSet.PacketCount;
                    result.CandidateBindingCount = packetSet.CandidateBindingCount;
                    result.CandidateMaterialIdentityCount = packetSet.CandidateMaterialIdentityCount;
                    result.CandidateMaterialLeaseCount = packetSet.MaterialLeaseCount;
                    Require(result.CandidatePacketCount == 34 && result.CandidateBindingCount > 0 &&
                        result.CandidateMaterialIdentityCount > 0 &&
                        result.CandidateMaterialLeaseCount == result.CandidateBindingCount,
                        "D-R6B Partial packet/material census is incomplete.");
                    for (int i = 0; i < packetSet.Packets.Count; i++)
                        Require(!packetSet.Packets[i].ContainsLegacySourceGeometry &&
                            packetSet.Packets[i].CollisionAuthority == "Legacy" &&
                            packetSet.Packets[i].SemanticAuthority == "Legacy",
                            "D-R6B candidate packet admitted legacy or non-Legacy authority.");
                    result.CandidatePacketSourceOnly = true;

                    authority = new PortableRuntimeV2ExteriorPartialVisibleAuthority();
                    if (!authority.TryPrepare(packetSet, boundaries, token, out packetError))
                        throw new InvalidOperationException(packetError);
                    PortableRuntimeV2ExteriorPartialOwnershipSnapshot prepared =
                        authority.CaptureOwnershipSnapshot();
                    result.PreparedStatePassed = authority.State == PortableRuntimeV2ExteriorPartialAuthorityState.Prepared &&
                        authority.VisualAuthority == PortableRuntimeV2ExteriorPartialAuthorityState.Legacy &&
                        prepared.PartialRmbCount == 34 && prepared.FallbackMeshCount == 34 &&
                        prepared.FallbackMeshBytes > 0 && AllStockEnabled(boundaries) &&
                        AllReplacementsDisabled(authority);
                    Require(result.PreparedStatePassed, "D-R6B Prepared state or stock-first readiness proof failed.");
                    result.FallbackMeshCount = prepared.FallbackMeshCount;
                    result.FallbackMeshBytes = prepared.FallbackMeshBytes;

                    if (!authority.TryCommitToPartialV2(token, out packetError))
                        throw new InvalidOperationException(packetError);
                    PortableRuntimeV2ExteriorPartialOwnershipSnapshot visible =
                        authority.CaptureOwnershipSnapshot();
                    result.PartialV2StatePassed = authority.State == PortableRuntimeV2ExteriorPartialAuthorityState.PartialV2 &&
                        authority.VisualAuthority == PortableRuntimeV2ExteriorPartialAuthorityState.PartialV2 &&
                        visible.PartialRmbCount == 34 && AllReplacementRenderersEnabled(authority) &&
                        AllStockDisabled(boundaries);
                    Require(result.PartialV2StatePassed, "D-R6B PartialV2 commit did not prove replacement-on/stock-off.");
                    Require(AllOriginalMeshesAndCollidersPreserved(fixtures),
                        "D-R6B PartialV2 commit changed an original stock mesh or collider reference.");

                    if (!authority.TryRestoreLegacy(out packetError))
                        throw new InvalidOperationException(packetError);
                    result.RollbackStatePassed = authority.State == PortableRuntimeV2ExteriorPartialAuthorityState.Prepared &&
                        authority.VisualAuthority == PortableRuntimeV2ExteriorPartialAuthorityState.Legacy &&
                        AllStockEnabled(boundaries) && AllReplacementsDisabled(authority) &&
                        AllOriginalMeshesAndCollidersPreserved(fixtures);
                    Require(result.RollbackStatePassed, "D-R6B stock-first Legacy restore proof failed.");

                    if (!authority.TryClear(out packetError))
                        throw new InvalidOperationException(packetError);
                    PortableRuntimeV2ExteriorPartialOwnershipSnapshot cleared =
                        authority.CaptureOwnershipSnapshot();
                    result.CleanupStatePassed = authority.State == PortableRuntimeV2ExteriorPartialAuthorityState.Legacy &&
                        cleared.IsZero && AllStockEnabled(boundaries) &&
                        AllOriginalMeshesAndCollidersPreserved(fixtures);
                    Require(result.CleanupStatePassed, "D-R6B clear did not return to zero ownership with stock authority.");
                    authority.Dispose();
                    authority = null;
                    packetSet = null;
                    result.StockAuthorityPreserved = AllStockEnabled(boundaries) &&
                        AllOriginalMeshesAndCollidersPreserved(fixtures);
                    result.CollisionAuthorityLegacy = true;
                    result.SemanticAuthorityLegacy = true;
                    Require(result.StockAuthorityPreserved, "D-R6B stock visual/collision boundary was not preserved.");
                }
                finally
                {
                    if (authority != null)
                        authority.Dispose();
                    materialCache.Dispose();
                    for (int i = fixtures.Count - 1; i >= 0; i--)
                        fixtures[i].Dispose();
                    provider.Dispose();
                }

                result.PartialRmbCount = payloads.Count;
                result.Passed = true;
                result.Decision = "A";
                lastResult = result;
                return result;
            }
            catch (Exception exception)
            {
                return Finish(result, exception.GetType().Name + ": " + exception.Message, "B");
            }
        }

        private sealed class Fixture : IDisposable
        {
            public GameObject Root;
            public DaggerfallRMBBlock Block;
            public Mesh OriginalMesh;
            public MeshCollider Collider;
            public MeshRenderer Renderer;
            public DaggerfallMesh Metadata;
            public ClimateBases Climate;

            public void Dispose()
            {
                if (Root != null)
                    UnityEngine.Object.DestroyImmediate(Root);
                if (OriginalMesh != null)
                    UnityEngine.Object.DestroyImmediate(OriginalMesh);
                Root = null;
                OriginalMesh = null;
            }
        }

        private static Fixture CreateFixture(
            PortableRuntimeV2StageDR2CH1RmbPlan plan,
            PortableRuntimeV2StageDR1RmbAnalysis analysis,
            DaggerfallUnity dfUnity,
            PortableRuntimeV2ExteriorVisualContentToken token,
            ClimateBases climate,
            PortableRuntimeV2ExteriorSeason season)
        {
            GameObject root = new GameObject("PortableRuntimeV2.R6B.Fixture." + plan.BlockName);
            root.hideFlags = HideFlags.DontSave;
            GameObject blockObject = new GameObject("Block " + plan.BlockName + ".RMB");
            blockObject.hideFlags = HideFlags.DontSave;
            blockObject.transform.SetParent(root.transform, false);
            Matrix4x4 expected = PortableRuntimeV2StageDR3CLiveMapping.BuildCanonicalRmbLocalToLocation(
                plan.LayoutX,
                plan.LayoutY);
            blockObject.transform.position = expected.GetColumn(3);
            DaggerfallRMBBlock block = blockObject.AddComponent<DaggerfallRMBBlock>();
            GameObject models = new GameObject("Models");
            models.hideFlags = HideFlags.DontSave;
            models.transform.SetParent(block.transform, false);
            GameObject combinedObject = new GameObject("CombinedModels");
            combinedObject.hideFlags = HideFlags.DontSave;
            combinedObject.transform.SetParent(models.transform, false);
            DaggerfallMesh metadata = combinedObject.AddComponent<DaggerfallMesh>();
            MeshFilter filter = combinedObject.GetComponent<MeshFilter>();
            MeshRenderer renderer = combinedObject.GetComponent<MeshRenderer>();
            MeshCollider collider = combinedObject.AddComponent<MeshCollider>();

            List<PortableRuntimeV2StageDR1CombinedMaterialBucket> orderedBuckets =
                new List<PortableRuntimeV2StageDR1CombinedMaterialBucket>(analysis.CombinedMaterialBuckets);
            orderedBuckets.Sort(delegate (
                PortableRuntimeV2StageDR1CombinedMaterialBucket left,
                PortableRuntimeV2StageDR1CombinedMaterialBucket right)
            {
                return left.StockMaterialKey.CompareTo(right.StockMaterialKey);
            });
            Mesh mesh = new Mesh
            {
                name = "PortableRuntimeV2.R6B.StockFixture." + plan.BlockName,
                hideFlags = HideFlags.HideAndDontSave,
                indexFormat = UnityEngine.Rendering.IndexFormat.UInt16,
                subMeshCount = orderedBuckets.Count,
            };
            mesh.vertices = new[]
            {
                new Vector3(0f, 0f, 0f),
                new Vector3(1f, 0f, 0f),
                new Vector3(0f, 1f, 0f),
            };
            mesh.normals = new[] { Vector3.forward, Vector3.forward, Vector3.forward };
            mesh.uv = new[] { Vector2.zero, Vector2.right, Vector2.up };
            int[] defaults = new int[orderedBuckets.Count];
            Material[] materials = new Material[orderedBuckets.Count];
            for (int i = 0; i < orderedBuckets.Count; i++)
            {
                PortableRuntimeV2StageDR1CombinedMaterialBucket bucket = orderedBuckets[i];
                defaults[i] = bucket.StockMaterialKey;
                int archive;
                int record;
                int frame;
                MaterialReader.ReverseTextureKey(bucket.StockMaterialKey, out archive, out record, out frame);
                int effectiveArchive = ClimateSwaps.ApplyClimate(
                    archive,
                    record,
                    climate,
                    season == PortableRuntimeV2ExteriorSeason.Winter ? ClimateSeason.Winter : ClimateSeason.Summer);
                CachedMaterial cached;
                if (!dfUnity.MaterialReader.GetCachedMaterial(effectiveArchive, record, frame, out cached) ||
                    cached.material == null)
                    throw new InvalidOperationException("D-R6B fixture could not resolve stock material " + bucket.StockMaterialKey + ".");
                materials[i] = cached.material;
                mesh.SetIndices(CreateTriangleIndices(bucket.TotalTriangles), MeshTopology.Triangles, i, false);
            }
            mesh.RecalculateBounds();
            filter.sharedMesh = mesh;
            renderer.sharedMaterials = materials;
            metadata.SetDefaultTextures(defaults);
            collider.sharedMesh = mesh;
            renderer.enabled = true;
            return new Fixture
            {
                Root = root,
                Block = block,
                OriginalMesh = mesh,
                Collider = collider,
                Renderer = renderer,
                Metadata = metadata,
                Climate = climate,
            };
        }

        private static int[] CreateTriangleIndices(int triangleCount)
        {
            if (triangleCount <= 0)
                throw new InvalidOperationException("D-R6B fixture received an empty stock bucket.");
            int[] indices = new int[checked(triangleCount * 3)];
            for (int i = 0; i < indices.Length; i += 3)
            {
                indices[i] = 0;
                indices[i + 1] = 1;
                indices[i + 2] = 2;
            }
            return indices;
        }

        private static bool AllStockEnabled(
            IList<PortableRuntimeV2ExteriorPartialStockBoundary> boundaries)
        {
            for (int i = 0; i < boundaries.Count; i++)
                if (boundaries[i] == null || boundaries[i].StockRenderer == null || !boundaries[i].StockRenderer.enabled)
                    return false;
            return true;
        }

        private static bool AllStockDisabled(
            IList<PortableRuntimeV2ExteriorPartialStockBoundary> boundaries)
        {
            for (int i = 0; i < boundaries.Count; i++)
                if (boundaries[i] == null || boundaries[i].StockRenderer == null || boundaries[i].StockRenderer.enabled)
                    return false;
            return true;
        }

        private static bool AllReplacementsDisabled(
            PortableRuntimeV2ExteriorPartialVisibleAuthority authority)
        {
            for (int i = 0; i < authority.Submissions.Count; i++)
                if (authority.Submissions[i].CandidateRenderer.enabled || authority.Submissions[i].FallbackRenderer.enabled)
                    return false;
            return true;
        }

        private static bool AllReplacementRenderersEnabled(
            PortableRuntimeV2ExteriorPartialVisibleAuthority authority)
        {
            for (int i = 0; i < authority.Submissions.Count; i++)
                if (!authority.Submissions[i].CandidateRenderer.enabled || !authority.Submissions[i].FallbackRenderer.enabled)
                    return false;
            return true;
        }

        private static bool AllOriginalMeshesAndCollidersPreserved(IList<Fixture> fixtures)
        {
            for (int i = 0; i < fixtures.Count; i++)
            {
                Fixture fixture = fixtures[i];
                if (fixture == null || fixture.Renderer == null || fixture.Metadata == null || fixture.Collider == null ||
                    fixture.Renderer.GetComponent<MeshFilter>() == null ||
                    fixture.Renderer.GetComponent<MeshFilter>().sharedMesh != fixture.OriginalMesh ||
                    fixture.Collider.sharedMesh != fixture.OriginalMesh)
                    return false;
            }
            return true;
        }

        private static Dictionary<string, PortableRuntimeV2StageDR1RmbAnalysis> BuildAnalysisIndex(
            PortableRuntimeV2StageDR1CensusResult census)
        {
            Dictionary<string, PortableRuntimeV2StageDR1RmbAnalysis> result =
                new Dictionary<string, PortableRuntimeV2StageDR1RmbAnalysis>(StringComparer.Ordinal);
            for (int i = 0; i < census.Rmbs.Count; i++)
            {
                PortableRuntimeV2StageDR1RmbAnalysis rmb = census.Rmbs[i];
                string identity = string.Format(
                    CultureInfo.InvariantCulture,
                    "Daggerfall/Daggerfall/block({0},{1})/{2}",
                    rmb.LayoutX,
                    rmb.LayoutY,
                    rmb.BlockName);
                if (!result.TryAdd(identity, rmb))
                    throw new InvalidOperationException("D-R6B census contains a duplicate RMB identity.");
            }
            return result;
        }

        private static Dictionary<string, PortableRuntimeV2StageDR2CH1RmbPlan> BuildPartialPlanIndex(
            PortableRuntimeV2StageDR2CH1SeasonPlan seasonPlan)
        {
            Dictionary<string, PortableRuntimeV2StageDR2CH1RmbPlan> result =
                new Dictionary<string, PortableRuntimeV2StageDR2CH1RmbPlan>(StringComparer.Ordinal);
            for (int i = 0; i < seasonPlan.Rmbs.Count; i++)
            {
                PortableRuntimeV2StageDR2CH1RmbPlan plan = seasonPlan.Rmbs[i];
                if (plan.Coverage == PortableRuntimeV2StageDR1RendererCoverage.PartiallyCoverable &&
                    !result.TryAdd(PortableRuntimeV2StageDR3AEditorAdapter.BuildRmbIdentity(plan), plan))
                    throw new InvalidOperationException("D-R6B season plan contains a duplicate Partial identity.");
            }
            return result;
        }

        private static PortableRuntimeV2StageDR2CH1SeasonPlan FindSeasonPlan(
            PortableRuntimeV2StageDR2CResult result,
            PortableRuntimeV2ExteriorSeason season)
        {
            if (result == null || result.H1Seasons == null)
                return null;
            string name = season == PortableRuntimeV2ExteriorSeason.Winter ? "Winter" : "Summer";
            for (int i = 0; i < result.H1Seasons.Count; i++)
                if (string.Equals(result.H1Seasons[i].Season, name, StringComparison.Ordinal))
                    return result.H1Seasons[i];
            return null;
        }

        private static void Require(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException(message);
        }

        private static PortableRuntimeV2StageDR6BResult Finish(
            PortableRuntimeV2StageDR6BResult result,
            string failure,
            string decision)
        {
            result.Executed = true;
            result.Passed = false;
            result.Decision = decision;
            result.Failure = failure;
            lastResult = result;
            return result;
        }

        private static void OnBeforeAssemblyReload()
        {
            lastResult = null;
        }

        private static void OnQuitting()
        {
            lastResult = null;
        }
    }
}
#endif
