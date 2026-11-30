#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using DaggerfallWorkshop.RmbLodExperiments;
using UnityEditor;
using UnityEngine;

namespace DaggerfallWorkshop
{
    public static partial class PortableRuntimeV2ExteriorFarLodCatalogBuilder
    {
        private const string GlobalOrdinaryFarOutputRoot =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output";
        private const string GlobalOrdinaryFarImportMenuPath =
            "Daggerfall Tools/Portable Runtime V2/Experiments/Import Next Validated Global Ordinary-Only FAR Candidate";
        private const string GlobalOrdinaryFarRuntimeFolder =
            "Assets/Resources/PortableRuntimeV2/UniversalRmbFar";
        private const int GlobalOrdinaryFarMapId = 1291010263;
        private const int GlobalOrdinaryFarLayoutX = 5;
        private const int GlobalOrdinaryFarLayoutZ = 6;
        private const int GlobalOrdinaryFarCandidatesPerImportPass = 20;
        private const float GlobalOrdinaryFarMaximumTriangleRatio = 0.90f;
        private const double GlobalOrdinaryFarMinimumSilhouetteIou = 0.98;

        private sealed class GlobalOrdinaryFarClassification
        {
            public string BlockName;
            public string MapState;
            public int ArchiveIndex;
            public int VisualUnitRows;
            public int OrdinaryOpaqueRows;
            public int SourceTriangles;
        }

        private sealed class GlobalOrdinaryFarManifestCandidate
        {
            public CandidateManifest Manifest;
            public string ManifestAssetPath;
            public int MapPlacements;
        }

