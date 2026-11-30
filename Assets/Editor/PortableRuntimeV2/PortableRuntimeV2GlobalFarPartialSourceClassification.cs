#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Utility;
using UnityEditor;
using UnityEngine;

namespace DaggerfallWorkshop.RmbLodExperiments
{
    /// <summary>
    /// Reusable read-only source-material classification across the retained
    /// 920-RMB inventory. This is an offline prioritization report: source-row
    /// classes do not establish FAR runtime eligibility or Hybrid coverage.
    /// </summary>
    internal static class PortableRuntimeV2GlobalFarPartialSourceClassification
    {
        private const string ArchiveInventoryPath = "Experiments/RMBFinalClosure/rmb_archive_inventory.tsv";
        private const string VisualUnitInventoryPath = "Experiments/RMBFinalClosure/rmb_model_visual_units.tsv";
        private const string CityCensusPath = "RuntimeValidation_HLOD/CityGroupingCensus_20261013_115458/rmb_census.tsv";
        private const string PartialFarCatalogAssetPath =
            "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/PortableRuntimeV2ExteriorFarPartialLodCatalog.asset";

        private sealed class SourceIdentity
        {
            public string Name;
            public string MapState;
            public int ArchiveIndex;
            public int ModelObjects;
            public int VisualUnitInventoryRows;
            public int WindowRows;
            public int EmissiveRows;
            public int WindowAndEmissionRows;
            public int OrdinaryOpaqueRows;
            public int OtherRiskRows;
            public int UnknownMaterialRows;
            public int AnimatedMaterialRows;
            public int SpectralMaterialRows;
            public int CutoutTransparentMaterialRows;
            public int NormalMappedMaterialRows;
            public int SpecialMaterialRows;
            public int WindowEmissionSpecialRows;
            public int InvalidUnitRows;
            public int TotalSourceTriangles;
            public int ExceptionalSourceTriangles;
            public int OrdinarySourceTriangles;
            public int CityFallbackPlacements;
            public int CityPartialClassPlacements;
            public int CityPartialSafeClassPlacements;
            public int CityPartialOtherRiskPlacements;
            public int CityCatalogNightRecordConditionPlacements;
            public int CityExactNightCatalogPlacements;
            public int RecordIndex = -1;
            public long BlockPosition = -1;
            public bool SourceIdentityResolved;
            public bool HasPartialDayEntry;
            public bool HasPartialNightEntry;

            public bool HasWindowOrEmission { get { return WindowRows > 0 || EmissiveRows > 0; } }
            public string Classification
            {
                get
                {
                    if (ModelObjects == 0)
                        return "NO_MODEL_OBJECT_ROWS";
                    if (VisualUnitInventoryRows == 0)
                        return "NO_MODEL_VISUAL_UNIT_CLASSIFICATION";
                    if (HasWindowOrEmission && OrdinaryOpaqueRows > 0)
                        return OtherRiskRows == 0
                            ? "PARTIAL_FAR_SOURCE_CLASS_CANDIDATE"
                            : "PARTIAL_FAR_WITH_OTHER_SOURCE_VISUAL_FLAGS";
                    if (HasWindowOrEmission)
                        return OtherRiskRows == 0
                            ? "WINDOW_EMISSION_ONLY"
                            : "WINDOW_EMISSION_WITH_OTHER_SOURCE_VISUAL_FLAGS";
                    if (OrdinaryOpaqueRows > 0)
                        return OtherRiskRows == 0 ? "ORDINARY_ONLY" : "ORDINARY_WITH_OTHER_SOURCE_VISUAL_FLAGS";
                    if (OtherRiskRows > 0)
                        return "OTHER_OR_UNSUPPORTED_MATERIAL_CLASS";
                    return "OTHER_OR_UNKNOWN_MATERIAL_CLASS";
                }
            }
        }

        [MenuItem("Daggerfall Tools/Portable Runtime V2/Experiments/Classify Global FAR Partial Source Inventory")]
        private static void ClassifyFromMenu()
        {
            try
            {
                string summary = ClassifyGlobalInventory();
                Debug.Log("Global FAR partial source classification completed: " + summary);
            }
            catch (Exception exception)
            {
                Debug.LogError("Global FAR partial source classification stopped: " + exception.Message);
            }
        }

