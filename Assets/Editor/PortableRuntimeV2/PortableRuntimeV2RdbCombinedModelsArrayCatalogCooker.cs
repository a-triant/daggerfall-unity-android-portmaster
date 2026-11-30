using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using DaggerfallWorkshop;
using DaggerfallWorkshop.PortableRuntimeV2;
using UnityEditor;
using UnityEngine;

namespace DaggerfallWorkshop.EditorOnly
{
    /// <summary>
    /// Promotes the retained, qualified global RDB array corpus into Resources.
    /// This copies cooked array payloads and derives the runtime identity catalog;
    /// it does not read archives, recook textures, or rediscover families.
    /// </summary>
    internal static class PortableRuntimeV2RdbCombinedModelsArrayCatalogCooker
    {
        private const string DatasetRoot =
            "Assets/Editor/PortableRuntimeV2/Experiments/RDBArrayCorpus/Output/GlobalRdbCorpus/GlobalArrayDataset_v2";
        private const string ResourceRoot =
            "Assets/Resources/PortableRuntimeV2/RdbCombinedModels/GlobalRdbArrayDataset_v2";
        private const string ArraysRoot = ResourceRoot + "/Arrays";
        private const string MaterialsRoot = ResourceRoot + "/Materials";
        private const string CatalogPath = ResourceRoot + "/RdbCombinedModelsArrayCatalog.asset";
        private const int ExpectedFamilyCount = 44;
        private const int ExpectedBaseMappedIdentityCount = 289;
        private const int ExpectedExtensionIdentityCount = 8;
        private const int ExpectedFallbackIdentityCount = 3;

        private sealed class FamilyRow
        {
            public string Id;
            public int Width;
            public int Height;
            public string Format;
            public string GraphicsFormat;
            public bool Srgb;
            public int MipCount;
            public TextureWrapMode WrapU;
            public TextureWrapMode WrapV;
            public FilterMode Filter;
            public int Aniso;
            public float MipBias;
            public int UniqueSliceCount;
            public string ArrayPath;
        }

        private sealed class IdentityRow
        {
            public int Archive;
            public int Record;
            public int Frame;
            public string FamilyId;
            public int Slice;
        }

        private sealed class PromotedFamily
        {
            public FamilyRow Source;
            public Texture2DArray Array;
            public Material Material;
            public ulong CompatibilityHash;
            public int PageIndex;
        }

        [MenuItem("Daggerfall Tools/Portable Runtime V2/Build Qualified Global RDB Array Resources")]
        private static void BuildQualifiedGlobalRdbArrayResources()
        {
            try
            {
                Build();
            }
            catch (Exception exception)
            {
                Debug.LogError("[Portable Runtime V2 RDB Arrays] Promotion failed: " + exception);
            }
        }

        private static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
                throw new InvalidOperationException("Stop Play Mode and wait for compilation before promoting runtime assets.");

            bool outputAssetsExist = AssetDatabase.IsValidFolder(ResourceRoot) &&
                AssetDatabase.FindAssets(string.Empty, new[] { ResourceRoot }).Length > 0;
            if (AssetDatabase.LoadMainAssetAtPath(CatalogPath) != null ||
                outputAssetsExist)
                throw new InvalidOperationException(
                    "The production RDB resource folder already exists; refusing to overwrite generated or user assets.");

