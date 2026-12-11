using System;
using System.Collections.Generic;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using UnityEngine;
using UnityEngine.Rendering;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Utility;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    public sealed class PortableRuntimeV2PageBuildOptions
    {
        public int PageIndex = 0;
        public int InitialVertexTarget = PortableRuntimeV2StageBLimits.InitialVertexTarget;
        public int InitialIndexTarget = PortableRuntimeV2StageBLimits.InitialIndexTarget;
        public int HardVertexCeiling = PortableRuntimeV2StageBLimits.HardVertexCeiling;
        public int HardIndexCeiling = PortableRuntimeV2StageBLimits.HardIndexCeiling;
        public bool CreateUnityMesh = true;
    }

    /// <summary>
    /// Synchronous, development-only Stage B builder. It consumes direct
    /// ModelData and the shared RMB placement helper. It never consumes a
    /// legacy mesh or creates a stock renderer/collider.
    /// </summary>
    public static class PortableRuntimeV2PageBuilder
    {
        private sealed class CandidateWork
        {
            public PortableRuntimeV2SourceRecordManifest Manifest;
            public ModelData ModelData;
            public Matrix4x4 ModelMatrix;
        }

        private struct VertexKey : IEquatable<VertexKey>
        {
            public PortableRuntimeV2RecordId RecordId;
            public int SourceVertexIndex;
            public Vector3 Position;
            public Vector3 Normal;
            public Vector2 UV;
            public PortableRuntimeV2MaterialIdentity Material;
            public int MirrorParity;

            public bool Equals(VertexKey other)
            {
                return RecordId == other.RecordId &&
                    SourceVertexIndex == other.SourceVertexIndex &&
                    Position == other.Position &&
                    Normal == other.Normal &&
                    UV == other.UV &&
                    Material == other.Material &&
                    MirrorParity == other.MirrorParity;
            }

            public override bool Equals(object obj)
            {
                return obj is VertexKey && Equals((VertexKey)obj);
            }

            public override int GetHashCode()
            {
                unchecked
                {
                    int hash = RecordId.GetHashCode();
                    hash = (hash * 397) ^ SourceVertexIndex;
                    hash = (hash * 397) ^ Position.GetHashCode();
                    hash = (hash * 397) ^ Normal.GetHashCode();
                    hash = (hash * 397) ^ UV.GetHashCode();
                    hash = (hash * 397) ^ Material.GetHashCode();
                    hash = (hash * 397) ^ MirrorParity;
                    return hash;
                }
            }
        }

        public static PortableRuntimeV2PageBuildResult Build(
            PortableRuntimeV2RmbSourceTarget target,
            PortableRuntimeV2GenerationToken generationToken,
            PortableRuntimeV2PageBuildOptions options = null)
        {
            options = options ?? new PortableRuntimeV2PageBuildOptions();
            PortableRuntimeV2PageBuildResult result = new PortableRuntimeV2PageBuildResult
            {
                Succeeded = false,
                RejectionReason = PortableRuntimeV2RejectionReason.Unknown,
            };

            if (target == null || !target.IsValid)
                return Reject(result, generationToken, PortableRuntimeV2RejectionReason.InvalidRecord, "Invalid RMB source target.", false);
            if (!generationToken.IsValid || !PortableRuntimeV2Generation.IsCurrent(generationToken, true))
                return Reject(result, generationToken, PortableRuntimeV2RejectionReason.StaleGeneration, "Stage C build token is not the current Stage A generation/revision.", false);
            if (!ValidateOptions(options, out string optionsError))
                return Reject(result, generationToken, PortableRuntimeV2RejectionReason.BudgetExceeded, optionsError, false);

            PortableRuntimeV2DiagnosticsStore diagnostics = BeginDiagnostics(generationToken);
            Mesh unityMesh = null;
            PortableRuntimeV2ResourceLease pageLease = default(PortableRuntimeV2ResourceLease);
            PortableRuntimeV2ResourceLease meshLease = default(PortableRuntimeV2ResourceLease);
            int vertexBytes = 0;
            int normalBytes = 0;
            int uvBytes = 0;
            int indexBytes = 0;
            int meshBytes = 0;
            int metadataBytes = 0;
            bool vertexResourceAccounted = false;
            bool indexResourceAccounted = false;
            bool metadataResourceAccounted = false;
            bool meshResourceAccounted = false;
            bool commitPendingState = false;
            try
            {
                DaggerfallUnity dfUnity = DaggerfallUnity.Instance;
                if (dfUnity == null || !dfUnity.IsReady || dfUnity.MeshReader == null)
                    return Reject(result, generationToken, PortableRuntimeV2RejectionReason.InvalidRecord, "DaggerfallUnity/MeshReader is not ready.", true, diagnostics);

                List<CandidateWork> candidates = new List<CandidateWork>();
                List<PortableRuntimeV2SourceRecordManifest> records = new List<PortableRuntimeV2SourceRecordManifest>();
                DFBlock.RmbSubRecord[] subRecords = target.BlockData.RmbBlock.SubRecords;
                if (subRecords == null)
                    return Reject(result, generationToken, PortableRuntimeV2RejectionReason.InvalidRecord, "RMB block has no subrecord array.", true, diagnostics);

                for (int recordIndex = 0; recordIndex < subRecords.Length; recordIndex++)
                {
                    DFBlock.RmbBlock3dObjectRecord[] objects = subRecords[recordIndex].Exterior.Block3dObjectRecords;
                    if (objects == null)
                        continue;

                    for (int placementIndex = 0; placementIndex < objects.Length; placementIndex++)
                    {
                        DFBlock.RmbBlock3dObjectRecord obj = objects[placementIndex];
                        PortableRuntimeV2SourceRecordManifest manifest = new PortableRuntimeV2SourceRecordManifest
                        {
                            RecordId = PortableRuntimeV2SourceStore.CreateRecordId(
                                target,
                                recordIndex,
                                unchecked((int)obj.ModelIdNum),
                                placementIndex,
                                unchecked((int)obj.ModelIdNum)),
                            SourceModelId = obj.ModelIdNum,
                            SourcePlacementIndex = placementIndex,
                            AuthoritativeTransform = RMBLayout.GetExteriorModelMatrix(subRecords[recordIndex], obj),
                            Classification = PortableRuntimeV2RecordClassification.Unclassified,
                            ClassificationReason = string.Empty,
                            Winding = PortableRuntimeV2WindingResult.NotEvaluated,
                            SourceLocalBounds = PortableRuntimeV2Bounds.Invalid,
                            SourceWorldBounds = PortableRuntimeV2Bounds.Invalid,
                            OutputLocalBounds = PortableRuntimeV2Bounds.Invalid,
                            OutputWorldBounds = PortableRuntimeV2Bounds.Invalid,
                            SourceMaterials = new PortableRuntimeV2MaterialIdentity[0],
                        };

                        ModelData modelData;
                        if (!dfUnity.MeshReader.GetModelData(obj.ModelIdNum, out modelData))
                        {
                            manifest.Classification = PortableRuntimeV2RecordClassification.Rejected;
                            manifest.ClassificationReason = "MeshReader.GetModelData returned no canonical model data.";
                            records.Add(manifest);
                            continue;
                        }

                        string sourceError;
                        if (!ValidateSourceModel(obj, modelData, manifest.AuthoritativeTransform, target.BlockToWorldMatrix, out sourceError))
                        {
                            manifest.Classification = PortableRuntimeV2RecordClassification.Rejected;
                            manifest.ClassificationReason = sourceError;
                            records.Add(manifest);
                            continue;
                        }

                        PopulateSourceManifest(manifest, modelData, target.BlockToWorldMatrix);
                        records.Add(manifest);

                        string fallbackReason;
                        if (TryGetFallbackReason(dfUnity, obj, modelData, manifest, out fallbackReason))
                        {
                            manifest.Classification = PortableRuntimeV2RecordClassification.LegacyFallback;
                            manifest.ClassificationReason = fallbackReason;
                            continue;
                        }

                        manifest.Classification = PortableRuntimeV2RecordClassification.PageCandidate;
                        manifest.ClassificationReason = "Ordinary opaque static exterior model record.";
                        candidates.Add(new CandidateWork
                        {
                            Manifest = manifest,
                            ModelData = modelData,
                            ModelMatrix = manifest.AuthoritativeTransform,
                        });
                    }
                }

                for (int i = 0; i < records.Count; i++)
                {
                    if (records[i].Classification == PortableRuntimeV2RecordClassification.Unclassified)
                        return Reject(result, generationToken, PortableRuntimeV2RejectionReason.InvalidRecord, "Source census contains an unclassified record.", true, diagnostics);
                    if (records[i].Classification == PortableRuntimeV2RecordClassification.Rejected)
                        return Reject(result, generationToken, PortableRuntimeV2RejectionReason.InvalidRecord, "At least one audited source record was rejected: " + records[i].ClassificationReason, true, diagnostics);
                }

                if (diagnostics != null)
                {
                    for (int i = 0; i < records.Count; i++)
                    {
                        if (records[i].Classification == PortableRuntimeV2RecordClassification.LegacyFallback)
                            diagnostics.RecordFallback(generationToken.WorldGenerationId, PortableRuntimeV2FallbackReason.UnsupportedRecord);
                    }
                }

                if (candidates.Count == 0)
                    return Reject(result, generationToken, PortableRuntimeV2RejectionReason.CoverageIncomplete, "The selected RMB block has no ordinary opaque PageCandidate records.", true, diagnostics);

                List<CandidateWork> selected = new List<CandidateWork>(candidates);
                PortableRuntimeV2IndexedGeometry geometry;
                List<PortableRuntimeV2TriangleCoverage> coverage;
                string splitRule;
                if (!SelectBoundedSubpage(
                    target,
                    options,
                    selected,
                    out geometry,
                    out coverage,
                    out splitRule,
                    out string selectionError))
                {
                    return Reject(result, generationToken, PortableRuntimeV2RejectionReason.BudgetExceeded, selectionError, true, diagnostics);
                }

                HashSet<CandidateWork> selectedSet = new HashSet<CandidateWork>(selected);
                for (int i = 0; i < candidates.Count; i++)
                {
                    CandidateWork candidate = candidates[i];
                    if (!selectedSet.Contains(candidate))
                    {
                        candidate.Manifest.Classification = PortableRuntimeV2RecordClassification.LegacyFallback;
                        candidate.Manifest.ClassificationReason = "Outside deterministic Stage B proof subpage; stock legacy path remains authoritative.";
                        candidate.Manifest.OutputIndexStart = 0;
                        candidate.Manifest.OutputIndexCount = 0;
                        candidate.Manifest.OutputTriangleCount = 0;
                        candidate.Manifest.OutputUniqueVertexCount = 0;
                        candidate.Manifest.OutputLocalBounds = PortableRuntimeV2Bounds.Invalid;
                        candidate.Manifest.OutputWorldBounds = PortableRuntimeV2Bounds.Invalid;
                    }
                }

                if (diagnostics != null)
                {
                    for (int i = 0; i < candidates.Count; i++)
                    {
                        if (!selectedSet.Contains(candidates[i]))
                            diagnostics.RecordFallback(generationToken.WorldGenerationId, PortableRuntimeV2FallbackReason.UnsupportedRecord);
                    }
                }

                PortableRuntimeV2Bounds pageLocalBounds = PortableRuntimeV2Bounds.FromPoints(geometry.Vertices);
                List<Vector3> worldPoints = new List<Vector3>(geometry.Vertices.Length);
                for (int i = 0; i < geometry.Vertices.Length; i++)
                    worldPoints.Add(target.BlockToWorldMatrix.MultiplyPoint3x4(geometry.Vertices[i]));
                PortableRuntimeV2Bounds pageWorldBounds = PortableRuntimeV2Bounds.FromPoints(worldPoints);

                PortableRuntimeV2PageManifest pageManifest = CreatePageManifest(
                    target,
                    generationToken,
                    options,
                    splitRule,
                    records,
                    geometry,
                    coverage,
                    pageLocalBounds,
                    pageWorldBounds);
                result.Manifest = pageManifest;

                PortableRuntimeV2PageValidationInput validationInput = new PortableRuntimeV2PageValidationInput
                {
                    Manifest = pageManifest,
                    Geometry = geometry,
                    PageLocalBounds = pageLocalBounds,
                    PageWorldBounds = pageWorldBounds,
                    Records = pageManifest.Records,
                    TriangleCoverage = pageManifest.TriangleCoverage,
                    InitialVertexTarget = options.InitialVertexTarget,
                    InitialIndexTarget = options.InitialIndexTarget,
                    HardVertexCeiling = options.HardVertexCeiling,
                    HardIndexCeiling = options.HardIndexCeiling,
                    RequireUInt16Indices = pageManifest.UsesUInt16Indices,
                    ExpectedCanonicalPageHash = pageManifest.CanonicalPageHash,
                    ExpectedGenerationToken = generationToken,
                };
                if (!PortableRuntimeV2PageValidator.Validate(validationInput, out string validationError))
                    return Reject(result, generationToken, MapRejectionReason(validationError), validationError, true, diagnostics);
                if (!PortableRuntimeV2Generation.IsCurrent(generationToken, true))
                    return Reject(result, generationToken, PortableRuntimeV2RejectionReason.StaleGeneration, "Stage A generation/revision changed before page commit.", true, diagnostics);

                if (options.CreateUnityMesh)
                {
                    unityMesh = CreateValidatedUnityMesh(pageManifest, geometry);
                }

                vertexBytes = checked(geometry.Vertices.Length * 12);
                normalBytes = checked(geometry.Normals.Length * 12);
                uvBytes = checked(geometry.UVs.Length * 8);
                indexBytes = checked(geometry.Indices.Length * 2);
                meshBytes = options.CreateUnityMesh ? checked(vertexBytes + normalBytes + uvBytes + indexBytes) : 0;
                metadataBytes = checked(pageManifest.Records.Length * 256 + pageManifest.TriangleCoverage.Length * 48);
                pageManifest.OwnershipBytes = checked(metadataBytes + meshBytes);

                try
                {
                    PortableRuntimeV2ResourceOwner owner = PortableRuntimeV2ResourceOwner.ForGeneration(generationToken.WorldGenerationId);
                    string pageIdentity = pageManifest.TargetIdentity + "/" + pageManifest.CanonicalPageHash.ToString("X16");
                    PortableRuntimeV2ResourceKey pageKey = PortableRuntimeV2ResourceKey.FromStableString(
                        "StageC/Page/" + pageIdentity + "/" + pageManifest.PageIndex.ToString());
                    pageLease = PortableRuntimeV2Ownership.Acquire(
                        pageKey,
                        PortableRuntimeV2ResourceCategory.Page,
                        owner,
                        pageManifest.OwnershipBytes);

                    if (options.CreateUnityMesh)
                    {
                        PortableRuntimeV2ResourceKey meshKey = PortableRuntimeV2ResourceKey.FromStableString(
                            "StageC/Mesh/" + pageIdentity + "/" + pageManifest.PageIndex.ToString());
                        meshLease = PortableRuntimeV2Ownership.Acquire(
                            meshKey,
                            PortableRuntimeV2ResourceCategory.Mesh,
                            owner,
                            meshBytes);
                    }
                }
                catch
                {
                    if (meshLease.IsValid) PortableRuntimeV2Ownership.Release(meshLease);
                    if (pageLease.IsValid) PortableRuntimeV2Ownership.Release(pageLease);
                    DestroyMesh(unityMesh);
                    unityMesh = null;
                    throw;
                }

                if (diagnostics != null)
                {
                    AdjustResource(diagnostics, generationToken, PortableRuntimeV2DiagnosticResourceCategory.Vertex, 1, vertexBytes);
                    vertexResourceAccounted = true;
                    AdjustResource(diagnostics, generationToken, PortableRuntimeV2DiagnosticResourceCategory.Index, 1, indexBytes);
                    indexResourceAccounted = true;
                    AdjustResource(diagnostics, generationToken, PortableRuntimeV2DiagnosticResourceCategory.Metadata, 1, metadataBytes);
                    metadataResourceAccounted = true;
                    if (options.CreateUnityMesh)
                    {
                        AdjustResource(diagnostics, generationToken, PortableRuntimeV2DiagnosticResourceCategory.Mesh, 1, meshBytes);
                        meshResourceAccounted = true;
                    }
                }
                PortableRuntimeV2DiagnosticsStore commitDiagnostics = diagnostics;
                if (commitDiagnostics != null)
                {
                    commitDiagnostics.AdjustPageState(generationToken.WorldGenerationId, PortableRuntimeV2PageState.Building, -1);
                    commitDiagnostics.AdjustPageState(generationToken.WorldGenerationId, PortableRuntimeV2PageState.CommitPending, 1);
                    commitPendingState = true;
                    commitDiagnostics.RecordPageBuilt(generationToken.WorldGenerationId);
                }

                result.Page = new PortableRuntimeV2Page(
                    pageManifest,
                    geometry,
                    unityMesh,
                    pageLease,
                    meshLease,
                    vertexBytes,
                    indexBytes,
                    metadataBytes,
                    meshBytes,
                    diagnostics);
                result.Succeeded = true;
                result.FailureReason = string.Empty;
                return result;
            }
            catch (Exception exception)
            {
                if (result.Page == null)
                {
                    if (meshLease.IsValid) PortableRuntimeV2Ownership.Release(meshLease);
                    if (pageLease.IsValid) PortableRuntimeV2Ownership.Release(pageLease);
                    DestroyMesh(unityMesh);
                    if (vertexResourceAccounted)
                        AdjustResource(diagnostics, generationToken, PortableRuntimeV2DiagnosticResourceCategory.Vertex, -1, -vertexBytes);
                    if (indexResourceAccounted)
                        AdjustResource(diagnostics, generationToken, PortableRuntimeV2DiagnosticResourceCategory.Index, -1, -indexBytes);
                    if (metadataResourceAccounted)
                        AdjustResource(diagnostics, generationToken, PortableRuntimeV2DiagnosticResourceCategory.Metadata, -1, -metadataBytes);
                    if (meshResourceAccounted)
                        AdjustResource(diagnostics, generationToken, PortableRuntimeV2DiagnosticResourceCategory.Mesh, -1, -meshBytes);
                }
                return Reject(
                    result,
                    generationToken,
                    PortableRuntimeV2RejectionReason.InvalidRecord,
                    "Stage C page build threw before atomic commit: " + exception.Message,
                    true,
                    diagnostics,
                    commitPendingState ? PortableRuntimeV2PageState.CommitPending : PortableRuntimeV2PageState.Building);
            }
        }

        private static PortableRuntimeV2DiagnosticsStore BeginDiagnostics(PortableRuntimeV2GenerationToken token)
        {
            if (!PortableRuntimeV2Config.InstrumentationEnabled)
                return null;
            PortableRuntimeV2DiagnosticsStore diagnostics = PortableRuntimeV2Diagnostics.StoreForDevelopment;
            diagnostics.AdjustPageState(token.WorldGenerationId, PortableRuntimeV2PageState.Requested, 1);
            diagnostics.AdjustPageState(token.WorldGenerationId, PortableRuntimeV2PageState.Requested, -1);
            diagnostics.AdjustPageState(token.WorldGenerationId, PortableRuntimeV2PageState.Building, 1);
            return diagnostics;
        }

        private static PortableRuntimeV2PageBuildResult Reject(
            PortableRuntimeV2PageBuildResult result,
            PortableRuntimeV2GenerationToken token,
            PortableRuntimeV2RejectionReason reason,
            string message,
            bool diagnosticsStarted,
            PortableRuntimeV2DiagnosticsStore diagnostics = null,
            PortableRuntimeV2PageState activeState = PortableRuntimeV2PageState.Building)
        {
            result.Succeeded = false;
            result.FailureReason = message;
            result.RejectionReason = reason;
            if (diagnosticsStarted && diagnostics != null && token.IsValid)
            {
                try
                {
                    diagnostics.AdjustPageState(token.WorldGenerationId, activeState, -1);
                    diagnostics.RecordPageRejected(token.WorldGenerationId, reason);
                    if (reason == PortableRuntimeV2RejectionReason.StaleGeneration)
                        diagnostics.RecordFallback(token.WorldGenerationId, PortableRuntimeV2FallbackReason.StaleGeneration);
                }
                catch
                {
                    PortableRuntimeV2Diagnostics.RecordObserverError();
                }
            }
            return result;
        }

        private static bool ValidateOptions(PortableRuntimeV2PageBuildOptions options, out string error)
        {
            error = null;
            if (options.PageIndex < 0 || options.InitialVertexTarget <= 0 ||
                options.InitialIndexTarget <= 0 || options.HardVertexCeiling <= 0 ||
                options.HardIndexCeiling <= 0 || options.InitialVertexTarget > options.HardVertexCeiling ||
                options.InitialIndexTarget > options.HardIndexCeiling)
            {
                error = "Stage B page limits are invalid.";
                return false;
            }
            return true;
        }

        internal static bool ValidateSourceModel(
            DFBlock.RmbBlock3dObjectRecord obj,
            ModelData modelData,
            Matrix4x4 modelMatrix,
            Matrix4x4 blockToWorld,
            out string error)
        {
            error = null;
            if (modelData.DFMesh.ObjectId != unchecked((int)obj.ModelIdNum))
                return Fail("Canonical model identity does not match the RMB source model ID.", out error);
            if (modelData.Vertices == null || modelData.Normals == null || modelData.UVs == null || modelData.Indices == null || modelData.SubMeshes == null)
                return Fail("Canonical ModelData arrays are incomplete.", out error);
            if (modelData.Vertices.Length != modelData.Normals.Length || modelData.Vertices.Length != modelData.UVs.Length)
                return Fail("Canonical ModelData vertex attributes are not aligned.", out error);
            if (!IsFiniteMatrix(modelMatrix) || !IsFiniteMatrix(blockToWorld))
                return Fail("Authoritative placement matrix is non-finite.", out error);

            int expectedIndexCount = 0;
            for (int submeshIndex = 0; submeshIndex < modelData.SubMeshes.Length; submeshIndex++)
            {
                ModelData.SubMeshData submesh = modelData.SubMeshes[submeshIndex];
                if (submesh.StartIndex < 0 || submesh.PrimitiveCount < 0 ||
                    submesh.StartIndex > modelData.Indices.Length ||
                    submesh.PrimitiveCount > (modelData.Indices.Length - submesh.StartIndex) / 3)
                    return Fail("Canonical ModelData contains an invalid submesh range.", out error);
                expectedIndexCount = checked(expectedIndexCount + submesh.PrimitiveCount * 3);
            }
            if (expectedIndexCount != modelData.Indices.Length)
                return Fail("Canonical ModelData submesh ranges do not cover its index buffer exactly.", out error);

            for (int i = 0; i < modelData.Vertices.Length; i++)
            {
                if (!PortableRuntimeV2Bounds.IsFinite(modelData.Vertices[i]) ||
                    !PortableRuntimeV2Bounds.IsFinite(modelData.Normals[i]) ||
                    !PortableRuntimeV2Bounds.IsFinite(modelData.UVs[i]))
                    return Fail("Canonical ModelData contains a non-finite attribute.", out error);
            }
            for (int i = 0; i < modelData.Indices.Length; i++)
            {
                if (modelData.Indices[i] < 0 || modelData.Indices[i] >= modelData.Vertices.Length)
                    return Fail("Canonical ModelData contains an out-of-range index.", out error);
            }

            PortableRuntimeV2WindingResult winding = EvaluateWinding(modelData, modelMatrix);
            // Negative determinant placements are deliberately excluded from
            // the first candidate class, but remain auditable as fallback
            // records. For non-mirrored records, any winding uncertainty is a
            // hard source validation failure.
            if (modelMatrix.determinant >= 0 && winding != PortableRuntimeV2WindingResult.Valid)
                return Fail("Canonical ModelData winding validation failed: " + winding.ToString(), out error);

            List<Vector3> localPoints = new List<Vector3>(modelData.Vertices.Length);
            for (int i = 0; i < modelData.Vertices.Length; i++)
                localPoints.Add(modelMatrix.MultiplyPoint3x4(modelData.Vertices[i]));
            PortableRuntimeV2Bounds localBounds = PortableRuntimeV2Bounds.FromPoints(localPoints);
            if (!localBounds.IsValid)
                return Fail("Canonical model transformed bounds are invalid.", out error);

            List<Vector3> worldPoints = new List<Vector3>(localPoints.Count);
            for (int i = 0; i < localPoints.Count; i++)
                worldPoints.Add(blockToWorld.MultiplyPoint3x4(localPoints[i]));
            if (!PortableRuntimeV2Bounds.FromPoints(worldPoints).IsValid)
                return Fail("Canonical model transformed world bounds are invalid.", out error);
            return true;
        }

        private static void PopulateSourceManifest(
            PortableRuntimeV2SourceRecordManifest manifest,
            ModelData modelData,
            Matrix4x4 blockToWorld)
        {
            List<Vector3> localPoints = new List<Vector3>(modelData.Vertices.Length);
            for (int i = 0; i < modelData.Vertices.Length; i++)
                localPoints.Add(manifest.AuthoritativeTransform.MultiplyPoint3x4(modelData.Vertices[i]));
            manifest.SourceLocalBounds = PortableRuntimeV2Bounds.FromPoints(localPoints);

            List<Vector3> worldPoints = new List<Vector3>(localPoints.Count);
            for (int i = 0; i < localPoints.Count; i++)
                worldPoints.Add(blockToWorld.MultiplyPoint3x4(localPoints[i]));
            manifest.SourceWorldBounds = PortableRuntimeV2Bounds.FromPoints(worldPoints);
            manifest.SourceTriangleCount = modelData.Indices.Length / 3;
            manifest.LegacyExpandedVertexCount = checked(manifest.SourceTriangleCount * 3);
            manifest.SourceMaterials = new PortableRuntimeV2MaterialIdentity[modelData.SubMeshes.Length];
            for (int i = 0; i < modelData.SubMeshes.Length; i++)
            {
                manifest.SourceMaterials[i] = new PortableRuntimeV2MaterialIdentity
                {
                    SubmeshIndex = i,
                    TextureArchive = modelData.SubMeshes[i].TextureArchive,
                    TextureRecord = modelData.SubMeshes[i].TextureRecord,
                    Frame = 0,
                };
            }
            manifest.HasNegativeDeterminant = manifest.AuthoritativeTransform.determinant < 0;
            manifest.Winding = EvaluateWinding(modelData, manifest.AuthoritativeTransform);
            manifest.CanonicalSourceHash = PortableRuntimeV2CanonicalHash.ComputeSourceHash(manifest, modelData);
        }

        internal static bool TryGetFallbackReason(
            DaggerfallUnity dfUnity,
            DFBlock.RmbBlock3dObjectRecord obj,
            ModelData modelData,
            PortableRuntimeV2SourceRecordManifest manifest,
            out string reason)
        {
            reason = null;
            if (DaggerfallUnity.Settings.AssetInjection)
            {
                reason = "Asset injection is enabled; custom model/material behavior is conservatively legacy-backed.";
                return true;
            }
            if (obj.ModelIdNum == RMBLayout.CityGateOpenModelID || obj.ModelIdNum == RMBLayout.CityGateClosedModelID)
            {
                reason = "City gate semantics remain stock/dynamic.";
                return true;
            }
            if (obj.ModelIdNum == RMBLayout.BulletinBoardModelID)
            {
                reason = "Bulletin board activation remains stock/dynamic.";
                return true;
            }
            if (PlayerActivate.HasCustomActivation(obj.ModelIdNum))
            {
                reason = "Custom activation is registered for this model.";
                return true;
            }
            if (modelData.Doors != null && modelData.Doors.Length != 0)
            {
                reason = "Model contains door semantics.";
                return true;
            }
            if (manifest.HasNegativeDeterminant)
            {
                reason = "Negative-determinant/mirrored placement is outside the first opaque proof class.";
                return true;
            }

            for (int i = 0; i < modelData.SubMeshes.Length; i++)
            {
                int archive = modelData.SubMeshes[i].TextureArchive;
                int record = modelData.SubMeshes[i].TextureRecord;
                if (TextureFile.IsSpectralArchive(archive))
                {
                    reason = "Spectral texture surface.";
                    return true;
                }
                if (ClimateSwaps.IsExteriorWindow(archive, record))
                {
                    reason = "Exterior window/emissive surface.";
                    return true;
                }
                if (dfUnity.MaterialReader.TextureReader.IsEmissive(archive, record))
                {
                    reason = "Emissive texture surface.";
                    return true;
                }
            }

            // Stage D owns the effective TextureReader decode/classification
            // and deliberately does not instantiate one MaterialReader
            // material per V2 candidate source texture. The direct-source
            // Stage B/C page remains fail-closed on UV semantics here; the
            // Stage D source audit rejects missing, alpha, animated, custom,
            // and mip-incompatible effective textures before atlas commit.
            for (int vertex = 0; vertex < modelData.UVs.Length; vertex++)
            {
                if (!PortableRuntimeV2StageDSourceClassification.IsUnitRange(modelData.UVs[vertex]))
                {
                    reason = "Source UV uses repeat/wrap outside [0,1]; Stage D ordinary opaque atlas remap is unsafe.";
                    return true;
                }
            }
            return false;
        }

        private static bool SelectBoundedSubpage(
            PortableRuntimeV2RmbSourceTarget target,
            PortableRuntimeV2PageBuildOptions options,
            List<CandidateWork> selected,
            out PortableRuntimeV2IndexedGeometry geometry,
            out List<PortableRuntimeV2TriangleCoverage> coverage,
            out string splitRule,
            out string error)
        {
            geometry = null;
            coverage = null;
            splitRule = "Single RMB block; no split required.";
            error = null;
            for (int split = 0; split < 32; split++)
            {
                BuildIndexedGeometry(target, selected, out geometry, out coverage);
                if (geometry.VertexCount <= options.InitialVertexTarget && geometry.IndexCount <= options.InitialIndexTarget)
                    return true;
                if (selected.Count <= 1)
                {
                    error = "A single source record exceeds the initial Stage B page target; whole-record conservative policy prevents a partial split.";
                    return false;
                }

                List<CandidateWork> next;
                int axis;
                if (!SplitCandidates(selected, out next, out axis))
                {
                    error = "Deterministic spatial split could not produce a bounded proof subpage.";
                    return false;
                }
                splitRule = string.Format("Deterministic longest-axis split, selected heavier side; split {0}, axis {1}.", split + 1, axis);
                selected.Clear();
                selected.AddRange(next);
            }
            error = "Deterministic Stage B subpage split exceeded its bounded proof depth.";
            return false;
        }

        private static bool SplitCandidates(List<CandidateWork> input, out List<CandidateWork> selected, out int axis)
        {
            selected = null;
            PortableRuntimeV2Bounds bounds = ComputeCandidateBounds(input);
            Vector3 size = bounds.Max - bounds.Min;
            axis = size.x >= size.y && size.x >= size.z ? 0 : (size.y >= size.z ? 1 : 2);
            float split = axis == 0 ? (bounds.Min.x + bounds.Max.x) * 0.5f : axis == 1 ? (bounds.Min.y + bounds.Max.y) * 0.5f : (bounds.Min.z + bounds.Max.z) * 0.5f;

            List<CandidateWork> lower = new List<CandidateWork>();
            List<CandidateWork> upper = new List<CandidateWork>();
            for (int i = 0; i < input.Count; i++)
            {
                Vector3 center = (input[i].Manifest.SourceLocalBounds.Min + input[i].Manifest.SourceLocalBounds.Max) * 0.5f;
                float value = axis == 0 ? center.x : axis == 1 ? center.y : center.z;
                if (value <= split) lower.Add(input[i]);
                else upper.Add(input[i]);
            }

            if (lower.Count == 0 || upper.Count == 0)
            {
                List<CandidateWork> ordered = new List<CandidateWork>(input);
                int sortAxis = axis;
                ordered.Sort((left, right) => CompareCenters(left, right, sortAxis));
                int midpoint = ordered.Count / 2;
                if (midpoint <= 0 || midpoint >= ordered.Count)
                    return false;
                lower = ordered.GetRange(0, midpoint);
                upper = ordered.GetRange(midpoint, ordered.Count - midpoint);
            }

            int lowerWeight = Weight(lower);
            int upperWeight = Weight(upper);
            selected = lowerWeight >= upperWeight ? lower : upper;
            return selected.Count != 0 && selected.Count < input.Count;
        }

        private static int CompareCenters(CandidateWork left, CandidateWork right, int axis)
        {
            Vector3 leftCenter = (left.Manifest.SourceLocalBounds.Min + left.Manifest.SourceLocalBounds.Max) * 0.5f;
            Vector3 rightCenter = (right.Manifest.SourceLocalBounds.Min + right.Manifest.SourceLocalBounds.Max) * 0.5f;
            float leftValue = axis == 0 ? leftCenter.x : axis == 1 ? leftCenter.y : leftCenter.z;
            float rightValue = axis == 0 ? rightCenter.x : axis == 1 ? rightCenter.y : rightCenter.z;
            int comparison = leftValue.CompareTo(rightValue);
            if (comparison != 0)
                return comparison;
            return left.Manifest.RecordId.StableHash.CompareTo(right.Manifest.RecordId.StableHash);
        }

        private static int Weight(List<CandidateWork> candidates)
        {
            int weight = 0;
            for (int i = 0; i < candidates.Count; i++)
                weight = checked(weight + candidates[i].Manifest.SourceTriangleCount);
            return weight;
        }

        private static PortableRuntimeV2Bounds ComputeCandidateBounds(List<CandidateWork> candidates)
        {
            List<Vector3> points = new List<Vector3>();
            for (int i = 0; i < candidates.Count; i++)
            {
                points.Add(candidates[i].Manifest.SourceLocalBounds.Min);
                points.Add(candidates[i].Manifest.SourceLocalBounds.Max);
            }
            return PortableRuntimeV2Bounds.FromPoints(points);
        }

        private static void BuildIndexedGeometry(
            PortableRuntimeV2RmbSourceTarget target,
            List<CandidateWork> selected,
            out PortableRuntimeV2IndexedGeometry geometry,
            out List<PortableRuntimeV2TriangleCoverage> coverage)
        {
            List<Vector3> vertices = new List<Vector3>();
            List<Vector3> normals = new List<Vector3>();
            List<Vector2> uvs = new List<Vector2>();
            List<int> indices = new List<int>();
            coverage = new List<PortableRuntimeV2TriangleCoverage>();
            Dictionary<VertexKey, int> vertexLookup = new Dictionary<VertexKey, int>();

            for (int candidateIndex = 0; candidateIndex < selected.Count; candidateIndex++)
            {
                CandidateWork candidate = selected[candidateIndex];
                PortableRuntimeV2SourceRecordManifest manifest = candidate.Manifest;
                manifest.OutputIndexStart = indices.Count;
                manifest.OutputIndexCount = 0;
                manifest.OutputTriangleCount = 0;
                manifest.OutputUniqueVertexCount = 0;
                List<Vector3> localPoints = new List<Vector3>();
                List<Vector3> worldPoints = new List<Vector3>();
                int startVertexCount = vertices.Count;
                int sourceTriangleOrdinal = 0;
                for (int submeshIndex = 0; submeshIndex < candidate.ModelData.SubMeshes.Length; submeshIndex++)
                {
                    ModelData.SubMeshData submesh = candidate.ModelData.SubMeshes[submeshIndex];
                    PortableRuntimeV2MaterialIdentity material = new PortableRuntimeV2MaterialIdentity
                    {
                        SubmeshIndex = submeshIndex,
                        TextureArchive = submesh.TextureArchive,
                        TextureRecord = submesh.TextureRecord,
                        Frame = 0,
                    };
                    for (int triangle = 0; triangle < submesh.PrimitiveCount; triangle++)
                    {
                        int outputIndexStart = indices.Count;
                        for (int corner = 0; corner < 3; corner++)
                        {
                            int sourceIndex = candidate.ModelData.Indices[submesh.StartIndex + triangle * 3 + corner];
                            Vector3 sourcePosition = candidate.ModelData.Vertices[sourceIndex];
                            Vector3 sourceNormal = candidate.ModelData.Normals[sourceIndex];
                            Vector2 sourceUV = candidate.ModelData.UVs[sourceIndex];
                            Vector3 position = candidate.ModelMatrix.MultiplyPoint3x4(sourcePosition);
                            Vector3 normal = candidate.ModelMatrix.MultiplyVector(sourceNormal);
                            int parity = candidate.ModelMatrix.determinant < 0 ? -1 : 1;
                            VertexKey key = new VertexKey
                            {
                                RecordId = manifest.RecordId,
                                SourceVertexIndex = sourceIndex,
                                Position = position,
                                Normal = normal,
                                UV = sourceUV,
                                Material = material,
                                MirrorParity = parity,
                            };
                            int outputVertexIndex;
                            if (!vertexLookup.TryGetValue(key, out outputVertexIndex))
                            {
                                outputVertexIndex = vertices.Count;
                                vertexLookup.Add(key, outputVertexIndex);
                                vertices.Add(position);
                                normals.Add(normal);
                                uvs.Add(sourceUV);
                            }
                            indices.Add(outputVertexIndex);
                            localPoints.Add(position);
                            worldPoints.Add(target.BlockToWorldMatrix.MultiplyPoint3x4(position));
                        }
                        coverage.Add(new PortableRuntimeV2TriangleCoverage
                        {
                            RecordId = manifest.RecordId,
                            SourceTriangleOrdinal = sourceTriangleOrdinal++,
                            SourceSubmeshIndex = submeshIndex,
                            OutputIndexStart = outputIndexStart,
                            OutputIndexCount = 3,
                            Material = material,
                        });
                    }
                }
                manifest.OutputTriangleCount = manifest.SourceTriangleCount;
                manifest.OutputIndexCount = indices.Count - manifest.OutputIndexStart;
                manifest.OutputUniqueVertexCount = vertices.Count - startVertexCount;
                manifest.OutputLocalBounds = PortableRuntimeV2Bounds.FromPoints(localPoints);
                manifest.OutputWorldBounds = PortableRuntimeV2Bounds.FromPoints(worldPoints);
            }

            geometry = new PortableRuntimeV2IndexedGeometry
            {
                Vertices = vertices.ToArray(),
                Normals = normals.ToArray(),
                UVs = uvs.ToArray(),
                Indices = indices.ToArray(),
            };
        }

        private static PortableRuntimeV2PageManifest CreatePageManifest(
            PortableRuntimeV2RmbSourceTarget target,
            PortableRuntimeV2GenerationToken token,
            PortableRuntimeV2PageBuildOptions options,
            string splitRule,
            List<PortableRuntimeV2SourceRecordManifest> records,
            PortableRuntimeV2IndexedGeometry geometry,
            List<PortableRuntimeV2TriangleCoverage> coverage,
            PortableRuntimeV2Bounds localBounds,
            PortableRuntimeV2Bounds worldBounds)
        {
            int candidates = 0;
            int fallbacks = 0;
            int rejected = 0;
            int sourceTriangles = 0;
            int outputTriangles = 0;
            int expandedVertices = 0;
            for (int i = 0; i < records.Count; i++)
            {
                PortableRuntimeV2SourceRecordManifest record = records[i];
                if (record.Classification == PortableRuntimeV2RecordClassification.PageCandidate)
                {
                    candidates++;
                    sourceTriangles = checked(sourceTriangles + record.SourceTriangleCount);
                    outputTriangles = checked(outputTriangles + record.OutputTriangleCount);
                    expandedVertices = checked(expandedVertices + record.LegacyExpandedVertexCount);
                }
                else if (record.Classification == PortableRuntimeV2RecordClassification.LegacyFallback)
                    fallbacks++;
                else if (record.Classification == PortableRuntimeV2RecordClassification.Rejected)
                    rejected++;
            }

            float reduction = expandedVertices == 0 ? 0 : 1.0f - (geometry.VertexCount / (float)expandedVertices);
            PortableRuntimeV2PageManifest manifest = new PortableRuntimeV2PageManifest
            {
                TargetIdentity = target.TargetIdentity,
                LocationRegion = target.RegionName,
                LocationName = target.LocationName,
                RmbBlockName = target.BlockData.Name,
                BlockIndex = target.BlockData.Index,
                PageIndex = options.PageIndex,
                SplitRule = splitRule,
                GenerationToken = token,
                PageLocalBounds = localBounds,
                PageWorldBounds = worldBounds,
                Records = records.ToArray(),
                TriangleCoverage = coverage.ToArray(),
                CandidateRecordCount = candidates,
                FallbackRecordCount = fallbacks,
                RejectedRecordCount = rejected,
                SourceTriangleCount = sourceTriangles,
                OutputTriangleCount = outputTriangles,
                LegacyExpandedVertexCount = expandedVertices,
                OutputUniqueVertexCount = geometry.VertexCount,
                IndexCount = geometry.IndexCount,
                VertexReductionRatio = reduction,
                VertexLimit = options.HardVertexCeiling,
                IndexLimit = options.HardIndexCeiling,
                InitialVertexLimit = options.InitialVertexTarget,
                InitialIndexLimit = options.InitialIndexTarget,
                UsesUInt16Indices = true,
                CollisionAuthority = "Legacy",
            };
            manifest.CanonicalPageHash = PortableRuntimeV2CanonicalHash.ComputePageHash(manifest);
            return manifest;
        }

        private static Mesh CreateValidatedUnityMesh(PortableRuntimeV2PageManifest manifest, PortableRuntimeV2IndexedGeometry geometry)
        {
            Mesh mesh = new Mesh
            {
                name = "PortableRuntimeV2.StageB.ProofPage",
                indexFormat = IndexFormat.UInt16,
                vertices = geometry.Vertices,
                normals = geometry.Normals,
                uv = geometry.UVs,
                bounds = manifest.PageLocalBounds.ToUnityBounds(),
            };
            mesh.subMeshCount = 1;
            mesh.SetIndices(geometry.Indices, MeshTopology.Triangles, 0, false);
            mesh.bounds = manifest.PageLocalBounds.ToUnityBounds();
            return mesh;
        }

        private static PortableRuntimeV2WindingResult EvaluateWinding(ModelData modelData, Matrix4x4 matrix)
        {
            bool sawTriangle = false;
            for (int submeshIndex = 0; submeshIndex < modelData.SubMeshes.Length; submeshIndex++)
            {
                ModelData.SubMeshData submesh = modelData.SubMeshes[submeshIndex];
                for (int triangle = 0; triangle < submesh.PrimitiveCount; triangle++)
                {
                    int i0 = modelData.Indices[submesh.StartIndex + triangle * 3];
                    int i1 = modelData.Indices[submesh.StartIndex + triangle * 3 + 1];
                    int i2 = modelData.Indices[submesh.StartIndex + triangle * 3 + 2];
                    Vector3 p0 = modelData.Vertices[i0];
                    Vector3 p1 = modelData.Vertices[i1];
                    Vector3 p2 = modelData.Vertices[i2];
                    Vector3 sourceCross = Vector3.Cross(p1 - p0, p2 - p0);
                    Vector3 transformedCross = Vector3.Cross(
                        matrix.MultiplyPoint3x4(p1) - matrix.MultiplyPoint3x4(p0),
                        matrix.MultiplyPoint3x4(p2) - matrix.MultiplyPoint3x4(p0));
                    Vector3 sourceNormal = modelData.Normals[i0] + modelData.Normals[i1] + modelData.Normals[i2];
                    Vector3 transformedNormal = matrix.MultiplyVector(modelData.Normals[i0]) +
                        matrix.MultiplyVector(modelData.Normals[i1]) +
                        matrix.MultiplyVector(modelData.Normals[i2]);
                    float sourceDot = Vector3.Dot(sourceCross, sourceNormal);
                    float transformedDot = Vector3.Dot(transformedCross, transformedNormal);
                    if (Mathf.Abs(sourceDot) <= 0.00000001f || Mathf.Abs(transformedDot) <= 0.00000001f)
                        return PortableRuntimeV2WindingResult.Degenerate;
                    sawTriangle = true;
                    if (Mathf.Sign(sourceDot) != Mathf.Sign(transformedDot))
                        return PortableRuntimeV2WindingResult.Mismatch;
                }
            }
            return sawTriangle ? PortableRuntimeV2WindingResult.Valid : PortableRuntimeV2WindingResult.Degenerate;
        }

        private static bool IsFiniteMatrix(Matrix4x4 matrix)
        {
            for (int column = 0; column < 4; column++)
            {
                Vector4 value = matrix.GetColumn(column);
                if (!PortableRuntimeV2Bounds.IsFinite(new Vector3(value.x, value.y, value.z)) || !PortableRuntimeV2Bounds.IsFinite(value.w))
                    return false;
            }
            return true;
        }

        private static void SetPageState(
            PortableRuntimeV2DiagnosticsStore diagnostics,
            PortableRuntimeV2GenerationToken token,
            PortableRuntimeV2PageState state,
            int delta)
        {
            if (diagnostics != null)
                diagnostics.AdjustPageState(token.WorldGenerationId, state, delta);
        }

        private static void AdjustResource(
            PortableRuntimeV2DiagnosticsStore diagnostics,
            PortableRuntimeV2GenerationToken token,
            PortableRuntimeV2DiagnosticResourceCategory category,
            int count,
            long bytes)
        {
            if (diagnostics != null)
                diagnostics.AdjustResource(token.WorldGenerationId, category, count, bytes);
        }

        private static PortableRuntimeV2RejectionReason MapRejectionReason(string message)
        {
            if (message == null)
                return PortableRuntimeV2RejectionReason.InvalidRecord;
            if (message.IndexOf("index", StringComparison.OrdinalIgnoreCase) >= 0)
                return PortableRuntimeV2RejectionReason.InvalidIndex;
            if (message.IndexOf("bound", StringComparison.OrdinalIgnoreCase) >= 0)
                return PortableRuntimeV2RejectionReason.InvalidBounds;
            if (message.IndexOf("material", StringComparison.OrdinalIgnoreCase) >= 0)
                return PortableRuntimeV2RejectionReason.MissingMaterial;
            if (message.IndexOf("texture", StringComparison.OrdinalIgnoreCase) >= 0)
                return PortableRuntimeV2RejectionReason.MissingTexture;
            if (message.IndexOf("coverage", StringComparison.OrdinalIgnoreCase) >= 0)
                return PortableRuntimeV2RejectionReason.CoverageIncomplete;
            return PortableRuntimeV2RejectionReason.InvalidRecord;
        }

        private static bool Fail(string message, out string error)
        {
            error = message;
            return false;
        }

        private static void DestroyMesh(Mesh mesh)
        {
            if (mesh == null)
                return;
            if (Application.isPlaying)
                UnityEngine.Object.Destroy(mesh);
            else
                UnityEngine.Object.DestroyImmediate(mesh);
        }
    }
}