        private static string ClassifyGlobalInventory()
        {
            if (EditorApplication.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Run the global source classification only in Edit Mode.");
            DaggerfallUnity dfUnity = DaggerfallUnity.HasInstance
                ? DaggerfallUnity.Instance
                : UnityEngine.Object.FindObjectOfType<DaggerfallUnity>();
            bool exactSourceResolverAvailable = dfUnity != null && dfUnity.IsReady && dfUnity.IsPathValidated &&
                dfUnity.ContentReader != null && dfUnity.ContentReader.BlockFileReader != null;

            string archivePath = Path.GetFullPath(ArchiveInventoryPath);
            string visualPath = Path.GetFullPath(VisualUnitInventoryPath);
            string cityPath = Path.GetFullPath(CityCensusPath);
            if (!File.Exists(archivePath) || !File.Exists(visualPath) || !File.Exists(cityPath))
                throw new FileNotFoundException("One or more retained source-classification inputs are missing.");

            Dictionary<string, SourceIdentity> identities = ReadArchiveInventory(archivePath);
            int visualRowCount = AddVisualUnitClasses(visualPath, identities);
            PortableRuntimeV2ExteriorFarPartialLodCatalog catalog =
                AssetDatabase.LoadAssetAtPath<PortableRuntimeV2ExteriorFarPartialLodCatalog>(PartialFarCatalogAssetPath);
            if (catalog != null && !catalog.Validate(out string catalogError))
                throw new InvalidDataException("The current partial FAR catalog is invalid: " + catalogError);
            int exactCatalogEntries;
            int catalogArchiveIndexMatchedEntries = ApplyPartialCatalogCoverage(
                identities, catalog, exactSourceResolverAvailable, out exactCatalogEntries);
            ApplyCityControl(cityPath, identities, catalog, exactSourceResolverAvailable);

            int noModelObjectRows = 0;
            int noVisualUnitRows = 0;
            int identitiesWithVisualRows = 0;
            int ordinaryOnly = 0;
            int exceptionalOnly = 0;
            int partialSourceCandidates = 0;
            int partialWithOtherSourceFlags = 0;
            int exceptionalWithOtherSourceFlags = 0;
            int ordinaryWithOtherSourceFlags = 0;
            int otherOrUnknown = 0;
            int identitiesWithUnknownRows = 0;
            int identitiesWithAnimatedRows = 0;
            int identitiesWithSpectralRows = 0;
            int identitiesWithCutoutTransparentRows = 0;
            int identitiesWithNormalMappedRows = 0;
            int identitiesWithSpecialRows = 0;
            int identitiesWithWindowEmissionSpecialRows = 0;
            int identitiesWithInvalidUnitRows = 0;
            int windowEmissionSpecialRows = 0;
            int identitiesWithDayEntry = 0;
            int identitiesWithNightEntry = 0;
            int cityFallbackPlacements = 0;
            int cityPartialClassPlacements = 0;
            int cityPartialSafeClassPlacements = 0;
            int cityPartialOtherRiskPlacements = 0;
            int cityCatalogNightRecordConditionPlacements = 0;
            int cityExactNightCatalogPlacements = 0;

            List<string> output = new List<string>();
            output.Add("archiveIndex\trmbName\tmapState\tmodelObjects\tvisualUnitRows\twindowRows\temissiveRows\twindowAndEmissionRows\tordinaryOpaqueRows\totherRiskRows\tunknownMaterialRows\tanimatedMaterialRows\tspectralMaterialRows\tcutoutTransparentMaterialRows\tnormalMappedMaterialRows\tspecialMaterialRows\twindowEmissionSpecialRows\tinvalidUnitRows\tsourceTriangles\texceptionTriangles\tordinaryTriangles\tsourceClass\tsourceRecordIndex\tsourcePosition\texactSourceResolved\tpartialFarDayCatalogEntry\tpartialFarNightCatalogEntry\tcityFallbackPlacements\tcityPartialSourceClassPlacements\tcityPartialNoOtherSourceFlagsPlacements\tcityPartialWithOtherSourceVisualFlagsPlacements\tcityCatalogNightRecordConditionPlacements\tcityExactNightCatalogPlacements");
            foreach (KeyValuePair<string, SourceIdentity> pair in identities)
            {
                SourceIdentity identity = pair.Value;
                if (identity.VisualUnitInventoryRows > 0)
                    identitiesWithVisualRows++;
                switch (identity.Classification)
                {
                    case "NO_MODEL_OBJECT_ROWS": noModelObjectRows++; break;
                    case "NO_MODEL_VISUAL_UNIT_CLASSIFICATION": noVisualUnitRows++; break;
                    case "ORDINARY_ONLY": ordinaryOnly++; break;
                    case "WINDOW_EMISSION_ONLY": exceptionalOnly++; break;
                    case "PARTIAL_FAR_SOURCE_CLASS_CANDIDATE": partialSourceCandidates++; break;
                    case "PARTIAL_FAR_WITH_OTHER_SOURCE_VISUAL_FLAGS": partialWithOtherSourceFlags++; break;
                    case "WINDOW_EMISSION_WITH_OTHER_SOURCE_VISUAL_FLAGS": exceptionalWithOtherSourceFlags++; break;
                    case "ORDINARY_WITH_OTHER_SOURCE_VISUAL_FLAGS": ordinaryWithOtherSourceFlags++; break;
                    default: otherOrUnknown++; break;
                }
                if (identity.UnknownMaterialRows > 0) identitiesWithUnknownRows++;
                if (identity.AnimatedMaterialRows > 0) identitiesWithAnimatedRows++;
                if (identity.SpectralMaterialRows > 0) identitiesWithSpectralRows++;
                if (identity.CutoutTransparentMaterialRows > 0) identitiesWithCutoutTransparentRows++;
                if (identity.NormalMappedMaterialRows > 0) identitiesWithNormalMappedRows++;
                if (identity.SpecialMaterialRows > 0) identitiesWithSpecialRows++;
                if (identity.WindowEmissionSpecialRows > 0) identitiesWithWindowEmissionSpecialRows++;
                if (identity.InvalidUnitRows > 0) identitiesWithInvalidUnitRows++;
                windowEmissionSpecialRows += identity.WindowEmissionSpecialRows;
                if (identity.HasPartialDayEntry) identitiesWithDayEntry++;
                if (identity.HasPartialNightEntry) identitiesWithNightEntry++;
                cityFallbackPlacements += identity.CityFallbackPlacements;
                cityPartialClassPlacements += identity.CityPartialClassPlacements;
                cityPartialSafeClassPlacements += identity.CityPartialSafeClassPlacements;
                cityPartialOtherRiskPlacements += identity.CityPartialOtherRiskPlacements;
                cityCatalogNightRecordConditionPlacements += identity.CityCatalogNightRecordConditionPlacements;
                cityExactNightCatalogPlacements += identity.CityExactNightCatalogPlacements;

                output.Add(Row(identity));
            }

            string outputFolder = Path.Combine("RuntimeValidation_HLOD",
                "PartialFarGlobalSourceClassification_" +
                DateTime.UtcNow.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture));
            Directory.CreateDirectory(outputFolder);
            string reportPath = Path.Combine(outputFolder, "global-920-partial-far-source-classification.tsv");
            File.WriteAllText(Path.GetFullPath(reportPath), string.Join("\n", output.ToArray()) + "\n", new UTF8Encoding(false));

            string summary =
                "archiveIdentities=" + identities.Count +
                "; modelVisualUnitRows=" + visualRowCount +
                "; identitiesWithModelVisualRows=" + identitiesWithVisualRows +
                "; noModelObjectRows=" + noModelObjectRows +
                "; noVisualUnitRows=" + noVisualUnitRows +
                "; ordinaryOnly=" + ordinaryOnly +
                "; windowEmissionOnly=" + exceptionalOnly +
                "; partialFarNoOtherSourceFlags=" + partialSourceCandidates +
                "; partialFarWithOtherSourceVisualFlags=" + partialWithOtherSourceFlags +
                "; partialFarMixedSourceIdentities=" + (partialSourceCandidates + partialWithOtherSourceFlags) +
                "; windowEmissionWithOtherSourceVisualFlags=" + exceptionalWithOtherSourceFlags +
                "; ordinaryWithOtherSourceVisualFlags=" + ordinaryWithOtherSourceFlags +
                "; identitiesWithUnknownMaterialRows=" + identitiesWithUnknownRows +
                "; identitiesWithAnimatedMaterialRows=" + identitiesWithAnimatedRows +
                "; identitiesWithSpectralMaterialRows=" + identitiesWithSpectralRows +
                "; identitiesWithCutoutTransparentRows=" + identitiesWithCutoutTransparentRows +
                "; identitiesWithNormalMappedRows=" + identitiesWithNormalMappedRows +
                "; identitiesWithSpecialMaterialRows=" + identitiesWithSpecialRows +
                "; identitiesWithWindowEmissionSpecialRows=" + identitiesWithWindowEmissionSpecialRows +
                "; windowEmissionSpecialRows=" + windowEmissionSpecialRows +
                "; identitiesWithInvalidVisualUnitRows=" + identitiesWithInvalidUnitRows +
                "; otherOrUnknown=" + otherOrUnknown +
                "; exactSourceResolverAvailable=" + exactSourceResolverAvailable +
                "; catalogArchiveIndexMatchedEntries=" + catalogArchiveIndexMatchedEntries +
                "; catalogExactSourceEntries=" + exactCatalogEntries +
                "; catalogDayIdentities=" + identitiesWithDayEntry +
                "; catalogNightIdentities=" + identitiesWithNightEntry +
                "; cityFallbackPlacements=" + cityFallbackPlacements +
                "; cityPartialSourceClassPlacements=" + cityPartialClassPlacements +
                "; cityPartialNoOtherSourceFlagsPlacements=" + cityPartialSafeClassPlacements +
                "; cityPartialWithOtherSourceVisualFlagsPlacements=" + cityPartialOtherRiskPlacements +
                "; cityCatalogNightRecordConditionPlacements=" + cityCatalogNightRecordConditionPlacements +
                "; cityExactNightCatalogPlacements=" + cityExactNightCatalogPlacements +
                "; report=" + reportPath;
            File.WriteAllText(Path.GetFullPath(Path.Combine(outputFolder, "summary.txt")), summary + "\n", new UTF8Encoding(false));
            return summary;
        }

