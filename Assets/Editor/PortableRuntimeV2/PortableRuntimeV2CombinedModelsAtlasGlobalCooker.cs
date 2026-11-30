#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using DaggerfallWorkshop;
using DaggerfallWorkshop.PortableRuntimeV2;
using DaggerfallWorkshop.PortableRuntimeV2.Editor;
using DaggerfallWorkshop.Utility;
using UnityEditor;
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2EditorTools
{
    /// <summary>
    /// Emits one shared, content-addressed atlas set from the validated global
    /// D-R2C census. The resident Play-Mode cooker remains a separate tool.
    /// </summary>
    public static class PortableRuntimeV2CombinedModelsAtlasGlobalCooker
    {
        private const int MaxAtlasDimension = 1024;
        private const int Gutter = 4;
        private const string CatalogAssetPath =
            "Assets/Resources/PortableRuntimeV2/CombinedModels/CombinedModelsAtlasCatalog.asset";
        private const string GlobalCookedFolder =
            "Assets/Resources/PortableRuntimeV2/CombinedModels/GlobalCooked";
        private const string StagingFolder =
            "Assets/PortableRuntimeV2CookStaging";

        private sealed class Candidate
        {
            public string IdentityKey;
            public PortableRuntimeV2StageDR2CIdentity CensusIdentity;
            public PortableRuntimeV2StageDSourcePixels Source;
            public ulong CompatibilityHash;
            public int AnisoLevel;
        }

        private sealed class PackedPage
        {
            public ulong CompatibilityHash;
            public int AnisoLevel;
            public PortableRuntimeV2StageDAtlasBuildData Build;
        }

        private sealed class WeightedTotals
        {
            public long Slots;
            public long Units;
            public long Triangles;
        }

        
        public static void CookGlobalExteriorCombinedModelsAtlas()
        {
            try
            {
                Cook();
            }
            catch (Exception exception)
            {
                Debug.LogError("[Global CombinedModels Atlas] Cook failed closed: " + exception);
            }
        }

        private static void Cook()
        {
            if (EditorApplication.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("The global atlas cook requires Play Mode to remain stopped.");
            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
                throw new InvalidOperationException("Wait for Unity compilation and AssetDatabase updates to finish.");

            DaggerfallUnity dfUnity = DaggerfallUnity.Instance;
            if (dfUnity == null || !dfUnity.IsReady || dfUnity.MaterialReader == null ||
                dfUnity.MaterialReader.TextureReader == null)
                throw new InvalidOperationException("DaggerfallUnity and its material/texture readers must be ready.");
            if (DaggerfallUnity.Settings.AssetInjection)
                throw new InvalidOperationException("Asset injection is enabled; global atlas identities are not authoritative.");

            PortableRuntimeV2StageDR2CResult census =
                PortableRuntimeV2StageDR2CGlobalCensus.LastResult;
            ValidateCensus(census);

            Dictionary<string, PortableRuntimeV2StageDR2CIdentity> identities =
                new Dictionary<string, PortableRuntimeV2StageDR2CIdentity>(StringComparer.Ordinal);
            Dictionary<string, string> failureByIdentity =
                new Dictionary<string, string>(StringComparer.Ordinal);
            Dictionary<ulong, List<Candidate>> candidatesByCompatibility =
                new Dictionary<ulong, List<Candidate>>();
            List<ulong> compatibilityKeys = new List<ulong>();
            int fixedRectIdentityCount = 0;
            int runtimeCompatibleIdentityCount = 0;
            Shader runtimeStaticShader = Shader.Find(PortableRuntimeV2RK3326Profile.StaticShaderName);
            if (runtimeStaticShader == null || !runtimeStaticShader.isSupported)
                throw new InvalidOperationException("The target RK3326 static shader is missing or unsupported.");
            Material runtimeCompatibilityMaterial = new Material(runtimeStaticShader);
            runtimeCompatibilityMaterial.hideFlags = HideFlags.HideAndDontSave;
            try
            {
                for (int i = 0; i < census.Identities.Count; i++)
                {
                    PortableRuntimeV2StageDR2CIdentity identity = census.Identities[i];
                if (identity == null || string.IsNullOrEmpty(identity.Key))
                    throw new InvalidOperationException("The validated census contains a missing identity row.");

                string expectedKey = PortableRuntimeV2StageDR2CRules.BuildEffectiveKey(
                    identity.TextureArchive,
                    identity.TextureRecord,
                    identity.Frame);
                if (!string.Equals(identity.Key, expectedKey, StringComparison.Ordinal) ||
                    identities.ContainsKey(identity.Key))
                    throw new InvalidOperationException("The census identity key is inconsistent or duplicated: " + identity.Key);
                identities.Add(identity.Key, identity);

                if (!identity.FixedRectExact)
                {
                    failureByIdentity[identity.Key] = "CENSUS_FIXED_RECT_REJECTED";
                    continue;
                }

                fixedRectIdentityCount++;
                Candidate candidate;
                string failure;
                if (!TryBuildCandidate(dfUnity, identity, runtimeCompatibilityMaterial, out candidate, out failure))
                {
                    failureByIdentity[identity.Key] = failure ?? "RUNTIME_MATERIAL_INCOMPATIBLE";
                    continue;
                }

                List<Candidate> group;
                if (!candidatesByCompatibility.TryGetValue(candidate.CompatibilityHash, out group))
                {
                    group = new List<Candidate>();
                    candidatesByCompatibility.Add(candidate.CompatibilityHash, group);
                    compatibilityKeys.Add(candidate.CompatibilityHash);
                }
                group.Add(candidate);
                runtimeCompatibleIdentityCount++;
            }

                        }
            finally
            {
                UnityEngine.Object.DestroyImmediate(runtimeCompatibilityMaterial);
            }

            
compatibilityKeys.Sort();
            List<PackedPage> packedPages = new List<PackedPage>();
            for (int groupIndex = 0; groupIndex < compatibilityKeys.Count; groupIndex++)
            {
                ulong compatibilityHash = compatibilityKeys[groupIndex];
                List<Candidate> group = candidatesByCompatibility[compatibilityHash];
                group.Sort(CompareCandidates);
                PackGroup(
                    group,
                    0,
                    group.Count,
                    compatibilityHash,
                    packedPages,
                    failureByIdentity);
            }

            if (packedPages.Count == 0)
            {
                throw new InvalidOperationException(
                    "No identity passed runtime material checks and bounded page packing. fixedRect=" +
                    fixedRectIdentityCount.ToString(CultureInfo.InvariantCulture) +
                    ", runtimeCompatible=" +
                    runtimeCompatibleIdentityCount.ToString(CultureInfo.InvariantCulture) +
                    ", failures=[" + FormatFailureHistogram(failureByIdentity) + "]");
            }

            ulong generationHash = ComputeGenerationHash(packedPages);
            string generationFolder = GlobalCookedFolder + "/GlobalAtlas_" +
                generationHash.ToString("X16", CultureInfo.InvariantCulture);
            string pageFolder = generationFolder + "/Pages";
            string materialFolder = generationFolder + "/Materials";
            string auditManifestPath = BuildAuditManifestPath(
                census.CensusIdentityHash,
                generationHash);

            EnsureFolder(GlobalCookedFolder);
            EnsureFolder(generationFolder);
            EnsureFolder(pageFolder);
            EnsureFolder(materialFolder);
            EnsureFolder(StagingFolder);
            EnsureFolder("Assets/Editor/PortableRuntimeV2/GlobalAtlasAudit");

            EnsureFolder("Assets/Resources/PortableRuntimeV2/CombinedModels");

            Shader atlasShader = Shader.Find(PortableRuntimeV2CombinedModelsAtlasRules.AtlasShaderName);
            if (atlasShader == null || !atlasShader.isSupported)
                throw new InvalidOperationException("The production CombinedModels atlas shader is missing or unsupported.");

            List<string> createdAssetPaths = new List<string>();
            string stagedCatalogPath = null;
            string backupCatalogPath = null;
            string stagedAuditManifestPath = null;
            bool auditManifestCreated = false;

            bool previousCatalogMoved = false;
            bool candidateCatalogMoved = false;
            bool published = false;
            try
            {
                List<PortableRuntimeV2CombinedModelsAtlasCatalog.Page> cookedPages =
                    new List<PortableRuntimeV2CombinedModelsAtlasCatalog.Page>();
                List<PortableRuntimeV2CombinedModelsAtlasCatalog.Entry> cookedEntries =
                    new List<PortableRuntimeV2CombinedModelsAtlasCatalog.Entry>();
                HashSet<string> emittedIdentityKeys =
                    new HashSet<string>(StringComparer.Ordinal);

                PersistPages(
                    packedPages,
                    pageFolder,
                    materialFolder,
                    atlasShader,
                    identities,
                    createdAssetPaths,
                    cookedPages,
                    cookedEntries,
                    emittedIdentityKeys);

                ValidateFixedRectangleIdentityClosure(identities, emittedIdentityKeys);

                string coverage = BuildWeightedCoverageSummary(
                    census,
                    identities,
                    emittedIdentityKeys,
                    failureByIdentity);
                string auditManifest = BuildAuditManifest(
                    census,
                    identities,
                    emittedIdentityKeys,
                    failureByIdentity,
                    cookedEntries,
                    generationHash,
                    generationFolder,
                    coverage);
                auditManifestCreated = PersistAuditManifest(
                    auditManifestPath,
                    auditManifest,
                    out stagedAuditManifestPath);


                PortableRuntimeV2CombinedModelsAtlasCatalog candidateCatalog =
                    ScriptableObject.CreateInstance<PortableRuntimeV2CombinedModelsAtlasCatalog>();
                candidateCatalog.name = "CombinedModelsAtlasCatalog";
                candidateCatalog.SetCookedData(
                    MaxAtlasDimension,
                    cookedPages.ToArray(),
                    cookedEntries.ToArray());
                string validationError;
                if (!candidateCatalog.ValidateCatalog(out validationError))
                {
                    UnityEngine.Object.DestroyImmediate(candidateCatalog);
                    throw new InvalidOperationException("Candidate catalog validation failed: " + validationError);
                }

                stagedCatalogPath = AssetDatabase.GenerateUniqueAssetPath(
                    StagingFolder + "/CombinedModelsAtlasCandidate.asset");
                AssetDatabase.CreateAsset(candidateCatalog, stagedCatalogPath);
                EditorUtility.SetDirty(candidateCatalog);
                AssetDatabase.SaveAssets();
                AssetDatabase.ImportAsset(
                    stagedCatalogPath,
                    ImportAssetOptions.ForceSynchronousImport);
                candidateCatalog =
                    AssetDatabase.LoadAssetAtPath<PortableRuntimeV2CombinedModelsAtlasCatalog>(
                        stagedCatalogPath);
                if (candidateCatalog == null || !candidateCatalog.ValidateCatalog(out validationError))
                    throw new InvalidOperationException("Serialized candidate catalog failed validation: " + validationError);

                UnityEngine.Object existingAtCatalogPath =
                    AssetDatabase.LoadMainAssetAtPath(CatalogAssetPath);
                if (existingAtCatalogPath != null &&
                    !(existingAtCatalogPath is PortableRuntimeV2CombinedModelsAtlasCatalog))
                    throw new InvalidOperationException("The canonical catalog path contains a different asset type.");

                if (existingAtCatalogPath != null)
                {
                    backupCatalogPath = AssetDatabase.GenerateUniqueAssetPath(
                        StagingFolder + "/PreviousCombinedModelsAtlasCatalog.asset");
                    string backupError = AssetDatabase.MoveAsset(CatalogAssetPath, backupCatalogPath);
                    if (!string.IsNullOrEmpty(backupError))
                        throw new InvalidOperationException("Could not preserve the previous catalog: " + backupError);
                    previousCatalogMoved = true;
                }

                string publishError = AssetDatabase.MoveAsset(stagedCatalogPath, CatalogAssetPath);
                if (!string.IsNullOrEmpty(publishError))
                    throw new InvalidOperationException("Could not publish the validated catalog: " + publishError);
                candidateCatalogMoved = true;
                stagedCatalogPath = null;

                AssetDatabase.ImportAsset(
                    CatalogAssetPath,
                    ImportAssetOptions.ForceSynchronousImport);
                PortableRuntimeV2CombinedModelsAtlasCatalog publishedCatalog =
                    AssetDatabase.LoadAssetAtPath<PortableRuntimeV2CombinedModelsAtlasCatalog>(
                        CatalogAssetPath);
                if (publishedCatalog == null || !publishedCatalog.ValidateCatalog(out validationError) ||
                    publishedCatalog.PageCount != cookedPages.Count ||
                    publishedCatalog.EntryCount != cookedEntries.Count)
                    throw new InvalidOperationException("Published catalog did not pass its post-import validation: " + validationError);

                AssetDatabase.SaveAssets();
                PortableRuntimeV2CombinedModelsAtlasTarget.ReloadCatalogAndRefreshTargets();
                published = true;

                if (previousCatalogMoved && !AssetDatabase.DeleteAsset(backupCatalogPath))
                    Debug.LogWarning("[Global CombinedModels Atlas] Previous catalog backup remains at " + backupCatalogPath);

                DeletePreviousOwnedGenerations(generationFolder);

                long contentTexels;
                long paddedTexels;
                long allocatedTexels;
                long rawMipBytes;
                long etc2RgbBytes;
                long etc2RgbaBytes;
                GetPageStorageTotals(
                    packedPages,
                    out contentTexels,
                    out paddedTexels,
                    out allocatedTexels,
                    out rawMipBytes,
                    out etc2RgbBytes,
                    out etc2RgbaBytes);
                long serializedBytes = MeasureDirectoryBytes(GlobalCookedFolder) +
                    MeasureFileBytes(CatalogAssetPath) +
                    MeasureFileBytes(CatalogAssetPath + ".meta");

                

                StringBuilder summary = new StringBuilder();
                summary.AppendFormat(
                    CultureInfo.InvariantCulture,
                    "Global cook PASS; census={0}; fixedRectIdentities={1}; catalogEntries={2}; pages={3}; generation=0x{4:X16}",
                    census.CensusIdentityHash,
                    fixedRectIdentityCount,
                    cookedEntries.Count,
                    cookedPages.Count,
                    generationHash);
                summary.AppendLine();
                summary.Append(coverage);
                summary.AppendLine();
                summary.AppendFormat(
                    CultureInfo.InvariantCulture,
                    "Storage bytes: serializedGlobalCook={0}; rawRGBA32MipPayload={1}; ETC2_RGB_estimate={2}; ETC2_RGBA_estimate={3}; contentBaseTexels={4}; paddedRectTexels={5}; allocatedBaseTexels={6}; contentOccupancy={7:P4}; paddedRectOccupancy={8:P4}",
                    serializedBytes,
                    rawMipBytes,
                    etc2RgbBytes,
                    etc2RgbaBytes,
                    contentTexels,
                    paddedTexels,
                    allocatedTexels,
                    allocatedTexels == 0 ? 0d : (double)contentTexels / allocatedTexels,
                    allocatedTexels == 0 ? 0d : (double)paddedTexels / allocatedTexels);
                summary.AppendLine();
                summary.AppendFormat(
                    CultureInfo.InvariantCulture,
                    "Durable audit manifest: {0}; bytes={1}; identityRows={2}; stockSlotRows={3}; sourceReasonRows={4}.",
                    auditManifestPath,
                    MeasureFileBytes(auditManifestPath),
                    identities.Count,
                    census.StockSlotOutcomes.Count,
                    census.SourceReasonHistogram.Count);
                summary.AppendLine();
                
Debug.Log("[Global CombinedModels Atlas] " + summary);
            }
            catch
            {
                if (!published)
                {
                    if (auditManifestCreated)
                        DeleteGeneratedAssetAtPath(auditManifestPath);
                    if (!string.IsNullOrEmpty(stagedAuditManifestPath))
                        DeleteGeneratedAssetAtPath(stagedAuditManifestPath);

                    if (candidateCatalogMoved &&
                        AssetDatabase.LoadMainAssetAtPath(CatalogAssetPath) != null)
                        AssetDatabase.DeleteAsset(CatalogAssetPath);

                    if (previousCatalogMoved && !string.IsNullOrEmpty(backupCatalogPath) &&
                        AssetDatabase.LoadMainAssetAtPath(backupCatalogPath) != null)
                    {
                        string restoreError = AssetDatabase.MoveAsset(backupCatalogPath, CatalogAssetPath);
                        if (!string.IsNullOrEmpty(restoreError))
                            Debug.LogError("[Global CombinedModels Atlas] Previous catalog rollback failed: " + restoreError);
                        else
                            AssetDatabase.ImportAsset(
                                CatalogAssetPath,
                                ImportAssetOptions.ForceSynchronousImport);
                    }

                    if (!string.IsNullOrEmpty(stagedCatalogPath) &&
                        AssetDatabase.LoadMainAssetAtPath(stagedCatalogPath) != null)
                        AssetDatabase.DeleteAsset(stagedCatalogPath);

                    for (int i = createdAssetPaths.Count - 1; i >= 0; i--)
                        AssetDatabase.DeleteAsset(createdAssetPaths[i]);
                    AssetDatabase.SaveAssets();
                }
                throw;
            }
        }

        private static string FormatFailureHistogram(Dictionary<string, string> failureByIdentity)
        {
            Dictionary<string, int> counts = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (KeyValuePair<string, string> item in failureByIdentity)
            {
                int count;
                counts.TryGetValue(item.Value ?? "UNCLASSIFIED", out count);
                counts[item.Value ?? "UNCLASSIFIED"] = count + 1;
            }
            List<string> reasons = new List<string>(counts.Keys);
            reasons.Sort(StringComparer.Ordinal);
            List<string> parts = new List<string>(reasons.Count);
            for (int i = 0; i < reasons.Count; i++)
                parts.Add(reasons[i] + "=" + counts[reasons[i]].ToString(CultureInfo.InvariantCulture));
            return string.Join(",", parts.ToArray());
        }

        private static string BuildAuditManifest(
            PortableRuntimeV2StageDR2CResult census,
            Dictionary<string, PortableRuntimeV2StageDR2CIdentity> identities,
            HashSet<string> emittedIdentityKeys,
            Dictionary<string, string> failureByIdentity,
            List<PortableRuntimeV2CombinedModelsAtlasCatalog.Entry> cookedEntries,
            ulong generationHash,
            string generationFolder,
            string coverageSummary)
        {
            if (census == null || identities == null || emittedIdentityKeys == null ||
                failureByIdentity == null || cookedEntries == null)
                throw new InvalidOperationException("The global atlas audit inputs are incomplete.");

            Dictionary<string, PortableRuntimeV2CombinedModelsAtlasCatalog.Entry> entryByIdentity =
                new Dictionary<string, PortableRuntimeV2CombinedModelsAtlasCatalog.Entry>(
                    StringComparer.Ordinal);
            for (int i = 0; i < cookedEntries.Count; i++)
            {
                PortableRuntimeV2CombinedModelsAtlasCatalog.Entry entry = cookedEntries[i];
                string key = PortableRuntimeV2StageDR2CRules.BuildEffectiveKey(
                    entry.TextureArchive,
                    entry.TextureRecord,
                    entry.Frame);
                if (!emittedIdentityKeys.Contains(key) || entryByIdentity.ContainsKey(key))
                    throw new InvalidOperationException(
                        "The cooked page/rect audit join is missing an emitted identity or contains a duplicate: " +
                        key);
                entryByIdentity.Add(key, entry);
            }
            if (entryByIdentity.Count != emittedIdentityKeys.Count)
                throw new InvalidOperationException(
                    "The cooked catalog entries do not exactly join to emitted census identities.");

            StringBuilder manifest = new StringBuilder(
                Math.Max(4096, census.StockSlotOutcomes.Count * 160));
            long locationBlockRows = 0;
            for (int i = 0; i < census.Locations.Count; i++)
                locationBlockRows += census.Locations[i].BlockPlacements.Count;
            AppendTsvRow(manifest, "meta", "schemaVersion", "2");
            AppendTsvRow(manifest, "meta", "censusIdentityHash", census.CensusIdentityHash ?? string.Empty);
            AppendTsvRow(
                manifest,
                "meta",
                "generationHash",
                string.Format(CultureInfo.InvariantCulture, "0x{0:X16}", generationHash));
            AppendTsvRow(manifest, "meta", "generationFolder", generationFolder ?? string.Empty);
            AppendTsvRow(manifest, "meta", "catalogAsset", CatalogAssetPath);
            AppendTsvRow(manifest, "meta", "coverageSummary", coverageSummary ?? string.Empty);
            AppendTsvRow(
                manifest,
                "meta",
                "rowCounts",
                "identities=" + identities.Count.ToString(CultureInfo.InvariantCulture) +
                ";stockSlots=" + census.StockSlotOutcomes.Count.ToString(CultureInfo.InvariantCulture) +
                ";sourceReasons=" + census.SourceReasonHistogram.Count.ToString(CultureInfo.InvariantCulture) +
                ";locationBlockRows=" + locationBlockRows.ToString(CultureInfo.InvariantCulture));

            AppendTsvRow(
                manifest,
                "identity",
                "identityKey",
                "textureArchive",
                "textureRecord",
                "frame",
                "width",
                "height",
                "mipmapCount",
                "fixedRectExact",
                "disposition",
                "reason",
                "detail",
                "pageIndex",
                "rectX",
                "rectY",
                "rectWidth",
                "rectHeight",
                "sourceContentHash",
                "wrapMode",
                "filterMode",
                "alphaClass",
                "isSrgb");

            List<string> identityKeys = new List<string>(identities.Keys);
            identityKeys.Sort(StringComparer.Ordinal);
            for (int i = 0; i < identityKeys.Count; i++)
            {
                string key = identityKeys[i];
                PortableRuntimeV2StageDR2CIdentity identity = identities[key];
                if (identity == null)
                    throw new InvalidOperationException(
                        "The global atlas audit contains a null census identity: " + key);

                bool emitted = emittedIdentityKeys.Contains(key);
                PortableRuntimeV2CombinedModelsAtlasCatalog.Entry entry = default(
                    PortableRuntimeV2CombinedModelsAtlasCatalog.Entry);
                if (emitted && !entryByIdentity.TryGetValue(key, out entry))
                    throw new InvalidOperationException(
                        "An emitted identity has no page/rect audit row: " + key);
                if (identity.FixedRectExact != emitted)
                    throw new InvalidOperationException(
                        "Fixed-rectangle identity closure changed while building the audit manifest: " + key);

                string disposition;
                string reason;
                string detail = identity.FirstMismatch ?? string.Empty;
                if (emitted)
                {
                    disposition = "ATLAS";
                    reason = string.Empty;
                }
                else if (IsNativeNpotIdentity(identity, census.NpotCapabilitySufficient))
                {
                    disposition = "NATIVE_NPOT";
                    reason = "NATIVE_NPOT_CONTRACT_CANDIDATE";
                }
                else
                {
                    disposition = "LEGACY_FALLBACK";
                    if (!failureByIdentity.TryGetValue(key, out reason) ||
                        string.IsNullOrEmpty(reason))
                        reason = "CENSUS_FIXED_RECT_REJECTED";
                }

                AppendTsvRow(
                    manifest,
                    "identity",
                    key,
                    identity.TextureArchive.ToString(CultureInfo.InvariantCulture),
                    identity.TextureRecord.ToString(CultureInfo.InvariantCulture),
                    identity.Frame.ToString(CultureInfo.InvariantCulture),
                    identity.Width.ToString(CultureInfo.InvariantCulture),
                    identity.Height.ToString(CultureInfo.InvariantCulture),
                    identity.MipmapCount.ToString(CultureInfo.InvariantCulture),
                    identity.FixedRectExact.ToString(),
                    disposition,
                    reason,
                    detail,
                    emitted ? entry.PageIndex.ToString(CultureInfo.InvariantCulture) : "-1",
                    emitted ? entry.SamplingRect.x.ToString("R", CultureInfo.InvariantCulture) : string.Empty,
                    emitted ? entry.SamplingRect.y.ToString("R", CultureInfo.InvariantCulture) : string.Empty,
                    emitted ? entry.SamplingRect.width.ToString("R", CultureInfo.InvariantCulture) : string.Empty,
                    emitted ? entry.SamplingRect.height.ToString("R", CultureInfo.InvariantCulture) : string.Empty,
                    string.Format(CultureInfo.InvariantCulture, "0x{0:X16}", identity.ContentHash),
                    identity.WrapMode ?? string.Empty,
                    identity.FilterMode ?? string.Empty,
                    identity.AlphaClass ?? string.Empty,
                    identity.IsSrgb.ToString());
            }

            AppendTsvRow(
                manifest,
                "stockSlot",
                "climate",
                "season",
                "blockName",
                "stockMaterialKey",
                "effectiveIdentityKey",
                "censusOutcome",
                "disposition",
                "reason",
                "slotPlacementReferences",
                "sourceUnitPlacementReferences",
                "triangleReferences",
                "pageIndex",
                "rectX",
                "rectY",
                "rectWidth",
                "rectHeight");
            for (int i = 0; i < census.StockSlotOutcomes.Count; i++)
            {
                PortableRuntimeV2StageDR2CStockSlotOutcomeRow row =
                    census.StockSlotOutcomes[i];
                if (row == null || string.IsNullOrEmpty(row.Outcome))
                    throw new InvalidOperationException(
                        "The global atlas audit contains an unclassified stock-slot row.");

                PortableRuntimeV2StageDR2CIdentity identity;
                bool candidate = !string.IsNullOrEmpty(row.EffectiveIdentityKey) &&
                    identities.TryGetValue(row.EffectiveIdentityKey, out identity) &&
                    identity != null && identity.FixedRectExact;
                bool emitted = candidate && emittedIdentityKeys.Contains(row.EffectiveIdentityKey);
                PortableRuntimeV2CombinedModelsAtlasCatalog.Entry entry = default(
                    PortableRuntimeV2CombinedModelsAtlasCatalog.Entry);
                if (emitted && !entryByIdentity.TryGetValue(row.EffectiveIdentityKey, out entry))
                    throw new InvalidOperationException(
                        "An atlas-backed stock slot has no page/rect audit join: " +
                        row.EffectiveIdentityKey);

                bool native = !candidate && string.Equals(
                    row.Outcome,
                    "NATIVE_NPOT_CONTRACT_CANDIDATE",
                    StringComparison.Ordinal);
                string disposition = emitted
                    ? "ATLAS"
                    : native ? "NATIVE_NPOT" : "LEGACY_FALLBACK";
                string reason = string.Empty;
                if (!emitted)
                {
                    reason = row.Outcome;
                    if (candidate)
                    {
                        string identityFailure;
                        reason = failureByIdentity.TryGetValue(
                            row.EffectiveIdentityKey,
                            out identityFailure)
                            ? identityFailure
                            : "GLOBAL_CATALOG_ENTRY_NOT_EMITTED";
                    }
                    if (string.IsNullOrEmpty(reason))
                        throw new InvalidOperationException(
                            "A stock-slot row has no explicit native or legacy disposition reason.");
                }

                AppendTsvRow(
                    manifest,
                    "stockSlot",
                    row.Climate ?? string.Empty,
                    row.Season ?? string.Empty,
                    row.BlockName ?? string.Empty,
                    row.StockMaterialKey.ToString(CultureInfo.InvariantCulture),
                    row.EffectiveIdentityKey ?? string.Empty,
                    row.Outcome,
                    disposition,
                    reason,
                    row.SlotPlacementReferences.ToString(CultureInfo.InvariantCulture),
                    row.SourceUnitPlacementReferences.ToString(CultureInfo.InvariantCulture),
                    row.TriangleReferences.ToString(CultureInfo.InvariantCulture),
                    emitted ? entry.PageIndex.ToString(CultureInfo.InvariantCulture) : "-1",
                    emitted ? entry.SamplingRect.x.ToString("R", CultureInfo.InvariantCulture) : string.Empty,
                    emitted ? entry.SamplingRect.y.ToString("R", CultureInfo.InvariantCulture) : string.Empty,
                    emitted ? entry.SamplingRect.width.ToString("R", CultureInfo.InvariantCulture) : string.Empty,
                    emitted ? entry.SamplingRect.height.ToString("R", CultureInfo.InvariantCulture) : string.Empty);
            }

            AppendTsvRow(
                manifest,
                "locationBlock",
                "locationKey",
                "regionIndex",
                "locationIndex",
                "mapId",
                "locationName",
                "climate",
                "blockName",
                "placementCount");
            for (int i = 0; i < census.Locations.Count; i++)
            {
                PortableRuntimeV2StageDR2CLocationUse location = census.Locations[i];
                for (int b = 0; b < location.BlockPlacements.Count; b++)
                {
                    PortableRuntimeV2StageDR2CBlockPlacementUse placement = location.BlockPlacements[b];
                    AppendTsvRow(
                        manifest,
                        "locationBlock",
                        location.LocationKey ?? string.Empty,
                        location.RegionIndex.ToString(CultureInfo.InvariantCulture),
                        location.LocationIndex.ToString(CultureInfo.InvariantCulture),
                        location.MapId.ToString(CultureInfo.InvariantCulture),
                        location.LocationName ?? string.Empty,
                        location.Climate ?? string.Empty,
                        placement.BlockName ?? string.Empty,
                        placement.PlacementCount.ToString(CultureInfo.InvariantCulture));
                }
            }

            AppendTsvRow(
                manifest,
                "sourceReason",
                "climate",
                "season",
                "membership",
                "sourceClass",
                "primaryReason",
                "stockBucketOutcome",
                "sourceUnitPlacementReferences",
                "triangleReferences",
                "rmbTemplateCount");
            for (int i = 0; i < census.SourceReasonHistogram.Count; i++)
            {
                PortableRuntimeV2StageDR2CSourceReasonRow row =
                    census.SourceReasonHistogram[i];
                if (row == null || string.IsNullOrEmpty(row.Membership) ||
                    string.IsNullOrEmpty(row.SourceClass) ||
                    string.IsNullOrEmpty(row.PrimaryReason) ||
                    string.IsNullOrEmpty(row.StockBucketOutcome))
                    throw new InvalidOperationException(
                        "The global atlas audit contains an unclassified source-reason row.");

                AppendTsvRow(
                    manifest,
                    "sourceReason",
                    row.Climate ?? string.Empty,
                    row.Season ?? string.Empty,
                    row.Membership,
                    row.SourceClass,
                    row.PrimaryReason,
                    row.StockBucketOutcome,
                    row.SourceUnitPlacementReferences.ToString(CultureInfo.InvariantCulture),
                    row.TriangleReferences.ToString(CultureInfo.InvariantCulture),
                    row.RmbTemplateCount.ToString(CultureInfo.InvariantCulture));
            }

            return manifest.ToString();
        }

        private static bool IsNativeNpotIdentity(
            PortableRuntimeV2StageDR2CIdentity identity,
            bool npotCapabilitySufficient)
        {
            if (identity == null || identity.FixedRectExact || !npotCapabilitySufficient)
                return false;

            TextureWrapMode wrap;
            FilterMode filter;
            return Enum.TryParse(identity.WrapMode, true, out wrap) &&
                Enum.TryParse(identity.FilterMode, true, out filter) &&
                PortableRuntimeV2StageDR2CRules.IsNativeSubmissionExactContract(
                    identity.Width,
                    identity.Height,
                    identity.MipmapCount,
                    wrap,
                    filter,
                    identity.IsSrgb,
                    identity.AlphaClass);
        }

        private static void AppendTsvRow(StringBuilder output, params string[] fields)
        {
            for (int fieldIndex = 0; fieldIndex < fields.Length; fieldIndex++)
            {
                if (fieldIndex > 0)
                    output.Append('\t');

                string value = fields[fieldIndex] ?? string.Empty;
                for (int characterIndex = 0; characterIndex < value.Length; characterIndex++)
                {
                    char character = value[characterIndex];
                    switch (character)
                    {
                        case '\\':
                            output.Append("\\\\");
                            break;
                        case '\t':
                            output.Append("\\t");
                            break;
                        case '\r':
                            output.Append("\\r");
                            break;
                        case '\n':
                            output.Append("\\n");
                            break;
                        default:
                            output.Append(character);
                            break;
                    }
                }
            }
            output.Append('\n');
        }

        private static string BuildAuditManifestPath(
            string censusIdentityHash,
            ulong generationHash)
        {
            string censusToken = (censusIdentityHash ?? string.Empty).Replace("0x", string.Empty);
            if (string.IsNullOrEmpty(censusToken))
                throw new InvalidOperationException("The validated census identity hash is missing.");
            return "Assets/Editor/PortableRuntimeV2/GlobalAtlasAudit/GlobalExteriorAtlasAudit_" +
                censusToken + "_" +
                generationHash.ToString("X16", CultureInfo.InvariantCulture) + ".txt";
        }
private static bool PersistAuditManifest(
            string manifestAssetPath,
            string contents,
            out string stagedAssetPath)
        {
            stagedAssetPath = null;
            string absoluteManifestPath = ResolveAssetPath(manifestAssetPath);
            if (File.Exists(absoluteManifestPath))
            {
                string existing = File.ReadAllText(absoluteManifestPath, new UTF8Encoding(false));
                if (!string.Equals(existing, contents, StringComparison.Ordinal))
                    throw new InvalidOperationException(
                        "An audit manifest already exists for this census/generation key but its contents differ.");

                AssetDatabase.ImportAsset(
                    manifestAssetPath,
                    ImportAssetOptions.ForceSynchronousImport);
                TextAsset existingAsset =
                    AssetDatabase.LoadAssetAtPath<TextAsset>(manifestAssetPath);
                if (existingAsset == null ||
                    !string.Equals(existingAsset.text, contents, StringComparison.Ordinal))
                    throw new InvalidOperationException(
                        "The existing audit manifest did not round-trip through AssetDatabase.");
                return false;
            }

            if (AssetDatabase.LoadMainAssetAtPath(manifestAssetPath) != null)
                throw new InvalidOperationException(
                    "The audit manifest path is occupied by a non-text asset.");

            stagedAssetPath = AssetDatabase.GenerateUniqueAssetPath(
                StagingFolder + "/GlobalAtlasAuditCandidate.txt");
            bool movedToFinalPath = false;
            try
            {
                File.WriteAllText(
                    ResolveAssetPath(stagedAssetPath),
                    contents,
                    new UTF8Encoding(false));
                AssetDatabase.ImportAsset(
                    stagedAssetPath,
                    ImportAssetOptions.ForceSynchronousImport);
                TextAsset stagedAsset =
                    AssetDatabase.LoadAssetAtPath<TextAsset>(stagedAssetPath);
                if (stagedAsset == null ||
                    !string.Equals(stagedAsset.text, contents, StringComparison.Ordinal))
                    throw new InvalidOperationException(
                        "The staged audit manifest did not round-trip through AssetDatabase.");

                string moveError = AssetDatabase.MoveAsset(stagedAssetPath, manifestAssetPath);
                if (!string.IsNullOrEmpty(moveError))
                    throw new InvalidOperationException(
                        "Could not publish the audit manifest: " + moveError);
                stagedAssetPath = null;
                movedToFinalPath = true;

                AssetDatabase.ImportAsset(
                    manifestAssetPath,
                    ImportAssetOptions.ForceSynchronousImport);
                TextAsset publishedAsset =
                    AssetDatabase.LoadAssetAtPath<TextAsset>(manifestAssetPath);
                if (publishedAsset == null ||
                    !string.Equals(publishedAsset.text, contents, StringComparison.Ordinal))
                    throw new InvalidOperationException(
                        "The published audit manifest did not pass its post-import round-trip check.");
                return true;
            }
            catch
            {
                if (movedToFinalPath)
                    DeleteGeneratedAssetAtPath(manifestAssetPath);
                if (!string.IsNullOrEmpty(stagedAssetPath))
                    DeleteGeneratedAssetAtPath(stagedAssetPath);
                stagedAssetPath = null;
                throw;
            }
        }

        private static void DeleteGeneratedAssetAtPath(string assetPath)
        {
            if (string.IsNullOrEmpty(assetPath))
                return;
            if (AssetDatabase.DeleteAsset(assetPath))
                return;

            string absolutePath = ResolveAssetPath(assetPath);
            if (File.Exists(absolutePath))
                File.Delete(absolutePath);
            if (File.Exists(absolutePath + ".meta"))
                File.Delete(absolutePath + ".meta");
        }
private static void ValidateCensus(PortableRuntimeV2StageDR2CResult census)
        {
            if (census == null)
                throw new InvalidOperationException(
                    "No validated D-R2C result is retained in this Editor session; rerun only the existing census command if its result is genuinely absent.");
            if (!census.EnumerationComplete || !census.ClimateClosureComplete ||
                !census.EffectiveIdentityClosureComplete || !census.FixedRectClassificationComplete ||
                !census.FullCorpusOutcomeProjectionComplete ||
                !string.IsNullOrEmpty(census.FailureReason) ||
                census.Identities == null || census.StockSlotOutcomes == null ||
                census.Identities.Count != census.UnionEffectiveIdentityCount)
                throw new InvalidOperationException("The retained D-R2C result is incomplete or internally inconsistent.");
        }

        private static bool TryBuildCandidate(
            DaggerfallUnity dfUnity,
            PortableRuntimeV2StageDR2CIdentity identity,
            Material runtimeCompatibilityMaterial,
            out Candidate candidate,
            out string failure)
        {
            candidate = null;
            failure = null;
            PortableRuntimeV2StageDSourcePixels source;
            string sourceError;
            if (!PortableRuntimeV2StageDSourceAudit.TryLoadOpaqueSource(
                    dfUnity,
                    identity.TextureArchive,
                    identity.TextureRecord,
                    identity.Frame,
                    out source,
                    out sourceError) ||
                source == null || !source.IsValid)
                throw new InvalidOperationException(
                    "A fixed-rectangle census identity no longer decodes as its audited opaque source (" +
                    identity.Key + "): " + (sourceError ?? "invalid decoded source"));

            FilterMode censusFilter;
            TextureWrapMode censusWrap;
            if (!Enum.TryParse(identity.FilterMode, true, out censusFilter) ||
                !Enum.TryParse(identity.WrapMode, true, out censusWrap) ||
                identity.ContentHash == 0 || source.ContentHash != identity.ContentHash ||
                source.Width != identity.Width || source.Height != identity.Height ||
                source.SourceMipCount != identity.MipmapCount ||
                source.SourceFilterMode != censusFilter ||
                source.SourceWrapMode != censusWrap ||
                source.IsSrgb != identity.IsSrgb)
                throw new InvalidOperationException(
                    "Decoded source no longer matches the retained D-R2C identity/hash/sampler metadata: " + identity.Key);

            Material stockMaterial = dfUnity.MaterialReader.GetMaterial(
                identity.TextureArchive,
                identity.TextureRecord,
                identity.Frame);
            Texture2D stockTexture = stockMaterial == null
                ? null
                : stockMaterial.mainTexture as Texture2D;
            if (stockTexture == null)
            {
                failure = "STOCK_MATERIAL_TEXTURE_UNAVAILABLE";
                return false;
            }

            if (stockTexture.width != source.Width || stockTexture.height != source.Height ||
                stockTexture.mipmapCount != source.SourceMipCount ||
                stockTexture.filterMode != source.SourceFilterMode ||
                stockTexture.wrapMode != source.SourceWrapMode)
            {
                failure = "STOCK_MATERIAL_SAMPLER_DIFFERS_FROM_AUDITED_SOURCE";
                return false;
            }

            if (stockTexture.isReadable)
            {
                ulong materialTextureHash;
                try
                {
                    materialTextureHash = PortableRuntimeV2StageDHash.HashPixels(
                        stockTexture.width,
                        stockTexture.height,
                        stockTexture.GetPixels32());
                }
                catch
                {
                    failure = "STOCK_MATERIAL_TEXTURE_HASH_UNAVAILABLE";
                    return false;
                }
                if (materialTextureHash != source.ContentHash)
                {
                    failure = "STOCK_MATERIAL_TEXTURE_CONTENT_DIFFERS_FROM_CENSUS";
                    return false;
                }
            }

            string stockShaderName = stockMaterial.shader == null
                ? string.Empty
                : stockMaterial.shader.name;
            if (stockShaderName != MaterialReader._DaggerfallDefaultShaderName &&
                stockShaderName != PortableRuntimeV2RK3326Profile.StaticShaderName)
            {
                failure = "STOCK_SHADER_NOT_TRANSLATABLE_TO_RK3326_STATIC";
                return false;
            }

            if (!stockMaterial.HasProperty("_MainTex") ||
                !stockMaterial.HasProperty("_Color") ||
                stockMaterial.mainTexture != stockTexture ||
                stockMaterial.renderQueue != PortableRuntimeV2CombinedModelsAtlasRules.AtlasOpaqueRenderQueue ||
                stockMaterial.GetTag("RenderType", false) != "Opaque")
            {
                failure = "STOCK_MATERIAL_NOT_ORDINARY_OPAQUE";
                return false;
            }

            if (stockMaterial.IsKeywordEnabled("_EMISSION") ||
                stockMaterial.IsKeywordEnabled("_NORMALMAP") ||
                stockMaterial.IsKeywordEnabled("_PARALLAXMAP") ||
                stockMaterial.IsKeywordEnabled("_METALLICGLOSSMAP"))
            {
                failure = "STOCK_MATERIAL_FEATURE_UNSUPPORTED_BY_ATLAS";
                return false;
            }

            Color stockColor = stockMaterial.GetColor("_Color");
            if (!IsWhiteColor(stockColor))
            {
                failure = "STOCK_MATERIAL_TINT_UNSUPPORTED_BY_ATLAS";
                return false;
            }

            if (runtimeCompatibilityMaterial == null ||
                runtimeCompatibilityMaterial.shader == null ||
                runtimeCompatibilityMaterial.shader.name != PortableRuntimeV2RK3326Profile.StaticShaderName)
            {
                failure = "GLOBAL_TARGET_STATIC_SHADER_UNAVAILABLE";
                return false;
            }
            runtimeCompatibilityMaterial.SetTexture("_MainTex", stockTexture);
            runtimeCompatibilityMaterial.SetColor("_Color", stockColor);
            runtimeCompatibilityMaterial.renderQueue = stockMaterial.renderQueue;

            ulong compatibilityHash;
            if (!PortableRuntimeV2CombinedModelsAtlasRules.TryComputeCompatibilityHash(
                    runtimeCompatibilityMaterial,
                    stockTexture,
                    out compatibilityHash))
            {
                failure = "RUNTIME_STOCK_MATERIAL_COMPATIBILITY_REJECTED";
                return false;
            }

            candidate = new Candidate
            {
                IdentityKey = identity.Key,
                CensusIdentity = identity,
                Source = source,
                CompatibilityHash = compatibilityHash,
                AnisoLevel = stockTexture.anisoLevel,
            };
            return true;
        }

private static bool IsWhiteColor(Color color)
        {
            const float tolerance = 0.0001f;
            return Mathf.Abs(color.r - 1f) <= tolerance &&
                Mathf.Abs(color.g - 1f) <= tolerance &&
                Mathf.Abs(color.b - 1f) <= tolerance &&
                Mathf.Abs(color.a - 1f) <= tolerance;
        }


        private static void PackGroup(
            List<Candidate> group,
            int start,
            int count,
            ulong compatibilityHash,
            List<PackedPage> packedPages,
            Dictionary<string, string> failureByIdentity)
        {
            if (count <= 0)
                return;

            FilterMode filterMode = group[start].Source.SourceFilterMode;
            bool isSrgb = group[start].Source.IsSrgb;
            int anisoLevel = group[start].AnisoLevel;
            List<PortableRuntimeV2StageDSourcePixels> sources =
                new List<PortableRuntimeV2StageDSourcePixels>(count);
            for (int i = start; i < start + count; i++)
            {
                Candidate candidate = group[i];
                if (candidate.CompatibilityHash != compatibilityHash ||
                    candidate.Source.SourceFilterMode != filterMode ||
                    candidate.Source.IsSrgb != isSrgb ||
                    candidate.AnisoLevel != anisoLevel)
                    throw new InvalidOperationException("A compatibility group contains different sampler settings.");
                sources.Add(candidate.Source);
            }

            PortableRuntimeV2StageDAtlasBuildData build;
            string error;
            PortableRuntimeV2StageDAtlasSettings settings =
                new PortableRuntimeV2StageDAtlasSettings
                {
                    MaxAtlasDimension = MaxAtlasDimension,
                    Gutter = Gutter,
                    FilterMode = filterMode,
                    IsSrgb = isSrgb,
                };
            if (PortableRuntimeV2StageDAtlasPacker.TryBuild(
                    sources,
                    settings,
                    out build,
                    out error))
            {
                packedPages.Add(new PackedPage
                {
                    CompatibilityHash = compatibilityHash,
                    AnisoLevel = anisoLevel,
                    Build = build,
                });
                return;
            }

            if (count == 1)
            {
                failureByIdentity[group[start].IdentityKey] = "ATLAS_PAGE_BOUND_REJECTED";
                return;
            }

            int firstHalf = count / 2;
            PackGroup(group, start, firstHalf, compatibilityHash, packedPages, failureByIdentity);
            PackGroup(
                group,
                start + firstHalf,
                count - firstHalf,
                compatibilityHash,
                packedPages,
                failureByIdentity);
        }

        private static void ValidateFixedRectangleIdentityClosure(
            Dictionary<string, PortableRuntimeV2StageDR2CIdentity> identities,
            HashSet<string> emittedIdentityKeys)
        {
            int expectedCount = 0;
            List<string> missing = new List<string>();
            foreach (KeyValuePair<string, PortableRuntimeV2StageDR2CIdentity> pair in identities)
            {
                if (pair.Value == null || !pair.Value.FixedRectExact)
                    continue;

                expectedCount++;
                if (!emittedIdentityKeys.Contains(pair.Key))
                    missing.Add(pair.Key);
            }

            List<string> unexpected = new List<string>();
            foreach (string key in emittedIdentityKeys)
            {
                PortableRuntimeV2StageDR2CIdentity identity;
                if (!identities.TryGetValue(key, out identity) ||
                    identity == null || !identity.FixedRectExact)
                    unexpected.Add(key);
            }

            if (expectedCount != emittedIdentityKeys.Count ||
                missing.Count != 0 || unexpected.Count != 0)
                throw new InvalidOperationException(
                    "Global atlas FixedRectExact closure failed: expected=" +
                    expectedCount + ", emitted=" + emittedIdentityKeys.Count +
                    ", missing=[" + string.Join(", ", missing) +
                    "] unexpected=[" + string.Join(", ", unexpected) + "]");
        }

        private static void PersistPages(
            List<PackedPage> packedPages,
            string pageFolder,
            string materialFolder,
            Shader atlasShader,
            Dictionary<string, PortableRuntimeV2StageDR2CIdentity> identities,
            List<string> createdAssetPaths,
            List<PortableRuntimeV2CombinedModelsAtlasCatalog.Page> cookedPages,
            List<PortableRuntimeV2CombinedModelsAtlasCatalog.Entry> cookedEntries,
            HashSet<string> emittedIdentityKeys)
        {
            for (int packedIndex = 0; packedIndex < packedPages.Count; packedIndex++)
            {
                PackedPage packed = packedPages[packedIndex];
                PortableRuntimeV2StageDAtlasBuildData build = packed.Build;
                if (build == null || build.Manifest == null ||
                    build.Manifest.Entries == null || build.Manifest.Entries.Length == 0 ||
                    build.Manifest.CanonicalAtlasHash == 0)
                    throw new InvalidOperationException("The production packer returned an invalid global page.");

                string pageName = string.Format(
                    CultureInfo.InvariantCulture,
                    "GlobalAtlasPage_{0:X16}_{1:X16}",
                    packed.CompatibilityHash,
                    build.Manifest.CanonicalAtlasHash);
                string texturePath = pageFolder + "/" + pageName + ".asset";
                string materialPath = materialFolder + "/" + pageName + ".mat";

                Texture2D generatedTexture = build.CreateTexture(pageName);
                generatedTexture.anisoLevel = packed.AnisoLevel;
                Texture2D persistedTexture;
                if (!TryPersistTexture(
                        texturePath,
                        generatedTexture,
                        out persistedTexture,
                        createdAssetPaths))
                    throw new InvalidOperationException("Global atlas page texture did not round-trip: " + texturePath);

                Material persistedMaterial;
                if (!TryPersistMaterial(
                        materialPath,
                        pageName,
                        atlasShader,
                        persistedTexture,
                        out persistedMaterial,
                        createdAssetPaths))
                    throw new InvalidOperationException("Global atlas page material did not round-trip: " + materialPath);

                int pageIndex = cookedPages.Count;
                cookedPages.Add(new PortableRuntimeV2CombinedModelsAtlasCatalog.Page
                {
                    Texture = persistedTexture,
                    Material = persistedMaterial,
                    CompatibilityHash = packed.CompatibilityHash,
                    AtlasHash = build.Manifest.CanonicalAtlasHash,
                });

                for (int entryIndex = 0; entryIndex < build.Manifest.Entries.Length; entryIndex++)
                {
                    PortableRuntimeV2StageDAtlasEntry sourceEntry =
                        build.Manifest.Entries[entryIndex];
                    string identityKey = PortableRuntimeV2StageDR2CRules.BuildEffectiveKey(
                        sourceEntry.Source.TextureArchive,
                        sourceEntry.Source.TextureRecord,
                        sourceEntry.Source.Frame);
                    PortableRuntimeV2StageDR2CIdentity censusIdentity;
                    if (!identities.TryGetValue(identityKey, out censusIdentity) ||
                        !censusIdentity.FixedRectExact ||
                        censusIdentity.ContentHash != sourceEntry.SourceContentHash ||
                        !emittedIdentityKeys.Add(identityKey))
                        throw new InvalidOperationException(
                            "A global page entry has missing, mismatched, or duplicate census ownership: " + identityKey);

                    cookedEntries.Add(new PortableRuntimeV2CombinedModelsAtlasCatalog.Entry
                    {
                        TextureArchive = sourceEntry.Source.TextureArchive,
                        TextureRecord = sourceEntry.Source.TextureRecord,
                        Frame = sourceEntry.Source.Frame,
                        EffectiveVariantHash =
                            PortableRuntimeV2CombinedModelsAtlasRules.ComputeEffectiveVariantHash(
                                sourceEntry.Source.TextureArchive,
                                sourceEntry.Source.TextureRecord,
                                sourceEntry.Source.Frame),
                        SourceContentHash = sourceEntry.SourceContentHash,
                        SourceWidth = sourceEntry.SourceWidth,
                        SourceHeight = sourceEntry.SourceHeight,
                        PageIndex = pageIndex,
                        SamplingRect = sourceEntry.NormalizedSamplingRect,
                        CompatibilityHash = packed.CompatibilityHash,
                    });
                }
            }
        }

        private static bool TryPersistTexture(
            string assetPath,
            Texture2D generated,
            out Texture2D persisted,
            List<string> createdAssetPaths)
        {
            persisted = null;
            Texture2D existing = AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
            if (existing != null)
            {
                bool matches = TextureMatchesAllMips(existing, generated);
                UnityEngine.Object.DestroyImmediate(generated);
                if (!matches)
                    return false;
                persisted = existing;
                return true;
            }
            if (AssetDatabase.LoadMainAssetAtPath(assetPath) != null)
            {
                UnityEngine.Object.DestroyImmediate(generated);
                return false;
            }

            generated.name = Path.GetFileNameWithoutExtension(assetPath);
            try
            {
                AssetDatabase.CreateAsset(generated, assetPath);
            }
            catch
            {
                UnityEngine.Object.DestroyImmediate(generated);
                throw;
            }
            createdAssetPaths.Add(assetPath);
            persisted = generated;
            return true;
        }

        private static bool TextureMatchesAllMips(Texture2D existing, Texture2D generated)
        {
            if (existing == null || generated == null ||
                !existing.isReadable ||
                existing.width != generated.width ||
                existing.height != generated.height ||
                existing.format != generated.format ||
                existing.mipmapCount != generated.mipmapCount ||
                existing.filterMode != generated.filterMode ||
                existing.wrapMode != generated.wrapMode ||
                existing.anisoLevel != generated.anisoLevel)
                return false;

            try
            {
                for (int mip = 0; mip < existing.mipmapCount; mip++)
                {
                    int width = Math.Max(1, existing.width >> mip);
                    int height = Math.Max(1, existing.height >> mip);
                    if (PortableRuntimeV2StageDHash.HashPixels(
                            width,
                            height,
                            existing.GetPixels32(mip)) !=
                        PortableRuntimeV2StageDHash.HashPixels(
                            width,
                            height,
                            generated.GetPixels32(mip)))
                        return false;
                }
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static bool TryPersistMaterial(
            string assetPath,
            string assetName,
            Shader shader,
            Texture2D atlasTexture,
            out Material persisted,
            List<string> createdAssetPaths)
        {
            persisted = null;
            Material existing = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            if (existing != null)
            {
                if (existing.shader != shader ||
                    !existing.HasProperty("_AtlasTex") ||
                    existing.GetTexture("_AtlasTex") != atlasTexture ||
                    existing.renderQueue != PortableRuntimeV2CombinedModelsAtlasRules.AtlasOpaqueRenderQueue)
                    return false;
                persisted = existing;
                return true;
            }
            if (AssetDatabase.LoadMainAssetAtPath(assetPath) != null)
                return false;

            Material material = new Material(shader);
            material.name = assetName;
            material.SetTexture("_AtlasTex", atlasTexture);
            material.renderQueue = PortableRuntimeV2CombinedModelsAtlasRules.AtlasOpaqueRenderQueue;
            try
            {
                AssetDatabase.CreateAsset(material, assetPath);
            }
            catch
            {
                UnityEngine.Object.DestroyImmediate(material);
                throw;
            }
            createdAssetPaths.Add(assetPath);
            persisted = material;
            return true;
        }

        private static void GetPageStorageTotals(
            List<PackedPage> packedPages,
            out long contentTexels,
            out long paddedTexels,
            out long allocatedTexels,
            out long rawMipBytes,
            out long etc2RgbBytes,
            out long etc2RgbaBytes)
        {
            contentTexels = 0;
            paddedTexels = 0;
            allocatedTexels = 0;
            rawMipBytes = 0;
            etc2RgbBytes = 0;
            etc2RgbaBytes = 0;
            for (int p = 0; p < packedPages.Count; p++)
            {
                PortableRuntimeV2StageDAtlasBuildData build = packedPages[p].Build;
                allocatedTexels += (long)build.Manifest.Width * build.Manifest.Height;
                for (int e = 0; e < build.Manifest.Entries.Length; e++)
                {
                    PortableRuntimeV2StageDAtlasEntry entry = build.Manifest.Entries[e];
                    contentTexels += (long)entry.ContentWidth * entry.ContentHeight;
                    paddedTexels += (long)entry.PaddedWidth * entry.PaddedHeight;
                }
                for (int mip = 0; mip < build.MipPixels.Length; mip++)
                {
                    int width = build.MipWidths[mip];
                    int height = build.MipHeights[mip];
                    rawMipBytes += (long)build.MipPixels[mip].Length * 4;
                    long blocks = (long)Math.Max(1, (width + 3) / 4) *
                        Math.Max(1, (height + 3) / 4);
                    etc2RgbBytes += blocks * 8;
                    etc2RgbaBytes += blocks * 16;
                }
            }
        }

private static string BuildWeightedCoverageSummary(
            PortableRuntimeV2StageDR2CResult census,
            Dictionary<string, PortableRuntimeV2StageDR2CIdentity> identities,
            HashSet<string> emittedIdentityKeys,
            Dictionary<string, string> failureByIdentity)
        {
            if (census == null || census.StockSlotOutcomes == null ||
                census.SourceReasonHistogram == null)
                throw new InvalidOperationException("The retained D-R2C outcome rows are incomplete.");

            long totalSlots = 0;
            long totalUnits = 0;
            long totalTriangles = 0;
            long candidateSlots = 0;
            long candidateUnits = 0;
            long mappedSlots = 0;
            long mappedUnits = 0;
            long mappedTriangles = 0;
            long nativeSlots = 0;
            long nativeUnits = 0;
            long nativeTriangles = 0;
            long legacySlots = 0;
            long legacyUnits = 0;
            long legacyTriangles = 0;
            long allSourceUnits = 0;
            long allSourceTriangles = 0;
            long bucketSourceUnits = 0;
            long bucketSourceTriangles = 0;
            long unmappedSourceUnits = 0;
            long unmappedSourceTriangles = 0;
            long standaloneSourceUnits = 0;
            long standaloneSourceTriangles = 0;
            Dictionary<string, WeightedTotals> fallback =
                new Dictionary<string, WeightedTotals>(StringComparer.Ordinal);

            for (int i = 0; i < census.StockSlotOutcomes.Count; i++)
            {
                PortableRuntimeV2StageDR2CStockSlotOutcomeRow row =
                    census.StockSlotOutcomes[i];
                if (row == null || row.SlotPlacementReferences < 0 ||
                    row.SourceUnitPlacementReferences < 0 || row.TriangleReferences < 0 ||
                    string.IsNullOrEmpty(row.Outcome))
                    throw new InvalidOperationException(
                        "The retained stock-slot projection contains an invalid or unclassified row.");

                totalSlots += row.SlotPlacementReferences;
                totalUnits += row.SourceUnitPlacementReferences;
                totalTriangles += row.TriangleReferences;
                PortableRuntimeV2StageDR2CIdentity identity;
                bool candidate = !string.IsNullOrEmpty(row.EffectiveIdentityKey) &&
                    identities.TryGetValue(row.EffectiveIdentityKey, out identity) &&
                    identity != null && identity.FixedRectExact;
                if (candidate)
                {
                    candidateSlots += row.SlotPlacementReferences;
                    candidateUnits += row.SourceUnitPlacementReferences;
                }

                if (candidate && emittedIdentityKeys.Contains(row.EffectiveIdentityKey))
                {
                    mappedSlots += row.SlotPlacementReferences;
                    mappedUnits += row.SourceUnitPlacementReferences;
                    mappedTriangles += row.TriangleReferences;
                    continue;
                }

                if (!candidate &&
                    string.Equals(
                        row.Outcome,
                        "NATIVE_NPOT_CONTRACT_CANDIDATE",
                        StringComparison.Ordinal))
                {
                    nativeSlots += row.SlotPlacementReferences;
                    nativeUnits += row.SourceUnitPlacementReferences;
                    nativeTriangles += row.TriangleReferences;
                    continue;
                }

                string reason = row.Outcome;
                if (candidate)
                {
                    string identityFailure;
                    reason = failureByIdentity.TryGetValue(row.EffectiveIdentityKey, out identityFailure)
                        ? identityFailure
                        : "GLOBAL_CATALOG_ENTRY_NOT_EMITTED";
                }
                if (string.IsNullOrEmpty(reason))
                    throw new InvalidOperationException(
                        "A legacy stock-slot fallback has no explicit reason.");

                WeightedTotals totals;
                if (!fallback.TryGetValue(reason, out totals))
                {
                    totals = new WeightedTotals();
                    fallback.Add(reason, totals);
                }
                totals.Slots += row.SlotPlacementReferences;
                totals.Units += row.SourceUnitPlacementReferences;
                totals.Triangles += row.TriangleReferences;
                legacySlots += row.SlotPlacementReferences;
                legacyUnits += row.SourceUnitPlacementReferences;
                legacyTriangles += row.TriangleReferences;
            }

            if (totalSlots != census.FullCorpusStockSlotPlacementReferences)
                throw new InvalidOperationException(
                    "Weighted global slot projection does not reconcile with the census total.");
            if (mappedSlots + nativeSlots + legacySlots != totalSlots ||
                mappedUnits + nativeUnits + legacyUnits != totalUnits ||
                mappedTriangles + nativeTriangles + legacyTriangles != totalTriangles)
                throw new InvalidOperationException(
                    "Atlas, native-NPOT, and legacy stock-slot outcomes do not form a closed partition.");

            for (int i = 0; i < census.SourceReasonHistogram.Count; i++)
            {
                PortableRuntimeV2StageDR2CSourceReasonRow row =
                    census.SourceReasonHistogram[i];
                if (row == null || row.SourceUnitPlacementReferences < 0 ||
                    row.TriangleReferences < 0 || row.RmbTemplateCount < 0 ||
                    string.IsNullOrEmpty(row.Membership) ||
                    string.IsNullOrEmpty(row.SourceClass) ||
                    string.IsNullOrEmpty(row.PrimaryReason) ||
                    string.IsNullOrEmpty(row.StockBucketOutcome))
                    throw new InvalidOperationException(
                        "The retained source-reason projection contains an invalid or unclassified row.");

                allSourceUnits += row.SourceUnitPlacementReferences;
                allSourceTriangles += row.TriangleReferences;
                if (string.Equals(row.Membership, "CombinedMaterialBucket", StringComparison.Ordinal))
                {
                    bucketSourceUnits += row.SourceUnitPlacementReferences;
                    bucketSourceTriangles += row.TriangleReferences;
                }
                else if (string.Equals(row.Membership, "CombinedModelsUnmapped", StringComparison.Ordinal))
                {
                    unmappedSourceUnits += row.SourceUnitPlacementReferences;
                    unmappedSourceTriangles += row.TriangleReferences;
                }
                else if (string.Equals(row.Membership, "StandaloneStock", StringComparison.Ordinal))
                {
                    standaloneSourceUnits += row.SourceUnitPlacementReferences;
                    standaloneSourceTriangles += row.TriangleReferences;
                }
                else
                {
                    throw new InvalidOperationException(
                        "The retained source-reason projection contains an unknown membership class: " +
                        row.Membership);
                }
            }

            if (allSourceUnits != census.FullCorpusSourceVisualUnitPlacementReferences ||
                bucketSourceUnits != totalUnits || bucketSourceTriangles != totalTriangles ||
                bucketSourceUnits + unmappedSourceUnits + standaloneSourceUnits != allSourceUnits)
                throw new InvalidOperationException(
                    "Stock-slot and all-source unit/triangle totals do not reconcile with the census.");

            List<string> reasons = new List<string>(fallback.Keys);
            reasons.Sort(StringComparer.Ordinal);
            StringBuilder summary = new StringBuilder();
            summary.AppendFormat(
                CultureInfo.InvariantCulture,
                "Weighted CombinedModels disposition: atlas={0} slots/{1} units/{2} triangles; native-NPOT={3}/{4}/{5}; legacy-fallback={6}/{7}/{8}; total={9}/{10}/{11}; fixedRect candidates={12} slots/{13} units.",
                mappedSlots,
                mappedUnits,
                mappedTriangles,
                nativeSlots,
                nativeUnits,
                nativeTriangles,
                legacySlots,
                legacyUnits,
                legacyTriangles,
                totalSlots,
                totalUnits,
                totalTriangles,
                candidateSlots,
                candidateUnits);
            summary.AppendLine();
            summary.AppendFormat(
                CultureInfo.InvariantCulture,
                "All-source closure: CombinedModels bucket units={0} triangles={1}; unmapped CombinedModels units={2} triangles={3}; standalone units={4} triangles={5}; full-corpus units={6} triangles={7}.",
                bucketSourceUnits,
                bucketSourceTriangles,
                unmappedSourceUnits,
                unmappedSourceTriangles,
                standaloneSourceUnits,
                standaloneSourceTriangles,
                allSourceUnits,
                allSourceTriangles);
            summary.AppendLine();
            summary.Append("Legacy CombinedModels fallback reasons (slot refs / source-unit refs / triangles): ");
            for (int i = 0; i < reasons.Count; i++)
            {
                if (i > 0)
                    summary.Append("; ");
                WeightedTotals totals = fallback[reasons[i]];
                summary.AppendFormat(
                    CultureInfo.InvariantCulture,
                    "{0}={1}/{2}/{3}",
                    reasons[i],
                    totals.Slots,
                    totals.Units,
                    totals.Triangles);
            }
            return summary.ToString();
        }

        private static ulong ComputeGenerationHash(List<PackedPage> packedPages)
        {
            unchecked
            {
                ulong hash = 14695981039346656037UL;
                for (int i = 0; i < packedPages.Count; i++)
                {
                    AddUlong(ref hash, packedPages[i].CompatibilityHash);
                    AddUlong(ref hash, packedPages[i].Build.Manifest.CanonicalAtlasHash);
                }
                return hash == 0 ? 1UL : hash;
            }
        }

        private static void AddUlong(ref ulong hash, ulong value)
        {
            unchecked
            {
                for (int shift = 0; shift < 64; shift += 8)
                    hash = (hash ^ (byte)(value >> shift)) * 1099511628211UL;
            }
        }

        private static int CompareCandidates(Candidate first, Candidate second)
        {
            int result = first.CensusIdentity.TextureArchive.CompareTo(
                second.CensusIdentity.TextureArchive);
            if (result != 0)
                return result;
            result = first.CensusIdentity.TextureRecord.CompareTo(
                second.CensusIdentity.TextureRecord);
            if (result != 0)
                return result;
            return first.CensusIdentity.Frame.CompareTo(
                second.CensusIdentity.Frame);
        }

        private static void EnsureFolder(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder))
                return;

            string parent = Path.GetDirectoryName(folder).Replace('\\', '/');
            string name = Path.GetFileName(folder);
            if (string.IsNullOrEmpty(parent) || parent == folder)
                throw new InvalidOperationException("Could not create asset folder: " + folder);
            if (!AssetDatabase.IsValidFolder(parent))
                EnsureFolder(parent);
            string guid = AssetDatabase.CreateFolder(parent, name);
            if (string.IsNullOrEmpty(guid) || !AssetDatabase.IsValidFolder(folder))
                throw new InvalidOperationException("Could not create asset folder: " + folder);
        }

        private static string ResolveAssetPath(string assetPath)
        {
            DirectoryInfo projectRoot = Directory.GetParent(Application.dataPath);
            if (projectRoot == null)
                throw new InvalidOperationException("Unity project root could not be resolved.");
            return Path.Combine(projectRoot.FullName, assetPath.Replace('/', Path.DirectorySeparatorChar));
        }

        private static long MeasureDirectoryBytes(string assetFolder)
        {
            string absolutePath = ResolveAssetPath(assetFolder);
            if (!Directory.Exists(absolutePath))
                throw new DirectoryNotFoundException("Cooked global atlas folder is missing: " + assetFolder);
            string[] files = Directory.GetFiles(absolutePath, "*", SearchOption.AllDirectories);
            long total = 0;
            for (int i = 0; i < files.Length; i++)
                total += new FileInfo(files[i]).Length;
            return total;
        }

        private static long MeasureFileBytes(string assetPath)
        {
            string absolutePath = ResolveAssetPath(assetPath);
            return File.Exists(absolutePath)
                ? new FileInfo(absolutePath).Length
                : 0;
        }

        private static void DeletePreviousOwnedGenerations(string activeGenerationFolder)
        {
            if (!AssetDatabase.IsValidFolder(GlobalCookedFolder))
                return;

            string[] folders = AssetDatabase.GetSubFolders(GlobalCookedFolder);
            for (int i = 0; i < folders.Length; i++)
            {
                string folder = folders[i].Replace('\\', '/');
                if (string.Equals(folder, activeGenerationFolder, StringComparison.Ordinal))
                    continue;
                string name = Path.GetFileName(folder);
                if (name.StartsWith("GlobalAtlas_", StringComparison.Ordinal) &&
                    !AssetDatabase.DeleteAsset(folder))
                    Debug.LogWarning("[Global CombinedModels Atlas] Could not remove old generated page set: " + folder);
            }
        }
    }
}
#endif