            List<string> createdAssets = new List<string>();
            List<UnityEngine.Object> temporaryObjects = new List<UnityEngine.Object>();
            try
            {
                List<FamilyRow> families = ReadFamilies();
                List<IdentityRow> identities;
                HashSet<string> fallbacks;
                ReadIdentityMappings(out identities, out fallbacks);
                if (families.Count != ExpectedFamilyCount ||
                    identities.Count != ExpectedBaseMappedIdentityCount + ExpectedExtensionIdentityCount ||
                    fallbacks.Count != ExpectedFallbackIdentityCount)
                    throw new InvalidDataException(
                        "Retained RDB dataset counts do not match its validated summary.");

                HashSet<string> expectedFallbacks = new HashSet<string>(StringComparer.Ordinal)
                {
                    "87:0:0",
                    "356:0:0",
                    "356:2:0",
                };
                if (!fallbacks.SetEquals(expectedFallbacks))
                    throw new InvalidDataException("The retained RDB fallback identities changed.");

                EnsureFolder("Assets/Resources/PortableRuntimeV2");
                EnsureFolder("Assets/Resources/PortableRuntimeV2/RdbCombinedModels");
                EnsureFolder(ResourceRoot);
                EnsureFolder(ArraysRoot);
                EnsureFolder(MaterialsRoot);

                Shader productionArrayShader = Shader.Find(
                    PortableRuntimeV2CombinedModelsAtlasCatalog.ArrayShaderName);
                Shader sourceShader = Shader.Find(PortableRuntimeV2RK3326Profile.StaticShaderName);
                if (productionArrayShader == null || !productionArrayShader.isSupported ||
                    sourceShader == null || !sourceShader.isSupported)
                    throw new InvalidOperationException("Required qualified source or array shader is unavailable.");
                if (DaggerfallUnity.Settings.AssetInjection)
                    throw new InvalidOperationException(
                        "AssetInjection is active; source compatibility cannot be certified for this promotion.");

                Dictionary<string, PromotedFamily> promotedById =
                    new Dictionary<string, PromotedFamily>(StringComparer.Ordinal);
                List<PortableRuntimeV2CombinedModelsAtlasCatalog.Page> pages =
                    new List<PortableRuntimeV2CombinedModelsAtlasCatalog.Page>(families.Count);
                int maxDimension = 0;

                for (int familyIndex = 0; familyIndex < families.Count; familyIndex++)
                {
                    FamilyRow family = families[familyIndex];
                    string sourceArrayPath = GetQualifiedArrayPath(family);
                    if (string.IsNullOrEmpty(sourceArrayPath) ||
                        AssetDatabase.LoadAssetAtPath<Texture2DArray>(sourceArrayPath) == null)
                        throw new FileNotFoundException("Qualified RDB family array is missing: " + family.Id);

                    string destinationArrayPath = ArraysRoot + "/RdbArray_" + family.Id + ".asset";
                    if (!AssetDatabase.CopyAsset(sourceArrayPath, destinationArrayPath))
                        throw new IOException("Could not promote qualified family array: " + family.Id);
                    createdAssets.Add(destinationArrayPath);
                    AssetDatabase.ImportAsset(destinationArrayPath, ImportAssetOptions.ForceSynchronousImport);

                    Texture2DArray sourceArray =
                        AssetDatabase.LoadAssetAtPath<Texture2DArray>(sourceArrayPath);
                    Texture2DArray promotedArray =
                        AssetDatabase.LoadAssetAtPath<Texture2DArray>(destinationArrayPath);
                    ValidateFamilyArray(sourceArray, family, sourceArrayPath);
                    ValidateFamilyArray(promotedArray, family, destinationArrayPath);
                    VerifyArrayPixelsIdentical(sourceArray, promotedArray, family.Id);

                    promotedArray.wrapModeU = TextureWrapMode.Clamp;
                    promotedArray.wrapModeV = TextureWrapMode.Clamp;
                    promotedArray.wrapModeW = TextureWrapMode.Clamp;
                    EditorUtility.SetDirty(promotedArray);

                    ulong compatibilityHash = ComputeCompatibilityHash(
                        family,
                        sourceShader,
                        temporaryObjects);
                    Material material = new Material(productionArrayShader);
                    material.name = "RdbArrayMaterial_" + family.Id;
                    material.SetTexture("_AtlasArray", promotedArray);
                    material.SetVector("_ArraySize", new Vector4(
                        promotedArray.width,
                        promotedArray.height,
                        0f,
                        0f));
                    material.SetFloat("_AtlasMipCount", promotedArray.mipmapCount);
                    material.renderQueue = PortableRuntimeV2CombinedModelsAtlasRules.AtlasOpaqueRenderQueue;
                    string materialPath = MaterialsRoot + "/RdbArrayMaterial_" + family.Id + ".mat";
                    AssetDatabase.CreateAsset(material, materialPath);
                    createdAssets.Add(materialPath);

                    PortableRuntimeV2CombinedModelsAtlasCatalog.Page page =
                        new PortableRuntimeV2CombinedModelsAtlasCatalog.Page
                        {
                            TextureArray = promotedArray,
                            Material = material,
                            CompatibilityHash = compatibilityHash,
                            AtlasHash = HashString("rdb-global-family:" + family.Id),
                            ArrayWidth = promotedArray.width,
                            ArrayHeight = promotedArray.height,
                            SliceCount = promotedArray.depth,
                            MipCount = promotedArray.mipmapCount,
                            SourceTextureFormat = (int)promotedArray.format,
                            SourceGraphicsFormat = (int)promotedArray.graphicsFormat,
                            IsSrgb = promotedArray.isDataSRGB,
                            FilterMode = promotedArray.filterMode,
                            AnisoLevel = promotedArray.anisoLevel,
                            MipMapBias = promotedArray.mipMapBias,
                            SourceWrapModeU = family.WrapU,
                            SourceWrapModeV = family.WrapV,
                        };
                    pages.Add(page);
                    promotedById.Add(family.Id, new PromotedFamily
                    {
                        Source = family,
                        Array = promotedArray,
                        Material = material,
                        CompatibilityHash = compatibilityHash,
                        PageIndex = familyIndex,
                    });
                    maxDimension = Math.Max(maxDimension, Math.Max(page.ArrayWidth, page.ArrayHeight));
                }

                AssetDatabase.SaveAssets();

                List<PortableRuntimeV2CombinedModelsAtlasCatalog.Entry> entries =
                    new List<PortableRuntimeV2CombinedModelsAtlasCatalog.Entry>(identities.Count);
                identities.Sort(delegate(IdentityRow left, IdentityRow right)
                {
                    int compare = left.Archive.CompareTo(right.Archive);
                    if (compare != 0) return compare;
                    compare = left.Record.CompareTo(right.Record);
                    return compare != 0 ? compare : left.Frame.CompareTo(right.Frame);
                });

                for (int i = 0; i < identities.Count; i++)
                {
                    IdentityRow identity = identities[i];
                    PromotedFamily family;
                    if (!promotedById.TryGetValue(identity.FamilyId, out family) ||
                        identity.Slice < 0 || identity.Slice >= family.Array.depth)
                        throw new InvalidDataException("RDB identity references an absent family slice.");

                    Color32[][] mips = new Color32[family.Array.mipmapCount][];
                    for (int mip = 0; mip < mips.Length; mip++)
                        mips[mip] = family.Array.GetPixels32(identity.Slice, mip);

                    ulong sourceContentHash = PortableRuntimeV2StageDHash.HashPixels(
                        family.Array.width,
                        family.Array.height,
                        mips[0]);
                    ulong sourceMipChainHash = PortableRuntimeV2CombinedModelsAtlasArrayData.ComputeMipChainHash(
                        family.Array.width,
                        family.Array.height,
                        mips);
                    if (sourceContentHash == 0 || sourceMipChainHash == 0)
                        throw new InvalidDataException("RDB family slice does not contain a complete readable mip chain.");

                    entries.Add(new PortableRuntimeV2CombinedModelsAtlasCatalog.Entry
                    {
                        TextureArchive = identity.Archive,
                        TextureRecord = identity.Record,
                        Frame = identity.Frame,
                        EffectiveVariantHash = PortableRuntimeV2CombinedModelsAtlasRules.ComputeEffectiveVariantHash(
                            identity.Archive,
                            identity.Record,
                            identity.Frame),
                        SourceContentHash = sourceContentHash,
                        SourceMipChainHash = sourceMipChainHash,
                        SourceWidth = family.Array.width,
                        SourceHeight = family.Array.height,
                        SourceMipCount = family.Array.mipmapCount,
                        PageIndex = family.PageIndex,
                        SliceIndex = identity.Slice,
                        SamplingScale = Vector2.one,
                        SourceWrapModeU = family.Source.WrapU,
                        SourceWrapModeV = family.Source.WrapV,
                        IsSrgb = family.Array.isDataSRGB,
                        FilterMode = family.Array.filterMode,
                        AnisoLevel = family.Array.anisoLevel,
                        MipMapBias = family.Array.mipMapBias,
                        CompatibilityHash = family.CompatibilityHash,
                    });
                }

                PortableRuntimeV2CombinedModelsAtlasCatalog catalog =
                    ScriptableObject.CreateInstance<PortableRuntimeV2CombinedModelsAtlasCatalog>();
                temporaryObjects.Add(catalog);
                catalog.SetRdbCookedData(
                    NextPowerOfTwo(maxDimension),
                    pages.ToArray(),
                    entries.ToArray());
                string validationError;
                if (!catalog.ValidateRdbCatalog(out validationError))
                    throw new InvalidDataException("Promoted RDB catalog failed validation: " + validationError);

                AssetDatabase.CreateAsset(catalog, CatalogPath);
                createdAssets.Add(CatalogPath);
                temporaryObjects.Remove(catalog);
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

                PortableRuntimeV2CombinedModelsAtlasTarget.ReloadCatalogAndRefreshTargets();
                Debug.Log(string.Format(
                    CultureInfo.InvariantCulture,
                    "[Portable Runtime V2 RDB Arrays] Promoted retained dataset {0}: {1} families, {2} mapped identities, {3} explicit stock fallbacks, max dimension {4}. Pixel payloads were copied and verified unchanged.",
                    PortableRuntimeV2CombinedModelsAtlasCatalog.RdbDatasetId,
                    pages.Count,
                    entries.Count,
                    fallbacks.Count,
                    NextPowerOfTwo(maxDimension)));
            }
            catch
            {
                for (int i = createdAssets.Count - 1; i >= 0; i--)
                    AssetDatabase.DeleteAsset(createdAssets[i]);
                AssetDatabase.SaveAssets();
                throw;
            }
            finally
            {
                for (int i = temporaryObjects.Count - 1; i >= 0; i--)
                    if (temporaryObjects[i] != null && !AssetDatabase.Contains(temporaryObjects[i]))
                        UnityEngine.Object.DestroyImmediate(temporaryObjects[i]);
            }
        }