        private static Dictionary<string, SourceIdentity> ReadArchiveInventory(string path)
        {
            string[] lines = File.ReadAllLines(path);
            if (lines.Length < 2)
                throw new InvalidDataException("The 920-RMB archive inventory is empty.");
            string[] headers = lines[0].Split('\t');
            Dictionary<string, int> columns = HeaderIndices(headers);
            RequireColumns(columns, "archiveName", "mapState", "archiveIndex", "modelObjects");

            Dictionary<string, SourceIdentity> identities = new Dictionary<string, SourceIdentity>(StringComparer.OrdinalIgnoreCase);
            for (int row = 1; row < lines.Length; row++)
            {
                if (string.IsNullOrWhiteSpace(lines[row]))
                    continue;
                string[] fields = lines[row].Split('\t');
                string name = Cell(fields, columns, "archiveName");
                if (string.IsNullOrWhiteSpace(name))
                    throw new InvalidDataException("Archive inventory row " + (row + 1) + " has no RMB name.");
                int archiveIndex = Integer(fields, columns, "archiveIndex", -1);
                int modelObjects = Integer(fields, columns, "modelObjects", -1);
                if (archiveIndex < 0 || modelObjects < 0)
                    throw new InvalidDataException("Archive inventory row " + (row + 1) + " has invalid identity counts.");

                SourceIdentity identity = new SourceIdentity
                {
                    Name = name,
                    MapState = Cell(fields, columns, "mapState"),
                    ArchiveIndex = archiveIndex,
                    ModelObjects = modelObjects,
                };
                if (identities.ContainsKey(name))
                    throw new InvalidDataException("The 920-RMB inventory contains a duplicate source name: " + name);
                identities.Add(name, identity);
            }
            if (identities.Count != 920)
                throw new InvalidDataException("The retained source identity count is " + identities.Count + "; expected 920.");
            return identities;
        }

