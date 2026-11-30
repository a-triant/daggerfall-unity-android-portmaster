#if UNITY_EDITOR
using System;
using System.IO;
using DaggerfallWorkshop.PortableRuntimeV2;
using UnityEditor;
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2EditorTools
{
    /// <summary>
    /// Builds a scalar-only runtime catalog from the retained full cooker
    /// catalog. The source textures, cooked arrays, and cooked materials remain
    /// owned by the original catalog and are never copied into this resource.
    /// </summary>
    public static class PortableRuntimeV2CombinedModelsArrayRuntimeMetadataBuilder
    {
        private const string SourceAssetPath =
            "Assets/Resources/PortableRuntimeV2/CombinedModels/CombinedModelsAtlasCatalog.asset";
        private const string RuntimeMetadataAssetPath =
            "Assets/Resources/PortableRuntimeV2/CombinedModels/CombinedModelsAtlasMetadataCatalog.asset";

        [MenuItem("Daggerfall Tools/Portable Runtime V2/Build Exterior Array Runtime Metadata")]
        public static void BuildRuntimeMetadataCatalog()
        {
            PortableRuntimeV2CombinedModelsAtlasCatalog candidate = null;
            try
            {
                if (EditorApplication.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode)
                    throw new InvalidOperationException("Stop Play Mode before building runtime Array metadata.");
                if (EditorApplication.isCompiling || EditorApplication.isUpdating)
                    throw new InvalidOperationException("Wait for Unity compilation and AssetDatabase updates to finish.");

                PortableRuntimeV2CombinedModelsAtlasCatalog source =
                    AssetDatabase.LoadAssetAtPath<PortableRuntimeV2CombinedModelsAtlasCatalog>(SourceAssetPath);
                string validationError = null;
                if (source == null || !source.ValidateCatalog(out validationError))
                    throw new InvalidOperationException("The full exterior source catalog is invalid: " +
                        (validationError ?? "asset missing"));

                PortableRuntimeV2CombinedModelsAtlasCatalog.Page[] pages =
                    new PortableRuntimeV2CombinedModelsAtlasCatalog.Page[source.PageCount];
                for (int i = 0; i < pages.Length; i++)
                {
                    PortableRuntimeV2CombinedModelsAtlasCatalog.Page page = source.Pages[i];
                    if (page.TextureArray == null || page.Material == null || page.Material.shader == null)
                        throw new InvalidOperationException("Source page " + i + " is missing its validated production payload.");

                    page.RuntimeArrayFormat = page.TextureArray.format;
                    page.RuntimeArrayShader = page.Material.shader;
                    page.Texture = null;
                    page.TextureArray = null;
                    page.Material = null;
                    pages[i] = page;
                }

                PortableRuntimeV2CombinedModelsAtlasCatalog.Entry[] entries =
                    new PortableRuntimeV2CombinedModelsAtlasCatalog.Entry[source.EntryCount];
                for (int i = 0; i < entries.Length; i++)
                    entries[i] = source.Entries[i];

                candidate = ScriptableObject.CreateInstance<PortableRuntimeV2CombinedModelsAtlasCatalog>();
                candidate.name = "CombinedModelsAtlasMetadataCatalog";
                candidate.SetArrayCookedData(source.MaxArrayDimension, pages, entries);
                if (!candidate.ValidateDeviceRuntimeMetadataCatalog(out validationError))
                    throw new InvalidOperationException("Generated runtime metadata failed validation: " + validationError);

                PortableRuntimeV2CombinedModelsAtlasCatalog existing =
                    AssetDatabase.LoadAssetAtPath<PortableRuntimeV2CombinedModelsAtlasCatalog>(RuntimeMetadataAssetPath);
                if (existing != null)
                {
                    EditorUtility.CopySerialized(candidate, existing);
                    EditorUtility.SetDirty(existing);
                    UnityEngine.Object.DestroyImmediate(candidate);
                    candidate = null;
                }
                else
                {
                    string projectRoot = Directory.GetParent(Application.dataPath).FullName;
                    string runtimeMetadataFullPath = Path.Combine(
                        projectRoot,
                        RuntimeMetadataAssetPath.Replace('/', Path.DirectorySeparatorChar));
                    if (File.Exists(runtimeMetadataFullPath))
                        throw new InvalidOperationException("A non-catalog asset already occupies " + RuntimeMetadataAssetPath);
                    AssetDatabase.CreateAsset(candidate, RuntimeMetadataAssetPath);
                    candidate = null;
                }

                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
                PortableRuntimeV2CombinedModelsAtlasCatalog saved =
                    AssetDatabase.LoadAssetAtPath<PortableRuntimeV2CombinedModelsAtlasCatalog>(RuntimeMetadataAssetPath);
                validationError = null;
                if (saved == null || !saved.ValidateDeviceRuntimeMetadataCatalog(out validationError) ||
                    saved.PageCount != source.PageCount || saved.EntryCount != source.EntryCount)
                    throw new InvalidOperationException("Saved runtime metadata did not pass its reload check: " +
                        (validationError ?? "catalog counts differ"));

                Debug.Log("[CombinedModels Array Runtime Metadata] Built cache-only runtime metadata: pages=" +
                    saved.PageCount + " entries=" + saved.EntryCount + " path=" + RuntimeMetadataAssetPath +
                    ". Full cooker catalog and cooked payloads were preserved.");
            }
            catch (Exception exception)
            {
                Debug.LogError("[CombinedModels Array Runtime Metadata] Build failed safely: " + exception);
            }
            finally
            {
                if (candidate != null)
                    UnityEngine.Object.DestroyImmediate(candidate);
            }
        }
    }
}
#endif