        private static List<FamilyRow> ReadFamilies()
        {
            string path = DatasetRoot + "/Manifests/global_array_families.csv";
            List<string[]> rows = ReadCsv(path);
            List<FamilyRow> result = new List<FamilyRow>(rows.Count - 1);
            for (int i = 1; i < rows.Count; i++)
            {
                string[] row = rows[i];
                result.Add(new FamilyRow
                {
                    Id = Value(row, 0),
                    Width = ParseInt(Value(row, 1)),
                    Height = ParseInt(Value(row, 2)),
                    Format = Value(row, 3),
                    GraphicsFormat = Value(row, 4),
                    Srgb = ParseBool(Value(row, 5)),
                    MipCount = ParseInt(Value(row, 6)),
                    WrapU = ParseEnum<TextureWrapMode>(Value(row, 7)),
                    WrapV = ParseEnum<TextureWrapMode>(Value(row, 8)),
                    Filter = ParseEnum<FilterMode>(Value(row, 9)),
                    Aniso = ParseInt(Value(row, 10)),
                    MipBias = ParseFloat(Value(row, 11)),
                    UniqueSliceCount = ParseInt(Value(row, 13)),
                    ArrayPath = Value(row, 15),
                });
            }

            result.Sort(delegate(FamilyRow left, FamilyRow right)
            {
                return string.CompareOrdinal(left.Id, right.Id);
            });
            return result;
        }