        private static int AddVisualUnitClasses(string path, Dictionary<string, SourceIdentity> identities)
        {
            string[] lines = File.ReadAllLines(path);
            if (lines.Length < 2)
                throw new InvalidDataException("The global model visual-unit inventory is empty.");
            string[] headers = lines[0].Split('\t');
            Dictionary<string, int> columns = HeaderIndices(headers);
            RequireColumns(columns, "archiveName", "sourceTriangles", "materialWindow", "materialEmissive",
                "materialOpaqueProven", "materialUnknown", "materialAnimated", "materialSpectral",
                "materialCutoutTransparent", "materialNormalMapped", "materialSpecial", "unitInvalid");

            int rowCount = 0;
            for (int row = 1; row < lines.Length; row++)
            {
                if (string.IsNullOrWhiteSpace(lines[row]))
                    continue;
                string[] fields = lines[row].Split('\t');
                string name = Cell(fields, columns, "archiveName");
                SourceIdentity identity;
                if (!identities.TryGetValue(name, out identity))
                    throw new InvalidDataException("Visual-unit row references an RMB outside the 920 archive inventory: " + name);

                bool window = Flag(fields, columns, "materialWindow");
                bool emissive = Flag(fields, columns, "materialEmissive");
                bool special = Flag(fields, columns, "materialSpecial");
                bool otherRisk = Flag(fields, columns, "materialUnknown") ||
                    Flag(fields, columns, "materialAnimated") || Flag(fields, columns, "materialSpectral") ||
                    Flag(fields, columns, "materialCutoutTransparent") || Flag(fields, columns, "materialNormalMapped") ||
                    (special && !window && !emissive) || Flag(fields, columns, "unitInvalid");
                bool ordinaryOpaque = Flag(fields, columns, "materialOpaqueProven") && !window && !emissive && !otherRisk;
                int triangles = Integer(fields, columns, "sourceTriangles", int.MinValue);
                if (triangles < 0)
                    throw new InvalidDataException("Visual-unit row " + (row + 1) + " has a missing, invalid, or negative triangle count.");

                identity.VisualUnitInventoryRows++;
                identity.WindowRows += window ? 1 : 0;
                identity.EmissiveRows += emissive ? 1 : 0;
                identity.WindowAndEmissionRows += window && emissive ? 1 : 0;
                identity.OrdinaryOpaqueRows += ordinaryOpaque ? 1 : 0;
                identity.OtherRiskRows += otherRisk ? 1 : 0;
                identity.UnknownMaterialRows += Flag(fields, columns, "materialUnknown") ? 1 : 0;
                identity.AnimatedMaterialRows += Flag(fields, columns, "materialAnimated") ? 1 : 0;
                identity.SpectralMaterialRows += Flag(fields, columns, "materialSpectral") ? 1 : 0;
                identity.CutoutTransparentMaterialRows += Flag(fields, columns, "materialCutoutTransparent") ? 1 : 0;
                identity.NormalMappedMaterialRows += Flag(fields, columns, "materialNormalMapped") ? 1 : 0;
                identity.SpecialMaterialRows += special && !window && !emissive ? 1 : 0;
                identity.WindowEmissionSpecialRows += special && (window || emissive) ? 1 : 0;
                identity.InvalidUnitRows += Flag(fields, columns, "unitInvalid") ? 1 : 0;
                identity.TotalSourceTriangles += triangles;
                if (window || emissive)
                    identity.ExceptionalSourceTriangles += triangles;
                if (ordinaryOpaque)
                    identity.OrdinarySourceTriangles += triangles;
                rowCount++;
            }
            return rowCount;
        }

