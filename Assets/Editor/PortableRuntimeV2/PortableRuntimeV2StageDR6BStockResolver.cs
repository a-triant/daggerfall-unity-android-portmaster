#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop;
using DaggerfallWorkshop.PortableRuntimeV2;
using DaggerfallWorkshop.Utility;
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2.Editor
{
    [Serializable]
    public sealed class PortableRuntimeV2StageDR6BPartialSlotResolution
    {
        public bool Executed;
        public bool Passed;
        public string Failure;
        public string RmbIdentity;
        public string EffectiveSeason;
        public int StockSlotCount;
        public int CandidateSlotCount;
        public int LegacySlotCount;
        public long CandidateTriangleCount;
        public long LegacyTriangleCount;
        public int ExpectedBucketCount;
        public int ResolvedBucketCount;
        public int MixedBucketCount;
        public int UnknownBucketCount;
        public int MissingBucketCount;
        public int DuplicateDefaultKeyCount;
        public bool DirectCombinedModels;
        public bool OriginalMeshPreserved;
        public bool OriginalColliderPreserved;
        public bool MaterialReferencesPreserved;
        public bool DefaultTextureKeysReconciled;
        public bool EffectiveMaterialIdentitiesReconciled;

        public string FormatSummary()
        {
            return string.Format(
                CultureInfo.InvariantCulture,
                "D-R6B slots: {0} passed={1} stock={2} candidate={3}/{4} legacy={5}/{6} buckets={7}/{8} mixed={9} unknown={10} missing={11} duplicateKeys={12} direct={13} mesh={14} collider={15} materials={16} defaults={17} effective={18} failure={19}",
                RmbIdentity ?? string.Empty,
                Passed,
                StockSlotCount,
                CandidateSlotCount,
                CandidateTriangleCount,
                LegacySlotCount,
                LegacyTriangleCount,
                ResolvedBucketCount,
                ExpectedBucketCount,
                MixedBucketCount,
                UnknownBucketCount,
                MissingBucketCount,
                DuplicateDefaultKeyCount,
                DirectCombinedModels,
                OriginalMeshPreserved,
                OriginalColliderPreserved,
                MaterialReferencesPreserved,
                DefaultTextureKeysReconciled,
                EffectiveMaterialIdentitiesReconciled,
                Failure ?? string.Empty);
        }
    }

    /// <summary>
    /// Editor-only resolver for the selected Architecture-P boundary. It
    /// observes the already-created stock CombinedModels output and creates
    /// no source geometry, renderer, collider, material, or gameplay object.
    /// </summary>
    public static class PortableRuntimeV2StageDR6BStockResolver
    {
        public const PortableRuntimeV2StageDR1Policy Policy =
            PortableRuntimeV2StageDR1Policy.Policy2_RepeatConditionallyProven;

        public static bool TryResolve(
            DaggerfallRMBBlock block,
            string rmbIdentity,
            int layoutX,
            int layoutY,
            PortableRuntimeV2StageDR1RmbAnalysis analysis,
            PortableRuntimeV2ExteriorVisualContentToken token,
            ClimateBases climate,
            ClimateSeason season,
            Matrix4x4 stockLocalToLocation,
            DaggerfallUnity dfUnity,
            out PortableRuntimeV2ExteriorPartialStockBoundary boundary,
            out PortableRuntimeV2StageDR6BPartialSlotResolution result,
            out string error)
        {
            boundary = null;
            result = new PortableRuntimeV2StageDR6BPartialSlotResolution
            {
                Executed = true,
                RmbIdentity = rmbIdentity,
                EffectiveSeason = season.ToString(),
            };
            error = null;
            try
            {
                if (!token.IsValid)
                    return Fail(result, "D-R6B resolver requires a valid content token.", out error);
                if (block == null || string.IsNullOrEmpty(rmbIdentity) || layoutX < 0 || layoutY < 0)
                    return Fail(result, "D-R6B resolver received an invalid stock block identity.", out error);
                if (analysis == null || !analysis.SourceLoadSucceeded ||
                    analysis.LayoutX != layoutX || analysis.LayoutY != layoutY ||
                    !string.Equals(
                        rmbIdentity,
                        string.Format(
                            CultureInfo.InvariantCulture,
                            "Daggerfall/Daggerfall/block({0},{1})/{2}",
                            layoutX,
                            layoutY,
                            analysis.BlockName),
                        StringComparison.Ordinal) ||
                    analysis.CombinedMaterialBuckets == null || analysis.CombinedMaterialBuckets.Length == 0)
                    return Fail(result, "D-R6B resolver requires the matching successful D-R1 source analysis.", out error);

                DaggerfallMesh combined;
                if (!PortableRuntimeV2StageDR4BEditorHarness.TryFindAuthoritativeCombinedModels(
                    block,
                    out combined,
                    out error))
                {
                    result.Failure = error;
                    return false;
                }
                result.DirectCombinedModels = combined != null && combined.gameObject != null &&
                    combined.gameObject.name == "CombinedModels";
                if (!result.DirectCombinedModels)
                    return Fail(result, "D-R6B resolver did not select the direct Models/CombinedModels boundary.", out error);

                MeshFilter filter = combined.GetComponent<MeshFilter>();
                MeshRenderer renderer = combined.GetComponent<MeshRenderer>();
                MeshCollider collider = combined.GetComponent<MeshCollider>();
                Mesh original = filter == null ? null : filter.sharedMesh;
                Material[] materials = renderer == null ? null : renderer.sharedMaterials;
                int[] defaults = combined.GetDefaultTextures();
                if (filter == null || renderer == null || original == null || !renderer.enabled ||
                    materials == null || materials.Length != original.subMeshCount ||
                    defaults == null || defaults.Length != original.subMeshCount)
                    return Fail(result, "D-R6B resolver found an incomplete CombinedModels mesh/material/default-key boundary.", out error);

                result.StockSlotCount = original.subMeshCount;
                result.ExpectedBucketCount = analysis.CombinedMaterialBuckets.Length;
                result.OriginalMeshPreserved = filter.sharedMesh == original;
                result.OriginalColliderPreserved = collider == null || collider.sharedMesh == original;
                result.MaterialReferencesPreserved = true;
                for (int i = 0; i < materials.Length; i++)
                    result.MaterialReferencesPreserved &= materials[i] != null && renderer.sharedMaterials[i] == materials[i];
                result.DefaultTextureKeysReconciled = true;

                Dictionary<int, PortableRuntimeV2StageDR1CombinedMaterialBucket> bucketByKey =
                    new Dictionary<int, PortableRuntimeV2StageDR1CombinedMaterialBucket>();
                for (int i = 0; i < analysis.CombinedMaterialBuckets.Length; i++)
                {
                    PortableRuntimeV2StageDR1CombinedMaterialBucket bucket = analysis.CombinedMaterialBuckets[i];
                    if (bucket == null || !bucketByKey.TryAdd(bucket.StockMaterialKey, bucket))
                        return Fail(result, "D-R6B source analysis contains a duplicate or null stock bucket.", out error);
                }
                result.ResolvedBucketCount = 0;
                HashSet<int> seenDefaults = new HashSet<int>();
                List<PortableRuntimeV2ExteriorPartialStockSlot> slots =
                    new List<PortableRuntimeV2ExteriorPartialStockSlot>(original.subMeshCount);
                string[] effectiveIdentities = new string[original.subMeshCount];
                for (int slotIndex = 0; slotIndex < original.subMeshCount; slotIndex++)
                {
                    int defaultKey = defaults[slotIndex];
                    if (!seenDefaults.Add(defaultKey))
                    {
                        result.DuplicateDefaultKeyCount++;
                        return Fail(result, "D-R6B stock CombinedModels contains duplicate default texture key " + defaultKey + ".", out error);
                    }
                    PortableRuntimeV2StageDR1CombinedMaterialBucket bucket;
                    if (!bucketByKey.TryGetValue(defaultKey, out bucket))
                    {
                        result.MissingBucketCount++;
                        return Fail(result, "D-R6B stock slot default key " + defaultKey + " is absent from the source bucket map.", out error);
                    }
                    result.ResolvedBucketCount++;
                    PortableRuntimeV2StageDR1CoverageState coverage = bucket.GetCoverage(Policy);
                    bool candidate = PortableRuntimeV2StageDR1Rules.IsRemovableWithoutSourceSplit(coverage);
                    if (!candidate && coverage != PortableRuntimeV2StageDR1CoverageState.FullyLegacy)
                    {
                        if (coverage == PortableRuntimeV2StageDR1CoverageState.MixedPotentialAndLegacy)
                            result.MixedBucketCount++;
                        else
                            result.UnknownBucketCount++;
                        return Fail(result, "D-R6B stock slot " + slotIndex + " is not candidate-only or legacy-only: " + coverage + ".", out error);
                    }

                    int archive;
                    int record;
                    int frame;
                    MaterialReader.ReverseTextureKey(defaultKey, out archive, out record, out frame);
                    string effective = PortableRuntimeV2StageDR2ACorrectiveClimateRules.BuildEffectiveMaterialKey(
                        archive,
                        record,
                        frame,
                        climate,
                        season);
                    effectiveIdentities[slotIndex] = effective;
                    if (dfUnity != null && dfUnity.MaterialReader != null)
                    {
                        int effectiveArchive = ClimateSwaps.ApplyClimate(archive, record, climate, season);
                        CachedMaterial expected;
                        if (!dfUnity.MaterialReader.GetCachedMaterial(effectiveArchive, record, frame, out expected) ||
                            expected.material == null || expected.material != materials[slotIndex])
                            return Fail(result, "D-R6B stock slot " + slotIndex + " material did not reconcile to effective identity " + effective + ".", out error);
                    }
                    int indexCount = checked((int)original.GetIndexCount(slotIndex));
                    if (indexCount <= 0 || indexCount % 3 != 0 || indexCount / 3 != bucket.TotalTriangles)
                        return Fail(result, string.Format(
                            CultureInfo.InvariantCulture,
                            "D-R6B stock slot {0} triangle range did not reconcile to source bucket {1}: mesh={2}, source={3}.",
                            slotIndex,
                            defaultKey,
                            indexCount / 3,
                            bucket.TotalTriangles), out error);
                    List<int> indices = new List<int>(original.GetIndices(slotIndex));
                    slots.Add(new PortableRuntimeV2ExteriorPartialStockSlot(
                        slotIndex,
                        defaultKey,
                        effective,
                        materials[slotIndex],
                        original.GetTopology(slotIndex),
                        checked((int)original.GetBaseVertex(slotIndex)),
                        candidate,
                        indices));
                    if (candidate)
                    {
                        result.CandidateSlotCount++;
                        result.CandidateTriangleCount += indexCount / 3L;
                    }
                    else
                    {
                        result.LegacySlotCount++;
                        result.LegacyTriangleCount += indexCount / 3L;
                    }
                }

                if (seenDefaults.Count != bucketByKey.Count)
                {
                    result.MissingBucketCount += bucketByKey.Count - seenDefaults.Count;
                    return Fail(result, "D-R6B stock/source slot union is incomplete; a source bucket has no stock slot.", out error);
                }
                if (result.CandidateSlotCount == 0 || result.LegacySlotCount == 0)
                    return Fail(result, "D-R6B Partial boundary requires both candidate and legacy stock slots.", out error);
                result.EffectiveMaterialIdentitiesReconciled = true;
                for (int i = 0; i < effectiveIdentities.Length; i++)
                    result.EffectiveMaterialIdentitiesReconciled &= !string.IsNullOrEmpty(effectiveIdentities[i]);
                if (!result.OriginalMeshPreserved || !result.OriginalColliderPreserved || !result.MaterialReferencesPreserved ||
                    !result.DefaultTextureKeysReconciled || !result.EffectiveMaterialIdentitiesReconciled)
                    return Fail(result, "D-R6B stock boundary preservation reconciliation failed.", out error);

                boundary = new PortableRuntimeV2ExteriorPartialStockBoundary(
                    rmbIdentity,
                    block.gameObject.name,
                    layoutX,
                    layoutY,
                    block.transform,
                    filter,
                    renderer,
                    collider,
                    original,
                    materials,
                    defaults,
                    effectiveIdentities,
                    stockLocalToLocation,
                    token,
                    PortableRuntimeV2ExteriorRendererPresentationState.Capture(renderer),
                    slots);
                if (!boundary.IsValid)
                    return Fail(result, "D-R6B produced an invalid immutable stock boundary.", out error);

                result.Passed = true;
                result.Failure = null;
                return true;
            }
            catch (Exception exception)
            {
                result.Failure = exception.GetType().Name + ": " + exception.Message;
                error = result.Failure;
                return false;
            }
        }

        private static bool Fail(
            PortableRuntimeV2StageDR6BPartialSlotResolution result,
            string message,
            out string error)
        {
            result.Failure = message;
            error = message;
            return false;
        }
    }
}
#endif