        private static void ReadIdentityMappings(
            out List<IdentityRow> identities,
            out HashSet<string> fallbacks)
        {
            identities = new List<IdentityRow>();
            fallbacks = new HashSet<string>(StringComparer.Ordinal);
            HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
            List<string[]> baseRows = ReadCsv(
                DatasetRoot + "/Manifests/global_texture_identity_to_slice.csv");
            int baseMapped = 0;
            for (int i = 1; i < baseRows.Count; i++)
            {
                string[] row = baseRows[i];
                string identity = Value(row, 0);
                string familyId = Value(row, 4);
                string fallbackReason = Value(row, 6);
                if (string.IsNullOrEmpty(familyId) || !string.IsNullOrEmpty(fallbackReason))
                {
                    if (!string.IsNullOrEmpty(identity))
                        fallbacks.Add(identity);
                    continue;
                }

                identities.Add(new IdentityRow
                {
                    Archive = ParseInt(Value(row, 1)),
                    Record = ParseInt(Value(row, 2)),
                    Frame = ParseInt(Value(row, 3)),
                    FamilyId = familyId,
                    Slice = ParseInt(Value(row, 5)),
                });
                if (!seen.Add(identity))
                    throw new InvalidDataException("Duplicate RDB source identity in base manifest: " + identity);
                baseMapped++;
            }

            List<string[]> extensionRows = ReadCsv(
                DatasetRoot + "/WayrestMixedExtension/Manifests/wayrest_mixed_identity_map.csv");
            int extensionMapped = 0;
            for (int i = 1; i < extensionRows.Count; i++)
            {
                string[] row = extensionRows[i];
                if (!string.Equals(Value(row, 5), "static_opaque_array_compatible", StringComparison.Ordinal))
                    throw new InvalidDataException("Unexpected non-array identity in the retained mixed extension.");

                IdentityRow identity = new IdentityRow
                {
                    Archive = ParseInt(Value(row, 0)),
                    Record = ParseInt(Value(row, 1)),
                    Frame = ParseInt(Value(row, 2)),
                    FamilyId = Value(row, 3),
                    Slice = ParseInt(Value(row, 4)),
                };
                string key = IdentityKey(identity.Archive, identity.Record, identity.Frame);
                if (!seen.Add(key))
                    throw new InvalidDataException("RDB mixed extension duplicates an existing identity: " + key);
                identities.Add(identity);
                extensionMapped++;
            }

            if (baseMapped != ExpectedBaseMappedIdentityCount ||
                extensionMapped != ExpectedExtensionIdentityCount)
                throw new InvalidDataException("RDB identity map counts do not match retained qualification.");
        }

