#if UNITY_EDITOR
using System;
using System.Globalization;
using System.IO;
using System.Text;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop.Utility;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DaggerfallWorkshop
{
    /// <summary>
    /// Converts already-measured offline FAR candidates into exact-source
    /// runtime catalog entry. The source is reconstructed through RMBLayout in
    /// a disposable PreviewScene and must match the retained mesh snapshot.
    /// </summary>
    public static partial class PortableRuntimeV2ExteriorFarLodCatalogBuilder
    {
        private const string ManifestPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261012_101523/coverage-and-measurements.json";
        private const string CandidateSourceMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261012_101523/GRVEAL27_CombinedModels_Stock.asset";
        private const string CandidateFarLodMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261012_101523/GRVEAL27_CombinedModels_OfflineLOD.asset";
        private const string RuntimeFolder = "Assets/Resources/PortableRuntimeV2/UniversalRmbFar";
        private const string RuntimeMeshPath = RuntimeFolder + "/GRVEAL27_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string RuntimeCatalogPath = RuntimeFolder + "/PortableRuntimeV2ExteriorFarLodCatalog.asset";
        private const string Custa05ManifestPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261012_111532/coverage-and-measurements.json";
        private const string Custa05SourceMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261012_111532/CUSTAA05_CombinedModels_Stock.asset";
        private const string Custa05FarLodMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261012_111532/CUSTAA05_CombinedModels_OfflineLOD.asset";
        private const string Custa05RuntimeMeshPath = RuntimeFolder + "/CUSTAA05_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Grveam11ManifestPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_000039/coverage-and-measurements.json";
        private const string Grveam11SourceMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_000039/GRVEAM11_CombinedModels_Stock.asset";
        private const string Grveam11FarLodMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_000039/GRVEAM11_CombinedModels_OfflineLOD.asset";
        private const string Grveam11RuntimeMeshPath = RuntimeFolder + "/GRVEAM11_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Grveal00ManifestPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_012104/coverage-and-measurements.json";
        private const string Grveal00SourceMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_012104/GRVEAL00_CombinedModels_Stock.asset";
        private const string Grveal00FarLodMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_012104/GRVEAL00_CombinedModels_OfflineLOD.asset";
        private const string Grveal00RuntimeMeshPath = RuntimeFolder + "/GRVEAL00_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Grveal02ManifestPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_012552/coverage-and-measurements.json";
        private const string Grveal02SourceMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_012552/GRVEAL02_CombinedModels_Stock.asset";
        private const string Grveal02FarLodMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_012552/GRVEAL02_CombinedModels_OfflineLOD.asset";
        private const string Grveal02RuntimeMeshPath = RuntimeFolder + "/GRVEAL02_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Grveal03ManifestPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_013058/coverage-and-measurements.json";
        private const string Grveal03SourceMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_013058/GRVEAL03_CombinedModels_Stock.asset";
        private const string Grveal03FarLodMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_013058/GRVEAL03_CombinedModels_OfflineLOD.asset";
        private const string Grveal03RuntimeMeshPath = RuntimeFolder + "/GRVEAL03_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Grveal04ManifestPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_025050/coverage-and-measurements.json";
        private const string Grveal04SourceMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_025050/GRVEAL04_CombinedModels_Stock.asset";
        private const string Grveal04FarLodMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_025050/GRVEAL04_CombinedModels_OfflineLOD.asset";
        private const string Grveal04RuntimeMeshPath = RuntimeFolder + "/GRVEAL04_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Ruinaa26ManifestPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_133806/coverage-and-measurements.json";
        private const string Ruinaa26SourceMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_133806/RUINAA26_CombinedModels_Stock.asset";
        private const string Ruinaa26FarLodMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_133806/RUINAA26_CombinedModels_OfflineLOD.asset";
        private const string Ruinaa26RuntimeMeshPath = RuntimeFolder + "/RUINAA26_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Ruinaa24ManifestPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_134638/coverage-and-measurements.json";
        private const string Ruinaa24SourceMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_134638/RUINAA24_CombinedModels_Stock.asset";
        private const string Ruinaa24FarLodMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_134638/RUINAA24_CombinedModels_OfflineLOD.asset";
        private const string Ruinaa24RuntimeMeshPath = RuntimeFolder + "/RUINAA24_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Grveas04ManifestPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_135943/coverage-and-measurements.json";
        private const string Grveas04SourceMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_135943/GRVEAS04_CombinedModels_Stock.asset";
        private const string Grveas04FarLodMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_135943/GRVEAS04_CombinedModels_OfflineLOD.asset";
        private const string Grveas04RuntimeMeshPath = RuntimeFolder + "/GRVEAS04_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Castaa19ManifestPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_143031/coverage-and-measurements.json";
        private const string Castaa19SourceMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_143031/CASTAA19_CombinedModels_Stock.asset";
        private const string Castaa19FarLodMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_143031/CASTAA19_CombinedModels_OfflineLOD.asset";
        private const string Castaa19RuntimeMeshPath = RuntimeFolder + "/CASTAA19_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Ruinaa00ManifestPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_144048/coverage-and-measurements.json";
        private const string Ruinaa00SourceMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_144048/RUINAA00_CombinedModels_Stock.asset";
        private const string Ruinaa00FarLodMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_144048/RUINAA00_CombinedModels_OfflineLOD.asset";
        private const string Ruinaa00RuntimeMeshPath = RuntimeFolder + "/RUINAA00_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Ruinaa25ManifestPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_144501/coverage-and-measurements.json";
        private const string Ruinaa25SourceMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_144501/RUINAA25_CombinedModels_Stock.asset";
        private const string Ruinaa25FarLodMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_144501/RUINAA25_CombinedModels_OfflineLOD.asset";
        private const string Ruinaa25RuntimeMeshPath = RuntimeFolder + "/RUINAA25_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Castaa15ManifestPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_150418/coverage-and-measurements.json";
        private const string Castaa15SourceMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_150418/CASTAA15_CombinedModels_Stock.asset";
        private const string Castaa15FarLodMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_150418/CASTAA15_CombinedModels_OfflineLOD.asset";
        private const string Castaa15RuntimeMeshPath = RuntimeFolder + "/CASTAA15_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Grveas25ManifestPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_151135/coverage-and-measurements.json";
        private const string Grveas25SourceMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_151135/GRVEAS25_CombinedModels_Stock.asset";
        private const string Grveas25FarLodMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_151135/GRVEAS25_CombinedModels_OfflineLOD.asset";
        private const string Grveas25RuntimeMeshPath = RuntimeFolder + "/GRVEAS25_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Grveas20ManifestPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_151557/coverage-and-measurements.json";
        private const string Grveas20SourceMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_151557/GRVEAS20_CombinedModels_Stock.asset";
        private const string Grveas20FarLodMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_151557/GRVEAS20_CombinedModels_OfflineLOD.asset";
        private const string Grveas20RuntimeMeshPath = RuntimeFolder + "/GRVEAS20_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Grveas22ManifestPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_151952/coverage-and-measurements.json";
        private const string Grveas22SourceMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_151952/GRVEAS22_CombinedModels_Stock.asset";
        private const string Grveas22FarLodMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_151952/GRVEAS22_CombinedModels_OfflineLOD.asset";
        private const string Grveas22RuntimeMeshPath = RuntimeFolder + "/GRVEAS22_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Castaa32ManifestPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_152337/coverage-and-measurements.json";
        private const string Castaa32SourceMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_152337/CASTAA32_CombinedModels_Stock.asset";
        private const string Castaa32FarLodMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_152337/CASTAA32_CombinedModels_OfflineLOD.asset";
        private const string Castaa32RuntimeMeshPath = RuntimeFolder + "/CASTAA32_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Grveas21ManifestPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_152841/coverage-and-measurements.json";
        private const string Grveas21SourceMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_152841/GRVEAS21_CombinedModels_Stock.asset";
        private const string Grveas21FarLodMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_152841/GRVEAS21_CombinedModels_OfflineLOD.asset";
        private const string Grveas21RuntimeMeshPath = RuntimeFolder + "/GRVEAS21_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Grveas31ManifestPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_153232/coverage-and-measurements.json";
        private const string Grveas31SourceMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_153232/GRVEAS31_CombinedModels_Stock.asset";
        private const string Grveas31FarLodMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_153232/GRVEAS31_CombinedModels_OfflineLOD.asset";
        private const string Grveas31RuntimeMeshPath = RuntimeFolder + "/GRVEAS31_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Grveas37ManifestPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_153633/coverage-and-measurements.json";
        private const string Grveas37SourceMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_153633/GRVEAS37_CombinedModels_Stock.asset";
        private const string Grveas37FarLodMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_153633/GRVEAS37_CombinedModels_OfflineLOD.asset";
        private const string Grveas37RuntimeMeshPath = RuntimeFolder + "/GRVEAS37_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Grveas07ManifestPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_154021/coverage-and-measurements.json";
        private const string Grveas07SourceMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_154021/GRVEAS07_CombinedModels_Stock.asset";
        private const string Grveas07FarLodMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_154021/GRVEAS07_CombinedModels_OfflineLOD.asset";
        private const string Grveas07RuntimeMeshPath = RuntimeFolder + "/GRVEAS07_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Grveas32ManifestPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_154420/coverage-and-measurements.json";
        private const string Grveas32SourceMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_154420/GRVEAS32_CombinedModels_Stock.asset";
        private const string Grveas32FarLodMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_154420/GRVEAS32_CombinedModels_OfflineLOD.asset";
        private const string Grveas32RuntimeMeshPath = RuntimeFolder + "/GRVEAS32_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Grveas23ManifestPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_154818/coverage-and-measurements.json";
        private const string Grveas23SourceMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_154818/GRVEAS23_CombinedModels_Stock.asset";
        private const string Grveas23FarLodMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_154818/GRVEAS23_CombinedModels_OfflineLOD.asset";
        private const string Grveas23RuntimeMeshPath = RuntimeFolder + "/GRVEAS23_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Grveas26ManifestPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_155220/coverage-and-measurements.json";
        private const string Grveas26SourceMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_155220/GRVEAS26_CombinedModels_Stock.asset";
        private const string Grveas26FarLodMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_155220/GRVEAS26_CombinedModels_OfflineLOD.asset";
        private const string Grveas26RuntimeMeshPath = RuntimeFolder + "/GRVEAS26_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Grveas12ManifestPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_163456/coverage-and-measurements.json";
        private const string Grveas12SourceMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_163456/GRVEAS12_CombinedModels_Stock.asset";
        private const string Grveas12FarLodMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_163456/GRVEAS12_CombinedModels_OfflineLOD.asset";
        private const string Grveas12RuntimeMeshPath = RuntimeFolder + "/GRVEAS12_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Grveas42ManifestPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_164335/coverage-and-measurements.json";
        private const string Grveas42SourceMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_164335/GRVEAS42_CombinedModels_Stock.asset";
        private const string Grveas42FarLodMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_164335/GRVEAS42_CombinedModels_OfflineLOD.asset";
        private const string Grveas42RuntimeMeshPath = RuntimeFolder + "/GRVEAS42_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Grveas24ManifestPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_165029/coverage-and-measurements.json";
        private const string Grveas24SourceMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_165029/GRVEAS24_CombinedModels_Stock.asset";
        private const string Grveas24FarLodMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_165029/GRVEAS24_CombinedModels_OfflineLOD.asset";
        private const string Grveas24RuntimeMeshPath = RuntimeFolder + "/GRVEAS24_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Grveas17ManifestPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_165616/coverage-and-measurements.json";
        private const string Grveas17SourceMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_165616/GRVEAS17_CombinedModels_Stock.asset";
        private const string Grveas17FarLodMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_165616/GRVEAS17_CombinedModels_OfflineLOD.asset";
        private const string Grveas17RuntimeMeshPath = RuntimeFolder + "/GRVEAS17_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Grveas16ManifestPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_170242/coverage-and-measurements.json";
        private const string Grveas16SourceMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_170242/GRVEAS16_CombinedModels_Stock.asset";
        private const string Grveas16FarLodMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_170242/GRVEAS16_CombinedModels_OfflineLOD.asset";
        private const string Grveas16RuntimeMeshPath = RuntimeFolder + "/GRVEAS16_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Castaa24ManifestPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_170948/coverage-and-measurements.json";
        private const string Castaa24SourceMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_170948/CASTAA24_CombinedModels_Stock.asset";
        private const string Castaa24FarLodMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_170948/CASTAA24_CombinedModels_OfflineLOD.asset";
        private const string Castaa24RuntimeMeshPath = RuntimeFolder + "/CASTAA24_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Grveas08ManifestPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_171549/coverage-and-measurements.json";
        private const string Grveas08SourceMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_171549/GRVEAS08_CombinedModels_Stock.asset";
        private const string Grveas08FarLodMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_171549/GRVEAS08_CombinedModels_OfflineLOD.asset";
        private const string Grveas08RuntimeMeshPath = RuntimeFolder + "/GRVEAS08_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Grveas39ManifestPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_172559/coverage-and-measurements.json";
        private const string Grveas39SourceMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_172559/GRVEAS39_CombinedModels_Stock.asset";
        private const string Grveas39FarLodMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_172559/GRVEAS39_CombinedModels_OfflineLOD.asset";
        private const string Grveas39RuntimeMeshPath = RuntimeFolder + "/GRVEAS39_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Grveas28ManifestPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_173245/coverage-and-measurements.json";
        private const string Grveas28SourceMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_173245/GRVEAS28_CombinedModels_Stock.asset";
        private const string Grveas28FarLodMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_173245/GRVEAS28_CombinedModels_OfflineLOD.asset";
        private const string Grveas28RuntimeMeshPath = RuntimeFolder + "/GRVEAS28_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Grveas13ManifestPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_174000/coverage-and-measurements.json";
        private const string Grveas13SourceMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_174000/GRVEAS13_CombinedModels_Stock.asset";
        private const string Grveas13FarLodMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_174000/GRVEAS13_CombinedModels_OfflineLOD.asset";
        private const string Grveas13RuntimeMeshPath = RuntimeFolder + "/GRVEAS13_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Grveas03ManifestPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_174455/coverage-and-measurements.json";
        private const string Grveas03SourceMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_174455/GRVEAS03_CombinedModels_Stock.asset";
        private const string Grveas03FarLodMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_174455/GRVEAS03_CombinedModels_OfflineLOD.asset";
        private const string Grveas03RuntimeMeshPath = RuntimeFolder + "/GRVEAS03_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Grveas30ManifestPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_175434/coverage-and-measurements.json";
        private const string Grveas30SourceMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_175434/GRVEAS30_CombinedModels_Stock.asset";
        private const string Grveas30FarLodMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_175434/GRVEAS30_CombinedModels_OfflineLOD.asset";
        private const string Grveas30RuntimeMeshPath = RuntimeFolder + "/GRVEAS30_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Castaa13ManifestPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_180915/coverage-and-measurements.json";
        private const string Castaa13SourceMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_180915/CASTAA13_CombinedModels_Stock.asset";
        private const string Castaa13FarLodMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_180915/CASTAA13_CombinedModels_OfflineLOD.asset";
        private const string Castaa13RuntimeMeshPath = RuntimeFolder + "/CASTAA13_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Grveas18ManifestPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_181248/coverage-and-measurements.json";
        private const string Grveas18SourceMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_181248/GRVEAS18_CombinedModels_Stock.asset";
        private const string Grveas18FarLodMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_181248/GRVEAS18_CombinedModels_OfflineLOD.asset";
        private const string Grveas18RuntimeMeshPath = RuntimeFolder + "/GRVEAS18_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Grveas11ManifestPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_182118/coverage-and-measurements.json";
        private const string Grveas11SourceMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_182118/GRVEAS11_CombinedModels_Stock.asset";
        private const string Grveas11FarLodMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_182118/GRVEAS11_CombinedModels_OfflineLOD.asset";
        private const string Grveas11RuntimeMeshPath = RuntimeFolder + "/GRVEAS11_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Grveas10ManifestPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_182703/coverage-and-measurements.json";
        private const string Grveas10SourceMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_182703/GRVEAS10_CombinedModels_Stock.asset";
        private const string Grveas10AggressiveLodMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_182703/GRVEAS10_CombinedModels_OfflineLODAggressive.asset";
        private const string Grveas10RuntimeMeshPath = RuntimeFolder + "/GRVEAS10_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Grveas06ManifestPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_183535/coverage-and-measurements.json";
        private const string Grveas06SourceMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_183535/GRVEAS06_CombinedModels_Stock.asset";
        private const string Grveas06FarLodMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_183535/GRVEAS06_CombinedModels_OfflineLOD.asset";
        private const string Grveas06RuntimeMeshPath = RuntimeFolder + "/GRVEAS06_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Grveas15ManifestPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_184713/coverage-and-measurements.json";
        private const string Grveas15SourceMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_184713/GRVEAS15_CombinedModels_Stock.asset";
        private const string Grveas15FarLodMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_184713/GRVEAS15_CombinedModels_OfflineLOD.asset";
        private const string Grveas15RuntimeMeshPath = RuntimeFolder + "/GRVEAS15_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Grveas14ManifestPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_185419/coverage-and-measurements.json";
        private const string Grveas14SourceMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_185419/GRVEAS14_CombinedModels_Stock.asset";
        private const string Grveas14FarLodMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_185419/GRVEAS14_CombinedModels_OfflineLOD.asset";
        private const string Grveas14RuntimeMeshPath = RuntimeFolder + "/GRVEAS14_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Grveas35ManifestPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_190111/coverage-and-measurements.json";
        private const string Grveas35SourceMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_190111/GRVEAS35_CombinedModels_Stock.asset";
        private const string Grveas35FarLodMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_190111/GRVEAS35_CombinedModels_OfflineLOD.asset";
        private const string Grveas35RuntimeMeshPath = RuntimeFolder + "/GRVEAS35_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Grveas29ManifestPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_191100/coverage-and-measurements.json";
        private const string Grveas29SourceMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_191100/GRVEAS29_CombinedModels_Stock.asset";
        private const string Grveas29FarLodMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_191100/GRVEAS29_CombinedModels_OfflineLOD.asset";
        private const string Grveas29RuntimeMeshPath = RuntimeFolder + "/GRVEAS29_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Grveam06ManifestPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_192502/coverage-and-measurements.json";
        private const string Grveam06SourceMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_192502/GRVEAM06_CombinedModels_Stock.asset";
        private const string Grveam06FarLodMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_192502/GRVEAM06_CombinedModels_OfflineLOD.asset";
        private const string Grveam06RuntimeMeshPath = RuntimeFolder + "/GRVEAM06_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Grveas38ManifestPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_193048/coverage-and-measurements.json";
        private const string Grveas38SourceMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_193048/GRVEAS38_CombinedModels_Stock.asset";
        private const string Grveas38FarLodMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_193048/GRVEAS38_CombinedModels_OfflineLOD.asset";
        private const string Grveas38RuntimeMeshPath = RuntimeFolder + "/GRVEAS38_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Grveas02ManifestPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_193553/coverage-and-measurements.json";
        private const string Grveas02SourceMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_193553/GRVEAS02_CombinedModels_Stock.asset";
        private const string Grveas02FarLodMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_193553/GRVEAS02_CombinedModels_OfflineLOD.asset";
        private const string Grveas02RuntimeMeshPath = RuntimeFolder + "/GRVEAS02_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Grveas01ManifestPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_194131/coverage-and-measurements.json";
        private const string Grveas01SourceMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_194131/GRVEAS01_CombinedModels_Stock.asset";
        private const string Grveas01FarLodMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_194131/GRVEAS01_CombinedModels_OfflineLOD.asset";
        private const string Grveas01RuntimeMeshPath = RuntimeFolder + "/GRVEAS01_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Grveas00ManifestPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_194737/coverage-and-measurements.json";
        private const string Grveas00SourceMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_194737/GRVEAS00_CombinedModels_Stock.asset";
        private const string Grveas00FarLodMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_194737/GRVEAS00_CombinedModels_OfflineLOD.asset";
        private const string Grveas00RuntimeMeshPath = RuntimeFolder + "/GRVEAS00_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Grveal15ManifestPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_195554/coverage-and-measurements.json";
        private const string Grveal15SourceMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_195554/GRVEAL15_CombinedModels_Stock.asset";
        private const string Grveal15FarLodMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_195554/GRVEAL15_CombinedModels_OfflineLOD.asset";
        private const string Grveal15RuntimeMeshPath = RuntimeFolder + "/GRVEAL15_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Grveal18ManifestPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_201607/coverage-and-measurements.json";
        private const string Grveal18SourceMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_201607/GRVEAL18_CombinedModels_Stock.asset";
        private const string Grveal18FarLodMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_201607/GRVEAL18_CombinedModels_OfflineLOD.asset";
        private const string Grveal18RuntimeMeshPath = RuntimeFolder + "/GRVEAL18_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Grveas36ManifestPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_202234/coverage-and-measurements.json";
        private const string Grveas36SourceMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_202234/GRVEAS36_CombinedModels_Stock.asset";
        private const string Grveas36FarLodMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_202234/GRVEAS36_CombinedModels_OfflineLOD.asset";
        private const string Grveas36RuntimeMeshPath = RuntimeFolder + "/GRVEAS36_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Grveas33ManifestPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_203535/coverage-and-measurements.json";
        private const string Grveas33SourceMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_203535/GRVEAS33_CombinedModels_Stock.asset";
        private const string Grveas33FarLodMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_203535/GRVEAS33_CombinedModels_OfflineLOD.asset";
        private const string Grveas33RuntimeMeshPath = RuntimeFolder + "/GRVEAS33_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Grveas34ManifestPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_204116/coverage-and-measurements.json";
        private const string Grveas34SourceMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_204116/GRVEAS34_CombinedModels_Stock.asset";
        private const string Grveas34FarLodMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_204116/GRVEAS34_CombinedModels_OfflineLOD.asset";
        private const string Grveas34RuntimeMeshPath = RuntimeFolder + "/GRVEAS34_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Grveal14ManifestPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_204919/coverage-and-measurements.json";
        private const string Grveal14SourceMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_204919/GRVEAL14_CombinedModels_Stock.asset";
        private const string Grveal14FarLodMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_204919/GRVEAL14_CombinedModels_OfflineLOD.asset";
        private const string Grveal14RuntimeMeshPath = RuntimeFolder + "/GRVEAL14_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Grveal36ManifestPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_205912/coverage-and-measurements.json";
        private const string Grveal36SourceMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_205912/GRVEAL36_CombinedModels_Stock.asset";
        private const string Grveal36FarLodMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_205912/GRVEAL36_CombinedModels_OfflineLOD.asset";
        private const string Grveal36RuntimeMeshPath = RuntimeFolder + "/GRVEAL36_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Grveal25ManifestPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_214428/coverage-and-measurements.json";
        private const string Grveal25SourceMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_214428/GRVEAL25_CombinedModels_Stock.asset";
        private const string Grveal25FarLodMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_214428/GRVEAL25_CombinedModels_OfflineLOD.asset";
        private const string Grveal25RuntimeMeshPath = RuntimeFolder + "/GRVEAL25_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Grveas27ManifestPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_215657/coverage-and-measurements.json";
        private const string Grveas27SourceMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_215657/GRVEAS27_CombinedModels_Stock.asset";
        private const string Grveas27FarLodMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_215657/GRVEAS27_CombinedModels_OfflineLOD.asset";
        private const string Grveas27RuntimeMeshPath = RuntimeFolder + "/GRVEAS27_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Grveam19ManifestPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_215759/coverage-and-measurements.json";
        private const string Grveam19SourceMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_215759/GRVEAM19_CombinedModels_Stock.asset";
        private const string Grveam19FarLodMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_215759/GRVEAM19_CombinedModels_OfflineLOD.asset";
        private const string Grveam19RuntimeMeshPath = RuntimeFolder + "/GRVEAM19_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Grveal24ManifestPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_215809/coverage-and-measurements.json";
        private const string Grveal24SourceMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_215809/GRVEAL24_CombinedModels_Stock.asset";
        private const string Grveal24FarLodMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_215809/GRVEAL24_CombinedModels_OfflineLOD.asset";
        private const string Grveal24RuntimeMeshPath = RuntimeFolder + "/GRVEAL24_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Grveam17ManifestPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_215821/coverage-and-measurements.json";
        private const string Grveam17SourceMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_215821/GRVEAM17_CombinedModels_Stock.asset";
        private const string Grveam17FarLodMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_215821/GRVEAM17_CombinedModels_OfflineLOD.asset";
        private const string Grveam17RuntimeMeshPath = RuntimeFolder + "/GRVEAM17_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Grveas40ManifestPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_215835/coverage-and-measurements.json";
        private const string Grveas40SourceMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_215835/GRVEAS40_CombinedModels_Stock.asset";
        private const string Grveas40FarLodMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_215835/GRVEAS40_CombinedModels_OfflineLOD.asset";
        private const string Grveas40RuntimeMeshPath = RuntimeFolder + "/GRVEAS40_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Grveam04ManifestPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261019_020254/coverage-and-measurements.json";
        private const string Grveam04SourceMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261019_020254/GRVEAM04_CombinedModels_Stock.asset";
        private const string Grveam04FarLodMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261019_020254/GRVEAM04_CombinedModels_OfflineLOD.asset";
        private const string Grveam04RuntimeMeshPath = RuntimeFolder + "/GRVEAM04_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Grveam31ManifestPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261019_021846/coverage-and-measurements.json";
        private const string Grveam31SourceMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261019_021846/GRVEAM31_CombinedModels_Stock.asset";
        private const string Grveam31FarLodMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261019_021846/GRVEAM31_CombinedModels_OfflineLOD.asset";
        private const string Grveam31RuntimeMeshPath = RuntimeFolder + "/GRVEAM31_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Grveam34ManifestPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261019_023315/coverage-and-measurements.json";
        private const string Grveam34SourceMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261019_023315/GRVEAM34_CombinedModels_Stock.asset";
        private const string Grveam34FarLodMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261019_023315/GRVEAM34_CombinedModels_OfflineLOD.asset";
        private const string Grveam34RuntimeMeshPath = RuntimeFolder + "/GRVEAM34_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Grveam22ManifestPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261019_024117/coverage-and-measurements.json";
        private const string Grveam22SourceMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261019_024117/GRVEAM22_CombinedModels_Stock.asset";
        private const string Grveam22FarLodMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261019_024117/GRVEAM22_CombinedModels_OfflineLOD.asset";
        private const string Grveam22RuntimeMeshPath = RuntimeFolder + "/GRVEAM22_Temperate_Summer_Day_OfflineFarLod.asset";

        [Serializable]
        private sealed class CandidateManifest
        {
            public string sourceBlock;
            public int sourceBsaRecordIndex;
            public long sourceBsaPosition;
            public int mapId;
            public int layoutX;
            public int layoutZ;
            public string sourceClimate;
            public string sourceSeason;
            public string sourceWindowStyle;
            public string sourceMeshAsset;
            public string lodMeshAsset;
            public int originalVertices;
            public int originalTriangles;
            public int originalSubmeshes;
            public int originalMaterialSlots;
            public int standaloneMeshObjectCount;
            public int standaloneMeshTriangleCount;
            public string farCoverage;
            public int lodVertices;
            public int lodTriangles;
            public int lodSubmeshes;
            public int lodMaterialSlots;
            public float lodTargetTriangleRatio;
            public bool lodBoundsMatch;
            public double[] lodSilhouetteIou;
            public bool aggressiveLodAvailable;
            public bool aggressiveLodSilhouetteGatePassed;
            public string aggressiveLodMeshAsset;
            public int aggressiveLodVertices;
            public int aggressiveLodTriangles;
            public int aggressiveLodSubmeshes;
            public int aggressiveLodMaterialSlots;
            public bool aggressiveLodBoundsMatch;
            public double[] aggressiveLodSilhouetteIou;
        }

        private sealed class FarCandidateSpecification
        {
            public string BlockName;
            public int RecordIndex;
            public long Position;
            public int MapId;
            public int LayoutX;
            public int LayoutZ;
            public string Climate;
            public string Season;
            public string WindowStyle;
            public string ManifestPath;
            public string SourceMeshPath;
            public string LodMeshPath;
            public string RuntimeMeshPath;
            public int ExistingEntryCount;
            public int SourceVertices;
            public int SourceTriangles;
            public int SourceSubmeshes;
            public int SourceMaterialSlots;
            public int LodVertices;
            public int LodTriangles;
            public int LodSubmeshes;
            public bool UseAggressiveLod;
            public double MinimumSilhouetteIou;
            public float MaximumTriangleRatio;
            public bool RequiresOneStaticRenderer;
            public bool PreserveStandaloneStockMeshes;
            public int ExpectedStandaloneMeshObjectCount;
            public int ExpectedStandaloneMeshTriangleCount;
        }

        private static readonly FarCandidateSpecification Grveal00Specification =
            new FarCandidateSpecification
            {
                BlockName = "GRVEAL00.RMB",
                RecordIndex = 21,
                Position = 405689L,
                MapId = 1291010263,
                LayoutX = 5,
                LayoutZ = 6,
                Climate = "Temperate",
                Season = "Summer",
                WindowStyle = "Day",
                ManifestPath = Grveal00ManifestPath,
                SourceMeshPath = Grveal00SourceMeshPath,
                LodMeshPath = Grveal00FarLodMeshPath,
                RuntimeMeshPath = Grveal00RuntimeMeshPath,
                ExistingEntryCount = 3,
                SourceVertices = 7128,
                SourceTriangles = 2376,
                SourceSubmeshes = 16,
                SourceMaterialSlots = 16,
                LodVertices = 4422,
                LodTriangles = 1474,
                LodSubmeshes = 1,
                MinimumSilhouetteIou = 0.98,
                MaximumTriangleRatio = 0.65f,
                RequiresOneStaticRenderer = true,
            };

        private static readonly FarCandidateSpecification Grveal02Specification =
            new FarCandidateSpecification
            {
                BlockName = "GRVEAL02.RMB",
                RecordIndex = 23,
                Position = 432726L,
                MapId = 1291010263,
                LayoutX = 5,
                LayoutZ = 6,
                Climate = "Temperate",
                Season = "Summer",
                WindowStyle = "Day",
                ManifestPath = Grveal02ManifestPath,
                SourceMeshPath = Grveal02SourceMeshPath,
                LodMeshPath = Grveal02FarLodMeshPath,
                RuntimeMeshPath = Grveal02RuntimeMeshPath,
                ExistingEntryCount = 4,
                SourceVertices = 6807,
                SourceTriangles = 2269,
                SourceSubmeshes = 14,
                SourceMaterialSlots = 14,
                LodVertices = 4221,
                LodTriangles = 1407,
                LodSubmeshes = 1,
                MinimumSilhouetteIou = 0.98,
                MaximumTriangleRatio = 0.65f,
                RequiresOneStaticRenderer = true,
            };

        private static readonly FarCandidateSpecification Grveal03Specification =
            new FarCandidateSpecification
            {
                BlockName = "GRVEAL03.RMB",
                RecordIndex = 24,
                Position = 444724L,
                MapId = 1291010263,
                LayoutX = 5,
                LayoutZ = 6,
                Climate = "Temperate",
                Season = "Summer",
                WindowStyle = "Day",
                ManifestPath = Grveal03ManifestPath,
                SourceMeshPath = Grveal03SourceMeshPath,
                LodMeshPath = Grveal03FarLodMeshPath,
                RuntimeMeshPath = Grveal03RuntimeMeshPath,
                ExistingEntryCount = 5,
                SourceVertices = 5268,
                SourceTriangles = 1756,
                SourceSubmeshes = 14,
                SourceMaterialSlots = 14,
                LodVertices = 3267,
                LodTriangles = 1089,
                LodSubmeshes = 1,
                MinimumSilhouetteIou = 0.98,
                MaximumTriangleRatio = 0.65f,
                RequiresOneStaticRenderer = true,
            };

        private static readonly FarCandidateSpecification Grveal04Specification =
            new FarCandidateSpecification
            {
                BlockName = "GRVEAL04.RMB",
                RecordIndex = 27,
                Position = 478789L,
                MapId = 1291010263,
                LayoutX = 5,
                LayoutZ = 6,
                Climate = "Temperate",
                Season = "Summer",
                WindowStyle = "Day",
                ManifestPath = Grveal04ManifestPath,
                SourceMeshPath = Grveal04SourceMeshPath,
                LodMeshPath = Grveal04FarLodMeshPath,
                RuntimeMeshPath = Grveal04RuntimeMeshPath,
                ExistingEntryCount = 6,
                SourceVertices = 5400,
                SourceTriangles = 1800,
                SourceSubmeshes = 12,
                SourceMaterialSlots = 12,
                LodVertices = 3345,
                LodTriangles = 1115,
                LodSubmeshes = 1,
                MinimumSilhouetteIou = 0.98,
                MaximumTriangleRatio = 0.65f,
                RequiresOneStaticRenderer = true,
            };

        private static readonly FarCandidateSpecification Ruinaa26Specification =
            new FarCandidateSpecification
            {
                BlockName = "RUINAA26.RMB",
                RecordIndex = 875,
                Position = 24376546L,
                MapId = 1291010263,
                LayoutX = 5,
                LayoutZ = 6,
                Climate = "Temperate",
                Season = "Summer",
                WindowStyle = "Day",
                ManifestPath = Ruinaa26ManifestPath,
                SourceMeshPath = Ruinaa26SourceMeshPath,
                LodMeshPath = Ruinaa26FarLodMeshPath,
                RuntimeMeshPath = Ruinaa26RuntimeMeshPath,
                ExistingEntryCount = 7,
                SourceVertices = 1656,
                SourceTriangles = 552,
                SourceSubmeshes = 7,
                SourceMaterialSlots = 7,
                LodVertices = 1029,
                LodTriangles = 343,
                LodSubmeshes = 1,
                MinimumSilhouetteIou = 0.98,
                MaximumTriangleRatio = 0.65f,
                RequiresOneStaticRenderer = true,
            };

        private static readonly FarCandidateSpecification Ruinaa24Specification =
            new FarCandidateSpecification
            {
                BlockName = "RUINAA24.RMB",
                RecordIndex = 896,
                Position = 24860039L,
                MapId = 1291010263,
                LayoutX = 5,
                LayoutZ = 6,
                Climate = "Temperate",
                Season = "Summer",
                WindowStyle = "Day",
                ManifestPath = Ruinaa24ManifestPath,
                SourceMeshPath = Ruinaa24SourceMeshPath,
                LodMeshPath = Ruinaa24FarLodMeshPath,
                RuntimeMeshPath = Ruinaa24RuntimeMeshPath,
                ExistingEntryCount = 8,
                SourceVertices = 2955,
                SourceTriangles = 985,
                SourceSubmeshes = 7,
                SourceMaterialSlots = 7,
                LodVertices = 1833,
                LodTriangles = 611,
                LodSubmeshes = 1,
                MinimumSilhouetteIou = 0.98,
                MaximumTriangleRatio = 0.65f,
                RequiresOneStaticRenderer = true,
            };

        private static readonly FarCandidateSpecification Grveas04Specification =
            new FarCandidateSpecification
            {
                BlockName = "GRVEAS04.RMB",
                RecordIndex = 756,
                Position = 20135612L,
                MapId = 1291010263,
                LayoutX = 5,
                LayoutZ = 6,
                Climate = "Temperate",
                Season = "Summer",
                WindowStyle = "Day",
                ManifestPath = Grveas04ManifestPath,
                SourceMeshPath = Grveas04SourceMeshPath,
                LodMeshPath = Grveas04FarLodMeshPath,
                RuntimeMeshPath = Grveas04RuntimeMeshPath,
                ExistingEntryCount = 9,
                SourceVertices = 5061,
                SourceTriangles = 1687,
                SourceSubmeshes = 15,
                SourceMaterialSlots = 15,
                LodVertices = 3135,
                LodTriangles = 1045,
                LodSubmeshes = 1,
                MinimumSilhouetteIou = 0.98,
                MaximumTriangleRatio = 0.65f,
                RequiresOneStaticRenderer = true,
            };

        private static readonly FarCandidateSpecification Castaa19Specification =
            new FarCandidateSpecification
            {
                BlockName = "CASTAA19.RMB",
                RecordIndex = 322,
                Position = 7143898L,
                MapId = 1291010263,
                LayoutX = 5,
                LayoutZ = 6,
                Climate = "Temperate",
                Season = "Summer",
                WindowStyle = "Day",
                ManifestPath = Castaa19ManifestPath,
                SourceMeshPath = Castaa19SourceMeshPath,
                LodMeshPath = Castaa19FarLodMeshPath,
                RuntimeMeshPath = Castaa19RuntimeMeshPath,
                ExistingEntryCount = 10,
                SourceVertices = 1749,
                SourceTriangles = 583,
                SourceSubmeshes = 7,
                SourceMaterialSlots = 7,
                LodVertices = 1398,
                LodTriangles = 466,
                LodSubmeshes = 1,
                MinimumSilhouetteIou = 0.98,
                MaximumTriangleRatio = 0.80f,
                RequiresOneStaticRenderer = true,
            };

        private static readonly FarCandidateSpecification Ruinaa00Specification =
            new FarCandidateSpecification
            {
                BlockName = "RUINAA00.RMB",
                RecordIndex = 544,
                Position = 14413064L,
                MapId = 1291010263,
                LayoutX = 5,
                LayoutZ = 6,
                Climate = "Temperate",
                Season = "Summer",
                WindowStyle = "Day",
                ManifestPath = Ruinaa00ManifestPath,
                SourceMeshPath = Ruinaa00SourceMeshPath,
                LodMeshPath = Ruinaa00FarLodMeshPath,
                RuntimeMeshPath = Ruinaa00RuntimeMeshPath,
                ExistingEntryCount = 11,
                SourceVertices = 2151,
                SourceTriangles = 717,
                SourceSubmeshes = 10,
                SourceMaterialSlots = 10,
                LodVertices = 1719,
                LodTriangles = 573,
                LodSubmeshes = 1,
                MinimumSilhouetteIou = 0.98,
                MaximumTriangleRatio = 0.80f,
                RequiresOneStaticRenderer = true,
            };

        private static readonly FarCandidateSpecification Ruinaa25Specification =
            new FarCandidateSpecification
            {
                BlockName = "RUINAA25.RMB",
                RecordIndex = 898,
                Position = 24939636L,
                MapId = 1291010263,
                LayoutX = 5,
                LayoutZ = 6,
                Climate = "Temperate",
                Season = "Summer",
                WindowStyle = "Day",
                ManifestPath = Ruinaa25ManifestPath,
                SourceMeshPath = Ruinaa25SourceMeshPath,
                LodMeshPath = Ruinaa25FarLodMeshPath,
                RuntimeMeshPath = Ruinaa25RuntimeMeshPath,
                ExistingEntryCount = 12,
                SourceVertices = 2214,
                SourceTriangles = 738,
                SourceSubmeshes = 6,
                SourceMaterialSlots = 6,
                LodVertices = 1551,
                LodTriangles = 517,
                LodSubmeshes = 1,
                MinimumSilhouetteIou = 0.98,
                MaximumTriangleRatio = 0.70f,
                RequiresOneStaticRenderer = true,
            };

        private static readonly FarCandidateSpecification Castaa15Specification =
            new FarCandidateSpecification
            {
                BlockName = "CASTAA15.RMB",
                RecordIndex = 318,
                Position = 7111671L,
                MapId = 1291010263,
                LayoutX = 5,
                LayoutZ = 6,
                Climate = "Temperate",
                Season = "Summer",
                WindowStyle = "Day",
                ManifestPath = Castaa15ManifestPath,
                SourceMeshPath = Castaa15SourceMeshPath,
                LodMeshPath = Castaa15FarLodMeshPath,
                RuntimeMeshPath = Castaa15RuntimeMeshPath,
                ExistingEntryCount = 13,
                SourceVertices = 2145,
                SourceTriangles = 715,
                SourceSubmeshes = 8,
                SourceMaterialSlots = 8,
                LodVertices = 1713,
                LodTriangles = 571,
                LodSubmeshes = 1,
                MinimumSilhouetteIou = 0.98,
                MaximumTriangleRatio = 0.80f,
                RequiresOneStaticRenderer = true,
            };

        private static readonly FarCandidateSpecification Grveas25Specification =
            new FarCandidateSpecification
            {
                BlockName = "GRVEAS25.RMB",
                RecordIndex = 1257,
                Position = 32036778L,
                MapId = 1291010263,
                LayoutX = 5,
                LayoutZ = 6,
                Climate = "Temperate",
                Season = "Summer",
                WindowStyle = "Day",
                ManifestPath = Grveas25ManifestPath,
                SourceMeshPath = Grveas25SourceMeshPath,
                LodMeshPath = Grveas25FarLodMeshPath,
                RuntimeMeshPath = Grveas25RuntimeMeshPath,
                ExistingEntryCount = 14,
                SourceVertices = 4623,
                SourceTriangles = 1541,
                SourceSubmeshes = 13,
                SourceMaterialSlots = 13,
                LodVertices = 2868,
                LodTriangles = 956,
                LodSubmeshes = 1,
                MinimumSilhouetteIou = 0.98,
                MaximumTriangleRatio = 0.80f,
                RequiresOneStaticRenderer = true,
            };

        private static readonly FarCandidateSpecification Grveas20Specification =
            new FarCandidateSpecification
            {
                BlockName = "GRVEAS20.RMB",
                RecordIndex = 1252,
                Position = 31988965L,
                MapId = 1291010263,
                LayoutX = 5,
                LayoutZ = 6,
                Climate = "Temperate",
                Season = "Summer",
                WindowStyle = "Day",
                ManifestPath = Grveas20ManifestPath,
                SourceMeshPath = Grveas20SourceMeshPath,
                LodMeshPath = Grveas20FarLodMeshPath,
                RuntimeMeshPath = Grveas20RuntimeMeshPath,
                ExistingEntryCount = 15,
                SourceVertices = 3966,
                SourceTriangles = 1322,
                SourceSubmeshes = 19,
                SourceMaterialSlots = 19,
                LodVertices = 3171,
                LodTriangles = 1057,
                LodSubmeshes = 1,
                MinimumSilhouetteIou = 0.98,
                MaximumTriangleRatio = 0.80f,
                RequiresOneStaticRenderer = true,
            };

        private static readonly FarCandidateSpecification Grveas22Specification =
            new FarCandidateSpecification
            {
                BlockName = "GRVEAS22.RMB",
                RecordIndex = 1254,
                Position = 32008838L,
                MapId = 1291010263,
                LayoutX = 5,
                LayoutZ = 6,
                Climate = "Temperate",
                Season = "Summer",
                WindowStyle = "Day",
                ManifestPath = Grveas22ManifestPath,
                SourceMeshPath = Grveas22SourceMeshPath,
                LodMeshPath = Grveas22FarLodMeshPath,
                RuntimeMeshPath = Grveas22RuntimeMeshPath,
                ExistingEntryCount = 16,
                SourceVertices = 2082,
                SourceTriangles = 694,
                SourceSubmeshes = 8,
                SourceMaterialSlots = 8,
                LodVertices = 1668,
                LodTriangles = 556,
                LodSubmeshes = 1,
                MinimumSilhouetteIou = 0.98,
                MaximumTriangleRatio = 0.80f,
                RequiresOneStaticRenderer = true,
            };

        private static readonly FarCandidateSpecification Castaa32Specification =
            new FarCandidateSpecification
            {
                BlockName = "CASTAA32.RMB",
                RecordIndex = 262,
                Position = 5614104L,
                MapId = 1291010263,
                LayoutX = 5,
                LayoutZ = 6,
                Climate = "Temperate",
                Season = "Summer",
                WindowStyle = "Day",
                ManifestPath = Castaa32ManifestPath,
                SourceMeshPath = Castaa32SourceMeshPath,
                LodMeshPath = Castaa32FarLodMeshPath,
                RuntimeMeshPath = Castaa32RuntimeMeshPath,
                ExistingEntryCount = 17,
                SourceVertices = 1683,
                SourceTriangles = 561,
                SourceSubmeshes = 8,
                SourceMaterialSlots = 8,
                LodVertices = 1041,
                LodTriangles = 347,
                LodSubmeshes = 1,
                MinimumSilhouetteIou = 0.98,
                MaximumTriangleRatio = 0.80f,
                RequiresOneStaticRenderer = true,
            };

        private static readonly FarCandidateSpecification Grveas21Specification =
            new FarCandidateSpecification
            {
                BlockName = "GRVEAS21.RMB",
                RecordIndex = 1253,
                Position = 31998179L,
                MapId = 1291010263,
                LayoutX = 5,
                LayoutZ = 6,
                Climate = "Temperate",
                Season = "Summer",
                WindowStyle = "Day",
                ManifestPath = Grveas21ManifestPath,
                SourceMeshPath = Grveas21SourceMeshPath,
                LodMeshPath = Grveas21FarLodMeshPath,
                RuntimeMeshPath = Grveas21RuntimeMeshPath,
                ExistingEntryCount = 18,
                SourceVertices = 4041,
                SourceTriangles = 1347,
                SourceSubmeshes = 15,
                SourceMaterialSlots = 15,
                LodVertices = 2508,
                LodTriangles = 836,
                LodSubmeshes = 1,
                MinimumSilhouetteIou = 0.98,
                MaximumTriangleRatio = 0.80f,
                RequiresOneStaticRenderer = true,
            };

        private static readonly FarCandidateSpecification Grveas31Specification =
            new FarCandidateSpecification
            {
                BlockName = "GRVEAS31.RMB",
                RecordIndex = 1263,
                Position = 32096228L,
                MapId = 1291010263,
                LayoutX = 5,
                LayoutZ = 6,
                Climate = "Temperate",
                Season = "Summer",
                WindowStyle = "Day",
                ManifestPath = Grveas31ManifestPath,
                SourceMeshPath = Grveas31SourceMeshPath,
                LodMeshPath = Grveas31FarLodMeshPath,
                RuntimeMeshPath = Grveas31RuntimeMeshPath,
                ExistingEntryCount = 19,
                SourceVertices = 3390,
                SourceTriangles = 1130,
                SourceSubmeshes = 11,
                SourceMaterialSlots = 11,
                LodVertices = 2373,
                LodTriangles = 791,
                LodSubmeshes = 1,
                MinimumSilhouetteIou = 0.98,
                MaximumTriangleRatio = 0.80f,
                RequiresOneStaticRenderer = true,
            };

        private static readonly FarCandidateSpecification Grveas37Specification =
            new FarCandidateSpecification
            {
                BlockName = "GRVEAS37.RMB",
                RecordIndex = 1268,
                Position = 32145184L,
                MapId = 1291010263,
                LayoutX = 5,
                LayoutZ = 6,
                Climate = "Temperate",
                Season = "Summer",
                WindowStyle = "Day",
                ManifestPath = Grveas37ManifestPath,
                SourceMeshPath = Grveas37SourceMeshPath,
                LodMeshPath = Grveas37FarLodMeshPath,
                RuntimeMeshPath = Grveas37RuntimeMeshPath,
                ExistingEntryCount = 20,
                SourceVertices = 2772,
                SourceTriangles = 924,
                SourceSubmeshes = 13,
                SourceMaterialSlots = 13,
                LodVertices = 1938,
                LodTriangles = 646,
                LodSubmeshes = 1,
                MinimumSilhouetteIou = 0.98,
                MaximumTriangleRatio = 0.80f,
                RequiresOneStaticRenderer = true,
            };

        private static readonly FarCandidateSpecification Grveas07Specification =
            new FarCandidateSpecification
            {
                BlockName = "GRVEAS07.RMB",
                RecordIndex = 1171,
                Position = 29595637L,
                MapId = 1291010263,
                LayoutX = 5,
                LayoutZ = 6,
                Climate = "Temperate",
                Season = "Summer",
                WindowStyle = "Day",
                ManifestPath = Grveas07ManifestPath,
                SourceMeshPath = Grveas07SourceMeshPath,
                LodMeshPath = Grveas07FarLodMeshPath,
                RuntimeMeshPath = Grveas07RuntimeMeshPath,
                ExistingEntryCount = 21,
                SourceVertices = 5580,
                SourceTriangles = 1860,
                SourceSubmeshes = 13,
                SourceMaterialSlots = 13,
                LodVertices = 3462,
                LodTriangles = 1154,
                LodSubmeshes = 1,
                MinimumSilhouetteIou = 0.98,
                MaximumTriangleRatio = 0.80f,
                RequiresOneStaticRenderer = true,
            };

        private static readonly FarCandidateSpecification Grveas32Specification =
            new FarCandidateSpecification
            {
                BlockName = "GRVEAS32.RMB",
                RecordIndex = 1264,
                Position = 32105299L,
                MapId = 1291010263,
                LayoutX = 5,
                LayoutZ = 6,
                Climate = "Temperate",
                Season = "Summer",
                WindowStyle = "Day",
                ManifestPath = Grveas32ManifestPath,
                SourceMeshPath = Grveas32SourceMeshPath,
                LodMeshPath = Grveas32FarLodMeshPath,
                RuntimeMeshPath = Grveas32RuntimeMeshPath,
                ExistingEntryCount = 22,
                SourceVertices = 5412,
                SourceTriangles = 1804,
                SourceSubmeshes = 15,
                SourceMaterialSlots = 15,
                LodVertices = 3357,
                LodTriangles = 1119,
                LodSubmeshes = 1,
                MinimumSilhouetteIou = 0.98,
                MaximumTriangleRatio = 0.80f,
                RequiresOneStaticRenderer = true,
            };

        private static readonly FarCandidateSpecification Grveas23Specification =
            new FarCandidateSpecification
            {
                BlockName = "GRVEAS23.RMB",
                RecordIndex = 1255,
                Position = 32017358L,
                MapId = 1291010263,
                LayoutX = 5,
                LayoutZ = 6,
                Climate = "Temperate",
                Season = "Summer",
                WindowStyle = "Day",
                ManifestPath = Grveas23ManifestPath,
                SourceMeshPath = Grveas23SourceMeshPath,
                LodMeshPath = Grveas23FarLodMeshPath,
                RuntimeMeshPath = Grveas23RuntimeMeshPath,
                ExistingEntryCount = 23,
                SourceVertices = 4854,
                SourceTriangles = 1618,
                SourceSubmeshes = 19,
                SourceMaterialSlots = 19,
                LodVertices = 3012,
                LodTriangles = 1004,
                LodSubmeshes = 1,
                MinimumSilhouetteIou = 0.98,
                MaximumTriangleRatio = 0.80f,
                RequiresOneStaticRenderer = true,
            };

        private static readonly FarCandidateSpecification Grveas26Specification =
            new FarCandidateSpecification
            {
                BlockName = "GRVEAS26.RMB",
                RecordIndex = 1258,
                Position = 32046719L,
                MapId = 1291010263,
                LayoutX = 5,
                LayoutZ = 6,
                Climate = "Temperate",
                Season = "Summer",
                WindowStyle = "Day",
                ManifestPath = Grveas26ManifestPath,
                SourceMeshPath = Grveas26SourceMeshPath,
                LodMeshPath = Grveas26FarLodMeshPath,
                RuntimeMeshPath = Grveas26RuntimeMeshPath,
                ExistingEntryCount = 24,
                SourceVertices = 3339,
                SourceTriangles = 1113,
                SourceSubmeshes = 17,
                SourceMaterialSlots = 17,
                LodVertices = 2340,
                LodTriangles = 780,
                LodSubmeshes = 1,
                MinimumSilhouetteIou = 0.98,
                MaximumTriangleRatio = 0.80f,
                RequiresOneStaticRenderer = true,
            };

        private static readonly FarCandidateSpecification Grveas12Specification =
            new FarCandidateSpecification
            {
                BlockName = "GRVEAS12.RMB",
                RecordIndex = 1244,
                Position = 31827377L,
                MapId = 1291010263,
                LayoutX = 5,
                LayoutZ = 6,
                Climate = "Temperate",
                Season = "Summer",
                WindowStyle = "Day",
                ManifestPath = Grveas12ManifestPath,
                SourceMeshPath = Grveas12SourceMeshPath,
                LodMeshPath = Grveas12FarLodMeshPath,
                RuntimeMeshPath = Grveas12RuntimeMeshPath,
                ExistingEntryCount = 25,
                SourceVertices = 5400,
                SourceTriangles = 1800,
                SourceSubmeshes = 17,
                SourceMaterialSlots = 17,
                LodVertices = 4317,
                LodTriangles = 1439,
                LodSubmeshes = 1,
                MinimumSilhouetteIou = 0.98,
                MaximumTriangleRatio = 0.80f,
                RequiresOneStaticRenderer = true,
            };

        private static readonly FarCandidateSpecification Grveas42Specification =
            new FarCandidateSpecification
            {
                BlockName = "GRVEAS42.RMB",
                RecordIndex = 605,
                Position = 16519926L,
                MapId = 1291010263,
                LayoutX = 5,
                LayoutZ = 6,
                Climate = "Temperate",
                Season = "Summer",
                WindowStyle = "Day",
                ManifestPath = Grveas42ManifestPath,
                SourceMeshPath = Grveas42SourceMeshPath,
                LodMeshPath = Grveas42FarLodMeshPath,
                RuntimeMeshPath = Grveas42RuntimeMeshPath,
                ExistingEntryCount = 26,
                SourceVertices = 6336,
                SourceTriangles = 2112,
                SourceSubmeshes = 13,
                SourceMaterialSlots = 13,
                LodVertices = 3930,
                LodTriangles = 1310,
                LodSubmeshes = 1,
                MinimumSilhouetteIou = 0.98,
                MaximumTriangleRatio = 0.62f,
                RequiresOneStaticRenderer = true,
            };

        private static readonly FarCandidateSpecification Grveas24Specification =
            new FarCandidateSpecification
            {
                BlockName = "GRVEAS24.RMB",
                RecordIndex = 1256,
                Position = 32027124L,
                MapId = 1291010263,
                LayoutX = 5,
                LayoutZ = 6,
                Climate = "Temperate",
                Season = "Summer",
                WindowStyle = "Day",
                ManifestPath = Grveas24ManifestPath,
                SourceMeshPath = Grveas24SourceMeshPath,
                LodMeshPath = Grveas24FarLodMeshPath,
                RuntimeMeshPath = Grveas24RuntimeMeshPath,
                ExistingEntryCount = 27,
                SourceVertices = 4143,
                SourceTriangles = 1381,
                SourceSubmeshes = 23,
                SourceMaterialSlots = 23,
                LodVertices = 3312,
                LodTriangles = 1104,
                LodSubmeshes = 1,
                MinimumSilhouetteIou = 0.98,
                MaximumTriangleRatio = 0.80f,
                RequiresOneStaticRenderer = true,
            };

        private static readonly FarCandidateSpecification Grveas17Specification =
            new FarCandidateSpecification
            {
                BlockName = "GRVEAS17.RMB",
                RecordIndex = 1249,
                Position = 31956994L,
                MapId = 1291010263,
                LayoutX = 5,
                LayoutZ = 6,
                Climate = "Temperate",
                Season = "Summer",
                WindowStyle = "Day",
                ManifestPath = Grveas17ManifestPath,
                SourceMeshPath = Grveas17SourceMeshPath,
                LodMeshPath = Grveas17FarLodMeshPath,
                RuntimeMeshPath = Grveas17RuntimeMeshPath,
                ExistingEntryCount = 28,
                SourceVertices = 5760,
                SourceTriangles = 1920,
                SourceSubmeshes = 17,
                SourceMaterialSlots = 17,
                LodVertices = 3573,
                LodTriangles = 1191,
                LodSubmeshes = 1,
                MinimumSilhouetteIou = 0.98,
                MaximumTriangleRatio = 0.62f,
                RequiresOneStaticRenderer = true,
            };

        private static readonly FarCandidateSpecification Grveas16Specification =
            new FarCandidateSpecification
            {
                BlockName = "GRVEAS16.RMB",
                RecordIndex = 1248,
                Position = 31946998L,
                MapId = 1291010263,
                LayoutX = 5,
                LayoutZ = 6,
                Climate = "Temperate",
                Season = "Summer",
                WindowStyle = "Day",
                ManifestPath = Grveas16ManifestPath,
                SourceMeshPath = Grveas16SourceMeshPath,
                LodMeshPath = Grveas16FarLodMeshPath,
                RuntimeMeshPath = Grveas16RuntimeMeshPath,
                ExistingEntryCount = 29,
                SourceVertices = 4737,
                SourceTriangles = 1579,
                SourceSubmeshes = 23,
                SourceMaterialSlots = 23,
                LodVertices = 3792,
                LodTriangles = 1264,
                LodSubmeshes = 1,
                MinimumSilhouetteIou = 0.98,
                MaximumTriangleRatio = 0.80f,
                RequiresOneStaticRenderer = true,
            };

        private static readonly FarCandidateSpecification Castaa24Specification =
            new FarCandidateSpecification
            {
                BlockName = "CASTAA24.RMB",
                RecordIndex = 253,
                Position = 5550023L,
                MapId = 1291010263,
                LayoutX = 5,
                LayoutZ = 6,
                Climate = "Temperate",
                Season = "Summer",
                WindowStyle = "Day",
                ManifestPath = Castaa24ManifestPath,
                SourceMeshPath = Castaa24SourceMeshPath,
                LodMeshPath = Castaa24FarLodMeshPath,
                RuntimeMeshPath = Castaa24RuntimeMeshPath,
                ExistingEntryCount = 30,
                SourceVertices = 4005,
                SourceTriangles = 1335,
                SourceSubmeshes = 17,
                SourceMaterialSlots = 17,
                LodVertices = 3201,
                LodTriangles = 1067,
                LodSubmeshes = 1,
                MinimumSilhouetteIou = 0.98,
                MaximumTriangleRatio = 0.80f,
                RequiresOneStaticRenderer = true,
            };

        private static readonly FarCandidateSpecification Grveas08Specification =
            new FarCandidateSpecification
            {
                BlockName = "GRVEAS08.RMB",
                RecordIndex = 1240,
                Position = 31778387L,
                MapId = 1291010263,
                LayoutX = 5,
                LayoutZ = 6,
                Climate = "Temperate",
                Season = "Summer",
                WindowStyle = "Day",
                ManifestPath = Grveas08ManifestPath,
                SourceMeshPath = Grveas08SourceMeshPath,
                LodMeshPath = Grveas08FarLodMeshPath,
                RuntimeMeshPath = Grveas08RuntimeMeshPath,
                ExistingEntryCount = 31,
                SourceVertices = 8964,
                SourceTriangles = 2988,
                SourceSubmeshes = 17,
                SourceMaterialSlots = 17,
                LodVertices = 5559,
                LodTriangles = 1853,
                LodSubmeshes = 1,
                MinimumSilhouetteIou = 0.98,
                MaximumTriangleRatio = 0.62f,
                RequiresOneStaticRenderer = true,
            };

        private static readonly FarCandidateSpecification Grveas39Specification =
            new FarCandidateSpecification
            {
                BlockName = "GRVEAS39.RMB",
                RecordIndex = 753,
                Position = 20077376L,
                MapId = 1291010263,
                LayoutX = 5,
                LayoutZ = 6,
                Climate = "Temperate",
                Season = "Summer",
                WindowStyle = "Day",
                ManifestPath = Grveas39ManifestPath,
                SourceMeshPath = Grveas39SourceMeshPath,
                LodMeshPath = Grveas39FarLodMeshPath,
                RuntimeMeshPath = Grveas39RuntimeMeshPath,
                ExistingEntryCount = 32,
                SourceVertices = 6288,
                SourceTriangles = 2096,
                SourceSubmeshes = 12,
                SourceMaterialSlots = 12,
                LodVertices = 3897,
                LodTriangles = 1299,
                LodSubmeshes = 1,
                MinimumSilhouetteIou = 0.98,
                MaximumTriangleRatio = 0.62f,
                RequiresOneStaticRenderer = true,
            };

        private static readonly FarCandidateSpecification Grveas28Specification =
            new FarCandidateSpecification
            {
                BlockName = "GRVEAS28.RMB",
                RecordIndex = 1260,
                Position = 32065423L,
                MapId = 1291010263,
                LayoutX = 5,
                LayoutZ = 6,
                Climate = "Temperate",
                Season = "Summer",
                WindowStyle = "Day",
                ManifestPath = Grveas28ManifestPath,
                SourceMeshPath = Grveas28SourceMeshPath,
                LodMeshPath = Grveas28FarLodMeshPath,
                RuntimeMeshPath = Grveas28RuntimeMeshPath,
                ExistingEntryCount = 33,
                SourceVertices = 5829,
                SourceTriangles = 1943,
                SourceSubmeshes = 15,
                SourceMaterialSlots = 15,
                LodVertices = 3612,
                LodTriangles = 1204,
                LodSubmeshes = 1,
                MinimumSilhouetteIou = 0.98,
                MaximumTriangleRatio = 0.62f,
                RequiresOneStaticRenderer = true,
            };

        private static readonly FarCandidateSpecification Grveas13Specification =
            new FarCandidateSpecification
            {
                BlockName = "GRVEAS13.RMB",
                RecordIndex = 1210,
                Position = 30948412L,
                MapId = 1291010263,
                LayoutX = 5,
                LayoutZ = 6,
                Climate = "Temperate",
                Season = "Summer",
                WindowStyle = "Day",
                ManifestPath = Grveas13ManifestPath,
                SourceMeshPath = Grveas13SourceMeshPath,
                LodMeshPath = Grveas13FarLodMeshPath,
                RuntimeMeshPath = Grveas13RuntimeMeshPath,
                ExistingEntryCount = 34,
                SourceVertices = 5232,
                SourceTriangles = 1744,
                SourceSubmeshes = 13,
                SourceMaterialSlots = 13,
                LodVertices = 3246,
                LodTriangles = 1082,
                LodSubmeshes = 1,
                MinimumSilhouetteIou = 0.98,
                MaximumTriangleRatio = 0.62f,
                RequiresOneStaticRenderer = true,
            };

        private static readonly FarCandidateSpecification Grveas03Specification =
            new FarCandidateSpecification
            {
                BlockName = "GRVEAS03.RMB",
                RecordIndex = 1179,
                Position = 29950918L,
                MapId = 1291010263,
                LayoutX = 5,
                LayoutZ = 6,
                Climate = "Temperate",
                Season = "Summer",
                WindowStyle = "Day",
                ManifestPath = Grveas03ManifestPath,
                SourceMeshPath = Grveas03SourceMeshPath,
                LodMeshPath = Grveas03FarLodMeshPath,
                RuntimeMeshPath = Grveas03RuntimeMeshPath,
                ExistingEntryCount = 35,
                SourceVertices = 4971,
                SourceTriangles = 1657,
                SourceSubmeshes = 15,
                SourceMaterialSlots = 15,
                LodVertices = 3084,
                LodTriangles = 1028,
                LodSubmeshes = 1,
                MinimumSilhouetteIou = 0.98,
                MaximumTriangleRatio = 0.62f,
                RequiresOneStaticRenderer = true,
            };

        private static readonly FarCandidateSpecification Grveas30Specification =
            new FarCandidateSpecification
            {
                BlockName = "GRVEAS30.RMB",
                RecordIndex = 1262,
                Position = 32087215L,
                MapId = 1291010263,
                LayoutX = 5,
                LayoutZ = 6,
                Climate = "Temperate",
                Season = "Summer",
                WindowStyle = "Day",
                ManifestPath = Grveas30ManifestPath,
                SourceMeshPath = Grveas30SourceMeshPath,
                LodMeshPath = Grveas30FarLodMeshPath,
                RuntimeMeshPath = Grveas30RuntimeMeshPath,
                ExistingEntryCount = 36,
                SourceVertices = 3420,
                SourceTriangles = 1140,
                SourceSubmeshes = 13,
                SourceMaterialSlots = 13,
                LodVertices = 2121,
                LodTriangles = 707,
                LodSubmeshes = 1,
                MinimumSilhouetteIou = 0.98f,
                MaximumTriangleRatio = 0.62f,
                RequiresOneStaticRenderer = true,
            };

        private static readonly FarCandidateSpecification Castaa13Specification =
            new FarCandidateSpecification
            {
                BlockName = "CASTAA13.RMB",
                RecordIndex = 316,
                Position = 7095524L,
                MapId = 1291010263,
                LayoutX = 5,
                LayoutZ = 6,
                Climate = "Temperate",
                Season = "Summer",
                WindowStyle = "Day",
                ManifestPath = Castaa13ManifestPath,
                SourceMeshPath = Castaa13SourceMeshPath,
                LodMeshPath = Castaa13FarLodMeshPath,
                RuntimeMeshPath = Castaa13RuntimeMeshPath,
                ExistingEntryCount = 37,
                SourceVertices = 1887,
                SourceTriangles = 629,
                SourceSubmeshes = 8,
                SourceMaterialSlots = 8,
                LodVertices = 1512,
                LodTriangles = 504,
                LodSubmeshes = 1,
                MinimumSilhouetteIou = 0.98f,
                MaximumTriangleRatio = 0.80f,
                RequiresOneStaticRenderer = true,
            };

        private static readonly FarCandidateSpecification Grveas18Specification =
            new FarCandidateSpecification
            {
                BlockName = "GRVEAS18.RMB",
                RecordIndex = 1250,
                Position = 31968612L,
                MapId = 1291010263,
                LayoutX = 5,
                LayoutZ = 6,
                Climate = "Temperate",
                Season = "Summer",
                WindowStyle = "Day",
                ManifestPath = Grveas18ManifestPath,
                SourceMeshPath = Grveas18SourceMeshPath,
                LodMeshPath = Grveas18FarLodMeshPath,
                RuntimeMeshPath = Grveas18RuntimeMeshPath,
                ExistingEntryCount = 38,
                SourceVertices = 5229,
                SourceTriangles = 1743,
                SourceSubmeshes = 13,
                SourceMaterialSlots = 13,
                LodVertices = 3243,
                LodTriangles = 1081,
                LodSubmeshes = 1,
                MinimumSilhouetteIou = 0.98f,
                MaximumTriangleRatio = 0.62f,
                RequiresOneStaticRenderer = true,
            };

        private static readonly FarCandidateSpecification Grveas11Specification =
            new FarCandidateSpecification
            {
                BlockName = "GRVEAS11.RMB",
                RecordIndex = 1216,
                Position = 31090735L,
                MapId = 1291010263,
                LayoutX = 5,
                LayoutZ = 6,
                Climate = "Temperate",
                Season = "Summer",
                WindowStyle = "Day",
                ManifestPath = Grveas11ManifestPath,
                SourceMeshPath = Grveas11SourceMeshPath,
                LodMeshPath = Grveas11FarLodMeshPath,
                RuntimeMeshPath = Grveas11RuntimeMeshPath,
                ExistingEntryCount = 39,
                SourceVertices = 4533,
                SourceTriangles = 1511,
                SourceSubmeshes = 20,
                SourceMaterialSlots = 20,
                LodVertices = 2811,
                LodTriangles = 937,
                LodSubmeshes = 1,
                MinimumSilhouetteIou = 0.98f,
                MaximumTriangleRatio = 0.62f,
                RequiresOneStaticRenderer = true,
            };

        private static readonly FarCandidateSpecification Grveas10Specification =
            new FarCandidateSpecification
            {
                BlockName = "GRVEAS10.RMB",
                RecordIndex = 1242,
                Position = 31799172L,
                MapId = 1291010263,
                LayoutX = 5,
                LayoutZ = 6,
                Climate = "Temperate",
                Season = "Summer",
                WindowStyle = "Day",
                ManifestPath = Grveas10ManifestPath,
                SourceMeshPath = Grveas10SourceMeshPath,
                LodMeshPath = Grveas10AggressiveLodMeshPath,
                RuntimeMeshPath = Grveas10RuntimeMeshPath,
                ExistingEntryCount = 40,
                SourceVertices = 9504,
                SourceTriangles = 3168,
                SourceSubmeshes = 13,
                SourceMaterialSlots = 13,
                LodVertices = 4752,
                LodTriangles = 1584,
                LodSubmeshes = 1,
                UseAggressiveLod = true,
                MinimumSilhouetteIou = 0.98,
                MaximumTriangleRatio = 0.50f,
                RequiresOneStaticRenderer = true,
            };

        private static readonly FarCandidateSpecification Grveas06Specification =
            new FarCandidateSpecification
            {
                BlockName = "GRVEAS06.RMB",
                RecordIndex = 57,
                Position = 1664666L,
                MapId = 1291010263,
                LayoutX = 5,
                LayoutZ = 6,
                Climate = "Temperate",
                Season = "Summer",
                WindowStyle = "Day",
                ManifestPath = Grveas06ManifestPath,
                SourceMeshPath = Grveas06SourceMeshPath,
                LodMeshPath = Grveas06FarLodMeshPath,
                RuntimeMeshPath = Grveas06RuntimeMeshPath,
                ExistingEntryCount = 41,
                SourceVertices = 7158,
                SourceTriangles = 2386,
                SourceSubmeshes = 21,
                SourceMaterialSlots = 21,
                LodVertices = 4440,
                LodTriangles = 1480,
                LodSubmeshes = 1,
                MinimumSilhouetteIou = 0.98,
                MaximumTriangleRatio = 0.62f,
                RequiresOneStaticRenderer = true,
            };

        private static readonly FarCandidateSpecification Grveas15Specification =
            new FarCandidateSpecification
            {
                BlockName = "GRVEAS15.RMB",
                RecordIndex = 1223,
                Position = 31426666L,
                MapId = 1291010263,
                LayoutX = 5,
                LayoutZ = 6,
                Climate = "Temperate",
                Season = "Summer",
                WindowStyle = "Day",
                ManifestPath = Grveas15ManifestPath,
                SourceMeshPath = Grveas15SourceMeshPath,
                LodMeshPath = Grveas15FarLodMeshPath,
                RuntimeMeshPath = Grveas15RuntimeMeshPath,
                ExistingEntryCount = 42,
                SourceVertices = 6048,
                SourceTriangles = 2016,
                SourceSubmeshes = 11,
                SourceMaterialSlots = 11,
                LodVertices = 3747,
                LodTriangles = 1249,
                LodSubmeshes = 1,
                MinimumSilhouetteIou = 0.98,
                MaximumTriangleRatio = 0.62f,
                RequiresOneStaticRenderer = true,
            };

        private static readonly FarCandidateSpecification Grveas14Specification =
            new FarCandidateSpecification
            {
                BlockName = "GRVEAS14.RMB",
                RecordIndex = 1246,
                Position = 31929672L,
                MapId = 1291010263,
                LayoutX = 5,
                LayoutZ = 6,
                Climate = "Temperate",
                Season = "Summer",
                WindowStyle = "Day",
                ManifestPath = Grveas14ManifestPath,
                SourceMeshPath = Grveas14SourceMeshPath,
                LodMeshPath = Grveas14FarLodMeshPath,
                RuntimeMeshPath = Grveas14RuntimeMeshPath,
                ExistingEntryCount = 43,
                SourceVertices = 5193,
                SourceTriangles = 1731,
                SourceSubmeshes = 15,
                SourceMaterialSlots = 15,
                LodVertices = 3222,
                LodTriangles = 1074,
                LodSubmeshes = 1,
                MinimumSilhouetteIou = 0.98,
                MaximumTriangleRatio = 0.62f,
                RequiresOneStaticRenderer = true,
            };

        private static readonly FarCandidateSpecification Grveas35Specification =
            new FarCandidateSpecification
            {
                BlockName = "GRVEAS35.RMB",
                RecordIndex = 1267,
                Position = 32134220L,
                MapId = 1291010263,
                LayoutX = 5,
                LayoutZ = 6,
                Climate = "Temperate",
                Season = "Summer",
                WindowStyle = "Day",
                ManifestPath = Grveas35ManifestPath,
                SourceMeshPath = Grveas35SourceMeshPath,
                LodMeshPath = Grveas35FarLodMeshPath,
                RuntimeMeshPath = Grveas35RuntimeMeshPath,
                ExistingEntryCount = 44,
                SourceVertices = 4596,
                SourceTriangles = 1532,
                SourceSubmeshes = 16,
                SourceMaterialSlots = 16,
                LodVertices = 2850,
                LodTriangles = 950,
                LodSubmeshes = 1,
                MinimumSilhouetteIou = 0.98,
                MaximumTriangleRatio = 0.62f,
                RequiresOneStaticRenderer = true,
            };

        private static readonly FarCandidateSpecification Grveas29Specification =
            new FarCandidateSpecification
            {
                BlockName = "GRVEAS29.RMB",
                RecordIndex = 1261,
                Position = 32077297L,
                MapId = 1291010263,
                LayoutX = 5,
                LayoutZ = 6,
                Climate = "Temperate",
                Season = "Summer",
                WindowStyle = "Day",
                ManifestPath = Grveas29ManifestPath,
                SourceMeshPath = Grveas29SourceMeshPath,
                LodMeshPath = Grveas29FarLodMeshPath,
                RuntimeMeshPath = Grveas29RuntimeMeshPath,
                ExistingEntryCount = 45,
                SourceVertices = 4167,
                SourceTriangles = 1389,
                SourceSubmeshes = 15,
                SourceMaterialSlots = 15,
                LodVertices = 3336,
                LodTriangles = 1112,
                LodSubmeshes = 1,
                MinimumSilhouetteIou = 0.98,
                MaximumTriangleRatio = 0.81f,
                RequiresOneStaticRenderer = true,
            };

        private static readonly FarCandidateSpecification Grveam06Specification =
            new FarCandidateSpecification
            {
                BlockName = "GRVEAM06.RMB",
                RecordIndex = 227,
                Position = 5296044L,
                MapId = 1291010263,
                LayoutX = 5,
                LayoutZ = 6,
                Climate = "Temperate",
                Season = "Summer",
                WindowStyle = "Day",
                ManifestPath = Grveam06ManifestPath,
                SourceMeshPath = Grveam06SourceMeshPath,
                LodMeshPath = Grveam06FarLodMeshPath,
                RuntimeMeshPath = Grveam06RuntimeMeshPath,
                ExistingEntryCount = 46,
                SourceVertices = 7158,
                SourceTriangles = 2386,
                SourceSubmeshes = 20,
                SourceMaterialSlots = 20,
                LodVertices = 4440,
                LodTriangles = 1480,
                LodSubmeshes = 1,
                MinimumSilhouetteIou = 0.98,
                MaximumTriangleRatio = 0.63f,
                RequiresOneStaticRenderer = true,
            };

        private static readonly FarCandidateSpecification Grveas38Specification =
            new FarCandidateSpecification
            {
                BlockName = "GRVEAS38.RMB",
                RecordIndex = 602,
                Position = 16488312L,
                MapId = 1291010263,
                LayoutX = 5,
                LayoutZ = 6,
                Climate = "Temperate",
                Season = "Summer",
                WindowStyle = "Day",
                ManifestPath = Grveas38ManifestPath,
                SourceMeshPath = Grveas38SourceMeshPath,
                LodMeshPath = Grveas38FarLodMeshPath,
                RuntimeMeshPath = Grveas38RuntimeMeshPath,
                ExistingEntryCount = 47,
                SourceVertices = 6642,
                SourceTriangles = 2214,
                SourceSubmeshes = 16,
                SourceMaterialSlots = 16,
                LodVertices = 4116,
                LodTriangles = 1372,
                LodSubmeshes = 1,
                MinimumSilhouetteIou = 0.98,
                MaximumTriangleRatio = 0.63f,
                RequiresOneStaticRenderer = true,
            };

        private static readonly FarCandidateSpecification Grveas02Specification =
            new FarCandidateSpecification
            {
                BlockName = "GRVEAS02.RMB",
                RecordIndex = 1236,
                Position = 31689989L,
                MapId = 1291010263,
                LayoutX = 5,
                LayoutZ = 6,
                Climate = "Temperate",
                Season = "Summer",
                WindowStyle = "Day",
                ManifestPath = Grveas02ManifestPath,
                SourceMeshPath = Grveas02SourceMeshPath,
                LodMeshPath = Grveas02FarLodMeshPath,
                RuntimeMeshPath = Grveas02RuntimeMeshPath,
                ExistingEntryCount = 48,
                SourceVertices = 6468,
                SourceTriangles = 2156,
                SourceSubmeshes = 17,
                SourceMaterialSlots = 17,
                LodVertices = 4008,
                LodTriangles = 1336,
                LodSubmeshes = 1,
                MinimumSilhouetteIou = 0.98,
                MaximumTriangleRatio = 0.63f,
                RequiresOneStaticRenderer = true,
            };

        private static readonly FarCandidateSpecification Grveas01Specification =
            new FarCandidateSpecification
            {
                BlockName = "GRVEAS01.RMB",
                RecordIndex = 147,
                Position = 4239892L,
                MapId = 1291010263,
                LayoutX = 5,
                LayoutZ = 6,
                Climate = "Temperate",
                Season = "Summer",
                WindowStyle = "Day",
                ManifestPath = Grveas01ManifestPath,
                SourceMeshPath = Grveas01SourceMeshPath,
                LodMeshPath = Grveas01FarLodMeshPath,
                RuntimeMeshPath = Grveas01RuntimeMeshPath,
                ExistingEntryCount = 49,
                SourceVertices = 11199,
                SourceTriangles = 3733,
                SourceSubmeshes = 15,
                SourceMaterialSlots = 15,
                LodVertices = 6945,
                LodTriangles = 2315,
                LodSubmeshes = 1,
                MinimumSilhouetteIou = 0.98,
                MaximumTriangleRatio = 0.63f,
                RequiresOneStaticRenderer = true,
            };

        private static readonly FarCandidateSpecification Grveas00Specification =
            new FarCandidateSpecification
            {
                BlockName = "GRVEAS00.RMB",
                RecordIndex = 1189,
                Position = 30284897L,
                MapId = 1291010263,
                LayoutX = 5,
                LayoutZ = 6,
                Climate = "Temperate",
                Season = "Summer",
                WindowStyle = "Day",
                ManifestPath = Grveas00ManifestPath,
                SourceMeshPath = Grveas00SourceMeshPath,
                LodMeshPath = Grveas00FarLodMeshPath,
                RuntimeMeshPath = Grveas00RuntimeMeshPath,
                ExistingEntryCount = 50,
                SourceVertices = 6789,
                SourceTriangles = 2263,
                SourceSubmeshes = 17,
                SourceMaterialSlots = 17,
                LodVertices = 4212,
                LodTriangles = 1404,
                LodSubmeshes = 1,
                MinimumSilhouetteIou = 0.98,
                MaximumTriangleRatio = 0.63f,
                RequiresOneStaticRenderer = true,
            };

        private static readonly FarCandidateSpecification Grveal15Specification =
            new FarCandidateSpecification
            {
                BlockName = "GRVEAL15.RMB",
                RecordIndex = 612,
                Position = 16628794L,
                MapId = 1291010263,
                LayoutX = 5,
                LayoutZ = 6,
                Climate = "Temperate",
                Season = "Summer",
                WindowStyle = "Day",
                ManifestPath = Grveal15ManifestPath,
                SourceMeshPath = Grveal15SourceMeshPath,
                LodMeshPath = Grveal15FarLodMeshPath,
                RuntimeMeshPath = Grveal15RuntimeMeshPath,
                ExistingEntryCount = 51,
                SourceVertices = 6048,
                SourceTriangles = 2016,
                SourceSubmeshes = 9,
                SourceMaterialSlots = 9,
                LodVertices = 3747,
                LodTriangles = 1249,
                LodSubmeshes = 1,
                MinimumSilhouetteIou = 0.98,
                MaximumTriangleRatio = 0.63f,
                RequiresOneStaticRenderer = true,
            };

        private static readonly FarCandidateSpecification Grveal18Specification =
            new FarCandidateSpecification
            {
                BlockName = "GRVEAL18.RMB",
                RecordIndex = 615,
                Position = 16661179L,
                MapId = 1291010263,
                LayoutX = 5,
                LayoutZ = 6,
                Climate = "Temperate",
                Season = "Summer",
                WindowStyle = "Day",
                ManifestPath = Grveal18ManifestPath,
                SourceMeshPath = Grveal18SourceMeshPath,
                LodMeshPath = Grveal18FarLodMeshPath,
                RuntimeMeshPath = Grveal18RuntimeMeshPath,
                ExistingEntryCount = 52,
                SourceVertices = 5229,
                SourceTriangles = 1743,
                SourceSubmeshes = 13,
                SourceMaterialSlots = 13,
                LodVertices = 3240,
                LodTriangles = 1080,
                LodSubmeshes = 1,
                MinimumSilhouetteIou = 0.98,
                MaximumTriangleRatio = 0.63f,
                RequiresOneStaticRenderer = true,
            };

        private static readonly FarCandidateSpecification Grveas36Specification =
            new FarCandidateSpecification
            {
                BlockName = "GRVEAS36.RMB",
                RecordIndex = 59,
                Position = 1749732L,
                MapId = 1291010263,
                LayoutX = 5,
                LayoutZ = 6,
                Climate = "Temperate",
                Season = "Summer",
                WindowStyle = "Day",
                ManifestPath = Grveas36ManifestPath,
                SourceMeshPath = Grveas36SourceMeshPath,
                LodMeshPath = Grveas36FarLodMeshPath,
                RuntimeMeshPath = Grveas36RuntimeMeshPath,
                ExistingEntryCount = 53,
                SourceVertices = 4575,
                SourceTriangles = 1525,
                SourceSubmeshes = 13,
                SourceMaterialSlots = 13,
                LodVertices = 2835,
                LodTriangles = 945,
                LodSubmeshes = 1,
                MinimumSilhouetteIou = 0.98,
                MaximumTriangleRatio = 0.63f,
                RequiresOneStaticRenderer = true,
            };

        private static readonly FarCandidateSpecification Grveas33Specification =
            new FarCandidateSpecification
            {
                BlockName = "GRVEAS33.RMB",
                RecordIndex = 1265,
                Position = 32115973L,
                MapId = 1291010263,
                LayoutX = 5,
                LayoutZ = 6,
                Climate = "Temperate",
                Season = "Summer",
                WindowStyle = "Day",
                ManifestPath = Grveas33ManifestPath,
                SourceMeshPath = Grveas33SourceMeshPath,
                LodMeshPath = Grveas33FarLodMeshPath,
                RuntimeMeshPath = Grveas33RuntimeMeshPath,
                ExistingEntryCount = 54,
                SourceVertices = 3804,
                SourceTriangles = 1268,
                SourceSubmeshes = 21,
                SourceMaterialSlots = 21,
                LodVertices = 2358,
                LodTriangles = 786,
                LodSubmeshes = 1,
                MinimumSilhouetteIou = 0.98,
                MaximumTriangleRatio = 0.63f,
                RequiresOneStaticRenderer = true,
            };

        private static readonly FarCandidateSpecification Grveas34Specification =
            new FarCandidateSpecification
            {
                BlockName = "GRVEAS34.RMB",
                RecordIndex = 1266,
                Position = 32125339L,
                MapId = 1291010263,
                LayoutX = 5,
                LayoutZ = 6,
                Climate = "Temperate",
                Season = "Summer",
                WindowStyle = "Day",
                ManifestPath = Grveas34ManifestPath,
                SourceMeshPath = Grveas34SourceMeshPath,
                LodMeshPath = Grveas34FarLodMeshPath,
                RuntimeMeshPath = Grveas34RuntimeMeshPath,
                ExistingEntryCount = 55,
                SourceVertices = 2961,
                SourceTriangles = 987,
                SourceSubmeshes = 14,
                SourceMaterialSlots = 14,
                LodVertices = 2367,
                LodTriangles = 789,
                LodSubmeshes = 1,
                MinimumSilhouetteIou = 0.98,
                MaximumTriangleRatio = 0.82f,
                RequiresOneStaticRenderer = true,
            };

        private static readonly FarCandidateSpecification Grveal14Specification =
            new FarCandidateSpecification
            {
                BlockName = "GRVEAL14.RMB",
                RecordIndex = 611,
                Position = 16618279L,
                MapId = 1291010263,
                LayoutX = 5,
                LayoutZ = 6,
                Climate = "Temperate",
                Season = "Summer",
                WindowStyle = "Day",
                ManifestPath = Grveal14ManifestPath,
                SourceMeshPath = Grveal14SourceMeshPath,
                LodMeshPath = Grveal14FarLodMeshPath,
                RuntimeMeshPath = Grveal14RuntimeMeshPath,
                ExistingEntryCount = 56,
                SourceVertices = 5757,
                SourceTriangles = 1919,
                SourceSubmeshes = 15,
                SourceMaterialSlots = 15,
                LodVertices = 4029,
                LodTriangles = 1343,
                LodSubmeshes = 1,
                MinimumSilhouetteIou = 0.98,
                MaximumTriangleRatio = 0.72f,
                RequiresOneStaticRenderer = true,
            };

        private static readonly FarCandidateSpecification Grveal36Specification =
            new FarCandidateSpecification
            {
                BlockName = "GRVEAL36.RMB",
                RecordIndex = 634,
                Position = 16833193L,
                MapId = 1291010263,
                LayoutX = 5,
                LayoutZ = 6,
                Climate = "Temperate",
                Season = "Summer",
                WindowStyle = "Day",
                ManifestPath = Grveal36ManifestPath,
                SourceMeshPath = Grveal36SourceMeshPath,
                LodMeshPath = Grveal36FarLodMeshPath,
                RuntimeMeshPath = Grveal36RuntimeMeshPath,
                ExistingEntryCount = 57,
                SourceVertices = 5295,
                SourceTriangles = 1765,
                SourceSubmeshes = 13,
                SourceMaterialSlots = 13,
                LodVertices = 3285,
                LodTriangles = 1095,
                LodSubmeshes = 1,
                MinimumSilhouetteIou = 0.98,
                MaximumTriangleRatio = 0.64f,
                RequiresOneStaticRenderer = true,
            };

        private static readonly FarCandidateSpecification Grveal25Specification =
            new FarCandidateSpecification
            {
                BlockName = "GRVEAL25.RMB",
                RecordIndex = 623,
                Position = 16728746L,
                MapId = 1291010263,
                LayoutX = 5,
                LayoutZ = 6,
                Climate = "Temperate",
                Season = "Summer",
                WindowStyle = "Day",
                ManifestPath = Grveal25ManifestPath,
                SourceMeshPath = Grveal25SourceMeshPath,
                LodMeshPath = Grveal25FarLodMeshPath,
                RuntimeMeshPath = Grveal25RuntimeMeshPath,
                ExistingEntryCount = 58,
                SourceVertices = 3945,
                SourceTriangles = 1315,
                SourceSubmeshes = 12,
                SourceMaterialSlots = 12,
                LodVertices = 2448,
                LodTriangles = 816,
                LodSubmeshes = 1,
                MinimumSilhouetteIou = 0.98,
                MaximumTriangleRatio = 0.63f,
                RequiresOneStaticRenderer = true,
            };

        private static readonly FarCandidateSpecification Grveas27Specification =
            new FarCandidateSpecification
            {
                BlockName = "GRVEAS27.RMB",
                RecordIndex = 1259,
                Position = 32056313L,
                MapId = 1291010263,
                LayoutX = 5,
                LayoutZ = 6,
                Climate = "Temperate",
                Season = "Summer",
                WindowStyle = "Day",
                ManifestPath = Grveas27ManifestPath,
                SourceMeshPath = Grveas27SourceMeshPath,
                LodMeshPath = Grveas27FarLodMeshPath,
                RuntimeMeshPath = Grveas27RuntimeMeshPath,
                ExistingEntryCount = 59,
                SourceVertices = 3612,
                SourceTriangles = 1204,
                SourceSubmeshes = 12,
                SourceMaterialSlots = 12,
                LodVertices = 2241,
                LodTriangles = 747,
                LodSubmeshes = 1,
                MinimumSilhouetteIou = 0.98,
                MaximumTriangleRatio = 0.63f,
                RequiresOneStaticRenderer = true,
            };

        private static readonly FarCandidateSpecification Grveam19Specification =
            new FarCandidateSpecification
            {
                BlockName = "GRVEAM19.RMB",
                RecordIndex = 398,
                Position = 9084719L,
                MapId = 1291010263,
                LayoutX = 5,
                LayoutZ = 6,
                Climate = "Temperate",
                Season = "Summer",
                WindowStyle = "Day",
                ManifestPath = Grveam19ManifestPath,
                SourceMeshPath = Grveam19SourceMeshPath,
                LodMeshPath = Grveam19FarLodMeshPath,
                RuntimeMeshPath = Grveam19RuntimeMeshPath,
                ExistingEntryCount = 60,
                SourceVertices = 4626,
                SourceTriangles = 1542,
                SourceSubmeshes = 11,
                SourceMaterialSlots = 11,
                LodVertices = 2871,
                LodTriangles = 957,
                LodSubmeshes = 1,
                MinimumSilhouetteIou = 0.98,
                MaximumTriangleRatio = 0.63f,
                RequiresOneStaticRenderer = true,
            };

        private static readonly FarCandidateSpecification Grveal24Specification =
            new FarCandidateSpecification
            {
                BlockName = "GRVEAL24.RMB",
                RecordIndex = 621,
                Position = 16718580L,
                MapId = 1291010263,
                LayoutX = 5,
                LayoutZ = 6,
                Climate = "Temperate",
                Season = "Summer",
                WindowStyle = "Day",
                ManifestPath = Grveal24ManifestPath,
                SourceMeshPath = Grveal24SourceMeshPath,
                LodMeshPath = Grveal24FarLodMeshPath,
                RuntimeMeshPath = Grveal24RuntimeMeshPath,
                ExistingEntryCount = 61,
                SourceVertices = 4143,
                SourceTriangles = 1381,
                SourceSubmeshes = 23,
                SourceMaterialSlots = 23,
                LodVertices = 3315,
                LodTriangles = 1105,
                LodSubmeshes = 1,
                MinimumSilhouetteIou = 0.98,
                MaximumTriangleRatio = 0.81f,
                RequiresOneStaticRenderer = true,
            };

        private static readonly FarCandidateSpecification Grveam17Specification =
            new FarCandidateSpecification
            {
                BlockName = "GRVEAM17.RMB",
                RecordIndex = 244,
                Position = 5468899L,
                MapId = 1291010263,
                LayoutX = 5,
                LayoutZ = 6,
                Climate = "Temperate",
                Season = "Summer",
                WindowStyle = "Day",
                ManifestPath = Grveam17ManifestPath,
                SourceMeshPath = Grveam17SourceMeshPath,
                LodMeshPath = Grveam17FarLodMeshPath,
                RuntimeMeshPath = Grveam17RuntimeMeshPath,
                ExistingEntryCount = 62,
                SourceVertices = 6099,
                SourceTriangles = 2033,
                SourceSubmeshes = 15,
                SourceMaterialSlots = 15,
                LodVertices = 3780,
                LodTriangles = 1260,
                LodSubmeshes = 1,
                MinimumSilhouetteIou = 0.98,
                MaximumTriangleRatio = 0.63f,
                RequiresOneStaticRenderer = true,
            };

        private static readonly FarCandidateSpecification Grveas40Specification =
            new FarCandidateSpecification
            {
                BlockName = "GRVEAS40.RMB",
                RecordIndex = 603,
                Position = 16499410L,
                MapId = 1291010263,
                LayoutX = 5,
                LayoutZ = 6,
                Climate = "Temperate",
                Season = "Summer",
                WindowStyle = "Day",
                ManifestPath = Grveas40ManifestPath,
                SourceMeshPath = Grveas40SourceMeshPath,
                LodMeshPath = Grveas40FarLodMeshPath,
                RuntimeMeshPath = Grveas40RuntimeMeshPath,
                ExistingEntryCount = 63,
                SourceVertices = 5529,
                SourceTriangles = 1843,
                SourceSubmeshes = 15,
                SourceMaterialSlots = 15,
                LodVertices = 3429,
                LodTriangles = 1143,
                LodSubmeshes = 1,
                MinimumSilhouetteIou = 0.98,
                MaximumTriangleRatio = 0.63f,
                RequiresOneStaticRenderer = true,
            };

        private static readonly FarCandidateSpecification Grveam04Specification =
            new FarCandidateSpecification
            {
                BlockName = "GRVEAM04.RMB",
                RecordIndex = 49,
                Position = 1361521L,
                MapId = 1291010263,
                LayoutX = 5,
                LayoutZ = 6,
                Climate = "Temperate",
                Season = "Summer",
                WindowStyle = "Day",
                ManifestPath = Grveam04ManifestPath,
                SourceMeshPath = Grveam04SourceMeshPath,
                LodMeshPath = Grveam04FarLodMeshPath,
                RuntimeMeshPath = Grveam04RuntimeMeshPath,
                ExistingEntryCount = 64,
                SourceVertices = 5400,
                SourceTriangles = 1800,
                SourceSubmeshes = 12,
                SourceMaterialSlots = 12,
                LodVertices = 3345,
                LodTriangles = 1115,
                LodSubmeshes = 1,
                MinimumSilhouetteIou = 0.98,
                MaximumTriangleRatio = 0.62f,
                RequiresOneStaticRenderer = true,
            };

        private static readonly FarCandidateSpecification Grveam31Specification =
            new FarCandidateSpecification
            {
                BlockName = "GRVEAM31.RMB",
                RecordIndex = 240,
                Position = 5458292L,
                MapId = 1291010263,
                LayoutX = 5,
                LayoutZ = 6,
                Climate = "Temperate",
                Season = "Summer",
                WindowStyle = "Day",
                ManifestPath = Grveam31ManifestPath,
                SourceMeshPath = Grveam31SourceMeshPath,
                LodMeshPath = Grveam31FarLodMeshPath,
                RuntimeMeshPath = Grveam31RuntimeMeshPath,
                ExistingEntryCount = 65,
                SourceVertices = 3390,
                SourceTriangles = 1130,
                SourceSubmeshes = 10,
                SourceMaterialSlots = 10,
                LodVertices = 2373,
                LodTriangles = 791,
                LodSubmeshes = 1,
                MinimumSilhouetteIou = 0.98,
                MaximumTriangleRatio = 0.70f,
                RequiresOneStaticRenderer = true,
            };

        private static readonly FarCandidateSpecification Grveam34Specification =
            new FarCandidateSpecification
            {
                BlockName = "GRVEAM34.RMB",
                RecordIndex = 246,
                Position = 5490233L,
                MapId = 1291010263,
                LayoutX = 5,
                LayoutZ = 6,
                Climate = "Temperate",
                Season = "Summer",
                WindowStyle = "Day",
                ManifestPath = Grveam34ManifestPath,
                SourceMeshPath = Grveam34SourceMeshPath,
                LodMeshPath = Grveam34FarLodMeshPath,
                RuntimeMeshPath = Grveam34RuntimeMeshPath,
                ExistingEntryCount = 66,
                SourceVertices = 3210,
                SourceTriangles = 1070,
                SourceSubmeshes = 13,
                SourceMaterialSlots = 13,
                LodVertices = 1992,
                LodTriangles = 664,
                LodSubmeshes = 1,
                MinimumSilhouetteIou = 0.98,
                MaximumTriangleRatio = 0.62f,
                RequiresOneStaticRenderer = true,
            };

        private static readonly FarCandidateSpecification Grveam22Specification =
            new FarCandidateSpecification
            {
                BlockName = "GRVEAM22.RMB",
                RecordIndex = 327,
                Position = 7194873L,
                MapId = 1291010263,
                LayoutX = 5,
                LayoutZ = 6,
                Climate = "Temperate",
                Season = "Summer",
                WindowStyle = "Day",
                ManifestPath = Grveam22ManifestPath,
                SourceMeshPath = Grveam22SourceMeshPath,
                LodMeshPath = Grveam22FarLodMeshPath,
                RuntimeMeshPath = Grveam22RuntimeMeshPath,
                ExistingEntryCount = 67,
                SourceVertices = 2646,
                SourceTriangles = 882,
                SourceSubmeshes = 9,
                SourceMaterialSlots = 9,
                LodVertices = 2118,
                LodTriangles = 706,
                LodSubmeshes = 1,
                MinimumSilhouetteIou = 0.98,
                MaximumTriangleRatio = 0.80f,
                RequiresOneStaticRenderer = true,
            };

        [MenuItem("Daggerfall Tools/Portable Runtime V2/Experiments/Build Exact-Source Offline FAR Catalog Candidates")]
        public static void BuildOrValidateFromMenu()
        {
            Debug.Log(BuildOrValidate());
        }

        public static string BuildOrValidate()
        {
            PortableRuntimeV2ExteriorFarLodCatalog existing =
                AssetDatabase.LoadAssetAtPath<PortableRuntimeV2ExteriorFarLodCatalog>(RuntimeCatalogPath);
            if (existing != null)
            {
                if (!existing.Validate(out string existingError))
                    throw new InvalidDataException("Existing FAR runtime catalog is invalid: " + existingError);
                if (HasEntry(existing, "GRVEAL27.RMB", 625, 16748083L) &&
                    HasEntry(existing, "CUSTAA05.RMB", 60, 1759801L) &&
                    HasEntry(existing, "GRVEAM11.RMB", 9, 96432L) &&
                    HasEntry(existing, "GRVEAL00.RMB", 21, 405689L) &&
                    HasEntry(existing, "GRVEAL02.RMB", 23, 432726L) &&
                    HasEntry(existing, "GRVEAL03.RMB", 24, 444724L) &&
                    HasEntry(existing, "GRVEAL04.RMB", 27, 478789L) &&
                    HasEntry(existing, "RUINAA26.RMB", 875, 24376546L) &&
                    HasEntry(existing, "RUINAA24.RMB", 896, 24860039L) &&
                    HasEntry(existing, "GRVEAS04.RMB", 756, 20135612L) &&
                    HasEntry(existing, "CASTAA19.RMB", 322, 7143898L) &&
                    HasEntry(existing, "RUINAA00.RMB", 544, 14413064L) &&
                    HasEntry(existing, "RUINAA25.RMB", 898, 24939636L) &&
                    HasEntry(existing, "CASTAA15.RMB", 318, 7111671L) &&
                    HasEntry(existing, "GRVEAS25.RMB", 1257, 32036778L) &&
                    HasEntry(existing, "GRVEAS20.RMB", 1252, 31988965L) &&
                    HasEntry(existing, "GRVEAS22.RMB", 1254, 32008838L) &&
                    HasEntry(existing, "CASTAA32.RMB", 262, 5614104L) &&
                    HasEntry(existing, "GRVEAS21.RMB", 1253, 31998179L) &&
                    HasEntry(existing, "GRVEAS31.RMB", 1263, 32096228L) &&
                    HasEntry(existing, "GRVEAS37.RMB", 1268, 32145184L) &&
                    HasEntry(existing, "GRVEAS07.RMB", 1171, 29595637L) &&
                    HasEntry(existing, "GRVEAS32.RMB", 1264, 32105299L) &&
                    HasEntry(existing, "GRVEAS23.RMB", 1255, 32017358L) &&
                    HasEntry(existing, "GRVEAS26.RMB", 1258, 32046719L) &&
                    HasEntry(existing, "GRVEAS12.RMB", 1244, 31827377L) &&
                    HasEntry(existing, "GRVEAS42.RMB", 605, 16519926L) &&
                    HasEntry(existing, "GRVEAS24.RMB", 1256, 32027124L) &&
                    HasEntry(existing, "GRVEAS17.RMB", 1249, 31956994L) &&
                    HasEntry(existing, "GRVEAS16.RMB", 1248, 31946998L) &&
                    HasEntry(existing, "CASTAA24.RMB", 253, 5550023L) &&
                    HasEntry(existing, "GRVEAS08.RMB", 1240, 31778387L) &&
                    HasEntry(existing, "GRVEAS39.RMB", 753, 20077376L) &&
                    HasEntry(existing, "GRVEAS28.RMB", 1260, 32065423L) &&
                    HasEntry(existing, "GRVEAS13.RMB", 1210, 30948412L) &&
                    HasEntry(existing, "GRVEAS03.RMB", 1179, 29950918L) &&
                    HasEntry(existing, "GRVEAS30.RMB", 1262, 32087215L) &&
                    HasEntry(existing, "CASTAA13.RMB", 316, 7095524L) &&
                    HasEntry(existing, "GRVEAS18.RMB", 1250, 31968612L) &&
                    HasEntry(existing, "GRVEAS11.RMB", 1216, 31090735L) &&
                    HasEntry(existing, "GRVEAS10.RMB", 1242, 31799172L) &&
                    HasEntry(existing, "GRVEAS06.RMB", 57, 1664666L) &&
                    HasEntry(existing, "GRVEAS15.RMB", 1223, 31426666L) &&
                    HasEntry(existing, "GRVEAS14.RMB", 1246, 31929672L) &&
                    HasEntry(existing, "GRVEAS35.RMB", 1267, 32134220L) &&
                    HasEntry(existing, "GRVEAS29.RMB", 1261, 32077297L) &&
                    HasEntry(existing, "GRVEAM06.RMB", 227, 5296044L) &&
                    HasEntry(existing, "GRVEAS38.RMB", 602, 16488312L) &&
                    HasEntry(existing, "GRVEAS02.RMB", 1236, 31689989L) &&
                    HasEntry(existing, "GRVEAS01.RMB", 147, 4239892L) &&
                    HasEntry(existing, "GRVEAS00.RMB", 1189, 30284897L) &&
                    HasEntry(existing, "GRVEAL15.RMB", 612, 16628794L) &&
                    HasEntry(existing, "GRVEAL18.RMB", 615, 16661179L) &&
                    HasEntry(existing, "GRVEAS36.RMB", 59, 1749732L) &&
                    HasEntry(existing, "GRVEAS33.RMB", 1265, 32115973L) &&
                    HasEntry(existing, "GRVEAS34.RMB", 1266, 32125339L) &&
                    HasEntry(existing, "GRVEAL14.RMB", 611, 16618279L) &&
                    HasEntry(existing, "GRVEAL36.RMB", 634, 16833193L) &&
                    HasEntry(existing, "GRVEAL25.RMB", 623, 16728746L) &&
                    HasEntry(existing, "GRVEAS27.RMB", 1259, 32056313L) &&
                    HasEntry(existing, "GRVEAM19.RMB", 398, 9084719L) &&
                    HasEntry(existing, "GRVEAL24.RMB", 621, 16718580L) &&
                    HasEntry(existing, "GRVEAM17.RMB", 244, 5468899L) &&
                    HasEntry(existing, "GRVEAS40.RMB", 603, 16499410L) &&
                    HasEntry(existing, "GRVEAM04.RMB", 49, 1361521L) &&
                    HasEntry(existing, "GRVEAM31.RMB", 240, 5458292L) &&
                    HasEntry(existing, "GRVEAM34.RMB", 246, 5490233L) &&
                    HasEntry(existing, "GRVEAM22.RMB", 327, 7194873L))
                    return FormatSummary(existing, "already-built candidate validated");

                if (EditorApplication.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode ||
                    EditorApplication.isCompiling || EditorApplication.isUpdating)
                    throw new InvalidOperationException("FAR catalog construction requires an idle stopped Editor.");

                if (!HasEntry(existing, "CUSTAA05.RMB", 60, 1759801L))
                {
                    AppendCusta05Candidate(existing);
                    existing = AssetDatabase.LoadAssetAtPath<PortableRuntimeV2ExteriorFarLodCatalog>(RuntimeCatalogPath);
                }
                if (!HasEntry(existing, "GRVEAM11.RMB", 9, 96432L))
                {
                    AppendGrveam11Candidate(existing);
                    existing = AssetDatabase.LoadAssetAtPath<PortableRuntimeV2ExteriorFarLodCatalog>(RuntimeCatalogPath);
                }
                if (!HasEntry(existing, "GRVEAL00.RMB", 21, 405689L))
                {
                    AppendGrveal00Candidate(existing);
                    existing = AssetDatabase.LoadAssetAtPath<PortableRuntimeV2ExteriorFarLodCatalog>(RuntimeCatalogPath);
                }
                if (!HasEntry(existing, "GRVEAL02.RMB", 23, 432726L))
                {
                    AppendGrveal02Candidate(existing);
                    existing = AssetDatabase.LoadAssetAtPath<PortableRuntimeV2ExteriorFarLodCatalog>(RuntimeCatalogPath);
                }
                if (!HasEntry(existing, "GRVEAL03.RMB", 24, 444724L))
                {
                    AppendGrveal03Candidate(existing);
                    existing = AssetDatabase.LoadAssetAtPath<PortableRuntimeV2ExteriorFarLodCatalog>(RuntimeCatalogPath);
                }
                if (!HasEntry(existing, "GRVEAL04.RMB", 27, 478789L))
                {
                    AppendGrveal04Candidate(existing);
                    existing = AssetDatabase.LoadAssetAtPath<PortableRuntimeV2ExteriorFarLodCatalog>(RuntimeCatalogPath);
                }
                if (!HasEntry(existing, "RUINAA26.RMB", 875, 24376546L))
                {
                    AppendRuinaa26Candidate(existing);
                    existing = AssetDatabase.LoadAssetAtPath<PortableRuntimeV2ExteriorFarLodCatalog>(RuntimeCatalogPath);
                }
                if (!HasEntry(existing, "RUINAA24.RMB", 896, 24860039L))
                {
                    AppendRuinaa24Candidate(existing);
                    existing = AssetDatabase.LoadAssetAtPath<PortableRuntimeV2ExteriorFarLodCatalog>(RuntimeCatalogPath);
                }
                if (!HasEntry(existing, "GRVEAS04.RMB", 756, 20135612L))
                    return AppendGrveas04Candidate(existing);
                if (!HasEntry(existing, "CASTAA19.RMB", 322, 7143898L))
                    return AppendCastaa19Candidate(existing);
                if (!HasEntry(existing, "RUINAA00.RMB", 544, 14413064L))
                    return AppendRuinaa00Candidate(existing);
                if (!HasEntry(existing, "RUINAA25.RMB", 898, 24939636L))
                    return AppendRuinaa25Candidate(existing);
                if (!HasEntry(existing, "CASTAA15.RMB", 318, 7111671L))
                    return AppendCastaa15Candidate(existing);
                if (!HasEntry(existing, "GRVEAS25.RMB", 1257, 32036778L))
                    return AppendGrveas25Candidate(existing);
                if (!HasEntry(existing, "GRVEAS20.RMB", 1252, 31988965L))
                    return AppendGrveas20Candidate(existing);
                if (!HasEntry(existing, "GRVEAS22.RMB", 1254, 32008838L))
                    return AppendGrveas22Candidate(existing);
                if (!HasEntry(existing, "CASTAA32.RMB", 262, 5614104L))
                    return AppendCastaa32Candidate(existing);
                if (!HasEntry(existing, "GRVEAS21.RMB", 1253, 31998179L))
                    return AppendGrveas21Candidate(existing);
                if (!HasEntry(existing, "GRVEAS31.RMB", 1263, 32096228L))
                    return AppendGrveas31Candidate(existing);
                if (!HasEntry(existing, "GRVEAS37.RMB", 1268, 32145184L))
                    return AppendGrveas37Candidate(existing);
                if (!HasEntry(existing, "GRVEAS07.RMB", 1171, 29595637L))
                    return AppendGrveas07Candidate(existing);
                if (!HasEntry(existing, "GRVEAS32.RMB", 1264, 32105299L))
                    return AppendGrveas32Candidate(existing);
                if (!HasEntry(existing, "GRVEAS23.RMB", 1255, 32017358L))
                    return AppendGrveas23Candidate(existing);
                if (!HasEntry(existing, "GRVEAS26.RMB", 1258, 32046719L))
                    return AppendGrveas26Candidate(existing);
                if (!HasEntry(existing, "GRVEAS12.RMB", 1244, 31827377L))
                    return AppendGrveas12Candidate(existing);
                if (!HasEntry(existing, "GRVEAS42.RMB", 605, 16519926L))
                    return AppendGrveas42Candidate(existing);
                if (!HasEntry(existing, "GRVEAS24.RMB", 1256, 32027124L))
                    return AppendGrveas24Candidate(existing);
                if (!HasEntry(existing, "GRVEAS17.RMB", 1249, 31956994L))
                    return AppendGrveas17Candidate(existing);
                if (!HasEntry(existing, "GRVEAS16.RMB", 1248, 31946998L))
                    return AppendGrveas16Candidate(existing);
                if (!HasEntry(existing, "CASTAA24.RMB", 253, 5550023L))
                    return AppendCastaa24Candidate(existing);
                if (!HasEntry(existing, "GRVEAS08.RMB", 1240, 31778387L))
                    return AppendGrveas08Candidate(existing);
                if (!HasEntry(existing, "GRVEAS39.RMB", 753, 20077376L))
                    return AppendGrveas39Candidate(existing);
                if (!HasEntry(existing, "GRVEAS28.RMB", 1260, 32065423L))
                    return AppendGrveas28Candidate(existing);
                if (!HasEntry(existing, "GRVEAS13.RMB", 1210, 30948412L))
                    return AppendGrveas13Candidate(existing);
                if (!HasEntry(existing, "GRVEAS03.RMB", 1179, 29950918L))
                    return AppendGrveas03Candidate(existing);
                if (!HasEntry(existing, "GRVEAS30.RMB", 1262, 32087215L))
                    return AppendGrveas30Candidate(existing);
                if (!HasEntry(existing, "CASTAA13.RMB", 316, 7095524L))
                    return AppendCastaa13Candidate(existing);
                if (!HasEntry(existing, "GRVEAS18.RMB", 1250, 31968612L))
                    return AppendGrveas18Candidate(existing);
                if (!HasEntry(existing, "GRVEAS11.RMB", 1216, 31090735L))
                    return AppendGrveas11Candidate(existing);
                if (!HasEntry(existing, "GRVEAS10.RMB", 1242, 31799172L))
                    return AppendGrveas10Candidate(existing);
                if (!HasEntry(existing, "GRVEAS06.RMB", 57, 1664666L))
                    return AppendGrveas06Candidate(existing);
                if (!HasEntry(existing, "GRVEAS15.RMB", 1223, 31426666L))
                    return AppendGrveas15Candidate(existing);
                if (!HasEntry(existing, "GRVEAS14.RMB", 1246, 31929672L))
                    return AppendGrveas14Candidate(existing);
                if (!HasEntry(existing, "GRVEAS35.RMB", 1267, 32134220L))
                    return AppendGrveas35Candidate(existing);
                if (!HasEntry(existing, "GRVEAS29.RMB", 1261, 32077297L))
                    return AppendGrveas29Candidate(existing);
                if (!HasEntry(existing, "GRVEAM06.RMB", 227, 5296044L))
                    return AppendGrveam06Candidate(existing);
                if (!HasEntry(existing, "GRVEAS38.RMB", 602, 16488312L))
                    return AppendGrveas38Candidate(existing);
                if (!HasEntry(existing, "GRVEAS02.RMB", 1236, 31689989L))
                    return AppendGrveas02Candidate(existing);
                if (!HasEntry(existing, "GRVEAS01.RMB", 147, 4239892L))
                    return AppendGrveas01Candidate(existing);
                if (!HasEntry(existing, "GRVEAS00.RMB", 1189, 30284897L))
                    return AppendGrveas00Candidate(existing);
                if (!HasEntry(existing, "GRVEAL15.RMB", 612, 16628794L))
                    return AppendGrveal15Candidate(existing);
                if (!HasEntry(existing, "GRVEAL18.RMB", 615, 16661179L))
                    return AppendGrveal18Candidate(existing);
                if (!HasEntry(existing, "GRVEAS36.RMB", 59, 1749732L))
                    return AppendGrveas36Candidate(existing);
                if (!HasEntry(existing, "GRVEAS33.RMB", 1265, 32115973L))
                    return AppendGrveas33Candidate(existing);
                if (!HasEntry(existing, "GRVEAS34.RMB", 1266, 32125339L))
                    return AppendGrveas34Candidate(existing);
                if (!HasEntry(existing, "GRVEAL14.RMB", 611, 16618279L))
                    return AppendGrveal14Candidate(existing);
                if (!HasEntry(existing, "GRVEAL36.RMB", 634, 16833193L))
                    return AppendGrveal36Candidate(existing);
                if (!HasEntry(existing, "GRVEAL25.RMB", 623, 16728746L))
                    return AppendGrveal25Candidate(existing);
                if (!HasEntry(existing, "GRVEAS27.RMB", 1259, 32056313L))
                    return AppendGrveas27Candidate(existing);
                if (!HasEntry(existing, "GRVEAM19.RMB", 398, 9084719L))
                    return AppendGrveam19Candidate(existing);
                if (!HasEntry(existing, "GRVEAL24.RMB", 621, 16718580L))
                    return AppendGrveal24Candidate(existing);
                if (!HasEntry(existing, "GRVEAM17.RMB", 244, 5468899L))
                    return AppendGrveam17Candidate(existing);
                if (!HasEntry(existing, "GRVEAS40.RMB", 603, 16499410L))
                    return AppendGrveas40Candidate(existing);
                if (!HasEntry(existing, "GRVEAM04.RMB", 49, 1361521L))
                    return AppendGrveam04Candidate(existing);
                if (!HasEntry(existing, "GRVEAM31.RMB", 240, 5458292L))
                    return AppendGrveam31Candidate(existing);
                if (!HasEntry(existing, "GRVEAM34.RMB", 246, 5490233L))
                    return AppendGrveam34Candidate(existing);
                if (!HasEntry(existing, "GRVEAM22.RMB", 327, 7194873L))
                    return AppendGrveam22Candidate(existing);
                return FormatSummary(existing, "already-built candidate validated");
            }
            if (EditorApplication.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode ||
                EditorApplication.isCompiling || EditorApplication.isUpdating)
                throw new InvalidOperationException("FAR catalog construction requires an idle stopped Editor.");

            if (File.Exists(AbsoluteAssetPath(RuntimeCatalogPath)) ||
                File.Exists(AbsoluteAssetPath(RuntimeMeshPath)))
                throw new InvalidOperationException("Refusing to overwrite an existing exact-source FAR candidate asset.");

            DaggerfallUnity dfUnity = DaggerfallUnity.Instance;
            if (dfUnity == null || !dfUnity.IsReady)
                throw new InvalidOperationException("DaggerfallUnity must be ready in the Editor startup scene.");
            dfUnity.EditorUpdate();
            if (!dfUnity.IsPathValidated || dfUnity.ContentReader == null ||
                dfUnity.ContentReader.BlockFileReader == null)
                throw new InvalidOperationException("The validated Arena2 block reader is unavailable.");

            CandidateManifest manifest = ReadManifest();
            DFBlock block;
            if (!RMBLayout.GetBlockData(manifest.sourceBlock, out block) ||
                block.Name != manifest.sourceBlock || block.Index != manifest.sourceBsaRecordIndex ||
                block.Position != manifest.sourceBsaPosition)
                throw new InvalidDataException("GRVEAL27 BSA identity no longer matches the retained candidate manifest.");

            Mesh sourceSnapshot = AssetDatabase.LoadAssetAtPath<Mesh>(CandidateSourceMeshPath);
            Mesh candidateLod = AssetDatabase.LoadAssetAtPath<Mesh>(CandidateFarLodMeshPath);
            string metricsError = null;
            if (sourceSnapshot == null || candidateLod == null ||
                !ValidateCandidateMetrics(manifest, sourceSnapshot, candidateLod, out metricsError))
                throw new InvalidDataException("Retained GRVEAL27 FAR candidate is invalid: " + metricsError);

            Scene previewScene = EditorSceneManager.NewPreviewScene();
            GameObject sourceRoot = null;
            bool folderCreated = false;
            bool meshCopied = false;
            bool catalogCreated = false;
            PortableRuntimeV2ExteriorFarLodCatalog catalog = null;
            bool completed = false;
            try
            {
                sourceRoot = BuildPreviewSource(manifest, ref block);
                SceneManager.MoveGameObjectToScene(sourceRoot, previewScene);
                sourceRoot.hideFlags = HideFlags.HideAndDontSave;
                MeshFilter sourceFilter = FindCombinedModelsFilter(sourceRoot);
                MeshRenderer sourceRenderer = sourceFilter == null ? null : sourceFilter.GetComponent<MeshRenderer>();
                DaggerfallMesh identity = sourceFilter == null ? null : sourceFilter.GetComponent<DaggerfallMesh>();
                Mesh runtimeSourceMesh = sourceFilter == null ? null : sourceFilter.sharedMesh;
                if (sourceFilter == null || sourceRenderer == null || identity == null || runtimeSourceMesh == null)
                    throw new InvalidDataException("The stock RMB layout did not create its expected CombinedModels source.");

                if (runtimeSourceMesh.vertexCount != manifest.originalVertices ||
                    runtimeSourceMesh.subMeshCount != manifest.originalSubmeshes ||
                    sourceRenderer.sharedMaterials.Length != manifest.originalMaterialSlots ||
                    !SameBounds(runtimeSourceMesh.bounds, sourceSnapshot.bounds))
                    throw new InvalidDataException("Reconstructed GRVEAL27 source structure differs from the retained offline snapshot.");

                if (!PortableRuntimeV2ExteriorFarLodMeshFingerprint.TryCompute(
                    runtimeSourceMesh, out string runtimeFingerprint, out string fingerprintError) ||
                    !PortableRuntimeV2ExteriorFarLodMeshFingerprint.TryCompute(
                    sourceSnapshot, out string snapshotFingerprint, out fingerprintError) ||
                    !string.Equals(runtimeFingerprint, snapshotFingerprint, StringComparison.Ordinal))
                    throw new InvalidDataException("Reconstructed source geometry fingerprint does not match the retained snapshot: " + fingerprintError);

                int[] defaultTextureKeys = identity.GetDefaultTextures();
                Material[] sourceMaterials = sourceRenderer.sharedMaterials;
                if (defaultTextureKeys == null || defaultTextureKeys.Length != sourceMaterials.Length)
                    throw new InvalidDataException("GRVEAL27 source texture keys do not match its material slots.");
                string[] materialNames = new string[sourceMaterials.Length];
                bool[] materialHasColor = new bool[sourceMaterials.Length];
                Color[] materialColors = new Color[sourceMaterials.Length];
                for (int i = 0; i < sourceMaterials.Length; i++)
                {
                    Material material = sourceMaterials[i];
                    if (material == null)
                        throw new InvalidDataException("GRVEAL27 contains a missing source material at slot " + i + ".");
                    materialNames[i] = material.name;
                    materialHasColor[i] = material.HasProperty("_Color");
                    materialColors[i] = materialHasColor[i] ? material.GetColor("_Color") : Color.white;
                }

                string meshFolderGuid = AssetDatabase.CreateFolder("Assets/Resources/PortableRuntimeV2", "UniversalRmbFar");
                if (string.IsNullOrEmpty(meshFolderGuid) || !AssetDatabase.IsValidFolder(RuntimeFolder))
                    throw new IOException("Could not create the isolated FAR runtime Resources folder.");
                folderCreated = true;
                if (!AssetDatabase.CopyAsset(CandidateFarLodMeshPath, RuntimeMeshPath))
                    throw new IOException("Could not copy the exact-source FAR LOD into Resources.");
                meshCopied = true;
                Mesh runtimeLod = AssetDatabase.LoadAssetAtPath<Mesh>(RuntimeMeshPath);
                if (runtimeLod == null || !SameBounds(runtimeLod.bounds, runtimeSourceMesh.bounds))
                    throw new InvalidDataException("The Resources FAR mesh failed its post-import bounds check.");

                string lodGuid = AssetDatabase.AssetPathToGUID(RuntimeMeshPath);
                string lodDependencyHash = AssetDatabase.GetAssetDependencyHash(RuntimeMeshPath).ToString();
                catalog = ScriptableObject.CreateInstance<PortableRuntimeV2ExteriorFarLodCatalog>();
                catalog.name = "PortableRuntimeV2ExteriorFarLodCatalog";
                catalog.ConfigureForBuild(
                    PortableRuntimeV2ExteriorFarLodCatalog.ExpectedCatalogId,
                    new[]
                    {
                        new PortableRuntimeV2ExteriorFarLodCatalog.Entry(
                            manifest.sourceBlock,
                            block.Index,
                            block.Position,
                            identity.Climate,
                            identity.Season,
                            identity.WindowStyle,
                            QualitySettings.activeColorSpace,
                            runtimeFingerprint,
                            runtimeSourceMesh.vertexCount,
                            manifest.originalTriangles,
                            runtimeSourceMesh.subMeshCount,
                            runtimeSourceMesh.bounds,
                            defaultTextureKeys,
                            materialNames,
                            materialHasColor,
                            materialColors,
                            runtimeLod,
                            runtimeLod.vertexCount,
                            manifest.lodTriangles,
                            runtimeLod.subMeshCount,
                            runtimeLod.bounds,
                            lodGuid,
                            lodDependencyHash),
                    });
                if (!catalog.Validate(out string validationError))
                    throw new InvalidDataException("New FAR catalog failed in-memory validation: " + validationError);

                AssetDatabase.CreateAsset(catalog, RuntimeCatalogPath);
                catalogCreated = true;
                catalog = null;
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                PortableRuntimeV2ExteriorFarLodCatalog imported =
                    AssetDatabase.LoadAssetAtPath<PortableRuntimeV2ExteriorFarLodCatalog>(RuntimeCatalogPath);
                if (imported == null || !imported.Validate(out validationError) ||
                    imported.Entries.Length != 1 || imported.Entries[0].FarLodMesh != runtimeLod)
                    throw new InvalidDataException("Persisted FAR catalog failed exact Resources read-back validation: " + validationError);

                AppendCusta05Candidate(imported);
                completed = true;
                PortableRuntimeV2ExteriorFarLodCatalog completedCatalog =
                    AssetDatabase.LoadAssetAtPath<PortableRuntimeV2ExteriorFarLodCatalog>(RuntimeCatalogPath);
                if (!HasEntry(completedCatalog, "GRVEAL00.RMB", 21, 405689L))
                {
                    AppendGrveal00Candidate(completedCatalog);
                    completedCatalog = AssetDatabase.LoadAssetAtPath<PortableRuntimeV2ExteriorFarLodCatalog>(RuntimeCatalogPath);
                }
                if (!HasEntry(completedCatalog, "GRVEAL02.RMB", 23, 432726L))
                {
                    AppendGrveal02Candidate(completedCatalog);
                    completedCatalog =
                        AssetDatabase.LoadAssetAtPath<PortableRuntimeV2ExteriorFarLodCatalog>(RuntimeCatalogPath);
                }
                return AppendMissingGenericCandidatesOrSummarize(completedCatalog);
            }
            finally
            {
                if (catalog != null)
                    UnityEngine.Object.DestroyImmediate(catalog);
                if (sourceRoot != null)
                    UnityEngine.Object.DestroyImmediate(sourceRoot);
                EditorSceneManager.ClosePreviewScene(previewScene);
                if (!completed)
                {
                    if (catalogCreated)
                        AssetDatabase.DeleteAsset(RuntimeCatalogPath);
                    if (meshCopied)
                        AssetDatabase.DeleteAsset(RuntimeMeshPath);
                    if (folderCreated && AssetDatabase.IsValidFolder(RuntimeFolder))
                        AssetDatabase.DeleteAsset(RuntimeFolder);
                    AssetDatabase.SaveAssets();
                }
            }
        }

        private static CandidateManifest ReadManifest()
        {
            if (!File.Exists(AbsoluteAssetPath(ManifestPath)))
                throw new FileNotFoundException("Retained GRVEAL27 offline candidate manifest is missing.", ManifestPath);
            CandidateManifest manifest = JsonUtility.FromJson<CandidateManifest>(
                File.ReadAllText(AbsoluteAssetPath(ManifestPath)));
            if (manifest == null || manifest.sourceBlock != "GRVEAL27.RMB" ||
                manifest.sourceBsaRecordIndex != 625 || manifest.sourceBsaPosition != 16748083L ||
                manifest.mapId != 1291010263 || manifest.layoutX != 2 || manifest.layoutZ != 2 ||
                manifest.sourceClimate != "Temperate" || manifest.sourceSeason != "Summer" ||
                manifest.sourceWindowStyle != "Day" || manifest.sourceMeshAsset != CandidateSourceMeshPath ||
                manifest.lodMeshAsset != CandidateFarLodMeshPath)
                throw new InvalidDataException("Retained GRVEAL27 candidate manifest does not match the pinned source contract.");
            return manifest;
        }

        private static string AppendCusta05Candidate(PortableRuntimeV2ExteriorFarLodCatalog catalog)
        {
            if (HasEntry(catalog, "CUSTAA05.RMB", 60, 1759801L))
                return FormatSummary(catalog, "already-built candidate validated");

            if (catalog == null || catalog.Entries == null || catalog.Entries.Length != 1 ||
                !HasEntry(catalog, "GRVEAL27.RMB", 625, 16748083L))
                throw new InvalidOperationException("Refusing to extend an unknown FAR catalog composition.");
            if (EditorApplication.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode ||
                EditorApplication.isCompiling || EditorApplication.isUpdating)
                throw new InvalidOperationException("FAR catalog extension requires an idle stopped Editor.");
            if (!AssetDatabase.IsValidFolder(RuntimeFolder) ||
                File.Exists(AbsoluteAssetPath(Custa05RuntimeMeshPath)))
                throw new InvalidOperationException("CUSTAA05 Resources path is missing or already contains an unowned asset.");

            DaggerfallUnity dfUnity = DaggerfallUnity.Instance;
            if (dfUnity == null || !dfUnity.IsReady)
                throw new InvalidOperationException("DaggerfallUnity must be ready in the Editor startup scene.");
            dfUnity.EditorUpdate();
            if (!dfUnity.IsPathValidated || dfUnity.ContentReader == null ||
                dfUnity.ContentReader.BlockFileReader == null)
                throw new InvalidOperationException("The validated Arena2 block reader is unavailable.");

            CandidateManifest manifest = ReadCusta05Manifest();
            DFBlock block;
            if (!RMBLayout.GetBlockData(manifest.sourceBlock, out block) ||
                block.Name != manifest.sourceBlock || block.Index != manifest.sourceBsaRecordIndex ||
                block.Position != manifest.sourceBsaPosition)
                throw new InvalidDataException("CUSTAA05 BSA identity no longer matches the retained candidate manifest.");

            Mesh sourceSnapshot = AssetDatabase.LoadAssetAtPath<Mesh>(Custa05SourceMeshPath);
            Mesh candidateLod = AssetDatabase.LoadAssetAtPath<Mesh>(Custa05FarLodMeshPath);
            string metricsError = null;
            if (sourceSnapshot == null || candidateLod == null ||
                !ValidateCusta05CandidateMetrics(manifest, sourceSnapshot, candidateLod, out metricsError))
                throw new InvalidDataException("Retained CUSTAA05 FAR candidate is invalid: " + metricsError);

            PortableRuntimeV2ExteriorFarLodCatalog.Entry[] originalEntries = catalog.Entries;
            Scene previewScene = EditorSceneManager.NewPreviewScene();
            GameObject sourceRoot = null;
            bool meshCopied = false;
            bool catalogChanged = false;
            bool completed = false;
            try
            {
                sourceRoot = BuildPreviewSource(manifest, ref block);
                SceneManager.MoveGameObjectToScene(sourceRoot, previewScene);
                sourceRoot.hideFlags = HideFlags.HideAndDontSave;
                MeshFilter sourceFilter = FindCombinedModelsFilter(sourceRoot);
                MeshRenderer sourceRenderer = sourceFilter == null ? null : sourceFilter.GetComponent<MeshRenderer>();
                DaggerfallMesh identity = sourceFilter == null ? null : sourceFilter.GetComponent<DaggerfallMesh>();
                Mesh runtimeSourceMesh = sourceFilter == null ? null : sourceFilter.sharedMesh;
                if (sourceFilter == null || sourceRenderer == null || identity == null || runtimeSourceMesh == null)
                    throw new InvalidDataException("CUSTAA05 RMB layout did not create its expected CombinedModels source.");
                if (runtimeSourceMesh.vertexCount != manifest.originalVertices ||
                    runtimeSourceMesh.subMeshCount != manifest.originalSubmeshes ||
                    sourceRenderer.sharedMaterials.Length != manifest.originalMaterialSlots ||
                    !SameBounds(runtimeSourceMesh.bounds, sourceSnapshot.bounds))
                    throw new InvalidDataException("Reconstructed CUSTAA05 source structure differs from its retained offline snapshot.");

                if (!PortableRuntimeV2ExteriorFarLodMeshFingerprint.TryCompute(
                    runtimeSourceMesh, out string runtimeFingerprint, out string fingerprintError) ||
                    !PortableRuntimeV2ExteriorFarLodMeshFingerprint.TryCompute(
                    sourceSnapshot, out string snapshotFingerprint, out fingerprintError) ||
                    !string.Equals(runtimeFingerprint, snapshotFingerprint, StringComparison.Ordinal))
                    throw new InvalidDataException("Reconstructed CUSTAA05 source geometry fingerprint does not match the retained snapshot: " + fingerprintError);

                int[] defaultTextureKeys = identity.GetDefaultTextures();
                Material[] sourceMaterials = sourceRenderer.sharedMaterials;
                if (defaultTextureKeys == null || defaultTextureKeys.Length != sourceMaterials.Length)
                    throw new InvalidDataException("CUSTAA05 source texture keys do not match its material slots.");
                string[] materialNames = new string[sourceMaterials.Length];
                bool[] materialHasColor = new bool[sourceMaterials.Length];
                Color[] materialColors = new Color[sourceMaterials.Length];
                for (int i = 0; i < sourceMaterials.Length; i++)
                {
                    Material material = sourceMaterials[i];
                    if (material == null)
                        throw new InvalidDataException("CUSTAA05 contains a missing source material at slot " + i + ".");
                    materialNames[i] = material.name;
                    materialHasColor[i] = material.HasProperty("_Color");
                    materialColors[i] = materialHasColor[i] ? material.GetColor("_Color") : Color.white;
                }

                if (!AssetDatabase.CopyAsset(Custa05FarLodMeshPath, Custa05RuntimeMeshPath))
                    throw new IOException("Could not copy the exact-source CUSTAA05 FAR LOD into Resources.");
                meshCopied = true;
                Mesh runtimeLod = AssetDatabase.LoadAssetAtPath<Mesh>(Custa05RuntimeMeshPath);
                if (runtimeLod == null || !SameBounds(runtimeLod.bounds, runtimeSourceMesh.bounds))
                    throw new InvalidDataException("The CUSTAA05 Resources FAR mesh failed its post-import bounds check.");

                string lodGuid = AssetDatabase.AssetPathToGUID(Custa05RuntimeMeshPath);
                string lodDependencyHash = AssetDatabase.GetAssetDependencyHash(Custa05RuntimeMeshPath).ToString();
                var entry = new PortableRuntimeV2ExteriorFarLodCatalog.Entry(
                    manifest.sourceBlock,
                    block.Index,
                    block.Position,
                    identity.Climate,
                    identity.Season,
                    identity.WindowStyle,
                    QualitySettings.activeColorSpace,
                    runtimeFingerprint,
                    runtimeSourceMesh.vertexCount,
                    manifest.originalTriangles,
                    runtimeSourceMesh.subMeshCount,
                    runtimeSourceMesh.bounds,
                    defaultTextureKeys,
                    materialNames,
                    materialHasColor,
                    materialColors,
                    runtimeLod,
                    runtimeLod.vertexCount,
                    manifest.lodTriangles,
                    runtimeLod.subMeshCount,
                    runtimeLod.bounds,
                    lodGuid,
                    lodDependencyHash);
                var mergedEntries = new PortableRuntimeV2ExteriorFarLodCatalog.Entry[originalEntries.Length + 1];
                Array.Copy(originalEntries, mergedEntries, originalEntries.Length);
                mergedEntries[mergedEntries.Length - 1] = entry;
                catalog.ConfigureForBuild(PortableRuntimeV2ExteriorFarLodCatalog.ExpectedCatalogId, mergedEntries);
                catalogChanged = true;
                EditorUtility.SetDirty(catalog);
                if (!catalog.Validate(out string validationError))
                    throw new InvalidDataException("Extended FAR catalog failed in-memory validation: " + validationError);

                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                PortableRuntimeV2ExteriorFarLodCatalog imported =
                    AssetDatabase.LoadAssetAtPath<PortableRuntimeV2ExteriorFarLodCatalog>(RuntimeCatalogPath);
                if (imported == null || !imported.Validate(out validationError) || imported.Entries.Length != 2 ||
                    !HasEntry(imported, "GRVEAL27.RMB", 625, 16748083L) ||
                    !HasEntry(imported, "CUSTAA05.RMB", 60, 1759801L) ||
                    !ReferenceEquals(imported.Entries[1].FarLodMesh, runtimeLod))
                    throw new InvalidDataException("Persisted two-entry FAR catalog failed exact Resources read-back validation: " + validationError);

                completed = true;
                return AppendGrveam11Candidate(imported);
            }
            finally
            {
                if (sourceRoot != null)
                    UnityEngine.Object.DestroyImmediate(sourceRoot);
                EditorSceneManager.ClosePreviewScene(previewScene);
                if (!completed)
                {
                    if (catalogChanged)
                    {
                        catalog.ConfigureForBuild(PortableRuntimeV2ExteriorFarLodCatalog.ExpectedCatalogId, originalEntries);
                        EditorUtility.SetDirty(catalog);
                    }
                    if (meshCopied)
                        AssetDatabase.DeleteAsset(Custa05RuntimeMeshPath);
                    AssetDatabase.SaveAssets();
                }
            }
        }

        private static CandidateManifest ReadCusta05Manifest()
        {
            if (!File.Exists(AbsoluteAssetPath(Custa05ManifestPath)))
                throw new FileNotFoundException("Retained CUSTAA05 offline candidate manifest is missing.", Custa05ManifestPath);
            CandidateManifest manifest = JsonUtility.FromJson<CandidateManifest>(
                File.ReadAllText(AbsoluteAssetPath(Custa05ManifestPath)));
            if (manifest == null || manifest.sourceBlock != "CUSTAA05.RMB" ||
                manifest.sourceBsaRecordIndex != 60 || manifest.sourceBsaPosition != 1759801L ||
                manifest.mapId != 1291010263 || manifest.layoutX != 5 || manifest.layoutZ != 6 ||
                manifest.sourceClimate != "Temperate" || manifest.sourceSeason != "Summer" ||
                manifest.sourceWindowStyle != "Day" || manifest.sourceMeshAsset != Custa05SourceMeshPath ||
                manifest.lodMeshAsset != Custa05FarLodMeshPath)
                throw new InvalidDataException("Retained CUSTAA05 candidate manifest does not match the pinned source contract.");
            return manifest;
        }

        private static bool ValidateCusta05CandidateMetrics(
            CandidateManifest manifest,
            Mesh source,
            Mesh lod,
            out string error)
        {
            error = null;
            if (manifest.originalVertices != 10545 || manifest.originalTriangles != 3515 ||
                manifest.originalSubmeshes != 10 || manifest.originalMaterialSlots != 10 ||
                manifest.lodVertices != 6540 || manifest.lodTriangles != 2180 || manifest.lodSubmeshes != 1 ||
                !manifest.lodBoundsMatch || source.vertexCount != manifest.originalVertices ||
                source.subMeshCount != manifest.originalSubmeshes || lod.vertexCount != manifest.lodVertices ||
                lod.subMeshCount != manifest.lodSubmeshes || !lod.isReadable ||
                lod.bounds.center != source.bounds.center || lod.bounds.size != source.bounds.size ||
                lod.colors32 == null || lod.colors32.Length != lod.vertexCount ||
                manifest.lodSilhouetteIou == null || manifest.lodSilhouetteIou.Length != 3 ||
                manifest.lodSilhouetteIou[0] < 0.99 || manifest.lodSilhouetteIou[1] < 0.99 ||
                manifest.lodSilhouetteIou[2] < 0.99)
            {
                error = "Pinned CUSTAA05 source/LOD counts, one-submesh reduction, color stream, bounds, or silhouette evidence failed.";
                return false;
            }

            long sourceTriangles = CountTriangles(source);
            long lodTriangles = CountTriangles(lod);
            if (sourceTriangles != manifest.originalTriangles || lodTriangles != manifest.lodTriangles ||
                lodTriangles >= sourceTriangles)
            {
                error = "CUSTAA05 triangle indices do not match retained measurements or fail to reduce geometry.";
                return false;
            }
            return true;
        }

        private static string AppendGrveam11Candidate(PortableRuntimeV2ExteriorFarLodCatalog catalog)
        {
            if (HasEntry(catalog, "GRVEAM11.RMB", 9, 96432L))
                return FormatSummary(catalog, "already-built candidate validated");

            if (catalog == null || catalog.Entries == null || catalog.Entries.Length != 2 ||
                !HasEntry(catalog, "GRVEAL27.RMB", 625, 16748083L) ||
                !HasEntry(catalog, "CUSTAA05.RMB", 60, 1759801L))
                throw new InvalidOperationException("Refusing to extend an unknown FAR catalog composition.");
            if (EditorApplication.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode ||
                EditorApplication.isCompiling || EditorApplication.isUpdating)
                throw new InvalidOperationException("FAR catalog extension requires an idle stopped Editor.");
            if (!AssetDatabase.IsValidFolder(RuntimeFolder) ||
                File.Exists(AbsoluteAssetPath(Grveam11RuntimeMeshPath)))
                throw new InvalidOperationException("GRVEAM11 Resources path is missing or already contains an unowned asset.");

            DaggerfallUnity dfUnity = DaggerfallUnity.Instance;
            if (dfUnity == null || !dfUnity.IsReady)
                throw new InvalidOperationException("DaggerfallUnity must be ready in the Editor startup scene.");
            dfUnity.EditorUpdate();
            if (!dfUnity.IsPathValidated || dfUnity.ContentReader == null ||
                dfUnity.ContentReader.BlockFileReader == null)
                throw new InvalidOperationException("The validated Arena2 block reader is unavailable.");

            CandidateManifest manifest = ReadGrveam11Manifest();
            DFBlock block;
            if (!RMBLayout.GetBlockData(manifest.sourceBlock, out block) ||
                block.Name != manifest.sourceBlock || block.Index != manifest.sourceBsaRecordIndex ||
                block.Position != manifest.sourceBsaPosition)
                throw new InvalidDataException("GRVEAM11 BSA identity no longer matches the retained candidate manifest.");

            Mesh sourceSnapshot = AssetDatabase.LoadAssetAtPath<Mesh>(Grveam11SourceMeshPath);
            Mesh candidateLod = AssetDatabase.LoadAssetAtPath<Mesh>(Grveam11FarLodMeshPath);
            string metricsError = null;
            if (sourceSnapshot == null || candidateLod == null ||
                !ValidateGrveam11CandidateMetrics(manifest, sourceSnapshot, candidateLod, out metricsError))
                throw new InvalidDataException("Retained GRVEAM11 FAR candidate is invalid: " + metricsError);

            PortableRuntimeV2ExteriorFarLodCatalog.Entry[] originalEntries = catalog.Entries;
            Scene previewScene = EditorSceneManager.NewPreviewScene();
            GameObject sourceRoot = null;
            bool meshCopied = false;
            bool catalogChanged = false;
            bool completed = false;
            try
            {
                sourceRoot = BuildPreviewSource(manifest, ref block);
                SceneManager.MoveGameObjectToScene(sourceRoot, previewScene);
                sourceRoot.hideFlags = HideFlags.HideAndDontSave;
                MeshFilter sourceFilter = FindCombinedModelsFilter(sourceRoot);
                MeshRenderer sourceRenderer = sourceFilter == null ? null : sourceFilter.GetComponent<MeshRenderer>();
                DaggerfallMesh identity = sourceFilter == null ? null : sourceFilter.GetComponent<DaggerfallMesh>();
                Mesh runtimeSourceMesh = sourceFilter == null ? null : sourceFilter.sharedMesh;
                if (sourceFilter == null || sourceRenderer == null || identity == null || runtimeSourceMesh == null)
                    throw new InvalidDataException("GRVEAM11 RMB layout did not create its expected CombinedModels source.");
                if (runtimeSourceMesh.vertexCount != manifest.originalVertices ||
                    runtimeSourceMesh.subMeshCount != manifest.originalSubmeshes ||
                    sourceRenderer.sharedMaterials.Length != manifest.originalMaterialSlots ||
                    !SameBounds(runtimeSourceMesh.bounds, sourceSnapshot.bounds))
                    throw new InvalidDataException("Reconstructed GRVEAM11 source structure differs from its retained offline snapshot.");

                if (!PortableRuntimeV2ExteriorFarLodMeshFingerprint.TryCompute(
                    runtimeSourceMesh, out string runtimeFingerprint, out string fingerprintError) ||
                    !PortableRuntimeV2ExteriorFarLodMeshFingerprint.TryCompute(
                    sourceSnapshot, out string snapshotFingerprint, out fingerprintError) ||
                    !string.Equals(runtimeFingerprint, snapshotFingerprint, StringComparison.Ordinal))
                    throw new InvalidDataException("Reconstructed GRVEAM11 source geometry fingerprint does not match the retained snapshot: " + fingerprintError);

                int[] defaultTextureKeys = identity.GetDefaultTextures();
                Material[] sourceMaterials = sourceRenderer.sharedMaterials;
                if (defaultTextureKeys == null || defaultTextureKeys.Length != sourceMaterials.Length)
                    throw new InvalidDataException("GRVEAM11 source texture keys do not match its material slots.");
                string[] materialNames = new string[sourceMaterials.Length];
                bool[] materialHasColor = new bool[sourceMaterials.Length];
                Color[] materialColors = new Color[sourceMaterials.Length];
                for (int i = 0; i < sourceMaterials.Length; i++)
                {
                    Material material = sourceMaterials[i];
                    if (material == null)
                        throw new InvalidDataException("GRVEAM11 contains a missing source material at slot " + i + ".");
                    materialNames[i] = material.name;
                    materialHasColor[i] = material.HasProperty("_Color");
                    materialColors[i] = materialHasColor[i] ? material.GetColor("_Color") : Color.white;
                }

                if (!AssetDatabase.CopyAsset(Grveam11FarLodMeshPath, Grveam11RuntimeMeshPath))
                    throw new IOException("Could not copy the exact-source GRVEAM11 FAR LOD into Resources.");
                meshCopied = true;
                Mesh runtimeLod = AssetDatabase.LoadAssetAtPath<Mesh>(Grveam11RuntimeMeshPath);
                if (runtimeLod == null || !SameBounds(runtimeLod.bounds, runtimeSourceMesh.bounds))
                    throw new InvalidDataException("The GRVEAM11 Resources FAR mesh failed its post-import bounds check.");

                string lodGuid = AssetDatabase.AssetPathToGUID(Grveam11RuntimeMeshPath);
                string lodDependencyHash = AssetDatabase.GetAssetDependencyHash(Grveam11RuntimeMeshPath).ToString();
                var entry = new PortableRuntimeV2ExteriorFarLodCatalog.Entry(
                    manifest.sourceBlock,
                    block.Index,
                    block.Position,
                    identity.Climate,
                    identity.Season,
                    identity.WindowStyle,
                    QualitySettings.activeColorSpace,
                    runtimeFingerprint,
                    runtimeSourceMesh.vertexCount,
                    manifest.originalTriangles,
                    runtimeSourceMesh.subMeshCount,
                    runtimeSourceMesh.bounds,
                    defaultTextureKeys,
                    materialNames,
                    materialHasColor,
                    materialColors,
                    runtimeLod,
                    runtimeLod.vertexCount,
                    manifest.lodTriangles,
                    runtimeLod.subMeshCount,
                    runtimeLod.bounds,
                    lodGuid,
                    lodDependencyHash);
                var mergedEntries = new PortableRuntimeV2ExteriorFarLodCatalog.Entry[originalEntries.Length + 1];
                Array.Copy(originalEntries, mergedEntries, originalEntries.Length);
                mergedEntries[mergedEntries.Length - 1] = entry;
                catalog.ConfigureForBuild(PortableRuntimeV2ExteriorFarLodCatalog.ExpectedCatalogId, mergedEntries);
                catalogChanged = true;
                EditorUtility.SetDirty(catalog);
                if (!catalog.Validate(out string validationError))
                    throw new InvalidDataException("Extended FAR catalog failed in-memory validation: " + validationError);

                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                PortableRuntimeV2ExteriorFarLodCatalog imported =
                    AssetDatabase.LoadAssetAtPath<PortableRuntimeV2ExteriorFarLodCatalog>(RuntimeCatalogPath);
                PortableRuntimeV2ExteriorFarLodCatalog.Entry importedEntry = FindEntry(
                    imported, "GRVEAM11.RMB", 9, 96432L);
                if (imported == null || !imported.Validate(out validationError) || imported.Entries.Length != 3 ||
                    !HasEntry(imported, "GRVEAL27.RMB", 625, 16748083L) ||
                    !HasEntry(imported, "CUSTAA05.RMB", 60, 1759801L) || importedEntry == null ||
                    !ReferenceEquals(importedEntry.FarLodMesh, runtimeLod))
                    throw new InvalidDataException("Persisted three-entry FAR catalog failed exact Resources read-back validation: " + validationError);

                completed = true;
                return FormatSummary(imported, "built and read-back validated");
            }
            finally
            {
                if (sourceRoot != null)
                    UnityEngine.Object.DestroyImmediate(sourceRoot);
                EditorSceneManager.ClosePreviewScene(previewScene);
                if (!completed)
                {
                    if (catalogChanged)
                    {
                        catalog.ConfigureForBuild(PortableRuntimeV2ExteriorFarLodCatalog.ExpectedCatalogId, originalEntries);
                        EditorUtility.SetDirty(catalog);
                    }
                    if (meshCopied)
                        AssetDatabase.DeleteAsset(Grveam11RuntimeMeshPath);
                    AssetDatabase.SaveAssets();
                }
            }
        }

        private static string AppendGrveal00Candidate(PortableRuntimeV2ExteriorFarLodCatalog catalog)
        {
            return AppendOfflineFarCandidate(catalog, Grveal00Specification);
        }

        private static string AppendGrveal02Candidate(PortableRuntimeV2ExteriorFarLodCatalog catalog)
        {
            return AppendOfflineFarCandidate(catalog, Grveal02Specification);
        }

        private static string AppendGrveal03Candidate(PortableRuntimeV2ExteriorFarLodCatalog catalog)
        {
            return AppendOfflineFarCandidate(catalog, Grveal03Specification);
        }

        private static string AppendGrveal04Candidate(PortableRuntimeV2ExteriorFarLodCatalog catalog)
        {
            return AppendOfflineFarCandidate(catalog, Grveal04Specification);
        }

        private static string AppendRuinaa26Candidate(PortableRuntimeV2ExteriorFarLodCatalog catalog)
        {
            return AppendOfflineFarCandidate(catalog, Ruinaa26Specification);
        }

        private static string AppendRuinaa24Candidate(PortableRuntimeV2ExteriorFarLodCatalog catalog)
        {
            return AppendOfflineFarCandidate(catalog, Ruinaa24Specification);
        }

        private static string AppendGrveas04Candidate(PortableRuntimeV2ExteriorFarLodCatalog catalog)
        {
            return AppendOfflineFarCandidate(catalog, Grveas04Specification);
        }

        private static string AppendCastaa19Candidate(PortableRuntimeV2ExteriorFarLodCatalog catalog)
        {
            return AppendOfflineFarCandidate(catalog, Castaa19Specification);
        }

        private static string AppendRuinaa00Candidate(PortableRuntimeV2ExteriorFarLodCatalog catalog)
        {
            return AppendOfflineFarCandidate(catalog, Ruinaa00Specification);
        }

        private static string AppendRuinaa25Candidate(PortableRuntimeV2ExteriorFarLodCatalog catalog)
        {
            return AppendOfflineFarCandidate(catalog, Ruinaa25Specification);
        }

        private static string AppendCastaa15Candidate(PortableRuntimeV2ExteriorFarLodCatalog catalog)
        {
            return AppendOfflineFarCandidate(catalog, Castaa15Specification);
        }

        private static string AppendGrveas25Candidate(PortableRuntimeV2ExteriorFarLodCatalog catalog)
        {
            return AppendOfflineFarCandidate(catalog, Grveas25Specification);
        }

        private static string AppendGrveas20Candidate(PortableRuntimeV2ExteriorFarLodCatalog catalog)
        {
            return AppendOfflineFarCandidate(catalog, Grveas20Specification);
        }

        private static string AppendGrveas22Candidate(PortableRuntimeV2ExteriorFarLodCatalog catalog)
        {
            return AppendOfflineFarCandidate(catalog, Grveas22Specification);
        }

        private static string AppendCastaa32Candidate(PortableRuntimeV2ExteriorFarLodCatalog catalog)
        {
            return AppendOfflineFarCandidate(catalog, Castaa32Specification);
        }

        private static string AppendGrveas21Candidate(PortableRuntimeV2ExteriorFarLodCatalog catalog)
        {
            return AppendOfflineFarCandidate(catalog, Grveas21Specification);
        }

        private static string AppendGrveas31Candidate(PortableRuntimeV2ExteriorFarLodCatalog catalog)
        {
            return AppendOfflineFarCandidate(catalog, Grveas31Specification);
        }

        private static string AppendGrveas37Candidate(PortableRuntimeV2ExteriorFarLodCatalog catalog)
        {
            return AppendOfflineFarCandidate(catalog, Grveas37Specification);
        }

        private static string AppendGrveas07Candidate(PortableRuntimeV2ExteriorFarLodCatalog catalog)
        {
            return AppendOfflineFarCandidate(catalog, Grveas07Specification);
        }

        private static string AppendGrveas32Candidate(PortableRuntimeV2ExteriorFarLodCatalog catalog)
        {
            return AppendOfflineFarCandidate(catalog, Grveas32Specification);
        }

        private static string AppendGrveas23Candidate(PortableRuntimeV2ExteriorFarLodCatalog catalog)
        {
            return AppendOfflineFarCandidate(catalog, Grveas23Specification);
        }

        private static string AppendGrveas26Candidate(PortableRuntimeV2ExteriorFarLodCatalog catalog)
        {
            return AppendOfflineFarCandidate(catalog, Grveas26Specification);
        }

        private static string AppendGrveas12Candidate(PortableRuntimeV2ExteriorFarLodCatalog catalog)
        {
            return AppendOfflineFarCandidate(catalog, Grveas12Specification);
        }

        private static string AppendGrveas42Candidate(PortableRuntimeV2ExteriorFarLodCatalog catalog)
        {
            return AppendOfflineFarCandidate(catalog, Grveas42Specification);
        }

        private static string AppendGrveas24Candidate(PortableRuntimeV2ExteriorFarLodCatalog catalog)
        {
            return AppendOfflineFarCandidate(catalog, Grveas24Specification);
        }

        private static string AppendGrveas17Candidate(PortableRuntimeV2ExteriorFarLodCatalog catalog)
        {
            return AppendOfflineFarCandidate(catalog, Grveas17Specification);
        }

        private static string AppendGrveas16Candidate(PortableRuntimeV2ExteriorFarLodCatalog catalog)
        {
            return AppendOfflineFarCandidate(catalog, Grveas16Specification);
        }

        private static string AppendCastaa24Candidate(PortableRuntimeV2ExteriorFarLodCatalog catalog)
        {
            return AppendOfflineFarCandidate(catalog, Castaa24Specification);
        }

        private static string AppendGrveas08Candidate(PortableRuntimeV2ExteriorFarLodCatalog catalog)
        {
            return AppendOfflineFarCandidate(catalog, Grveas08Specification);
        }

        private static string AppendGrveas39Candidate(PortableRuntimeV2ExteriorFarLodCatalog catalog)
        {
            return AppendOfflineFarCandidate(catalog, Grveas39Specification);
        }

        private static string AppendGrveas28Candidate(PortableRuntimeV2ExteriorFarLodCatalog catalog)
        {
            return AppendOfflineFarCandidate(catalog, Grveas28Specification);
        }

        private static string AppendGrveas13Candidate(PortableRuntimeV2ExteriorFarLodCatalog catalog)
        {
            return AppendOfflineFarCandidate(catalog, Grveas13Specification);
        }

        private static string AppendGrveas03Candidate(PortableRuntimeV2ExteriorFarLodCatalog catalog)
        {
            return AppendOfflineFarCandidate(catalog, Grveas03Specification);
        }

        private static string AppendGrveas30Candidate(PortableRuntimeV2ExteriorFarLodCatalog catalog)
        {
            return AppendOfflineFarCandidate(catalog, Grveas30Specification);
        }

        private static string AppendCastaa13Candidate(PortableRuntimeV2ExteriorFarLodCatalog catalog)
        {
            return AppendOfflineFarCandidate(catalog, Castaa13Specification);
        }

        private static string AppendGrveas18Candidate(PortableRuntimeV2ExteriorFarLodCatalog catalog)
        {
            return AppendOfflineFarCandidate(catalog, Grveas18Specification);
        }

        private static string AppendGrveas11Candidate(PortableRuntimeV2ExteriorFarLodCatalog catalog)
        {
            return AppendOfflineFarCandidate(catalog, Grveas11Specification);
        }

        private static string AppendGrveas10Candidate(PortableRuntimeV2ExteriorFarLodCatalog catalog)
        {
            return AppendOfflineFarCandidate(catalog, Grveas10Specification);
        }

        private static string AppendGrveas06Candidate(PortableRuntimeV2ExteriorFarLodCatalog catalog)
        {
            return AppendOfflineFarCandidate(catalog, Grveas06Specification);
        }

        private static string AppendGrveas15Candidate(PortableRuntimeV2ExteriorFarLodCatalog catalog)
        {
            return AppendOfflineFarCandidate(catalog, Grveas15Specification);
        }

        private static string AppendGrveas14Candidate(PortableRuntimeV2ExteriorFarLodCatalog catalog)
        {
            return AppendOfflineFarCandidate(catalog, Grveas14Specification);
        }

        private static string AppendGrveas35Candidate(PortableRuntimeV2ExteriorFarLodCatalog catalog)
        {
            return AppendOfflineFarCandidate(catalog, Grveas35Specification);
        }

        private static string AppendGrveas29Candidate(PortableRuntimeV2ExteriorFarLodCatalog catalog)
        {
            return AppendOfflineFarCandidate(catalog, Grveas29Specification);
        }

        private static string AppendGrveam06Candidate(PortableRuntimeV2ExteriorFarLodCatalog catalog)
        {
            return AppendOfflineFarCandidate(catalog, Grveam06Specification);
        }

        private static string AppendGrveas38Candidate(PortableRuntimeV2ExteriorFarLodCatalog catalog)
        {
            return AppendOfflineFarCandidate(catalog, Grveas38Specification);
        }

        private static string AppendGrveas02Candidate(PortableRuntimeV2ExteriorFarLodCatalog catalog)
        {
            return AppendOfflineFarCandidate(catalog, Grveas02Specification);
        }

        private static string AppendGrveas01Candidate(PortableRuntimeV2ExteriorFarLodCatalog catalog)
        {
            return AppendOfflineFarCandidate(catalog, Grveas01Specification);
        }

        private static string AppendGrveas00Candidate(PortableRuntimeV2ExteriorFarLodCatalog catalog)
        {
            return AppendOfflineFarCandidate(catalog, Grveas00Specification);
        }

        private static string AppendGrveal15Candidate(PortableRuntimeV2ExteriorFarLodCatalog catalog)
        {
            return AppendOfflineFarCandidate(catalog, Grveal15Specification);
        }

        private static string AppendGrveal18Candidate(PortableRuntimeV2ExteriorFarLodCatalog catalog)
        {
            return AppendOfflineFarCandidate(catalog, Grveal18Specification);
        }

        private static string AppendGrveas36Candidate(PortableRuntimeV2ExteriorFarLodCatalog catalog)
        {
            return AppendOfflineFarCandidate(catalog, Grveas36Specification);
        }

        private static string AppendGrveas33Candidate(PortableRuntimeV2ExteriorFarLodCatalog catalog)
        {
            return AppendOfflineFarCandidate(catalog, Grveas33Specification);
        }

        private static string AppendGrveas34Candidate(PortableRuntimeV2ExteriorFarLodCatalog catalog)
        {
            return AppendOfflineFarCandidate(catalog, Grveas34Specification);
        }

        private static string AppendGrveal14Candidate(PortableRuntimeV2ExteriorFarLodCatalog catalog)
        {
            return AppendOfflineFarCandidate(catalog, Grveal14Specification);
        }

        private static string AppendGrveal36Candidate(PortableRuntimeV2ExteriorFarLodCatalog catalog)
        {
            return AppendOfflineFarCandidate(catalog, Grveal36Specification);
        }

        private static string AppendGrveal25Candidate(PortableRuntimeV2ExteriorFarLodCatalog catalog)
        {
            return AppendOfflineFarCandidate(catalog, Grveal25Specification);
        }

        private static string AppendGrveas27Candidate(PortableRuntimeV2ExteriorFarLodCatalog catalog)
        {
            return AppendOfflineFarCandidate(catalog, Grveas27Specification);
        }

        private static string AppendGrveam19Candidate(PortableRuntimeV2ExteriorFarLodCatalog catalog)
        {
            return AppendOfflineFarCandidate(catalog, Grveam19Specification);
        }

        private static string AppendGrveal24Candidate(PortableRuntimeV2ExteriorFarLodCatalog catalog)
        {
            return AppendOfflineFarCandidate(catalog, Grveal24Specification);
        }

        private static string AppendGrveam17Candidate(PortableRuntimeV2ExteriorFarLodCatalog catalog)
        {
            return AppendOfflineFarCandidate(catalog, Grveam17Specification);
        }

        private static string AppendGrveas40Candidate(PortableRuntimeV2ExteriorFarLodCatalog catalog)
        {
            return AppendOfflineFarCandidate(catalog, Grveas40Specification);
        }

        private static string AppendGrveam04Candidate(PortableRuntimeV2ExteriorFarLodCatalog catalog)
        {
            return AppendOfflineFarCandidate(catalog, Grveam04Specification);
        }

        private static string AppendGrveam31Candidate(PortableRuntimeV2ExteriorFarLodCatalog catalog)
        {
            return AppendOfflineFarCandidate(catalog, Grveam31Specification);
        }

        private static string AppendGrveam34Candidate(PortableRuntimeV2ExteriorFarLodCatalog catalog)
        {
            return AppendOfflineFarCandidate(catalog, Grveam34Specification);
        }

        private static string AppendGrveam22Candidate(PortableRuntimeV2ExteriorFarLodCatalog catalog)
        {
            return AppendOfflineFarCandidate(catalog, Grveam22Specification);
        }

        private static string AppendMissingGenericCandidatesOrSummarize(
            PortableRuntimeV2ExteriorFarLodCatalog catalog)
        {
            if (!HasEntry(catalog, "GRVEAL03.RMB", 24, 444724L))
            {
                AppendGrveal03Candidate(catalog);
                catalog = AssetDatabase.LoadAssetAtPath<PortableRuntimeV2ExteriorFarLodCatalog>(RuntimeCatalogPath);
            }
            if (!HasEntry(catalog, "GRVEAL04.RMB", 27, 478789L))
            {
                AppendGrveal04Candidate(catalog);
                catalog = AssetDatabase.LoadAssetAtPath<PortableRuntimeV2ExteriorFarLodCatalog>(RuntimeCatalogPath);
            }
            if (!HasEntry(catalog, "RUINAA26.RMB", 875, 24376546L))
            {
                AppendRuinaa26Candidate(catalog);
                catalog = AssetDatabase.LoadAssetAtPath<PortableRuntimeV2ExteriorFarLodCatalog>(RuntimeCatalogPath);
            }
            if (!HasEntry(catalog, "RUINAA24.RMB", 896, 24860039L))
            {
                AppendRuinaa24Candidate(catalog);
                catalog = AssetDatabase.LoadAssetAtPath<PortableRuntimeV2ExteriorFarLodCatalog>(RuntimeCatalogPath);
            }
            if (!HasEntry(catalog, "GRVEAS04.RMB", 756, 20135612L))
            {
                AppendGrveas04Candidate(catalog);
                catalog = AssetDatabase.LoadAssetAtPath<PortableRuntimeV2ExteriorFarLodCatalog>(RuntimeCatalogPath);
            }
            if (!HasEntry(catalog, "CASTAA19.RMB", 322, 7143898L))
            {
                AppendCastaa19Candidate(catalog);
                catalog = AssetDatabase.LoadAssetAtPath<PortableRuntimeV2ExteriorFarLodCatalog>(RuntimeCatalogPath);
            }
            if (!HasEntry(catalog, "RUINAA00.RMB", 544, 14413064L))
            {
                AppendRuinaa00Candidate(catalog);
                catalog = AssetDatabase.LoadAssetAtPath<PortableRuntimeV2ExteriorFarLodCatalog>(RuntimeCatalogPath);
            }
            return HasEntry(catalog, "RUINAA25.RMB", 898, 24939636L)
                ? FormatSummary(catalog, "built and read-back validated")
                : AppendRuinaa25Candidate(catalog);
        }

        private static string AppendOfflineFarCandidate(
            PortableRuntimeV2ExteriorFarLodCatalog catalog,
            FarCandidateSpecification specification,
            bool deferAssetRefresh = false)
        {
            if (HasEntry(catalog, specification.BlockName, specification.RecordIndex, specification.Position))
                return FormatSummary(catalog, "already-built candidate validated");

            if (!HasFarCatalogComposition(catalog, specification.ExistingEntryCount))
                throw new InvalidOperationException("Refusing to extend an unknown FAR catalog composition.");
            if (EditorApplication.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode ||
                EditorApplication.isCompiling || EditorApplication.isUpdating)
                throw new InvalidOperationException("FAR catalog extension requires an idle stopped Editor.");
            if (!AssetDatabase.IsValidFolder(RuntimeFolder) ||
                File.Exists(AbsoluteAssetPath(specification.RuntimeMeshPath)) ||
                AssetDatabase.LoadAssetAtPath<Mesh>(specification.RuntimeMeshPath) != null)
                throw new InvalidOperationException(specification.BlockName +
                    " Resources path is missing or already contains an unowned asset.");

            DaggerfallUnity dfUnity = DaggerfallUnity.Instance;
            if (dfUnity == null || !dfUnity.IsReady)
                throw new InvalidOperationException("DaggerfallUnity must be ready in the Editor startup scene.");
            dfUnity.EditorUpdate();
            if (!dfUnity.IsPathValidated || dfUnity.ContentReader == null ||
                dfUnity.ContentReader.BlockFileReader == null)
                throw new InvalidOperationException("The validated Arena2 block reader is unavailable.");

            CandidateManifest manifest = ReadCandidateManifest(specification);
            DFBlock block;
            if (!RMBLayout.GetBlockData(manifest.sourceBlock, out block) ||
                block.Name != manifest.sourceBlock || block.Index != manifest.sourceBsaRecordIndex ||
                block.Position != manifest.sourceBsaPosition)
                throw new InvalidDataException(specification.BlockName +
                    " BSA identity no longer matches the retained candidate manifest.");

            Mesh sourceSnapshot = AssetDatabase.LoadAssetAtPath<Mesh>(specification.SourceMeshPath);
            Mesh candidateLod = AssetDatabase.LoadAssetAtPath<Mesh>(specification.LodMeshPath);
            string metricsError = null;
            if (sourceSnapshot == null || candidateLod == null ||
                !ValidateCandidateMetrics(specification, manifest, sourceSnapshot, candidateLod, out metricsError))
                throw new InvalidDataException("Retained " + specification.BlockName +
                    " FAR candidate is invalid: " + metricsError);

            PortableRuntimeV2ExteriorFarLodCatalog.Entry[] originalEntries = catalog.Entries;
            Scene previewScene = EditorSceneManager.NewPreviewScene();
            GameObject sourceRoot = null;
            bool meshCopied = false;
            bool catalogChanged = false;
            bool completed = false;
            try
            {
                sourceRoot = BuildPreviewSource(manifest, ref block);
                SceneManager.MoveGameObjectToScene(sourceRoot, previewScene);
                sourceRoot.hideFlags = HideFlags.HideAndDontSave;
                MeshFilter sourceFilter = FindCombinedModelsFilter(sourceRoot);
                MeshRenderer sourceRenderer = sourceFilter == null ? null : sourceFilter.GetComponent<MeshRenderer>();
                DaggerfallMesh identity = sourceFilter == null ? null : sourceFilter.GetComponent<DaggerfallMesh>();
                Mesh runtimeSourceMesh = sourceFilter == null ? null : sourceFilter.sharedMesh;
                if (sourceFilter == null || sourceRenderer == null || identity == null || runtimeSourceMesh == null)
                    throw new InvalidDataException(specification.BlockName +
                        " RMB layout did not create its expected CombinedModels source.");

                MeshFilter[] previewMeshFilters = sourceRoot.GetComponentsInChildren<MeshFilter>(true);
                int standaloneMeshObjectCount = 0;
                long standaloneMeshTriangleCount = 0;
                for (int i = 0; i < previewMeshFilters.Length; i++)
                {
                    if (previewMeshFilters[i] == null || previewMeshFilters[i] == sourceFilter ||
                        previewMeshFilters[i].sharedMesh == null)
                        continue;

                    Mesh standaloneMesh = previewMeshFilters[i].sharedMesh;
                    for (int submesh = 0; submesh < standaloneMesh.subMeshCount; submesh++)
                    {
                        if (standaloneMesh.GetTopology(submesh) != MeshTopology.Triangles)
                            throw new InvalidDataException(specification.BlockName +
                                " standalone stock mesh has non-triangle topology and cannot be inventoried exactly.");
                        long indexCount = standaloneMesh.GetIndexCount(submesh);
                        if (indexCount % 3 != 0)
                            throw new InvalidDataException(specification.BlockName +
                                " standalone stock mesh has a malformed triangle index count.");
                        standaloneMeshTriangleCount += indexCount / 3;
                    }
                    standaloneMeshObjectCount++;
                }

                if (specification.RequiresOneStaticRenderer &&
                    (sourceRoot.GetComponentsInChildren<DaggerfallMesh>(true).Length != 1 ||
                     standaloneMeshObjectCount != 0))
                    throw new InvalidDataException(specification.BlockName +
                        " candidate must contain only its static CombinedModels renderer and no standalone mesh objects.");
                if (specification.PreserveStandaloneStockMeshes &&
                    (specification.ExpectedStandaloneMeshObjectCount <= 0 ||
                     manifest.standaloneMeshObjectCount != specification.ExpectedStandaloneMeshObjectCount ||
                     manifest.standaloneMeshTriangleCount != specification.ExpectedStandaloneMeshTriangleCount ||
                     !string.Equals(manifest.farCoverage,
                         "CombinedModelsRendererOnly; standaloneRmbObjectsRemainStock", StringComparison.Ordinal) ||
                     standaloneMeshObjectCount != specification.ExpectedStandaloneMeshObjectCount ||
                     standaloneMeshTriangleCount != specification.ExpectedStandaloneMeshTriangleCount))
                    throw new InvalidDataException(specification.BlockName +
                        " standalone stock-mesh coverage differs from the exact offline source manifest.");
                if (runtimeSourceMesh.vertexCount != manifest.originalVertices ||
                    CountTriangles(runtimeSourceMesh) != manifest.originalTriangles ||
                    runtimeSourceMesh.subMeshCount != manifest.originalSubmeshes ||
                    sourceRenderer.sharedMaterials.Length != manifest.originalMaterialSlots ||
                    !SameBounds(runtimeSourceMesh.bounds, sourceSnapshot.bounds))
                    throw new InvalidDataException("Reconstructed " + specification.BlockName +
                        " source structure differs from its retained offline snapshot.");
                if (identity.Climate.ToString() != manifest.sourceClimate ||
                    identity.Season.ToString() != manifest.sourceSeason ||
                    identity.WindowStyle.ToString() != manifest.sourceWindowStyle)
                    throw new InvalidDataException("Reconstructed " + specification.BlockName +
                        " condition differs from its pinned FAR candidate.");

                if (!PortableRuntimeV2ExteriorFarLodMeshFingerprint.TryCompute(
                    runtimeSourceMesh, out string runtimeFingerprint, out string fingerprintError) ||
                    !PortableRuntimeV2ExteriorFarLodMeshFingerprint.TryCompute(
                    sourceSnapshot, out string snapshotFingerprint, out fingerprintError) ||
                    !string.Equals(runtimeFingerprint, snapshotFingerprint, StringComparison.Ordinal))
                    throw new InvalidDataException("Reconstructed " + specification.BlockName +
                        " source geometry fingerprint does not match the retained snapshot: " + fingerprintError);

                int[] defaultTextureKeys = identity.GetDefaultTextures();
                Material[] sourceMaterials = sourceRenderer.sharedMaterials;
                if (defaultTextureKeys == null || defaultTextureKeys.Length != sourceMaterials.Length)
                    throw new InvalidDataException(specification.BlockName +
                        " source texture keys do not match its material slots.");
                string[] materialNames = new string[sourceMaterials.Length];
                bool[] materialHasColor = new bool[sourceMaterials.Length];
                Color[] materialColors = new Color[sourceMaterials.Length];
                for (int i = 0; i < sourceMaterials.Length; i++)
                {
                    Material material = sourceMaterials[i];
                    if (material == null)
                        throw new InvalidDataException(specification.BlockName +
                            " contains a missing source material at slot " + i + ".");
                    materialNames[i] = material.name;
                    materialHasColor[i] = material.HasProperty("_Color");
                    materialColors[i] = materialHasColor[i] ? material.GetColor("_Color") : Color.white;
                }

                if (!AssetDatabase.CopyAsset(specification.LodMeshPath, specification.RuntimeMeshPath))
                    throw new IOException("Could not copy the exact-source " + specification.BlockName +
                        " FAR LOD into Resources.");
                meshCopied = true;
                Mesh runtimeLod = AssetDatabase.LoadAssetAtPath<Mesh>(specification.RuntimeMeshPath);
                if (runtimeLod == null || !SameBounds(runtimeLod.bounds, runtimeSourceMesh.bounds))
                    throw new InvalidDataException("The " + specification.BlockName +
                        " Resources FAR mesh failed its post-import bounds check.");

                string lodGuid = AssetDatabase.AssetPathToGUID(specification.RuntimeMeshPath);
                string lodDependencyHash = AssetDatabase.GetAssetDependencyHash(specification.RuntimeMeshPath).ToString();
                var entry = new PortableRuntimeV2ExteriorFarLodCatalog.Entry(
                    manifest.sourceBlock,
                    block.Index,
                    block.Position,
                    identity.Climate,
                    identity.Season,
                    identity.WindowStyle,
                    QualitySettings.activeColorSpace,
                    runtimeFingerprint,
                    runtimeSourceMesh.vertexCount,
                    manifest.originalTriangles,
                    runtimeSourceMesh.subMeshCount,
                    runtimeSourceMesh.bounds,
                    defaultTextureKeys,
                    materialNames,
                    materialHasColor,
                    materialColors,
                    runtimeLod,
                    runtimeLod.vertexCount,
                    specification.UseAggressiveLod ? manifest.aggressiveLodTriangles : manifest.lodTriangles,
                    runtimeLod.subMeshCount,
                    runtimeLod.bounds,
                    lodGuid,
                    lodDependencyHash);
                var mergedEntries = new PortableRuntimeV2ExteriorFarLodCatalog.Entry[originalEntries.Length + 1];
                Array.Copy(originalEntries, mergedEntries, originalEntries.Length);
                mergedEntries[mergedEntries.Length - 1] = entry;
                catalog.ConfigureForBuild(PortableRuntimeV2ExteriorFarLodCatalog.ExpectedCatalogId, mergedEntries);
                catalogChanged = true;
                EditorUtility.SetDirty(catalog);
                if (!catalog.Validate(out string validationError))
                    throw new InvalidDataException("Extended FAR catalog failed in-memory validation: " + validationError);

                PortableRuntimeV2ExteriorFarLodCatalog validatedCatalog = catalog;
                if (deferAssetRefresh)
                {
                    if (!HasFarCatalogComposition(catalog, specification.ExistingEntryCount + 1))
                        throw new InvalidDataException("In-memory " + (specification.ExistingEntryCount + 1) +
                            "-entry FAR catalog failed composition validation.");
                }
                else
                {
                    AssetDatabase.SaveAssets();
                    AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                    validatedCatalog = AssetDatabase.LoadAssetAtPath<PortableRuntimeV2ExteriorFarLodCatalog>(RuntimeCatalogPath);
                    PortableRuntimeV2ExteriorFarLodCatalog.Entry importedEntry =
                        FindEntry(validatedCatalog, specification.BlockName, specification.RecordIndex, specification.Position);
                    if (validatedCatalog == null || !validatedCatalog.Validate(out validationError) ||
                        !HasFarCatalogComposition(validatedCatalog, specification.ExistingEntryCount + 1) ||
                        importedEntry == null || !ReferenceEquals(importedEntry.FarLodMesh, runtimeLod))
                        throw new InvalidDataException("Persisted " + (specification.ExistingEntryCount + 1) +
                            "-entry FAR catalog failed exact Resources read-back validation: " + validationError);
                }

                completed = true;
                return FormatSummary(validatedCatalog,
                    deferAssetRefresh ? "built and in-memory validated; batch read-back pending" : "built and read-back validated");
            }
            finally
            {
                if (sourceRoot != null)
                    UnityEngine.Object.DestroyImmediate(sourceRoot);
                EditorSceneManager.ClosePreviewScene(previewScene);
                if (!completed)
                {
                    if (catalogChanged)
                    {
                        catalog.ConfigureForBuild(PortableRuntimeV2ExteriorFarLodCatalog.ExpectedCatalogId, originalEntries);
                        EditorUtility.SetDirty(catalog);
                    }
                    if (meshCopied)
                        AssetDatabase.DeleteAsset(specification.RuntimeMeshPath);
                    AssetDatabase.SaveAssets();
                }
            }
        }

        private static bool HasFarCatalogComposition(
            PortableRuntimeV2ExteriorFarLodCatalog catalog,
            int expectedCount)
        {
            if (catalog == null || catalog.Entries == null || catalog.Entries.Length != expectedCount ||
                expectedCount < 3 ||
                !HasEntry(catalog, "GRVEAL27.RMB", 625, 16748083L) ||
                !HasEntry(catalog, "CUSTAA05.RMB", 60, 1759801L) ||
                !HasEntry(catalog, "GRVEAM11.RMB", 9, 96432L))
                return false;

            if (expectedCount >= 4 && !HasEntry(catalog, "GRVEAL00.RMB", 21, 405689L))
                return false;
            if (expectedCount >= 5 && !HasEntry(catalog, "GRVEAL02.RMB", 23, 432726L))
                return false;
            if (expectedCount >= 6 && !HasEntry(catalog, "GRVEAL03.RMB", 24, 444724L))
                return false;
            if (expectedCount >= 7 && !HasEntry(catalog, "GRVEAL04.RMB", 27, 478789L))
                return false;
            if (expectedCount >= 8 && !HasEntry(catalog, "RUINAA26.RMB", 875, 24376546L))
                return false;
            if (expectedCount >= 9 && !HasEntry(catalog, "RUINAA24.RMB", 896, 24860039L))
                return false;
            if (expectedCount >= 10 && !HasEntry(catalog, "GRVEAS04.RMB", 756, 20135612L))
                return false;
            if (expectedCount >= 11 && !HasEntry(catalog, "CASTAA19.RMB", 322, 7143898L))
                return false;
            if (expectedCount >= 12 && !HasEntry(catalog, "RUINAA00.RMB", 544, 14413064L))
                return false;
            if (expectedCount >= 13 && !HasEntry(catalog, "RUINAA25.RMB", 898, 24939636L))
                return false;
            if (expectedCount >= 14 && !HasEntry(catalog, "CASTAA15.RMB", 318, 7111671L))
                return false;
            if (expectedCount >= 15 && !HasEntry(catalog, "GRVEAS25.RMB", 1257, 32036778L))
                return false;
            if (expectedCount >= 16 && !HasEntry(catalog, "GRVEAS20.RMB", 1252, 31988965L))
                return false;
            if (expectedCount >= 17 && !HasEntry(catalog, "GRVEAS22.RMB", 1254, 32008838L))
                return false;
            if (expectedCount >= 18 && !HasEntry(catalog, "CASTAA32.RMB", 262, 5614104L))
                return false;
            if (expectedCount >= 19 && !HasEntry(catalog, "GRVEAS21.RMB", 1253, 31998179L))
                return false;
            if (expectedCount >= 20 && !HasEntry(catalog, "GRVEAS31.RMB", 1263, 32096228L))
                return false;
            if (expectedCount >= 21 && !HasEntry(catalog, "GRVEAS37.RMB", 1268, 32145184L))
                return false;
            if (expectedCount >= 22 && !HasEntry(catalog, "GRVEAS07.RMB", 1171, 29595637L))
                return false;
            if (expectedCount >= 23 && !HasEntry(catalog, "GRVEAS32.RMB", 1264, 32105299L))
                return false;
            if (expectedCount >= 24 && !HasEntry(catalog, "GRVEAS23.RMB", 1255, 32017358L))
                return false;
            if (expectedCount >= 25 && !HasEntry(catalog, "GRVEAS26.RMB", 1258, 32046719L))
                return false;
            if (expectedCount >= 26 && !HasEntry(catalog, "GRVEAS12.RMB", 1244, 31827377L))
                return false;
            if (expectedCount >= 27 && !HasEntry(catalog, "GRVEAS42.RMB", 605, 16519926L))
                return false;
            if (expectedCount >= 28 && !HasEntry(catalog, "GRVEAS24.RMB", 1256, 32027124L))
                return false;
            if (expectedCount >= 29 && !HasEntry(catalog, "GRVEAS17.RMB", 1249, 31956994L))
                return false;
            if (expectedCount >= 30 && !HasEntry(catalog, "GRVEAS16.RMB", 1248, 31946998L))
                return false;
            if (expectedCount >= 31 && !HasEntry(catalog, "CASTAA24.RMB", 253, 5550023L))
                return false;
            if (expectedCount >= 32 && !HasEntry(catalog, "GRVEAS08.RMB", 1240, 31778387L))
                return false;
            if (expectedCount >= 33 && !HasEntry(catalog, "GRVEAS39.RMB", 753, 20077376L))
                return false;
            if (expectedCount >= 34 && !HasEntry(catalog, "GRVEAS28.RMB", 1260, 32065423L))
                return false;
            if (expectedCount >= 35 && !HasEntry(catalog, "GRVEAS13.RMB", 1210, 30948412L))
                return false;
            if (expectedCount >= 36 && !HasEntry(catalog, "GRVEAS03.RMB", 1179, 29950918L))
                return false;
            if (expectedCount >= 37 && !HasEntry(catalog, "GRVEAS30.RMB", 1262, 32087215L))
                return false;
            if (expectedCount >= 38 && !HasEntry(catalog, "CASTAA13.RMB", 316, 7095524L))
                return false;
            if (expectedCount >= 39 && !HasEntry(catalog, "GRVEAS18.RMB", 1250, 31968612L))
                return false;
            if (expectedCount >= 40 && !HasEntry(catalog, "GRVEAS11.RMB", 1216, 31090735L))
                return false;
            if (expectedCount >= 41 && !HasEntry(catalog, "GRVEAS10.RMB", 1242, 31799172L))
                return false;
            if (expectedCount >= 42 && !HasEntry(catalog, "GRVEAS06.RMB", 57, 1664666L))
                return false;
            if (expectedCount >= 43 && !HasEntry(catalog, "GRVEAS15.RMB", 1223, 31426666L))
                return false;
            if (expectedCount >= 44 && !HasEntry(catalog, "GRVEAS14.RMB", 1246, 31929672L))
                return false;
            if (expectedCount >= 45 && !HasEntry(catalog, "GRVEAS35.RMB", 1267, 32134220L))
                return false;
            if (expectedCount >= 46 && !HasEntry(catalog, "GRVEAS29.RMB", 1261, 32077297L))
                return false;
            if (expectedCount >= 47 && !HasEntry(catalog, "GRVEAM06.RMB", 227, 5296044L))
                return false;
            if (expectedCount >= 48 && !HasEntry(catalog, "GRVEAS38.RMB", 602, 16488312L))
                return false;
            if (expectedCount >= 49 && !HasEntry(catalog, "GRVEAS02.RMB", 1236, 31689989L))
                return false;
            if (expectedCount >= 50 && !HasEntry(catalog, "GRVEAS01.RMB", 147, 4239892L))
                return false;
            if (expectedCount >= 51 && !HasEntry(catalog, "GRVEAS00.RMB", 1189, 30284897L))
                return false;
            if (expectedCount >= 52 && !HasEntry(catalog, "GRVEAL15.RMB", 612, 16628794L))
                return false;
            if (expectedCount >= 53 && !HasEntry(catalog, "GRVEAL18.RMB", 615, 16661179L))
                return false;
            if (expectedCount >= 54 && !HasEntry(catalog, "GRVEAS36.RMB", 59, 1749732L))
                return false;
            if (expectedCount >= 55 && !HasEntry(catalog, "GRVEAS33.RMB", 1265, 32115973L))
                return false;
            if (expectedCount >= 56 && !HasEntry(catalog, "GRVEAS34.RMB", 1266, 32125339L))
                return false;
            if (expectedCount >= 57 && !HasEntry(catalog, "GRVEAL14.RMB", 611, 16618279L))
                return false;
            if (expectedCount >= 58 && !HasEntry(catalog, "GRVEAL36.RMB", 634, 16833193L))
                return false;
            if (expectedCount >= 59 && !HasEntry(catalog, "GRVEAL25.RMB", 623, 16728746L))
                return false;
            if (expectedCount >= 60 && !HasEntry(catalog, "GRVEAS27.RMB", 1259, 32056313L))
                return false;
            if (expectedCount >= 61 && !HasEntry(catalog, "GRVEAM19.RMB", 398, 9084719L))
                return false;
            if (expectedCount >= 62 && !HasEntry(catalog, "GRVEAL24.RMB", 621, 16718580L))
                return false;
            if (expectedCount >= 63 && !HasEntry(catalog, "GRVEAM17.RMB", 244, 5468899L))
                return false;
            if (expectedCount >= 64 && !HasEntry(catalog, "GRVEAS40.RMB", 603, 16499410L))
                return false;
            if (expectedCount >= 65 && !HasEntry(catalog, "GRVEAM04.RMB", 49, 1361521L))
                return false;
            if (expectedCount >= 66 && !HasEntry(catalog, "GRVEAM31.RMB", 240, 5458292L))
                return false;
            if (expectedCount >= 67 && !HasEntry(catalog, "GRVEAM34.RMB", 246, 5490233L))
                return false;
            if (expectedCount >= 68 && !HasEntry(catalog, "GRVEAM22.RMB", 327, 7194873L))
                return false;
            return true;
        }

        private static CandidateManifest ReadCandidateManifest(FarCandidateSpecification specification)
        {
            if (!File.Exists(AbsoluteAssetPath(specification.ManifestPath)))
                throw new FileNotFoundException("Retained " + specification.BlockName +
                    " offline candidate manifest is missing.", specification.ManifestPath);
            CandidateManifest manifest = JsonUtility.FromJson<CandidateManifest>(
                File.ReadAllText(AbsoluteAssetPath(specification.ManifestPath)));
            string selectedLodMeshPath = manifest == null
                ? null
                : specification.UseAggressiveLod ? manifest.aggressiveLodMeshAsset : manifest.lodMeshAsset;
            if (manifest == null || manifest.sourceBlock != specification.BlockName ||
                manifest.sourceBsaRecordIndex != specification.RecordIndex ||
                manifest.sourceBsaPosition != specification.Position ||
                manifest.mapId != specification.MapId || manifest.layoutX != specification.LayoutX ||
                manifest.layoutZ != specification.LayoutZ || manifest.sourceClimate != specification.Climate ||
                manifest.sourceSeason != specification.Season || manifest.sourceWindowStyle != specification.WindowStyle ||
                manifest.sourceMeshAsset != specification.SourceMeshPath ||
                selectedLodMeshPath != specification.LodMeshPath)
                throw new InvalidDataException("Retained " + specification.BlockName +
                    " candidate manifest does not match the pinned source contract.");
            return manifest;
        }

        private static bool ValidateCandidateMetrics(
            FarCandidateSpecification specification,
            CandidateManifest manifest,
            Mesh source,
            Mesh lod,
            out string error)
        {
            error = null;
            int lodVertices = specification.UseAggressiveLod ? manifest.aggressiveLodVertices : manifest.lodVertices;
            int lodTriangles = specification.UseAggressiveLod ? manifest.aggressiveLodTriangles : manifest.lodTriangles;
            int lodSubmeshes = specification.UseAggressiveLod ? manifest.aggressiveLodSubmeshes : manifest.lodSubmeshes;
            bool lodBoundsMatch = specification.UseAggressiveLod ? manifest.aggressiveLodBoundsMatch : manifest.lodBoundsMatch;
            double[] lodSilhouetteIou = specification.UseAggressiveLod
                ? manifest.aggressiveLodSilhouetteIou
                : manifest.lodSilhouetteIou;
            if (manifest.originalVertices != specification.SourceVertices ||
                manifest.originalTriangles != specification.SourceTriangles ||
                manifest.originalSubmeshes != specification.SourceSubmeshes ||
                manifest.originalMaterialSlots != specification.SourceMaterialSlots ||
                lodVertices != specification.LodVertices ||
                lodTriangles != specification.LodTriangles ||
                lodSubmeshes != specification.LodSubmeshes ||
                !lodBoundsMatch ||
                (specification.UseAggressiveLod &&
                 (!manifest.aggressiveLodAvailable || !manifest.aggressiveLodSilhouetteGatePassed ||
                  manifest.aggressiveLodMaterialSlots != specification.LodSubmeshes)) ||
                source.vertexCount != manifest.originalVertices ||
                source.subMeshCount != manifest.originalSubmeshes || lod.vertexCount != lodVertices ||
                lod.subMeshCount != lodSubmeshes || !lod.isReadable ||
                lod.bounds.center != source.bounds.center || lod.bounds.size != source.bounds.size ||
                lod.colors32 == null || lod.colors32.Length != lod.vertexCount ||
                lodSilhouetteIou == null || lodSilhouetteIou.Length != 3 ||
                lodSilhouetteIou[0] < specification.MinimumSilhouetteIou ||
                lodSilhouetteIou[1] < specification.MinimumSilhouetteIou ||
                lodSilhouetteIou[2] < specification.MinimumSilhouetteIou)
            {
                error = "Pinned " + specification.BlockName +
                    " source/LOD counts, one-submesh reduction, color stream, bounds, or silhouette evidence failed.";
                return false;
            }

            long sourceTriangles = CountTriangles(source);
            long measuredLodTriangles = CountTriangles(lod);
            // The offline simplifier converts its ratio target with Mathf.CeilToInt.
            // Keep catalog validation on the same discrete triangle boundary.
            long maximumAllowedTriangles = Mathf.CeilToInt(
                (float)sourceTriangles * specification.MaximumTriangleRatio);
            if (sourceTriangles != manifest.originalTriangles || measuredLodTriangles != lodTriangles ||
                measuredLodTriangles >= sourceTriangles || measuredLodTriangles > maximumAllowedTriangles)
            {
                error = specification.BlockName +
                    " triangle indices do not match retained measurements or fail the minimum reduction gate.";
                return false;
            }
            return true;
        }

        private static CandidateManifest ReadGrveam11Manifest()
        {
            if (!File.Exists(AbsoluteAssetPath(Grveam11ManifestPath)))
                throw new FileNotFoundException("Retained GRVEAM11 offline candidate manifest is missing.", Grveam11ManifestPath);
            CandidateManifest manifest = JsonUtility.FromJson<CandidateManifest>(
                File.ReadAllText(AbsoluteAssetPath(Grveam11ManifestPath)));
            if (manifest == null || manifest.sourceBlock != "GRVEAM11.RMB" ||
                manifest.sourceBsaRecordIndex != 9 || manifest.sourceBsaPosition != 96432L ||
                manifest.mapId != 1291010263 || manifest.layoutX != 5 || manifest.layoutZ != 6 ||
                manifest.sourceClimate != "Temperate" || manifest.sourceSeason != "Summer" ||
                manifest.sourceWindowStyle != "Day" || manifest.sourceMeshAsset != Grveam11SourceMeshPath ||
                manifest.lodMeshAsset != Grveam11FarLodMeshPath)
                throw new InvalidDataException("Retained GRVEAM11 candidate manifest does not match the pinned source contract.");
            return manifest;
        }

        private static bool ValidateGrveam11CandidateMetrics(
            CandidateManifest manifest,
            Mesh source,
            Mesh lod,
            out string error)
        {
            error = null;
            if (manifest.originalVertices != 4614 || manifest.originalTriangles != 1538 ||
                manifest.originalSubmeshes != 17 || manifest.originalMaterialSlots != 17 ||
                manifest.lodVertices != 2862 || manifest.lodTriangles != 954 || manifest.lodSubmeshes != 1 ||
                !manifest.lodBoundsMatch || source.vertexCount != manifest.originalVertices ||
                source.subMeshCount != manifest.originalSubmeshes || lod.vertexCount != manifest.lodVertices ||
                lod.subMeshCount != manifest.lodSubmeshes || !lod.isReadable ||
                lod.bounds.center != source.bounds.center || lod.bounds.size != source.bounds.size ||
                lod.colors32 == null || lod.colors32.Length != lod.vertexCount ||
                manifest.lodSilhouetteIou == null || manifest.lodSilhouetteIou.Length != 3 ||
                manifest.lodSilhouetteIou[0] < 0.99 || manifest.lodSilhouetteIou[1] < 0.99 ||
                manifest.lodSilhouetteIou[2] < 0.99)
            {
                error = "Pinned GRVEAM11 source/LOD counts, one-submesh reduction, color stream, bounds, or silhouette evidence failed.";
                return false;
            }

            long sourceTriangles = CountTriangles(source);
            long lodTriangles = CountTriangles(lod);
            if (sourceTriangles != manifest.originalTriangles || lodTriangles != manifest.lodTriangles ||
                lodTriangles >= sourceTriangles || lodTriangles > sourceTriangles * 0.65f)
            {
                error = "GRVEAM11 triangle indices do not match retained measurements or fail the minimum reduction gate.";
                return false;
            }
            return true;
        }

        private static bool HasEntry(
            PortableRuntimeV2ExteriorFarLodCatalog catalog,
            string blockName,
            int recordIndex,
            long position)
        {
            if (catalog == null || catalog.Entries == null)
                return false;
            for (int i = 0; i < catalog.Entries.Length; i++)
            {
                PortableRuntimeV2ExteriorFarLodCatalog.Entry entry = catalog.Entries[i];
                if (entry != null && string.Equals(entry.BlockName, blockName, StringComparison.OrdinalIgnoreCase) &&
                    entry.BlockRecordIndex == recordIndex &&
                    entry.BlockPosition == position)
                    return true;
            }
            return false;
        }

        private static PortableRuntimeV2ExteriorFarLodCatalog.Entry FindEntry(
            PortableRuntimeV2ExteriorFarLodCatalog catalog,
            string blockName,
            int recordIndex,
            long position)
        {
            if (catalog == null || catalog.Entries == null)
                return null;
            for (int i = 0; i < catalog.Entries.Length; i++)
            {
                PortableRuntimeV2ExteriorFarLodCatalog.Entry entry = catalog.Entries[i];
                if (entry != null && string.Equals(entry.BlockName, blockName, StringComparison.OrdinalIgnoreCase) &&
                    entry.BlockRecordIndex == recordIndex && entry.BlockPosition == position)
                    return entry;
            }
            return null;
        }

        private static bool ValidateCandidateMetrics(
            CandidateManifest manifest,
            Mesh source,
            Mesh lod,
            out string error)
        {
            error = null;
            if (manifest.originalVertices != 3048 || manifest.originalTriangles != 1016 ||
                manifest.originalSubmeshes != 11 || manifest.originalMaterialSlots != 11 ||
                manifest.lodVertices != 1827 || manifest.lodTriangles != 609 || manifest.lodSubmeshes != 1 ||
                !manifest.lodBoundsMatch || source.vertexCount != manifest.originalVertices ||
                source.subMeshCount != manifest.originalSubmeshes || lod.vertexCount != manifest.lodVertices ||
                lod.subMeshCount != manifest.lodSubmeshes || !lod.isReadable ||
                lod.bounds.center != source.bounds.center || lod.bounds.size != source.bounds.size ||
                lod.colors32 == null || lod.colors32.Length != lod.vertexCount ||
                manifest.lodSilhouetteIou == null || manifest.lodSilhouetteIou.Length != 3 ||
                manifest.lodSilhouetteIou[0] < 0.98 || manifest.lodSilhouetteIou[1] < 0.98 ||
                manifest.lodSilhouetteIou[2] < 0.98)
            {
                error = "Pinned source/LOD counts, one-submesh reduction, color stream, bounds, or silhouette evidence failed.";
                return false;
            }

            long sourceTriangles = CountTriangles(source);
            long lodTriangles = CountTriangles(lod);
            if (sourceTriangles != manifest.originalTriangles || lodTriangles != manifest.lodTriangles ||
                lodTriangles >= sourceTriangles)
            {
                error = "Triangle indices do not match the retained measurements or fail to reduce geometry.";
                return false;
            }
            return true;
        }

        private static GameObject BuildPreviewSource(CandidateManifest manifest, ref DFBlock block)
        {
            GameObject root = RMBLayout.CreateBaseGameObject(ref block, manifest.layoutX, manifest.layoutZ);
            if (root == null || root.name != "DaggerfallBlock [" + manifest.sourceBlock + "]")
                throw new InvalidDataException("RMBLayout did not create the exact " + manifest.sourceBlock + " source root.");
            ClimateBases climate = (ClimateBases)Enum.Parse(typeof(ClimateBases), manifest.sourceClimate);
            ClimateSeason season = (ClimateSeason)Enum.Parse(typeof(ClimateSeason), manifest.sourceSeason);
            WindowStyle windowStyle = (WindowStyle)Enum.Parse(typeof(WindowStyle), manifest.sourceWindowStyle);
            DaggerfallMesh[] identities = root.GetComponentsInChildren<DaggerfallMesh>(true);
            bool combinedIdentityFound = false;
            for (int i = 0; i < identities.Length; i++)
            {
                DaggerfallMesh identity = identities[i];
                if (identity == null)
                    continue;
                identity.SetClimate(climate, season, windowStyle);
                if (identity.gameObject.name == "CombinedModels")
                    combinedIdentityFound = true;
            }
            if (!combinedIdentityFound)
                throw new InvalidDataException(manifest.sourceBlock + " preview did not contain the CombinedModels DaggerfallMesh identity.");
            return root;
        }

        private static MeshFilter FindCombinedModelsFilter(GameObject root)
        {
            MeshFilter[] filters = root.GetComponentsInChildren<MeshFilter>(true);
            MeshFilter result = null;
            for (int i = 0; i < filters.Length; i++)
            {
                if (filters[i] == null || filters[i].gameObject.name != "CombinedModels")
                    continue;
                if (result != null)
                    return null;
                result = filters[i];
            }
            return result;
        }

        private static long CountTriangles(Mesh mesh)
        {
            long count = 0;
            for (int submesh = 0; submesh < mesh.subMeshCount; submesh++)
            {
                if (mesh.GetTopology(submesh) != MeshTopology.Triangles)
                    return -1;
                count += (long)mesh.GetIndexCount(submesh) / 3L;
            }
            return count;
        }

        private static bool SameBounds(Bounds a, Bounds b)
        {
            return a.center == b.center && a.size == b.size;
        }

        private static string FormatSummary(PortableRuntimeV2ExteriorFarLodCatalog catalog, string action)
        {
            StringBuilder summary = new StringBuilder();
            summary.Append(action)
                .Append("; id=").Append(catalog.CatalogId)
                .Append("; entries=").Append(catalog.Entries.Length.ToString(CultureInfo.InvariantCulture));
            for (int i = 0; i < catalog.Entries.Length; i++)
            {
                PortableRuntimeV2ExteriorFarLodCatalog.Entry entry = catalog.Entries[i];
                summary.Append("; block=").Append(entry.BlockName)
                    .Append(" identity=").Append(entry.BlockRecordIndex.ToString(CultureInfo.InvariantCulture))
                    .Append('/').Append(entry.BlockPosition.ToString(CultureInfo.InvariantCulture))
                    .Append(" source=").Append(entry.SourceVertexCount.ToString(CultureInfo.InvariantCulture)).Append('v')
                    .Append('/').Append(entry.SourceTriangleCount.ToString(CultureInfo.InvariantCulture)).Append('t')
                    .Append('/').Append(entry.SourceSubmeshCount.ToString(CultureInfo.InvariantCulture)).Append('s')
                    .Append(" far=").Append(entry.FarLodVertexCount.ToString(CultureInfo.InvariantCulture)).Append('v')
                    .Append('/').Append(entry.FarLodTriangleCount.ToString(CultureInfo.InvariantCulture)).Append('t')
                    .Append('/').Append(entry.FarLodSubmeshCount.ToString(CultureInfo.InvariantCulture)).Append('s')
                    .Append(" resourceMesh=").Append(AssetDatabase.GetAssetPath(entry.FarLodMesh));
            }
            return summary.ToString();
        }

        private static string AbsoluteAssetPath(string assetPath)
        {
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            return Path.Combine(projectRoot, assetPath.Replace('/', Path.DirectorySeparatorChar));
        }
    }
}
#endif