        private static int ApplyPartialCatalogCoverage(
            Dictionary<string, SourceIdentity> identities,
            PortableRuntimeV2ExteriorFarPartialLodCatalog catalog,
            bool exactSourceResolverAvailable,
            out int exactEntries)
        {
            exactEntries = 0;
            if (catalog == null || catalog.Entries == null)
                return 0;

            int archiveIndexMatchedEntries = 0;
            for (int i = 0; i < catalog.Entries.Length; i++)
            {
                PortableRuntimeV2ExteriorFarPartialLodCatalog.Entry entry = catalog.Entries[i];
                if (entry == null)
                    continue;
                SourceIdentity identity;
                if (!identities.TryGetValue(entry.BlockName, out identity))
                    throw new InvalidDataException("Partial FAR catalog source is absent from the retained 920-RMB inventory: " + entry.BlockName);
                if (entry.BlockRecordIndex != identity.ArchiveIndex)
                    throw new InvalidDataException("Partial FAR catalog archive index does not match the retained 920-RMB identity for " + entry.BlockName + ".");

                if (exactSourceResolverAvailable && !identity.SourceIdentityResolved)
                {
                    if (!RMBLayout.GetBlockData(entry.BlockName, out DFBlock block))
                        throw new InvalidDataException("RMBLayout could not resolve catalog source " + entry.BlockName);
                    if (block.Index != identity.ArchiveIndex)
                        throw new InvalidDataException("Catalog source " + entry.BlockName + " resolved to archive index " + block.Index +
                            "; retained inventory identity is " + identity.ArchiveIndex + ".");
                    identity.RecordIndex = block.Index;
                    identity.BlockPosition = block.Position;
                    identity.SourceIdentityResolved = true;
                }
                if (exactSourceResolverAvailable)
                {
                    if (entry.BlockRecordIndex != identity.RecordIndex || entry.BlockPosition != identity.BlockPosition)
                        throw new InvalidDataException("Partial FAR catalog exact BSA identity mismatch for " + entry.BlockName + ".");
                    exactEntries++;
                }

                if (entry.WindowStyle == WindowStyle.Day)
                    identity.HasPartialDayEntry = true;
                else if (entry.WindowStyle == WindowStyle.Night)
                    identity.HasPartialNightEntry = true;
                archiveIndexMatchedEntries++;
            }
            return archiveIndexMatchedEntries;
        }