        private static string GetQualifiedArrayPath(FamilyRow family)
        {
            string extensionPath = DatasetRoot + "/WayrestMixedExtension/Arrays/GlobalRdbArray_" +
                family.Id + "_WayrestMixed.asset";
            return AssetDatabase.LoadAssetAtPath<Texture2DArray>(extensionPath) != null
                ? extensionPath
                : family.ArrayPath;
        }

        private static void ValidateFamilyArray(Texture2DArray array, FamilyRow family, string path)
        {
            if (array == null || array.width != family.Width || array.height != family.Height ||
                array.mipmapCount != family.MipCount || array.filterMode != family.Filter ||
                array.anisoLevel != family.Aniso ||
                !Mathf.Approximately(array.mipMapBias, family.MipBias) ||
                array.isDataSRGB != family.Srgb ||
                !string.Equals(array.format.ToString(), family.Format, StringComparison.Ordinal) ||
                !string.Equals(array.graphicsFormat.ToString(), family.GraphicsFormat, StringComparison.Ordinal) ||
                array.wrapModeU != family.WrapU || array.wrapModeV != family.WrapV)
                throw new InvalidDataException("Qualified RDB family contract mismatch: " + path);

            int expectedDepth = family.UniqueSliceCount;
            string familyId = family.Id;
            List<string[]> extensionRows = ReadCsv(
                DatasetRoot + "/WayrestMixedExtension/Manifests/wayrest_mixed_identity_map.csv");
            for (int i = 1; i < extensionRows.Count; i++)
                if (string.Equals(Value(extensionRows[i], 3), familyId, StringComparison.Ordinal))
                    expectedDepth++;
            if (array.depth != expectedDepth)
                throw new InvalidDataException("Qualified RDB family slice count mismatch: " + path);
        }

        private static ulong ComputeCompatibilityHash(
            FamilyRow family,
            Shader sourceShader,
            List<UnityEngine.Object> temporaryObjects)
        {
            Texture2D probe = new Texture2D(
                family.Width,
                family.Height,
                TextureFormat.RGBA32,
                family.MipCount > 1,
                !family.Srgb);
            temporaryObjects.Add(probe);
            probe.wrapModeU = family.WrapU;
            probe.wrapModeV = family.WrapV;
            probe.filterMode = family.Filter;
            probe.anisoLevel = family.Aniso;
            probe.mipMapBias = family.MipBias;

            Material material = new Material(sourceShader);
            temporaryObjects.Add(material);
            material.SetTexture("_MainTex", probe);
            material.SetColor("_Color", Color.white);

            ulong hash;
            PortableRuntimeV2CombinedModelsAtlasRules.CompatibilityRejectReason rejectReason;
            if (!PortableRuntimeV2CombinedModelsAtlasRules.TryComputeCompatibilityHash(
                    material,
                    probe,
                    out hash,
                    out rejectReason,
                    true))
                throw new InvalidDataException(
                    "RDB family is outside the current static array material contract: " +
                    family.Id + "/" + rejectReason);

            return hash;
        }

