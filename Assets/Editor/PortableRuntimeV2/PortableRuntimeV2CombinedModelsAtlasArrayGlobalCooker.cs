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
    /// Builds the four padded source-mip Texture2DArray families for the complete
    /// ordinary-opaque exterior cohort. Publication is gated on exhaustive offline proof.
    /// </summary>
    public static class PortableRuntimeV2CombinedModelsAtlasArrayGlobalCooker
    {
        private const string MenuPath =
            "Daggerfall Tools/Portable Runtime V2/Cook Global Exterior CombinedModels Atlas from Validated D-R2C Result";
        private const string CatalogPath =
            "Assets/Resources/PortableRuntimeV2/CombinedModels/CombinedModelsAtlasCatalog.asset";
        private const string GenerationRoot =
            "Assets/Resources/PortableRuntimeV2/CombinedModels/GlobalCooked";
        private const string StagingFolder = "Assets/PortableRuntimeV2CookStaging";
        private const string AuditFolder = "Assets/Editor/PortableRuntimeV2/GlobalAtlasAudit";
        private const int MaxArrayDimension = 128;
        private const int ExpectedSources = 438;
        private const string ExpectedCensusHash = "48DE21A75A423FFE";

        private sealed class Candidate
        {
            public PortableRuntimeV2StageDR2CIdentity Identity;
            public PortableRuntimeV2StageDSourcePixels Source;
            public ulong CompatibilityHash;
            public ulong SourceMipHash;
            public ulong PaddedMipHash;
            public int AnisoLevel;
            public int FamilyIndex;
            public int SliceIndex;
            public Color32[][] PaddedMips;
        }

        private sealed class Family
        {
            public int Index;
            public int Width;
            public int Height;
            public int MipCount;
            public int AnisoLevel;
            public ulong CompatibilityHash;
            public ulong Hash;
            public List<Candidate> Sources = new List<Candidate>();
        }

        private sealed class Proof
        {
            public long SourceMipTexels;
            public long PaddedMipTexels;
            public long SourceMipLevels;
            public long RepeatPairs;
            public long UvChecks;
            public long LodChecks;
            public long TerminalMipChecks;
        }

        private sealed class Totals
        {
            public long Slots;
            public long Units;
            public long Triangles;
        }

        private sealed class Projection
        {
            public int BlockGroups;
            public int CurrentGroups;
            public long CurrentWeightedGroups;
            public int ArrayGroups;
            public long ArrayWeightedGroups;
            public Totals CurrentAtlas = new Totals();
            public Totals CurrentNative = new Totals();
            public Totals CurrentLegacy = new Totals();
            public Totals ArrayAtlas = new Totals();
            public Totals ArrayNative = new Totals();
            public Totals ArrayLegacy = new Totals();
        }

        [MenuItem(MenuPath)]
        public static void CookGlobalExteriorCombinedModelsAtlas()
        {
            try { Cook(); }
            catch (Exception exception)
            {
                Debug.LogError("[Global CombinedModels Array Atlas] Cook failed closed: " + exception);
            }
        }

        private static void Cook()
        {
            if (EditorApplication.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("The global array cook requires Play Mode to remain stopped.");
            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
                throw new InvalidOperationException("Wait for Unity compilation and AssetDatabase updates to finish.");

            DaggerfallUnity dfUnity = DaggerfallUnity.Instance;
            if (dfUnity == null || !dfUnity.IsReady || dfUnity.MaterialReader == null ||
                dfUnity.MaterialReader.TextureReader == null)
                throw new InvalidOperationException("DaggerfallUnity and its material/texture readers must be ready.");
            if (DaggerfallUnity.Settings.AssetInjection)
                throw new InvalidOperationException("Asset injection is enabled; injected content must use stock fallback.");
            if (!SystemInfo.supports2DArrayTextures ||
                !PortableRuntimeV2CombinedModelsAtlasCatalog.SupportsArrayCapabilities(
                    SystemInfo.supports2DArrayTextures,
                    SystemInfo.maxTextureArraySlices,
                    SystemInfo.maxTextureSize,
                    64, 128, 215))
                throw new InvalidOperationException("The active device cannot support the required array dimensions/depth.");

            PortableRuntimeV2StageDR2CResult census =
                PortableRuntimeV2StageDR2CGlobalCensus.LastResult;
            if (census == null)
                census = RestoreValidatedCensusFromAudit();
            ValidateCensus(census);
            Shader staticShader = Shader.Find(PortableRuntimeV2RK3326Profile.StaticShaderName);
            Shader arrayShader = Shader.Find(PortableRuntimeV2CombinedModelsAtlasCatalog.ArrayShaderName);
            if (staticShader == null || !staticShader.isSupported)
                throw new InvalidOperationException("The RK3326 static compatibility shader is unavailable.");
            if (arrayShader == null || !arrayShader.isSupported)
                throw new InvalidOperationException("The Texture2DArray production shader is unavailable.");

            Material compatibilityMaterial = new Material(staticShader);
            compatibilityMaterial.hideFlags = HideFlags.HideAndDontSave;
            Dictionary<string, PortableRuntimeV2StageDR2CIdentity> identities =
                new Dictionary<string, PortableRuntimeV2StageDR2CIdentity>(StringComparer.Ordinal);
            Dictionary<string, Candidate> candidates =
                new Dictionary<string, Candidate>(StringComparer.Ordinal);
            Dictionary<string, string> failures =
                new Dictionary<string, string>(StringComparer.Ordinal);
            int fixedCount = 0;
            try
            {
                for (int i = 0; i < census.Identities.Count; i++)
                {
                    PortableRuntimeV2StageDR2CIdentity identity = census.Identities[i];
                    if (identity == null || string.IsNullOrEmpty(identity.Key))
                        throw new InvalidOperationException("The validated census contains a missing identity row.");
                    string expectedKey = PortableRuntimeV2StageDR2CRules.BuildEffectiveKey(
                        identity.TextureArchive, identity.TextureRecord, identity.Frame);
                    if (identity.Key != expectedKey || identities.ContainsKey(identity.Key))
                        throw new InvalidOperationException("The census identity key is inconsistent: " + identity.Key);
                    identities.Add(identity.Key, identity);
                    if (!identity.FixedRectExact)
                    {
                        failures[identity.Key] = "CENSUS_FIXED_RECT_REJECTED";
                        continue;
                    }

                    fixedCount++;
                    Candidate candidate;
                    string failure;
                    if (!TryBuildCandidate(dfUnity, identity, compatibilityMaterial, out candidate, out failure))
                        failures[identity.Key] = failure ?? "ARRAY_SOURCE_INCOMPATIBLE";
                    else
                        candidates.Add(identity.Key, candidate);
                }
            }
            finally { UnityEngine.Object.DestroyImmediate(compatibilityMaterial); }

            if (fixedCount != ExpectedSources || candidates.Count != ExpectedSources)
                throw new InvalidOperationException(
                    "The full fixed-rectangle cohort failed source/compatibility checks. expected=438, fixed=" +
                    fixedCount.ToString(CultureInfo.InvariantCulture) + ", compatible=" +
                    candidates.Count.ToString(CultureInfo.InvariantCulture) + ", failures=[" +
                    FormatFailureHistogram(failures) + "]");

            List<Family> families = BuildFamilies(candidates);
            ValidateFamilyContract(families);
            Proof proof = ProveAllSlices(families);
            for (int i = 0; i < families.Count; i++)
                families[i].Hash = ComputeFamilyHash(families[i]);
            ulong generationHash = ComputeGenerationHash(families);
            string generationFolder = GenerationRoot + "/ArrayGlobalAtlas_" +
                generationHash.ToString("X16", CultureInfo.InvariantCulture);

            Projection projection = RecomputeProjection(census, candidates);
            string coverage = BuildCoverage(census, identities, candidates, failures, projection);
            string manifest = BuildManifest(
                census, identities, candidates, failures, families, generationHash,
                generationFolder, proof, projection, coverage);

            EnsureFolder(GenerationRoot);
            EnsureFolder(generationFolder);
            EnsureFolder(generationFolder + "/Arrays");
            EnsureFolder(generationFolder + "/Materials");
            EnsureFolder(StagingFolder);
            EnsureFolder(AuditFolder);
            EnsureFolder("Assets/Resources/PortableRuntimeV2/CombinedModels");

            List<string> createdAssets = new List<string>();
            try
            {
                List<PortableRuntimeV2CombinedModelsAtlasCatalog.Page> pages =
                    new List<PortableRuntimeV2CombinedModelsAtlasCatalog.Page>(families.Count);
                List<PortableRuntimeV2CombinedModelsAtlasCatalog.Entry> entries =
                    new List<PortableRuntimeV2CombinedModelsAtlasCatalog.Entry>(ExpectedSources);
                HashSet<string> emitted = new HashSet<string>(StringComparer.Ordinal);

                for (int f = 0; f < families.Count; f++)
                {
                    Family family = families[f];
                    string name = "ArrayFamily_" + family.Index.ToString(CultureInfo.InvariantCulture) +
                        "_" + family.Width.ToString(CultureInfo.InvariantCulture) + "x" +
                        family.Height.ToString(CultureInfo.InvariantCulture) + "_" +
                        family.Hash.ToString("X16", CultureInfo.InvariantCulture);
                    Texture2DArray array = PersistArray(
                        generationFolder + "/Arrays/" + name + ".asset",
                        family,
                        createdAssets);
                    Material material = PersistMaterial(
                        generationFolder + "/Materials/" + name + ".mat",
                        name,
                        arrayShader,
                        array,
                        family,
                        createdAssets);

                    pages.Add(new PortableRuntimeV2CombinedModelsAtlasCatalog.Page
                    {
                        TextureArray = array,
                        Material = material,
                        CompatibilityHash = family.CompatibilityHash,
                        AtlasHash = family.Hash,
                        ArrayWidth = family.Width,
                        ArrayHeight = family.Height,
                        SliceCount = family.Sources.Count,
                        MipCount = family.MipCount,
                        IsSrgb = true,
                        FilterMode = FilterMode.Point,
                        AnisoLevel = family.AnisoLevel,
                        MipMapBias = 0f,
                        SourceWrapModeU = TextureWrapMode.Repeat,
                        SourceWrapModeV = TextureWrapMode.Repeat,
                    });

                    for (int s = 0; s < family.Sources.Count; s++)
                    {
                        Candidate c = family.Sources[s];
                        c.FamilyIndex = f;
                        c.SliceIndex = s;
                        if (!emitted.Add(c.Identity.Key))
                            throw new InvalidOperationException("Duplicate atlas identity emitted.");
                        Vector2 scale = PortableRuntimeV2CombinedModelsAtlasArrayData.ComputeUvScale(
                            c.Source.Width, c.Source.Height, family.Width, family.Height);
                        entries.Add(new PortableRuntimeV2CombinedModelsAtlasCatalog.Entry
                        {
                            TextureArchive = c.Identity.TextureArchive,
                            TextureRecord = c.Identity.TextureRecord,
                            Frame = c.Identity.Frame,
                            EffectiveVariantHash =
                                PortableRuntimeV2CombinedModelsAtlasRules.ComputeEffectiveVariantHash(
                                    c.Identity.TextureArchive, c.Identity.TextureRecord, c.Identity.Frame),
                            SourceContentHash = c.Source.ContentHash,
                            SourceMipChainHash = c.SourceMipHash,
                            SourceWidth = c.Source.Width,
                            SourceHeight = c.Source.Height,
                            SourceMipCount = c.Source.SourceMipCount,
                            PageIndex = f,
                            SliceIndex = s,
                            SamplingScale = scale,
                            SourceWrapModeU = c.Source.SourceWrapModeU,
                            SourceWrapModeV = c.Source.SourceWrapModeV,
                            IsSrgb = c.Source.IsSrgb,
                            FilterMode = c.Source.SourceFilterMode,
                            AnisoLevel = c.AnisoLevel,
                            MipMapBias = 0f,
                            CompatibilityHash = c.CompatibilityHash,
                            SamplingRect = new Rect(0f, 0f, scale.x, scale.y),
                        });
                    }
                }

                ValidateFixedClosure(identities, emitted);
                PersistManifest(generationHash, manifest);
                PublishCatalog(pages, entries, generationHash);
                Debug.Log(
                    "[Global CombinedModels Array Atlas] published=0x" +
                    generationHash.ToString("X16", CultureInfo.InvariantCulture) +
                    "; families=" + FormatFamilies(families) +
                    "; proof source-levels/source-texels/padded-texels/repeat-pairs/UV/LOD/terminal=" +
                    proof.SourceMipLevels.ToString(CultureInfo.InvariantCulture) + "/" +
                    proof.SourceMipTexels.ToString(CultureInfo.InvariantCulture) + "/" +
                    proof.PaddedMipTexels.ToString(CultureInfo.InvariantCulture) + "/" +
                    proof.RepeatPairs.ToString(CultureInfo.InvariantCulture) + "/" +
                    proof.UvChecks.ToString(CultureInfo.InvariantCulture) + "/" +
                    proof.LodChecks.ToString(CultureInfo.InvariantCulture) + "/" +
                    proof.TerminalMipChecks.ToString(CultureInfo.InvariantCulture) +
                    "; structural projection=current " + projection.CurrentGroups.ToString(CultureInfo.InvariantCulture) +
                    "/" + projection.CurrentWeightedGroups.ToString(CultureInfo.InvariantCulture) +
                    " -> padded arrays " + projection.ArrayGroups.ToString(CultureInfo.InvariantCulture) +
                    "/" + projection.ArrayWeightedGroups.ToString(CultureInfo.InvariantCulture) +
                    "; " + coverage);
            }
            catch
            {
                CleanupNewAssets(createdAssets);
                throw;
            }
        }

        private static PortableRuntimeV2StageDR2CResult RestoreValidatedCensusFromAudit()
        {
            string path = FindBaselineAudit(ExpectedCensusHash);
            if (string.IsNullOrEmpty(path))
                throw new InvalidOperationException("The persisted validated D-R2C audit is unavailable.");

            PortableRuntimeV2StageDR2CResult result = new PortableRuntimeV2StageDR2CResult();
            result.CensusLabel = "Restored from validated D-R2C audit manifest";
            result.EnumerationMethod = "Persisted D-R2C audit table; no new census run";
            result.EnumerationComplete = true;
            result.ClimateClosureComplete = true;
            result.EffectiveIdentityClosureComplete = true;
            result.FixedRectClassificationComplete = true;
            result.FullCorpusOutcomeProjectionComplete = true;
            result.FailureReason = string.Empty;
            string declaredCounts = string.Empty;
            long slots = 0;
            long units = 0;
            int fixedCount = 0;
            string[] lines = File.ReadAllLines(ResolveProjectPath(path));
            for (int i = 0; i < lines.Length; i++)
            {
                string[] f = lines[i].Split('\t');
                if (f.Length < 3)
                    continue;
                if (f[0] == "meta" && f[1] == "censusIdentityHash")
                    result.CensusIdentityHash = f[2];
                else if (f[0] == "meta" && f[1] == "rowCounts")
                    declaredCounts = f[2];
                else if (f[0] == "identity" && f[1] != "identityKey" && f.Length >= 22)
                {
                    PortableRuntimeV2StageDR2CIdentity identity =
                        new PortableRuntimeV2StageDR2CIdentity();
                    identity.Key = f[1];
                    identity.ResourceKey = f[1];
                    identity.TextureArchive = ParseInt(f[2], "identity archive");
                    identity.TextureRecord = ParseInt(f[3], "identity record");
                    identity.Frame = ParseInt(f[4], "identity frame");
                    identity.Width = ParseInt(f[5], "identity width");
                    identity.Height = ParseInt(f[6], "identity height");
                    identity.MipmapCount = ParseInt(f[7], "identity mip count");
                    identity.MaximumLod = identity.MipmapCount - 1;
                    identity.FixedRectExact = bool.Parse(f[8]);
                    identity.ContentHash = ParseUlong(f[17], "identity content hash");
                    identity.WrapMode = f[18];
                    identity.FilterMode = f[19];
                    identity.AlphaClass = f[20];
                    identity.IsSrgb = bool.Parse(f[21]);
                    if (identity.FixedRectExact)
                        fixedCount++;
                    for (int mip = 0; mip < identity.MipmapCount; mip++)
                        identity.Mips.Add(new PortableRuntimeV2StageDR2CIdentityMip
                        {
                            Level = mip,
                            Width = Math.Max(1, identity.Width >> mip),
                            Height = Math.Max(1, identity.Height >> mip),
                        });
                    result.Identities.Add(identity);
                }
                else if (f[0] == "stockSlot" && f[1] != "climate" && f.Length >= 12)
                {
                    PortableRuntimeV2StageDR2CStockSlotOutcomeRow row =
                        new PortableRuntimeV2StageDR2CStockSlotOutcomeRow
                        {
                            Climate = f[1],
                            Season = f[2],
                            BlockName = f[3],
                            StockMaterialKey = ParseInt(f[4], "stock material key"),
                            EffectiveIdentityKey = f[5],
                            Outcome = f[6],
                            SlotPlacementReferences = ParseLong(f[9], "slot placement references"),
                            SourceUnitPlacementReferences = ParseLong(f[10], "source unit references"),
                            TriangleReferences = ParseLong(f[11], "triangle references"),
                        };
                    result.StockSlotOutcomes.Add(row);
                    slots += row.SlotPlacementReferences;
                    units += row.SourceUnitPlacementReferences;
                }
            }

            if (NormalizeHash(result.CensusIdentityHash) != ExpectedCensusHash ||
                result.Identities.Count != 447 || fixedCount != ExpectedSources ||
                result.StockSlotOutcomes.Count != 63838 ||
                !declaredCounts.Contains("identities=447") ||
                !declaredCounts.Contains("stockSlots=63838"))
                throw new InvalidOperationException(
                    "The persisted D-R2C audit does not match the expected complete validated dataset.");
            result.UnionEffectiveIdentityCount = result.Identities.Count;
            result.DecodedEffectiveIdentityCount = result.Identities.Count;
            result.FailedEffectiveIdentityCount = 0;
            result.FullCorpusStockSlotPlacementReferences = slots;
            result.FullCorpusSourceVisualUnitPlacementReferences = units;
            Debug.Log(
                "[Global CombinedModels Array Atlas] Restored the existing validated census from " +
                Path.GetFileName(path) + "; identities=" +
                result.Identities.Count.ToString(CultureInfo.InvariantCulture) +
                ", fixedRect=" + fixedCount.ToString(CultureInfo.InvariantCulture) +
                ", stockSlots=" + result.StockSlotOutcomes.Count.ToString(CultureInfo.InvariantCulture) +
                ", slotRefs=" + slots.ToString(CultureInfo.InvariantCulture) + ".");
            return result;
        }
        private static void ValidateCensus(PortableRuntimeV2StageDR2CResult census)
        {
            if (census == null || !census.EnumerationComplete ||
                !census.ClimateClosureComplete || !census.EffectiveIdentityClosureComplete ||
                !census.FixedRectClassificationComplete || !census.FullCorpusOutcomeProjectionComplete ||
                !string.IsNullOrEmpty(census.FailureReason) || census.Identities == null ||
                census.StockSlotOutcomes == null ||
                census.Identities.Count != census.UnionEffectiveIdentityCount)
                throw new InvalidOperationException("The retained D-R2C census is incomplete or inconsistent.");
        }

        private static bool TryBuildCandidate(
            DaggerfallUnity dfUnity,
            PortableRuntimeV2StageDR2CIdentity identity,
            Material compatibilityMaterial,
            out Candidate candidate,
            out string failure)
        {
            candidate = null;
            failure = null;
            PortableRuntimeV2StageDSourcePixels source;
            string sourceError;
            if (!PortableRuntimeV2StageDSourceAudit.TryLoadOpaqueSource(
                    dfUnity, identity.TextureArchive, identity.TextureRecord, identity.Frame,
                    out source, out sourceError) || source == null || !source.IsValid)
            {
                failure = "AUDITED_SOURCE_DECODE_FAILED";
                return false;
            }

            FilterMode filter;
            TextureWrapMode wrap;
            if (!Enum.TryParse(identity.FilterMode, true, out filter) ||
                !Enum.TryParse(identity.WrapMode, true, out wrap) ||
                identity.ContentHash == 0 || source.ContentHash != identity.ContentHash ||
                source.Width != identity.Width || source.Height != identity.Height ||
                source.SourceMipCount != identity.MipmapCount ||
                source.SourceFilterMode != FilterMode.Point || filter != FilterMode.Point ||
                wrap != TextureWrapMode.Repeat ||
                source.SourceWrapModeU != TextureWrapMode.Repeat ||
                source.SourceWrapModeV != TextureWrapMode.Repeat ||
                !source.IsSrgb || !identity.IsSrgb || identity.AlphaClass != "Opaque" ||
                source.SourceMipPixels == null ||
                source.SourceMipPixels.Length != source.SourceMipCount ||
                identity.Mips == null || identity.Mips.Count != source.SourceMipCount)
            {
                failure = "SOURCE_IDENTITY_OR_SAMPLER_MISMATCH";
                return false;
            }

            int fullMipCount = FloorLog2(Math.Max(source.Width, source.Height)) + 1;
            if (source.SourceMipCount != fullMipCount)
            {
                failure = "SOURCE_MIP_CHAIN_INCOMPLETE";
                return false;
            }
            for (int mip = 0; mip < source.SourceMipCount; mip++)
            {
                PortableRuntimeV2StageDR2CIdentityMip censusMip = identity.Mips[mip];
                int width = Math.Max(1, source.Width >> mip);
                int height = Math.Max(1, source.Height >> mip);
                if (censusMip == null || censusMip.Level != mip ||
                    censusMip.Width != width || censusMip.Height != height)
                {
                    failure = "CENSUS_MIP_DIMENSION_MISMATCH";
                    return false;
                }
            }

            Material stockMaterial = dfUnity.MaterialReader.GetMaterial(
                identity.TextureArchive, identity.TextureRecord, identity.Frame);
            Texture2D texture = stockMaterial == null ? null : stockMaterial.mainTexture as Texture2D;
            if (texture == null)
            {
                failure = "STOCK_MATERIAL_TEXTURE_UNAVAILABLE";
                return false;
            }
            if (texture.width != source.Width ||
                texture.height != source.Height || texture.mipmapCount != source.SourceMipCount ||
                texture.filterMode != FilterMode.Point ||
                texture.wrapModeU != TextureWrapMode.Repeat ||
                texture.wrapModeV != TextureWrapMode.Repeat ||
                !texture.isDataSRGB || texture.anisoLevel > 1 ||
                Mathf.Abs(texture.mipMapBias) > 0.000001f)
            {
                failure = "STOCK_TEXTURE_SAMPLER_OR_MIP_MISMATCH";
                return false;
            }

            // The stock MaterialReader cache is normally GPU-only. The source audit above
            // decodes the same archive identity through TextureReader with stayReadable=true;
            // when the cached material is readable, additionally prove its complete chain.
            if (texture.isReadable)
            {
                Color32[][] stockMips = new Color32[texture.mipmapCount][];
                for (int mip = 0; mip < texture.mipmapCount; mip++)
                {
                    int width = Math.Max(1, texture.width >> mip);
                    int height = Math.Max(1, texture.height >> mip);
                    Color32[] stock;
                    try { stock = texture.GetPixels32(mip); }
                    catch { failure = "STOCK_TEXTURE_MIP_PIXELS_UNREADABLE"; return false; }
                    Color32[] audited = source.SourceMipPixels[mip];
                    if (stock == null || audited == null ||
                        stock.Length != width * height || audited.Length != width * height ||
                        PortableRuntimeV2StageDHash.HashPixels(width, height, stock) !=
                        PortableRuntimeV2StageDHash.HashPixels(width, height, audited))
                    {
                        failure = "STOCK_TEXTURE_MIP_CHAIN_DIFFERS_FROM_AUDIT";
                        return false;
                    }
                    stockMips[mip] = stock;
                }
                ulong stockMipHash =
                    PortableRuntimeV2CombinedModelsAtlasArrayData.ComputeMipChainHash(
                        texture.width, texture.height, stockMips);
                if (stockMipHash !=
                    PortableRuntimeV2CombinedModelsAtlasArrayData.ComputeSourceMipChainHash(source))
                {
                    failure = "SOURCE_MIP_CHAIN_HASH_MISMATCH";
                    return false;
                }
            }
            ulong sourceMipHash =
                PortableRuntimeV2CombinedModelsAtlasArrayData.ComputeSourceMipChainHash(source);
            if (sourceMipHash == 0)
            {
                failure = "SOURCE_MIP_CHAIN_HASH_MISMATCH";
                return false;
            }
            string stockShader = stockMaterial.shader == null ? string.Empty : stockMaterial.shader.name;
            if (stockShader != MaterialReader._DaggerfallDefaultShaderName &&
                stockShader != PortableRuntimeV2RK3326Profile.StaticShaderName)
            {
                failure = "STOCK_SHADER_NOT_TRANSLATABLE_TO_STATIC_ATLAS";
                return false;
            }
            Color tint = stockMaterial.HasProperty("_Color")
                ? stockMaterial.GetColor("_Color")
                : Color.clear;
            if (!stockMaterial.HasProperty("_MainTex") ||
                !stockMaterial.HasProperty("_Color") ||
                stockMaterial.mainTexture != texture ||
                stockMaterial.renderQueue != PortableRuntimeV2CombinedModelsAtlasRules.AtlasOpaqueRenderQueue ||
                stockMaterial.GetTag("RenderType", false) != "Opaque" ||
                stockMaterial.IsKeywordEnabled("_EMISSION") ||
                stockMaterial.IsKeywordEnabled("_NORMALMAP") ||
                stockMaterial.IsKeywordEnabled("_PARALLAXMAP") ||
                stockMaterial.IsKeywordEnabled("_METALLICGLOSSMAP") ||
                !IsWhiteColor(tint))
            {
                failure = "STOCK_MATERIAL_NOT_ORDINARY_OPAQUE";
                return false;
            }

            compatibilityMaterial.SetTexture("_MainTex", texture);
            compatibilityMaterial.SetColor("_Color", tint);
            compatibilityMaterial.renderQueue = stockMaterial.renderQueue;
            ulong compatibilityHash;
            if (!PortableRuntimeV2CombinedModelsAtlasRules.TryComputeCompatibilityHash(
                    compatibilityMaterial, texture, out compatibilityHash))
            {
                failure = "ARRAY_COMPATIBILITY_CONTRACT_REJECTED";
                return false;
            }

            candidate = new Candidate
            {
                Identity = identity,
                Source = source,
                CompatibilityHash = compatibilityHash,
                SourceMipHash = sourceMipHash,
                AnisoLevel = texture.anisoLevel,
            };
            return true;
        }

        private static void GetPaddedFamilyDimensions(
            int sourceWidth, int sourceHeight, out int arrayWidth, out int arrayHeight)
        {
            int extent = Math.Max(sourceWidth, sourceHeight);
            if (sourceHeight == 128 && sourceWidth <= 64)
            {
                arrayWidth = 64;
                arrayHeight = 128;
                return;
            }
            if (extent == 16)
            {
                arrayWidth = 16;
                arrayHeight = 16;
                return;
            }
            if (extent <= 32)
            {
                arrayWidth = 32;
                arrayHeight = 32;
                return;
            }
            if (extent <= 64)
            {
                arrayWidth = 64;
                arrayHeight = 64;
                return;
            }
            throw new InvalidOperationException(
                "Source dimensions are outside the four audited padded array families: " +
                sourceWidth.ToString(CultureInfo.InvariantCulture) + "x" +
                sourceHeight.ToString(CultureInfo.InvariantCulture));
        }

        private static List<Family> BuildFamilies(Dictionary<string, Candidate> candidates)
        {
            Dictionary<string, Family> groups =
                new Dictionary<string, Family>(StringComparer.Ordinal);
            foreach (KeyValuePair<string, Candidate> pair in candidates)
            {
                Candidate candidate = pair.Value;
                int width;
                int height;
                GetPaddedFamilyDimensions(candidate.Source.Width, candidate.Source.Height, out width, out height);
                int mips = FloorLog2(Math.Max(width, height)) + 1;
                if (candidate.Source.SourceMipCount != mips ||
                    width > MaxArrayDimension || height > MaxArrayDimension)
                    throw new InvalidOperationException("Source cannot fit a complete padded mip family: " + pair.Key);
                string key = width.ToString(CultureInfo.InvariantCulture) + "x" +
                    height.ToString(CultureInfo.InvariantCulture) + ":" +
                    mips.ToString(CultureInfo.InvariantCulture) + ":" +
                    candidate.CompatibilityHash.ToString("X16", CultureInfo.InvariantCulture);
                Family family;
                if (!groups.TryGetValue(key, out family))
                {
                    family = new Family
                    {
                        Width = width,
                        Height = height,
                        MipCount = mips,
                        AnisoLevel = candidate.AnisoLevel,
                        CompatibilityHash = candidate.CompatibilityHash,
                    };
                    groups.Add(key, family);
                }
                else if (family.AnisoLevel != candidate.AnisoLevel)
                    throw new InvalidOperationException("A family has inconsistent anisotropy.");
                family.Sources.Add(candidate);
            }

            List<Family> result = new List<Family>(groups.Values);
            result.Sort(delegate(Family a, Family b)
            {
                int cmp = a.Width.CompareTo(b.Width);
                if (cmp != 0) return cmp;
                cmp = a.Height.CompareTo(b.Height);
                if (cmp != 0) return cmp;
                return a.CompatibilityHash.CompareTo(b.CompatibilityHash);
            });
            for (int i = 0; i < result.Count; i++)
            {
                Family family = result[i];
                family.Index = i;
                family.Sources.Sort(delegate(Candidate a, Candidate b)
                {
                    return string.Compare(a.Identity.Key, b.Identity.Key, StringComparison.Ordinal);
                });
                for (int s = 0; s < family.Sources.Count; s++)
                {
                    family.Sources[s].FamilyIndex = i;
                    family.Sources[s].SliceIndex = s;
                }
            }
            return result;
        }

        private static void ValidateFamilyContract(List<Family> families)
        {
            int[,] expected = { { 16, 16, 1, 5 }, { 32, 32, 22, 6 },
                { 64, 64, 215, 7 }, { 64, 128, 200, 8 } };
            if (families == null || families.Count != expected.GetLength(0))
                throw new InvalidOperationException("Expected exactly four padded source-mip families.");
            for (int i = 0; i < families.Count; i++)
            {
                Family f = families[i];
                if (f.Width != expected[i, 0] || f.Height != expected[i, 1] ||
                    f.Sources.Count != expected[i, 2] || f.MipCount != expected[i, 3])
                    throw new InvalidOperationException(
                        "Padded family contract mismatch: " + FormatFamilies(families));
                for (int s = 0; s < f.Sources.Count; s++)
                {
                    Candidate c = f.Sources[s];
                    if (c.CompatibilityHash != f.CompatibilityHash ||
                        c.Source.SourceMipCount != f.MipCount ||
                        c.Source.SourceFilterMode != FilterMode.Point ||
                        c.Source.SourceWrapModeU != TextureWrapMode.Repeat ||
                        c.Source.SourceWrapModeV != TextureWrapMode.Repeat ||
                        !c.Source.IsSrgb)
                        throw new InvalidOperationException("A source violates its family sampler or mip contract.");
                }
            }
        }

        private static Proof ProveAllSlices(List<Family> families)
        {
            Proof proof = new Proof();
            float[] uv = { -7.5f, -3.75f, -2f, -1.25f, -1f, -0.75f, -0.125f,
                0f, 0.125f, 0.5f, 0.875f, 1f, 1.125f, 2.75f, 5.5f };
            float[] scales = { -2f, -0.5f, 0.5f, 1f, 2f };
            float[] offsets = { -1.375f, -0.25f, 0f, 0.375f, 2.125f };

            for (int fi = 0; fi < families.Count; fi++)
            {
                Family family = families[fi];
                for (int si = 0; si < family.Sources.Count; si++)
                {
                    Candidate c = family.Sources[si];
                    ulong sourceHash;
                    string error;
                    if (!PortableRuntimeV2CombinedModelsAtlasArrayData.TryBuildPaddedRepeatSlice(
                            c.Source, family.Width, family.Height,
                            out c.PaddedMips, out sourceHash, out c.PaddedMipHash, out error) ||
                        sourceHash != c.SourceMipHash || c.PaddedMips.Length != family.MipCount)
                        throw new InvalidOperationException(
                            "Could not prove complete source mip slice " + c.Identity.Key + ": " + error);

                    for (int mip = 0; mip < family.MipCount; mip++)
                    {
                        int sw = Math.Max(1, c.Source.Width >> mip);
                        int sh = Math.Max(1, c.Source.Height >> mip);
                        int aw = Math.Max(1, family.Width >> mip);
                        int ah = Math.Max(1, family.Height >> mip);
                        Color32[] src = c.Source.SourceMipPixels[mip];
                        Color32[] dst = c.PaddedMips[mip];
                        if (src == null || dst == null || src.Length != sw * sh ||
                            dst.Length != aw * ah || aw % sw != 0 || ah % sh != 0)
                            throw new InvalidOperationException("Invalid source/output mip shape: " + c.Identity.Key);

                        proof.SourceMipLevels++;
                        proof.SourceMipTexels += src.Length;

                        for (int y = 0; y < ah; y++)
                            for (int x = 0; x < aw; x++)
                            {
                                Color32 expected = src[(y % sh) * sw + (x % sw)];
                                if (!SameColor(dst[y * aw + x], expected))
                                    throw new InvalidOperationException(
                                        "Array mip texel differs from retained source data: " + c.Identity.Key);
                                proof.PaddedMipTexels++;
                            }

                        for (int y = 0; y < ah; y++)
                            for (int x = 0; x + sw < aw; x++)
                            {
                                if (!SameColor(dst[y * aw + x], dst[y * aw + x + sw]))
                                    throw new InvalidOperationException("Horizontal Repeat seam mismatch.");
                                proof.RepeatPairs++;
                            }
                        for (int y = 0; y + sh < ah; y++)
                            for (int x = 0; x < aw; x++)
                            {
                                if (!SameColor(dst[y * aw + x], dst[(y + sh) * aw + x]))
                                    throw new InvalidOperationException("Vertical Repeat seam mismatch.");
                                proof.RepeatPairs++;
                            }

                        if (mip == family.MipCount - 1)
                        {
                            if (aw != 1 || ah != 1 || sw != 1 || sh != 1 ||
                                !SameColor(dst[0], src[0]))
                                throw new InvalidOperationException("Terminal source mip was changed.");
                            proof.TerminalMipChecks++;
                        }

                        Vector2 uvScale = PortableRuntimeV2CombinedModelsAtlasArrayData.ComputeUvScale(sw, sh, aw, ah);
                        for (int n = 0; n < uv.Length; n++)
                            for (int ts = 0; ts < scales.Length; ts++)
                                for (int to = 0; to < offsets.Length; to++)
                                {
                                    float rawU = uv[n] * scales[ts] + offsets[to];
                                    float rawV = uv[(n * 7 + 3) % uv.Length] *
                                        scales[(ts + 2) % scales.Length] +
                                        offsets[(to + 1) % offsets.Length];
                                    float ru = Repeat01(rawU);
                                    float rv = Repeat01(rawV);
                                    int sx = PointIndex(ru, sw);
                                    int sy = PointIndex(rv, sh);
                                    int ax = PointIndex(ru * uvScale.x, aw);
                                    int ay = PointIndex(rv * uvScale.y, ah);
                                    if (sx != ax || sy != ay ||
                                        !SameColor(src[sy * sw + sx], dst[ay * aw + ax]))
                                        throw new InvalidOperationException(
                                            "Transformed UV selected a different source texel: " + c.Identity.Key);
                                    proof.UvChecks++;
                                }
                    }

                    Vector2 baseScale =
                        PortableRuntimeV2CombinedModelsAtlasArrayData.ComputeUvScale(
                            c.Source.Width, c.Source.Height, family.Width, family.Height);
                    for (int level = 0; level < family.MipCount; level++)
                    {
                        float footprint = Mathf.Pow(2f, level);
                        Vector2 dx = c.Source.Width >= c.Source.Height
                            ? new Vector2(footprint / c.Source.Width, 0f)
                            : new Vector2(0.25f / c.Source.Width, 0f);
                        Vector2 dy = c.Source.Height > c.Source.Width
                            ? new Vector2(0f, footprint / c.Source.Height)
                            : new Vector2(0f, 0.25f / c.Source.Height);
                        for (int ts = 0; ts < scales.Length; ts++)
                        {
                            Vector2 scaledDx = dx * scales[ts];
                            Vector2 scaledDy = dy * scales[(ts + 1) % scales.Length];
                            Vector2 arrayDx =
                                PortableRuntimeV2CombinedModelsAtlasArrayData.ScaleGradient(scaledDx, baseScale);
                            Vector2 arrayDy =
                                PortableRuntimeV2CombinedModelsAtlasArrayData.ScaleGradient(scaledDy, baseScale);
                            float sourceLod =
                                PortableRuntimeV2CombinedModelsAtlasArrayData.ComputeSourceSpaceLod(
                                    scaledDx, scaledDy, c.Source.Width, c.Source.Height, c.Source.SourceMipCount);
                            float arrayLod =
                                PortableRuntimeV2CombinedModelsAtlasArrayData.ComputeSourceSpaceLod(
                                    arrayDx, arrayDy, family.Width, family.Height, family.MipCount);
                            if (Mathf.Abs(sourceLod - arrayLod) > 0.00001f)
                                throw new InvalidOperationException("Padded UV scaling changed source-space LOD.");
                            proof.LodChecks++;
                        }
                    }
                }
            }
            if (proof.TerminalMipChecks != ExpectedSources)
                throw new InvalidOperationException("Terminal mip coverage is not 438/438.");
            return proof;
        }

        private static Texture2DArray PersistArray(
            string path,
            Family family,
            List<string> created)
        {
            Texture2DArray existing = AssetDatabase.LoadAssetAtPath<Texture2DArray>(path);
            if (existing != null)
            {
                if (!ArrayMatches(existing, family))
                    throw new InvalidOperationException("Existing content-addressed array failed verification: " + path);
                return existing;
            }
            if (AssetDatabase.LoadMainAssetAtPath(path) != null)
                throw new InvalidOperationException("An unrelated asset occupies " + path);

            Texture2DArray array = new Texture2DArray(
                family.Width, family.Height, family.Sources.Count, TextureFormat.RGBA32, true, false);
            array.name = Path.GetFileNameWithoutExtension(path);
            array.wrapModeU = TextureWrapMode.Clamp;
            array.wrapModeV = TextureWrapMode.Clamp;
            array.wrapModeW = TextureWrapMode.Clamp;
            array.filterMode = FilterMode.Point;
            array.anisoLevel = family.AnisoLevel;
            array.mipMapBias = 0f;
            for (int slice = 0; slice < family.Sources.Count; slice++)
            {
                Candidate c = family.Sources[slice];
                if (c.PaddedMips == null || c.PaddedMips.Length != family.MipCount)
                {
                    UnityEngine.Object.DestroyImmediate(array);
                    throw new InvalidOperationException("Missing proven mip chain for " + c.Identity.Key);
                }
                for (int mip = 0; mip < family.MipCount; mip++)
                    array.SetPixels32(c.PaddedMips[mip], slice, mip);
            }
            array.Apply(false, false);
            if (!ArrayMatches(array, family))
            {
                UnityEngine.Object.DestroyImmediate(array);
                throw new InvalidOperationException("Generated array failed all-slice/all-mip verification.");
            }
            AssetDatabase.CreateAsset(array, path);
            created.Add(path);
            AssetDatabase.SaveAssets();
            Texture2DArray persisted = AssetDatabase.LoadAssetAtPath<Texture2DArray>(path);
            if (persisted == null || !ArrayMatches(persisted, family))
                throw new InvalidOperationException("Persisted array failed all-slice/all-mip verification: " + path);
            return persisted;
        }

        private static bool ArrayMatches(Texture2DArray array, Family family)
        {
            if (array == null || array.width != family.Width || array.height != family.Height ||
                array.depth != family.Sources.Count || array.mipmapCount != family.MipCount ||
                array.format != TextureFormat.RGBA32 || !array.isDataSRGB ||
                array.filterMode != FilterMode.Point || array.anisoLevel != family.AnisoLevel ||
                Mathf.Abs(array.mipMapBias) > 0.000001f ||
                array.wrapModeU != TextureWrapMode.Clamp ||
                array.wrapModeV != TextureWrapMode.Clamp ||
                array.wrapModeW != TextureWrapMode.Clamp)
                return false;
            try
            {
                for (int s = 0; s < family.Sources.Count; s++)
                    for (int mip = 0; mip < family.MipCount; mip++)
                    {
                        Color32[] actual = array.GetPixels32(s, mip);
                        Color32[] expected = family.Sources[s].PaddedMips[mip];
                        if (actual == null || expected == null || actual.Length != expected.Length)
                            return false;
                        for (int p = 0; p < actual.Length; p++)
                            if (!SameColor(actual[p], expected[p]))
                                return false;
                    }
                return true;
            }
            catch { return false; }
        }

        private static Material PersistMaterial(
            string path,
            string name,
            Shader shader,
            Texture2DArray array,
            Family family,
            List<string> created)
        {
            Material existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null)
            {
                if (!MaterialMatches(existing, shader, array, family))
                    throw new InvalidOperationException("Existing family material failed verification: " + path);
                return existing;
            }
            if (AssetDatabase.LoadMainAssetAtPath(path) != null)
                throw new InvalidOperationException("An unrelated asset occupies " + path);

            Material material = new Material(shader);
            material.name = name;
            material.SetTexture("_AtlasArray", array);
            material.SetVector("_ArraySize", new Vector4(
                family.Width, family.Height, 1f / family.Width, 1f / family.Height));
            material.SetFloat("_AtlasMipCount", family.MipCount);
            material.renderQueue = PortableRuntimeV2CombinedModelsAtlasRules.AtlasOpaqueRenderQueue;
            AssetDatabase.CreateAsset(material, path);
            created.Add(path);
            AssetDatabase.SaveAssets();
            Material persisted = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (persisted == null || !MaterialMatches(persisted, shader, array, family))
                throw new InvalidOperationException("Persisted family material failed verification: " + path);
            return persisted;
        }

        private static bool MaterialMatches(
            Material material, Shader shader, Texture2DArray array, Family family)
        {
            if (material == null || material.shader != shader || !shader.isSupported ||
                !material.HasProperty("_AtlasArray") || !material.HasProperty("_ArraySize") ||
                !material.HasProperty("_AtlasMipCount") ||
                material.GetTexture("_AtlasArray") != array ||
                material.renderQueue != PortableRuntimeV2CombinedModelsAtlasRules.AtlasOpaqueRenderQueue)
                return false;
            Vector4 size = material.GetVector("_ArraySize");
            return Mathf.Abs(size.x - family.Width) < 0.0001f &&
                Mathf.Abs(size.y - family.Height) < 0.0001f &&
                Mathf.Abs(material.GetFloat("_AtlasMipCount") - family.MipCount) < 0.0001f;
        }

        private static void PublishCatalog(
            List<PortableRuntimeV2CombinedModelsAtlasCatalog.Page> pages,
            List<PortableRuntimeV2CombinedModelsAtlasCatalog.Entry> entries,
            ulong generationHash)
        {
            PortableRuntimeV2CombinedModelsAtlasCatalog candidate =
                ScriptableObject.CreateInstance<PortableRuntimeV2CombinedModelsAtlasCatalog>();
            candidate.name = "CombinedModelsAtlasCatalog";
            candidate.SetArrayCookedData(MaxArrayDimension, pages.ToArray(), entries.ToArray());
            string error;
            if (!candidate.ValidateCatalog(out error))
            {
                UnityEngine.Object.DestroyImmediate(candidate);
                throw new InvalidOperationException("Catalog failed validation before staging: " + error);
            }

            string token = Guid.NewGuid().ToString("N");
            string staged = StagingFolder + "/ArrayAtlasCatalog_" + token + ".asset";
            string backup = StagingFolder + "/PreviousArrayAtlasCatalog_" + token + ".asset";
            AssetDatabase.CreateAsset(candidate, staged);
            AssetDatabase.SaveAssets();
            PortableRuntimeV2CombinedModelsAtlasCatalog stagedCatalog =
                AssetDatabase.LoadAssetAtPath<PortableRuntimeV2CombinedModelsAtlasCatalog>(staged);
            if (stagedCatalog == null || !stagedCatalog.ValidateCatalog(out error))
                throw new InvalidOperationException("Staged catalog did not round-trip: " + error);

            bool oldMoved = false;
            bool newMoved = false;
            try
            {
                if (AssetDatabase.LoadMainAssetAtPath(CatalogPath) != null)
                {
                    string moveError = AssetDatabase.MoveAsset(CatalogPath, backup);
                    if (!string.IsNullOrEmpty(moveError))
                        throw new InvalidOperationException("Could not preserve prior catalog: " + moveError);
                    oldMoved = true;
                }
                string publishError = AssetDatabase.MoveAsset(staged, CatalogPath);
                if (!string.IsNullOrEmpty(publishError))
                    throw new InvalidOperationException("Could not publish catalog: " + publishError);
                newMoved = true;
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);

                PortableRuntimeV2CombinedModelsAtlasCatalog published =
                    AssetDatabase.LoadAssetAtPath<PortableRuntimeV2CombinedModelsAtlasCatalog>(CatalogPath);
                if (published == null || !published.ValidateCatalog(out error) ||
                    published.PageCount != pages.Count || published.EntryCount != entries.Count)
                    throw new InvalidOperationException("Published catalog failed validation: " + error);
                for (int i = 0; i < pages.Count; i++)
                    if (published.Pages[i].AtlasHash != pages[i].AtlasHash)
                        throw new InvalidOperationException("Published family hash changed during catalog move.");
                PortableRuntimeV2CombinedModelsAtlasTarget.ReloadCatalogAndRefreshTargets();
                Debug.Log(
                    "[Global CombinedModels Array Atlas] active generation=0x" +
                    generationHash.ToString("X16", CultureInfo.InvariantCulture) +
                    "; previous catalog preserved=" + oldMoved.ToString());
            }
            catch
            {
                if (newMoved)
                {
                    string rollbackError = AssetDatabase.MoveAsset(CatalogPath, staged);
                    if (!string.IsNullOrEmpty(rollbackError))
                        Debug.LogError("[Global CombinedModels Array Atlas] Candidate rollback failed: " + rollbackError);
                }
                if (oldMoved)
                {
                    string restoreError = AssetDatabase.MoveAsset(backup, CatalogPath);
                    if (!string.IsNullOrEmpty(restoreError))
                        Debug.LogError("[Global CombinedModels Array Atlas] Previous catalog restore failed: " + restoreError);
                }
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);
                throw;
            }
        }

        private static Projection RecomputeProjection(
            PortableRuntimeV2StageDR2CResult census,
            Dictionary<string, Candidate> candidates)
        {
            string auditPath = FindBaselineAudit(census.CensusIdentityHash);
            if (string.IsNullOrEmpty(auditPath))
                throw new InvalidOperationException("The matching pre-array audit is unavailable for projection comparison.");

            Dictionary<string, PortableRuntimeV2StageDR2CStockSlotOutcomeRow> censusRows =
                new Dictionary<string, PortableRuntimeV2StageDR2CStockSlotOutcomeRow>(StringComparer.Ordinal);
            for (int i = 0; i < census.StockSlotOutcomes.Count; i++)
            {
                PortableRuntimeV2StageDR2CStockSlotOutcomeRow row = census.StockSlotOutcomes[i];
                string key = SlotKey(row.Climate, row.Season, row.BlockName,
                    row.StockMaterialKey, row.EffectiveIdentityKey);
                if (censusRows.ContainsKey(key))
                    throw new InvalidOperationException("Duplicate stock-slot projection row in census.");
                censusRows.Add(key, row);
            }

            Dictionary<string, long> oldGroups = new Dictionary<string, long>(StringComparer.Ordinal);
            Dictionary<string, long> arrayGroups = new Dictionary<string, long>(StringComparer.Ordinal);
            HashSet<string> blockGroups = new HashSet<string>(StringComparer.Ordinal);
            HashSet<string> matched = new HashSet<string>(StringComparer.Ordinal);
            Projection projection = new Projection();
            string[] lines = File.ReadAllLines(ResolveProjectPath(auditPath));
            for (int i = 0; i < lines.Length; i++)
            {
                string[] f = lines[i].Split('\t');
                if (f.Length < 13 || f[0] != "stockSlot" || f[1] == "climate")
                    continue;
                int materialKey = ParseInt(f[4], "stock material key");
                string key = SlotKey(f[1], f[2], f[3], materialKey, f[5]);
                PortableRuntimeV2StageDR2CStockSlotOutcomeRow row;
                if (!censusRows.TryGetValue(key, out row) || !matched.Add(key))
                    throw new InvalidOperationException("The prior stock-slot audit does not join to the census.");
                long weight = ParseLong(f[9], "slot placement weight");
                int oldPage = ParseInt(f[12], "current page index");
                string blockKey = BlockKey(f[1], f[2], f[3]);
                blockGroups.Add(blockKey);
                if (f[7] == "ATLAS")
                {
                    if (oldPage < 0) throw new InvalidOperationException("Current ATLAS row has no page index.");
                    AddGroup(oldGroups, blockKey + "|" + oldPage.ToString(CultureInfo.InvariantCulture), weight);
                    AddTotals(projection.CurrentAtlas, weight, ParseLong(f[10], "source units"),
                        ParseLong(f[11], "triangles"));
                }
                else if (f[7] == "NATIVE_NPOT")
                    AddTotals(projection.CurrentNative, weight, ParseLong(f[10], "source units"),
                        ParseLong(f[11], "triangles"));
                else if (f[7] == "LEGACY_FALLBACK")
                    AddTotals(projection.CurrentLegacy, weight, ParseLong(f[10], "source units"),
                        ParseLong(f[11], "triangles"));

                Candidate candidate;
                if (candidates.TryGetValue(row.EffectiveIdentityKey ?? string.Empty, out candidate))
                    AddGroup(arrayGroups, blockKey + "|" +
                        candidate.FamilyIndex.ToString(CultureInfo.InvariantCulture),
                        row.SlotPlacementReferences);
            }
            if (matched.Count != censusRows.Count)
                throw new InvalidOperationException("Pre-array audit/census slot rows do not close.");

            projection.BlockGroups = blockGroups.Count;
            projection.CurrentGroups = oldGroups.Count;
            projection.CurrentWeightedGroups = SumGroups(oldGroups);
            projection.ArrayGroups = arrayGroups.Count;
            projection.ArrayWeightedGroups = SumGroups(arrayGroups);

            if (string.Equals(NormalizeHash(census.CensusIdentityHash), ExpectedCensusHash,
                StringComparison.OrdinalIgnoreCase) &&
                (projection.BlockGroups != 3442 || projection.CurrentGroups != 12923 ||
                 projection.CurrentWeightedGroups != 366810 || projection.ArrayGroups != 8668 ||
                 projection.ArrayWeightedGroups != 239238))
                throw new InvalidOperationException(
                    "Array projection differs from audited mapping: groups=" +
                    projection.BlockGroups.ToString(CultureInfo.InvariantCulture) +
                    ", old=" + projection.CurrentGroups.ToString(CultureInfo.InvariantCulture) + "/" +
                    projection.CurrentWeightedGroups.ToString(CultureInfo.InvariantCulture) +
                    ", array=" + projection.ArrayGroups.ToString(CultureInfo.InvariantCulture) + "/" +
                    projection.ArrayWeightedGroups.ToString(CultureInfo.InvariantCulture));
            return projection;
        }

        private static string BuildCoverage(
            PortableRuntimeV2StageDR2CResult census,
            Dictionary<string, PortableRuntimeV2StageDR2CIdentity> identities,
            Dictionary<string, Candidate> candidates,
            Dictionary<string, string> failures,
            Projection projection)
        {
            long slots = 0, units = 0, triangles = 0;
            for (int i = 0; i < census.StockSlotOutcomes.Count; i++)
            {
                PortableRuntimeV2StageDR2CStockSlotOutcomeRow row = census.StockSlotOutcomes[i];
                if (row == null || string.IsNullOrEmpty(row.Outcome) ||
                    row.SlotPlacementReferences < 0 || row.SourceUnitPlacementReferences < 0 ||
                    row.TriangleReferences < 0)
                    throw new InvalidOperationException("The stock-slot census contains an invalid row.");
                slots += row.SlotPlacementReferences;
                units += row.SourceUnitPlacementReferences;
                triangles += row.TriangleReferences;

                string key = row.EffectiveIdentityKey ?? string.Empty;
                PortableRuntimeV2StageDR2CIdentity identity;
                bool fixedRect = identities.TryGetValue(key, out identity) &&
                    identity != null && identity.FixedRectExact;
                Candidate candidate;
                if (fixedRect && candidates.TryGetValue(key, out candidate))
                    AddTotals(projection.ArrayAtlas, row.SlotPlacementReferences,
                        row.SourceUnitPlacementReferences, row.TriangleReferences);
                else if (!fixedRect && row.Outcome == "NATIVE_NPOT_CONTRACT_CANDIDATE")
                    AddTotals(projection.ArrayNative, row.SlotPlacementReferences,
                        row.SourceUnitPlacementReferences, row.TriangleReferences);
                else
                    AddTotals(projection.ArrayLegacy, row.SlotPlacementReferences,
                        row.SourceUnitPlacementReferences, row.TriangleReferences);
            }
            if (slots != census.FullCorpusStockSlotPlacementReferences ||
                projection.ArrayAtlas.Slots + projection.ArrayNative.Slots + projection.ArrayLegacy.Slots != slots ||
                projection.ArrayAtlas.Units + projection.ArrayNative.Units + projection.ArrayLegacy.Units != units ||
                projection.ArrayAtlas.Triangles + projection.ArrayNative.Triangles +
                    projection.ArrayLegacy.Triangles != triangles)
                throw new InvalidOperationException("New array/native/legacy disposition does not reconcile.");

            bool atlasSame = SameTotals(projection.CurrentAtlas, projection.ArrayAtlas);
            bool nativeSame = SameTotals(projection.CurrentNative, projection.ArrayNative);
            bool fallbackSame = SameTotals(projection.CurrentLegacy, projection.ArrayLegacy);
            string change = atlasSame && nativeSame && fallbackSame
                ? "fallback delta=none versus the prior catalog"
                : "fallback delta prior->array atlas=" + TotalsText(projection.CurrentAtlas) + "->" +
                    TotalsText(projection.ArrayAtlas) + "; native=" + TotalsText(projection.CurrentNative) +
                    "->" + TotalsText(projection.ArrayNative) + "; legacy=" +
                    TotalsText(projection.CurrentLegacy) + "->" + TotalsText(projection.ArrayLegacy);
            return "array=" + TotalsText(projection.ArrayAtlas) +
                "; native-NPOT=" + TotalsText(projection.ArrayNative) +
                "; legacy-fallback=" + TotalsText(projection.ArrayLegacy) +
                "; total=" + slots.ToString(CultureInfo.InvariantCulture) + "/" +
                units.ToString(CultureInfo.InvariantCulture) + "/" +
                triangles.ToString(CultureInfo.InvariantCulture) + "; " + change;
        }

        private static string BuildManifest(
            PortableRuntimeV2StageDR2CResult census,
            Dictionary<string, PortableRuntimeV2StageDR2CIdentity> identities,
            Dictionary<string, Candidate> candidates,
            Dictionary<string, string> failures,
            List<Family> families,
            ulong generation,
            string generationFolder,
            Proof proof,
            Projection projection,
            string coverage)
        {
            StringBuilder b = new StringBuilder(1024 * 1024);
            Row(b, "meta", "schemaVersion", "3");
            Row(b, "meta", "layout", PortableRuntimeV2CombinedModelsAtlasArrayData.LayoutSemanticVersion);
            Row(b, "meta", "censusIdentityHash", census.CensusIdentityHash ?? "");
            Row(b, "meta", "generationHash", "0x" + generation.ToString("X16", CultureInfo.InvariantCulture));
            Row(b, "meta", "catalogAsset", CatalogPath);
            Row(b, "meta", "generationFolder", generationFolder);
            Row(b, "meta", "families", FormatFamilies(families));
            Row(b, "meta", "proof", "sourceMipLevels=" + proof.SourceMipLevels.ToString(CultureInfo.InvariantCulture) +
                ";sourceMipTexels=" + proof.SourceMipTexels.ToString(CultureInfo.InvariantCulture) +
                ";paddedMipTexels=" + proof.PaddedMipTexels.ToString(CultureInfo.InvariantCulture) +
                ";repeatPairs=" + proof.RepeatPairs.ToString(CultureInfo.InvariantCulture) +
                ";transformedUv=" + proof.UvChecks.ToString(CultureInfo.InvariantCulture) +
                ";sourceSpaceLod=" + proof.LodChecks.ToString(CultureInfo.InvariantCulture) +
                ";terminalMips=" + proof.TerminalMipChecks.ToString(CultureInfo.InvariantCulture));
            Row(b, "meta", "projection",
                "groups=" + projection.BlockGroups.ToString(CultureInfo.InvariantCulture) +
                ";current=" + projection.CurrentGroups.ToString(CultureInfo.InvariantCulture) + "/" +
                projection.CurrentWeightedGroups.ToString(CultureInfo.InvariantCulture) +
                ";array=" + projection.ArrayGroups.ToString(CultureInfo.InvariantCulture) + "/" +
                projection.ArrayWeightedGroups.ToString(CultureInfo.InvariantCulture));
            Row(b, "meta", "coverage", coverage);

            Row(b, "family", "index", "width", "height", "depth", "mips",
                "compatibilityHash", "familyHash");
            for (int i = 0; i < families.Count; i++)
            {
                Family f = families[i];
                Row(b, "family", f.Index.ToString(CultureInfo.InvariantCulture),
                    f.Width.ToString(CultureInfo.InvariantCulture), f.Height.ToString(CultureInfo.InvariantCulture),
                    f.Sources.Count.ToString(CultureInfo.InvariantCulture),
                    f.MipCount.ToString(CultureInfo.InvariantCulture),
                    "0x" + f.CompatibilityHash.ToString("X16", CultureInfo.InvariantCulture),
                    "0x" + f.Hash.ToString("X16", CultureInfo.InvariantCulture));
            }

            Row(b, "identity", "key", "width", "height", "mips", "fixedRect",
                "disposition", "reason", "family", "slice", "scaleX", "scaleY",
                "baseHash", "sourceMipHash", "paddedMipHash", "filter", "wrapU", "wrapV", "sRGB");
            for (int i = 0; i < census.Identities.Count; i++)
            {
                PortableRuntimeV2StageDR2CIdentity id = census.Identities[i];
                Candidate c;
                bool mapped = candidates.TryGetValue(id.Key ?? "", out c);
                string reason = "";
                if (!mapped) failures.TryGetValue(id.Key ?? "", out reason);
                Vector2 scale = mapped
                    ? PortableRuntimeV2CombinedModelsAtlasArrayData.ComputeUvScale(
                        c.Source.Width, c.Source.Height,
                        families[c.FamilyIndex].Width, families[c.FamilyIndex].Height)
                    : Vector2.zero;
                Row(b, "identity", id.Key ?? "",
                    id.Width.ToString(CultureInfo.InvariantCulture),
                    id.Height.ToString(CultureInfo.InvariantCulture),
                    id.MipmapCount.ToString(CultureInfo.InvariantCulture),
                    id.FixedRectExact.ToString(),
                    mapped ? "ARRAY" : (id.FixedRectExact ? "LEGACY_FALLBACK" : "STOCK_UNCHANGED"),
                    reason ?? "", mapped ? c.FamilyIndex.ToString(CultureInfo.InvariantCulture) : "-1",
                    mapped ? c.SliceIndex.ToString(CultureInfo.InvariantCulture) : "-1",
                    mapped ? scale.x.ToString("R", CultureInfo.InvariantCulture) : "",
                    mapped ? scale.y.ToString("R", CultureInfo.InvariantCulture) : "",
                    HashText(id.ContentHash), mapped ? HashText(c.SourceMipHash) : "",
                    mapped ? HashText(c.PaddedMipHash) : "",
                    id.FilterMode ?? "",
                    mapped ? c.Source.SourceWrapModeU.ToString() : id.WrapMode ?? "",
                    mapped ? c.Source.SourceWrapModeV.ToString() : id.WrapMode ?? "",
                    id.IsSrgb.ToString());
            }

            Row(b, "stockSlot", "climate", "season", "block", "stockMaterialKey",
                "identity", "censusOutcome", "disposition", "reason",
                "slotRefs", "sourceUnits", "triangles", "family", "slice");
            for (int i = 0; i < census.StockSlotOutcomes.Count; i++)
            {
                PortableRuntimeV2StageDR2CStockSlotOutcomeRow r = census.StockSlotOutcomes[i];
                Candidate c;
                bool mapped = candidates.TryGetValue(r.EffectiveIdentityKey ?? "", out c);
                string reason = r.Outcome ?? "";
                if (!mapped)
                {
                    string failure;
                    if (failures.TryGetValue(r.EffectiveIdentityKey ?? "", out failure))
                        reason = failure;
                }
                string disposition = mapped ? "ARRAY" :
                    (r.Outcome == "NATIVE_NPOT_CONTRACT_CANDIDATE" ? "NATIVE_NPOT" : "LEGACY_FALLBACK");
                Row(b, "stockSlot", r.Climate ?? "", r.Season ?? "", r.BlockName ?? "",
                    r.StockMaterialKey.ToString(CultureInfo.InvariantCulture),
                    r.EffectiveIdentityKey ?? "", r.Outcome ?? "", disposition, reason,
                    r.SlotPlacementReferences.ToString(CultureInfo.InvariantCulture),
                    r.SourceUnitPlacementReferences.ToString(CultureInfo.InvariantCulture),
                    r.TriangleReferences.ToString(CultureInfo.InvariantCulture),
                    mapped ? c.FamilyIndex.ToString(CultureInfo.InvariantCulture) : "-1",
                    mapped ? c.SliceIndex.ToString(CultureInfo.InvariantCulture) : "-1");
            }
            return b.ToString();
        }

        private static void PersistManifest(ulong generation, string text)
        {
            string assetPath = AuditFolder + "/GlobalExteriorArrayAudit_" +
                generation.ToString("X16", CultureInfo.InvariantCulture) + ".tsv";
            string absolute = ResolveProjectPath(assetPath);
            Directory.CreateDirectory(Path.GetDirectoryName(absolute));
            File.WriteAllText(absolute, text, new UTF8Encoding(false));
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
        }

        private static void ValidateFixedClosure(
            Dictionary<string, PortableRuntimeV2StageDR2CIdentity> identities,
            HashSet<string> emitted)
        {
            int expected = 0;
            List<string> missing = new List<string>();
            foreach (KeyValuePair<string, PortableRuntimeV2StageDR2CIdentity> pair in identities)
                if (pair.Value != null && pair.Value.FixedRectExact)
                {
                    expected++;
                    if (!emitted.Contains(pair.Key)) missing.Add(pair.Key);
                }
            if (expected != emitted.Count || missing.Count != 0)
                throw new InvalidOperationException("FixedRectExact closure failed; emitted " +
                    emitted.Count.ToString(CultureInfo.InvariantCulture) + "/" +
                    expected.ToString(CultureInfo.InvariantCulture) + ".");
        }

        private static ulong ComputeFamilyHash(Family family)
        {
            unchecked
            {
                ulong h = 14695981039346656037UL;
                AddString(ref h, PortableRuntimeV2CombinedModelsAtlasArrayData.LayoutSemanticVersion);
                AddInt(ref h, family.Width); AddInt(ref h, family.Height);
                AddInt(ref h, family.MipCount); AddInt(ref h, family.Sources.Count);
                AddUlong(ref h, family.CompatibilityHash);
                AddInt(ref h, (int)FilterMode.Point);
                AddInt(ref h, (int)TextureWrapMode.Repeat);
                AddInt(ref h, (int)TextureWrapMode.Repeat);
                AddInt(ref h, 1); AddInt(ref h, 0);
                for (int i = 0; i < family.Sources.Count; i++)
                {
                    Candidate c = family.Sources[i];
                    AddInt(ref h, c.Identity.TextureArchive);
                    AddInt(ref h, c.Identity.TextureRecord);
                    AddInt(ref h, c.Identity.Frame);
                    AddUlong(ref h, c.CompatibilityHash);
                    AddUlong(ref h, c.Source.ContentHash);
                    AddUlong(ref h, c.SourceMipHash);
                    AddUlong(ref h, c.PaddedMipHash);
                    AddInt(ref h, c.Source.Width); AddInt(ref h, c.Source.Height);
                    AddInt(ref h, c.Source.SourceMipCount); AddInt(ref h, c.AnisoLevel);
                }
                return h == 0 ? 1UL : h;
            }
        }

        private static ulong ComputeGenerationHash(List<Family> families)
        {
            unchecked
            {
                ulong h = 14695981039346656037UL;
                AddInt(ref h, PortableRuntimeV2CombinedModelsAtlasCatalog.CurrentSchemaVersion);
                AddString(ref h, PortableRuntimeV2CombinedModelsAtlasArrayData.LayoutSemanticVersion);
                AddInt(ref h, families.Count);
                for (int i = 0; i < families.Count; i++) AddUlong(ref h, families[i].Hash);
                return h == 0 ? 1UL : h;
            }
        }

        private static string FindBaselineAudit(string censusHash)
        {
            string folder = ResolveProjectPath(AuditFolder);
            if (!Directory.Exists(folder)) return null;
            string wanted = NormalizeHash(censusHash);
            string result = null;
            DateTime latest = DateTime.MinValue;
            string[] files = Directory.GetFiles(folder, "GlobalExteriorAtlasAudit_*.txt");
            for (int i = 0; i < files.Length; i++)
            {
                string[] lines = File.ReadAllLines(files[i]);
                bool match = false;
                for (int n = 0; n < Math.Min(lines.Length, 12); n++)
                {
                    string[] f = lines[n].Split('\t');
                    if (f.Length >= 3 && f[0] == "meta" && f[1] == "censusIdentityHash" &&
                        string.Equals(NormalizeHash(f[2]), wanted, StringComparison.OrdinalIgnoreCase))
                    {
                        match = true; break;
                    }
                }
                if (match && File.GetLastWriteTimeUtc(files[i]) > latest)
                {
                    latest = File.GetLastWriteTimeUtc(files[i]);
                    result = files[i];
                }
            }
            return result;
        }

        private static void AddGroup(Dictionary<string, long> groups, string key, long weight)
        {
            long old;
            if (groups.TryGetValue(key, out old))
            {
                if (old != weight)
                    throw new InvalidOperationException("Projection rows in one group disagree on placement weight.");
            }
            else groups.Add(key, weight);
        }

        private static long SumGroups(Dictionary<string, long> groups)
        {
            long sum = 0;
            foreach (long weight in groups.Values) sum += weight;
            return sum;
        }

        private static void AddTotals(Totals t, long slots, long units, long triangles)
        {
            t.Slots += slots; t.Units += units; t.Triangles += triangles;
        }

        private static bool SameTotals(Totals a, Totals b)
        {
            return a.Slots == b.Slots && a.Units == b.Units && a.Triangles == b.Triangles;
        }

        private static string TotalsText(Totals t)
        {
            return t.Slots.ToString(CultureInfo.InvariantCulture) + "/" +
                t.Units.ToString(CultureInfo.InvariantCulture) + "/" +
                t.Triangles.ToString(CultureInfo.InvariantCulture);
        }

        private static string SlotKey(string climate, string season, string block, int material, string identity)
        {
            return (climate ?? "") + "\u001f" + (season ?? "") + "\u001f" +
                (block ?? "") + "\u001f" + material.ToString(CultureInfo.InvariantCulture) +
                "\u001f" + (identity ?? "");
        }

        private static string BlockKey(string climate, string season, string block)
        {
            return (climate ?? "") + "\u001f" + (season ?? "") + "\u001f" + (block ?? "");
        }

        private static string FormatFamilies(List<Family> families)
        {
            StringBuilder b = new StringBuilder();
            for (int i = 0; i < families.Count; i++)
            {
                if (i > 0) b.Append("; ");
                Family f = families[i];
                b.Append(f.Width.ToString(CultureInfo.InvariantCulture)).Append('x')
                    .Append(f.Height.ToString(CultureInfo.InvariantCulture)).Append('x')
                    .Append(f.Sources.Count.ToString(CultureInfo.InvariantCulture)).Append(" mip=")
                    .Append(f.MipCount.ToString(CultureInfo.InvariantCulture));
            }
            return b.ToString();
        }

        private static string FormatFailureHistogram(Dictionary<string, string> failures)
        {
            Dictionary<string, int> counts = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (string reason in failures.Values)
            {
                string key = reason ?? "UNKNOWN";
                int count;
                counts.TryGetValue(key, out count);
                counts[key] = count + 1;
            }
            List<string> keys = new List<string>(counts.Keys);
            keys.Sort(StringComparer.Ordinal);
            StringBuilder b = new StringBuilder();
            for (int i = 0; i < keys.Count; i++)
            {
                if (i > 0) b.Append(", ");
                b.Append(keys[i]).Append('=').Append(counts[keys[i]].ToString(CultureInfo.InvariantCulture));
            }
            return b.ToString();
        }

        private static void Row(StringBuilder b, params string[] fields)
        {
            for (int i = 0; i < fields.Length; i++)
            {
                if (i > 0) b.Append('\t');
                b.Append((fields[i] ?? "").Replace("\t", " ").Replace("\r", " ").Replace("\n", " "));
            }
            b.Append('\n');
        }

        private static string HashText(ulong value)
        {
            return "0x" + value.ToString("X16", CultureInfo.InvariantCulture);
        }

        private static string ResolveProjectPath(string path)
        {
            string root = Directory.GetParent(Application.dataPath).FullName;
            return Path.GetFullPath(Path.Combine(root, path.Replace('/', Path.DirectorySeparatorChar)));
        }

        private static void EnsureFolder(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder)) return;
            string parent = Path.GetDirectoryName(folder).Replace('\\', '/');
            string name = Path.GetFileName(folder);
            if (!AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, name);
        }

        private static void CleanupNewAssets(List<string> paths)
        {
            for (int i = paths.Count - 1; i >= 0; i--)
                if (AssetDatabase.LoadMainAssetAtPath(paths[i]) != null)
                    AssetDatabase.DeleteAsset(paths[i]);
            AssetDatabase.SaveAssets();
        }

        private static int NextPowerOfTwo(int v)
        {
            int p = 1;
            while (p < v) p <<= 1;
            return p;
        }

        private static int FloorLog2(int v)
        {
            int n = 0;
            while (v > 1) { v >>= 1; n++; }
            return n;
        }

        private static int PointIndex(float u, int size)
        {
            return Mathf.Clamp(Mathf.FloorToInt(u * size), 0, size - 1);
        }

        private static float Repeat01(float x) { return x - Mathf.Floor(x); }

        private static bool SameColor(Color32 a, Color32 b)
        {
            return a.r == b.r && a.g == b.g && a.b == b.b && a.a == b.a;
        }

        private static bool IsWhiteColor(Color c)
        {
            const float e = 0.0001f;
            return Mathf.Abs(c.r - 1f) <= e && Mathf.Abs(c.g - 1f) <= e &&
                Mathf.Abs(c.b - 1f) <= e && Mathf.Abs(c.a - 1f) <= e;
        }

        private static string NormalizeHash(string value)
        {
            string v = (value ?? "").Trim();
            if (v.StartsWith("0x", StringComparison.OrdinalIgnoreCase)) v = v.Substring(2);
            return v.ToUpperInvariant();
        }

        private static void AddString(ref ulong h, string value)
        {
            if (value == null) { AddInt(ref h, -1); return; }
            AddInt(ref h, value.Length);
            unchecked { for (int i = 0; i < value.Length; i++) h = (h ^ value[i]) * 1099511628211UL; }
        }

        private static void AddInt(ref ulong h, int value)
        {
            unchecked
            {
                uint v = (uint)value;
                for (int s = 0; s < 32; s += 8) h = (h ^ (byte)(v >> s)) * 1099511628211UL;
            }
        }

        private static void AddUlong(ref ulong h, ulong value)
        {
            unchecked
            {
                for (int s = 0; s < 64; s += 8) h = (h ^ (byte)(value >> s)) * 1099511628211UL;
            }
        }

        private static int ParseInt(string value, string label)
        {
            int result;
            if (!int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out result))
                throw new InvalidOperationException("Could not parse " + label + ": " + value);
            return result;
        }

        private static ulong ParseUlong(string value, string label)
        {
            string digits = value ?? string.Empty;
            if (digits.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
                digits = digits.Substring(2);
            ulong result;
            if (!ulong.TryParse(digits, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out result))
                throw new InvalidOperationException("Could not parse " + label + ": " + value);
            return result;
        }
        private static long ParseLong(string value, string label)
        {
            long result;
            if (!long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out result))
                throw new InvalidOperationException("Could not parse " + label + ": " + value);
            return result;
        }
    }
}
#endif