        [MenuItem(GlobalOrdinaryFarImportMenuPath)]
        private static void AppendNextGlobalOrdinaryFarCandidateFromMenu()
        {
            List<string> summaries = new List<string>();
            int imported = 0;
            string terminal = null;
            Exception failure = null;
            PortableRuntimeV2ExteriorFarLodCatalog startingCatalog =
                AssetDatabase.LoadAssetAtPath<PortableRuntimeV2ExteriorFarLodCatalog>(RuntimeCatalogPath);
            PortableRuntimeV2ExteriorFarLodCatalog.Entry[] originalEntries =
                startingCatalog == null || startingCatalog.Entries == null
                    ? null
                    : startingCatalog.Entries;
            System.Diagnostics.Stopwatch importWatch = System.Diagnostics.Stopwatch.StartNew();
            try
            {
                for (int i = 0; i < GlobalOrdinaryFarCandidatesPerImportPass; i++)
                {
                    string summary = AppendNextGlobalOrdinaryFarCandidate(true);
                    if (summary.StartsWith("no unintegrated exact-source ordinary-only manifest",
                            StringComparison.OrdinalIgnoreCase))
                    {
                        terminal = summary;
                        break;
                    }

                    summaries.Add(summary);
                    imported++;
                }
            }
            catch (Exception exception)
            {
                failure = exception;
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            importWatch.Stop();

            PortableRuntimeV2ExteriorFarLodCatalog catalog =
                AssetDatabase.LoadAssetAtPath<PortableRuntimeV2ExteriorFarLodCatalog>(RuntimeCatalogPath);
            string catalogState;
            string catalogError = null;
            if (catalog == null || !catalog.Validate(out catalogError) ||
                !HasFarCatalogComposition(catalog, catalog == null || catalog.Entries == null ? -1 : catalog.Entries.Length))
            {
                catalogState = "finalCatalogValidation=FAILED; detail=" + catalogError;
                if (failure == null)
                    failure = new InvalidDataException(catalogState);

                if (catalog != null && originalEntries != null && catalog.Entries != null &&
                    catalog.Entries.Length > originalEntries.Length)
                {
                    for (int i = originalEntries.Length; i < catalog.Entries.Length; i++)
                    {
                        PortableRuntimeV2ExteriorFarLodCatalog.Entry entry = catalog.Entries[i];
                        string addedMeshPath = entry == null || entry.FarLodMesh == null
                            ? null
                            : AssetDatabase.GetAssetPath(entry.FarLodMesh);
                        if (!string.IsNullOrEmpty(addedMeshPath))
                            AssetDatabase.DeleteAsset(addedMeshPath);
                    }
                    catalog.ConfigureForBuild(PortableRuntimeV2ExteriorFarLodCatalog.ExpectedCatalogId, originalEntries);
                    EditorUtility.SetDirty(catalog);
                    AssetDatabase.SaveAssets();
                    AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                    catalogState += "; batchAdditionsRolledBack=true";
                }
            }
            else
            {
                catalogState = "finalCatalogValidation=passed; entries=" + catalog.Entries.Length;
            }

            string batchSummary = "Global ordinary-only FAR catalog batch completed: requested=" +
                GlobalOrdinaryFarCandidatesPerImportPass + "; imported=" + imported +
                "; importAndReadbackMs=" + importWatch.Elapsed.TotalMilliseconds.ToString("F1", CultureInfo.InvariantCulture) +
                "; terminal=" + (terminal ?? "batch limit reached") + "; " + catalogState +
                "; candidates=" + string.Join(" || ", summaries.ToArray());
            if (failure == null)
                Debug.Log(batchSummary);
            else
                Debug.LogWarning(batchSummary + "; stopped=" + failure);
        }

        private static string AppendNextGlobalOrdinaryFarCandidate(bool deferAssetRefresh)
        {
            if (EditorApplication.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode ||
                EditorApplication.isCompiling || EditorApplication.isUpdating)
                throw new InvalidOperationException("Global FAR catalog import requires an idle stopped Editor.");

            PortableRuntimeV2ExteriorFarLodCatalog catalog =
                AssetDatabase.LoadAssetAtPath<PortableRuntimeV2ExteriorFarLodCatalog>(RuntimeCatalogPath);
            if (catalog == null)
                throw new InvalidDataException("The exact-source FAR catalog asset is missing.");
            if (!catalog.Validate(out string catalogError) ||
                !HasFarCatalogComposition(catalog, catalog.Entries.Length))
                throw new InvalidDataException("The current exact-source FAR catalog is invalid or unrecognized: " + catalogError);

            string classificationPath = OfflineRmbLodPrototypeGenerator.FindLatestPartialFarGlobalClassification();
            string inventoryPath = Path.GetFullPath(
                OfflineRmbLodPrototypeGenerator.PartialFarGlobalArchiveInventoryPath);
            if (string.IsNullOrWhiteSpace(classificationPath) || !File.Exists(inventoryPath))
                throw new FileNotFoundException("The retained 920-RMB source classification or archive inventory is missing.");

            Dictionary<string, int> placements =
                OfflineRmbLodPrototypeGenerator.ReadGlobalRmbPlacementCounts(inventoryPath);
            Dictionary<string, GlobalOrdinaryFarClassification> ordinaryRows =
                ReadGlobalOrdinaryFarClassification(classificationPath, placements);
            string outputRoot = ResolveProjectPath(GlobalOrdinaryFarOutputRoot);
            if (!Directory.Exists(outputRoot))
                throw new DirectoryNotFoundException("The retained ordinary-only FAR output root is missing: " + outputRoot);

            string[] manifests = Directory.GetFiles(
                outputRoot, "coverage-and-measurements.json", SearchOption.AllDirectories);
            Array.Sort(manifests, StringComparer.OrdinalIgnoreCase);
            List<GlobalOrdinaryFarManifestCandidate> candidates = new List<GlobalOrdinaryFarManifestCandidate>();
            int staleManifestCount = 0;
            int unsupportedManifestCount = 0;
            for (int i = 0; i < manifests.Length; i++)
            {
                CandidateManifest manifest;
                try
                {
                    manifest = JsonUtility.FromJson<CandidateManifest>(File.ReadAllText(manifests[i]));
                }
                catch (Exception)
                {
                    unsupportedManifestCount++;
                    continue;
                }

                if (manifest == null || string.IsNullOrWhiteSpace(manifest.sourceBlock) ||
                    string.Equals(manifest.sourceBlock, "ARMRAL00.RMB", StringComparison.OrdinalIgnoreCase))
                    continue;

                GlobalOrdinaryFarClassification row;
                if (!ordinaryRows.TryGetValue(manifest.sourceBlock, out row))
                    continue;
                long inventoriedTriangles = (long)manifest.originalTriangles + manifest.standaloneMeshTriangleCount;
                if (manifest.sourceBsaRecordIndex != row.ArchiveIndex ||
                    manifest.standaloneMeshTriangleCount < 0 || inventoriedTriangles != row.SourceTriangles)
                {
                    staleManifestCount++;
                    continue;
                }

                int mapPlacements;
                if (!placements.TryGetValue(row.BlockName, out mapPlacements))
                    throw new InvalidDataException("Ordinary-only classification has no exact global inventory row: " + row.BlockName);
                if (!HasValidatedGlobalOrdinaryFarMeasurements(manifest))
                {
                    unsupportedManifestCount++;
                    continue;
                }

                string manifestAssetPath = GetProjectAssetPath(manifests[i]);
                if (!IsUnderOutputRoot(manifestAssetPath) ||
                    !IsUnderOutputRoot(manifest.sourceMeshAsset) ||
                    !IsUnderOutputRoot(manifest.lodMeshAsset))
                {
                    unsupportedManifestCount++;
                    continue;
                }

                candidates.Add(new GlobalOrdinaryFarManifestCandidate
                {
                    Manifest = manifest,
                    ManifestAssetPath = manifestAssetPath,
                    MapPlacements = mapPlacements,
                });
            }

            candidates.Sort(delegate(GlobalOrdinaryFarManifestCandidate left, GlobalOrdinaryFarManifestCandidate right)
            {
                int placementOrder = right.MapPlacements.CompareTo(left.MapPlacements);
                if (placementOrder != 0)
                    return placementOrder;
                int triangleOrder = right.Manifest.originalTriangles.CompareTo(left.Manifest.originalTriangles);
                if (triangleOrder != 0)
                    return triangleOrder;
                int nameOrder = string.Compare(left.Manifest.sourceBlock, right.Manifest.sourceBlock,
                    StringComparison.OrdinalIgnoreCase);
                return nameOrder != 0
                    ? nameOrder
                    : string.Compare(left.ManifestAssetPath, right.ManifestAssetPath, StringComparison.OrdinalIgnoreCase);
            });

            int skippedCatalogued = 0;
            int skippedOwnedOutput = 0;
            for (int i = 0; i < candidates.Count; i++)
            {
                GlobalOrdinaryFarManifestCandidate candidate = candidates[i];
                CandidateManifest manifest = candidate.Manifest;
                PortableRuntimeV2ExteriorFarLodCatalog.Entry sameNameEntry =
                    FindEntryByBlockName(catalog, manifest.sourceBlock);
                if (sameNameEntry != null)
                {
                    if (sameNameEntry.BlockRecordIndex != manifest.sourceBsaRecordIndex ||
                        sameNameEntry.BlockPosition != manifest.sourceBsaPosition)
                        throw new InvalidDataException("Catalog identity differs from the retained candidate for " +
                            manifest.sourceBlock + "; refusing a duplicate-name append.");
                    skippedCatalogued++;
                    continue;
                }

                string runtimeMeshPath = GlobalOrdinaryFarRuntimeFolder + "/" +
                    Path.GetFileNameWithoutExtension(manifest.sourceBlock) +
                    "_Temperate_Summer_Day_OfflineFarLod.asset";
                if (File.Exists(ResolveProjectPath(runtimeMeshPath)) ||
                    AssetDatabase.LoadAssetAtPath<Mesh>(runtimeMeshPath) != null)
                {
                    skippedOwnedOutput++;
                    continue;
                }

                FarCandidateSpecification specification = new FarCandidateSpecification
                {
                    BlockName = manifest.sourceBlock,
                    RecordIndex = manifest.sourceBsaRecordIndex,
                    Position = manifest.sourceBsaPosition,
                    MapId = manifest.mapId,
                    LayoutX = manifest.layoutX,
                    LayoutZ = manifest.layoutZ,
                    Climate = manifest.sourceClimate,
                    Season = manifest.sourceSeason,
                    WindowStyle = manifest.sourceWindowStyle,
                    ManifestPath = candidate.ManifestAssetPath,
                    SourceMeshPath = manifest.sourceMeshAsset,
                    LodMeshPath = manifest.lodMeshAsset,
                    RuntimeMeshPath = runtimeMeshPath,
                    ExistingEntryCount = catalog.Entries.Length,
                    SourceVertices = manifest.originalVertices,
                    SourceTriangles = manifest.originalTriangles,
                    SourceSubmeshes = manifest.originalSubmeshes,
                    SourceMaterialSlots = manifest.originalMaterialSlots,
                    LodVertices = manifest.lodVertices,
                    LodTriangles = manifest.lodTriangles,
                    LodSubmeshes = manifest.lodSubmeshes,
                    UseAggressiveLod = false,
                    MinimumSilhouetteIou = GlobalOrdinaryFarMinimumSilhouetteIou,
                    MaximumTriangleRatio = GlobalOrdinaryFarMaximumTriangleRatio,
                    RequiresOneStaticRenderer = manifest.standaloneMeshObjectCount == 0,
                    PreserveStandaloneStockMeshes = manifest.standaloneMeshObjectCount > 0,
                    ExpectedStandaloneMeshObjectCount = manifest.standaloneMeshObjectCount,
                    ExpectedStandaloneMeshTriangleCount = manifest.standaloneMeshTriangleCount,
                };

                string summary = AppendOfflineFarCandidate(catalog, specification, deferAssetRefresh);
                return summary + "; globalOrdinarySourceClass=ORDINARY_ONLY" +
                    "; mapPlacements=" + candidate.MapPlacements +
                    "; farCoverage=CombinedModelsRendererOnly" +
                    "; standaloneStockMeshObjects=" + manifest.standaloneMeshObjectCount +
                    "/" + manifest.standaloneMeshTriangleCount + " triangles" +
                    "; geometry=" + manifest.originalTriangles + "->" + manifest.lodTriangles + " triangles" +
                    "; materialSlots=" + manifest.originalMaterialSlots + "->1" +
                    "; candidateManifest=" + candidate.ManifestAssetPath +
                    "; importedPreviouslyEligibleManifests=" + skippedCatalogued +
                    "; staleIdentityManifests=" + staleManifestCount +
                    "; rejectedManifestConditions=" + unsupportedManifestCount +
                    "; unownedRuntimeMeshConflicts=" + skippedOwnedOutput;
            }

            return "no unintegrated exact-source ordinary-only manifest met the 0.90 triangle, one-submesh, " +
                "exact-bounds, and three-view 0.98 silhouette gates; eligibleManifests=" + candidates.Count +
                "; alreadyCatalogued=" + skippedCatalogued +
                "; staleIdentityManifests=" + staleManifestCount +
                "; rejectedManifestConditions=" + unsupportedManifestCount +
                "; unownedRuntimeMeshConflicts=" + skippedOwnedOutput;
        }

        private static Dictionary<string, GlobalOrdinaryFarClassification> ReadGlobalOrdinaryFarClassification(
            string classificationPath,
            Dictionary<string, int> placements)
        {
            string[] lines = File.ReadAllLines(classificationPath);
            if (lines.Length < 2)
                throw new InvalidDataException("The 920-RMB global classification is empty.");

            Dictionary<string, int> columns = BuildGlobalOrdinaryFarHeaderIndices(lines[0]);
            string[] required =
            {
                "archiveIndex", "rmbName", "mapState", "visualUnitRows", "windowRows", "emissiveRows",
                "windowAndEmissionRows", "ordinaryOpaqueRows", "otherRiskRows", "unknownMaterialRows",
                "animatedMaterialRows", "spectralMaterialRows", "cutoutTransparentMaterialRows",
                "normalMappedMaterialRows", "specialMaterialRows", "windowEmissionSpecialRows",
                "invalidUnitRows", "sourceTriangles", "exceptionTriangles", "ordinaryTriangles", "sourceClass",
            };
            for (int i = 0; i < required.Length; i++)
                if (!columns.ContainsKey(required[i]))
                    throw new InvalidDataException("The global classification is missing " + required[i] + ".");

            Dictionary<string, GlobalOrdinaryFarClassification> result =
                new Dictionary<string, GlobalOrdinaryFarClassification>(StringComparer.OrdinalIgnoreCase);
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            int classifiedRows = 0;
            for (int i = 1; i < lines.Length; i++)
            {
                if (string.IsNullOrWhiteSpace(lines[i]))
                    continue;
                string[] fields = lines[i].Split('\t');
                string name = ReadGlobalOrdinaryFarTsv(fields, columns, "rmbName");
                if (string.IsNullOrWhiteSpace(name) || !seen.Add(name) || !placements.ContainsKey(name))
                    throw new InvalidDataException("The global source classification has an unknown or duplicate identity at row " + i + ".");
                classifiedRows++;

                // This closed identity's prior accepted assets and evidence are intentionally out of scope.
                if (string.Equals(name, "ARMRAL00.RMB", StringComparison.OrdinalIgnoreCase))
                    continue;
                if (ReadGlobalOrdinaryFarTsv(fields, columns, "sourceClass") != "ORDINARY_ONLY")
                    continue;

                int archiveIndex = ParseGlobalOrdinaryFarInt(fields, columns, "archiveIndex", i);
                int visualUnitRows = ParseGlobalOrdinaryFarInt(fields, columns, "visualUnitRows", i);
                int ordinaryOpaqueRows = ParseGlobalOrdinaryFarInt(fields, columns, "ordinaryOpaqueRows", i);
                int sourceTriangles = ParseGlobalOrdinaryFarInt(fields, columns, "sourceTriangles", i);
                int ordinaryTriangles = ParseGlobalOrdinaryFarInt(fields, columns, "ordinaryTriangles", i);
                string mapState = ReadGlobalOrdinaryFarTsv(fields, columns, "mapState");
                string[] zeroRiskColumns =
                {
                    "windowRows", "emissiveRows", "windowAndEmissionRows", "otherRiskRows", "unknownMaterialRows",
                    "animatedMaterialRows", "spectralMaterialRows", "cutoutTransparentMaterialRows",
                    "normalMappedMaterialRows", "specialMaterialRows", "windowEmissionSpecialRows",
                    "invalidUnitRows", "exceptionTriangles",
                };
                bool allRisksZero = true;
                for (int riskIndex = 0; riskIndex < zeroRiskColumns.Length; riskIndex++)
                    if (ParseGlobalOrdinaryFarInt(fields, columns, zeroRiskColumns[riskIndex], i) != 0)
                        allRisksZero = false;
                if (visualUnitRows <= 0 || ordinaryOpaqueRows != visualUnitRows || sourceTriangles < 0 ||
                    ordinaryTriangles != sourceTriangles || !allRisksZero)
                    throw new InvalidDataException("The ORDINARY_ONLY row has unclassified or unsupported material rows at row " + i + ".");

                // Reserve-only identities remain classified but cannot become streamed placement candidates.
                if (mapState != "MAPS_BACKED")
                    continue;

                result.Add(name, new GlobalOrdinaryFarClassification
                {
                    BlockName = name,
                    MapState = mapState,
                    ArchiveIndex = archiveIndex,
                    VisualUnitRows = visualUnitRows,
                    OrdinaryOpaqueRows = ordinaryOpaqueRows,
                    SourceTriangles = sourceTriangles,
                });
            }

            if (classifiedRows != 920 || seen.Count != placements.Count)
                throw new InvalidDataException("Global classification/inventory identity counts differ: " +
                    classifiedRows + " versus " + placements.Count + ".");
            return result;
        }

        private static bool HasValidatedGlobalOrdinaryFarMeasurements(CandidateManifest manifest)
        {
            if (manifest == null || manifest.sourceClimate != "Temperate" ||
                manifest.sourceSeason != "Summer" || manifest.sourceWindowStyle != "Day" ||
                manifest.mapId != GlobalOrdinaryFarMapId || manifest.layoutX != GlobalOrdinaryFarLayoutX ||
                manifest.layoutZ != GlobalOrdinaryFarLayoutZ || manifest.sourceBsaRecordIndex < 0 ||
                manifest.sourceBsaPosition < 0 || manifest.originalVertices <= 0 ||
                manifest.originalTriangles <= 0 ||
                manifest.originalSubmeshes <= 1 || manifest.originalMaterialSlots <= 1 ||
                manifest.originalSubmeshes != manifest.originalMaterialSlots ||
                manifest.lodVertices <= 0 || manifest.lodTriangles <= 0 ||
                manifest.lodTriangles >= manifest.originalTriangles || manifest.lodSubmeshes != 1 ||
                manifest.lodMaterialSlots != 1 || !manifest.lodBoundsMatch ||
                manifest.standaloneMeshObjectCount < 0 || manifest.standaloneMeshTriangleCount < 0 ||
                ((manifest.standaloneMeshObjectCount > 0 || manifest.standaloneMeshTriangleCount > 0) &&
                 !string.Equals(manifest.farCoverage,
                     "CombinedModelsRendererOnly; standaloneRmbObjectsRemainStock", StringComparison.Ordinal)) ||
                manifest.lodTargetTriangleRatio <= 0.0f ||
                manifest.lodTargetTriangleRatio > GlobalOrdinaryFarMaximumTriangleRatio ||
                manifest.lodSilhouetteIou == null || manifest.lodSilhouetteIou.Length != 3 ||
                manifest.lodSilhouetteIou[0] < GlobalOrdinaryFarMinimumSilhouetteIou ||
                manifest.lodSilhouetteIou[1] < GlobalOrdinaryFarMinimumSilhouetteIou ||
                manifest.lodSilhouetteIou[2] < GlobalOrdinaryFarMinimumSilhouetteIou)
                return false;

            int maximumTriangles = Mathf.CeilToInt(
                manifest.originalTriangles * GlobalOrdinaryFarMaximumTriangleRatio);
            return manifest.lodTriangles <= maximumTriangles &&
                !string.IsNullOrWhiteSpace(manifest.sourceMeshAsset) &&
                !string.IsNullOrWhiteSpace(manifest.lodMeshAsset);
        }

        private static PortableRuntimeV2ExteriorFarLodCatalog.Entry FindEntryByBlockName(
            PortableRuntimeV2ExteriorFarLodCatalog catalog,
            string blockName)
        {
            PortableRuntimeV2ExteriorFarLodCatalog.Entry[] entries = catalog == null ? null : catalog.Entries;
            if (entries == null)
                return null;
            for (int i = 0; i < entries.Length; i++)
                if (entries[i] != null && string.Equals(entries[i].BlockName, blockName,
                        StringComparison.OrdinalIgnoreCase))
                    return entries[i];
            return null;
        }

        private static Dictionary<string, int> BuildGlobalOrdinaryFarHeaderIndices(string line)
        {
            string[] headers = line.Split('\t');
            Dictionary<string, int> result = new Dictionary<string, int>(StringComparer.Ordinal);
            for (int i = 0; i < headers.Length; i++)
                result[headers[i].Trim()] = i;
            return result;
        }

        private static string ReadGlobalOrdinaryFarTsv(
            string[] fields,
            Dictionary<string, int> columns,
            string name)
        {
            int index;
            return fields != null && columns.TryGetValue(name, out index) &&
                index >= 0 && index < fields.Length ? fields[index].Trim() : string.Empty;
        }

        private static int ParseGlobalOrdinaryFarInt(
            string[] fields,
            Dictionary<string, int> columns,
            string name,
            int row)
        {
            int value;
            if (!int.TryParse(ReadGlobalOrdinaryFarTsv(fields, columns, name), NumberStyles.Integer,
                    CultureInfo.InvariantCulture, out value))
                throw new InvalidDataException("Global classification has an invalid integer in " + name + " at row " + row + ".");
            return value;
        }

        private static string ResolveProjectPath(string projectRelativePath)
        {
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            return Path.GetFullPath(Path.Combine(
                projectRoot, projectRelativePath.Replace('/', Path.DirectorySeparatorChar)));
        }

        private static string GetProjectAssetPath(string absolutePath)
        {
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            return Path.GetRelativePath(projectRoot, absolutePath).Replace('\\', '/');
        }

        private static bool IsUnderOutputRoot(string projectRelativeAssetPath)
        {
            if (string.IsNullOrWhiteSpace(projectRelativeAssetPath))
                return false;
            string fullPath = ResolveProjectPath(projectRelativeAssetPath);
            string outputRoot = ResolveProjectPath(GlobalOrdinaryFarOutputRoot).TrimEnd(
                Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
            return fullPath.StartsWith(outputRoot, StringComparison.OrdinalIgnoreCase);
        }
    }
}
#endif