        private static void VerifyArrayPixelsIdentical(
            Texture2DArray source,
            Texture2DArray promoted,
            string familyId)
        {
            if (source.width != promoted.width || source.height != promoted.height ||
                source.depth != promoted.depth || source.mipmapCount != promoted.mipmapCount)
                throw new InvalidDataException("Promoted RDB array shape changed: " + familyId);

            for (int slice = 0; slice < source.depth; slice++)
                for (int mip = 0; mip < source.mipmapCount; mip++)
                {
                    Color32[] sourcePixels = source.GetPixels32(slice, mip);
                    Color32[] promotedPixels = promoted.GetPixels32(slice, mip);
                    if (sourcePixels.Length != promotedPixels.Length)
                        throw new InvalidDataException("Promoted RDB mip length changed: " + familyId);
                    for (int pixel = 0; pixel < sourcePixels.Length; pixel++)
                    {
                        Color32 left = sourcePixels[pixel];
                        Color32 right = promotedPixels[pixel];
                        if (left.r != right.r || left.g != right.g || left.b != right.b || left.a != right.a)
                            throw new InvalidDataException("Promoted RDB pixel payload changed: " + familyId);
                    }
                }
        }

        private static List<string[]> ReadCsv(string relativeAssetPath)
        {
            string fullPath = Path.Combine(Directory.GetParent(Application.dataPath).FullName, relativeAssetPath);
            if (!File.Exists(fullPath))
                throw new FileNotFoundException("Retained RDB manifest is missing.", relativeAssetPath);
            string[] lines = File.ReadAllLines(fullPath);
            List<string[]> rows = new List<string[]>(lines.Length);
            for (int i = 0; i < lines.Length; i++)
            {
                if (string.IsNullOrWhiteSpace(lines[i]))
                    continue;
                string[] values = lines[i].Split(',');
                for (int valueIndex = 0; valueIndex < values.Length; valueIndex++)
                    values[valueIndex] = values[valueIndex].Trim().Trim('"');
                rows.Add(values);
            }
            return rows;
        }

        private static string Value(string[] row, int index)
        {
            if (row == null || index < 0 || index >= row.Length)
                throw new InvalidDataException("RDB manifest row has too few columns.");
            return row[index];
        }

        private static int ParseInt(string value)
        {
            return int.Parse(value, NumberStyles.Integer, CultureInfo.InvariantCulture);
        }

        private static float ParseFloat(string value)
        {
            return float.Parse(value, NumberStyles.Float, CultureInfo.InvariantCulture);
        }

        private static bool ParseBool(string value)
        {
            return bool.Parse(value);
        }

        private static T ParseEnum<T>(string value) where T : struct
        {
            return (T)Enum.Parse(typeof(T), value, true);
        }

        private static string IdentityKey(int archive, int record, int frame)
        {
            return archive.ToString(CultureInfo.InvariantCulture) + ":" +
                record.ToString(CultureInfo.InvariantCulture) + ":" +
                frame.ToString(CultureInfo.InvariantCulture);
        }

        private static ulong HashString(string value)
        {
            unchecked
            {
                ulong hash = 14695981039346656037UL;
                for (int i = 0; i < value.Length; i++)
                    hash = (hash ^ value[i]) * 1099511628211UL;
                return hash == 0 ? 1UL : hash;
            }
        }

        private static int NextPowerOfTwo(int value)
        {
            int result = 1;
            while (result < value)
                result <<= 1;
            return result;
        }

        private static void EnsureFolder(string assetPath)
        {
            string[] segments = assetPath.Split('/');
            string current = segments[0];
            for (int i = 1; i < segments.Length; i++)
            {
                string next = current + "/" + segments[i];
                if (!AssetDatabase.IsValidFolder(next))
                    AssetDatabase.CreateFolder(current, segments[i]);
                current = next;
            }
        }
    }
}