        private static void ApplyCityControl(
            string path,
            Dictionary<string, SourceIdentity> identities,
            PortableRuntimeV2ExteriorFarPartialLodCatalog catalog,
            bool exactSourceResolverAvailable)
        {
            string[] lines = File.ReadAllLines(path);
            if (lines.Length < 2)
                throw new InvalidDataException("The city FAR fallback census is empty.");
            string[] headers = lines[0].Split('\t');
            Dictionary<string, int> columns = HeaderIndices(headers);
            RequireColumns(columns, "mapId", "climate", "season", "window", "blockIdentity",
                "lastFarFailure", "farProxyEligibilityState");

            for (int row = 1; row < lines.Length; row++)
            {
                if (string.IsNullOrWhiteSpace(lines[row]))
                    continue;
                string[] fields = lines[row].Split('\t');
                if (Integer(fields, columns, "mapId", -1) != 1291010263 ||
                    Cell(fields, columns, "farProxyEligibilityState") != "rejected-or-unavailable")
                    continue;

                string name = Cell(fields, columns, "blockIdentity");
                SourceIdentity identity;
                if (!identities.TryGetValue(name, out identity))
                    throw new InvalidDataException("City census source is absent from the 920-RMB inventory: " + name);
                identity.CityFallbackPlacements++;
                if (!identity.HasWindowOrEmission || identity.OrdinaryOpaqueRows == 0)
                    continue;
                identity.CityPartialClassPlacements++;
                if (identity.OtherRiskRows == 0)
                    identity.CityPartialSafeClassPlacements++;
                else
                    identity.CityPartialOtherRiskPlacements++;

                if (Cell(fields, columns, "lastFarFailure") != "UnsupportedMaterialKeywords")
                    continue;
                ClimateBases climate;
                ClimateSeason season;
                WindowStyle window;
                if (!Enum.TryParse(Cell(fields, columns, "climate"), true, out climate) ||
                    !Enum.TryParse(Cell(fields, columns, "season"), true, out season) ||
                    !Enum.TryParse(Cell(fields, columns, "window"), true, out window))
                    throw new InvalidDataException("City fallback row " + (row + 1) + " has invalid climate or window state.");

                PortableRuntimeV2ExteriorFarPartialLodCatalog.Entry recordConditionEntry = null;
                if (catalog != null && catalog.Entries != null)
                {
                    for (int i = 0; i < catalog.Entries.Length; i++)
                    {
                        PortableRuntimeV2ExteriorFarPartialLodCatalog.Entry entry = catalog.Entries[i];
                        if (entry != null &&
                            string.Equals(entry.BlockName, name, StringComparison.OrdinalIgnoreCase) &&
                            entry.BlockRecordIndex == identity.ArchiveIndex &&
                            entry.Climate == climate && entry.Season == season && entry.WindowStyle == window)
                        {
                            recordConditionEntry = entry;
                            break;
                        }
                    }
                }
                if (recordConditionEntry != null && window == WindowStyle.Night)
                    identity.CityCatalogNightRecordConditionPlacements++;

                if (!exactSourceResolverAvailable)
                    continue;
                if (!identity.SourceIdentityResolved)
                {
                    if (!RMBLayout.GetBlockData(name, out DFBlock block))
                        throw new InvalidDataException("RMBLayout could not resolve city source " + name);
                    if (block.Index != identity.ArchiveIndex)
                        throw new InvalidDataException("City source " + name + " resolved to archive index " + block.Index +
                            "; retained inventory identity is " + identity.ArchiveIndex + ".");
                    identity.RecordIndex = block.Index;
                    identity.BlockPosition = block.Position;
                    identity.SourceIdentityResolved = true;
                }

                bool exactEntry = recordConditionEntry != null && recordConditionEntry.BlockPosition == identity.BlockPosition;
                if (exactEntry && window == WindowStyle.Night)
                    identity.CityExactNightCatalogPlacements++;
            }
        }

