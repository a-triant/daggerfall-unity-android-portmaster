using System;
using System.Collections.Generic;
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    /// <summary>
    /// Data-only catalog for the qualified Universal RMB candidate package.
    /// It contains paths and identity pins, never references to all 5,215
    /// remap meshes. A caller must explicitly validate/load the selected
    /// dependencies and must keep stock presentation authoritative on failure.
    /// </summary>
    public sealed class PortableRuntimeV2UniversalRmbRuntimeCatalog : ScriptableObject
    {
        public const int CurrentSchemaVersion = 2;
        public const string ExpectedCatalogId = "universal-rmb-global-candidate-20261016-v2";
        public const string ExperimentalVerifiedDuplicatePairCatalogId =
            "universal-rmb-global-verified-duplicate-pairs-20261018-v1";
        public const string ExperimentalVerifiedDuplicatePairWindowDedupCatalogId =
            "universal-rmb-global-verified-duplicate-pairs-window-dedup-20261018-v2";
        public const string GlobalNearPromotionCatalogId =
            "universal-rmb-global-near-remap-promotion-20261019-v1";
        public const string GlobalNearExpansionCatalogId =
            "universal-rmb-global-near-remap-promotion-20261019-v2";
        public const string ExpectedSourceArchive = "BLOCKS.BSA";
        public const string ExactConditionPolicy =
            "exact climate/season and source identity only; stock fallback on omission, rejection, mismatch, or missing dependency";
        public const string ExpectedShaderName = "Portable Runtime V2/Experiments/UniversalRmbGlobalDedup";

        public enum Disposition
        {
            StockFallback = 0,
            AcceptedHybrid = 1,
        }

        [Serializable]
        public sealed class AssetDependency
        {
            public string Path;
            public string AssetBundleName;
            public string Guid;
            public string DependencyHash;

            public bool IsPinned
            {
                get
                {
                    return !string.IsNullOrEmpty(Path) && Path.StartsWith("Assets/", StringComparison.Ordinal) &&
                        AssetBundleName == Path.ToLowerInvariant() && IsHex(Guid, 32) &&
                        IsHex(DependencyHash, 32);
                }
            }
        }

        [Serializable]
        public sealed class TexturePage
        {
            public int Index;
            public AssetDependency Dependency;
            public Texture2DArray Asset;
            public int Width;
            public int Height;
            public int Depth;
            public int MipCount;
        }

        [Serializable]
        public sealed class Entry
        {
            public string Block;
            public string SourceArchive;
            public int Record;
            public long Position;
            public string SourceMeshGuid;
            public string SourceMeshSha256;
            public string SourceDependencyHash;
            public AssetDependency SourceMeshAsset;
            public string Climate;
            public string Season;
            public Disposition CellDisposition;
            public string VisualGate;
            public bool FallbackRequired;
            public string FallbackReason;
            public string ConditionPolicy;
            public int SourceSubmeshCount;
            public int SourceSlotMapRowCount;
            public int[] StaticSourceSlots;
            public int[] DynamicWindowSourceSlots;
            public int[] GlobalTexturePages;
            public AssetDependency StaticMesh;
            public AssetDependency StockWindowMesh;

            public string Condition { get { return Climate + "/" + Season; } }
            public bool IsAcceptedHybrid { get { return CellDisposition == Disposition.AcceptedHybrid; } }
        }

        [SerializeField] private int schemaVersion = CurrentSchemaVersion;
        [SerializeField] private string catalogId = ExpectedCatalogId;
        [SerializeField] private string sourceArchive = ExpectedSourceArchive;
        [SerializeField] private string conditionPolicy = ExactConditionPolicy;
        [SerializeField] private string sourceSlotMapSha256;
        [SerializeField] private string sourceInputsSha256;
        [SerializeField] private int expectedIdentityCount;
        [SerializeField] private int expectedInputCellCount;
        [SerializeField] private int expectedAcceptedCellCount;
        [SerializeField] private int expectedFallbackCellCount;
        [SerializeField] private AssetDependency shaderAsset;
        [SerializeField] private AssetDependency sharedMaterialAsset;
        [SerializeField] private Material sharedMaterial;
        [SerializeField] private TexturePage[] texturePages = Array.Empty<TexturePage>();
        [SerializeField] private Entry[] entries = Array.Empty<Entry>();

        [NonSerialized] private Dictionary<string, int> entryIndex;

        public int SchemaVersion { get { return schemaVersion; } }
        public string CatalogId { get { return catalogId; } }
        public string SourceArchive { get { return sourceArchive; } }
        public string ConditionPolicy { get { return conditionPolicy; } }
        public string SourceSlotMapSha256 { get { return sourceSlotMapSha256; } }
        public string SourceInputsSha256 { get { return sourceInputsSha256; } }
        public int IdentityCount { get { return expectedIdentityCount; } }
        public int InputCellCount { get { return expectedInputCellCount; } }
        public int AcceptedCellCount { get { return expectedAcceptedCellCount; } }
        public int FallbackCellCount { get { return expectedFallbackCellCount; } }
        public AssetDependency ShaderAsset { get { return shaderAsset; } }
        public AssetDependency SharedMaterialAsset { get { return sharedMaterialAsset; } }
        public Material SharedMaterial { get { return sharedMaterial; } }
        public IReadOnlyList<TexturePage> TexturePages { get { return texturePages; } }
        public IReadOnlyList<Entry> Entries { get { return entries; } }

#if UNITY_EDITOR
        /// <summary>Called only by the versioned Editor candidate builder.</summary>
        public void InitializeForEditor(
            string inputHash,
            string slotMapHash,
            int identities,
            AssetDependency shader,
            AssetDependency materialDependency,
            Material material,
            TexturePage[] pages,
            Entry[] cells,
            string requestedCatalogId = ExpectedCatalogId)
        {
            schemaVersion = CurrentSchemaVersion;
            catalogId = requestedCatalogId;
            sourceArchive = ExpectedSourceArchive;
            conditionPolicy = ExactConditionPolicy;
            sourceInputsSha256 = inputHash;
            sourceSlotMapSha256 = slotMapHash;
            expectedIdentityCount = identities;
            texturePages = pages ?? Array.Empty<TexturePage>();
            entries = cells ?? Array.Empty<Entry>();
            expectedInputCellCount = entries.Length;
            expectedAcceptedCellCount = CountDisposition(Disposition.AcceptedHybrid);
            expectedFallbackCellCount = CountDisposition(Disposition.StockFallback);
            shaderAsset = shader;
            sharedMaterialAsset = materialDependency;
            sharedMaterial = material;
            entryIndex = null;
        }
#endif

        public bool Validate(out string error)
        {
            error = null;
            bool v2Coverage = catalogId == ExpectedCatalogId && expectedIdentityCount == 579 &&
                expectedInputCellCount == 5803 && expectedAcceptedCellCount == 5215 && expectedFallbackCellCount == 588;
            bool duplicatePairExperimentalCoverage = catalogId == ExperimentalVerifiedDuplicatePairCatalogId &&
                expectedIdentityCount == 579 && expectedInputCellCount == 5803 &&
                expectedAcceptedCellCount == 5802 && expectedFallbackCellCount == 1;
            bool duplicatePairCanonicalWindowCoverage =
                catalogId == ExperimentalVerifiedDuplicatePairWindowDedupCatalogId &&
                expectedIdentityCount == 579 && expectedInputCellCount == 5803 &&
                expectedAcceptedCellCount == 5803 && expectedFallbackCellCount == 0;
            bool globalNearPromotionCoverage = catalogId == GlobalNearPromotionCatalogId &&
                expectedIdentityCount == 653 && expectedInputCellCount == 6691 &&
                expectedAcceptedCellCount == 5911 && expectedFallbackCellCount == 780;
            bool globalNearExpansionCoverage = catalogId == GlobalNearExpansionCatalogId &&
                expectedIdentityCount == 828 && expectedInputCellCount == 8791 &&
                expectedAcceptedCellCount == 7459 && expectedFallbackCellCount == 1332;
            if (schemaVersion != CurrentSchemaVersion ||
                (!v2Coverage && !duplicatePairExperimentalCoverage && !duplicatePairCanonicalWindowCoverage &&
                 !globalNearPromotionCoverage && !globalNearExpansionCoverage) ||
                sourceArchive != ExpectedSourceArchive || conditionPolicy != ExactConditionPolicy)
            {
                error = "Universal RMB catalog identity, schema, or fallback policy is invalid.";
                return false;
            }

            if (!IsHex(sourceSlotMapSha256, 64) || !IsHex(sourceInputsSha256, 64) ||
                expectedIdentityCount <= 0 || entries == null || entries.Length != expectedInputCellCount ||
                texturePages == null || texturePages.Length != 8 ||
                CountDisposition(Disposition.AcceptedHybrid) != expectedAcceptedCellCount ||
                CountDisposition(Disposition.StockFallback) != expectedFallbackCellCount ||
                expectedAcceptedCellCount + expectedFallbackCellCount != expectedInputCellCount)
            {
                error = "Universal RMB catalog coverage or source fingerprint is invalid.";
                return false;
            }

            if (shaderAsset == null || sharedMaterialAsset == null ||
                !shaderAsset.IsPinned || !sharedMaterialAsset.IsPinned || sharedMaterial == null ||
                sharedMaterial.shader == null || sharedMaterial.shader.name != ExpectedShaderName)
            {
                error = "Universal RMB catalog shader or shared material dependency is missing/mismatched.";
                return false;
            }

            bool[] pageSeen = new bool[texturePages.Length];
            for (int i = 0; i < texturePages.Length; i++)
            {
                TexturePage page = texturePages[i];
                if (page == null || page.Index < 0 || page.Index >= pageSeen.Length || pageSeen[page.Index] ||
                    page.Dependency == null || !page.Dependency.IsPinned || page.Asset == null ||
                    page.Asset.width != page.Width || page.Asset.height != page.Height ||
                    page.Asset.depth != page.Depth || page.Asset.mipmapCount != page.MipCount ||
                    page.Width <= 0 || page.Height <= 0 || page.Depth <= 0 || page.MipCount <= 0 ||
                    sharedMaterial.GetTexture("_Family" + page.Index) != page.Asset)
                {
                    error = "Universal RMB catalog contains an invalid or misbound texture page.";
                    return false;
                }
                pageSeen[page.Index] = true;
            }

            HashSet<string> seenCells = new HashSet<string>(StringComparer.Ordinal);
            HashSet<string> identities = new HashSet<string>(StringComparer.Ordinal);
            int accepted = 0;
            int fallback = 0;
            for (int i = 0; i < entries.Length; i++)
            {
                Entry entry = entries[i];
                if (entry == null || string.IsNullOrEmpty(entry.Block) ||
                    entry.SourceArchive != ExpectedSourceArchive || entry.Record < 0 || entry.Position < 0 ||
                    !IsHex(entry.SourceMeshGuid, 32) || !IsHex(entry.SourceMeshSha256, 64) ||
                    !IsHex(entry.SourceDependencyHash, 32) || entry.SourceMeshAsset == null ||
                    !entry.SourceMeshAsset.IsPinned || entry.SourceMeshAsset.Guid != entry.SourceMeshGuid ||
                    entry.SourceMeshAsset.DependencyHash != entry.SourceDependencyHash ||
                    !IsCondition(entry.Climate, entry.Season) || entry.ConditionPolicy != ExactConditionPolicy ||
                    !seenCells.Add(entry.Block + "|" + entry.Condition))
                {
                    error = "Universal RMB catalog contains a missing, duplicate, or invalid exact-cell identity.";
                    return false;
                }
                identities.Add(entry.Block);

                if (entry.CellDisposition == Disposition.AcceptedHybrid)
                {
                    accepted++;
                    if (entry.VisualGate != "VISUAL_PASS" || entry.FallbackRequired ||
                        !string.IsNullOrEmpty(entry.FallbackReason) || entry.SourceSubmeshCount <= 0 ||
                        entry.SourceSlotMapRowCount <= 0 || entry.StaticMesh == null || !entry.StaticMesh.IsPinned ||
                        entry.StockWindowMesh == null || !entry.StockWindowMesh.IsPinned ||
                        !ValidateSlotPartition(entry, out error) ||
                        entry.GlobalTexturePages == null || entry.GlobalTexturePages.Length == 0)
                    {
                        if (error == null)
                            error = "An accepted exact cell is missing its visual, mesh, window, or mapping gates.";
                        return false;
                    }
                    HashSet<int> usedPages = new HashSet<int>();
                    foreach (int pageIndex in entry.GlobalTexturePages)
                    {
                        if (pageIndex < 0 || pageIndex >= texturePages.Length || !usedPages.Add(pageIndex))
                        {
                            error = "An accepted exact cell references an invalid/duplicate global page.";
                            return false;
                        }
                    }
                }
                else if (entry.CellDisposition == Disposition.StockFallback)
                {
                    fallback++;
                    bool validFallbackReason = entry.FallbackReason == "STOCK_FALLBACK_DUPLICATE_SOURCE_PAIR" ||
                        ((globalNearPromotionCoverage || globalNearExpansionCoverage) &&
                         entry.FallbackReason == "STOCK_FALLBACK_GLOBAL_PAGE_ADDRESS_UNMAPPED");
                    if (entry.VisualGate != "VISUAL_PASS" || !entry.FallbackRequired ||
                        !validFallbackReason ||
                        HasAssetDependencyData(entry.StaticMesh) || HasAssetDependencyData(entry.StockWindowMesh) ||
                        entry.SourceSubmeshCount != 0 || entry.SourceSlotMapRowCount <= 0 ||
                        (entry.StaticSourceSlots != null && entry.StaticSourceSlots.Length != 0) ||
                        (entry.DynamicWindowSourceSlots != null && entry.DynamicWindowSourceSlots.Length != 0) ||
                        (entry.GlobalTexturePages != null && entry.GlobalTexturePages.Length != 0))
                    {
                        error = "A stock-fallback cell contains invalid disposition or hybrid dependencies.";
                        return false;
                    }
                }
                else
                {
                    error = "Universal RMB catalog contains an unknown cell disposition.";
                    return false;
                }
            }

            if (accepted != expectedAcceptedCellCount || fallback != expectedFallbackCellCount ||
                identities.Count != expectedIdentityCount)
            {
                error = "Universal RMB catalog accepted/fallback/identity coverage totals differ.";
                return false;
            }

            entryIndex = null;
            return true;
        }

        /// <summary>
        /// Resolves only an exact BSA record, source mesh, and climate/season.
        /// A dependency validator is mandatory; false means keep stock visible.
        /// </summary>
        public bool TryResolve(
            string liveSourceArchive,
            string liveBlock,
            int liveRecord,
            long livePosition,
            string liveSourceMeshSha256,
            string climate,
            string season,
            Func<Entry, bool> dependenciesAvailable,
            out Entry entry,
            out string stockFallbackReason)
        {
            entry = null;
            stockFallbackReason = null;
            if (liveSourceArchive != ExpectedSourceArchive || string.IsNullOrEmpty(liveBlock) ||
                !IsCondition(climate, season))
            {
                stockFallbackReason = "source-or-condition-mismatch";
                return false;
            }

            EnsureIndex();
            int index;
            if (entryIndex == null || !entryIndex.TryGetValue(liveBlock + "|" + climate + "/" + season, out index) ||
                index < 0 || index >= entries.Length)
            {
                stockFallbackReason = "exact-condition-not-listed";
                return false;
            }

            Entry candidate = entries[index];
            entry = candidate;
            if (candidate.Record != liveRecord || candidate.Position != livePosition ||
                !string.Equals(candidate.SourceMeshSha256, liveSourceMeshSha256, StringComparison.Ordinal))
            {
                stockFallbackReason = "source-identity-mismatch";
                return false;
            }
            if (candidate.CellDisposition != Disposition.AcceptedHybrid || candidate.FallbackRequired)
            {
                stockFallbackReason = candidate.FallbackReason ?? "catalog-requires-stock-fallback";
                return false;
            }
            if (dependenciesAvailable == null || !dependenciesAvailable(candidate))
            {
                stockFallbackReason = "candidate-dependency-missing-or-mismatched";
                return false;
            }

            return true;
        }

        private void EnsureIndex()
        {
            if (entryIndex != null || entries == null)
                return;
            entryIndex = new Dictionary<string, int>(entries.Length, StringComparer.Ordinal);
            for (int i = 0; i < entries.Length; i++)
            {
                Entry entry = entries[i];
                if (entry != null)
                    entryIndex[entry.Block + "|" + entry.Condition] = i;
            }
        }

        private int CountDisposition(Disposition value)
        {
            int count = 0;
            if (entries != null)
                foreach (Entry entry in entries)
                    if (entry != null && entry.CellDisposition == value)
                        count++;
            return count;
        }

        private static bool ValidateSlotPartition(Entry entry, out string error)
        {
            error = null;
            if (entry.StaticSourceSlots == null || entry.DynamicWindowSourceSlots == null ||
                entry.StaticSourceSlots.Length != entry.SourceSlotMapRowCount)
            {
                error = "Source static/window slot partition is missing or disagrees with its map row count.";
                return false;
            }

            bool[] seen = new bool[entry.SourceSubmeshCount];
            if (!MarkSlots(entry.StaticSourceSlots, seen) || !MarkSlots(entry.DynamicWindowSourceSlots, seen))
            {
                error = "Source static/window slot partition contains duplicates or out-of-range slots.";
                return false;
            }
            for (int i = 0; i < seen.Length; i++)
                if (!seen[i])
                {
                    error = "Source static/window slot partition leaves an uncovered source slot.";
                    return false;
                }
            return true;
        }

        private static bool MarkSlots(int[] slots, bool[] seen)
        {
            int previous = -1;
            for (int i = 0; i < slots.Length; i++)
            {
                int slot = slots[i];
                if (slot < 0 || slot >= seen.Length || seen[slot] || slot <= previous)
                    return false;
                seen[slot] = true;
                previous = slot;
            }
            return true;
        }

        private static bool HasAssetDependencyData(AssetDependency dependency)
        {
            return dependency != null &&
                (!string.IsNullOrEmpty(dependency.Path) || !string.IsNullOrEmpty(dependency.AssetBundleName) ||
                 !string.IsNullOrEmpty(dependency.Guid) || !string.IsNullOrEmpty(dependency.DependencyHash));
        }

        private static bool IsCondition(string climate, string season)
        {
            bool climateValid = climate == "Desert" || climate == "Mountain" ||
                climate == "Temperate" || climate == "Swamp";
            bool seasonValid = season == "Winter" || season == "Summer" || season == "Rain";
            return climateValid && seasonValid;
        }

        private static bool IsHex(string value, int length)
        {
            if (string.IsNullOrEmpty(value) || value.Length != length)
                return false;
            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                if (!((c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F')))
                    return false;
            }
            return true;
        }
    }
}
