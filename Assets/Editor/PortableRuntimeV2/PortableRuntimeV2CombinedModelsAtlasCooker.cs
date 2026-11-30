using System;
using System.Collections.Generic;
using System.IO;
using DaggerfallConnect.Utility;
using DaggerfallWorkshop.PortableRuntimeV2;
using DaggerfallWorkshop.Utility;
using UnityEditor;
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2EditorTools
{
    /// <summary>
    /// Editor-only cooker for the ordinary opaque exterior CombinedModels atlas.
    /// It builds bounded texture pages from the currently resident exterior source
    /// set; unsupported or unavailable sources remain on the stock material path.
    /// </summary>
    public static class PortableRuntimeV2CombinedModelsAtlasCooker
    {
        private const int MaxAtlasDimension = 1024;
        private const int Gutter = 4;
        private const string CatalogAssetPath =
            "Assets/Resources/PortableRuntimeV2/CombinedModels/CombinedModelsAtlasCatalog.asset";
        private const string PageFolder =
            "Assets/Resources/PortableRuntimeV2/CombinedModels/Pages";
        private const string MaterialFolder =
            "Assets/Resources/PortableRuntimeV2/CombinedModels/Materials";

        private sealed class Candidate
        {
            public int Archive;
            public int Record;
            public int Frame;
            public int AnisoLevel;
            public ulong CompatibilityHash;
            public PortableRuntimeV2StageDSourcePixels Source;
        }

        private sealed class DecodedSource
        {
            public PortableRuntimeV2StageDSourcePixels Source;
            public string Error;
        }

        private struct SourceKey : IEquatable<SourceKey>
        {
            public int Archive;
            public int Record;
            public int Frame;

            public bool Equals(SourceKey other)
            {
                return Archive == other.Archive &&
                    Record == other.Record &&
                    Frame == other.Frame;
            }

            public override bool Equals(object obj)
            {
                return obj is SourceKey && Equals((SourceKey)obj);
            }

            public override int GetHashCode()
            {
                unchecked
                {
                    return ((Archive * 397) ^ Record) * 397 ^ Frame;
                }
            }
        }

        private struct EntryKey : IEquatable<EntryKey>
        {
            public int Archive;
            public int Record;
            public int Frame;
            public int AnisoLevel;
            public ulong CompatibilityHash;

            public bool Equals(EntryKey other)
            {
                return Archive == other.Archive &&
                    Record == other.Record &&
                    Frame == other.Frame &&
                    CompatibilityHash == other.CompatibilityHash;
            }

            public override bool Equals(object obj)
            {
                return obj is EntryKey && Equals((EntryKey)obj);
            }

            public override int GetHashCode()
            {
                unchecked
                {
                    int hash = Archive;
                    hash = (hash * 397) ^ Record;
                    hash = (hash * 397) ^ Frame;
                    hash = (hash * 397) ^ CompatibilityHash.GetHashCode();
                    return hash;
                }
            }
        }

        [MenuItem("Daggerfall Tools/Portable Runtime V2/Cook Exterior CombinedModels Atlas")]
        public static void CookResidentExteriorCombinedModelsAtlas()
        {
            try
            {
                Cook();
            }
            catch (Exception exception)
            {
                Debug.LogError("[CombinedModels Atlas] Cook failed safely: " + exception);
            }
        }

        private static void Cook()
        {
            // The canonical Resources catalog is shared with the full-corpus
            // cooker. A resident-only cook must not replace a published global
            // generation with a location-scoped subset.
            if (IsGlobalCookedCatalogPublished())
            {
                Debug.LogWarning(
                    "[CombinedModels Atlas] Resident cook skipped because the canonical catalog owns global pages. Use the D-R2C global cooker to publish catalog changes.");
                return;
            }

            DaggerfallUnity dfUnity = DaggerfallUnity.Instance;
            if (!Application.isPlaying || dfUnity == null || !dfUnity.IsReady ||
                dfUnity.MaterialReader == null || dfUnity.MaterialReader.TextureReader == null)
            {
                Debug.LogError("[CombinedModels Atlas] Requires healthy Play Mode with DaggerfallUnity ready.");
                return;
            }

            PortableRuntimeV2CombinedModelsAtlasTarget[] targets =
                UnityEngine.Object.FindObjectsOfType<PortableRuntimeV2CombinedModelsAtlasTarget>();
            Dictionary<SourceKey, DecodedSource> decodedSources =
                new Dictionary<SourceKey, DecodedSource>();
            Dictionary<EntryKey, Candidate> uniqueCandidates =
                new Dictionary<EntryKey, Candidate>();
            HashSet<EntryKey> ambiguousCandidates = new HashSet<EntryKey>();
            int stockSlotReferences = 0;
            int eligibleSlotReferences = 0;
            int excludedSlotReferences = 0;

            for (int targetIndex = 0; targetIndex < targets.Length; targetIndex++)
            {
                PortableRuntimeV2CombinedModelsAtlasTarget target = targets[targetIndex];
                if (target == null || !target.IsExteriorSource)
                    continue;

                Mesh stockMesh;
                Material[] stockMaterials;
                if (!target.TryGetStockPresentation(out stockMesh, out stockMaterials) ||
                    stockMesh == null || stockMaterials == null)
                    continue;

                DaggerfallMesh daggerfallMesh = target.GetComponent<DaggerfallMesh>();
                int[] textureKeys = daggerfallMesh == null
                    ? null
                    : daggerfallMesh.GetDefaultTextures();
                if (daggerfallMesh == null || textureKeys == null ||
                    textureKeys.Length != stockMaterials.Length ||
                    stockMesh.subMeshCount != stockMaterials.Length)
                {
                    excludedSlotReferences += stockMaterials.Length;
                    continue;
                }

                for (int slot = 0; slot < stockMaterials.Length; slot++)
                {
                    stockSlotReferences++;
                    Material sourceMaterial = stockMaterials[slot];
                    Texture2D sourceTexture = sourceMaterial == null
                        ? null
                        : sourceMaterial.mainTexture as Texture2D;
                    ulong compatibilityHash;
                    if (!PortableRuntimeV2CombinedModelsAtlasRules.TryComputeCompatibilityHash(
                            sourceMaterial,
                            sourceTexture,
                            out compatibilityHash))
                    {
                        excludedSlotReferences++;
                        continue;
                    }

                    int archive, record, frame;
                    MaterialReader.ReverseTextureKey(textureKeys[slot], out archive, out record, out frame);
                    int effectiveArchive = ClimateSwaps.ApplyClimate(
                        archive,
                        record,
                        daggerfallMesh.Climate,
                        daggerfallMesh.Season);
                    SourceKey sourceKey = new SourceKey
                    {
                        Archive = effectiveArchive,
                        Record = record,
                        Frame = frame,
                    };

                    DecodedSource decoded;
                    if (!decodedSources.TryGetValue(sourceKey, out decoded))
                    {
                        decoded = new DecodedSource();
                        PortableRuntimeV2StageDSourceAudit.TryLoadOpaqueSource(
                            dfUnity,
                            effectiveArchive,
                            record,
                            frame,
                            out decoded.Source,
                            out decoded.Error);
                        decodedSources.Add(sourceKey, decoded);
                    }

                    PortableRuntimeV2StageDSourcePixels source = decoded.Source;
                    if (source == null ||
                        source.Width != sourceTexture.width ||
                        source.Height != sourceTexture.height ||
                        source.SourceFilterMode != sourceTexture.filterMode ||
                        source.SourceWrapMode != sourceTexture.wrapMode ||
                        source.SourceMipCount != sourceTexture.mipmapCount ||
                        source.SourceFilterMode != dfUnity.MaterialReader.MainFilterMode)
                    {
                        excludedSlotReferences++;
                        continue;
                    }

                    eligibleSlotReferences++;
                    EntryKey entryKey = new EntryKey
                    {
                        Archive = effectiveArchive,
                        Record = record,
                        Frame = frame,
                        CompatibilityHash = compatibilityHash,
                    };
                    if (ambiguousCandidates.Contains(entryKey))
                        continue;

                    Candidate existing;
                    if (uniqueCandidates.TryGetValue(entryKey, out existing))
                    {
                        if (existing.Source.ContentHash != source.ContentHash)
                        {
                            uniqueCandidates.Remove(entryKey);
                            ambiguousCandidates.Add(entryKey);
                            excludedSlotReferences++;
                        }
                        continue;
                    }

                    uniqueCandidates.Add(entryKey, new Candidate
                    {
                        Archive = effectiveArchive,
                        Record = record,
                        Frame = frame,
                        AnisoLevel = sourceTexture.anisoLevel,
                        CompatibilityHash = compatibilityHash,
                        Source = source,
                    });
                }
            }

            if (uniqueCandidates.Count == 0)
            {
                Debug.LogError(string.Format(
                    "[CombinedModels Atlas] No safe atlas sources found. residentTargets={0}, stockSlots={1}, excludedSlots={2}",
                    targets.Length,
                    stockSlotReferences,
                    excludedSlotReferences));
                return;
            }

            List<ulong> compatibilityGroups = new List<ulong>();
            Dictionary<ulong, List<Candidate>> candidatesByCompatibility =
                new Dictionary<ulong, List<Candidate>>();
            foreach (KeyValuePair<EntryKey, Candidate> item in uniqueCandidates)
            {
                List<Candidate> group;
                if (!candidatesByCompatibility.TryGetValue(item.Key.CompatibilityHash, out group))
                {
                    group = new List<Candidate>();
                    candidatesByCompatibility.Add(item.Key.CompatibilityHash, group);
                    compatibilityGroups.Add(item.Key.CompatibilityHash);
                }
                group.Add(item.Value);
            }
            compatibilityGroups.Sort();

            EnsureFolder("Assets/Resources");
            EnsureFolder("Assets/Resources/PortableRuntimeV2");
            EnsureFolder("Assets/Resources/PortableRuntimeV2/CombinedModels");
            EnsureFolder(PageFolder);
            EnsureFolder(MaterialFolder);

            Shader atlasShader = Shader.Find(
                PortableRuntimeV2CombinedModelsAtlasRules.AtlasShaderName);
            if (atlasShader == null || !atlasShader.isSupported)
            {
                Debug.LogError("[CombinedModels Atlas] Atlas shader is missing or unsupported.");
                return;
            }

            List<PortableRuntimeV2CombinedModelsAtlasCatalog.Page> cookedPages =
                new List<PortableRuntimeV2CombinedModelsAtlasCatalog.Page>();
            List<PortableRuntimeV2CombinedModelsAtlasCatalog.Entry> cookedEntries =
                new List<PortableRuntimeV2CombinedModelsAtlasCatalog.Entry>();
            int singleSourcePackFailures = 0;

            for (int groupIndex = 0; groupIndex < compatibilityGroups.Count; groupIndex++)
            {
                ulong compatibilityHash = compatibilityGroups[groupIndex];
                List<Candidate> group = candidatesByCompatibility[compatibilityHash];
                group.Sort(CompareCandidates);
                PortableRuntimeV2StageDAtlasSettings settings =
                    new PortableRuntimeV2StageDAtlasSettings
                    {
                        MaxAtlasDimension = MaxAtlasDimension,
                        Gutter = Gutter,
                        FilterMode = group[0].Source.SourceFilterMode,
                        IsSrgb = true,
                    };
                BuildGroupPages(
                    group,
                    0,
                    group.Count,
                    compatibilityHash,
                    settings,
                    atlasShader,
                    cookedPages,
                    cookedEntries,
                    ref singleSourcePackFailures);
            }

            if (cookedPages.Count == 0 || cookedEntries.Count == 0)
            {
                Debug.LogError("[CombinedModels Atlas] No sources fit the bounded pages; stock renderers remain active.");
                return;
            }

            PortableRuntimeV2CombinedModelsAtlasCatalog catalog =
                AssetDatabase.LoadAssetAtPath<PortableRuntimeV2CombinedModelsAtlasCatalog>(
                    CatalogAssetPath);
            if (catalog == null)
            {
                if (AssetDatabase.LoadMainAssetAtPath(CatalogAssetPath) != null)
                    throw new InvalidOperationException("The catalog output path is occupied by an incompatible asset.");
                catalog = ScriptableObject.CreateInstance<PortableRuntimeV2CombinedModelsAtlasCatalog>();
                catalog.name = "CombinedModelsAtlasCatalog";
                AssetDatabase.CreateAsset(catalog, CatalogAssetPath);
            }

            catalog.SetCookedData(
                MaxAtlasDimension,
                cookedPages.ToArray(),
                cookedEntries.ToArray());
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
            AssetDatabase.ImportAsset(
                CatalogAssetPath,
                ImportAssetOptions.ForceSynchronousImport);
            PortableRuntimeV2CombinedModelsAtlasTarget.ReloadCatalogAndRefreshTargets();

            int atlasAppliedTargets = 0;
            int stockSubmeshes = 0;
            int atlasSubmeshes = 0;
            for (int i = 0; i < targets.Length; i++)
            {
                PortableRuntimeV2CombinedModelsAtlasTarget target = targets[i];
                if (target == null || !target.IsExteriorSource)
                    continue;
                Mesh stockMesh;
                Material[] stockMaterials;
                if (!target.TryGetStockPresentation(out stockMesh, out stockMaterials))
                    continue;
                stockSubmeshes += stockMesh.subMeshCount;
                if (target.IsAtlasApplied)
                {
                    atlasAppliedTargets++;
                    MeshFilter filter = target.GetComponent<MeshFilter>();
                    if (filter != null && filter.sharedMesh != null)
                        atlasSubmeshes += filter.sharedMesh.subMeshCount;
                }
            }

            Debug.Log(string.Format(
                "[CombinedModels Atlas] Cook complete: residentTargets={0}, stockSlots={1}, eligibleSlotRefs={2}, uniqueEntries={3}, ambiguousEntries={4}, pages={5}, atlasAppliedTargets={6}, stockSubmeshes={7}, atlasSubmeshes={8}, packRejectedSources={9}, excludedSlotRefs={10}.",
                targets.Length,
                stockSlotReferences,
                eligibleSlotReferences,
                cookedEntries.Count,
                ambiguousCandidates.Count,
                cookedPages.Count,
                atlasAppliedTargets,
                stockSubmeshes,
                atlasSubmeshes,
                singleSourcePackFailures,
                excludedSlotReferences));
        }

        private static void BuildGroupPages(
            List<Candidate> group,
            int start,
            int count,
            ulong compatibilityHash,
            PortableRuntimeV2StageDAtlasSettings settings,
            Shader atlasShader,
            List<PortableRuntimeV2CombinedModelsAtlasCatalog.Page> cookedPages,
            List<PortableRuntimeV2CombinedModelsAtlasCatalog.Entry> cookedEntries,
            ref int singleSourcePackFailures)
        {
            if (count <= 0)
                return;

            List<PortableRuntimeV2StageDSourcePixels> sources =
                new List<PortableRuntimeV2StageDSourcePixels>(count);
            for (int i = start; i < start + count; i++)
                sources.Add(group[i].Source);

            PortableRuntimeV2StageDAtlasBuildData build;
            string error;
            if (PortableRuntimeV2StageDAtlasPacker.TryBuild(
                    sources,
                    settings,
                    out build,
                    out error))
            {
                AppendCookedPage(
                    build,
                    compatibilityHash,
                    group[start].AnisoLevel,
                    atlasShader,
                    cookedPages,
                    cookedEntries);
                return;
            }

            if (count == 1)
            {
                singleSourcePackFailures++;
                Debug.LogWarning(string.Format(
                    "[CombinedModels Atlas] Skipping texture {0}:{1}:{2}; {3}",
                    group[start].Archive,
                    group[start].Record,
                    group[start].Frame,
                    error));
                return;
            }

            int firstHalf = count / 2;
            BuildGroupPages(
                group,
                start,
                firstHalf,
                compatibilityHash,
                settings,
                atlasShader,
                cookedPages,
                cookedEntries,
                ref singleSourcePackFailures);
            BuildGroupPages(
                group,
                start + firstHalf,
                count - firstHalf,
                compatibilityHash,
                settings,
                atlasShader,
                cookedPages,
                cookedEntries,
                ref singleSourcePackFailures);
        }

        private static void AppendCookedPage(
            PortableRuntimeV2StageDAtlasBuildData build,
            ulong compatibilityHash,
            int anisoLevel,
            Shader atlasShader,
            List<PortableRuntimeV2CombinedModelsAtlasCatalog.Page> cookedPages,
            List<PortableRuntimeV2CombinedModelsAtlasCatalog.Entry> cookedEntries)
        {
            if (build == null || build.Manifest == null ||
                build.Manifest.Entries == null || build.Manifest.Entries.Length == 0 ||
                build.Manifest.CanonicalAtlasHash == 0)
                throw new InvalidOperationException("The Stage D packer returned an invalid page.");

            string hash = build.Manifest.CanonicalAtlasHash.ToString("X16");
            string prefix = string.Format("CombinedModelsAtlas_{0:X16}_{1}", compatibilityHash, hash);
            string texturePath = PageFolder + "/" + prefix + ".asset";
            string materialPath = MaterialFolder + "/" + prefix + ".mat";

            Texture2D generatedTexture = build.CreateTexture(prefix);
            generatedTexture.anisoLevel = anisoLevel;
            Texture2D atlasTexture;
            if (!TryPersistTexture(texturePath, generatedTexture, out atlasTexture))
                throw new InvalidOperationException("Could not persist atlas texture at " + texturePath + ".");

            Material atlasMaterial;
            if (!TryPersistMaterial(materialPath, prefix, atlasShader, atlasTexture, out atlasMaterial))
                throw new InvalidOperationException("Could not persist atlas material at " + materialPath + ".");

            int pageIndex = cookedPages.Count;
            cookedPages.Add(new PortableRuntimeV2CombinedModelsAtlasCatalog.Page
            {
                Texture = atlasTexture,
                Material = atlasMaterial,
                CompatibilityHash = compatibilityHash,
                AtlasHash = build.Manifest.CanonicalAtlasHash,
            });

            for (int i = 0; i < build.Manifest.Entries.Length; i++)
            {
                PortableRuntimeV2StageDAtlasEntry sourceEntry = build.Manifest.Entries[i];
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
                    CompatibilityHash = compatibilityHash,
                });
            }
        }

        private static bool TryPersistTexture(
            string assetPath,
            Texture2D generated,
            out Texture2D persisted)
        {
            persisted = null;
            Texture2D existing = AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
            if (existing != null)
            {
                bool matches = TextureMatches(existing, generated);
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
            AssetDatabase.CreateAsset(generated, assetPath);
            persisted = generated;
            return true;
        }

        private static bool TextureMatches(Texture2D existing, Texture2D generated)
        {
            if (existing == null || generated == null ||
                existing.width != generated.width ||
                existing.height != generated.height ||
                existing.mipmapCount != generated.mipmapCount ||
                existing.filterMode != generated.filterMode ||
                existing.wrapMode != generated.wrapMode ||
                existing.anisoLevel != generated.anisoLevel ||
                !existing.isReadable)
                return false;

            try
            {
                Color32[] existingPixels = existing.GetPixels32();
                Color32[] generatedPixels = generated.GetPixels32();
                return PortableRuntimeV2StageDHash.HashPixels(
                           existing.width,
                           existing.height,
                           existingPixels) ==
                       PortableRuntimeV2StageDHash.HashPixels(
                           generated.width,
                           generated.height,
                           generatedPixels);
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
            out Material persisted)
        {
            persisted = null;
            Material existing = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            if (existing != null)
            {
                if (existing.shader != shader ||
                    !existing.HasProperty("_AtlasTex") ||
                    existing.GetTexture("_AtlasTex") != atlasTexture)
                    return false;
                persisted = existing;
                return true;
            }
            if (AssetDatabase.LoadMainAssetAtPath(assetPath) != null)
                return false;

            Material material = new Material(shader);
            material.name = assetName;
            material.SetTexture("_AtlasTex", atlasTexture);
            AssetDatabase.CreateAsset(material, assetPath);
            persisted = material;
            return true;
        }

        private static int CompareCandidates(Candidate first, Candidate second)
        {
            int result = first.Archive.CompareTo(second.Archive);
            if (result != 0) return result;
            result = first.Record.CompareTo(second.Record);
            if (result != 0) return result;
            return first.Frame.CompareTo(second.Frame);
        }

        private static void EnsureFolder(string folderPath)
        {
            if (AssetDatabase.IsValidFolder(folderPath))
                return;

            string parent = Path.GetDirectoryName(folderPath).Replace('\\', '/');
            string name = Path.GetFileName(folderPath);
            if (!AssetDatabase.IsValidFolder(parent))
                EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, name);
        }
    

        private static bool IsGlobalCookedCatalogPublished()
        {
            PortableRuntimeV2CombinedModelsAtlasCatalog catalog =
                AssetDatabase.LoadAssetAtPath<PortableRuntimeV2CombinedModelsAtlasCatalog>(
                    CatalogAssetPath);
            if (catalog == null || catalog.PageCount == 0)
                return false;

            // A schema-v2 array generation owns the canonical catalog as well.
            if (catalog.SchemaVersion == PortableRuntimeV2CombinedModelsAtlasCatalog.CurrentSchemaVersion)
                for (int i = 0; i < catalog.Pages.Count; i++)
                    if (catalog.Pages[i].TextureArray != null)
                        return true;

            const string globalCookedAssetPrefix =
                "Assets/Resources/PortableRuntimeV2/CombinedModels/GlobalCooked/";
            for (int i = 0; i < catalog.Pages.Count; i++)
            {
                string assetPath = AssetDatabase.GetAssetPath(catalog.Pages[i].Texture);
                if (!string.IsNullOrEmpty(assetPath) &&
                    assetPath.Replace('\\', '/').StartsWith(
                        globalCookedAssetPrefix,
                        StringComparison.Ordinal))
                    return true;
            }

            return false;
        }
    }
}