        private static string Row(SourceIdentity identity)
        {
            return Number(identity.ArchiveIndex) + "\t" + identity.Name + "\t" + identity.MapState + "\t" +
                Number(identity.ModelObjects) + "\t" + Number(identity.VisualUnitInventoryRows) + "\t" +
                Number(identity.WindowRows) + "\t" + Number(identity.EmissiveRows) + "\t" +
                Number(identity.WindowAndEmissionRows) + "\t" + Number(identity.OrdinaryOpaqueRows) + "\t" +
                Number(identity.OtherRiskRows) + "\t" + Number(identity.UnknownMaterialRows) + "\t" +
                Number(identity.AnimatedMaterialRows) + "\t" + Number(identity.SpectralMaterialRows) + "\t" +
                Number(identity.CutoutTransparentMaterialRows) + "\t" + Number(identity.NormalMappedMaterialRows) + "\t" +
                Number(identity.SpecialMaterialRows) + "\t" + Number(identity.WindowEmissionSpecialRows) + "\t" +
                Number(identity.InvalidUnitRows) + "\t" +
                Number(identity.TotalSourceTriangles) + "\t" +
                Number(identity.ExceptionalSourceTriangles) + "\t" + Number(identity.OrdinarySourceTriangles) + "\t" +
                identity.Classification + "\t" +
                (identity.SourceIdentityResolved ? Number(identity.RecordIndex) : string.Empty) + "\t" +
                (identity.SourceIdentityResolved ? Number(identity.BlockPosition) : string.Empty) + "\t" +
                identity.SourceIdentityResolved + "\t" + identity.HasPartialDayEntry + "\t" + identity.HasPartialNightEntry + "\t" +
                Number(identity.CityFallbackPlacements) + "\t" + Number(identity.CityPartialClassPlacements) + "\t" +
                Number(identity.CityPartialSafeClassPlacements) + "\t" + Number(identity.CityPartialOtherRiskPlacements) + "\t" +
                Number(identity.CityCatalogNightRecordConditionPlacements) + "\t" +
                Number(identity.CityExactNightCatalogPlacements);
        }

        private static Dictionary<string, int> HeaderIndices(string[] headers)
        {
            Dictionary<string, int> columns = new Dictionary<string, int>(StringComparer.Ordinal);
            for (int i = 0; i < headers.Length; i++)
                columns[CellText(headers[i])] = i;
            return columns;
        }

        private static void RequireColumns(Dictionary<string, int> columns, params string[] names)
        {
            for (int i = 0; i < names.Length; i++)
                if (!columns.ContainsKey(names[i]))
                    throw new InvalidDataException("Classification input is missing column " + names[i] + ".");
        }

        private static string Cell(string[] fields, Dictionary<string, int> columns, string name)
        {
            int index;
            return columns.TryGetValue(name, out index) && index >= 0 && index < fields.Length
                ? CellText(fields[index])
                : string.Empty;
        }

        private static string CellText(string value)
        {
            return (value ?? string.Empty).Trim().Trim('"').Trim('\uFEFF');
        }

        private static bool Flag(string[] fields, Dictionary<string, int> columns, string name)
        {
            return string.Equals(Cell(fields, columns, name), "true", StringComparison.OrdinalIgnoreCase);
        }

        private static int Integer(string[] fields, Dictionary<string, int> columns, string name, int fallback)
        {
            int value;
            return int.TryParse(Cell(fields, columns, name), NumberStyles.Integer, CultureInfo.InvariantCulture, out value)
                ? value
                : fallback;
        }

        private static string Number(long value)
        {
            return value.ToString(CultureInfo.InvariantCulture);
        }
    }
}
#endif
